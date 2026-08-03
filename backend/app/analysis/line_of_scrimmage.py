def estimate_line_of_scrimmage(manual_points, detections):
    return {
        "mode": "manual_assisted",
        "line": manual_points,
        "confidence": 0.95 if manual_points else 0.0,
    }
