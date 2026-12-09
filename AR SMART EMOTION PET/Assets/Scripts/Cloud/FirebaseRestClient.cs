using System;
using System.Collections;
using System.Text;
using ARSmartPet.Core;
using ARSmartPet.Net;
using UnityEngine;
using UnityEngine.Networking;

namespace ARSmartPet.Cloud
{
    /// <summary>
    /// Client giao tiếp Firebase Realtime Database bằng REST API thuần (UnityWebRequest PUT/GET/POST).
    /// Không cần Firebase Unity SDK hay CocoaPods, có cache PlayerPrefs offline và debounce ghi Cloud.
    /// </summary>
    public class FirebaseRestClient : MonoBehaviour
    {
        public static FirebaseRestClient Instance { get; private set; }

        private const string PrefUidKey = "arpet_user_uid";
        private const string PrefStatsCacheKey = "arpet_cached_stats_json";

        [Header("Cấu hình (Để trống sẽ tự nạp Resources/AppConfig.asset)")]
        [SerializeField] private AppConfig config;

        [Header("Kiểm chứng N2 (Tự động đồng bộ mẫu khi mở app)")]
        [Tooltip("Tự động tải hoặc ghi 1 bản ghi stats lên Firebase ngay khi mở app để kiểm tra kết nối Cloud.")]
        [SerializeField] private bool autoSyncOnStart = true;

        [Tooltip("Hiện thanh trạng thái UID & Cloud Sync ở góc dưới màn hình để kiểm chứng nhanh trên iPhone (tắt ở N5 khi có HUD chính thức).")]
        [SerializeField] private bool showDebugStatusBanner = false;

        public event Action<FirebasePetStatsDto, bool> OnStatsLoaded;
        public event Action<string> OnSyncStatusChanged;

        public AppConfig Config => config != null ? config : (config = AppConfig.LoadOrDefault());
        public string UserId { get; private set; }
        public string LastSyncStatus { get; private set; } = "Init...";
        public FirebasePetStatsDto LatestStats { get; private set; }

        private Coroutine _debounceSaveRoutine;
        private FirebasePetStatsDto _pendingStats;
        private Action<bool> _pendingCallback;
        private bool _hasLocalMutationBeforeStartupLoad;
        private bool _isStartupLoadInProgress;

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

            UserId = LoadOrCreateUserId();
            LatestStats = LoadCachedStats();

            Debug.Log($"[FirebaseRest] User UID: {UserId} | Firebase configured: {Config.HasFirebaseConfigured}");
        }

        private void Start()
        {
            if (!autoSyncOnStart) return;

            if (!Config.HasFirebaseConfigured)
            {
                SetSyncStatus("Chua dien Firebase URL trong AppConfig.asset");
                Debug.LogWarning("[FirebaseRest] Chưa cấu hình firebaseDatabaseUrl trong Assets/Resources/AppConfig.asset.");
                OnStatsLoaded?.Invoke(LatestStats, false);
                return;
            }

            _isStartupLoadInProgress = true;
            SetSyncStatus("Dang dong bo Firebase...");
            LoadStats((stats, fromCloud) =>
            {
                _isStartupLoadInProgress = false;

                // Tránh ghi đè nếu người dùng đã tương tác cục bộ trong lúc GET khởi động đang chờ phản hồi
                if (_hasLocalMutationBeforeStartupLoad)
                {
                    OnStatsLoaded?.Invoke(LatestStats, false);
                    return;
                }

                LatestStats = stats ?? FirebasePetStatsDto.CreateDefault();
                if (!fromCloud)
                {
                    // Bản ghi mới lần đầu -> ghi ngay lên Firebase Console để thấy users/{uid}/stats
                    SaveStatsInternal(LatestStats, immediate: true, isStartupSync: true, ok =>
                    {
                        SetSyncStatus(ok ? "Cloud OK (Created stats)" : "Offline (Local Cache)");
                    });
                }
                else
                {
                    // Cập nhật timestamp mở app để thấy nhảy số realtime trên Firebase Console
                    LatestStats.updatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                    SaveStatsInternal(LatestStats, immediate: true, isStartupSync: true, ok =>
                    {
                        SetSyncStatus(ok ? "Cloud OK (Loaded & Synced)" : "Offline (Local Cache)");
                    });
                }

                OnStatsLoaded?.Invoke(LatestStats, fromCloud);
                LogEvent("session_start", Application.platform.ToString());
            });
        }

