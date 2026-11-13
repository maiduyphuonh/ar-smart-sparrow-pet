# 📋 BẢNG KẾ HOẠCH & ĐẶC TẢ ĐỒ ÁN CHI TIẾT — AR SMART SPARROW PET
**Môn học:** Công nghệ mới trong phát triển ứng dụng (Unity)  
**Thời hạn bảo vệ:** 11/12 · **Nhóm:** 3 thành viên: **Phương (TV1) · Phú (TV2) · Thiện (TV3)**  
**Mục tiêu điểm số:** 100/100 Điểm chuẩn (Chống triệt để việc bị trừ 20đ Supporting Work)  
*Được đồng thiết kế và suy luận kiến trúc bởi Antigravity & DeepSeek-R1*

---

## 0. KIẾN TRÚC TỔNG THỂ HỆ THỐNG (CHỐT VĨNH VIỄN)

```
iPhone của Phương (Unity 6 + ARKit)
├─ AR Scene  ──► ARPlacementController (Phương)
│              └─► ARPetController ─► PetAnimationStateMachine
│                                   └─► FaceShapekeyController
├─ UI Canvas ──► HUDController (Phú) ◄── PetStats (Phú)
│              └─► CatchFruitGame (Phú)
│              └─► ChatPanelUI (Phương) ──► BackendClient (Thiện) ──┐
└─ FirebaseManager (Phú) ──► Firebase RTDB                         │
                                                                   ▼
Mac / Cloud của Thiện (Docker Container)
└─ FastAPI :8000
   ├─ POST /api/v1/chat   ──► DeepSeek API (LLM Reasoner/Chat + Action Tagger)
   └─ POST /api/v1/vision ──► YOLOv8 (Food Object Detection)
```

### Luồng tương tác bắt buộc:
1. **Luồng Chat & Cảm xúc (Phương + Thiện):**  
   `ChatPanelUI` → `BackendClient.ChatAsync()` → `POST /api/v1/chat` → DeepSeek phân tích → Trả về `{reply, action, eye, mood_delta, coin_delta}` → `ARPetController.PlayAnim(action)` + `FaceShapekeyController.SetShape(eye)` + `PetStats.ApplyDelta()`.
2. **Luồng Nhận diện đồ ăn thật (Phương + Thiện):**  
   Camera iPhone chụp ảnh → encode JPG → `POST /api/v1/vision` → YOLOv8 phát hiện trái cây/đồ uống thật ngoài đời → `{food_item, hunger_restore}` → `ARPetController.PlayAnim("Eat")` + `PetStats.Feed()`.
3. **Luồng Lưu trữ Cloud (Phú):**  
   Mọi biến động của `PetStats` (Hunger, Mood, Coin) được debounce 1s và tự động đẩy lên Firebase Realtime Database qua `FirebaseManager.SaveStats()`.

### Cấu trúc cây thư mục chuẩn (Tạo từ Tuần 1):
```
Assets/
  Scripts/
    Core/         GameManager.cs, AppConfig.cs (ScriptableObject), SceneLoader.cs
    AR/           ARPlacementController.cs, ARPetController.cs,
                  PetAnimationStateMachine.cs, FaceShapekeyController.cs (Phương)
    Pet/          PetStats.cs, PetStatsSO.cs (Phú)
    UI/           HUDController.cs (Phú), ChatPanelUI.cs (Phương), SpeechBubbleUI.cs (Phương)
    MiniGame/     CatchFruitGame.cs, FallingFruit.cs, MiniGameManager.cs (Phú)
    Net/          BackendClient.cs, DTO.cs (Thiện)
    Cloud/        FirebaseManager.cs, FirebaseDTO.cs (Phú)
    Utils/        JsonHelper.cs, SimulatedNetworkDelay.cs
  Prefabs/        PetRoot.prefab, Fruit.prefab, HUD.prefab
  Scenes/         Bootstrap.unity, ARScene.unity, MiniGame.unity
backend/
  app/
    main.py
    routers/      chat.py, vision.py, health.py
    services/     deepseek_client.py, yolo_service.py, action_parser.py
    models/       schemas.py
  Dockerfile
  docker-compose.yml
  requirements.txt
  .env
  .gitignore
```

