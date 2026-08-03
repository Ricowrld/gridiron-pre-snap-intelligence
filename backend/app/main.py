from __future__ import annotations

import logging

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware

from app.api.routes.health import router as health_router
from app.api.routes.plays import router as plays_router

logging.basicConfig(level=logging.INFO)

app = FastAPI(
    title="Gridiron Pre-Snap Intelligence API",
    version="0.1.0",
    description="Computer-vision backend for analysing American-football sideline film before the snap.",
)

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(health_router, prefix="/api")
app.include_router(plays_router, prefix="/api")
