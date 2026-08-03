from dataclasses import dataclass
from typing import Any


@dataclass
class Detection:
    frame_index: int
    class_name: str
    confidence: float
    bbox_xyxy: tuple[float, float, float, float]
    track_id: int | None = None
    team_cluster: int | None = None


class Detector:
    def __init__(self, model_path: str) -> None:
        self.model_path = model_path

    def infer(self, frame: Any) -> list[Detection]:
        return []
