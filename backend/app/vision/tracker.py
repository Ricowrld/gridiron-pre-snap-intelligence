from __future__ import annotations

import logging
from typing import Any

import numpy as np

from app.vision.detector import Detection

logger = logging.getLogger(__name__)


class ByteTrackWrapper:
    """
    Wraps Supervision's ByteTrack to assign stable track IDs to
    per-frame detections.  Falls back to identity mapping (no tracking)
    when supervision is unavailable.
    """

    def __init__(self, config: Any) -> None:
        self.config = config
        self._tracker: Any = None
        self._next_id: int = 0
        self._load_tracker()

    def _load_tracker(self) -> None:
        try:
            import supervision as sv  # noqa: F401
            self._tracker = sv.ByteTrack(
                track_activation_threshold=self.config.track_activation_threshold,
                lost_track_buffer=self.config.lost_track_buffer,
                minimum_matching_threshold=self.config.minimum_matching_threshold,
                frame_rate=self.config.frame_rate,
            )
            logger.info("ByteTrack initialised.")
        except Exception as exc:  # noqa: BLE001
            logger.warning("ByteTrack unavailable (%s) — using stub tracker.", exc)

    def update(self, detections: list[Detection], frame: np.ndarray) -> list[Detection]:
        if not detections:
            return []

        if self._tracker is None:
            # Stub: assign sequential IDs with no real association
            for d in detections:
                if d.track_id is None:
                    d.track_id = self._next_id
                    self._next_id += 1
            return detections

        try:
            import supervision as sv

            boxes = np.array([d.bbox_xyxy for d in detections], dtype=np.float32)
            confs = np.array([d.confidence for d in detections], dtype=np.float32)
            class_ids = np.array([d.class_id for d in detections], dtype=int)

            sv_dets = sv.Detections(
                xyxy=boxes,
                confidence=confs,
                class_id=class_ids,
            )
            tracked = self._tracker.update_with_detections(sv_dets)

            # Map tracker output back to our Detection objects
            # Supervision returns Detections with tracker_id populated
            tracked_detections: list[Detection] = []
            for i, (xyxy, tid) in enumerate(
                zip(tracked.xyxy, tracked.tracker_id or [])
            ):
                if i < len(detections):
                    det = detections[i]
                    det.track_id = int(tid)
                    tracked_detections.append(det)
            return tracked_detections
        except Exception as exc:  # noqa: BLE001
            logger.error("ByteTrack update error: %s", exc)
            return detections
