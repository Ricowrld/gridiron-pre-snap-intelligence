# Architecture

```mermaid
flowchart LR
    A[Upload sideline clip] --> B[FastAPI ingestion]
    B --> C[Manual calibration UI]
    C --> D[YOLO detection]
    D --> E[ByteTrack tracking]
    E --> F[Pre-snap analysis engine]
    F --> G[Annotated video renderer]
    F --> H[JSON report exporter]
    H --> I[Next.js dashboard review]
```

## Notes
- Single sideline camera angle for MVP reliability.
- Manual line-of-scrimmage and snap confirmation are intentional MVP constraints.
- All possible flag alerts require human review and are never official rulings.
