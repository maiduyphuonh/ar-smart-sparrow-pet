# RULES — Quy tắc Vàng Solo + AI Co-pilot (TUYỆT ĐỐI TUÂN THỦ)

Áp dụng cho toàn bộ 9 ngày nước rút (`02/12 → 11/12/2026`).

## 1. Các điều CẤM TUYỆT ĐỐI (Hard Constraints)
1. **KHÔNG thêm lại Chat AI / DeepSeek / Speech-to-Text** vào Unity app hoặc Docker backend. Tập trung 100% Deep Learning vào **YOLOv8n ONNX (`/api/v1/vision`)**.
2. **KHÔNG cài Firebase Unity SDK / CocoaPods.** Chỉ dùng **Firebase Realtime Database REST API** qua `UnityWebRequest`.
3. **KHÔNG tạo thêm Unity Scene mới.** Mọi UI 2D & Mini-game 2D là **Overlay Canvas** trong `SampleScene.unity` để không bao giờ reset `ARSession`.
4. **KHÔNG cài `torch` / `ultralytics` nặng vào `backend/Dockerfile`.** Chỉ dùng `onnxruntime` CPU + `yolov8n.onnx` (~12MB) để Docker image `< 400MB`.
5. **KHÔNG để thiếu `ARBackgroundRendererFeature` trong `Assets/Settings/Mobile_Renderer.asset`**, nếu thiếu camera thật trên iPhone sẽ không hiển thị (màn hình đặc màu vàng/đen).
6. **KHÔNG bao giờ hardcode URL IP cứng hay API Key trong file code C#/Python tracked bởi Git.** Mọi URL (`visionApiUrl`, `firebaseBaseUrl`) đặt trong `Resources/AppConfig.asset`.
7. **KHÔNG dùng emoji Unicode (`🍎🐦📍`) trong `OnGUI` hay TMP font chưa bake ký tự** để tránh lỗi ô vuông `□` trên iPhone.
8. **KHÔNG sửa trực tiếp `AC_Sparrow.controller`.** Điều khiển qua `PetAnimationStateMachine` (Layer 0) và `FaceShapekeyController` (Layer 1).
9. **KHÔNG dùng API cũ của AR Foundation < 6.0:** Dùng `planeManager.trackablesChanged.AddListener(...)` và `ARCameraManager.requestedLightEstimation` (`LightEstimation` flags).
10. **KHÔNG gắn `Collider` lên các vật trang trí xung quanh chim** (`PetDioramaDecorator`, `PetAuraRing`, `FeedAppleVFX`) để không chắn tia vuốt ve chim.
11. **KHÔNG thêm tính năng mới sau `09/12/2026` (Feature Freeze).**

## 2. Quy tắc Bảo chứng Ổn định Demo (Zero-Crash Rules)
- **Mọi `UnityWebRequest` phải đặt timeout (`5s` cho Cloud, `8s` cho Vision) và CÓ FALLBACK CỤC BỘ.** Tắt Wi-Fi trên iPhone vẫn đặt chim, vuốt ve, cho ăn, chơi Mini-game 2D và lưu `PlayerPrefs` mượt mà.
- **Đồng bộ Contract cùng 1 commit:** Đổi JSON trong `backend/main.py` / `services/vision.py` phải cập nhật `DtoModels.cs` ngay cùng lúc.
- **Shader custom tạo Material lúc runtime phải nằm trong `Assets/Resources/Shaders/`** (`URPShadowCatcher.shader`) để iOS IL2CPP build không strip mất.
- **Khóa hướng màn hình Portrait trên iOS** (`defaultScreenOrientation = Portrait`) để UI không bị xoay ngang bất ngờ khi quét AR.
- **Build lên iPhone thật (`Dphuong`) mỗi ngày từ N2 → N8.** Nếu Xcode báo lỗi, sửa dứt điểm ngay trong ngày.

## 3. Kill-Switch Khẩn cấp
- Nếu tới cuối **N4 (04/12)** mà `yolov8n.onnx` gặp lỗi toán tử trên `onnxruntime` trong Docker → hạ cấp ngay sang **MobileNetV3 ONNX** pre-trained (ImageNet có sẵn lớp `Granny Smith` apple, `banana`, `orange`, `water bottle`, `coffee mug`), giữ nguyên contract `/api/v1/vision`.
- Chứng chỉ Apple Personal Team miễn phí hết hạn sau **7 ngày** → **BẮT BUỘC build lại bản Final lên iPhone vào tối `10/12`** để chắc chắn không bị báo *Untrusted / Expired* đúng sáng bảo vệ `11/12`.
