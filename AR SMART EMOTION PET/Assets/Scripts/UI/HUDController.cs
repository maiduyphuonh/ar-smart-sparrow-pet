using System;
using ARSmartPet.AR;
using ARSmartPet.Cloud;
using ARSmartPet.Net;
using ARSmartPet.Pet;
using UnityEngine;
using UnityEngine.UI;

namespace ARSmartPet.UI
{
    /// <summary>
    /// Điều khiển giao diện HUD 2D Portrait trên Canvas Overlay (SafeArea iPhone):
    /// Top Bar (Hunger/Mood/Coin/Cloud/Đặt lại), Status Banner và Bottom Dock (Cho Ăn / Quét AI / Mini-Game).
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        public static HUDController Instance { get; private set; }

        public event Action OnMiniGameRequested;

        [Header("Hệ thống (Tự tìm nếu bỏ trống)")]
        [SerializeField] private PetStats petStats;
        [SerializeField] private ARFoodScanner foodScanner;
        [SerializeField] private ARPlacementController placementController;
        [SerializeField] private FirebaseRestClient firebaseClient;

        [Header("SafeArea & Root")]
        [SerializeField] private RectTransform safeAreaRoot;
        [SerializeField] private GameObject hudContentRoot;

        [Header("Top Bar — Chỉ số & Cloud")]
        [SerializeField] private Slider hungerSlider;
        [SerializeField] private Image hungerFillImage;
        [SerializeField] private Text hungerValueText;
        [SerializeField] private Slider moodSlider;
        [SerializeField] private Image moodFillImage;
        [SerializeField] private Text moodValueText;
        [SerializeField] private Text coinValueText;
        [SerializeField] private Image cloudDotImage;
        [SerializeField] private Text cloudStatusText;
        [SerializeField] private Button resetPlaceButton;

        [Header("Status Banner")]
        [SerializeField] private Text statusBannerText;

        [Header("Bottom Action Dock")]
        [SerializeField] private Button feedButton;
        [SerializeField] private Button scanFoodButton;
        [SerializeField] private Text scanButtonLabel;
        [SerializeField] private Button miniGameButton;

        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private bool _lastScanState;
        private Font _runtimeOsFont;

        private static readonly Color ColorGood = new Color(0.24f, 0.85f, 0.56f, 1f);
        private static readonly Color ColorWarn = new Color(0.98f, 0.72f, 0.22f, 1f);
        private static readonly Color ColorLow = new Color(0.95f, 0.34f, 0.38f, 1f);
        private static readonly Color ColorOffline = new Color(0.62f, 0.67f, 0.74f, 1f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveReferences();
            ApplyDynamicVietnameseFont();
            BindButtons();
            ApplySafeArea(force: true);
        }

        private void OnEnable()
        {
            ResolveReferences();
            SubscribeEvents();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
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
            ApplySafeArea(force: true);
            RefreshAll();
        }

        private void Update()
        {
            ApplySafeArea(force: false);

            if (foodScanner != null && foodScanner.IsScanning != _lastScanState)
            {
                UpdateScanButtonState(foodScanner.IsScanning);
            }
        }

        public void SetHudVisible(bool visible)
        {
            GameObject target = hudContentRoot != null
                ? hudContentRoot
                : (safeAreaRoot != null ? safeAreaRoot.gameObject : null);

            if (target != null)
            {
                target.SetActive(visible);
            }
        }

        public void ShowBannerMessage(string message)
        {
            if (statusBannerText != null && !string.IsNullOrWhiteSpace(message))
            {
                statusBannerText.text = message;
            }
        }

        private void ResolveReferences()
        {
            if (petStats == null) petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>();
            if (foodScanner == null) foodScanner = ARFoodScanner.Instance ?? FindFirstObjectByType<ARFoodScanner>();
            if (placementController == null) placementController = FindFirstObjectByType<ARPlacementController>();
            if (firebaseClient == null) firebaseClient = FirebaseRestClient.Instance ?? FindFirstObjectByType<FirebaseRestClient>();
        }

        private void BindButtons()
        {
            if (resetPlaceButton != null)
            {
                resetPlaceButton.onClick.RemoveListener(HandleResetPlaceClicked);
                resetPlaceButton.onClick.AddListener(HandleResetPlaceClicked);
            }
            if (feedButton != null)
            {
                feedButton.onClick.RemoveListener(HandleFeedClicked);
                feedButton.onClick.AddListener(HandleFeedClicked);
            }
            if (scanFoodButton != null)
            {
                scanFoodButton.onClick.RemoveListener(HandleScanFoodClicked);
                scanFoodButton.onClick.AddListener(HandleScanFoodClicked);
            }
            if (miniGameButton != null)
            {
                miniGameButton.onClick.RemoveListener(HandleMiniGameClicked);
                miniGameButton.onClick.AddListener(HandleMiniGameClicked);
            }
        }