---

## 1. PHÂN CÔNG NHIỆM VỤ CỤ THỂ CHO TỪNG THÀNH VIÊN

### 🟦 PHƯƠNG — Thành viên 1: AR & 3D Lead (Kiến trúc tương tác AR)
* **Trọng số điểm phụ trách chính:** 20đ AR & Deep Learning (phía Client) + Đồ họa 3D + UI Chat AR + Mobile Deployment.
* **Tài nguyên 3D chính thức:** `Assets/Quirky Series Ultimate/FREE/Prefabs/Sparrow.prefab` (chú chim sẻ có sẵn 15 animation và 20 Shapekey mắt).
* **Danh sách file & hàm cụ thể cần cài đặt:**

| File cần tạo/sửa | Tên Class | Các hàm public BẮT BUỘC phải có | Nhiệm vụ kỹ thuật chi tiết của Phương |
|---|---|---|---|
| `Scripts/AR/ARPlacementController.cs` | `ARPlacementController` | `void EnablePlacement()`, `void DisablePlacement()`, `event Action<GameObject> OnPetPlaced`, `void ResetPlacement()` | Quét mặt bàn bằng `ARRaycastManager`, nhận diện điểm chạm (New Input System), sinh ra chú chim `Sparrow` trên mặt bàn iPhone. |
| `Scripts/AR/ARPetController.cs` | `ARPetController` (Singleton `Instance`) | `void PlayAnim(string name)`, `void SetEye(string shapeName)`, `void LookAtCamera()`, `void Shake()`, `bool IsBusy` | Nhận lệnh để điều khiển `Animator` và `SkinnedMeshRenderer` của chú chim sẻ. |
| `Scripts/AR/PetAnimationStateMachine.cs` | `PetAnimationStateMachine` | `void Play(string actionTag)`, `event Action<string> OnAnimFinished` | Ánh xạ các nhãn hành động từ DeepSeek/Server sang animation thật của chim sẻ. |
| `Scripts/AR/FaceShapekeyController.cs` | `FaceShapekeyController` | `void SetShape(string name)`, `void BlendTo(string name, float duration)` | Kích hoạt biểu cảm mắt (`Eyes_Happy`, `Eyes_Sad`, `Eyes_Cry`, `Eyes_Sleep`...). |
| `Scripts/UI/ChatPanelUI.cs` | `ChatPanelUI` | `void Open()`, `void Close()`, `Task SendAsync()`, `void AppendBubble(string who, string text)` | Khung chat 2D trên màn hình AR để người dùng nhập văn bản tâm sự với chim sẻ. |
| `Scripts/UI/SpeechBubbleUI.cs` | `SpeechBubbleUI` | `void Show(string text, float duration)`, `void Hide()` | Bóng thoại 3D (World-space Canvas) lơ lửng trên đầu chú chim sẻ khi chim trả lời. |

**Bảng ánh xạ Animation chú chim sẻ (Sparrow):**
* `Idle` ➔ `Idle_A`
* `Happy` ➔ `Bounce` hoặc `Jump`
* `Sad` ➔ `Sit` hoặc `Idle_B`
* `Eat` ➔ `Eat` (cúi mổ thức ăn)
* `Clicked` ➔ `Clicked` (khi ngón tay chọc vào chim)
* `Roll` ➔ `Roll` (lăn tròn vui sướng)

**Bảng ánh xạ Shapekey mắt:**
* `Happy` ➔ `Eyes_Happy`
* `Sad` ➔ `Eyes_Sad`
* `Cry` ➔ `Eyes_Cry` (rơi giọt nước mắt `Teardrop`)
* `Sleep` ➔ `Eyes_Sleep`

---

### 🟩 PHÚ — Thành viên 2: Unity 2D & Cloud IO Lead
* **Trọng số điểm phụ trách chính:** 20đ Unity 2D (HUD + Mini-game) + 20đ Cloud IO (Firebase) + Đóng góp Mobile Deployment.
* **Danh sách file & hàm cụ thể cần cài đặt:**

