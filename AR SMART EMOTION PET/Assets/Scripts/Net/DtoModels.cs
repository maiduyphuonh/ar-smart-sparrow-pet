using System;

namespace ARSmartPet.Net
{
    /// <summary>
    /// Hợp đồng dữ liệu JSON chuẩn (FROZEN CONTRACT — đồng bộ với ARCHITECTURE.md & backend/main.py).
    /// Toàn bộ DTO tương thích Unity JsonUtility.
    /// </summary>

    [Serializable]
    public class HealthResponseDto
    {
        public string status;
        public bool deepseek_configured;
        public bool vision_ready;
    }

    [Serializable]
    public class PetStateDto
    {
        public int hunger = 80;
        public int mood = 85;
        public int coin = 10;
    }

    [Serializable]
    public class ChatRequestDto
    {
        public string message;
        public string user_id;
        public PetStateDto pet_state;
    }

    [Serializable]
    public class ChatResponseDto
    {
        public string reply;
        public string emotion;
        public string animation;
        public string eyes;
        public int mood_delta;
        public int coin_delta;
        public string source;
    }

    [Serializable]
    public class VisionResponseDto
    {
        public bool found;
        public string food_item;
        public float confidence;
        public int hunger_restore;
        public string animation;
        public string eyes;
        public string message;
    }

    [Serializable]
    public class FirebasePetStatsDto
    {
        public int hunger = 80;
        public int mood = 85;
        public int coin = 10;
        public string lastEmotion = "happy";
        public string updatedAt;

        public static FirebasePetStatsDto CreateDefault()
        {
            return new FirebasePetStatsDto
            {
                hunger = 80,
                mood = 85,
                coin = 10,
                lastEmotion = "happy",
                updatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            };
        }
    }

    [Serializable]
    public class FirebaseEventDto
    {
        public string type;
        public string detail;
        public string at;

        public static FirebaseEventDto Create(string type, string detail)
        {
            return new FirebaseEventDto
            {
                type = type,
                detail = detail,
                at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            };
        }
    }
}
