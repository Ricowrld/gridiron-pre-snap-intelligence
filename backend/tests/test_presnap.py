import json
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np

from app.analysis.motion import TrackHistory
from app.core.config import TrackingConfig
from app.services import pipeline
from app.vision.detector import Detection
from app.vision.tracker import ByteTrackWrapper


def player(x, frame=0):
    return Detection(frame, 0, "player", 0.95, (x, 10, x + 20, 60))


class TrackingTests(unittest.TestCase):
    def setUp(self):
        with patch.object(ByteTrackWrapper, "_load_tracker"):
            self.tracker = ByteTrackWrapper(TrackingConfig(frame_rate=10))

    def test_reordered_filtered_rows_and_ndarray_ids(self):
        def track(batch):
            self.assertEqual(batch.data["source_row"].tolist(), [0, 1, 2])
            return SimpleNamespace(tracker_id=np.array([32, 18]), data={"source_row": np.array([2, 0])})
        self.tracker._tracker = SimpleNamespace(update_with_detections=track)
        with patch.dict(sys.modules, supervision=SimpleNamespace(Detections=SimpleNamespace)):
            boxes = self.tracker.update([player(10), player(13), player(16)], None)
        self.assertEqual([d.track_id for d in boxes], [18, None, 32])

    def test_overlap_then_split(self):
        a, b = self.tracker.update([player(10), player(24)], None)
        self.assertNotEqual(a.track_id, b.track_id)
        merged, = self.tracker.update([player(17)], None)
        self.assertIsNone(merged.track_id)
        self.tracker.update([], None)
        right, left = self.tracker.update([player(25), player(11)], None)
        self.assertEqual((left.track_id, right.track_id), (a.track_id, b.track_id))

    def test_missing_tracks_expire(self):
        first, = self.tracker.update([player(15)], None)
        for _ in range(6):
            self.tracker.update([], None)
        later, = self.tracker.update([player(15)], None)
        self.assertNotEqual(first.track_id, later.track_id)

    def test_motion_velocities_use_source_frames(self):
        t = TrackHistory(5, [(10, 25, 12), (15, 40, 12), (20, 55, 12)])
        self.assertEqual(t.velocity_px_per_frame(), 3)


class FakeCapture:
    def __init__(self, path):
        self.i = 0

    def get(self, key):
        return 30

    def read(self):
        self.i += 1
        return self.i <= 400, np.zeros((100, 200, 3), np.uint8)

    def set(self, key, value):
        self.i = value
        return True

    def release(self):
        pass


class PipelineTests(unittest.TestCase):
    def run_clip(self, snap):
        cv = SimpleNamespace(VideoCapture=FakeCapture, CAP_PROP_FPS=5, CAP_PROP_POS_FRAMES=1)
        detector = SimpleNamespace(infer=lambda img, i: [player(30, i)])
        with tempfile.TemporaryDirectory() as tmp, patch.dict(sys.modules, cv2=cv), \
                patch.object(pipeline, "ARTIFACT_DIR", Path(tmp)), \
                patch.object(pipeline, "Detector", return_value=detector), \
                patch.object(ByteTrackWrapper, "_load_tracker"), \
                patch.object(pipeline, "render_annotated_video"):
            resp = pipeline.run_pipeline(Path("test.mp4"), "rep", snap_frame=snap)
            data = json.loads((Path(tmp) / "rep.json").read_text())
            self.assertEqual(data["snap_frame"], snap)
            self.assertEqual(len(data["player_samples"]), len(resp.player_samples))
            return data["player_samples"]

    def test_late_snap_and_normalized_foot_positions(self):
        samples = self.run_clip(301)
        self.assertEqual((samples[0]["frame"], samples[-1]["frame"]), (61, 301))
        self.assertEqual((samples[-1]["x"], samples[-1]["y"]), (0.2, 0.6))
        self.assertEqual(len(set(s["track_id"] for s in samples)), 1)

    def test_zero_snap_excludes_later_frames(self):
        self.assertEqual([k["frame"] for k in self.run_clip(0)], [0])


if __name__ == "__main__":
    unittest.main()