| File cần tạo/sửa | Tên Class | Các hàm public BẮT BUỘC phải có | Nhiệm vụ kỹ thuật chi tiết của Phú |
|---|---|---|---|
| `Scripts/Pet/PetStats.cs` | `PetStats` (Singleton) | `int Hunger, Mood, Coin`, `void ApplyDelta(int h, int m, int c)`, `void Feed(int restore)`, `void AddCoin(int amount)`, `event Action<PetStats> OnChanged` | Quản lý chỉ số thú cưng (0–100), tự động suy giảm độ no/tâm trạng theo thời gian. |
| `Scripts/Pet/PetStatsSO.cs` | `PetStatsSO` (ScriptableObject) | `int hungerDecayPerMin`, `int coinPerFruit`, `int minigameDuration` | Chứa các tham số cấu hình game để cân chỉnh cân bằng mà không cần build lại code. |
| `Scripts/UI/HUDController.cs` | `HUDController` | `void Bind(PetStats stats)`, `void Refresh(PetStats s)` | Cập nhật các thanh trượt Slider máu/độ no, thanh vui vẻ và số lượng Coin trên giao diện 2D. |
| `Scripts/MiniGame/CatchFruitGame.cs` | `CatchFruitGame` | `void StartGame()`, `void EndGame()`, `void OnFruitCaught(FallingFruit fruit)`, `event Action<int> OnGameEnd` | Vòng lặp trò chơi mini-game 2D hứng trái cây trong 30 giây. |
| `Scripts/MiniGame/FallingFruit.cs` | `FallingFruit` | `void Init(Vector2 velocity, int coinValue)` | Xử lý vật lý 2D `Rigidbody2D` và va chạm `OnTriggerEnter2D` của từng quả trái cây rơi xuống giỏ. |
| `Scripts/MiniGame/MiniGameManager.cs` | `MiniGameManager` | `void OpenMiniGame()`, `void CloseMiniGame()` | Tải màn chơi `MiniGame.unity` dạng Additive Scene đè lên màn hình AR. |
| `Scripts/Cloud/FirebaseManager.cs` | `FirebaseManager` (Singleton) | `Task InitAsync(string uid)`, `Task<bool> SaveStats(PetStatsSnapshot s)`, `Task<PetStatsSnapshot> LoadStats()`, `Task PushMoodLog(string mood, string note)` | Đọc và ghi dữ liệu người dùng lên Firebase Realtime Database. |
| `Scripts/Cloud/FirebaseDTO.cs` | `StatsDTO`, `MoodLogDTO` | `[Serializable] class StatsDTO` | Định dạng cấu trúc dữ liệu gửi lên Firebase. |

---

### 🟥 THIỆN — Thành viên 3: AI Deep Learning & Docker Backend Lead
* **Trọng số điểm phụ trách chính:** 20đ Docker + 20đ Deep Learning (DeepSeek-R1 / DeepSeek-Chat + YOLOv8 Food Detection).
* **Danh sách file & endpoint BẮT BUỘC:**

| File cần tạo/sửa | Chức năng cụ thể | Nhiệm vụ kỹ thuật chi tiết của Thiện |
|---|---|---|
| `backend/app/main.py` | FastAPI App Root | Khởi tạo server, nạp model YOLOv8 khi khởi động, cấu hình CORS cho phép Unity gọi. |
| `backend/app/routers/chat.py` | `POST /api/v1/chat` | Nhận tin nhắn từ Unity ➔ Gửi sang DeepSeek API ➔ Nhận phản hồi và phân tách Action Tag. |
| `backend/app/routers/vision.py` | `POST /api/v1/vision` | Nhận ảnh camera từ Unity (multipart) ➔ YOLOv8 nhận diện đồ ăn thật ➔ Trả về tên món và số điểm no phục hồi. |
| `backend/app/services/deepseek_client.py` | `ask_deepseek()` | Kết nối DeepSeek API bằng `httpx.AsyncClient` qua API Key chính thức. |
| `backend/app/services/action_parser.py` | `parse_action()` | Dùng Regex bóc tách thẻ lệnh: `[ANIM:Jump][EYE:Eyes_Happy][MOOD:+10][COIN:+5]`. |
| `backend/app/services/yolo_service.py` | `predict_food()` | Chạy model `yolov8n.pt`, ánh xạ các nhãn đồ ăn (apple, banana, bottle, sandwich, cup...). |
| `backend/Dockerfile` & `docker-compose.yml` | Container hóa | Đóng gói toàn bộ máy chủ thành 1 container duy nhất, chạy độc lập trên cổng 8000. |
| `Scripts/Net/BackendClient.cs` | Unity C# API Client | Viết sẵn class C# cho Phương và Phú gọi: `ChatAsync()` và `AnalyzeFoodAsync()`. |

