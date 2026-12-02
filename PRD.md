# PRD — AR Smart Sparrow Pet (Solo Edition — 9 Ngày, Không Chat AI)

## 1. Problem Statement
**AR Smart Sparrow Pet (Pip)** là ứng dụng di động nuôi thú cưng chim sẻ 3D thực tế tăng cường (AR) trên iPhone, tích hợp **nhận diện thức ăn thật ngoài đời bằng Deep Learning (YOLOv8n ONNX)** qua camera, tương tác chăm sóc & biểu cảm mắt, **Mini-game 2D Hứng Trái Cây**, đồng bộ đám mây **Firebase REST**, và máy chủ AI đóng gói bằng **Docker** tự chủ hoàn toàn (không phụ thuộc API LLM bên thứ 3).

- **Người thực hiện:** **Phương (Solo 100%)** cùng AI Co-pilot.
- **Thời gian còn lại:** **9 ngày** (`02/12/2026` → Bảo vệ `11/12/2026`).
- **Phần cứng chính thức:** Máy Mac (Unity 6 + Xcode + Docker `29.8.1`) & iPhone thật (`Dphuong`, chế độ màn hình dọc Portrait).

## 2. Bản đồ Tiêu chí Chấm điểm (100/100) ↔ Tính năng Demo

| Tiêu chí chấm điểm | Trọng số | Tính năng chứng minh trực tiếp khi bảo vệ |
|---|---|---|
| **1. Unity 2D & 3D** | **20đ** | **3D:** Chú chim `Sparrow` (18 anim Layer 0 + 21 eye shapekey Layer 1), Contact Shadow + `URPShadowCatcher` bóng đổ thật, vòng hào quang, quả táo 3D bay Bezier. **2D:** HUD thanh `Hunger`/`Mood`/`Coin` + **Mini-game 2D Hứng Trái Cây 30s** (Canvas Overlay). |
| **2. AR & Deep Learning** | **20đ** | **AR:** Camera thật ARKit (`ARBackgroundRendererFeature`), quét mặt bàn, hồng tâm ngắm, ẩn lưới vàng sau khi đặt, đồng bộ ánh sáng thật (`ARLightSync`), chạm vuốt ve. **DL:** Model **YOLOv8n ONNX** chạy thật trong Docker nhận diện thức ăn ngoài đời (`apple`, `banana`, `orange`, `sandwich`, `bottle`, `cup`, `cake`) qua `/api/v1/vision`. |
| **3. Mobile Deployment** | **20đ** | Build & chạy mượt trực tiếp trên **iPhone thật (`Dphuong`)** qua Xcode (màn hình dọc Portrait, 0 crash). |
| **4. Cloud IO** | **20đ** | Lưu/đọc chỉ số thú cưng (`hunger`, `mood`, `coin`) và nhật ký ăn uống/chơi game lên **Firebase Realtime Database REST** (nhảy số trực tiếp trên Firebase Console khi demo). |
| **5. Docker** | **20đ** | Đóng gói hoàn chỉnh **FastAPI + YOLOv8n ONNX (`onnxruntime` CPU)** thành container tự chủ `< 400MB`, chạy 1 lệnh `docker compose up --build` (cổng `8000`) và deploy cloud (Render/Railway) hoặc chạy LAN không cần API key ngoài. |
| **6. Supporting Work** | **0đ bị trừ** | Bộ 6 file chuẩn mực (`PRD`…`PROGRESS`), Git sạch không lộ secret, fallback offline không crash khi mất mạng, video demo dự phòng 3–5 phút & slide/báo cáo đầy đủ. |

