from pydantic import BaseModel, Field


class FormationResult(BaseModel):
    label: str
    confidence: float


class MotionEvent(BaseModel):
    player_track_id: int | None = None
    direction: str | None = None
    start_seconds_before_snap: float | None = None
    speed_yards_per_second: float | None = None
    motion_type: str | None = None


class AlertItem(BaseModel):
    type: str
    confidence: float
    requires_human_review: bool = True


class TargetReceiverResult(BaseModel):
    track_id: int | None = None
    alignment: str | None = None
    on_line_estimate: bool | None = None
    motion: str | None = None


class CalibrationRequest(BaseModel):
    los_y_pixel: float | None = None
    snap_frame: int | None = None
    end_frame: int | None = None
    pixels_per_yard: float | None = None


class PlayerSample(BaseModel):
    """Normalized bottom centre of a tracked player box on a source frame."""

    track_id: int
    frame: int = Field(ge=0)
    x: float = Field(ge=0, le=1)
    y: float = Field(ge=0, le=1)


class PlayAnalysisResponse(BaseModel):
    play_id: str
    snap_frame: int | None = None
    formation: FormationResult
    target_receiver: TargetReceiverResult
    motion_event: MotionEvent
    alerts: list[AlertItem]
    player_samples: list[PlayerSample] = Field(default_factory=list)
    report_path: str | None = None
    annotated_video_path: str | None = None