**Bảng ánh xạ thức ăn thật (YOLOv8 FOOD_MAP):**
* `apple` (quả táo): +15 Độ no (Hunger)
* `banana` (quả chuối): +12 Độ no
* `sandwich` (bánh mì): +25 Độ no
* `orange` (quả cam): +12 Độ no
* `bottle` (chai nước) / `cup` (cốc nước): +10 Độ no

---

## 2. HỢP ĐỒNG DỮ LIỆU CHUẨN (API CONTRACTS — KHÓA VĨNH VIỄN)

### API 1: Chat tâm sự cùng Thú cưng (`POST /api/v1/chat`)
* **Request (Từ Unity gửi lên):**
```json
{
  "user_id": "user_phuong_ios_01",
  "message": "Hôm nay mình bị điểm kém, buồn quá chim sẻ ơi",
  "pet": {
    "hunger": 75,
    "mood": 40,
    "coin": 50
  }
}
```
* **Response (Server trả về cho Unity):**
```json
{
  "reply": "Chíp chíp! Đừng nản lòng bạn ơi, một bài kiểm tra không đánh giá hết bạn đâu. Mình luôn ở đây bên bạn!",
  "action": "Bounce",
  "eye": "Eyes_Sad",
  "mood_delta": 10,
  "coin_delta": 2
}
```

### API 2: Nhận diện đồ ăn thật (`POST /api/v1/vision`)
* **Request:** Gửi file ảnh chụp từ Camera iPhone dạng `multipart/form-data` (trường `file`).
* **Response:**
```json
{
  "found": true,
  "food_item": "apple",
  "hunger_restore": 15,
  "confidence": 0.92,
  "message": "Chíp chíp! Cảm ơn bạn vì quả táo ngon lành!"
}
```

---

## 3. LỘ TRÌNH THỰC THI 5 TUẦN CHI TIẾT TỪNG NGÀY (D1 ➔ D35)

### 🗓️ TUẦN 1: Thiết lập Nền tảng & Khóa hợp đồng (D1 – D7)
* **D1:**
  * **Phương:** Tổ chức lại thư mục `Assets/Scripts/AR/`, tạo các file rỗng theo bảng phân công. Mở `Sparrow.prefab` kiểm tra danh sách 15 animation và 20 shapekey mắt.
  * **Phú:** Tạo thư mục `Scripts/Pet/`, `Scripts/UI/`, `Scripts/Cloud/`. Hoàn thành class `PetStats.cs` có đầy đủ logic cộng trừ máu/no/coin.
  * **Thiện:** Cài đặt FastAPI local, kiểm tra chạy `python3 main.py` cổng 8000, tạo file `.env` bảo mật API key.
* **D2:**
  * **Phương:** Hoàn thiện `ARPlacementController.cs` chạm mặt bàn đặt chú chim sẻ (đã test mượt trên iPhone).
  * **Phú:** Dựng khung giao diện 2D Canvas `HUDController.cs` gồm 3 thanh Slider (Hunger, Mood, Coin) liên kết với `PetStats.cs`.
  * **Thiện:** Dựng router `chat.py` kết nối DeepSeek API, test qua cURL trả về JSON chuẩn.
* **D3:**
  * **Phương:** Viết `ARPetController.cs` gọi được lệnh chạy animation `Idle_A` và chớp mắt `Eyes_Happy`.
  * **Phú:** Khởi tạo dự án Firebase trên web, tích hợp SDK Firebase Unity vào project.
  * **Thiện:** Viết module `action_parser.py` dùng regex tách thẻ lệnh `[ANIM:...][EYE:...]`.  
  👉 **CỘT MỐC 1 (D3): KHÓA HỢP ĐỒNG API CONTRACT GIỮA PHƯƠNG, PHÚ, THIỆN.**
