using System;
using System.Collections;
using System.Text;
using ARSmartPet.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace ARSmartPet.Net
{
    /// <summary>
    /// Wrapper UnityWebRequest gọi FastAPI Backend (/health, /api/v1/chat, /api/v1/vision).
    /// Tuân thủ Zero-Crash Rules: timeout <= 5s (8s cho Vision) và luôn có fallback offline.
    /// </summary>
    public class BackendClient : MonoBehaviour
    {
        public static BackendClient Instance { get; private set; }

        [Header("Cấu hình (Để trống sẽ tự nạp Resources/AppConfig.asset)")]
        [SerializeField] private AppConfig config;

        public AppConfig Config => config != null ? config : (config = AppConfig.LoadOrDefault());
        public bool IsRequestInFlight { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (config == null)
            {
                config = AppConfig.LoadOrDefault();
            }
        }

        public void CheckHealth(Action<bool, HealthResponseDto> onComplete)
        {
            StartCoroutine(HealthRoutine(onComplete));
        }

        public void SendChat(string message, string userId, PetStateDto petState, Action<ChatResponseDto> onComplete)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                onComplete?.Invoke(BuildOfflineChatFallback(string.Empty));
                return;
            }

            StartCoroutine(ChatRoutine(message.Trim(), userId, petState ?? new PetStateDto(), onComplete));
        }

        public void ScanFoodImage(byte[] jpgBytes, Action<VisionResponseDto> onComplete)
        {
            if (jpgBytes == null || jpgBytes.Length == 0)
            {
                onComplete?.Invoke(BuildOfflineVisionFallback("Không chụp được khung hình camera."));
                return;
            }

            StartCoroutine(VisionRoutine(jpgBytes, onComplete));
        }

        private IEnumerator HealthRoutine(Action<bool, HealthResponseDto> onComplete)
        {
            string url = Config.GetHealthUrl();
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Config.defaultTimeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var dto = JsonUtility.FromJson<HealthResponseDto>(req.downloadHandler.text);
                        onComplete?.Invoke(true, dto);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[BackendClient] Lỗi parse /health: {e.Message}");
                        onComplete?.Invoke(false, null);
                    }
                }
                else
                {
                    Debug.LogWarning($"[BackendClient] /health lỗi ({url}): {req.error}");
                    onComplete?.Invoke(false, null);
                }
            }
        }

        private IEnumerator ChatRoutine(string message, string userId, PetStateDto petState, Action<ChatResponseDto> onComplete)
        {
            IsRequestInFlight = true;
            string url = Config.GetChatUrl();

            var payload = new ChatRequestDto
            {
                message = message,
                user_id = string.IsNullOrWhiteSpace(userId) ? "anonymous" : userId,
                pet_state = petState
            };

            string jsonBody = JsonUtility.ToJson(payload);
            ChatResponseDto result = null;

            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = Config.defaultTimeoutSeconds;

                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        result = JsonUtility.FromJson<ChatResponseDto>(req.downloadHandler.text);
                        if (result != null && string.IsNullOrEmpty(result.source))
                        {
                            result.source = "deepseek";
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[BackendClient] Lỗi parse /api/v1/chat: {e.Message}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[BackendClient] /api/v1/chat offline/timeout ({url}): {req.error}");
                }
            }

            IsRequestInFlight = false;
            onComplete?.Invoke(result ?? BuildOfflineChatFallback(message));
        }

        private IEnumerator VisionRoutine(byte[] jpgBytes, Action<VisionResponseDto> onComplete)
        {
            IsRequestInFlight = true;
            string url = Config.GetVisionUrl();
            VisionResponseDto result = null;

            WWWForm form = new WWWForm();
            form.AddBinaryData("file", jpgBytes, "frame.jpg", "image/jpeg");

            using (UnityWebRequest req = UnityWebRequest.Post(url, form))
            {
                req.timeout = Config.visionTimeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        result = JsonUtility.FromJson<VisionResponseDto>(req.downloadHandler.text);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[BackendClient] Lỗi parse /api/v1/vision: {e.Message}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[BackendClient] /api/v1/vision lỗi ({url}): {req.error}");
                }
            }

            IsRequestInFlight = false;
            onComplete?.Invoke(result ?? BuildOfflineVisionFallback("Chíp chíp! Không kết nối được máy chủ nhận diện ảnh, bạn thử bấm Cho Ăn thủ công nhé!"));
        }

        /// <summary>
        /// Lớp fallback offline ngay trong Unity khi mất Wi-Fi hoặc server timeout (>5s).
        /// </summary>
        public static ChatResponseDto BuildOfflineChatFallback(string userMessage)
        {
            string lower = (userMessage ?? string.Empty).ToLowerInvariant();

            if (lower.Contains("ăn") || lower.Contains("táo") || lower.Contains("đói") || lower.Contains("ngon"))
            {
                return new ChatResponseDto
                {
                    reply = "Chíp chíp! Nghe nhắc tới đồ ăn là mình đói bụng liền đó, cho mình ăn táo nha!",
                    emotion = "eating",
                    animation = "Eat",
                    eyes = "Eyes_Excited",
                    mood_delta = 5,
                    coin_delta = 1,
                    source = "fallback"
                };
            }

            if (lower.Contains("buồn") || lower.Contains("mệt") || lower.Contains("khó") || lower.Contains("áp lực") || lower.Contains("stress"))
            {
                return new ChatResponseDto
                {
                    reply = "Chíp chíp! Thương bạn quá, nghỉ ngơi một chút nhé, mình luôn ở cạnh cổ vũ bạn!",
                    emotion = "comfort",
                    animation = "Bounce",
                    eyes = "Eyes_Sad",
                    mood_delta = 6,
                    coin_delta = 1,
                    source = "fallback"
                };
            }

            if (lower.Contains("ngủ") || lower.Contains("khuya") || lower.Contains("đêm"))
            {
                return new ChatResponseDto
                {
                    reply = "Chíp chíp! Chúc bạn ngủ thật ngon và mơ đẹp nhé!",
                    emotion = "sleepy",
                    animation = "Sit",
                    eyes = "Eyes_Sleep",
                    mood_delta = 4,
                    coin_delta = 1,
                    source = "fallback"
                };
            }

            if (lower.Contains("vui") || lower.Contains("điểm cao") || lower.Contains("tuyệt") || lower.Contains("yêu") || lower.Contains("giỏi"))
            {
                return new ChatResponseDto
                {
                    reply = "Chíp chíp! Nghe tin vui mà mình muốn nhảy cẫng lên luôn nè, giỏi quá đi!",
                    emotion = "happy",
                    animation = "Jump",
                    eyes = "Eyes_Happy",
                    mood_delta = 8,
                    coin_delta = 2,
                    source = "fallback"
                };
            }

            return new ChatResponseDto
            {
                reply = "Chíp chíp! Mình vẫn đang lắng nghe bạn ở đây nè (chế độ ngoại tuyến)!",
                emotion = "happy",
                animation = "Bounce",
                eyes = "Eyes_Happy",
                mood_delta = 3,
                coin_delta = 1,
                source = "fallback"
            };
        }

        private static VisionResponseDto BuildOfflineVisionFallback(string msg)
        {
            return new VisionResponseDto
            {
                found = false,
                food_item = "unknown",
                confidence = 0f,
                hunger_restore = 0,
                animation = "Idle_A",
                eyes = "Eyes_Blink",
                message = msg
            };
        }
    }
}
