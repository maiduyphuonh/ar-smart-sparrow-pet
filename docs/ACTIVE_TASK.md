# ACTIVE_TASK — Gọn Ngoài Cổng, Mở Rộng Khu Vườn Tương Tác & Bấm Để Di Chuyển / Nhảy Ăn Trên Cao

## Mục tiêu
1. **Làm sạch khu vực ngoài cổng:** Bỏ toàn bộ cây táo, hoa, bọ, bóng mọc xung quanh Pip ở ngoài cổng (`ARTablePlayground` / `PetDioramaDecorator`), chỉ giữ chú chim Pip đứng gọn gàng với vòng hào quang & bóng đổ thật bên phải Cổng AR.
2. **Mở rộng Khu Vườn Tương Tác bên trong Cổng AR Portal:** Đưa và mở rộng toàn bộ các tương tác vào bên trong khu vườn: thêm **Cây Táo Đỏ nhiều quả trên cành cao**, **Cây Táo Vàng**, **3 Cụm Hoa rực rỡ + Đom Đóm bay đậu trên hoa**, **Quả Bóng Đồ Chơi**, cùng **Hồ Nước** và **Rương Kho Báu**.
3. **Bỏ lắc điện thoại → Bấm để đi lại & Nhảy lên ăn đồ trên cao:**
   - Gỡ cơ chế lắc điện thoại (`DetectPhoneShake`) gọi chim chạy lại.
   - Chạm xuống mặt đất (bên trong khu vườn hoặc ngoài cổng): Pip **đi bộ / chạy lại đúng vị trí vừa bấm**.
   - Chạm vào vật thể trên cao (Quả Táo Đỏ / Táo Vàng trên tán cây, Đom Đóm đậu trên hoa/bay): Pip chạy tới bên dưới rồi **nhảy bật lên không trung** ăn/bắt trực tiếp tại chỗ.

## Phạm vi
### Làm
- **`ARPetController.cs`:**
  - Tắt tự động bật sân chơi ngoài cổng (`enableOutsideTablePlayground = false` mặc định); không dùng `DetectPhoneShake()`.
  - Thêm `WalkOrRunToPoint(Vector3)` (đi bộ nếu `< 1.1m`, chạy nếu `>= 1.1m`, quay nhìn camera khi tới nơi).
  - Nâng cấp `ChaseAndJumpEatTreeApple` & `ChaseAndLeapCatchFirefly` (bỏ trần nhảy `0.48m` cũ để Pip nhảy bật tới đúng độ cao `0.25m..1.65m` của táo/đom đóm trên tán cây trong vườn).
- **`ARPlacementController.cs`:**
  - Khi chạm mặt đất/bàn/bãi cỏ (cả trong vườn lẫn ngoài cổng): bỏ ngưỡng `>= 1.15m` cũ, gọi Pip **đi/chạy lại đúng điểm chạm** (khi ở trong vườn thì raycast mặt phẳng sàn vườn và kẹp trong sân cỏ).
  - Bắt chạm mọi `ARPortalInteractable` trong vườn.
- **`ARPortalWorldBuilder.cs` & `ARPortalController.cs`:**
  - Mở rộng `PortalInteractKind` gồm: `RedApple` (2 cây táo đỏ nhiều quả treo cao), `GoldenApple` (cây táo vàng trên cao), `FireflyFlower` (3 cụm hoa + con đom đóm bay/đậu tương tác), `ToyBall` (quả bóng 3D lăn nảy trong sân cỏ), `Pond` (hồ nước), `TreasureChest` (rương xu).
  - Đồng bộ chạm bóng (lăn trong ranh giới vườn), chạm đom đóm hoa (đom đóm tự bay qua lại giữa 3 cụm hoa, chạm vào Pip chạy tới nhảy lên bắt), chạm từng quả táo trên cao (Pip chạy tới dưới quả táo và nhảy vút lên ăn, quả ẩn tạm `12s` rồi mọc lại).
  - Tạm hoãn `guideAhead` khi người dùng vừa bấm gọi Pip đi tới một điểm đất hoặc tương tác trong vườn.

### KHÔNG làm
- Không sửa `Mobile_Renderer.asset`, `PC_Renderer.asset`, `AC_Sparrow.controller`, `backend/`, hay tạo Scene mới.
- Không xoá file `ARTablePlayground.cs` (chỉ tắt mặc định ngoài cổng để tránh mất tương thích).
- Không dùng emoji Unicode trên UI `Text`.

