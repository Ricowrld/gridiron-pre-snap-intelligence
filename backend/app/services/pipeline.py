from __future__ import annotations

import json
import logging
import uuid
from pathlib import Path

from app.core.config import DetectionConfig, TrackingConfig, AnalysisConfig, ARTIFACT_DIR
from app.schemas.play import (
    AlertItem,
    FormationResult as FormationSchema,
    MotionEvent as MotionSchema,
    PlayAnalysisResponse,
    PlayerSample,
    TargetReceiverResult,
)
from app.vision.detector import Detector
from app.vision.tracker import ByteTrackWrapper
from app.vision.team_clustering import assign_team_clusters
from app.analysis.line_of_scrimmage import LOSCalibration
from app.analysis.formation import classify_formation
from app.analysis.motion import build_track_histories, detect_motion_events
from app.analysis.alerts import generate_possible_alerts
from app.video.annotator import render_annotated_video

logger = logging.getLogger(__name__)

ARTIFACT_DIR.mkdir(parents=True, exist_ok=True)


def _load_los(play_id: str) -> LOSCalibration:
    """Load stored LOS calibration if the user submitted one; else return empty."""
    cal_path = ARTIFACT_DIR / f"{play_id}_calibration.json"
    if cal_path.exists():
        try:
            data = json.loads(cal_path.read_text())
            return LOSCalibration(**data)
        except Exception as exc:  # noqa: BLE001
            logger.warning("Failed to load calibration for %s: %s", play_id, exc)
    return LOSCalibration()


def run_pipeline(
    clip_path: Path,
    play_id: str,
    target_wr_track_id: int | None = None,
    snap_frame: int | None = None,
) -> PlayAnalysisResponse:
    det_cfg = DetectionConfig()
    trk_cfg = TrackingConfig()
    ana_cfg = AnalysisConfig()

    los = _load_los(play_id)
    detector = Detector(det_cfg)
    if snap_frame is not None:
        los.snap_frame = snap_frame

    try:
        import cv2
        cap = cv2.VideoCapture(str(clip_path))
        fps = cap.get(cv2.CAP_PROP_FPS) or 30.0
    except ImportError:
        logger.error("OpenCV not installed.")
        return _empty_response(play_id)

    all_frame_detections: list[list] = []
    samples: list[PlayerSample] = []
    sample_rate = max(1, round(fps / ana_cfg.fps_sample_rate))
    trk_cfg.frame_rate = max(1, round(fps / sample_rate))
    tracker = ByteTrackWrapper(trk_cfg)
    window = int(fps * ana_cfg.max_presnap_seconds)
    # The snap is inclusive. A snap at frame zero is a legitimate calibration.
    end_frame = los.snap_frame if los.snap_frame is not None else window
    if los.end_frame is not None:
        end_frame = min(end_frame, los.end_frame)
    frame_idx = max(0, end_frame - window)
    try:
        if frame_idx and not cap.set(cv2.CAP_PROP_POS_FRAMES, frame_idx):
            for _ in range(frame_idx):
                if not cap.grab():
                    break
        while frame_idx <= end_frame:
            ret, frame = cap.read()
            if not ret:
                break
            if (end_frame - frame_idx) % sample_rate == 0 or frame_idx == 0:
                raw_dets = detector.infer(frame, frame_idx)
                tracked_dets = tracker.update(raw_dets, frame)
                enriched_dets = assign_team_clusters(tracked_dets, frame)
                all_frame_detections.append(enriched_dets)
                height, width = frame.shape[:2]
                for det in enriched_dets:
                    if det.class_name == "player" and det.track_id is not None:
                        samples.append(PlayerSample(
                            track_id=det.track_id, frame=frame_idx,
                            x=min(1.0, max(0.0, det.cx / width)),
                            y=min(1.0, max(0.0, det.foot_y / height)),
                        ))
            frame_idx += 1
    finally:
        cap.release()

    # Build track histories from all sampled frames
    histories = build_track_histories(all_frame_detections)

    # Existing offense heuristic for the web report. The desktop does not
    # use team-cluster counts to infer a defensive shell.
    team_counts: dict[int, int] = {0: 0, 1: 0}
    for frame_dets in all_frame_detections:
        for det in frame_dets:
            if det.team_cluster in (0, 1) and det.track_id is not None:
                team_counts[det.team_cluster] = team_counts.get(det.team_cluster, 0) + 1
    # Heuristic: more players → offense (both teams have 11, so this is approximate)
    offense_cluster = max(team_counts, key=lambda k: team_counts[k]) if team_counts else 0

    # Collect most recent frame's offensive players for formation analysis
    last_dets = all_frame_detections[-1] if all_frame_detections else []
    offensive_players = [
        d for d in last_dets
        if d.class_name == "player" and d.team_cluster == offense_cluster
    ]
    offensive_ids = {d.track_id for d in offensive_players if d.track_id is not None}

    formation = classify_formation(offensive_players, los, ana_cfg)
    motion_events = detect_motion_events(histories, los, fps, ana_cfg, offensive_ids)
    alerts = generate_possible_alerts(formation, motion_events, los.snap_frame, fps)

    # Annotated video
    annotated_path = ARTIFACT_DIR / f"{play_id}_annotated.mp4"
    try:
        render_annotated_video(
            clip_path, annotated_path, all_frame_detections,
            histories, motion_events, formation, los,
        )
    except Exception as exc:  # noqa: BLE001
        logger.error("Annotator failed: %s", exc)
        annotated_path.write_bytes(b"")

    # Build target receiver result
    target_wr = _build_target_wr(target_wr_track_id, formation, motion_events)

    # Select primary motion event
    primary_motion = motion_events[0] if motion_events else None

    response = PlayAnalysisResponse(
        play_id=play_id,
        snap_frame=los.snap_frame,
        player_samples=samples,
        formation=FormationSchema(
            label=formation.label,
            confidence=round(formation.confidence, 3),
        ),
        target_receiver=target_wr,
        motion_event=MotionSchema(
            player_track_id=primary_motion.player_track_id if primary_motion else None,
            direction=primary_motion.direction if primary_motion else None,
            start_seconds_before_snap=primary_motion.start_seconds_before_snap if primary_motion else None,
            speed_yards_per_second=primary_motion.speed_yards_per_second if primary_motion else None,
            motion_type=primary_motion.motion_type if primary_motion else "unknown",
        ),
        alerts=[
            AlertItem(
                type=a.type,
                confidence=round(a.confidence, 3),
                requires_human_review=a.requires_human_review,
            )
            for a in alerts
        ],
        report_path=str(ARTIFACT_DIR / f"{play_id}.json"),
        annotated_video_path=str(annotated_path),
    )

    report_path = ARTIFACT_DIR / f"{play_id}.json"
    report_path.write_text(response.model_dump_json(indent=2), encoding="utf-8")
    logger.info("Report written to %s", report_path)

    return response


