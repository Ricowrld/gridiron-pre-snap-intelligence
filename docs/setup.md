# Web setup guide

For the standalone executable, see the [Windows guide](../desktop/README.md).

## Prerequisites

- Python 3.11+
- Node.js 20+
- Docker + Docker Compose (optional but recommended)
- A YOLOv8 or YOLO11 `.pt` checkpoint
- FFmpeg (for video encoding)

## Model placement

Place your YOLO model at:
```
backend/models/yolo_presnap.pt
```

For MVP testing, a generic person-detection YOLOv8n checkpoint works.
For production accuracy, fine-tune on American football footage.

Download a YOLOv8n baseline:
```bash
python -c "from ultralytics import YOLO; YOLO('yolov8n.pt')"  # auto-downloads
cp ~/.config/Ultralytics/... backend/models/yolo_presnap.pt
```

## Docker (fastest start)

```bash
git clone https://github.com/Ricowrld/gridiron-pre-snap-intelligence.git
cd gridiron-pre-snap-intelligence
docker compose up --build
```

Visit http://localhost:3000 for the dashboard.

## Manual backend

```bash
cd backend
python -m venv .venv
source .venv/bin/activate  # Windows: .venv\Scripts\activate
pip install -e .
uvicorn app.main:app --reload --port 8000
```

## Manual frontend

```bash
cd frontend
npm install
echo "NEXT_PUBLIC_API_BASE=http://localhost:8000/api" > .env.local
npm run dev
```

## Workflow

1. Upload a sideline clip via the dashboard or API.
2. Include `snap_frame` in the initial analysis request to bound the pre-snap window. The calibration endpoint stores metadata for an existing play. It does not rerun the pipeline.
3. Retrieve results with `GET /api/plays/{play_id}/report`.
4. Download the annotated MP4 from the artifacts directory.

## GPU acceleration

Set `device = "cuda"` in `backend/app/core/config.py` and ensure
`torch` is installed with CUDA support:
```bash
pip install torch torchvision --index-url https://download.pytorch.org/whl/cu121
```
