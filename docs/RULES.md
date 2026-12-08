# Quy ước và bài học (giữ dưới khoảng 40 dòng; chỉ ghi sau khi chủ dự án duyệt)

## Quy ước code
- Không thêm lại Chat AI / DeepSeek / Speech-to-Text; tập trung 100% Deep Learning vào **YOLOv8n ONNX (`/api/v1/vision`)**.
- Không cài Firebase Unity SDK / CocoaPods; chỉ dùng **Firebase Realtime Database REST** qua `UnityWebRequest`.
- Không tạo Scene Unity mới cho Mini-game/HUD; mọi UI 2D là **Overlay Canvas** trong `SampleScene.unity`.
- Không cài `torch` / `ultralytics` vào `backend/Dockerfile`; chỉ dùng `onnxruntime` CPU + `yolov8n.onnx` (`< 400MB`).
- Không hardcode API key hay URL IP trong code tracked bởi Git; đặt URL vào `Resources/AppConfig.asset`.
- Không sửa trực tiếp `AC_Sparrow.controller`; điều khiển qua `PetAnimationStateMachine` (L0) & `FaceShapekeyController` (L1).
- AR Foundation `6.3.5`: dùng `planeManager.trackablesChanged.AddListener(...)` và `ARCameraManager.requestedLightEstimation`.
- Input iOS: luôn hỗ trợ `#if ENABLE_INPUT_SYSTEM` (`EnhancedTouchSupport`) kèm fallback legacy (`activeInputHandler: 2`).
- Không gắn `Collider` lên đồ trang trí xung quanh chim (`PetDioramaDecorator`, `PetAuraRing`, `FeedAppleVFX`).
- Mọi `UnityWebRequest` phải có timeout (`5s` Cloud / `8s` Vision) + fallback cục bộ; đổi API phải sửa `DtoModels.cs` cùng commit.
- Shader custom tạo Material runtime phải nằm trong `Assets/Resources/Shaders/` để iOS IL2CPP build không strip mất.
- Feature Freeze từ `09/12/2026`; nếu cuối N3 `yolov8n.onnx` lỗi toán tử thì kill-switch sang MobileNetV3 ONNX.
- FastAPI inference CPU phải chạy qua `run_in_threadpool`, và Docker healthcheck phải kiểm tra `vision_ready == true` thay vì chỉ HTTP 200.
- Chặn `PerformanceTestRun*.json*` trong `.gitignore` để package Unity Performance Testing không đẩy file rác vào `Assets/Resources/` và bản build iOS.
- Chụp ảnh màn hình/camera fallback (`cam.Render`, `ReadPixels`) phải chạy sau `WaitForEndOfFrame`, không gọi trực tiếp trong `OnGUI` để tránh lỗi SRP/URP.
- Chụp ARKit `XRCpuImage` phải bọc `using (cpuImage)` và giải phóng `GCHandle` / `Texture2D` tạm trong `finally` để tránh đứng khung hình camera iOS.

## Bài học lỗi đã gặp
- [2026-11-13] GitHub Push Protection (GH013) chặn push vì lộ `sk-...` → Chỉ đọc API key từ `.env` đã gitignore, không hardcode.
- [2026-11-14] Cảm ứng iOS không nhận trên Unity 6 → Dùng `EnhancedTouchSupport` + `activeInputHandler: 2`.
- [2026-11-14] Pack `RSG_DogsPack` bị hồng vật liệu trong URP → Dùng `Sparrow.prefab` (URP-ready) và chạy URP Converter khi import pack ngoài.
- [2026-12-02] Màn hình iPhone nền đặc màu vàng không hiện camera thật → Bắt buộc thêm `AR Background Renderer Feature` vào `Assets/Settings/Mobile_Renderer.asset`.
- [2026-12-02] Ký tự emoji hiện ô vuông `□` trong `OnGUI` và app xoay ngang → Khóa `Portrait` trên iOS, tránh emoji ở font chưa bake.
- [2026-12-02] Chứng chỉ Apple Personal Team hết hạn sau 7 ngày gây lỗi *Untrusted* → Bắt buộc build & Trust lại vào tối `10/12`.
- [2026-12-02] Bấm nút UI làm tia AR Raycast xuyên qua và dịch chuyển chim → Khóa `allowTapToReposition = false` mặc định và chặn UI bằng `EventSystem.RaycastAll` + `SetGuiBlockRect`.
- [2026-12-02] iOS ATS chặn gọi LAN HTTP khi dev → Bật `insecureHttpOption: 2` trong `ProjectSettings.asset` (chỉ dùng giai đoạn dev trước khi deploy HTTPS).
- [2026-12-03] Mở Unity trực tiếp trong Google Drive bị lỗi *unknown Unity version* / timeout và nghẽn I/O `Library/` → Luôn đặt workspace làm việc trên SSD local (`~/Projects/DoAnUnity`), tuyệt đối không mở từ thư mục đồng bộ đám mây.
