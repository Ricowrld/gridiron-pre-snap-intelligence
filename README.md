# Gridiron Pre-Snap Intelligence

Computer-vision MVP for analysing American-football sideline film before the snap.

## MVP capabilities
- Detect and track players, ball, and officials
- Manual-assisted line of scrimmage and snap calibration
- Offensive formation classification: 2x2, 3x1/trips, bunch, empty, condensed
- Pre-snap motion detection: jet, return, orbit, short, unknown
- Possible alert generation: illegal motion, illegal shift, illegal formation (never official rulings)
- Annotated video export and structured JSON reports
- FastAPI backend and Next.js review dashboard

## Tech stack
- Python, FastAPI, OpenCV, YOLO, ByteTrack, NumPy, scikit-learn
- Next.js, TypeScript, Tailwind CSS
- SQLite for MVP metadata
- Docker for local deployment

## Status
Initial scaffold for MVP public version.
