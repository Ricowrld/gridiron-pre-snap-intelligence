from __future__ import annotations

import logging
import math
from dataclasses import dataclass
from collections import defaultdict

from app.vision.detector import Detection
from app.analysis.line_of_scrimmage import LOSCalibration

logger = logging.getLogger(__name__)


@dataclass
class TrackHistory:
    track_id: int
    positions: list[tuple[int, float, float]]  # (frame, cx, cy)

    @property
    def frames(self) -> list[int]:
        return [p[0] for p in self.positions]

    @property
    def xs(self) -> list[float]:
        return [p[1] for p in self.positions]

    @property
    def ys(self) -> list[float]:
        return [p[2] for p in self.positions]

    def velocity_px_per_frame(self, window: int = 5) -> float:
        """Mean displacement over the last `window` frames."""
        if len(self.positions) < 2:
            return 0.0
        recent = self.positions[-window:]
        dists = [
            math.hypot(recent[i][1] - recent[i-1][1], recent[i][2] - recent[i-1][2])
            / max(1, recent[i][0] - recent[i-1][0])
            for i in range(1, len(recent))
        ]
        return sum(dists) / len(dists) if dists else 0.0

    def net_lateral_displacement(self) -> float:
        """Signed horizontal displacement over the full track."""
        if len(self.xs) < 2:
            return 0.0
        return self.xs[-1] - self.xs[0]

    def crosses_midline(self, mid_x: float) -> bool:
        """True if the track crosses the offensive formation midline."""
        xs = self.xs
        if not xs:
            return False
        return (min(xs) < mid_x) and (max(xs) > mid_x)


@dataclass
class MotionEvent:
    player_track_id: int
    direction: str            # "left_to_right" | "right_to_left" | "unknown"
    start_frame: int
    start_seconds_before_snap: float
    end_frame: int | None
    start_x: float
    end_x: float | None
    speed_px_per_frame: float
    speed_yards_per_second: float | None
    motion_type: str          # "jet" | "return" | "orbit" | "short" | "unknown"


def build_track_histories(
    all_detections: list[list[Detection]],
) -> dict[int, TrackHistory]:
    """Accumulate per-track positions from all frames."""
    histories: dict[int, TrackHistory] = {}
    for frame_dets in all_detections:
        for det in frame_dets:
            if det.track_id is None:
                continue
            if det.track_id not in histories:
                histories[det.track_id] = TrackHistory(
                    track_id=det.track_id, positions=[]
                )
            histories[det.track_id].positions.append(
                (det.frame_index, det.cx, det.cy)
            )
    return histories


def detect_motion_events(
    histories: dict[int, TrackHistory],
    los: LOSCalibration,
    fps: float,
    config,
    offensive_track_ids: set[int] | None = None,
) -> list[MotionEvent]:
    """
    Detect pre-snap motion events from player track histories.

    Motion classification rules:
    - jet:    fast lateral movement (> jet_speed_threshold) sustained across
              most of the pre-snap window, not returning to origin
    - return: player moves then comes back to near-original position
    - orbit:  player crosses the offensive midline
    - short:  brief, slow movement then settles (speed < jet threshold)
    - unknown: movement detected but doesn't fit above patterns
    """
    if not histories:
        return []

    snap_frame = los.snap_frame or 0
    all_xs = [
        x
        for h in histories.values()
        for x in h.xs
    ]
    mid_x = sum(all_xs) / len(all_xs) if all_xs else 640.0

    events: list[MotionEvent] = []

    for tid, history in histories.items():
        if offensive_track_ids is not None and tid not in offensive_track_ids:
            continue
        if len(history.positions) < 4:
            continue

        velocity = history.velocity_px_per_frame(window=8)
        if velocity < config.motion_speed_threshold:
            continue  # Not moving meaningfully

        net_lateral = history.net_lateral_displacement()
        direction = "unknown"
        if net_lateral > 5:
            direction = "left_to_right"
        elif net_lateral < -5:
            direction = "right_to_left"

        start_frame = history.frames[0]
        end_frame = history.frames[-1]
        start_x = history.xs[0]
        end_x = history.xs[-1]

        frames_before_snap = snap_frame - start_frame
        start_seconds_before_snap = frames_before_snap / fps if fps > 0 else 0.0

        speed_yards: float | None = None
        if los.pixels_per_yard is not None and fps > 0:
            speed_yards = (velocity * fps) / los.pixels_per_yard

        # Classify motion type
        returns_to_origin = abs(end_x - start_x) < 20.0 and len(history.xs) > 8
        crosses = history.crosses_midline(mid_x)
        fast = velocity >= config.jet_speed_threshold

        if fast and not returns_to_origin and not crosses:
            motion_type = "jet"
        elif returns_to_origin:
            motion_type = "return"
        elif crosses:
            motion_type = "orbit"
        elif velocity < config.jet_speed_threshold:
            motion_type = "short"
        else:
            motion_type = "unknown"

        events.append(
            MotionEvent(
                player_track_id=tid,
                direction=direction,
                start_frame=start_frame,
                start_seconds_before_snap=round(start_seconds_before_snap, 2),
                end_frame=end_frame,
                start_x=start_x,
                end_x=end_x,
                speed_px_per_frame=round(velocity, 3),
                speed_yards_per_second=round(speed_yards, 2) if speed_yards else None,
                motion_type=motion_type,
            )
        )

    return events
