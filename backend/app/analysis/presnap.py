class PreSnapAnalyzer:
    def detect_snap_frame(self, frame_window):
        return None

    def classify_formation(self, player_tracks):
        return {"label": "unknown", "confidence": 0.0}

    def detect_motion(self, player_tracks, snap_frame):
        return []

    def generate_possible_alerts(self, player_tracks, motion_events):
        return []
