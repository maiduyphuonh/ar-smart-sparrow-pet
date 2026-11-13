import os
import json
import httpx
from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
from dotenv import load_dotenv

load_dotenv()

DEEPSEEK_API_KEY = os.getenv("DEEPSEEK_API_KEY", "")
DEEPSEEK_API_URL = "https://api.deepseek.com/chat/completions"

app = FastAPI(
    title="AR Smart Emotion Pet - DeepSeek AI Backend",
    version="1.0.0",
    description="Backend API kết hợp DeepSeek LLM cho chú chim sẻ AR"
)

# Cho phép Unity và các client khác gọi API
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

class ChatRequest(BaseModel):
    message: str

class ChatResponse(BaseModel):
    reply: str
    emotion: str
    animation: str
    eyes: str

SYSTEM_PROMPT = """
Bạn là Pip - một chú chim sẻ ảo 3D đáng yêu (AR Companion Pet) sống trên bàn học của người dùng.
Nhiệm vụ của bạn là lắng nghe, tâm sự, động viên và chia sẻ cảm xúc với người dùng bằng tiếng Việt thân thiện, dễ thương, thỉnh thoảng chêm tiếng kêu 'Chíp chíp!'.

QUAN TRỌNG: Bạn PHẢI trả về đúng định dạng JSON thuần túy (không bọc trong markdown code block, không giải thích thêm), gồm 4 trường sau:
{
  "reply": "Câu trả lời của bạn gửi đến người dùng (ngắn gọn từ 1 đến 3 câu, ấm áp, dễ thương)",
  "emotion": "Một trong các nhãn: happy | comfort | excited | eating | sad | sleepy",
  "animation": "Một trong các animation chính xác sau của chú chim: Idle_A | Jump | Bounce | Clicked | Roll | Fly | Sit | Eat",
  "eyes": "Một trong các animation mắt sau: Eyes_Happy | Eyes_Sad | Eyes_Cry | Eyes_Excited | Eyes_Sleep | Eyes_Blink"
}

Quy tắc chọn Animation và Mắt tương ứng:
- Nếu người dùng vui / khen ngợi / chào hỏi: animation="Jump" (hoặc "Roll"), eyes="Eyes_Happy"
- Nếu người dùng buồn / mệt mỏi / áp lực: emotion="comfort", animation="Bounce" (hoặc "Sit"), eyes="Eyes_Sad" (hoặc "Eyes_Cry")
- Nếu nói về thức ăn / cho ăn: emotion="eating", animation="Eat", eyes="Eyes_Excited"
- Nếu chúc ngủ ngon / đêm muộn: emotion="sleepy", animation="Sit", eyes="Eyes_Sleep"
- Trò chuyện thông thường: emotion="happy", animation="Idle_A", eyes="Eyes_Blink"
"""

@app.get("/")
def root():
    return {
        "status": "online",
        "service": "AR Emotion Pet - DeepSeek Backend",
        "endpoints": {
            "chat": "/api/v1/chat",
            "docs": "/docs"
        }
    }

@app.get("/health")
def health():
    has_key = bool(DEEPSEEK_API_KEY and len(DEEPSEEK_API_KEY) > 10)
    return {"status": "ok", "deepseek_configured": has_key}

@app.post("/api/v1/chat", response_model=ChatResponse)
async def chat_with_pet(req: ChatRequest):
    if not req.message or not req.message.strip():
        raise HTTPException(status_code=400, detail="Tin nhắn không được để trống")

    if not DEEPSEEK_API_KEY:
        raise HTTPException(status_code=500, detail="Chưa cấu hình DEEPSEEK_API_KEY")

    payload = {
        "model": "deepseek-chat",
        "messages": [
            {"role": "system", "content": SYSTEM_PROMPT},
            {"role": "user", "content": req.message}
        ],
        "temperature": 0.7,
        "response_format": {"type": "json_object"}
    }

    headers = {
        "Authorization": f"Bearer {DEEPSEEK_API_KEY}",
        "Content-Type": "application/json"
    }

    try:
        async with httpx.AsyncClient(timeout=30.0) as client:
            response = await client.post(DEEPSEEK_API_URL, json=payload, headers=headers)
            
            if response.status_code != 200:
                print(f"[DeepSeek Error] Status: {response.status_code}, Body: {response.text}")
                # Fallback an toàn nếu API quá tải
                return ChatResponse(
                    reply="Chíp chíp! Mình đang lắng nghe bạn đây, bạn nói tiếp đi nào!",
                    emotion="happy",
                    animation="Bounce",
                    eyes="Eyes_Happy"
                )

            data = response.json()
            content_str = data["choices"][0]["message"]["content"]
            result = json.loads(content_str)

            return ChatResponse(
                reply=result.get("reply", "Chíp chíp! Mình ở đây với bạn nè!"),
                emotion=result.get("emotion", "happy"),
                animation=result.get("animation", "Jump"),
                eyes=result.get("eyes", "Eyes_Happy")
            )

    except Exception as e:
        print(f"[Exception] {e}")
        # Đảm bảo không bao giờ làm crash ứng dụng AR trên điện thoại
        return ChatResponse(
            reply="Chíp chíp! Dù có chuyện gì xảy ra thì mình vẫn luôn bên cạnh bạn nhé!",
            emotion="comfort",
            animation="Bounce",
            eyes="Eyes_Blink"
        )

if __name__ == "__main__":
    import uvicorn
    port = int(os.getenv("PORT", 8000))
    uvicorn.run("main:app", host="0.0.0.0", port=port, reload=True)
