from __future__ import annotations

import json
import logging
from pathlib import Path

from fastapi import APIRouter, File, Form, HTTPException, UploadFile

from app.core.config import ARTIFACT_DIR
from app.schemas.play import CalibrationRequest, PlayAnalysisResponse
from app.services.pipeline import analyse_uploaded_clip

logger = logging.getLogger(__name__)
router = APIRouter(prefix="/plays", tags=["plays"])


@router.post("/analyse", response_model=PlayAnalysisResponse)
async def analyse_play(
    video: UploadFile = File(...),
    target_wr_track_id: int | None = Form(default=None),
    snap_frame: int | None = Form(default=None, ge=0),
):
    return await analyse_uploaded_clip(video, target_wr_track_id, snap_frame)


@router.post("/{play_id}/calibrate")
async def store_calibration(play_id: str, body: CalibrationRequest):
    cal_path = ARTIFACT_DIR / f"{play_id}_calibration.json"
    cal_path.write_text(body.model_dump_json(), encoding="utf-8")
    return {"status": "calibration stored", "play_id": play_id}


@router.get("/{play_id}/report", response_model=PlayAnalysisResponse)
async def get_report(play_id: str):
    report_path = ARTIFACT_DIR / f"{play_id}.json"
    if not report_path.exists():
        raise HTTPException(status_code=404, detail=f"No report found for {play_id}")
    return json.loads(report_path.read_text())
