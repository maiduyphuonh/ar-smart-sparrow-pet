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
        public string model;
        public bool vision_ready;
    }

    [Serializable]
    public class VisionResponseDto
    {
        public bool found;
        public string food_item;
        public string food_label_vi;
        public float confidence;
        public int hunger_restore;
        public int mood_bonus;
        public int coin_bonus;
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
        public int apples = 2;
        public int level = 1;
        public int xp = 0;
        public int bestRunnerScore = 0;
        public int bestPeckScore = 0;
        public string lastEmotion = "happy";
        public string updatedAt;

        public static FirebasePetStatsDto CreateDefault()
        {
            return new FirebasePetStatsDto
            {
                hunger = 80,
                mood = 85,
                coin = 10,
                apples = 2,
                level = 1,
                xp = 0,
                bestRunnerScore = 0,
                bestPeckScore = 0,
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
