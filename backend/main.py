import logging
import os
from contextlib import asynccontextmanager
from pathlib import Path

from fastapi import FastAPI, File, HTTPException, Response, UploadFile
from fastapi.concurrency import run_in_threadpool
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel

from services.vision import FoodVisionService, InvalidImageError

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger("ar_pet_vision")

BASE_DIR = Path(__file__).resolve().parent
MODEL_PATH = os.getenv("VISION_MODEL_PATH", str(BASE_DIR / "models" / "yolov8n.onnx"))
MAX_IMAGE_BYTES = 5 * 1024 * 1024  # 5MB

vision_service = FoodVisionService(model_path=MODEL_PATH)


@asynccontextmanager
async def lifespan(_app: FastAPI):
    try:
        vision_service.load()
        logger.info(
            "Loaded ONNX model '%s' | input=%s | output=%s",
            vision_service.model_name,
            vision_service.input_shape,
            vision_service.output_shape,
        )
    except Exception as exc:
        logger.exception("Failed to load ONNX model at startup: %s", exc)
    yield


app = FastAPI(
    title="AR Smart Sparrow Pet - YOLOv8n ONNX Vision Backend",
    version="2.0.0",
    description="Self-contained Deep Learning Vision API (YOLOv8n ONNX CPU) cho AR Smart Sparrow Pet",
    lifespan=lifespan,
)

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=False,
    allow_methods=["*"],
    allow_headers=["*"],
)


class HealthResponse(BaseModel):
    status: str
    model: str
    vision_ready: bool


class VisionResponse(BaseModel):
    found: bool
    food_item: str
    food_label_vi: str
    confidence: float
    hunger_restore: int
    mood_bonus: int
    coin_bonus: int
    animation: str
    eyes: str
    message: str


@app.get("/")
def root():
    return {
        "status": "online",
        "service": "AR Smart Sparrow Pet - YOLOv8n ONNX Vision Backend",
        "model": vision_service.model_name,
        "vision_ready": vision_service.is_ready,
        "endpoints": {
            "health": "/health",
            "vision": "/api/v1/vision",
            "docs": "/docs",
        },
    }


@app.get("/health", response_model=HealthResponse)
def health(response: Response):
    if not vision_service.is_ready:
        response.status_code = 503
    return HealthResponse(
        status="ok" if vision_service.is_ready else "degraded",
        model=vision_service.model_name,
        vision_ready=vision_service.is_ready,
    )


@app.post("/api/v1/vision", response_model=VisionResponse)
async def detect_food(file: UploadFile = File(...)):
    if not vision_service.is_ready:
        raise HTTPException(
            status_code=503,
            detail="Model nhận diện YOLOv8n ONNX chưa sẵn sàng.",
        )

    image_bytes = await file.read(MAX_IMAGE_BYTES + 1)
    if not image_bytes:
        raise HTTPException(status_code=400, detail="File ảnh tải lên đang rỗng.")

    if len(image_bytes) > MAX_IMAGE_BYTES:
        raise HTTPException(
            status_code=400,
            detail="Kích thước ảnh vượt quá giới hạn tối đa 5MB.",
        )

    try:
        result = await run_in_threadpool(vision_service.predict, image_bytes)
        return VisionResponse(**result)
    except InvalidImageError as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Unexpected error during vision inference: %s", exc)
        raise HTTPException(
            status_code=500,
            detail="Lỗi xử lý nhận diện ảnh nội bộ.",
        ) from exc


if __name__ == "__main__":
    import uvicorn

    port = int(os.getenv("PORT", "8000"))
    uvicorn.run("main:app", host="0.0.0.0", port=port)
