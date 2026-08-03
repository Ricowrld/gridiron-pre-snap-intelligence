from __future__ import annotations

import logging
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

import numpy as np

logger = logging.getLogger(__name__)


@dataclass
class Detection:
    frame_index: int
    class_id: int
    class_name: str
    confidence: float
    # [x1, y1, x2, y2] in pixel space
    bbox_xyxy: tuple[float, float, float, float]
    track_id: int | None = None
    team_cluster: int | None = None

    @property
    def cx(self) -> float:
        return (self.bbox_xyxy[0] + self.bbox_xyxy[2]) / 2

    @property
    def cy(self) -> float:
        return (self.bbox_xyxy[1] + self.bbox_xyxy[3]) / 2

    @property
    def foot_y(self) -> float:
        """Bottom edge — closer to the player's real field position."""
        return self.bbox_xyxy[3]


class Detector:
    """
    Wraps an Ultralytics YOLO model for per-frame inference.
    Falls back to an empty list when no model file is present so the
    pipeline can still run end-to-end with manual-only input.
    """

    def __init__(self, config: Any) -> None:
        self.config = config
        self._model: Any = None
        self._load_model()

    def _load_model(self) -> None:
        model_path = Path(self.config.model_path)
        if not model_path.exists():
            logger.warning(
                "YOLO model not found at %s — running in stub mode (no detections).",
                model_path,
            )
            return
        try:
            from ultralytics import YOLO  # lazy import
            self._model = YOLO(str(model_path))
            logger.info("YOLO model loaded from %s", model_path)
        except Exception as exc:  # noqa: BLE001
            logger.error("Failed to load YOLO model: %s", exc)

    def infer(self, frame: np.ndarray, frame_index: int) -> list[Detection]:
        if self._model is None:
            return []

        results = self._model.predict(
            source=frame,
            conf=self.config.confidence_threshold,
            iou=self.config.iou_threshold,
            device=self.config.device,
            verbose=False,
        )
        detections: list[Detection] = []
        for r in results:
            boxes = r.boxes
            if boxes is None:
                continue
            for box in boxes:
                xyxy = box.xyxy[0].tolist()
                cls_id = int(box.cls[0])
                conf = float(box.conf[0])
                cls_name = self.config.class_names.get(cls_id, f"class_{cls_id}")
                detections.append(
                    Detection(
                        frame_index=frame_index,
                        class_id=cls_id,
                        class_name=cls_name,
                        confidence=conf,
                        bbox_xyxy=tuple(xyxy),  # type: ignore[arg-type]
                    )
                )
        return detections
