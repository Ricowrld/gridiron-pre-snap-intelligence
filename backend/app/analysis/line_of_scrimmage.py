from __future__ import annotations

from dataclasses import dataclass


@dataclass
class LOSCalibration:
    """
    Manual-assisted line of scrimmage calibration.
    los_y_pixel: the vertical pixel coordinate of the LOS on the frame.
    snap_frame: the frame index the snap occurs.
    end_frame: the frame index the play ends (optional).
    pixels_per_yard: calibrated conversion factor (optional, improves speed estimates).
    """
    los_y_pixel: float | None = None
    snap_frame: int | None = None
    end_frame: int | None = None
    pixels_per_yard: float | None = None
    mode: str = "manual_assisted"

    @property
    def is_ready(self) -> bool:
        return self.los_y_pixel is not None and self.snap_frame is not None

    def side_of_los(self, y_pixel: float) -> str:
        """
        Return which side of the LOS a y-pixel coordinate is on.
        Assumes standard sideline view where lower y = further down-field.
        """
        if self.los_y_pixel is None:
            return "unknown"
        return "offense_side" if y_pixel > self.los_y_pixel else "defense_side"

    def pixels_to_yards(self, px: float) -> float | None:
        if self.pixels_per_yard is None:
            return None
        return px / self.pixels_per_yard
