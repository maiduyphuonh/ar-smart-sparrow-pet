# AR Smart Sparrow Pet
Loại: unity | Mức: đầy đủ | Nguồn: cá nhân

## Tổng quan
Ứng dụng di động nuôi thú cưng chim sẻ 3D thực tế tăng cường (AR) trên iPhone (`Dphuong`), kết hợp nhận diện thức ăn thật ngoài đời bằng Deep Learning (`YOLOv8n ONNX` trong Docker), Mini-game 2D Hứng Trái Cây (Canvas Overlay) và đồng bộ đám mây `Firebase Realtime Database REST`. Đồ án làm solo (Phương), hạn bảo vệ `11/12/2026`.

## Tech stack
- **Unity Client (`AR SMART EMOTION PET/`):** Unity `6000.3.21f1` (`URP 17.3.0`), `AR Foundation 6.3.5`, `ARKit 6.3.5`, `Input System 1.20.0` (`activeInputHandler: 2`), `uGUI 2.0.0`, target iOS Portrait (Xcode).
- **Cloud IO:** Firebase Realtime Database REST API (`UnityWebRequest`, không dùng Firebase Unity SDK).
- **AI Backend (`backend/`):** Python `3.11-slim` (local `3.12.5`), FastAPI, Uvicorn, `onnxruntime` CPU + `yolov8n.onnx`, Docker `29.8.1`.

## Bản đồ tài liệu (đọc khi cần, không đọc hết mỗi lần)
- [docs/RULES.md](docs/RULES.md) — quy ước code và bài học lỗi
- [docs/TASKS.md](docs/TASKS.md) — việc cần làm và tiến độ
- `docs/ACTIVE_TASK.md` — kế hoạch task đang làm (tạm, do skill `spec` tạo)
- [docs/PRD.md](docs/PRD.md), [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/DESIGN.md](docs/DESIGN.md)

## Verification Commands
- **Build / Compile Unity (batchmode):** `"/Applications/Unity/Hub/Editor/6000.3.21f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit -nographics -projectPath "AR SMART EMOTION PET" -logFile -` — **CHƯA XÁC MINH** (bị treo quá 2 phút ở bước khởi tạo trên thư mục Google Drive; không chạy được khi Editor đang mở đúng project).
- **Backend Python syntax:** `python3 -m py_compile backend/main.py` *(đã xác minh: exit code 0)*
- **Docker Compose config:** `docker compose -f backend/docker-compose.yml config --quiet` *(đã xác minh: exit code 0)*
- **Unity EditMode Test:** `"/Applications/Unity/Hub/Editor/6000.3.21f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "AR SMART EMOTION PET" -runTests -testPlatform EditMode -logFile -` — **CHƯA XÁC MINH** (chưa có bộ EditMode test).
(Phải chạy và dán kết quả thật trước khi báo xong. Lệnh chưa chạy thử thì ghi CHƯA XÁC MINH.)

## Cấu trúc thư mục
- `AR SMART EMOTION PET/Assets/Scripts/` — mã nguồn C# Unity (`AR/`, `UI/`, sắp thêm `Core/`, `Pet/`, `Net/`, `Cloud/`, `MiniGame/`)
- `AR SMART EMOTION PET/Assets/Resources/Shaders/` — custom URP shaders (`URPShadowCatcher.shader`)
- `AR SMART EMOTION PET/Assets/Scenes/SampleScene.unity` — Scene AR duy nhất
- `backend/` — FastAPI AI backend (`main.py`, `Dockerfile`, `docker-compose.yml`, `requirements.txt`, sắp thêm `services/vision.py`, `models/yolov8n.onnx`)
- `docs/` — bộ tài liệu chuẩn mực dự án (`PRD.md`, `ARCHITECTURE.md`, `DESIGN.md`, `RULES.md`, `TASKS.md`)

## Vùng cấm hoặc cần thận trọng
- Không đọc hay sửa: `.env`, `backend/.env`, keystore, file chứa khoá (`*.p12`, `*.mobileprovision`, `*.key`, `serviceAccountKey*.json`).
- Không sửa trực tiếp `AR SMART EMOTION PET/Assets/Quirky Series Ultimate/FREE/Animations/AC_Sparrow.controller`.
- Không cài Firebase Unity SDK / CocoaPods hay `torch`/`ultralytics` nặng vào `backend/Dockerfile`.

## Quy ước Git
- Nhánh `feat/...` hoặc `fix/...`; commit nhỏ, thông điệp rõ; không `git push --force`.

## Unity
- Không sửa tay `.unity`, `.prefab`, `.meta`, `ProjectSettings/*`; thao tác qua Editor hoặc script Editor đã được duyệt.
- Giữ nguyên GUID trong `.meta`; không xoá hay đổi tên asset bằng terminal.
- Không dùng `git worktree` cho dự án Unity (mỗi worktree cần thư mục `Library` riêng, import rất lâu).
- Xung đột merge ở scene hoặc prefab: báo tôi, không tự gộp.
- Verification: dùng Unity ở chế độ batchmode (biên dịch hoặc EditMode test). Lệnh này có thể không chạy được khi Editor đang mở đúng project. Mẫu tham khảo, CHƯA XÁC MINH: `"/Applications/Unity/Hub/Editor/6000.3.21f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "AR SMART EMOTION PET" -runTests -testPlatform EditMode -logFile -`
- `.gitignore` cần có: `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`.
