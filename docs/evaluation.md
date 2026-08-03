# Evaluation plan

## Core metrics
- Detection mAP for player, referee, football
- MOTA / IDF1 for tracking stability on pre-snap windows
- Snap-frame error in frames
- Formation classification accuracy on labeled clips
- Motion-event precision and recall for jet, return, orbit, short
- Review usefulness score from coach or player feedback

## Reliability principles
- Prefer explainable overlays over hidden classifications
- Default to unknown when confidence is low
- Treat officiating-related output only as possible alerts
