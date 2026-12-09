using System;
using ARSmartPet.AR;
using ARSmartPet.Cloud;
using ARSmartPet.Net;
using UnityEngine;

namespace ARSmartPet.Pet
{
    /// <summary>
    /// Quản lý chỉ số cốt lõi của chú chim (Hunger, Mood, Coin), tự giảm theo thời gian,
    /// lưu cục bộ PlayerPrefs, đồng bộ Firebase RTDB REST có debounce 2 giây và cập nhật cảm xúc theo ngưỡng.
    /// </summary>
    public class PetStats : MonoBehaviour
    {
        public static PetStats Instance { get; private set; }

        private const string LocalFallbackPrefsKey = "arpet_cached_stats_json";

        public event Action<FirebasePetStatsDto> OnStatsChanged;
        public event Action<string> OnEmotionStateChanged;

        [Header("Tham chiếu Hệ thống (Tự tìm nếu bỏ trống)")]
        [SerializeField] private FirebaseRestClient firebaseClient;

        [Header("Tốc độ tự giảm chỉ số (Decay)")]
        [SerializeField] private float hungerDecayIntervalSeconds = 60f;
        [SerializeField] private int hungerDecayAmount = 2;
        [SerializeField] private float moodDecayIntervalSeconds = 90f;
        [SerializeField] private int moodDecayAmount = 1;

        [Header("Ngưỡng cảm xúc nhàn rỗi")]
        [SerializeField] private int hungryThreshold = 30;
        [SerializeField] private int sadMoodThreshold = 35;
        [SerializeField] private int happyMoodThreshold = 75;
        [SerializeField] private int happyHungerThreshold = 50;

        private FirebasePetStatsDto _stats;
        private float _hungerTimer;
        private float _moodTimer;
        private bool _hasLocalMutation;

        public int Hunger => _stats != null ? _stats.hunger : 80;
        public int Mood => _stats != null ? _stats.mood : 85;
        public int Coin => _stats != null ? _stats.coin : 10;
        public string LastEmotion => _stats != null ? _stats.lastEmotion : "happy";
        public FirebasePetStatsDto CurrentStats => _stats;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveFirebaseClient();
            LoadInitialStats();
        }

        private void OnEnable()
        {
            ResolveFirebaseClient();
            if (firebaseClient != null)
            {
                firebaseClient.OnStatsLoaded += HandleFirebaseStatsLoaded;
            }
        }

