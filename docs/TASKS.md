# Tasks — AR Smart Sparrow Pet (Solo 9 Ngày: 02/12 → 11/12/2026)

## Đang làm
- [ ] **N4 (05/12):** Viết `Scripts/Pet/PetStats.cs` (`hunger`/`mood`/`coin`, decay, `PlayerPrefs`, debounce 2s sync Firebase) + dựng 2D HUD Canvas Portrait (`HUDController.cs`), gỡ `ChatPanelUI`/`OnGUI` cũ.

## Backlog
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
- [x] **N2 (02–03/12):** Tải & xác minh `backend/models/yolov8n.onnx` (`12.2MB`, `[1, 3, 640, 640] -> [1, 84, 8400]`), viết `backend/services/vision.py` (`onnxruntime` CPU + NMS thuần `numpy`), viết lại `backend/main.py` (`/`, `/health` trả `503` khi chưa sẵn sàng, `/api/v1/vision`), đóng gói Docker slim `375MB` (`< 400MB`, non-root `appuser`, không `.env`), đồng bộ `DtoModels.cs`/`BackendClient.cs`/`AppConfig.cs`, pass review độc lập & test `curl`.
- [x] **N3 (03/12):** Viết `ARFoodScanner.cs` (chụp `XRCpuImage` `<= 640px` + chuẩn Portrait iOS + fallback Editor `WaitForEndOfFrame`), mở rộng `FeedAppleVFX.cs` (`IsFeeding`) & `ARPetController.cs` (`FeedWithVisionResult`), thêm menu `ARSmartPet/3. Setup N3 ARFoodScanner in Current Scene` trong `AppConfigCreator.cs`; pass review độc lập & test thành công đầu-cuối (ARKit → YOLOv8n → Chim ăn táo 3D → Firebase `"vision"`).

## Bằng chứng 6 tiêu chí chấm điểm (100/100)
- [ ] Unity 2D & 3D (20đ): Sparrow AR + bóng đổ thật + HUD 2D + Mini-game 30s
- [x] AR & Deep Learning (20đ): ARKit mặt bàn thật + YOLOv8n ONNX nhận diện đồ ăn thật + chim ăn táo 3D + log `"vision"` lên Firebase (đã test đầu-cuối)
- [x] Mobile Deployment (20đ — baseline): Đã chạy trên iPhone `Dphuong` *(cần re-build final `10/12`)*
- [x] Cloud IO (20đ — baseline): Firebase Realtime Database Console nhảy số realtime (`users/{uid}/stats` & `events`) từ iPhone `Dphuong`
- [x] Docker (20đ — local baseline): `docker compose up --build` (`ar-pet-vision-backend:latest` **375MB** `< 400MB`, tự chủ không cần API key/file `.env`, `/health` + `/api/v1/vision` pass) *(cần deploy Cloud URL ở N7)*
- [ ] Supporting Work (0đ trừ): Video Backup 3–5 phút + Slide PDF + Báo cáo DOCX + Git sạch

## Trạng thái hiện tại
- Cập nhật: 2026-12-03 | Nhánh: `feat/n3-ar-food-scanner` (gốc N2 `bfa46d2`) | Đã hoàn tất **N3** (`ARFoodScanner.cs`, `FeedAppleVFX.cs`, `ARPetController.cs`, `AppConfigCreator.cs`), pass review độc lập & test thực tế thành công, cập nhật `docs/RULES.md`, xoá `docs/ACTIVE_TASK.md`. Bước tiếp theo: Đồng bộ `ARFoodScanner.cs.meta` & `SampleScene.unity` từ bản SSD local (nếu chưa copy về repo), commit mốc sạch N3 (merge vào `main` nếu muốn), mở cuộc trò chuyện mới dùng `/spec` cho **N4** (`PetStats.cs` & `HUDController.cs`).