        private void SubscribeEvents()
        {
            if (petStats != null)
            {
                petStats.OnStatsChanged -= HandleStatsChanged;
                petStats.OnStatsChanged += HandleStatsChanged;
            }
            if (foodScanner != null)
            {
                foodScanner.OnStatusChanged -= HandleScannerStatusChanged;
                foodScanner.OnStatusChanged += HandleScannerStatusChanged;
                foodScanner.OnScanCompleted -= HandleScanCompleted;
                foodScanner.OnScanCompleted += HandleScanCompleted;
            }
            if (placementController != null)
            {
                placementController.OnPetPlaced -= HandlePetPlaced;
                placementController.OnPetPlaced += HandlePetPlaced;
            }
            if (firebaseClient != null)
            {
                firebaseClient.OnSyncStatusChanged -= HandleSyncStatusChanged;
                firebaseClient.OnSyncStatusChanged += HandleSyncStatusChanged;
            }
        }

        private void UnsubscribeEvents()
        {
            if (petStats != null) petStats.OnStatsChanged -= HandleStatsChanged;
            if (foodScanner != null)
            {
                foodScanner.OnStatusChanged -= HandleScannerStatusChanged;
                foodScanner.OnScanCompleted -= HandleScanCompleted;
            }
            if (placementController != null) placementController.OnPetPlaced -= HandlePetPlaced;
            if (firebaseClient != null) firebaseClient.OnSyncStatusChanged -= HandleSyncStatusChanged;
        }

        private void RefreshAll()
        {
            if (petStats != null && petStats.CurrentStats != null)
            {
                HandleStatsChanged(petStats.CurrentStats);
            }
            else if (firebaseClient != null && firebaseClient.LatestStats != null)
            {
                HandleStatsChanged(firebaseClient.LatestStats);
            }

            HandleSyncStatusChanged(firebaseClient != null ? firebaseClient.LastSyncStatus : "Local");
            UpdateScanButtonState(foodScanner != null && foodScanner.IsScanning);

            bool hasPet = placementController != null && placementController.SpawnedPet != null;
            ShowBannerMessage(hasPet
                ? "Pip đã sẵn sàng! Chạm chim để vuốt ve hoặc chọn bên dưới."
                : "Quét mặt bàn thật và chạm màn hình để đặt chú chim Pip.");
        }

        private void HandleStatsChanged(FirebasePetStatsDto stats)
        {
            if (stats == null) return;

            int hunger = Mathf.Clamp(stats.hunger, 0, 100);
            int mood = Mathf.Clamp(stats.mood, 0, 100);
            int coin = Mathf.Max(0, stats.coin);

            if (hungerSlider != null) hungerSlider.value = hunger;
            if (hungerValueText != null) hungerValueText.text = $"Độ no: {hunger}%";
            if (hungerFillImage != null) hungerFillImage.color = PickStatColor(hunger);

            if (moodSlider != null) moodSlider.value = mood;
            if (moodValueText != null) moodValueText.text = $"Vui vẻ: {mood}%";
            if (moodFillImage != null) moodFillImage.color = PickStatColor(mood);

            if (coinValueText != null) coinValueText.text = $"Xu: {coin}";
        }

