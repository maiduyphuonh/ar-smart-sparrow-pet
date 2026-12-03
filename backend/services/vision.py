import io
import os
from dataclasses import dataclass
from typing import Any, Dict, List, Tuple

import numpy as np
import onnxruntime as ort
from PIL import Image, ImageOps, UnidentifiedImageError

# Chặn ảnh decompression bomb làm cạn RAM container CPU (giới hạn ~25MP)
Image.MAX_IMAGE_PIXELS = 25_000_000


class InvalidImageError(ValueError):
    """Raised when uploaded bytes cannot be decoded as a valid image."""


@dataclass(frozen=True)
class FoodMetadata:
    food_item: str
    food_label_vi: str
    hunger_restore: int
    mood_bonus: int
    coin_bonus: int
    animation: str
    eyes: str
    message: str


# 7 nhóm đồ ăn / đồ uống theo COCO 80-class IDs (khớp docs/ARCHITECTURE.md)
COCO_FOOD_CATALOG: Dict[int, FoodMetadata] = {
    47: FoodMetadata(
        food_item="apple",
        food_label_vi="Quả táo",
        hunger_restore=20,
        mood_bonus=10,
        coin_bonus=5,
        animation="Eat",
        eyes="Eyes_Excited",
        message="Chíp chíp! Quả táo ngon quá!",
    ),
    46: FoodMetadata(
        food_item="banana",
        food_label_vi="Quả chuối",
        hunger_restore=15,
        mood_bonus=8,
        coin_bonus=4,
        animation="Eat",
        eyes="Eyes_Excited",
        message="Chíp chíp! Quả chuối chín thơm quá đi!",
    ),
    49: FoodMetadata(
        food_item="orange",
        food_label_vi="Quả cam",
        hunger_restore=15,
        mood_bonus=8,
        coin_bonus=4,
        animation="Eat",
        eyes="Eyes_Excited",
        message="Chíp chíp! Quả cam tươi mát quá!",
    ),
    48: FoodMetadata(
        food_item="sandwich",
        food_label_vi="Bánh mì kẹp",
        hunger_restore=25,
        mood_bonus=12,
        coin_bonus=6,
        animation="Eat",
        eyes="Eyes_Excited",
        message="Chíp chíp! Bánh mì kẹp no căng bụng luôn!",
    ),
    39: FoodMetadata(
        food_item="bottle",
        food_label_vi="Chai nước",
        hunger_restore=10,
        mood_bonus=6,
        coin_bonus=3,
        animation="Eat",
        eyes="Eyes_Happy",
        message="Chíp chíp! Uống ngụm nước mát rượi quá!",
    ),
    41: FoodMetadata(
        food_item="cup",
        food_label_vi="Ly nước",
        hunger_restore=10,
        mood_bonus=6,
        coin_bonus=3,
        animation="Eat",
        eyes="Eyes_Happy",
        message="Chíp chíp! Ly nước thật sảng khoái!",
    ),
    55: FoodMetadata(
        food_item="cake",
        food_label_vi="Bánh ngọt",
        hunger_restore=20,
        mood_bonus=15,
        coin_bonus=5,
        animation="Eat",
        eyes="Eyes_Excited",
        message="Chíp chíp! Bánh ngọt ngon tuyệt vời!",
    ),
}

FOOD_CLASS_IDS = np.array(sorted(COCO_FOOD_CATALOG.keys()), dtype=np.int64)


