# PRD — AR Smart Sparrow Pet (Solo Edition — 9 Ngày, Không Chat AI)

## 1. Bài toán & Đối tượng sử dụng
**AR Smart Sparrow Pet (Pip)** là ứng dụng di động nuôi thú cưng chim sẻ 3D thực tế tăng cường (AR) trên iPhone, tích hợp **nhận diện thức ăn thật ngoài đời bằng Deep Learning (YOLOv8n ONNX)** qua camera, tương tác chăm sóc & biểu cảm mắt, **Mini-game 2D Hứng Trái Cây**, đồng bộ đám mây **Firebase REST**, và máy chủ AI đóng gói bằng **Docker** tự chủ hoàn toàn.

- **Đối tượng sử dụng:** Sinh viên / người dùng trẻ thích thú cưng ảo tương tác AR trên bàn học, đồng thời đáp ứng toàn diện tiêu chí đồ án môn *Công nghệ mới trong phát triển ứng dụng (Unity)*.
- **Người thực hiện:** **Phương (Solo 100%)** · **Thời hạn bảo vệ:** `11/12/2026` (9 ngày: `02/12 → 11/12`).
- **Phần cứng chính thức:** Máy Mac (Unity `6000.3.21f1` + Xcode + Docker `29.8.1`) & iPhone thật (`Dphuong`, màn hình dọc Portrait).

## 2. Bản đồ Tiêu chí Chấm điểm (100/100) ↔ Tính năng Demo

| Tiêu chí chấm điểm | Trọng số | Tính năng chứng minh trực tiếp khi bảo vệ |
|---|---|---|
| **1. Unity 2D & 3D** | **20đ** | **3D:** Chú chim `Sparrow` (18 anim Layer 0 + 21 eye shapekey Layer 1), Contact Shadow + `URPShadowCatcher` bóng đổ thật, vòng hào quang, quả táo 3D bay Bezier. **2D:** HUD thanh `Hunger`/`Mood`/`Coin` + **Mini-game 2D Hứng Trái Cây 30s** (Canvas Overlay). |
| **2. AR & Deep Learning** | **20đ** | **AR:** Camera thật ARKit (`ARBackgroundRendererFeature`), quét mặt bàn, hồng tâm ngắm, ẩn lưới vàng sau khi đặt, đồng bộ ánh sáng thật (`ARLightSync`), chạm vuốt ve. **DL:** Model **YOLOv8n ONNX** chạy thật trong Docker nhận diện thức ăn ngoài đời (`apple`, `banana`, `orange`, `sandwich`, `bottle`, `cup`, `cake`) qua `/api/v1/vision`. |
| **3. Mobile Deployment** | **20đ** | Build & chạy mượt trực tiếp trên **iPhone thật (`Dphuong`)** qua Xcode (màn hình dọc Portrait, 0 crash). |
| **4. Cloud IO** | **20đ** | Lưu/đọc chỉ số thú cưng (`hunger`, `mood`, `coin`) và nhật ký ăn uống/chơi game lên **Firebase Realtime Database REST** (nhảy số trực tiếp trên Firebase Console khi demo). |
| **5. Docker** | **20đ** | Đóng gói hoàn chỉnh **FastAPI + YOLOv8n ONNX (`onnxruntime` CPU)** thành container tự chủ `< 400MB`, chạy 1 lệnh `docker compose up --build` (cổng `8000`) và deploy cloud (Render/Railway) hoặc chạy LAN không cần API key ngoài. |
| **6. Supporting Work** | **0đ bị trừ** | `AGENTS.md` + `docs/`, Git sạch không lộ secret, fallback offline không crash khi mất mạng, video demo dự phòng 3–5 phút & slide/báo cáo đầy đủ. |

## 3. MVP & Luồng người dùng chính
1. **Đặt thú cưng AR lên mặt bàn thật:** Quét mặt bàn qua camera thật, thấy hồng tâm xanh ngọc, chạm đặt `Sparrow`; lưới vàng biến mất, chim có bóng đổ thật và vòng hào quang nhẹ.
2. **Chăm sóc, Vuốt ve & Biểu cảm cảm xúc:** Chạm vào thân chim để vuốt ve (`Clicked` + `Eyes_Happy` + tim bay + tăng `Mood`); bấm **Cho Ăn** để ném quả táo 3D bay theo đường cong Bezier tới mỏ chim (`Eat` + `Eyes_Excited` + hồi `Hunger`). Đói/buồn tự đổi mắt sang `Eyes_Sad` / `Idle_B`.
3. **Quét đồ ăn thật bằng AI Vision (YOLOv8n ONNX):** Bấm **Quét Đồ Ăn**, chĩa camera iPhone vào táo/chuối/cam/bánh mì/chai nước thật; Docker chạy YOLOv8n nhận diện → táo 3D bay tới mỏ, hồi `Hunger`, thưởng `Coin` + `Mood`, hiển thị tên món & `confidence`.
4. **Chơi Mini-Game 2D kiếm Coin:** Bấm **Mini-Game** mở Overlay Canvas 2D ngay trong `SampleScene.unity` (không mất AR), kéo giỏ hứng trái cây rơi 30s tăng `Coin` và `Mood`.
5. **Đồng bộ Cloud (Firebase REST):** Lưu cục bộ (`PlayerPrefs`) + đồng bộ Firebase Realtime Database REST; tắt app mở lại giữ nguyên chỉ số.

## 4. Phạm vi KHÔNG làm (Out of Scope)
- **KHÔNG** làm Chat AI / DeepSeek / Speech-to-Text (tránh lỗi bàn phím iOS che UI, lỗi font input và phụ thuộc API key bên thứ 3).
- **KHÔNG** cài Firebase Unity SDK / CocoaPods (chỉ dùng Firebase RTDB REST thuần `UnityWebRequest`).
- **KHÔNG** tạo nhiều Unity Scene cho Mini-game (chỉ dùng `SampleScene.unity` + Overlay Canvas 2D).
- **KHÔNG** build Android hay Multiplayer.

## 5. Kịch bản Demo Bảo vệ (3 phút chuẩn)
1. *(0:00 – 0:35)* Mở app trên iPhone `Dphuong` → Quét bàn thật → Chạm đặt chim (ẩn lưới vàng, lộ bóng đổ thật) → Vuốt ve chim bắn tim.
2. *(0:35 – 1:25)* Bấm **Quét Đồ Ăn AI** → Chĩa camera vào quả táo/chai nước thật → Docker YOLOv8n ONNX nhận diện → Táo 3D bay vào mỏ, thanh `Hunger` tăng.
3. *(1:25 – 2:10)* Bấm **Mini-Game 2D** → Hứng trái cây 20–30s → Đóng về AR mượt mà chim vẫn đứng đúng chỗ → `Mood` và `Coin` tăng.
4. *(2:10 – 2:45)* Mở **Firebase Console** chứng minh số `hunger`/`mood`/`coin` & event vừa nhảy realtime; tắt app mở lại giữ nguyên số.
5. *(2:45 – 3:00)* Trình chiếu terminal `docker compose ps`, `docker images` (`< 400MB`) và `/docs` Swagger của FastAPI.
