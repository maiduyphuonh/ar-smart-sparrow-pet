# Tasks — AR Smart Sparrow Pet (Solo 9 Ngày: 02/12 → 11/12/2026)

## Đang làm
- [ ] **N2 (03/12):** Xuất/tải `backend/models/yolov8n.onnx` (~12MB), viết `backend/services/vision.py` (`onnxruntime` CPU), dọn `backend/main.py` (`/`, `/health`, `/api/v1/vision`), build `Dockerfile` `< 400MB` và test `curl` *(đã có spec ở `docs/ACTIVE_TASK.md`)*.

## Backlog
- [ ] **N3 (04/12):** Viết `Scripts/Net/VisionApiClient.cs` (timeout 8s + fallback) & `Scripts/AR/ARFoodScanner.cs` chụp `ARCamera` gửi `/api/v1/vision` -> chim ăn táo bay + log `"vision"` lên Firebase.
- [ ] **N4 (05/12):** Viết `Scripts/Pet/PetStats.cs` (`hunger`/`mood`/`coin`, decay, `PlayerPrefs`, debounce 2s sync Firebase) + dựng 2D HUD Canvas Portrait (`HUDController.cs`), gỡ `ChatPanelUI`/`OnGUI` cũ.
- [ ] **N5 (06/12):** Dựng Panel Mini-Game 2D Overlay trong `SampleScene.unity` + `Scripts/MiniGame/CatchFruitOverlayUI.cs` (hứng trái cây 30s, `+2 Coin`/`+2 Mood`, đóng về AR không mất tracking).
- [ ] **N6 (07/12):** Polish thẩm mỹ (tuỳ chọn gắn pack Low-Poly Free Asset Store), dọn file thừa (`ChatPanelUI.cs`, `PetChatController.cs`, `ARPlaceTest.cs`), kiểm tra 60 FPS & `ARLightSync`.
- [ ] **N7 (08/12):** Deploy Docker `backend/` lên Render/Railway, cập nhật `AppConfig.asset`, quay **Video Demo Backup 3–5 phút** đủ 5 trụ cột.
- [ ] **N8 (09/12 — FEATURE FREEZE):** Không thêm tính năng mới. Hoàn thiện Slide 10–12 trang, Báo cáo `.docx`, `README.md`, rà soát GitHub sạch.
- [ ] **N9 (10/12 — Dry-run):** Diễn tập demo 3 phút 2 lần (có mạng + tắt mạng fallback), **build & ký lại bản Release lên iPhone `Dphuong`**, tag Git `v1.0-solo`.
- [ ] **D-Day (11/12):** Bảo vệ đồ án trực tiếp trên iPhone + Firebase Console + Docker terminal (mục tiêu 100/100đ).

## Xong
- [x] Thiết lập GitHub repo (`maiduyphuonh/ar-smart-sparrow-pet`) và `.gitignore` Unity + `.env`.
- [x] Bật `activeInputHandler: 2`, khóa Portrait trong `ProjectSettings.asset`, tắt cỏ khối vuông mặc định trong `PetDioramaDecorator.cs`.
- [x] Hoàn thiện bộ script AR & Visuals (`ARPlacementController`, `ARPetController`, `PetAnimationStateMachine`, `FaceShapekeyController`, `PlacementReticle`, `ARLightSync`, `PetAuraRing`, `PetDioramaDecorator`, `FeedAppleVFX`, `SpeechBubbleUI`) và `URPShadowCatcher.shader`.
- [x] Build thành công qua Xcode lên iPhone thật `Dphuong` (xác nhận Sparrow + bóng đổ thật `URPShadowCatcher` + hào quang + nút Cho Ăn chạy được).
- [x] Chốt phạm vi Solo 9 ngày (bỏ Chat AI, dùng YOLOv8n ONNX + Firebase REST + 2D Overlay) và khởi tạo bộ ngữ cảnh `/bootstrap` (`AGENTS.md` + `docs/`).
- [x] **N1 (02/12):** Thêm `AR Background Renderer Feature` vào `Mobile_Renderer.asset` & `PC_Renderer.asset`, sửa lỗi xuyên chạm nút UI (`allowTapToReposition = false` + `EventSystem.RaycastAll` + `SetGuiBlockRect`), xác minh camera thật + chim đứng cố định trên iPhone `Dphuong`.
- [x] **N1 (02/12):** Tạo Firebase Realtime Database (rule `users/$uid`), viết `AppConfig.cs` (+ `Resources/AppConfig.asset`), `DtoModels.cs`, `BackendClient.cs`, `FirebaseRestClient.cs`, `AppConfigCreator.cs` và xác minh ghi/đọc + nhảy số `coin` realtime trực tiếp trên Firebase Console từ iPhone `Dphuong`.

## Bằng chứng 6 tiêu chí chấm điểm (100/100)
- [ ] Unity 2D & 3D (20đ): Sparrow AR + bóng đổ thật + HUD 2D + Mini-game 30s
- [ ] AR & Deep Learning (20đ): ARKit mặt bàn thật + YOLOv8n ONNX nhận diện đồ ăn thật
- [x] Mobile Deployment (20đ — baseline): Đã chạy trên iPhone `Dphuong` *(cần re-build final `10/12`)*
- [x] Cloud IO (20đ — baseline): Firebase Realtime Database Console nhảy số realtime (`users/{uid}/stats` & `events`) từ iPhone `Dphuong`
- [ ] Docker (20đ): `docker compose up --build` (`< 400MB`, tự chủ không cần API key) + Cloud URL
- [ ] Supporting Work (0đ trừ): Video Backup 3–5 phút + Slide PDF + Báo cáo DOCX + Git sạch

## Trạng thái hiện tại
- Cập nhật: 2026-12-02 | Nhánh: `main` | Đã hoàn tất **N1** (AR Camera + Portrait + khóa vị trí chim + Firebase RTDB REST). Bước tiếp theo: Commit mốc sạch N1 lên `main`, sau đó tạo nhánh `feat/n2-yolov8-onnx-docker` thực hiện **N2** theo [docs/ACTIVE_TASK.md](ACTIVE_TASK.md).
