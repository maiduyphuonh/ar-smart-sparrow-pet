# DESIGN — AR Smart Sparrow Pet (Solo Edition — Không Chat AI)

## 1. Phong cách tổng thể & Hướng màn hình
- **Hướng màn hình chuẩn:** **Portrait (Màn hình dọc)** để cầm 1 tay quét camera AR, vuốt ve chim và kéo giỏ Mini-game 2D tự nhiên.
- **Thẩm mỹ 3D/AR:** Sạch sẽ, chân thực — **ưu tiên để lộ nền bàn thật từ camera ARKit** kết hợp chú chim `Sparrow.prefab` (scale `0.4`), bóng đổ thật (`URPShadowCatcher.shader`), Contact Shadow mềm và vòng hào quang mảnh `PetAuraRing`.
- **Tiểu cảnh (`PetDioramaDecorator`):** Mặc định **tắt các khối cỏ vuông procedural** (`buildProceduralPropsWhenEmpty = false`) để tránh trông thô; chỉ bật tự động khi bạn kéo prefab cây/hoa Low-Poly từ Asset Store vào `customPropPrefabs`.

## 2. Bảng màu & Hiệu ứng AR
| Thành phần | Màu sắc / Tham số | Script quản lý |
|---|---|---|
| Hồng tâm quét bàn | Xanh ngọc `(0.25, 0.92, 0.72, 0.9)` | `PlacementReticle.cs` |
| Vòng hào quang chân chim | Xanh lơ nhạt `(0.45, 0.88, 1.0, 0.65)` | `PetAuraRing.cs` |
| Bóng tiếp xúc & Bóng đổ thật | Radial alpha `0.55` + `URPShadowCatcher.shader` | `PetAuraRing.cs` |
| Hạt tim vuốt ve / ăn mừng | Hồng phấn `(1.0, 0.35, 0.55, 1.0)` | `ARPetController.cs` |
| Táo 3D bay Parabol | Táo đỏ + cuống nâu + lá xanh + vụn táo `AppleCrumbFX` | `FeedAppleVFX.cs` |

## 3. Logic Chỉ số Thú cưng (`PetStats`) & Phản ứng Cảm xúc
- **3 chỉ số cốt lõi:**
  - `hunger` (`0–100`, khởi đầu `80`): Độ no. Tự giảm `-2` mỗi 60 giây.
  - `mood` (`0–100`, khởi đầu `80`): Tâm trạng. Tự giảm `-1` mỗi 90 giây.
  - `coin` (`>= 0`, khởi đầu `20`): Tiền xu kiếm được từ Quét đồ ăn AI và Mini-game 2D.
- **Tự động đổi cảm xúc theo chỉ số (khi đứng yên):**
  - `hunger < 30` → `Idle_B` + `Eyes_Sad` (đói bụng).
  - `mood < 35` → `Sit` + `Eyes_Cry` (buồn, cần vuốt ve hoặc chơi Mini-game).
  - `mood >= 75 && hunger >= 50` → `Idle_A` + `Eyes_Happy` / `Eyes_Blink` (vui vẻ khỏe mạnh).
- **Tác động từng hành động:**
  - **Vuốt ve (`OnPetted`):** `Clicked` + `Eyes_Happy` + tim bay + `mood +5`.
  - **Cho Ăn nhanh (`FeedApple`):** Ném táo 3D + `Eat` + `Eyes_Excited` + `hunger +15`, `mood +5`.
  - **Quét Đồ Ăn AI (`ARFoodScanner`):** Nhận diện món thật bằng YOLOv8n → ném táo 3D + `Eat` + `Eyes_Excited` + `hunger +10..25`, `mood +10`, `coin +5`.
  - **Mini-Game 2D (`CatchFruitOverlayUI`):** Mỗi quả hứng được `+2 Coin`, `+2 Mood` (tối đa `+25 Mood/ván`); đóng game chim nhảy mừng `Jump` + `Eyes_Happy`.

## 4. Ánh xạ Animator `AC_Sparrow.controller` (2 Layer)
- **Layer 0 (`PetAnimationStateMachine.cs`):**
  `idle` → `Idle_A` · `happy` → `Bounce` · `excited`/`play` → `Jump` · `sad` → `Idle_B` · `eat` → `Eat` · `sleep` → `Sit` · `clicked` → `Clicked` · `roll` → `Roll` · `fly` → `Fly`. Tự trả về `Idle_A` sau `2.5s`.
- **Layer 1 (`FaceShapekeyController.cs`):**
  `happy` → `Eyes_Happy` · `sad` → `Eyes_Sad` · `cry` → `Eyes_Cry` · `excited` → `Eyes_Excited` · `sleep` → `Eyes_Sleep` · `annoyed` → `Eyes_Annoyed` · mặc định → `Eyes_Blink`.

## 5. Bố cục UI 2D (`HUDController` + `CatchFruitOverlayUI`)
> **Lưu ý chống lỗi font:** Không dùng ký tự emoji Unicode trong `OnGUI` hay font mặc định (tránh hiện ô vuông `□`); trên Canvas 2D dùng text ASCII/font có hỗ trợ tiếng Việt hoặc icon Sprite sạch.

- **Top Bar (SafeArea tránh Dynamic Island iPhone):**
  - 2 thanh Slider bo tròn: **Do No (Hunger)** màu cam/xanh lá, **Vui Ve (Mood)** màu hồng/vàng, và bộ đếm **Coin**.
  - Góc trên phải: chấm báo trạng thái đồng bộ **Cloud** + nút nhỏ **Dat Lai** (đặt lại vị trí chim).
- **Toast / Status Banner (trên đầu màn hình hoặc `SpeechBubbleUI`):**
  - Hiển thị thông báo ngắn từ chim & kết quả YOLOv8 (VD: `"AI phat hien: Apple (87%) +20 No!"`).
- **Bottom Action Dock (3 nút lớn dễ bấm bằng ngón cái):**
  1. **Cho An** — Ném táo 3D cho chim ăn ngay.
  2. **Quet Do An (AI)** — Chụp camera iPhone gửi YOLOv8n ONNX nhận diện đồ ăn thật.
  3. **Mini-Game 2D** — Mở Overlay Hứng Trái Cây 30 giây.
- **Luật Mini-Game 2D (`CatchFruitOverlayUI`):**
  - Panel bán trong suốt phủ màn hình dọc, thời lượng **30 giây**.
  - Người chơi kéo ngón tay ngang ở nửa dưới để di chuyển giỏ hứng trái cây rơi (táo đỏ, chuối vàng, cam).
  - Hết giờ hiện tổng điểm + số Coin/Mood nhận được + nút **Quay Lai AR** (đóng Overlay không reset AR).
