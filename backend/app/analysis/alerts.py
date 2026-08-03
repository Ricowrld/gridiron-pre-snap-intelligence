from __future__ import annotations

from dataclasses import dataclass

from app.analysis.motion import MotionEvent
from app.analysis.formation import FormationResult


@dataclass
class Alert:
    type: str
    confidence: float
    requires_human_review: bool = True
    note: str = ""


# All thresholds are intentionally conservative.
# These are possible flags for human review, NEVER official rulings.


def generate_possible_alerts(
    formation: FormationResult,
    motion_events: list[MotionEvent],
    snap_frame: int | None,
    fps: float,
) -> list[Alert]:
    alerts: list[Alert] = []

    for event in motion_events:
        # Possible illegal motion: player moving at snap
        if snap_frame is not None:
            frames_at_snap = (snap_frame - event.start_frame)
            if (
                event.end_frame is not None
                and event.end_frame >= snap_frame - 2
                and event.motion_type in ("jet", "unknown")
            ):
                alerts.append(Alert(
                    type="possible_illegal_motion",
                    confidence=0.62,
                    note=f"Track {event.player_track_id} appears still moving at snap frame.",
                ))

        # Possible illegal shift: two or more players moving simultaneously before snap
        # (handled below at formation level)

    # Check for multiple simultaneous movers (possible illegal shift)
    if len(motion_events) >= 2:
        # If two+ players started moving within 10 frames of each other
        start_frames = sorted(e.start_frame for e in motion_events)
        for i in range(1, len(start_frames)):
            if abs(start_frames[i] - start_frames[i - 1]) <= 10:
                alerts.append(Alert(
                    type="possible_illegal_shift",
                    confidence=0.55,
                    note="Two or more players appear to begin motion simultaneously. Requires human review.",
                ))
                break

    # Possible illegal formation: fewer than 7 players on line of scrimmage
    # (We can only estimate this — low confidence from vision alone)
    if formation.label != "unknown" and formation.receiver_count_left + formation.receiver_count_right >= 5:
        alerts.append(Alert(
            type="possible_illegal_formation",
            confidence=0.40,
            note="High receiver count detected. Human review required to confirm eligibility and line requirements.",
        ))

    return alerts
