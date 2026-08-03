from __future__ import annotations

import logging
from dataclasses import dataclass

import numpy as np

from app.vision.detector import Detection
from app.analysis.line_of_scrimmage import LOSCalibration

logger = logging.getLogger(__name__)


@dataclass
class ReceiverAlignment:
    track_id: int
    side: str           # "left" | "right" | "unknown"
    split_px: float     # horizontal distance from nearest interior lineman
    on_line_estimate: bool
    position_index: int  # 0 = outermost, counting inward


@dataclass
class FormationResult:
    label: str
    confidence: float
    receiver_count_left: int = 0
    receiver_count_right: int = 0
    receiver_alignments: list[ReceiverAlignment] = None  # type: ignore[assignment]

    def __post_init__(self):
        if self.receiver_alignments is None:
            self.receiver_alignments = []


FORMATION_LABELS = [
    "2x2",
    "3x1_trips",
    "bunch",
    "empty",
    "condensed",
    "unknown",
]


def _frame_width_from_detections(detections: list[Detection]) -> float:
    if not detections:
        return 1280.0
    return max(d.bbox_xyxy[2] for d in detections)


def classify_formation(
    offensive_players: list[Detection],
    los: LOSCalibration,
    config,
) -> FormationResult:
    """
    Rule-based offensive formation classification from detected player positions.

    Strategy:
    1. Identify linemen as players clustered near the LOS (within bunch_proximity_px).
    2. Remaining offensive players are skill positions / receivers.
    3. Split receivers left / right of the offensive midpoint.
    4. Apply formation family rules.
    """
    if len(offensive_players) < 2:
        return FormationResult(label="unknown", confidence=0.0)

    # Sort by horizontal position (cx)
    players_sorted = sorted(offensive_players, key=lambda d: d.cx)
    xs = np.array([d.cx for d in players_sorted])
    mid_x = float(np.median(xs))

    # Classify near-center players as linemen (within bunch_proximity_px of median x)
    linemen: list[Detection] = []
    skill: list[Detection] = []
    for d in players_sorted:
        if abs(d.cx - mid_x) <= config.bunch_proximity_px * 2:
            linemen.append(d)
        else:
            skill.append(d)

    # If no skill players detected, we can't classify
    if not skill:
        return FormationResult(label="unknown", confidence=0.3)

    left_skill = [d for d in skill if d.cx < mid_x]
    right_skill = [d for d in skill if d.cx >= mid_x]
    n_left = len(left_skill)
    n_right = len(right_skill)
    n_total = n_left + n_right

    frame_w = _frame_width_from_detections(offensive_players)
    spread = max(d.cx for d in skill) - min(d.cx for d in skill)
    spread_ratio = spread / frame_w if frame_w > 0 else 1.0

    label = "unknown"
    confidence = 0.5

    if n_total == 0:
        label, confidence = "unknown", 0.2
    elif n_total >= 5:
        # All 5 skill players wide → empty backfield
        label, confidence = "empty", 0.78
    elif spread_ratio < config.condensed_spread_ratio:
        label, confidence = "condensed", 0.72
    elif _is_bunch(left_skill, config) or _is_bunch(right_skill, config):
        label, confidence = "bunch", 0.75
    elif n_left == 1 and n_right == 3 or n_left == 3 and n_right == 1:
        label, confidence = "3x1_trips", 0.82
    elif n_left == 2 and n_right == 2:
        label, confidence = "2x2", 0.84
    else:
        label, confidence = "unknown", 0.40

    alignments = _build_alignments(left_skill, right_skill, los, linemen)

    return FormationResult(
        label=label,
        confidence=confidence,
        receiver_count_left=n_left,
        receiver_count_right=n_right,
        receiver_alignments=alignments,
    )


def _is_bunch(
    group: list[Detection],
    config,
    min_size: int = 3,
) -> bool:
    """Three or more receivers within bunch_proximity_px of each other."""
    if len(group) < min_size:
        return False
    xs = [d.cx for d in group]
    return (max(xs) - min(xs)) <= config.bunch_proximity_px


def _build_alignments(
    left: list[Detection],
    right: list[Detection],
    los: LOSCalibration,
    linemen: list[Detection],
) -> list[ReceiverAlignment]:
    alignments: list[ReceiverAlignment] = []
    interior_x = (
        np.median([d.cx for d in linemen]) if linemen else None
    )

    for side_label, group in [("left", left), ("right", right)]:
        group_sorted = sorted(group, key=lambda d: abs(d.cx - (interior_x or 0)))
        for idx, det in enumerate(group_sorted):
            if det.track_id is None:
                continue
            split_px = abs(det.cx - interior_x) if interior_x is not None else 0.0
            # On-line estimate: foot_y within 15px of LOS
            on_line = False
            if los.los_y_pixel is not None:
                on_line = abs(det.foot_y - los.los_y_pixel) <= 15.0
            alignments.append(
                ReceiverAlignment(
                    track_id=det.track_id,
                    side=side_label,
                    split_px=split_px,
                    on_line_estimate=on_line,
                    position_index=idx,
                )
            )
    return alignments