## Tiêu chí nghiệm thu
- [ ] Đặt Cổng AR ngoài đời: bên phải cổng chỉ có chú chim Pip + hào quang/bóng đổ thật, **không còn** cây táo/hoa/bọ/bóng quanh chim bên ngoài.
- [ ] Lắc điện thoại không còn tự kéo Pip chạy lại; chạm vào bất kỳ điểm mặt đất/bàn nào (trong vườn hay ngoài cổng), Pip tự đi bộ/chạy lại đúng điểm đó.
- [ ] Vào trong khu vườn AR Portal thấy đủ: Cây Táo Đỏ (quả treo cao), Cây Táo Vàng, 3 Cụm Hoa có Đom Đóm bay đậu, Quả Bóng 3D, Hồ Nước, Rương Xu.
- [ ] Chạm vào Táo trên cao hoặc Đom Đóm trên hoa: Pip chạy tới phía dưới rồi nhảy bật vút lên không trung ăn/bắt trực tiếp; chạm Quả Bóng: Pip chạy tới đá bóng lăn trong giới hạn sân cỏ; chạm Hồ/Rương: hoạt động đầy đủ và cộng `PetStats`.
- [ ] Biên dịch Unity sạch (0 `error CS`), `git diff --check` sạch cho code mới.

## File dự kiến chạm
- `AR SMART EMOTION PET/Assets/Scripts/AR/ARPetController.cs`
- `AR SMART EMOTION PET/Assets/Scripts/AR/ARPlacementController.cs`
- `AR SMART EMOTION PET/Assets/Scripts/AR/ARPortalWorldBuilder.cs`
- `AR SMART EMOTION PET/Assets/Scripts/AR/ARPortalController.cs`

## Rủi ro và edge cases
1. **Raycast mặt đất trong vườn khi nhìn xuyên qua sàn ngoài:** Khi đang ở trong cổng (`IsInsidePortal`), sàn thật ngoài đời nằm ở độ cao có thể lệch nhẹ với `portalRoot.y` → **Giải pháp:** Ưu tiên raycast mặt phẳng ngang tại `portalRoot.transform.position.y`, kẹp điểm chạm trong sân cỏ vườn và né gốc cây/hồ nước.
2. **Quả bóng lăn xuyên ra ngoài lỗ cửa cổng:** Nếu đá bóng không giới hạn, bóng lăn về `z > -0.6m` sẽ thò ra mặt cửa hoặc ra rìa đồi → **Giải pháp:** Clamping vị trí bóng lăn trong vùng sân cỏ (`x ∈ [-1.95, 1.95], z ∈ [-4.45, -0.85]`), bật lại vào trong nếu chạm biên.
3. **Xung đột giữa bấm gọi đi lại và `guideAhead` khi đi bộ:** Nếu vừa bấm cho chim đi ra chỗ hoa mà `guideAhead` kéo chim quay lại ngay → **Giải pháp:** Khi bấm gọi đi lại hoặc tương tác đồ vật, đặt `_guidePauseUntil = Time.time + 4.5f`.
4. **Quả táo trên tán cao quá tầm nhảy (`y ~ 1.4m`):** `JumpEatTreeAppleRoutine` cũ clamp độ cao tối đa `0.48m` → **Giải pháp:** Mở giới hạn nhảy lên `Mathf.Clamp(targetY - baseY, 0.22f, 1.65f)` và đồng bộ với quy mô `PortalRoot`.

## Lệnh kiểm chứng
- Biên dịch Unity batchmode (sau khi đóng Editor): `"/Applications/Unity/Hub/Editor/6000.3.21f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit -nographics -projectPath "AR SMART EMOTION PET" -logFile -`
- Kiểm tra runtime trong Unity Editor & iPhone `Dphuong` qua Xcode.

## Các bước thực hiện
1. **Bước 1 — Dọn ngoài cổng & Nâng cấp di chuyển/nhảy (`ARPetController.cs`):** Tắt `ARTablePlayground` mặc định ngoài cổng, gỡ `DetectPhoneShake`, thêm `WalkOrRunToPoint` và mở rộng chiều cao nhảy ăn/bắt đồ trên cao.
2. **Bước 2 — Mở rộng Khu Vườn 3D (`ARPortalWorldBuilder.cs`):** Thêm Cây Táo Đỏ nhiều quả cao, 3 cụm Hoa + Đom Đóm bay đậu tương tác, Quả Bóng 3D có collider riêng; tách collider từng quả táo trên cao.
3. **Bước 3 — Điều phối Tương tác Vườn & Đi lại (`ARPortalController.cs`):** Xử lý chạm Táo Đỏ, Táo Vàng, Đom Đóm Hoa, Đá Bóng lăn trong sân, Hồ Nước, Rương Xu, và `MovePetToTappedGround` (tạm hoãn `guideAhead` 4.5s).
4. **Bước 4 — Cập nhật Raycast chạm đất (`ARPlacementController.cs`):** Chạm đất ngoài cổng hoặc sân cỏ trong vườn đều gọi Pip đi/chạy lại đúng điểm chạm.
5. **Bước 5 — Kiểm chứng:** Kiểm tra biên dịch Unity & rà soát diff.
