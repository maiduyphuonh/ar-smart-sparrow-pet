#!/usr/bin/env python3
"""
DeepSeek Reasoning Bridge for Antigravity
Usage: python3 ask_deepseek.py "Nội dung cần DeepSeek suy luận hoặc giải quyết"
"""

import os
import sys
import json
import ssl
import urllib.request
import urllib.error

# Đọc API key từ biến môi trường hoặc file backend/.env, tuyệt đối không hardcode
API_KEY = os.environ.get("DEEPSEEK_API_KEY", "")
if not API_KEY and os.path.exists("backend/.env"):
    with open("backend/.env", "r") as f:
        for line in f:
            if line.startswith("DEEPSEEK_API_KEY="):
                API_KEY = line.strip().split("=", 1)[1]
                break

API_URL = "https://api.deepseek.com/chat/completions"

def call_deepseek(prompt: str, model: str = "deepseek-reasoner"):
    if not API_KEY:
        return {"success": False, "error": "DEEPSEEK_API_KEY chưa được cấu hình"}

    headers = {
        "Content-Type": "application/json",
        "Authorization": f"Bearer {API_KEY}"
    }

    payload = {
        "model": model,
        "messages": [
            {
                "role": "system",
                "content": (
                    "Bạn là chuyên gia tư vấn kỹ thuật cao cấp về Unity 3D, AR Foundation (iOS ARKit), "
                    "Deep Learning, Computer Vision và Kiến trúc phần mềm. "
                    "Hãy phân tích suy luận sâu sắc, logic, đưa ra phương án tối ưu nhất, ngắn gọn, chuẩn xác."
                )
            },
            {"role": "user", "content": prompt}
        ],
        "stream": False
    }

    req = urllib.request.Request(
        API_URL,
        data=json.dumps(payload).encode("utf-8"),
        headers=headers,
        method="POST"
    )

    try:
        ctx = ssl.create_default_context()
    except Exception:
        ctx = ssl._create_unverified_context()

    try:
        with urllib.request.urlopen(req, context=ctx, timeout=60) as response:
            res_data = json.loads(response.read().decode("utf-8"))
            choice = res_data["choices"][0]["message"]
            return {
                "success": True,
                "reasoning": choice.get("reasoning_content", ""),
                "content": choice.get("content", "")
            }
    except urllib.error.HTTPError as e:
        error_body = e.read().decode("utf-8")
        return {"success": False, "error": f"HTTP {e.code}: {error_body}"}
    except Exception as e:
        return {"success": False, "error": str(e)}

if __name__ == "__main__":
    if len(sys.argv) < 2:
        print("Usage: python3 ask_deepseek.py <prompt>")
        sys.exit(1)

    query = " ".join(sys.argv[1:])
    res = call_deepseek(query, model="deepseek-reasoner")
    if not res["success"] and ("Model not found" in res.get("error", "") or "400" in res.get("error", "")):
        res = call_deepseek(query, model="deepseek-chat")

    if res["success"]:
        if res["reasoning"]:
            print("=== [DEEPSEEK REASONING (QUÁ TRÌNH SUY LUẬN)] ===")
            print(res["reasoning"])
            print("=" * 50)
        print("=== [DEEPSEEK KẾT LUẬN / GIẢI PHÁP] ===")
        print(res["content"])
    else:
        print("Lỗi:", res["error"])
