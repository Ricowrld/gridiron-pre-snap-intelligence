from fastapi import APIRouter, File, UploadFile

from app.schemas.play import PlayAnalysisResponse
from app.services.pipeline import analyse_uploaded_clip

router = APIRouter(prefix="/plays", tags=["plays"])


@router.post("/analyse", response_model=PlayAnalysisResponse)
async def analyse_play(video: UploadFile = File(...)):
    return await analyse_uploaded_clip(video)
