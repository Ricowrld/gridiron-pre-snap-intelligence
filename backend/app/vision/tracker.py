from dataclasses import dataclass


@dataclass
class TrackPoint:
    frame_index: int
    x: float
    y: float


class Tracker:
    def update(self, detections: list):
        return detections
