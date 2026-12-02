using UnityEngine;

namespace ARSmartPet.Core
{
    /// <summary>
    /// Cấu hình tập trung cho Backend URL, Firebase Realtime Database REST URL và các thông số timeout.
    /// Lưu dưới dạng ScriptableObject tại Assets/Resources/AppConfig.asset để chỉnh trực tiếp trong Inspector,
    /// tuyệt đối không hardcode secret hay IP LAN trong code C#.
    /// </summary>
    [CreateAssetMenu(fileName = "AppConfig", menuName = "ARSmartPet/App Config", order = 1)]
    public class AppConfig : ScriptableObject
    {
        private const string ResourcesPath = "AppConfig";

        [Header("AI Backend (FastAPI / Docker)")]
        [Tooltip("URL gốc của Backend (VD LAN: http://192.168.1.134:8000 hoặc Cloud: https://your-app.onrender.com). Không có dấu / ở cuối.")]
        public string backendBaseUrl = "http://127.0.0.1:8000";

        [Header("Firebase Realtime Database (REST API)")]
        [Tooltip("Database URL lấy từ Firebase Console -> Realtime Database (VD: https://ar-smart-pet-default-rtdb.asia-southeast1.firebasedatabase.app)")]
        public string firebaseDatabaseUrl = "";

        [Header("Network Timeouts (Zero-Crash Rules)")]
        [Range(2, 15)]
        public int defaultTimeoutSeconds = 5;

        [Range(3, 15)]
        public int visionTimeoutSeconds = 8;

        [Header("Cloud Sync Settings")]
        public bool enableCloudSync = true;

        [Range(0.5f, 10f)]
        public float cloudSyncDebounceSeconds = 2f;

        public string NormalizedBackendUrl => TrimTrailingSlash(backendBaseUrl);
        public string NormalizedFirebaseUrl => TrimTrailingSlash(firebaseDatabaseUrl);

        public bool HasFirebaseConfigured =>
            enableCloudSync &&
            !string.IsNullOrWhiteSpace(firebaseDatabaseUrl) &&
            firebaseDatabaseUrl.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase);

        public string GetHealthUrl() => $"{NormalizedBackendUrl}/health";
        public string GetChatUrl() => $"{NormalizedBackendUrl}/api/v1/chat";
        public string GetVisionUrl() => $"{NormalizedBackendUrl}/api/v1/vision";

        public string GetFirebaseStatsUrl(string uid) =>
            $"{NormalizedFirebaseUrl}/users/{uid}/stats.json";

        public string GetFirebaseEventsUrl(string uid) =>
            $"{NormalizedFirebaseUrl}/users/{uid}/events.json";

        private static AppConfig _cached;

        /// <summary>
        /// Tải AppConfig từ Assets/Resources/AppConfig.asset; nếu chưa có sẽ trả về cấu hình mặc định trong bộ nhớ.
        /// </summary>
        public static AppConfig LoadOrDefault()
        {
            if (_cached != null) return _cached;

            _cached = Resources.Load<AppConfig>(ResourcesPath);
            if (_cached == null)
            {
                Debug.LogWarning("[AppConfig] Chưa tìm thấy Assets/Resources/AppConfig.asset. Đang dùng cấu hình mặc định tạm thời.");
                _cached = CreateInstance<AppConfig>();
            }
            return _cached;
        }

        private static string TrimTrailingSlash(string url)
        {
            return string.IsNullOrWhiteSpace(url) ? string.Empty : url.Trim().TrimEnd('/');
        }
    }
}
