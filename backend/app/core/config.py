from dataclasses import dataclass


@dataclass
class DetectionConfig:
    model_path: str = "models/yolo_presnap.pt"
    confidence_threshold: float = 0.25
    iou_threshold: float = 0.45


@dataclass
class TrackingConfig:
    track_activation_threshold: float = 0.25
    lost_track_buffer: int = 30
    minimum_matching_threshold: float = 0.8


@dataclass
class AnalysisConfig:
    fps_sample_rate: int = 2
    max_presnap_seconds: float = 8.0
    los_manual_assist: bool = True
    snap_manual_confirmation: bool = True