* **D4:**
  * **Thiện:** Viết xong file C# `BackendClient.cs` và `DTO.cs` gửi sang cho Phương và Phú nạp vào Unity.
  * **Phương:** Ghép `BackendClient` vào giao diện chat, test gửi tin nhắn từ Unity lên server local nhận kết quả.
  * **Phú:** Kết nối hàm `SaveStats` và `LoadStats` với Firebase Realtime Database.
* **D5 – D7:**
  * **Thiện:** Viết `Dockerfile` và `docker-compose.yml`, kiểm tra lệnh `docker compose up` chạy container ổn định.
  * **Phú:** Dựng prototype Mini-game 2D hứng trái cây (1 giỏ hứng, 1 loại quả rơi).
  * **Phương:** Build bản kiểm tra lên iPhone. **Tag Git `v0.1`**.

---

### 🗓️ TUẦN 2: Phát triển chuyên sâu từng Module (D8 – D14)
* **D8 – D10:**
  * **Phương:** Lập trình mượt mà 20 Shapekey mắt bằng Coroutine chuyển cảnh trong 0.3s. Tạo bóng thoại 3D `SpeechBubbleUI` lơ lửng trên đầu chim.
  * **Phú:** Hoàn thiện Mini-game 2D: thêm đồng hồ đếm ngược 30 giây, tính điểm, kết thúc ván cộng xu vào `PetStats`.
  * **Thiện:** Tích hợp model YOLOv8 vào `vision.py`, viết hàm nhận diện ảnh trái cây và kiểm tra độ chính xác.
* **D11 – D14:**
  * **Phương:** Viết script chụp khung hình từ camera AR gửi lên API `/vision` của Thiện.
  * **Phú:** Lập trình cơ chế tự động đồng bộ Firebase 2 chiều khi chỉ số thú cưng thay đổi.
  * **Thiện:** Tinh chỉnh System Prompt của DeepSeek để chú chim sẻ trả lời cực kỳ đáng yêu, tự nhiên và chuẩn xác về hành động.
  * 👉 **CỘT MỐC 2 (D14): HỆ THỐNG CHẠY THÔNG SUỐT TỪNG PHẦN.**

---

### 🗓️ TUẦN 3: Tích hợp Toàn diện & Thử nghiệm Thực địa (D15 – D21)
* **D15:** Cả 3 ghép nối toàn bộ Scenes: `Bootstrap.unity` ➔ `ARScene.unity` ➔ Additive `MiniGame.unity`.
* **D16 – D17:** **Build bản tích hợp lên iPhone thật của Phương:**
  * Quét mặt bàn ➔ Đặt chim sẻ ➔ Trò chuyện với DeepSeek ➔ Chim nhảy múa ➔ Mở camera quét quả táo thật ➔ Chim cúi mổ ăn ➔ Chỉ số tăng trên màn hình 2D của Phú ➔ Dữ liệu nhảy tức thì trên Firebase Console.
* **D18 – D21:** Phương, Phú, Thiện ghi nhận toàn bộ lỗi phát sinh khi chạy trên điện thoại thật và cùng nhau sửa dứt điểm.

---

### 🗓️ TUẦN 4: Tối ưu Hiệu năng & Tiêu chí "Không Bị Trừ 20 Điểm" (D22 – D28)
* **D22 – D24:**
  * **Phương:** Tối ưu FPS trên iPhone: Đảm bảo AR chạy mượt ≥ 60 FPS, không nóng máy.
  * **Phú:** Dọn dẹp mã nguồn UI: Xóa sạch các asset rác không dùng, xóa các lệnh `Debug.Log` thừa thãi.
  * **Thiện:** Tối ưu kích thước Docker Image và thời gian khởi động container < 60s.
  * Khóa tính năng (Feature Freeze - D27): Không thêm tính năng mới, tập trung tối đa vào độ ổn định.
* **D25 – D28:**
  * Test lặp lại 10 lần quy trình hoàn chỉnh từ lúc mở app đến khi tắt máy.
  * Đóng gói bản Release trên iPhone. **Tag Git `v1.0-rc1`**.

