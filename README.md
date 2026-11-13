# 🐦 AR Smart Sparrow Pet

> **Đồ án môn học:** Công nghệ mới trong phát triển ứng dụng (Unity)  
> **Nhóm thực hiện:**
> - **Phương (TV1):** AR & 3D Lead, iOS Mobile Deployment
> - **Phú (TV2):** Unity 2D HUD, Mini-game 2D & Cloud IO (Firebase)
> - **Thiện (TV3):** AI Deep Learning (DeepSeek-R1 & YOLOv8) & Docker Backend

---

## 📖 Giới thiệu đề tài
**AR Smart Sparrow Pet** là ứng dụng nuôi thú cưng ảo thực tế tăng cường (AR) kết hợp Trí tuệ nhân tạo (AI):
- **AR & 3D:** Quét mặt bàn bằng ARKit (iOS), đặt chú chim sẻ 3D sống động với 15 animation và 20 biểu cảm mắt.
- **AI Đọc cảm xúc & Trò chuyện:** Tích hợp **DeepSeek-R1** đóng vai chú chim sẻ Pip để tâm sự, thấu cảm và tự động đổi biểu cảm / hành động.
- **AI Nhận diện Thức ăn thật:** Tích hợp **YOLOv8** nhận diện quả táo, chuối, chai nước ngoài đời thật để cho thú cưng ăn.
- **Unity 2D & Mini-game:** Hệ thống chỉ số No/Vui/Coin và trò chơi 2D hứng trái cây rơi trong 30 giây.
- **Cloud IO:** Đồng bộ trạng thái thú cưng thời gian thực lên **Firebase Realtime Database**.
- **Docker:** Đóng gói toàn bộ máy chủ AI Backend bằng Docker container chạy độc lập trên cổng 8000.

---

## 🛠️ Cấu trúc dự án
```
├── AR SMART EMOTION PET/   # Mã nguồn Unity 6 (URP + ARKit iOS)
├── backend/                # Server AI FastAPI + Docker (DeepSeek + YOLOv8)
├── ask_deepseek.py         # Công cụ cầu nối suy luận AI
├── KE_HOACH_DO_AN_...docx  # Báo cáo kế hoạch & phân công chi tiết
└── README.md
```

---

## 🚀 Hướng dẫn khởi chạy

### 1. Khởi động AI Backend (Docker)
```bash
cd backend
docker compose up --build
```
Server sẽ chạy tại `http://localhost:8000`. Xem tài liệu API tại `http://localhost:8000/docs`.

### 2. Mở dự án Unity
- Yêu cầu: **Unity 6 (6000.x)** hoặc Unity 2022.3 LTS.
- Mở thư mục `AR SMART EMOTION PET` bằng Unity Hub.
- Nền tảng: iOS (Build sang Xcode và nạp vào iPhone).
