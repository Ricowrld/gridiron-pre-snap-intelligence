from __future__ import annotations

import logging
from pathlib import Path
from typing import Any

import numpy as np

from app.vision.detector import Detection
from app.analysis.motion import MotionEvent, TrackHistory
from app.analysis.formation import FormationResult
from app.analysis.line_of_scrimmage import LOSCalibration

logger = logging.getLogger(__name__)

# Colour palette per team cluster and special roles
COLOURS: dict[str, tuple[int, int, int]] = {
    "team_0": (0, 200, 100),   # Offense → green
    "team_1": (0, 100, 220),   # Defense → blue
    "ball": (0, 220, 255),
    "official": (200, 200, 0),
    "unknown": (180, 180, 180),
    "motion_trail": (255, 140, 0),
    "los": (255, 255, 255),
    "snap_marker": (255, 50, 50),
}


def draw_frame(
    frame: np.ndarray,
    detections: list[Detection],
    histories: dict[int, TrackHistory],
    motion_events: list[MotionEvent],
    formation: FormationResult,
    los: LOSCalibration,
    current_frame_index: int,
) -> np.ndarray:
    try:
        import cv2
    except ImportError:
        logger.error("OpenCV not installed — cannot annotate frame.")
        return frame

    out = frame.copy()
    h, w = out.shape[:2]

    # Draw line of scrimmage
    if los.los_y_pixel is not None:
        los_y = int(los.los_y_pixel)
        cv2.line(out, (0, los_y), (w, los_y), COLOURS["los"], 2)
        cv2.putText(out, "LOS", (10, los_y - 6),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.5, COLOURS["los"], 1)

    # Draw snap marker
    if los.snap_frame is not None and current_frame_index == los.snap_frame:
        cv2.putText(out, "SNAP", (w // 2 - 40, 40),
                    cv2.FONT_HERSHEY_SIMPLEX, 1.2, COLOURS["snap_marker"], 2)

    # Draw motion trails
    moving_ids = {e.player_track_id for e in motion_events}
    for tid, hist in histories.items():
        if tid not in moving_ids:
            continue
        recent_pos = [
            (int(x), int(y))
            for (f, x, y) in hist.positions
            if f <= current_frame_index
        ][-20:]  # last 20 positions
        for i in range(1, len(recent_pos)):
            alpha = i / len(recent_pos)
            colour = tuple(int(c * alpha) for c in COLOURS["motion_trail"])
            cv2.line(out, recent_pos[i - 1], recent_pos[i], colour, 2)

    # Draw detections
    for det in detections:
        x1, y1, x2, y2 = (int(v) for v in det.bbox_xyxy)
        if det.class_name == "ball":
            colour = COLOURS["ball"]
        elif det.class_name == "official":
            colour = COLOURS["official"]
        elif det.team_cluster == 0:
            colour = COLOURS["team_0"]
        elif det.team_cluster == 1:
            colour = COLOURS["team_1"]
        else:
            colour = COLOURS["unknown"]

        cv2.rectangle(out, (x1, y1), (x2, y2), colour, 2)
        label = f"ID:{det.track_id}" if det.track_id is not None else det.class_name
        cv2.putText(out, label, (x1, y1 - 4),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.45, colour, 1)

    # Formation label overlay
    if formation.label != "unknown":
        text = f"Formation: {formation.label} ({formation.confidence:.0%})"
        cv2.putText(out, text, (10, h - 20),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)

    return out


def render_annotated_video(
    input_path: Path,
    output_path: Path,
    all_frame_detections: list[list[Detection]],
    histories: dict[int, TrackHistory],
    motion_events: list[MotionEvent],
    formation: FormationResult,
    los: LOSCalibration,
) -> Path:
    try:
        import cv2
    except ImportError:
        logger.error("OpenCV not available — skipping video render.")
        output_path.write_bytes(b"")
        return output_path

    cap = cv2.VideoCapture(str(input_path))
    fps = cap.get(cv2.CAP_PROP_FPS) or 30.0
    w = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
    h = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))

    fourcc = cv2.VideoWriter_fourcc(*"mp4v")
    writer = cv2.VideoWriter(str(output_path), fourcc, fps, (w, h))

    # Build a frame_index → detections lookup
    frame_det_map: dict[int, list[Detection]] = {}
    for dets in all_frame_detections:
        for det in dets:
            frame_det_map.setdefault(det.frame_index, []).append(det)

    frame_idx = 0
    while True:
        ret, frame = cap.read()
        if not ret:
            break
        dets = frame_det_map.get(frame_idx, [])
        annotated = draw_frame(
            frame, dets, histories, motion_events,
            formation, los, frame_idx,
        )
        writer.write(annotated)
        frame_idx += 1

    cap.release()
    writer.release()
    logger.info("Annotated video written to %s", output_path)
    return output_path
