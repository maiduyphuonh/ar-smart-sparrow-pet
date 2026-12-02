# PROGRESS — Nhật ký Tiến độ Solo (AR Smart Sparrow Pet — Không Chat AI)

> Cập nhật cuối mỗi ngày từ `02/12/2026` → `11/12/2026`.

---

## Nhật ký hằng ngày (Daily Log)

### 🗓 N1 — 02/12/2026 (Đã build chạy thành công trên iPhone + phát hiện lỗi nền vàng)
- ✅ **Done:**
  - Biên dịch sạch 0 lỗi Unity 6 cho toàn bộ bộ script AR & `URPShadowCatcher.shader`.
  - Build & cài đặt thành công qua Xcode lên **iPhone thật (`Dphuong`)**; đã Trust Developer Certificate và mở chạy app thực tế.
  - Xác nhận hoạt động thực tế trên iPhone: `Sparrow` hiển thị rõ, **bóng đổ thật `URPShadowCatcher` đổ dưới chân chim hoạt động trên iOS Metal**, vòng hào quang `PetAuraRing` & nút Cho Ăn hoạt động.
  - Chốt **bỏ Chat AI (DeepSeek)** để tập trung 100% vào **YOLOv8n ONNX trong Docker** + **Firebase REST** + **Mini-game 2D Overlay**; cập nhật đồng bộ trọn bộ 6 file chuẩn mực (`PRD`…`PROGRESS`).
- 🐛 **Vấn đề phát hiện từ ảnh test trên iPhone (`02/12`) & Cách xử lý:**
  1. **Màn hình nền đặc màu vàng (không thấy hình camera thật):** Kiểm tra `Assets/Settings/Mobile_Renderer.asset` thấy `m_RendererFeatures: []` → **thiếu `ARBackgroundRendererFeature`** (bắt buộc trong Unity 6 URP). *Fix ngay trong N1:* thêm `AR Background Renderer Feature` vào `Mobile_Renderer.asset`.
  2. **App bị xoay ngang (Landscape) & ký tự emoji hiện ô vuông `□` trong `OnGUI`:** *Fix:* khóa hướng màn hình dọc **Portrait** trong `ProjectSettings.asset`, không dùng emoji trong text mặc định (và thay `OnGUI` bằng 2D HUD Canvas ở N4).
  3. **Cỏ procedural bằng Cube trông thô:** *Fix:* đặt mặc định `PetDioramaDecorator.buildProceduralPropsWhenEmpty = false` để sân khấu sạch đẹp trên mặt bàn thật (vẫn giữ slot kéo prefab Asset Store).
- 🔄 **Next (Còn lại trong N1 — 02/12):**
  1. Thêm `AR Background Renderer Feature` trong Unity Editor → build kiểm tra lại camera thật trên iPhone.
  2. Tạo Firebase Realtime Database + code `AppConfig.cs`, `DtoModels.cs`, `FirebaseRestClient.cs` và test ghi/đọc Cloud từ iPhone.
- ⏭ **Tomorrow (N2 — 03/12):** Xuất `yolov8n.onnx`, viết `backend/services/vision.py` (`onnxruntime` CPU), build Docker image `< 400MB` và test `/api/v1/vision`.

---

## Bảng Tổng kết Bằng chứng 6 Tiêu chí (Cập nhật dần tới 09/12)
- [ ] **Unity 2D & 3D (20đ):** Ảnh/video Sparrow AR (nền camera thật + bóng đổ) + HUD 2D + Mini-game Hứng Trái Cây 30s
- [ ] **AR & Deep Learning (20đ):** Video iPhone quét quả táo/chai nước thật → YOLOv8n ONNX nhận diện & chim ăn táo
- [x] **Mobile Deployment (20đ — Đã chạy nền):** Đã build & chạy trực tiếp trên iPhone thật `Dphuong` qua Xcode *(cần re-build bản final ngày 10/12)*
- [ ] **Cloud IO (20đ):** Ảnh/video Firebase Realtime Database Console nhảy số realtime từ iPhone
- [ ] **Docker (20đ):** Log `docker compose up --build` (image `< 400MB`, tự chủ không cần API key) + URL Cloud live
- [ ] **Supporting Work (0đ trừ):** Video Backup 3–5 phút + Slide PDF + Báo cáo DOCX + GitHub sạch
