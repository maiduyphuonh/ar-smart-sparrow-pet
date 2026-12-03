using System;
using System.Collections;
using ARSmartPet.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace ARSmartPet.Net
{
    /// <summary>
    /// Wrapper UnityWebRequest gọi FastAPI Vision Backend (/health, /api/v1/vision).
    /// Tuân thủ Zero-Crash Rules: timeout <= 5s (/health) / 8s (/api/v1/vision) và luôn có fallback offline.
    /// </summary>
    public class BackendClient : MonoBehaviour
    {
        public static BackendClient Instance { get; private set; }

        [Header("Cấu hình (Để trống sẽ tự nạp Resources/AppConfig.asset)")]
        [SerializeField] private AppConfig config;

        public AppConfig Config => config != null ? config : (config = AppConfig.LoadOrDefault());
        private int _inFlightCount;
        public bool IsRequestInFlight => _inFlightCount > 0;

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

        private void OnDisable()
        {
            _inFlightCount = 0;
        }

        public void CheckHealth(Action<bool, HealthResponseDto> onComplete)
        {
            StartCoroutine(HealthRoutine(onComplete));
        }

        public void ScanFoodImage(byte[] jpgBytes, Action<VisionResponseDto> onComplete)
        {
            if (IsRequestInFlight)
            {
                Debug.LogWarning("[BackendClient] Đang có yêu cầu nhận diện đang chạy, bỏ qua lần gọi trùng.");
                return;
            }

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
                        onComplete?.Invoke(dto != null && dto.vision_ready, dto);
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

        private IEnumerator VisionRoutine(byte[] jpgBytes, Action<VisionResponseDto> onComplete)
        {
            _inFlightCount++;
            string url = Config.GetVisionUrl();
            VisionResponseDto result = null;

            try
            {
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
            }
            finally
            {
                _inFlightCount = Mathf.Max(0, _inFlightCount - 1);
            }

            onComplete?.Invoke(result ?? BuildOfflineVisionFallback("Chíp chíp! Không kết nối được máy chủ nhận diện ảnh, bạn thử bấm Cho Ăn thủ công nhé!"));
        }

        private static VisionResponseDto BuildOfflineVisionFallback(string msg)
        {
            return new VisionResponseDto
            {
                found = false,
                food_item = "unknown",
                food_label_vi = string.Empty,
                confidence = 0f,
                hunger_restore = 0,
                mood_bonus = 0,
                coin_bonus = 0,
                animation = "Bounce",
                eyes = "Eyes_Blink",
                message = msg
            };
        }
    }
}