class FoodVisionService:
    """YOLOv8n ONNX CPU inference service for real-world food detection."""

    def __init__(
        self,
        model_path: str,
        input_size: int = 640,
        conf_threshold: float = 0.35,
        iou_threshold: float = 0.45,
    ) -> None:
        self.model_path = model_path
        self.model_name = os.path.basename(model_path)
        self.input_size = input_size
        self.conf_threshold = conf_threshold
        self.iou_threshold = iou_threshold

        self.session: ort.InferenceSession | None = None
        self.input_name: str = ""
        self.output_name: str = ""
        self.input_shape: List[Any] = []
        self.output_shape: List[Any] = []

    @property
    def is_ready(self) -> bool:
        return self.session is not None

    def load(self) -> None:
        if not os.path.isfile(self.model_path):
            raise FileNotFoundError(f"Không tìm thấy file model ONNX tại: {self.model_path}")

        sess_options = ort.SessionOptions()
        sess_options.graph_optimization_level = ort.GraphOptimizationLevel.ORT_ENABLE_ALL

        self.session = ort.InferenceSession(
            self.model_path,
            sess_options=sess_options,
            providers=["CPUExecutionProvider"],
        )

        inp = self.session.get_inputs()[0]
        out = self.session.get_outputs()[0]
        self.input_name = inp.name
        self.output_name = out.name
        self.input_shape = list(inp.shape)
        self.output_shape = list(out.shape)

    def preprocess(self, image_bytes: bytes) -> np.ndarray:
        if not image_bytes:
            raise InvalidImageError("File ảnh rỗng.")

        try:
            with Image.open(io.BytesIO(image_bytes)) as raw_img:
                # Tự xử lý EXIF xoay dọc của camera iPhone Portrait
                img = ImageOps.exif_transpose(raw_img)
                img = img.convert("RGB")
                img = self._letterbox(img, self.input_size)
                arr = np.asarray(img, dtype=np.float32) / 255.0
        except (UnidentifiedImageError, Image.DecompressionBombError, OSError, ValueError) as exc:
            raise InvalidImageError("File tải lên không phải ảnh hợp lệ.") from exc

        # HWC -> CHW -> NCHW
        tensor = np.transpose(arr, (2, 0, 1))
        return np.ascontiguousarray(np.expand_dims(tensor, axis=0), dtype=np.float32)

    @staticmethod
    def _letterbox(img: Image.Image, target_size: int) -> Image.Image:
        width, height = img.size
        if width <= 0 or height <= 0:
            raise InvalidImageError("Kích thước ảnh không hợp lệ.")

        scale = min(target_size / width, target_size / height)
        new_w = max(1, int(round(width * scale)))
        new_h = max(1, int(round(height * scale)))

        resized = img.resize((new_w, new_h), Image.Resampling.BILINEAR)
        canvas = Image.new("RGB", (target_size, target_size), (114, 114, 114))
        pad_x = (target_size - new_w) // 2
        pad_y = (target_size - new_h) // 2
        canvas.paste(resized, (pad_x, pad_y))
        return canvas

    def predict(self, image_bytes: bytes) -> Dict[str, Any]:
        if self.session is None:
            raise RuntimeError("Model YOLOv8n ONNX chưa được nạp.")

        input_tensor = self.preprocess(image_bytes)
        outputs = self.session.run([self.output_name], {self.input_name: input_tensor})
        raw_output = outputs[0]

        best_detection = self._postprocess(raw_output)
        if best_detection is None:
            return self.not_found_response()

        class_id, confidence = best_detection
        meta = COCO_FOOD_CATALOG[class_id]
        return {
            "found": True,
            "food_item": meta.food_item,
            "food_label_vi": meta.food_label_vi,
            "confidence": round(float(confidence), 4),
            "hunger_restore": meta.hunger_restore,
            "mood_bonus": meta.mood_bonus,
            "coin_bonus": meta.coin_bonus,
            "animation": meta.animation,
            "eyes": meta.eyes,
            "message": meta.message,
        }

    def _postprocess(self, raw_output: np.ndarray) -> Tuple[int, float] | None:
        # YOLOv8 ONNX output: (1, 84, 8400) -> transpose sang (8400, 84)
        pred = np.squeeze(raw_output, axis=0)
        if pred.ndim != 2:
            raise RuntimeError(f"Output shape không hợp lệ từ model ONNX: {raw_output.shape}")

        if pred.shape[0] == 84 and pred.shape[1] != 84:
            pred = pred.T

        if pred.shape[1] < 84:
            raise RuntimeError(f"Số chiều lớp không khớp COCO 80 lớp: {pred.shape}")

        boxes_cxcywh = pred[:, :4]
        class_scores = pred[:, 4:84]

        class_ids = np.argmax(class_scores, axis=1)
        confidences = class_scores[np.arange(class_scores.shape[0]), class_ids]

        # Lọc ngưỡng confidence và chỉ giữ 7 nhóm đồ ăn COCO
        mask = (confidences >= self.conf_threshold) & np.isin(class_ids, FOOD_CLASS_IDS)
        if not np.any(mask):
            return None

        filtered_boxes = self._cxcywh_to_xyxy(boxes_cxcywh[mask])
        filtered_scores = confidences[mask]
        filtered_classes = class_ids[mask]

        keep_indices = self._class_aware_nms(
            filtered_boxes,
            filtered_scores,
            filtered_classes,
            self.iou_threshold,
        )
        if not keep_indices:
            return None

        # Chọn món ăn có điểm tin cậy cao nhất sau NMS
        best_idx = max(keep_indices, key=lambda idx: float(filtered_scores[idx]))
        return int(filtered_classes[best_idx]), float(filtered_scores[best_idx])

    @staticmethod
    def _cxcywh_to_xyxy(boxes: np.ndarray) -> np.ndarray:
        xyxy = np.empty_like(boxes)
        half_w = boxes[:, 2] * 0.5
        half_h = boxes[:, 3] * 0.5
        xyxy[:, 0] = boxes[:, 0] - half_w
        xyxy[:, 1] = boxes[:, 1] - half_h
        xyxy[:, 2] = boxes[:, 0] + half_w
        xyxy[:, 3] = boxes[:, 1] + half_h
        return xyxy

    @staticmethod
    def _class_aware_nms(
        boxes: np.ndarray,
        scores: np.ndarray,
        class_ids: np.ndarray,
        iou_threshold: float,
    ) -> List[int]:
        kept: List[int] = []
        for cls in np.unique(class_ids):
            cls_indices = np.where(class_ids == cls)[0]
            cls_boxes = boxes[cls_indices]
            cls_scores = scores[cls_indices]

            order = np.argsort(cls_scores)[::-1]
            while order.size > 0:
                i = int(order[0])
                kept.append(int(cls_indices[i]))
                if order.size == 1:
                    break

                rest = order[1:]
                xx1 = np.maximum(cls_boxes[i, 0], cls_boxes[rest, 0])
                yy1 = np.maximum(cls_boxes[i, 1], cls_boxes[rest, 1])
                xx2 = np.minimum(cls_boxes[i, 2], cls_boxes[rest, 2])
                yy2 = np.minimum(cls_boxes[i, 3], cls_boxes[rest, 3])

                inter_w = np.maximum(0.0, xx2 - xx1)
                inter_h = np.maximum(0.0, yy2 - yy1)
                intersection = inter_w * inter_h

                area_i = np.maximum(0.0, cls_boxes[i, 2] - cls_boxes[i, 0]) * np.maximum(
                    0.0, cls_boxes[i, 3] - cls_boxes[i, 1]
                )
                area_rest = np.maximum(
                    0.0, cls_boxes[rest, 2] - cls_boxes[rest, 0]
                ) * np.maximum(0.0, cls_boxes[rest, 3] - cls_boxes[rest, 1])

                union = area_i + area_rest - intersection + 1e-6
                iou = intersection / union

                order = rest[iou <= iou_threshold]

        return kept

    @staticmethod
    def not_found_response() -> Dict[str, Any]:
        return {
            "found": False,
            "food_item": "unknown",
            "food_label_vi": "",
            "confidence": 0.0,
            "hunger_restore": 0,
            "mood_bonus": 0,
            "coin_bonus": 0,
            "animation": "Bounce",
            "eyes": "Eyes_Blink",
            "message": "Chíp chíp! Mình chưa thấy đồ ăn nào trong ảnh, thử đưa lại gần hơn nhé!",
        }
