from __future__ import annotations

import os
from dataclasses import dataclass, field
from pathlib import Path


MODELS_DIR = Path(__file__).resolve().parents[2] / "models"
ARTIFACT_DIR = Path(os.environ.get("GRIDIRON_ARTIFACT_DIR", Path(__file__).resolve().parents[2] / "artifacts"))


@dataclass
class DetectionConfig:
    model_path: str = str(MODELS_DIR / "yolo_presnap.pt")
    confidence_threshold: float = 0.25
    iou_threshold: float = 0.65  # keep more overlapping player proposals
    device: str = "cpu"  # set to 'cuda' when GPU available
    class_names: dict[int, str] = field(default_factory=lambda: {
        0: "player",
        1: "ball",
        2: "official",
    })


@dataclass
class TrackingConfig:
    track_activation_threshold: float = 0.25
    lost_track_buffer: int = 30
    minimum_matching_threshold: float = 0.8
    frame_rate: int = 30


@dataclass
class AnalysisConfig:
    fps_sample_rate: int = 10
    max_presnap_seconds: float = 8.0
    los_manual_assist: bool = True
    snap_manual_confirmation: bool = True
    # Minimum speed (pixels/frame) to count as intentional motion
    motion_speed_threshold: float = 2.5
    # Jet motion: sustained lateral movement at high speed
    jet_speed_threshold: float = 5.0
    # Orbit: player crosses behind another before settling
    orbit_crossing_threshold_px: float = 30.0
    # Bunch: receivers within this many pixels are grouped
    bunch_proximity_px: float = 80.0
    # Condensed: all receivers within this fraction of field width
    condensed_spread_ratio: float = 0.25
