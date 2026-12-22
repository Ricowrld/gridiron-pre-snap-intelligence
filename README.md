# Gridiron Pre-Snap Intelligence

> Review American football film, mark crowded fronts and estimate the defensive coverage before the snap.

[![Python 3.11+](https://img.shields.io/badge/python-3.11+-blue)](https://python.org) [![FastAPI](https://img.shields.io/badge/FastAPI-0.115-green)](https://fastapi.tiangolo.com) [![Next.js 14](https://img.shields.io/badge/Next.js-14-black)](https://nextjs.org) [![License: MIT](https://img.shields.io/badge/License-MIT-yellow)](LICENSE)

---

## Windows film room

The Windows app opens local film, supports independent tags for overlapping linemen, follows marks forward or backward, and estimates coverage from safety, corner and motion cues. You can open it without a model. The detector is an optional connection to the original API.

Build and launch in PowerShell 7 from the repository root on 64-bit Windows with .NET Framework 4.8.

```powershell
.\desktop\build.ps1 -Test
.\desktop\bin\Gridiron.exe
```

Open **Practice** for an editable rep. **D** adds a lineman on every click, including at an occupied position. **S** pins the snap. Use the right panel to review a coverage estimate and verify it after the snap.

See the [Windows guide](desktop/README.md) for tracking, calibration, limitations and shortcuts.

## Web architecture

```
┌──────────────────────────────────────────────────────────────┐
│  Next.js Dashboard (port 3000)                               │
│  Upload film · Calibrate LOS · Review results                │
└────────────────────┬─────────────────────────────────────────┘
                     │ HTTP / multipart
┌────────────────────▼─────────────────────────────────────────┐
│  FastAPI Backend (port 8000)                                  │
│  POST /api/plays/analyse                                      │
│  POST /api/plays/{id}/calibrate                               │
│  GET  /api/plays/{id}/report                                  │
└────┬──────────────────────────────────────────┬──────────────┘
     │                                          │
┌────▼──────────────┐                ┌──────────▼─────────────┐
│  Vision pipeline  │                │  Analysis engine       │
│  YOLOv8 detect    │                │  Formation classify    │
│  ByteTrack track  │                │  Motion detect         │
│  Team clustering  │                │  LOS calibration       │
└────┬──────────────┘                └──────────┬─────────────┘
     │                                          │
┌────▼──────────────────────────────────────────▼─────────────┐
│  Annotator + Report writer                                    │
│  Annotated MP4   ·   JSON play report   ·   SQLite store      │
└──────────────────────────────────────────────────────────────┘
```

---

## Features (MVP v0.1)

| Feature | Status |
|---|---|
| Player / ball / official detection (YOLOv8/YOLO11) | ✅ |
| ByteTrack stable ID tracking | ✅ |
| Manual LOS & snap calibration | ✅ |
| K-means team colour clustering | ✅ |
| Formation classification: 2x2, 3x1/trips, bunch, empty, condensed | ✅ |
| Pre-snap motion detection: jet, return, orbit, short, unknown | ✅ |
| Receiver alignment (side, split, on/off-line) | ✅ |
| Possible-flag alerts (never official rulings) | ✅ |
| Annotated MP4 + JSON report export | ✅ |
| Next.js upload & review dashboard | ✅ |
| Docker compose local deployment | ✅ |

---

## Web quick start

### 1 — Clone and enter

```bash
git clone https://github.com/Ricowrld/gridiron-pre-snap-intelligence.git
cd gridiron-pre-snap-intelligence
```

### 2 — Add a YOLO model

Place a YOLOv8 or YOLO11 `.pt` checkpoint at `backend/models/yolo_presnap.pt`.
A generic sports-person detection checkpoint works for the MVP.
Fine-tune on American football footage for best results.

### 3 — Docker (recommended)

```bash
docker compose up --build
```

- API: http://localhost:8000/docs
- Dashboard: http://localhost:3000

### 4 — Backend only (dev)

```bash
cd backend
python -m venv .venv && source .venv/bin/activate   # Windows: .venv\Scripts\activate
pip install -e .
uvicorn app.main:app --reload --port 8000
```

### 5 — Frontend only (dev)

```bash
cd frontend
npm install
npm run dev
```

---

## API reference

### POST `/api/plays/analyse`
Upload a clip and run the pre-snap pipeline. Optionally include a zero-based `snap_frame` form value. Analysis samples up to eight seconds through that frame. The response includes `player_samples` with track ID, source frame and normalized foot coordinates for the desktop editor.

```bash
curl -X POST http://localhost:8000/api/plays/analyse \
  -F "video=@my_clip.mp4" -F "snap_frame=142"
```

### POST `/api/plays/{play_id}/calibrate`
Store manual LOS y-coordinate and snap frame number.

```bash
curl -X POST http://localhost:8000/api/plays/play_abc123/calibrate \
  -H 'Content-Type: application/json' \
  -d '{"los_y_pixel": 480, "snap_frame": 142, "end_frame": 290}'
```

### GET `/api/plays/{play_id}/report`
Fetch stored JSON report.

---

## Output format

```json
{
  "play_id": "game_01_play_07",
  "snap_frame": 142,
  "formation": { "label": "3x1_trips", "confidence": 0.84 },
  "target_receiver": {
    "track_id": 12,
    "alignment": "inside_trips_right",
    "on_line_estimate": false,
    "motion": "jet_motion"
  },
  "motion_event": {
    "player_track_id": 12,
    "direction": "right_to_left",
    "start_seconds_before_snap": 2.3,
    "speed_yards_per_second": 4.8,
    "motion_type": "jet"
  },
  "alerts": [
    {
      "type": "possible_illegal_motion",
      "confidence": 0.63,
      "requires_human_review": true
    }
  ]
}
```

---

## Limitations (MVP)

- Single sideline camera angle only
- No jersey-number OCR or roster identification
- No post-snap route recognition
- No broadcast film support (camera cuts break tracking)
- **All alerts are possible flags for human review — never official rulings**
- Formation and motion labels degrade at poor camera angles or heavy occlusion

---

## Evaluation metrics

| Metric | Target |
|---|---|
| Player detection mAP@0.5 | ≥ 0.80 |
| MOTA (multi-object tracking) | ≥ 0.65 |
| IDF1 (identity consistency) | ≥ 0.70 |
| Formation accuracy (labeled clips) | ≥ 0.75 |
| Snap-frame error | ≤ 3 frames |

---

## Roadmap

- [ ] Fine-tune YOLO on football-specific data
- [ ] Jersey-number OCR for roster linkage
- [ ] Multiple camera angle support
- [ ] Personnel grouping (11/12/21 etc.)
- [ ] Route recognition (post-snap)
- [ ] Coach/player annotation review workflow
