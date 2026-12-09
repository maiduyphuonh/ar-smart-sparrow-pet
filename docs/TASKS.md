# Tasks — AR Smart Sparrow Pet (Solo 9 Ngày: 02/12 → 11/12/2026)

## Đang làm
- [ ] **Kiểm thử iPhone + N7 (09/12):** Build & test tổng thể N4 (HUD + 7 món ăn 3D) + N5 (Mini-game 2D) trên iPhone `Dphuong`, deploy Docker `backend/` (hoặc chốt URL ổn định), chụp ảnh minh họa & quay **Video Demo YouTube 3–5 phút**.

## Backlog (Hạn nộp Form: 10/12/2026 23h59)
- [ ] **Report & In cuốn cứng (09–10/12):** Hoàn thiện [docs/report/main.tex](docs/report/main.tex) (bổ sung ảnh chụp thực tế N4/N5/N7, bỏ placeholder TODO), biên dịch PDF & in ra cuốn giấy cho GV chấm điểm.
- [ ] **Slide (10/12):** Hoàn thiện Slide 10–12 trang + `README.md`.
- [ ] **Source code (Packages) (10/12):** Merge nhánh về `main`, rà soát Git sạch, xuất `.unitypackage` / gói source sạch (kèm `Packages/`, `ProjectSettings/`, `backend/`, không `Library/`).
- [ ] **N9 (10/12 — Dry-run & Nộp Form):** Diễn tập demo 3 phút (có mạng + offline fallback), **build & ký lại bản Release lên iPhone `Dphuong`**, tag Git `v1.0-solo`, nộp đủ 4 mục lên Form trước `23h59`.
- [ ] **D-Day (11/12):** Bảo vệ đồ án trực tiếp trên iPhone + cuốn Report in + Firebase Console + Docker terminal (mục tiêu 100/100đ).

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
- [x] **N4 (09/12):** Hoàn thiện `PetStats.cs`, `HUDController.cs` (SafeArea 2D Portrait), nâng cấp `FeedAppleVFX.cs` dựng 7 món 3D procedural Low-Poly sạch Collider (`apple`, `banana`, `orange`, `sandwich`, `bottle`, `cup`, `cake`), gắn `HUDCanvas` + `PetStats` vào `SampleScene.unity` và đăng ký `SampleScene.unity` vào `EditorBuildSettings.asset`.
- [x] **N5 & N6 (09/12):** Viết `Scripts/MiniGame/CatchFruitOverlayUI.cs` (Mini-game 2D Hứng Trái Cây 30s, `+2 Coin`/`+2 Mood` tối đa `+25 Mood`/ván, tắt HUD & AR placement khi chơi), dựng `MiniGameCanvas` vào `SampleScene.unity` và dọn sạch 3 script thừa (`ChatPanelUI.cs`, `PetChatController.cs`, `ARPlaceTest.cs`) — Unity batchmode compile & setup exit code 0 *(cần test thực tế trên iPhone `Dphuong`)*.

## Bằng chứng 6 tiêu chí chấm điểm (100/100)
- [x] Unity 2D & 3D (20đ — code complete): Sparrow AR + bóng đổ thật + 7 món ăn 3D + HUD 2D + Mini-game 2D 30s *(cần test runtime trên iPhone `Dphuong`)*
- [x] AR & Deep Learning (20đ): ARKit mặt bàn thật + YOLOv8n ONNX nhận diện đồ ăn thật + chim ăn món 3D + log `"vision"` lên Firebase (đã test đầu-cuối)
- [x] Mobile Deployment (20đ — baseline): Đã chạy trên iPhone `Dphuong` *(cần re-build final `10/12`)*
- [x] Cloud IO (20đ — baseline): Firebase Realtime Database Console nhảy số realtime (`users/{uid}/stats` & `events`) từ iPhone `Dphuong`
- [x] Docker (20đ — local baseline): `docker compose up --build` (`ar-pet-vision-backend:latest` **375MB** `< 400MB`, tự chủ không cần API key/file `.env`, `/health` + `/api/v1/vision` pass) *(cần deploy Cloud URL ở N7)*
- [ ] Supporting Work (0đ trừ): Video YouTube 3–5 phút + Slide + Report PDF (in cuốn giấy) + Source code (Packages) + Git sạch

## Trạng thái hiện tại
- Cập nhật: 2026-12-09 | Nhánh: `feat/n5-minigame-overlay` (gốc N4 `86932f9`) | Đã hoàn tất code & scene setup cho **N4**, **7 món 3D**, **N5** (`CatchFruitOverlayUI.cs` + `MiniGameCanvas`), và **N6** (xoá 3 script thừa), Unity batchmode `EXIT_CODE=0`. Bước tiếp theo: Build & test trên iPhone `Dphuong`, chụp ảnh minh họa cho `docs/report/main.tex`, quay video YouTube, xuất `.unitypackage` & làm Slide trước deadline **10/12/2026 23h59**.
