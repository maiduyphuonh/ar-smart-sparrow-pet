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
        public event Action<int> OnLevelUp;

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

        public const int AppleBuyPrice = 5;
        public const int MinHungerToPlay = 50;
        public const int MiniGameHungerCost = 50;
        public const int MinHungerToPlayPeck = 25;
        public const int PeckGameHungerCost = 25;

        public int Hunger => _stats != null ? _stats.hunger : 80;
        public int Mood => _stats != null ? _stats.mood : 85;
        public int Coin => _stats != null ? _stats.coin : 10;
        public int Apples => _stats != null ? _stats.apples : 2;
        public int Level => _stats != null ? Mathf.Max(1, _stats.level) : 1;
        public int Xp => _stats != null ? Mathf.Max(0, _stats.xp) : 0;
        public int BestRunnerScore => _stats != null ? _stats.bestRunnerScore : 0;
        public int BestPeckScore => _stats != null ? _stats.bestPeckScore : 0;
        public string LastEmotion => _stats != null ? _stats.lastEmotion : "happy";
        public FirebasePetStatsDto CurrentStats => _stats;

        public static int CalculateLevelFromXp(int totalXp)
        {
            if (totalXp < 50) return 1;
            if (totalXp < 120) return 2;
            return 3 + (totalXp - 120) / 100;
        }

        public static int GetNextLevelXpTarget(int currentLevel)
        {
            if (currentLevel <= 1) return 50;
            if (currentLevel == 2) return 120;
            return 120 + (currentLevel - 2) * 100;
        }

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
            ApplyDelta(0, 5, 0, 0, 0, 8, "happy", "pet", "touch", immediateSync: false);
        }

        /// <summary>
        /// Ghi nhận tương tác từ Khay ném vật (Bóng nước, Lá khô, Đá nhỏ) hoặc dỗ dành hồi tỉnh.
        /// </summary>
        public void ApplyInteractiveThrow(string itemKind, int hungerDelta, int moodDelta, string emotionTag)
        {
            int xpGain = moodDelta > 0 ? 6 : 2;
            ApplyDelta(hungerDelta, moodDelta, 0, 0, 0, xpGain, emotionTag, "throw", itemKind, immediateSync: false);
        }

        /// <summary>
        /// Ghi nhận tương tác trực tiếp trên bàn AR (hái táo trên cây, bắt bọ, sút bóng, bắt đom đóm).
        /// </summary>
        public void ApplyForageOrPlayReward(int hungerDelta, int moodDelta, int coinDelta, int appleDelta, string eventType, string detail)
        {
            ApplyDelta(hungerDelta, moodDelta, coinDelta, appleDelta, 0, 15, "happy", eventType, detail, immediateSync: false);
        }

        /// <summary>
        /// Kiểm tra Pip có đủ thể lực (Hunger >= MinHungerToPlay) để chơi Mini-game chạy nhảy hay không.
        /// </summary>
        public bool CanPlayMiniGame(out string reason)
        {
            if (Hunger < MinHungerToPlay)
            {
                reason = $"Pip cần ít nhất {MinHungerToPlay}% Độ no để chạy nhảy (hiện {Hunger}%)! Cho ăn trước nhé.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Kiểm tra Pip có đủ thể lực (Hunger >= MinHungerToPlayPeck) để chơi Săn Sâu Hốc Cây hay không.
        /// </summary>
        public bool CanPlayPeckGame(out string reason)
        {
            if (Hunger < MinHungerToPlayPeck)
            {
                reason = $"Pip cần ít nhất {MinHungerToPlayPeck}% Độ no để săn sâu (hiện {Hunger}%)! Cho ăn trước nhé.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Thực hiện động tác bằng tay trên bàn AR: trừ Độ no (tốn sức) và tăng nhẹ Vui vẻ.
        /// </summary>
        public bool TryPerformTrick(string trickName, int hungerCost, int moodGain, out string failReason)
        {
            failReason = string.Empty;
            if (_stats == null)
            {
                _stats = FirebasePetStatsDto.CreateDefault();
            }

            int cost = Mathf.Max(1, hungerCost);
            if (_stats.hunger < cost)
            {
                failReason = $"Pip đói quá rồi ({_stats.hunger}% < {cost}%), cho Pip ăn Táo trước khi làm trò nhé!";
                return false;
            }

            int gain = Mathf.Max(0, moodGain);
            ApplyDelta(-cost, gain, 0, 0, 0, 6, "happy", "trick", trickName, immediateSync: false);
            return true;
        }

        /// <summary>
        /// Cho ăn táo: ưu tiên dùng 1 Táo trong kho; nếu hết Táo thì mua nhanh bằng 5 Xu.
        /// </summary>
        public bool TryManualFeed(out bool boughtWithCoin, out string failReason)
        {
            boughtWithCoin = false;
            failReason = string.Empty;

            if (_stats == null)
            {
                _stats = FirebasePetStatsDto.CreateDefault();
            }

            if (_stats.apples > 0)
            {
                ApplyDelta(15, 5, 0, -1, 0, 15, "happy", "feed", "apple_stock", immediateSync: false);
                return true;
            }

            if (_stats.coin >= AppleBuyPrice)
            {
                boughtWithCoin = true;
                ApplyDelta(15, 5, -AppleBuyPrice, 0, 0, 15, "happy", "feed", "buy_apple_5coin", immediateSync: false);
                return true;
            }

            failReason = $"Hết Táo và không đủ {AppleBuyPrice} Xu! Hãy chơi Mini-Game hoặc Quét Đồ Ăn AI.";
            return false;
        }

        /// <summary>
        /// Ghi nhận cho ăn táo thủ công từ nút HUD (tương thích ngược).
        /// </summary>
        public void ApplyManualFeed()
        {
            TryManualFeed(out _, out _);
        }

        /// <summary>
        /// Cộng phần thưởng từ AI Vision YOLOv8n (miễn phí, không tốn Táo trong kho).
        /// </summary>
        public void ApplyVisionReward(VisionResponseDto response)
        {
            if (response == null || !response.found) return;

            int hDelta = Mathf.Max(0, response.hunger_restore);
            int mDelta = Mathf.Max(0, response.mood_bonus);
            int cDelta = Mathf.Max(0, response.coin_bonus);

            ApplyDelta(hDelta, mDelta, cDelta, 0, 0, 30, "excited", eventType: null, eventDetail: null, immediateSync: false);
        }

        /// <summary>
        /// Cộng phần thưởng sau khi chơi Mini-Game Chim Chạy Nhảy (Táo + Xu + Mood, tiêu hao nhẹ thể lực).
        /// </summary>
        public void ApplyMiniGameReward(int appleDelta, int coinDelta, int moodDelta, int runnerScore, bool crashed, bool logEvent = true)
        {
            int aDelta = Mathf.Max(0, appleDelta);
            int cDelta = Mathf.Max(0, coinDelta);
            int mDelta = Mathf.Max(0, moodDelta);
            int hCost = -MiniGameHungerCost;
            int xpGain = Mathf.Clamp(15 + runnerScore / 8, 15, 45);
            string emotion = crashed ? "dizzy" : "happy";
            string detail = $"apples+{aDelta},coin+{cDelta},mood+{mDelta},score={runnerScore},crash={crashed}";
            ApplyDelta(hCost, mDelta, cDelta, aDelta, runnerScore, xpGain, emotion, logEvent ? "minigame" : null, logEvent ? detail : null, immediateSync: false);
        }

        /// <summary>
        /// Cộng phần thưởng sau khi chơi Mini-Game Săn Sâu Hốc Cây (Táo + Xu + Mood, tiêu hao 25% Độ no).
        /// </summary>
        public void ApplyPeckGameReward(int appleDelta, int coinDelta, int moodDelta, int peckScore, int maxCombo, bool logEvent = true)
        {
            int aDelta = Mathf.Max(0, appleDelta);
            int cDelta = Mathf.Max(0, coinDelta);
            int mDelta = Mathf.Max(0, moodDelta);
            int xpGain = Mathf.Clamp(15 + peckScore / 10, 15, 40);
            if (_stats != null && peckScore > _stats.bestPeckScore)
            {
                _stats.bestPeckScore = peckScore;
            }

            string detail = $"peck:apples+{aDelta},coin+{cDelta},mood+{mDelta},score={peckScore},combo={maxCombo}";
            ApplyDelta(-PeckGameHungerCost, mDelta, cDelta, aDelta, 0, xpGain, "happy", logEvent ? "minigame" : null, logEvent ? detail : null, immediateSync: false);
        }

        /// <summary>
        /// Overload tương thích ngược với signature cũ.
        /// </summary>
        public void ApplyMiniGameReward(int coinDelta, int moodDelta, bool logEvent = true)
        {
            ApplyMiniGameReward(0, coinDelta, moodDelta, 0, crashed: false, logEvent: logEvent);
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
                    pet.SetEye("Sweat_L");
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
                    pet.PlayAnim("Idle_C", 2.5f, loopAsIdle: true);
                    pet.SetEye("Eyes_Blink");
                    break;
            }
        }

        private void ApplyDelta(
            int hungerDelta,
            int moodDelta,
            int coinDelta,
            int appleDelta,
            int runnerScore,
            int xpDelta,
            string interactionEmotion,
            string eventType,
            string eventDetail,
            bool immediateSync)
        {
            if (_stats == null)
            {
                _stats = FirebasePetStatsDto.CreateDefault();
            }

            int prevLevel = Mathf.Max(1, _stats.level);

            _hasLocalMutation = true;
            _stats.hunger = Mathf.Clamp(_stats.hunger + hungerDelta, 0, 100);
            _stats.mood = Mathf.Clamp(_stats.mood + moodDelta, 0, 100);
            _stats.coin = Mathf.Max(0, _stats.coin + coinDelta);
            _stats.apples = Mathf.Max(0, _stats.apples + appleDelta);
            _stats.xp = Mathf.Max(0, _stats.xp + Mathf.Max(0, xpDelta));
            _stats.level = Mathf.Max(prevLevel, CalculateLevelFromXp(_stats.xp));

            if (runnerScore > _stats.bestRunnerScore)
            {
                _stats.bestRunnerScore = runnerScore;
            }
            _stats.lastEmotion = string.IsNullOrEmpty(interactionEmotion)
                ? EvaluateEmotionTag(_stats)
                : interactionEmotion;

            PersistAndNotify(immediateSync, forceIdleExpression: false);

            if (!string.IsNullOrEmpty(eventType))
            {
                ResolveFirebaseClient();
                firebaseClient?.LogEvent(eventType, eventDetail ?? string.Empty);
            }

            if (_stats.level > prevLevel)
            {
                OnLevelUp?.Invoke(_stats.level);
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
            int xp = Mathf.Max(0, src.xp);
            int level = Mathf.Max(1, Mathf.Max(src.level, CalculateLevelFromXp(xp)));
            return new FirebasePetStatsDto
            {
                hunger = Mathf.Clamp(src.hunger, 0, 100),
                mood = Mathf.Clamp(src.mood, 0, 100),
                coin = Mathf.Max(0, src.coin),
                apples = Mathf.Max(0, src.apples),
                level = level,
                xp = xp,
                bestRunnerScore = Mathf.Max(0, src.bestRunnerScore),
                bestPeckScore = Mathf.Max(0, src.bestPeckScore),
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
                apples = src.apples,
                level = Mathf.Max(1, src.level),
                xp = Mathf.Max(0, src.xp),
                bestRunnerScore = src.bestRunnerScore,
                bestPeckScore = src.bestPeckScore,
                lastEmotion = src.lastEmotion,
                updatedAt = src.updatedAt
            };
        }
    }
}
