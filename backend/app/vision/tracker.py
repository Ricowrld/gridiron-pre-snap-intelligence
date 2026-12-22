from __future__ import annotations

import logging
import math
from typing import Any

import numpy as np

from app.vision.detector import Detection

logger = logging.getLogger(__name__)


class ByteTrackWrapper:
    """Keep source boxes aligned with IDs even if ByteTrack filters or reorders them."""

    def __init__(self, config: Any) -> None:
        self.config = config
        self._tracker: Any = None
        self._tick = 0
        # Fallback IDs are in their own range so a tracker failure cannot
        # quietly assign an existing ByteTrack identity to a different person.
        self._next_id = 1_000_000
        self._recent: dict[int, tuple[int, Detection]] = {}
        self._load_tracker()

    def _load_tracker(self) -> None:
        try:
            import supervision as sv
            self._tracker = sv.ByteTrack(
                track_activation_threshold=self.config.track_activation_threshold,
                lost_track_buffer=self.config.lost_track_buffer,
                minimum_matching_threshold=self.config.minimum_matching_threshold,
                frame_rate=self.config.frame_rate,
            )
        except Exception as exc:
            logger.warning("ByteTrack unavailable (%s). Using local association.", exc)

    def _fallback(self, boxes: list[Detection]) -> list[Detection]:
        """Conservative one-to-one spatial matches with a short missing-box buffer."""
        self._tick += 1
        self._recent = {tid: item for tid, item in self._recent.items()
                        if self._tick - item[0] <= max(2, self.config.frame_rate // 2)}
        choices: dict[int, list[tuple[float, int]]] = {}
        for i, det in enumerate(boxes):
            for tid, (_, old) in self._recent.items():
                if old.class_id != det.class_id:
                    continue
                w = max(1.0, old.bbox_xyxy[2] - old.bbox_xyxy[0])
                h = max(1.0, old.bbox_xyxy[3] - old.bbox_xyxy[1])
                distance = math.hypot((det.cx - old.cx) / w, (det.cy - old.cy) / h)
                if distance < 0.8:
                    choices.setdefault(i, []).append((distance, tid))
        matches = []
        for i, candidates in choices.items():
            candidates.sort()
            if len(candidates) == 1 or candidates[1][0] - candidates[0][0] > 0.12:
                distance, tid = candidates[0]
                matches.append((distance, tid, i))

        used: set[int] = set()
        for _, tid, i in sorted(matches):
            if tid not in used:
                boxes[i].track_id = tid
                used.add(tid)
        for i, det in enumerate(boxes):
            if i not in choices and det.track_id is None:
                det.track_id = self._next_id
                self._next_id += 1
            if det.track_id is not None:
                self._recent[det.track_id] = self._tick, det
        return boxes

    def update(self, detections: list[Detection], frame: np.ndarray) -> list[Detection]:
        if self._tracker is None:
            return self._fallback(detections)

        try:
            import supervision as sv

            # Carry the input row through Supervision's array slicing. Two
            # overlapping boxes may have very similar coordinates and scores.
            batch = sv.Detections(
                xyxy=np.asarray([d.bbox_xyxy for d in detections], dtype=np.float32).reshape(-1, 4),
                confidence=np.asarray([d.confidence for d in detections], dtype=np.float32),
                class_id=np.asarray([d.class_id for d in detections], dtype=int),
                data={"source_row": np.arange(len(detections))},
            )
            tracked = self._tracker.update_with_detections(batch)
            if tracked.tracker_id is not None and len(tracked.tracker_id):
                rows = tracked.data["source_row"]
                used = set()
                for row, tid in zip(rows, tracked.tracker_id, strict=True):
                    if tid is not None and int(tid) >= 0 and int(tid) not in used:
                        detections[int(row)].track_id = int(tid)
                        used.add(int(tid))
            # Preserve unconfirmed detections for review without guessing IDs.
            return detections
        except Exception as exc:
            logger.warning("ByteTrack failed (%s). Switching to local association.", exc)
            self._tracker = None
            for det in detections:
                det.track_id = None
            return self._fallback(detections)