---

### 🗓️ TUẦN 5: Diễn tập & Hoàn thiện Hồ sơ Bảo vệ (D29 – D35 ➔ 11/12)
* **D29 – D30:** **Quay 03 Video Demo sắc nét dự phòng:**
  1. Video 1 (Phương demo - 45s): Quét bàn, đặt chim sẻ và trò chuyện tâm sự với DeepSeek AI.
  2. Video 2 (Phương + Thiện demo - 30s): Đưa camera quét quả táo/chai nước thật ngoài đời, chim sẻ cúi mổ ăn và tăng thanh độ no.
  3. Video 3 (Phú demo - 30s): Chơi mini-game 2D hứng trái cây và dữ liệu cập nhật theo thời gian thực trên Firebase.
* **D31 – D32:** Soạn Slide thuyết trình (Phương 5p, Phú 5p, Thiện 5p) và Báo cáo kỹ thuật DOCX.
* **D33 – D34:** Cả nhóm diễn tập thuyết trình thử nghiệm (Dry run), chuẩn bị sẵn các câu hỏi vấn đáp của thầy cô.
* **D35 (Ngày 11/12): BẢO VỆ ĐỒ ÁN VÀ ĐẠT ĐIỂM TỐI ĐA! 🏆**

---

## 4. HƯỚNG DẪN KHỞI ĐẦU "BẬT FILE NÀO — VIẾT GÌ TRƯỚC"

### Dành cho PHƯƠNG (AR 3D Lead):
1. Mở file `Assets/Scripts/AR/ARPlacementController.cs` vừa được quy hoạch:
   * Viết logic nhận diện mặt phẳng bàn qua `ARRaycastManager`.
   * Gán Prefab `Sparrow` để khi chạm tay vào lưới AR thì sinh ra chú chim sẻ.
2. Mở file `Assets/PetChatController.cs` (đã có sẵn):
   * Kết nối với `ChatPanelUI` để gửi nhận tin nhắn với DeepSeek.

### Dành cho PHÚ (Unity 2D & Cloud IO):
1. Mở thư mục `Assets/Scripts/Pet/`:
   * Tạo file `PetStats.cs` quản lý biến `Hunger`, `Mood`, `Coin` và hàm `ApplyDelta()`.
2. Tạo Scene `MiniGame.unity`:
   * Vẽ 1 chiếc giỏ 2D ở đáy màn hình, bắt sự kiện vuốt ngang ngón tay để hứng trái cây rơi.
3. Tạo file `FirebaseManager.cs`:
   * Viết hàm lưu và đọc `PetStats` từ Firebase Realtime Database.

### Dành cho THIỆN (AI & Docker Backend):
1. Mở thư mục `backend/`:
   * File `main.py`, `Dockerfile`, `docker-compose.yml`, `.env` đã có sẵn khung chuẩn.
2. Hoàn thiện router `vision.py`:
   * Nạp `from ultralytics import YOLO` và viết hàm phát hiện đồ ăn thật ngoài đời.
3. Chạy lệnh: `docker compose up --build` để khởi động server trên cổng 8000.

---

## 5. BẢNG CHECKLIST CHỐNG BỊ TRỪ 20 ĐIỂM (SUPPORTING WORK)

- [ ] **Mã nguồn Git chuẩn chỉ:** Có 3 nhánh làm việc độc lập của Phương, Phú, Thiện; lịch sử commit đều đặn, không có conflict code.
- [ ] **Bảo mật:** Không commit file `.env` chứa API key lên GitHub công khai.
- [ ] **Bản build Mobile (.ipa / Xcode):** Có sẵn trên iPhone của Phương, mở lên chạy ngay không bị văng.
- [ ] **Video demo chất lượng cao:** Đã quay sẵn và lưu trong máy tính/điện thoại (phòng khi phòng thi mất mạng Wi-Fi trường).
- [ ] **Slide & Báo cáo kỹ thuật:** Đầy đủ sơ đồ kiến trúc hệ thống, bảng ma trận phân công 3 bạn và ảnh chụp từng tính năng.