        private void HandleSyncStatusChanged(string rawStatus)
        {
            string s = string.IsNullOrEmpty(rawStatus) ? "Local" : rawStatus;

            if (cloudDotImage != null)
            {
                if (s.IndexOf("Cloud OK", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cloudDotImage.color = ColorGood;
                }
                else if (s.IndexOf("Dang dong bo", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cloudDotImage.color = ColorWarn;
                }
                else
                {
                    cloudDotImage.color = ColorOffline;
                }
            }

            if (cloudStatusText != null)
            {
                if (s.IndexOf("Cloud OK", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cloudStatusText.text = "Cloud OK";
                }
                else if (s.IndexOf("Dang dong bo", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cloudStatusText.text = "Đang đồng bộ...";
                }
                else if (s.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cloudStatusText.text = "Cloud Offline";
                }
                else
                {
                    cloudStatusText.text = "Lưu cục bộ";
                }
            }
        }

        private void HandleScannerStatusChanged(string statusText)
        {
            ShowBannerMessage(statusText);
            UpdateScanButtonState(foodScanner != null && foodScanner.IsScanning);
        }

        private void HandleScanCompleted(VisionResponseDto response)
        {
            UpdateScanButtonState(false);
            if (response == null) return;

            if (response.found)
            {
                string foodName = !string.IsNullOrWhiteSpace(response.food_label_vi)
                    ? response.food_label_vi
                    : response.food_item;
                int pct = Mathf.RoundToInt(Mathf.Clamp01(response.confidence) * 100f);
                ShowBannerMessage($"AI nhận diện: {foodName} ({pct}%) +{response.hunger_restore} No, +{response.coin_bonus} Xu!");
            }
            else
            {
                ShowBannerMessage("AI chưa thấy đồ ăn — hãy đưa lại gần hơn hoặc bấm Cho Ăn.");
            }
        }

        private void HandlePetPlaced(GameObject spawnedPet)
        {
            if (spawnedPet != null)
            {
                ShowBannerMessage("Đã đặt Pip lên bàn! Chạm chim để vuốt ve nhé.");
                petStats?.SyncPetIdleExpression();
            }
            else
            {
                ShowBannerMessage("Quét mặt bàn thật và chạm màn hình để đặt lại Pip.");
            }
        }

        private void HandleResetPlaceClicked()
        {
            ResolveReferences();
            placementController?.ResetPlacement();
        }

        private void HandleFeedClicked()
        {
            ResolveReferences();
            ARPetController pet = ARPetController.Instance;
            if (pet == null)
            {
                ShowBannerMessage("Hãy quét mặt bàn và chạm đặt Pip trước khi cho ăn nhé!");
                return;
            }

            if (pet.IsBusy)
            {
                ShowBannerMessage("Pip đang ăn hoặc phản hồi, đợi một chút nhé!");
                return;
            }

            pet.FeedApple();
            ShowBannerMessage("Đang ném táo cho Pip (+15 No, +5 Vui)...");
        }

        private void HandleScanFoodClicked()
        {
            ResolveReferences();
            if (foodScanner == null)
            {
                ShowBannerMessage("Chưa gắn ARFoodScanner trong Scene.");
                return;
            }

            foodScanner.TriggerScan();
            UpdateScanButtonState(foodScanner.IsScanning);
        }

        private void HandleMiniGameClicked()
        {
            if (OnMiniGameRequested != null)
            {
                OnMiniGameRequested.Invoke();
                return;
            }

            ShowBannerMessage("Mini-Game 2D Hứng Trái Cây sẽ mở ở bước N5!");
        }

        private void UpdateScanButtonState(bool isScanning)
        {
            _lastScanState = isScanning;
            if (scanFoodButton != null)
            {
                scanFoodButton.interactable = !isScanning;
            }
            if (scanButtonLabel != null)
            {
                scanButtonLabel.text = isScanning ? "Đang quét..." : "Quét Đồ Ăn";
            }
        }

        private void ApplySafeArea(bool force)
        {
            if (safeAreaRoot == null) return;

            Rect safe = Screen.safeArea;
            Vector2Int screenSize = new Vector2Int(Screen.width, Screen.height);
            if (!force && safe == _lastSafeArea && screenSize == _lastScreenSize) return;
            if (screenSize.x <= 0 || screenSize.y <= 0) return;

            _lastSafeArea = safe;
            _lastScreenSize = screenSize;

            Vector2 anchorMin = safe.position;
            Vector2 anchorMax = safe.position + safe.size;
            anchorMin.x /= screenSize.x;
            anchorMin.y /= screenSize.y;
            anchorMax.x /= screenSize.x;
            anchorMax.y /= screenSize.y;

            safeAreaRoot.anchorMin = anchorMin;
            safeAreaRoot.anchorMax = anchorMax;
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;
        }

        private void ApplyDynamicVietnameseFont()
        {
            try
            {
                _runtimeOsFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Helvetica Neue", "SF Pro Text", "Arial", "Helvetica" },
                    28
                );
            }
            catch
            {
                _runtimeOsFont = null;
            }

            if (_runtimeOsFont == null) return;

            Text[] allTexts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < allTexts.Length; i++)
            {
                if (allTexts[i] != null)
                {
                    allTexts[i].font = _runtimeOsFont;
                }
            }
        }

        private static Color PickStatColor(int value)
        {
            if (value >= 60) return ColorGood;
            if (value >= 30) return ColorWarn;
            return ColorLow;
        }
    }
}
