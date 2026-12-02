# ARCHITECTURE — AR Smart Sparrow Pet (Solo Edition — Không Chat AI)

## 1. Chiến lược Cắt giảm Rủi ro cho Solo (Risk-Kill Matrix)

| Rủi ro | Quyết định kiến trúc đã chốt | Lợi ích thực tế |
|---|---|---|
| **Chat AI (DeepSeek) + TMP Input iOS** (bàn phím che UI, lỗi font TV, phụ thuộc API key trả phí) | **BỎ hẳn Chat AI.** Chỉ chạy **YOLOv8n ONNX** cục bộ trong Docker + câu thoại ngắn dựng sẵn | Backend **tự chủ 100%**, không cần API key ngoài, vẫn đạt trọn **20đ AR & Deep Learning** (chạy model DL thật). |
| **Firebase Unity SDK + CocoaPods** hay lỗi linker trên Xcode | **Dùng Firebase Realtime Database REST API** qua `UnityWebRequest` (`PUT`/`GET`/`POST` JSON) + `PlayerPrefs` cache | 0 dependency native, build Xcode sạch 100%, nhảy số realtime trên Firebase Console. |
| **Multi-Scene** làm reset `ARSession` trên iPhone | **1 Scene duy nhất (`SampleScene.unity`)** + **2D Overlay Canvas** cho HUD & Mini-game 2D | Tránh lỗi mất tracking AR khi đóng/mở Mini-game. |
| **PyTorch + Ultralytics** trong Docker nặng 3–4GB, build chậm | **Dùng `yolov8n.onnx` (~12MB) + `onnxruntime` CPU** (`onnxruntime`, `numpy`, `Pillow` — KHÔNG PyTorch) | Docker image `< 400MB`, build `< 2 phút`, deploy dễ lên Render/Railway hoặc chạy LAN. |
| **Nền vàng / không hiện camera thật trên URP iOS** | **Thêm `ARBackgroundRendererFeature`** vào `Assets/Settings/Mobile_Renderer.asset` | Hiển thị mượt hình ảnh camera thật phía sau chú chim 3D + bóng đổ thật. |

## 2. Tech Stack chính thức
- **Client:** Unity `6000.3.21f1` (`URP 17.3.0`), `com.unity.xr.arfoundation: 6.3.5`, `com.unity.xr.arkit: 6.3.5`, `com.unity.inputsystem: 1.20.0` (`activeInputHandler: 2`), `com.unity.ugui: 2.0.0`, iOS Xcode (Portrait).
- **Cloud IO:** Firebase Realtime Database REST API (`https://<project>.firebaseio.com/...json`).
- **AI Backend:** Python `3.11-slim`, FastAPI, Uvicorn, `onnxruntime` (CPU), `numpy`, `Pillow`, `python-multipart`, model `yolov8n.onnx` (COCO 80 classes).
- **Container:** Docker `29.8.1` (`Dockerfile` + `docker-compose.yml`, cổng `8000`, tự chủ không cần `.env` API key).

## 3. Luồng dữ liệu

```text
iPhone thật (Unity 6 — SampleScene.unity, Portrait)
├─ AR Layer (Scripts/AR/)
│   ├─ ARPlacementController ──► PlacementReticle, ARLightSync, ẩn AR Default Plane
│   ├─ ARPetController       ──► PetAnimationStateMachine (L0), FaceShapekeyController (L1)
│   │                         └─► PetAuraRing (URPShadowCatcher), PetDioramaDecorator, FeedAppleVFX
│   └─ ARFoodScanner         ──► Chụp frame ARCamera (JPG ≤ 640px) ──┐
├─ UI & 2D Layer (Scripts/UI/ & Scripts/MiniGame/)                   │
│   ├─ HUDController         ◄── PetStats (Hunger / Mood / Coin)     │
│   ├─ SpeechBubbleUI        (Câu thoại dựng sẵn theo hành động)     │
│   └─ CatchFruitOverlayUI   (Mini-game 2D Overlay 30s)              │
├─ Cloud Layer (Scripts/Cloud/)                                      │
│   └─ FirebaseRestClient    ──► HTTPS PUT/GET/POST ──► Firebase RTDB│
└─ Net Layer (Scripts/Net/)                                          ▼
    └─ VisionApiClient (timeout 8s) ──► HTTP/HTTPS :8000 ──► Docker FastAPI
                                                             ├─ GET  /health
                                                             └─ POST /api/v1/vision ──► YOLOv8n ONNX (CPU)
```