def _build_target_wr(
    wr_track_id: int | None,
    formation,
    motion_events: list,
) -> TargetReceiverResult:
    if wr_track_id is None and not formation.receiver_alignments:
        return TargetReceiverResult()

    # Use supplied WR ID, or fall back to first detected motion player
    tid = wr_track_id
    if tid is None and motion_events:
        tid = motion_events[0].player_track_id

    alignment_str = None
    on_line = None
    for a in formation.receiver_alignments:
        if a.track_id == tid:
            alignment_str = f"{_position_name(a.position_index)}_{a.side}"
            on_line = a.on_line_estimate
            break

    motion_str = None
    for e in motion_events:
        if e.player_track_id == tid:
            motion_str = f"{e.motion_type}_motion"
            break

    return TargetReceiverResult(
        track_id=tid,
        alignment=alignment_str,
        on_line_estimate=on_line,
        motion=motion_str,
    )


def _position_name(index: int) -> str:
    names = ["outside", "slot", "inside_slot", "h_back", "inner"]
    return names[min(index, len(names) - 1)]


def _empty_response(play_id: str) -> PlayAnalysisResponse:
    return PlayAnalysisResponse(
        play_id=play_id,
        formation=FormationSchema(label="unknown", confidence=0.0),
        target_receiver=TargetReceiverResult(),
        motion_event=MotionSchema(motion_type="unknown"),
        alerts=[],
    )


async def analyse_uploaded_clip(
    video, target_wr_track_id: int | None = None, snap_frame: int | None = None,
) -> PlayAnalysisResponse:
    import shutil
    play_id = f"play_{uuid.uuid4().hex[:8]}"
    suffix = Path(video.filename or "").suffix.lower()
    if suffix not in {".mp4", ".mov", ".m4v", ".avi", ".wmv", ".mkv"}:
        suffix = ".mp4"
    clip_path = ARTIFACT_DIR / f"{play_id}_film{suffix}"
    with clip_path.open("wb") as buffer:
        shutil.copyfileobj(video.file, buffer)
    return run_pipeline(clip_path, play_id, target_wr_track_id, snap_frame)