        /// <summary>
        /// GET {firebaseBaseUrl}/users/{uid}/stats.json
        /// Nếu offline hoặc Firebase trả về "null", trả về bản cache cục bộ (hoặc giá trị mặc định).
        /// </summary>
        public void LoadStats(Action<FirebasePetStatsDto, bool> onComplete)
        {
            StartCoroutine(GetStatsRoutine(onComplete));
        }

        /// <summary>
        /// PUT {firebaseBaseUrl}/users/{uid}/stats.json
        /// Luôn lưu ngay vào PlayerPrefs; mặc định debounce 2 giây trước khi đẩy lên Firebase.
        /// </summary>
        public void SaveStats(FirebasePetStatsDto stats, bool immediate = false, Action<bool> onComplete = null)
        {
            SaveStatsInternal(stats, immediate, isStartupSync: false, onComplete);
        }

        private void SaveStatsInternal(FirebasePetStatsDto stats, bool immediate, bool isStartupSync, Action<bool> onComplete)
        {
            if (stats == null) return;

            if (!isStartupSync && _isStartupLoadInProgress)
            {
                _hasLocalMutationBeforeStartupLoad = true;
            }

            stats.updatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            LatestStats = stats;
            SaveStatsToLocalCache(stats);

            if (!Config.HasFirebaseConfigured)
            {
                SetSyncStatus("Local Cache (No Firebase URL)");
                onComplete?.Invoke(false);
                return;
            }

            if (immediate)
            {
                if (_debounceSaveRoutine != null)
                {
                    StopCoroutine(_debounceSaveRoutine);
                    _debounceSaveRoutine = null;
                }
                StartCoroutine(PutStatsRoutine(stats, onComplete));
                return;
            }

            _pendingStats = stats;
            _pendingCallback = onComplete;

            if (_debounceSaveRoutine != null)
            {
                StopCoroutine(_debounceSaveRoutine);
            }
            _debounceSaveRoutine = StartCoroutine(DebouncedPutStatsRoutine());
        }

        /// <summary>
        /// POST {firebaseBaseUrl}/users/{uid}/events.json
        /// Ghi nhật ký tương tác (chat | feed | vision | minigame | pet | session_start).
        /// </summary>
        public void LogEvent(string type, string detail, Action<bool> onComplete = null)
        {
            if (!Config.HasFirebaseConfigured)
            {
                onComplete?.Invoke(false);
                return;
            }

            var evt = FirebaseEventDto.Create(type, detail);
            StartCoroutine(PostEventRoutine(evt, onComplete));
        }

        private IEnumerator DebouncedPutStatsRoutine()
        {
            yield return new WaitForSeconds(Config.cloudSyncDebounceSeconds);
            _debounceSaveRoutine = null;

            if (_pendingStats != null)
            {
                var toSend = _pendingStats;
                var cb = _pendingCallback;
                _pendingStats = null;
                _pendingCallback = null;
                yield return PutStatsRoutine(toSend, cb);
            }
        }

        private IEnumerator GetStatsRoutine(Action<FirebasePetStatsDto, bool> onComplete)
        {
            FirebasePetStatsDto fallback = LoadCachedStats();

            if (!Config.HasFirebaseConfigured)
            {
                onComplete?.Invoke(fallback, false);
                yield break;
            }

            string url = Config.GetFirebaseStatsUrl(UserId);
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Config.defaultTimeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    string body = (req.downloadHandler.text ?? string.Empty).Trim();
                    if (!string.IsNullOrEmpty(body) && body != "null")
                    {
                        try
                        {
                            var loaded = JsonUtility.FromJson<FirebasePetStatsDto>(body);
                            if (loaded != null)
                            {
                                LatestStats = loaded;
                                SaveStatsToLocalCache(loaded);
                                Debug.Log($"[FirebaseRest] GET stats OK: hunger={loaded.hunger}, mood={loaded.mood}, coin={loaded.coin}");
                                onComplete?.Invoke(loaded, true);
                                yield break;
                            }
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"[FirebaseRest] Lỗi parse GET stats: {e.Message}");
                        }
                    }