## 4. Cấu trúc thư mục chuẩn

```text
Đồ án Unity/
├── AGENTS.md, README.md, .gitignore
├── docs/
│   ├── PRD.md, ARCHITECTURE.md, DESIGN.md, RULES.md, TASKS.md
│   └── ACTIVE_TASK.md                       # Tạm, chỉ tạo bởi skill spec khi làm việc lớn
├── backend/
│   ├── main.py                              # FastAPI app (/, /health, /api/v1/vision)
│   ├── services/vision.py                   # ONNXRuntime YOLOv8n Food Detection
│   ├── models/yolov8n.onnx                  # ~12MB (đóng gói sẵn vào Docker image)
│   ├── requirements.txt
│   ├── Dockerfile                           # python:3.11-slim (< 400MB, KHÔNG PyTorch)
│   └── docker-compose.yml
└── AR SMART EMOTION PET/
    └── Assets/
        ├── Settings/Mobile_Renderer.asset   # BẮT BUỘC có ARBackgroundRendererFeature
        ├── Resources/
        │   ├── Shaders/URPShadowCatcher.shader
        │   └── AppConfig.asset              # ScriptableObject (visionApiUrl, firebaseDbUrl)
        ├── Scenes/SampleScene.unity         # Scene DUY NHẤT
        ├── Quirky Series Ultimate/FREE/Prefabs/Sparrow.prefab
        └── Scripts/
            ├── Core/AppConfig.cs
            ├── AR/                          # 9 script đã có + ARFoodScanner.cs
            ├── Pet/PetStats.cs
            ├── Net/                         # DtoModels.cs, VisionApiClient.cs
            ├── Cloud/FirebaseRestClient.cs
            ├── UI/                          # SpeechBubbleUI.cs, HUDController.cs
            └── MiniGame/CatchFruitOverlayUI.cs
```

## 5. Hợp đồng Dữ liệu Khóa cứng (FROZEN CONTRACT)

### `GET /health`
```json
{ "status": "ok", "model": "yolov8n.onnx", "vision_ready": true }
```

### `POST /api/v1/vision` (`multipart/form-data`, field `file`)
```json
{
  "found": true,
  "food_item": "apple",
  "food_label_vi": "Quả táo",
  "confidence": 0.87,
  "hunger_restore": 20,
  "mood_bonus": 10,
  "coin_bonus": 5,
  "animation": "Eat",
  "eyes": "Eyes_Excited",
  "message": "Chip chip! Qua tao ngon qua!"
}
```
- **COCO Food IDs:** `47: apple (+20)`, `46: banana (+15)`, `49: orange (+15)`, `48: sandwich (+25)`, `39: bottle (+10)`, `41: cup (+10)`, `55: cake (+20)`.
- Không phát hiện đồ ăn / lỗi: `found: false, food_item: "unknown", hunger_restore: 0, animation: "Bounce", eyes: "Eyes_Blink"`.

### Firebase Realtime Database REST Schema
```json
{
  "users": {
    "{uid}": {
      "stats": { "hunger": 80, "mood": 85, "coin": 35, "lastEmotion": "happy", "updatedAt": "2026-12-03T10:00:00Z" },
      "events": { "{autoId}": { "type": "pet | feed | vision | minigame", "detail": "apple (0.87)", "at": "2026-12-03T10:00:00Z" } }
    }
  }
}
```
- `GET/PUT {firebaseBaseUrl}/users/{uid}/stats.json` · `POST {firebaseBaseUrl}/users/{uid}/events.json`.
