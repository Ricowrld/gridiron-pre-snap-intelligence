from pathlib import Path
import shutil
import uuid

from fastapi import UploadFile

from app.schemas.play import (
    AlertItem,
    FormationResult,
    MotionEvent,
    PlayAnalysisResponse,
    TargetReceiverResult,
)

ARTIFACT_DIR = Path("/artifacts")
ARTIFACT_DIR.mkdir(parents=True, exist_ok=True)


async def analyse_uploaded_clip(video: UploadFile) -> PlayAnalysisResponse:
    play_id = f"play_{uuid.uuid4().hex[:8]}"
    clip_path = ARTIFACT_DIR / f"{play_id}_{video.filename}"
    with clip_path.open("wb") as buffer:
        shutil.copyfileobj(video.file, buffer)

    report_path = ARTIFACT_DIR / f"{play_id}.json"
    annotated_path = ARTIFACT_DIR / f"{play_id}_annotated.mp4"

    response = PlayAnalysisResponse(
        play_id=play_id,
        formation=FormationResult(label="unknown", confidence=0.0),
        target_receiver=TargetReceiverResult(),
        motion_event=MotionEvent(motion_type="unknown"),
        alerts=[
            AlertItem(
                type="possible_illegal_motion",
                confidence=0.15,
                requires_human_review=True,
            )
        ],
        report_path=str(report_path),
        annotated_video_path=str(annotated_path),
    )

    report_path.write_text(response.model_dump_json(indent=2), encoding="utf-8")
    annotated_path.write_bytes(b"")
    return response
