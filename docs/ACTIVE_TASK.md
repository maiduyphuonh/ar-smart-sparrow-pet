# ACTIVE_TASK — Peek-a-Boo (Choáng → Ló Đầu → Bấm Mới Ra), Quét Tường & Mặt Phẳng Vô Hạn, Menu 2D Cozy Hub & Game 1 Đá Bóng Hái Táo (Tree Bounce)

## Mục tiêu
1. **Peek-a-Boo AR tự nhiên & thú vị hơn:** Kề sát điện thoại vào Pip (`< 0.42m`) → Pip **choáng váng** (`Hit` + mắt xoáy `Eyes_Spin` + rung `0.65s`), nhảy lùi ra sau thân cây **ló đầu ra mép cây** nhìn tò mò và **chỉ chạy ra vị trí ngang hàng với cây khi người chơi bấm vào Pip**.
2. **Quét cả mặt phẳng dọc (tường) & mặt phẳng vô hạn:** Mở rộng AR Foundation `ARPlaneManager` sang `PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical` và nâng cấp raycast ưu tiên `PlaneWithinPolygon` rồi fallback sang `PlaneWithinInfinity`.
3. **Trình bày lại màn hình Menu Mini-Game 2D:** Bố cục **Cozy Game Hub** gồm tiêu đề có bóng, thanh viên thuốc hiển thị trạng thái Pip (`Độ no | Táo | Xu`), 2 thẻ game `StyledCard` chia 3 cột rõ ràng (Icon tròn | Tên + mô tả + tag | Nút glossy `CHƠI`), và nút `Quay Lại AR` cân đối ở đáy.
4. **Đổi hẳn Game 1 sang Đá Bóng Hái Táo Trên Tán Cây (Tree Bounce):** Cơ chế sân cỏ dọc khác biệt hoàn toàn với Game 2 bay ngang (`Sky Glide`), kéo ngón tay điều khiển Pip + ván gỗ đỡ & sút quả bóng 2D nảy lên phá 20 mục tiêu trái cây/sao trên tán cây, 3 Tim bóng, mọc đợt mới khi phá sạch, có Pause & thưởng đồng bộ AR (`bestRunnerScore`).

## Phạm vi
### Làm
- `ARPlacementController.cs`, `PlacementReticle.cs`: bật `Horizontal | Vertical`, thêm raycast `PlaneWithinPolygon` -> `PlaneWithinInfinity`, giữ trục chim đứng `Vector3.up` kể cả khi chạm gần mặt phẳng dọc.
- `ARTablePlayground.cs`, `ARPetController.cs`: thêm `TryGetFrontOfTreePosition`, chỉnh `TryGetHideBehindTreePosition` để Pip ló đầu rõ ràng bên mép thân cây; pha choáng 0.65s (`Hit` + `Eyes_Spin`), bỏ tự thoát khi lùi máy, chạm vào Pip (`OnPetted`) mới gọi `ExitPeekABoo` chạy ra ngang hàng với cây.
- `ProceduralUISprites.cs`: thêm `SoccerBall`, `WoodPaddle`, `CanopyArch`.
- `CatchFruitOverlayUI.cs`: thay toàn bộ gameplay Runner cũ sang **Tree Bounce (Đá Bóng Hái Táo)** (giữ nguyên tên class & `bestRunnerScore`), cập nhật Menu Hub status pill & card info.
- `AppConfigCreator.cs`: dựng lại hoàn toàn `MiniGameMenuPanel` (Cozy Game Hub 3 cột đẹp) & cập nhật layout `RunnerContentRoot` cho **Tree Bounce** (3 Tim bóng, thanh điểm/đợt, vùng sân cỏ dọc).

### KHÔNG làm
- Không tạo Scene mới, không sửa `AC_Sparrow.controller`, không sửa backend/Docker, không dùng Unicode emoji trong UI `Text`.

## Tiêu chí nghiệm thu
- [ ] `ARPlaneManager` quét được cả mặt phẳng ngang lẫn mặt phẳng dọc (tường); raycast bắt được cả mặt phẳng vô hạn (`PlaneWithinInfinity`); đặt chim luôn đứng thẳng `Vector3.up`.
- [ ] Kề sát vào chim: Pip choáng (`Hit` + `Eyes_Spin`) → lùi sau cây ló đầu ngó ra; không tự chạy ra khi lùi máy; chạm vào Pip mới chạy ra vị trí ngang hàng cây.
- [ ] Menu Mini-Game 2D có bố cục Cozy Game Hub đẹp, rõ ràng, không đè chữ, hiển thị đầy đủ Độ no / Táo / Xu, 2 thẻ game với nút `CHƠI` riêng biệt.
- [ ] Game 1 là **Đá Bóng Hái Táo Trên Tán Cây (Tree Bounce)**: kéo trái/phải điều khiển Pip + ván gỗ đỡ bóng nảy lên đập vỡ Táo/Dâu/Táo Vàng/Sao trên tán cây, có 3 Tim bóng, qua đợt mới, Pause và cộng thưởng về AR.
- [ ] Kiểm tra API C#, 0 emoji, chạy xác minh Unity batchmode (hoặc hướng dẫn setup nếu Editor đang mở).