        private void OnDisable()
        {
            if (firebaseClient != null)
            {
                firebaseClient.OnStatsLoaded -= HandleFirebaseStatsLoaded;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            NotifyStatsChanged();
            SyncPetIdleExpression();
        }

        private void Update()
        {
            if (_stats == null) return;

            bool changed = false;

            if (hungerDecayIntervalSeconds > 0f && hungerDecayAmount > 0)
            {
                _hungerTimer += Time.deltaTime;
                if (_hungerTimer >= hungerDecayIntervalSeconds)
                {
                    int ticks = Mathf.FloorToInt(_hungerTimer / hungerDecayIntervalSeconds);
                    _hungerTimer -= ticks * hungerDecayIntervalSeconds;
                    int prev = _stats.hunger;
                    _stats.hunger = Mathf.Clamp(_stats.hunger - ticks * hungerDecayAmount, 0, 100);
                    if (_stats.hunger != prev) changed = true;
                }
            }

            if (moodDecayIntervalSeconds > 0f && moodDecayAmount > 0)
            {
                _moodTimer += Time.deltaTime;
                if (_moodTimer >= moodDecayIntervalSeconds)
                {
                    int ticks = Mathf.FloorToInt(_moodTimer / moodDecayIntervalSeconds);
                    _moodTimer -= ticks * moodDecayIntervalSeconds;
                    int prev = _stats.mood;
                    _stats.mood = Mathf.Clamp(_stats.mood - ticks * moodDecayAmount, 0, 100);
                    if (_stats.mood != prev) changed = true;
                }
            }

            if (changed)
            {
                _hasLocalMutation = true;
                PersistAndNotify(immediateSync: false, forceIdleExpression: true);
            }
        }

        /// <summary>
        /// Ghi nhận tương tác vuốt ve chú chim (+5 Mood, log event "pet").
        /// </summary>
        public void ApplyPetting()
        {
            ApplyDelta(0, 5, 0, "happy", "pet", "touch", immediateSync: false);
        }

        /// <summary>
        /// Ghi nhận cho ăn táo thủ công từ nút HUD (+15 Hunger, +5 Mood, log event "feed").
        /// </summary>
        public void ApplyManualFeed()
        {
            ApplyDelta(15, 5, 0, "happy", "feed", "apple", immediateSync: false);
        }

        /// <summary>
        /// Cộng phần thưởng từ AI Vision YOLOv8n (event "vision" do ARFoodScanner ghi log).
        /// </summary>
        public void ApplyVisionReward(VisionResponseDto response)
        {
            if (response == null || !response.found) return;

            int hDelta = Mathf.Max(0, response.hunger_restore);
            int mDelta = Mathf.Max(0, response.mood_bonus);
            int cDelta = Mathf.Max(0, response.coin_bonus);

            ApplyDelta(hDelta, mDelta, cDelta, "excited", eventType: null, eventDetail: null, immediateSync: false);
        }

        /// <summary>
        /// Cộng phần thưởng sau khi chơi Mini-Game 2D (sẵn sàng cho N5 CatchFruitOverlayUI).
        /// </summary>
        public void ApplyMiniGameReward(int coinDelta, int moodDelta, bool logEvent = true)
        {
            int cDelta = Mathf.Max(0, coinDelta);
            int mDelta = Mathf.Max(0, moodDelta);
            string detail = $"coin+{cDelta},mood+{mDelta}";
            ApplyDelta(0, mDelta, cDelta, "happy", logEvent ? "minigame" : null, logEvent ? detail : null, immediateSync: false);
        }

        /// <summary>
        /// Cập nhật Animation và Biểu cảm mắt nhàn rỗi theo ngưỡng chỉ số khi chú chim đang rảnh.
        /// </summary>
        public void SyncPetIdleExpression()
        {
            if (_stats == null) return;

            string targetEmotion = EvaluateEmotionTag(_stats);
            if (_stats.lastEmotion != targetEmotion)
            {
                _stats.lastEmotion = targetEmotion;
                OnEmotionStateChanged?.Invoke(targetEmotion);
            }

            ARPetController pet = ARPetController.Instance;
            if (pet == null || pet.IsBusy) return;

            switch (targetEmotion)
            {
                case "sad":
                    pet.PlayAnim("Idle_B", 2.5f, loopAsIdle: true);
                    pet.SetEye("Eyes_Sad");
                    break;
                case "cry":
                    pet.PlayAnim("Sit", 2.5f, loopAsIdle: true);
                    pet.SetEye("Eyes_Cry");
                    break;
                case "happy":
                    pet.PlayAnim("Idle_A", 2.5f, loopAsIdle: true);
                    pet.SetEye("Eyes_Happy");
                    break;
                default:
                    pet.PlayAnim("Idle_A", 2.5f, loopAsIdle: true);
                    pet.SetEye("Eyes_Blink");
                    break;
            }
        }

        private void ApplyDelta(
            int hungerDelta,
            int moodDelta,
            int coinDelta,
            string interactionEmotion,
            string eventType,
            string eventDetail,
            bool immediateSync)
        {
            if (_stats == null)
            {
                _stats = FirebasePetStatsDto.CreateDefault();
            }

            _hasLocalMutation = true;
            _stats.hunger = Mathf.Clamp(_stats.hunger + hungerDelta, 0, 100);
            _stats.mood = Mathf.Clamp(_stats.mood + moodDelta, 0, 100);
            _stats.coin = Mathf.Max(0, _stats.coin + coinDelta);
            _stats.lastEmotion = string.IsNullOrEmpty(interactionEmotion)
                ? EvaluateEmotionTag(_stats)
                : interactionEmotion;

            PersistAndNotify(immediateSync, forceIdleExpression: false);

            if (!string.IsNullOrEmpty(eventType))
            {
                ResolveFirebaseClient();
                firebaseClient?.LogEvent(eventType, eventDetail ?? string.Empty);
            }
        }

        private void PersistAndNotify(bool immediateSync, bool forceIdleExpression)
        {
            ResolveFirebaseClient();
            if (firebaseClient != null)
            {
                firebaseClient.SaveStats(CloneStats(_stats), immediate: immediateSync);
            }
            else
            {
                _stats.updatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                PlayerPrefs.SetString(LocalFallbackPrefsKey, JsonUtility.ToJson(_stats));
                PlayerPrefs.Save();
            }

            NotifyStatsChanged();

            if (forceIdleExpression)
            {
                SyncPetIdleExpression();
            }
        }

        private void HandleFirebaseStatsLoaded(FirebasePetStatsDto loadedStats, bool fromCloud)
        {
            if (loadedStats == null || _hasLocalMutation)
            {
                return;
            }

            _stats = ClampClone(loadedStats);
            NotifyStatsChanged();
            SyncPetIdleExpression();
        }

        private void LoadInitialStats()
        {
            if (firebaseClient != null && firebaseClient.LatestStats != null)
            {
                _stats = ClampClone(firebaseClient.LatestStats);
                return;
            }

            string cached = PlayerPrefs.GetString(LocalFallbackPrefsKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(cached))
            {
                try
                {
                    var parsed = JsonUtility.FromJson<FirebasePetStatsDto>(cached);
                    if (parsed != null)
                    {
                        _stats = ClampClone(parsed);
                        return;
                    }
                }
                catch
                {
                    // Bỏ qua JSON hỏng và dùng mặc định
                }
            }

            _stats = FirebasePetStatsDto.CreateDefault();
        }

        private string EvaluateEmotionTag(FirebasePetStatsDto stats)
        {
            if (stats.hunger < hungryThreshold) return "sad";
            if (stats.mood < sadMoodThreshold) return "cry";
            if (stats.mood >= happyMoodThreshold && stats.hunger >= happyHungerThreshold) return "happy";
            return "neutral";
        }

        private void NotifyStatsChanged()
        {
            OnStatsChanged?.Invoke(CloneStats(_stats));
        }

        private void ResolveFirebaseClient()
        {
            if (firebaseClient == null)
            {
                firebaseClient = FirebaseRestClient.Instance ?? FindFirstObjectByType<FirebaseRestClient>();
            }
        }

        private static FirebasePetStatsDto ClampClone(FirebasePetStatsDto src)
        {
            return new FirebasePetStatsDto
            {
                hunger = Mathf.Clamp(src.hunger, 0, 100),
                mood = Mathf.Clamp(src.mood, 0, 100),
                coin = Mathf.Max(0, src.coin),
                lastEmotion = string.IsNullOrEmpty(src.lastEmotion) ? "happy" : src.lastEmotion,
                updatedAt = src.updatedAt
            };
        }

        private static FirebasePetStatsDto CloneStats(FirebasePetStatsDto src)
        {
            if (src == null) return FirebasePetStatsDto.CreateDefault();
            return new FirebasePetStatsDto
            {
                hunger = src.hunger,
                mood = src.mood,
                coin = src.coin,
                lastEmotion = src.lastEmotion,
                updatedAt = src.updatedAt
            };
        }
    }
}
