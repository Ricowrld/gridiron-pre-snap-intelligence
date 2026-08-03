# Architecture

## System diagram

```mermaid
flowchart LR
    subgraph Client
        A[Next.js Dashboard]
    end
    subgraph API [FastAPI :8000]
        B[POST /plays/analyse]
        C[POST /plays/id/calibrate]
        D[GET /plays/id/report]
    end
    subgraph Vision
        E[YOLOv8 Detector]
        F[ByteTrack Tracker]
        G[K-means Team Clustering]
    end
    subgraph Analysis
        H[LOS Calibration]
        I[Formation Classifier]
        J[Motion Detector]
        K[Alert Generator]
    end
    subgraph Output
        L[Annotated MP4]
        M[JSON Report]
    end
    A -->|upload MP4| B
    A -->|LOS + snap coords| C
    B --> E --> F --> G
    G --> I
    G --> J
    H --> I
    H --> J
    J --> K
    I --> L
    J --> L
    K --> M
    I --> M
    D --> A
```

## Module responsibilities

| Module | Responsibility |
|---|---|
| `vision/detector.py` | Wraps YOLOv8/YOLO11. Returns `Detection` objects per frame. |
| `vision/tracker.py` | Wraps Supervision ByteTrack. Assigns stable `track_id`. |
| `vision/team_clustering.py` | K-means on jersey HSV crops to cluster offense vs. defense. |
| `analysis/line_of_scrimmage.py` | Stores manual LOS calibration; provides pixel→yard conversion. |
| `analysis/formation.py` | Rule-based classifier: 2x2, 3x1, bunch, empty, condensed. |
| `analysis/motion.py` | Tracks velocity and direction per player; classifies jet/return/orbit/short. |
| `analysis/alerts.py` | Produces possible flag alerts from motion and formation data. |
| `video/annotator.py` | OpenCV overlay: bounding boxes, IDs, motion trails, LOS, formation label. |
| `services/pipeline.py` | Orchestrates all modules; writes report JSON and annotated video. |

## MVP constraints

- **Single sideline camera only.** Multi-angle support is deferred.
- **Manual LOS and snap calibration.** Automatic detection is unreliable at MVP fidelity.
- **No jersey-number OCR.** Track IDs are numeric and frame-stable but not roster-linked.
- **All alerts require human review.** They are never official rulings.