## 3. User Stories cốt lõi (5 luồng chính)
1. **Đặt thú cưng AR lên mặt bàn thật:** Người dùng quét mặt bàn qua camera thật, thấy hồng tâm xanh ngọc, chạm để đặt chú chim `Sparrow`; lưới vàng biến mất, chim có bóng đổ thật và vòng hào quang nhẹ.
2. **Chăm sóc, Vuốt ve & Biểu cảm cảm xúc:** Chạm trực tiếp vào thân chim để vuốt ve (`Clicked` + `Eyes_Happy` + tim bay + tăng `Mood` + câu thoại dựng sẵn); bấm **Cho Ăn** để ném quả táo 3D bay theo đường cong Bezier tới mỏ chim (`Eat` + `Eyes_Excited` + hồi `Hunger`). Khi đói/buồn chim tự đổi sang `Eyes_Sad` / `Idle_B`.
3. **Quét đồ ăn thật bằng AI Vision (YOLOv8n ONNX):** Bấm nút **Quét Đồ Ăn**, chĩa camera iPhone vào quả táo, chuối, cam, bánh mì hoặc chai/cốc nước thật; server Docker chạy YOLOv8n nhận diện món ăn → táo 3D bay tới mỏ chim, hồi `Hunger` theo món, thưởng `Coin` + `Mood`, hiển thị tên món & độ tin cậy (`confidence`).
4. **Chơi Mini-Game 2D kiếm Coin:** Bấm nút **Mini-Game** mở Overlay Canvas 2D ngay trong cùng Scene (không làm mất AR), kéo giỏ hứng trái cây rơi trong 30 giây để tăng `Coin` và `Mood`.
5. **Đồng bộ Cloud (Firebase REST):** Mọi thay đổi `Hunger`, `Mood`, `Coin` và sự kiện (`pet`, `feed`, `vision`, `minigame`) được lưu cục bộ (`PlayerPrefs`) đồng thời đồng bộ lên Firebase Realtime Database REST; tắt app mở lại giữ nguyên dữ liệu.

## 4. Phạm vi loại trừ (Out of Scope — Đã chốt cắt gọn)
- **KHÔNG làm Chat AI / LLM (DeepSeek)** và **KHÔNG làm Speech-to-Text** → loại bỏ hoàn toàn rủi ro bàn phím iOS che UI, lỗi font tiếng Việt input và phụ thuộc API key bên thứ 3.
- **KHÔNG cài Firebase Unity SDK / CocoaPods** → chỉ dùng Firebase Realtime Database REST thuần `UnityWebRequest`.
- **KHÔNG tạo nhiều Unity Scene** → chỉ dùng `SampleScene.unity` + Overlay Canvas 2D.
- **KHÔNG build Android hay Multiplayer.**

## 5. Kịch bản Demo Bảo vệ (3 phút chuẩn)
1. *(0:00 – 0:35)* Mở app trên iPhone `Dphuong` -> Quét bàn thật qua camera ARKit -> Chạm đặt chim (lưới vàng tự ẩn, bóng đổ thật trên mặt bàn) -> Vuốt ve chim bắn tim & đổi biểu cảm mắt.
2. *(0:35 – 1:25)* Bấm **Quét Đồ Ăn AI** -> Chĩa camera vào quả táo / chai nước thật -> Server Docker chạy **YOLOv8n ONNX** nhận diện -> Quả táo 3D bay tới mỏ, chim cúi ăn (`Eat`), thanh `Hunger` tăng, hiện độ tin cậy nhận diện.
3. *(1:25 – 2:10)* Bấm **Mini-Game 2D** -> Hứng trái cây rơi 20–30s -> Thoát về AR mượt mà chim vẫn đứng đúng chỗ trên bàn -> Thanh `Mood` và `Coin` tăng.
4. *(2:10 – 2:45)* Mở tab **Firebase Console** chứng minh số `hunger`/`mood`/`coin` và log sự kiện vừa nhảy realtime từ iPhone; tắt app mở lại vẫn giữ đúng chỉ số.
5. *(2:45 – 3:00)* Mở terminal chạy `docker compose ps`, `docker images` (`< 400MB`) và trang `/docs` Swagger của FastAPI.
