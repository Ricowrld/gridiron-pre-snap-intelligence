from __future__ import annotations

import logging

import numpy as np

from app.vision.detector import Detection

logger = logging.getLogger(__name__)


def crop_jersey_region(frame: np.ndarray, bbox: tuple) -> np.ndarray:
    """Return the upper-third of a bounding box — roughly the jersey area."""
    x1, y1, x2, y2 = (int(v) for v in bbox)
    h = y2 - y1
    jersey_y2 = y1 + h // 3
    crop = frame[y1:jersey_y2, x1:x2]
    return crop


def mean_hsv(crop: np.ndarray) -> np.ndarray | None:
    """Return mean HSV colour of a crop, or None if the crop is empty."""
    if crop is None or crop.size == 0:
        return None
    try:
        import cv2
        hsv = cv2.cvtColor(crop, cv2.COLOR_BGR2HSV)
        return np.mean(hsv.reshape(-1, 3), axis=0)
    except Exception:  # noqa: BLE001
        return None


def assign_team_clusters(
    detections: list[Detection],
    frame: np.ndarray,
    n_clusters: int = 2,
) -> list[Detection]:
    """
    Cluster player detections into two teams using K-means on mean jersey HSV.
    Officials are excluded from clustering and left as team_cluster = -1.
    """
    players = [d for d in detections if d.class_name == "player"]
    if len(players) < n_clusters:
        for d in players:
            d.team_cluster = 0
        return detections

    colour_vectors: list[np.ndarray] = []
    valid_indices: list[int] = []

    for i, det in enumerate(players):
        crop = crop_jersey_region(frame, det.bbox_xyxy)
        hsv = mean_hsv(crop)
        if hsv is not None:
            colour_vectors.append(hsv)
            valid_indices.append(i)

    if len(colour_vectors) < n_clusters:
        for d in players:
            d.team_cluster = 0
        return detections

    try:
        from sklearn.cluster import KMeans
        X = np.stack(colour_vectors)
        km = KMeans(n_clusters=n_clusters, n_init=10, random_state=42)
        labels = km.fit_predict(X)
        for idx, label in zip(valid_indices, labels):
            players[idx].team_cluster = int(label)
    except Exception as exc:  # noqa: BLE001
        logger.warning("K-means team clustering failed: %s", exc)
        for d in players:
            d.team_cluster = 0

    return detections