                    Debug.Log("[FirebaseRest] GET stats rỗng (user mới trên Firebase).");
                    onComplete?.Invoke(fallback, false);
                }
                else
                {
                    Debug.LogWarning($"[FirebaseRest] GET stats thất bại ({url}): {req.error}");
                    SetSyncStatus($"GET Error: {req.error}");
                    onComplete?.Invoke(fallback, false);
                }
            }
        }

        private IEnumerator PutStatsRoutine(FirebasePetStatsDto stats, Action<bool> onComplete)
        {
            string url = Config.GetFirebaseStatsUrl(UserId);
            string jsonBody = JsonUtility.ToJson(stats);

            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPUT))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = Config.defaultTimeoutSeconds;

                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    SetSyncStatus($"Cloud OK ({DateTime.Now:HH:mm:ss})");
                    Debug.Log($"[FirebaseRest] PUT stats OK -> {url} | {jsonBody}");
                    onComplete?.Invoke(true);
                }
                else
                {
                    SetSyncStatus($"PUT Error: {req.responseCode}");
                    Debug.LogWarning($"[FirebaseRest] PUT stats thất bại ({url}): {req.error} | {req.downloadHandler.text}");
                    onComplete?.Invoke(false);
                }
            }
        }

        private IEnumerator PostEventRoutine(FirebaseEventDto evt, Action<bool> onComplete)
        {
            string url = Config.GetFirebaseEventsUrl(UserId);
            string jsonBody = JsonUtility.ToJson(evt);

            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = Config.defaultTimeoutSeconds;

                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"[FirebaseRest] POST event OK ({evt.type}): {req.downloadHandler.text}");
                    onComplete?.Invoke(true);
                }
                else
                {
                    Debug.LogWarning($"[FirebaseRest] POST event thất bại ({url}): {req.error}");
                    onComplete?.Invoke(false);
                }
            }
        }

        private static string LoadOrCreateUserId()
        {
            string saved = PlayerPrefs.GetString(PrefUidKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(saved))
            {
                return saved;
            }

            string prefix = Application.platform == RuntimePlatform.IPhonePlayer ? "ios_" : "dev_";
            string generated = prefix + Guid.NewGuid().ToString("N").Substring(0, 10);
            PlayerPrefs.SetString(PrefUidKey, generated);
            PlayerPrefs.Save();
            return generated;
        }

        private static FirebasePetStatsDto LoadCachedStats()
        {
            string cached = PlayerPrefs.GetString(PrefStatsCacheKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(cached))
            {
                try
                {
                    var dto = JsonUtility.FromJson<FirebasePetStatsDto>(cached);
                    if (dto != null) return dto;
                }
                catch
                {
                    // Bỏ qua cache hỏng và dùng mặc định
                }
            }
            return FirebasePetStatsDto.CreateDefault();
        }

        private static void SaveStatsToLocalCache(FirebasePetStatsDto stats)
        {
            if (stats == null) return;
            PlayerPrefs.SetString(PrefStatsCacheKey, JsonUtility.ToJson(stats));
            PlayerPrefs.Save();
        }

        private void SetSyncStatus(string status)
        {
            LastSyncStatus = status;
            OnSyncStatusChanged?.Invoke(status);
        }

        private void OnDisable()
        {
            ARSmartPet.AR.ARPlacementController.ClearGuiBlockRect("FirebaseRestClient");
        }

        private void OnGUI()
        {
            if (!showDebugStatusBanner)
            {
                ARSmartPet.AR.ARPlacementController.ClearGuiBlockRect("FirebaseRestClient");
                return;
            }

            float w = Screen.width;
            float h = Screen.height;
            float barH = 68f;
            float btnW = 210f;
            float y = h - barH - 35f;
            ARSmartPet.AR.ARPlacementController.SetGuiBlockRect("FirebaseRestClient", new Rect(0f, y - 10f, w, h - (y - 10f)));

            GUIStyle bannerStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            GUIStyle btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 20 };

            string info = $"UID: {UserId} | {LastSyncStatus}";
            if (LatestStats != null)
            {
                info += $" | H:{LatestStats.hunger} M:{LatestStats.mood} C:{LatestStats.coin}";
            }

            GUI.Box(new Rect(20f, y, w - btnW - 55f, barH), info, bannerStyle);

            if (GUI.Button(new Rect(w - btnW - 20f, y, btnW, barH), "Test Cloud +1C", btnStyle))
            {
                if (LatestStats == null) LatestStats = FirebasePetStatsDto.CreateDefault();
                LatestStats.coin += 1;
                SaveStats(LatestStats, immediate: true);
                LogEvent("test_n2", $"coin={LatestStats.coin}");
            }
        }
    }
}
