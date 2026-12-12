using System;
using ARSmartPet.AR;
using ARSmartPet.Cloud;
using ARSmartPet.Core;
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
        [SerializeField] private ARPortalController portalController;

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
        [SerializeField] private Text levelBadgeText;
        [SerializeField] private Image cloudDotImage;
        [SerializeField] private Text cloudStatusText;
        [SerializeField] private Button muteAudioButton;
        [SerializeField] private Button resetPlaceButton;

        [Header("Status Banner (Toast tự ẩn)")]
        [SerializeField] private Text statusBannerText;
        [SerializeField] private CanvasGroup statusBannerGroup;

        [Header("Bottom Action Dock & Portal Controls")]
        [SerializeField] private Button locomotionButton;
        [SerializeField] private Button scanFoodButton;
        [SerializeField] private Text scanButtonLabel;
        [SerializeField] private Button portalToggleButton;
        [SerializeField] private Button miniGameButton;
        [SerializeField] private GameObject portalBarRoot;
        [SerializeField] private Button portalScaleButton;
        [SerializeField] private Button portalTravelButton;

        [Header("Khay 2 Ô Ném Vật (Táo + 1 Vật Random)")]
        [SerializeField] private Button feedButton;
        [SerializeField] private Image feedButtonIcon;
        [SerializeField] private Button throwSlot2Button;
        [SerializeField] private Image throwSlot2Icon;

        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private bool _lastScanState;
        private Font _runtimeOsFont;
        private Text _feedButtonLabel;
        private Text _locomotionLabel;
        private Text _muteLabel;
        private Text _portalToggleLabel;
        private Text _portalScaleLabel;
        private Text _portalTravelLabel;
        private Text _slot2Label;
        private Image _slot2Image;
        private string _slot2Item = "waterball";
        private ARPetController _subscribedPet;
        private float _bannerVisibleUntil;
        private bool _bannerKeepVisible;

        private static readonly string[] RandomThrowPool = { "waterball", "leaf", "rock" };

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
            ApplyRuntimeUiStyling();
            BindButtons();
            ApplySafeArea(force: true);
        }

        private void ApplyRuntimeUiStyling()
        {
            Sprite panelSp = ProceduralUISprites.RoundedPanel;
            Sprite btnSp = ProceduralUISprites.RoundedButton;
            Sprite pillSp = ProceduralUISprites.PillBar;

            Image[] images = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null) continue;
                string n = img.gameObject.name;

                if (n == "CloudDot") { img.sprite = ProceduralUISprites.Circle; continue; }
                if (n == "HungerIcon") { img.sprite = ProceduralUISprites.HungerFood; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "MoodIcon") { img.sprite = ProceduralUISprites.Heart; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "AppleBadgeIcon") { img.sprite = ProceduralUISprites.Apple; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "CoinBadgeIcon") { img.sprite = ProceduralUISprites.Coin; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "LevelIcon") { img.sprite = ProceduralUISprites.Crown; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "Icon") { img.preserveAspect = true; continue; }

                if (img.GetComponent<Button>() != null)
                {
                    img.sprite = btnSp;
                    img.type = Image.Type.Sliced;
                    if (img.GetComponent<UIButtonPunch>() == null) img.gameObject.AddComponent<UIButtonPunch>();
                }
                else if (n == "Background" || n == "Fill")
                {
                    img.sprite = pillSp;
                    img.type = Image.Type.Sliced;
                }
                else if (n == "TopBar" || n == "StatusBanner" || n == "ThrowTrayBar" || n == "PortalBar" || n == "BottomDock" || n == "CoinBadge" || n == "LevelBadge")
                {
                    img.sprite = panelSp;
                    img.type = Image.Type.Sliced;
                }
            }

            if (statusBannerGroup == null && statusBannerText != null && statusBannerText.transform.parent != null)
            {
                GameObject bannerGo = statusBannerText.transform.parent.gameObject;
                statusBannerGroup = bannerGo.GetComponent<CanvasGroup>() ?? bannerGo.AddComponent<CanvasGroup>();
                statusBannerGroup.blocksRaycasts = false;
                statusBannerGroup.interactable = false;
            }

            if (statusBannerText != null && statusBannerText.GetComponent<Shadow>() == null)
            {
                Shadow s = statusBannerText.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.72f);
                s.effectDistance = new Vector2(1.5f, -1.5f);
            }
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

            // Toast thông báo tự mờ ẩn mượt sau 3.8 giây cho màn hình AR thoáng sạch
            if (statusBannerGroup != null)
            {
                bool keep = _bannerKeepVisible || Time.unscaledTime < _bannerVisibleUntil;
                float targetAlpha = keep ? 1f : 0f;
                if (Mathf.Abs(statusBannerGroup.alpha - targetAlpha) > 0.01f)
                {
                    statusBannerGroup.alpha = Mathf.MoveTowards(statusBannerGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 2.5f);
                }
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
                bool hasPet = placementController != null && placementController.SpawnedPet != null;
                _bannerKeepVisible = !hasPet;
                _bannerVisibleUntil = Time.unscaledTime + 3.8f;
                if (statusBannerGroup != null) statusBannerGroup.alpha = 1f;
            }
        }

        private void ResolveReferences()
        {
            if (petStats == null) petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>();
            if (foodScanner == null) foodScanner = ARFoodScanner.Instance ?? FindFirstObjectByType<ARFoodScanner>();
            if (placementController == null) placementController = FindFirstObjectByType<ARPlacementController>();
            if (firebaseClient == null) firebaseClient = FirebaseRestClient.Instance ?? FindFirstObjectByType<FirebaseRestClient>();
            if (portalController == null) portalController = ARPortalController.Instance ?? FindFirstObjectByType<ARPortalController>();
        }

        private void BindButtons()
        {
            if (resetPlaceButton != null)
            {
                resetPlaceButton.onClick.RemoveListener(HandleResetPlaceClicked);
                resetPlaceButton.onClick.AddListener(HandleResetPlaceClicked);
            }
            if (muteAudioButton != null)
            {
                muteAudioButton.onClick.RemoveListener(HandleMuteClicked);
                muteAudioButton.onClick.AddListener(HandleMuteClicked);
                _muteLabel = muteAudioButton.GetComponentInChildren<Text>(true);
            }
            if (feedButton != null)
            {
                feedButton.onClick.RemoveListener(HandleFeedClicked);
                feedButton.onClick.AddListener(HandleFeedClicked);
                _feedButtonLabel = feedButton.GetComponentInChildren<Text>(true);
            }
            if (locomotionButton != null)
            {
                locomotionButton.onClick.RemoveListener(HandleLocomotionClicked);
                locomotionButton.onClick.AddListener(HandleLocomotionClicked);
                _locomotionLabel = locomotionButton.GetComponentInChildren<Text>(true);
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
            if (portalToggleButton != null)
            {
                portalToggleButton.onClick.RemoveListener(HandlePortalToggleClicked);
                portalToggleButton.onClick.AddListener(HandlePortalToggleClicked);
                _portalToggleLabel = portalToggleButton.GetComponentInChildren<Text>(true);
            }
            if (portalScaleButton != null)
            {
                portalScaleButton.onClick.RemoveListener(HandlePortalScaleClicked);
                portalScaleButton.onClick.AddListener(HandlePortalScaleClicked);
                _portalScaleLabel = portalScaleButton.GetComponentInChildren<Text>(true);
            }
            if (portalTravelButton != null)
            {
                portalTravelButton.onClick.RemoveListener(HandlePortalTravelClicked);
                portalTravelButton.onClick.AddListener(HandlePortalTravelClicked);
                _portalTravelLabel = portalTravelButton.GetComponentInChildren<Text>(true);
            }
            if (throwSlot2Button != null)
            {
                _slot2Label = throwSlot2Button.GetComponentInChildren<Text>(true);
                _slot2Image = throwSlot2Button.GetComponent<Image>();
                throwSlot2Button.onClick.RemoveAllListeners();
                throwSlot2Button.onClick.AddListener(HandleThrowRandomClicked);
            }

            if (feedButtonIcon != null)
            {
                feedButtonIcon.sprite = ProceduralUISprites.Apple;
                feedButtonIcon.preserveAspect = true;
                feedButtonIcon.color = Color.white;
            }
            _slot2Item = "waterball";
            RefreshThrowSlotVisuals();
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
                foodScanner.OnPendingThrowResolved -= HandlePendingThrowResolved;
                foodScanner.OnPendingThrowResolved += HandlePendingThrowResolved;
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
            PetAudioManager audio = PetAudioManager.EnsureInstance();
            if (audio != null)
            {
                audio.OnMuteChanged -= RefreshMuteLabel;
                audio.OnMuteChanged += RefreshMuteLabel;
                RefreshMuteLabel(audio.IsMuted);
            }
            if (portalController != null)
            {
                portalController.OnPortalOpenChanged -= HandlePortalStateChanged;
                portalController.OnPortalOpenChanged += HandlePortalStateChanged;
                portalController.OnInsideStateChanged -= HandlePortalStateChanged;
                portalController.OnInsideStateChanged += HandlePortalStateChanged;
                portalController.OnScaleModeChanged -= HandlePortalScaleModeChanged;
                portalController.OnScaleModeChanged += HandlePortalScaleModeChanged;
                portalController.OnPortalFeedback -= ShowBannerMessage;
                portalController.OnPortalFeedback += ShowBannerMessage;
            }
            SubscribePetEvents();
        }

        private void UnsubscribeEvents()
        {
            if (petStats != null) petStats.OnStatsChanged -= HandleStatsChanged;
            if (foodScanner != null)
            {
                foodScanner.OnStatusChanged -= HandleScannerStatusChanged;
                foodScanner.OnScanCompleted -= HandleScanCompleted;
                foodScanner.OnPendingThrowResolved -= HandlePendingThrowResolved;
            }
            if (placementController != null) placementController.OnPetPlaced -= HandlePetPlaced;
            if (firebaseClient != null) firebaseClient.OnSyncStatusChanged -= HandleSyncStatusChanged;
            if (portalController != null)
            {
                portalController.OnPortalOpenChanged -= HandlePortalStateChanged;
                portalController.OnInsideStateChanged -= HandlePortalStateChanged;
                portalController.OnScaleModeChanged -= HandlePortalScaleModeChanged;
                portalController.OnPortalFeedback -= ShowBannerMessage;
            }
            if (PetAudioManager.Instance != null) PetAudioManager.Instance.OnMuteChanged -= RefreshMuteLabel;
            UnsubscribePetEvents();
        }

        private void SubscribePetEvents()
        {
            ARPetController pet = ARPetController.Instance;
            if (pet == null) return;
            if (_subscribedPet == pet) return;

            UnsubscribePetEvents();
            _subscribedPet = pet;
            _subscribedPet.OnLocomotionChanged += HandleLocomotionChanged;
            _subscribedPet.OnFeedbackMessage += ShowBannerMessage;
            HandleLocomotionChanged(_subscribedPet.CurrentLocomotion);
        }

        private void UnsubscribePetEvents()
        {
            if (_subscribedPet != null)
            {
                _subscribedPet.OnLocomotionChanged -= HandleLocomotionChanged;
                _subscribedPet.OnFeedbackMessage -= ShowBannerMessage;
                _subscribedPet = null;
            }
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
            SubscribePetEvents();
            RefreshThrowSlotVisuals();
            RefreshPortalUi();

            bool hasPet = placementController != null && placementController.SpawnedPet != null;
            ShowBannerMessage(hasPet
                ? "Quay sang phải gặp Pip, hoặc bước xuyên Cổng AR để Pip bay dẫn đường!"
                : "Quét mặt bàn/sàn thật và chạm để đặt Cổng AR (khu của Pip ở bên phải cổng).");
        }

        private void HandleStatsChanged(FirebasePetStatsDto stats)
        {
            if (stats == null) return;

            int hunger = Mathf.Clamp(stats.hunger, 0, 100);
            int mood = Mathf.Clamp(stats.mood, 0, 100);
            int coin = Mathf.Max(0, stats.coin);
            int apples = Mathf.Max(0, stats.apples);

            if (hungerSlider != null) hungerSlider.value = hunger;
            if (hungerValueText != null) hungerValueText.text = $"Độ no: {hunger}%";
            if (hungerFillImage != null) hungerFillImage.color = PickStatColor(hunger);

            if (moodSlider != null) moodSlider.value = mood;
            if (moodValueText != null) moodValueText.text = $"Vui vẻ: {mood}%";
            if (moodFillImage != null) moodFillImage.color = PickStatColor(mood);

            if (coinValueText != null) coinValueText.text = $"{apples} Táo | {coin} Xu";
            if (levelBadgeText != null) levelBadgeText.text = $"LV {Mathf.Max(1, stats.level)}";

            if (_feedButtonLabel != null)
            {
                if (apples > 0)
                {
                    _feedButtonLabel.text = $"Ném Táo ({apples})";
                }
                else if (coin >= PetStats.AppleBuyPrice)
                {
                    _feedButtonLabel.text = $"Mua Táo ({PetStats.AppleBuyPrice} Xu)";
                }
                else
                {
                    _feedButtonLabel.text = "Hết Táo";
                }
            }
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
                if (ARPetController.Instance != null)
                {
                    if (ARFoodScanner.IsHardDrinkContainer(response.food_item))
                    {
                        ShowBannerMessage($"AI thấy {foodName} ({pct}%)! Vuốt lên về phía Pip để chọi thử xem!");
                    }
                    else
                    {
                        ShowBannerMessage($"AI thấy {foodName} ({pct}%)! Vuốt lên về phía Pip để ném cho ăn!");
                    }
                }
                else
                {
                    ShowBannerMessage($"AI thấy {foodName} ({pct}%)! Đặt Pip lên bàn trước rồi vuốt ném nhé!");
                }
            }
            else
            {
                string msg = !string.IsNullOrWhiteSpace(response.message)
                    ? response.message
                    : "AI chưa thấy đồ ăn — hãy đưa lại gần hơn hoặc bấm Cho Ăn.";
                ShowBannerMessage(msg);
            }
        }

        private void HandlePendingThrowResolved(VisionResponseDto response, bool hit)
        {
            if (response == null) return;
            string foodName = !string.IsNullOrWhiteSpace(response.food_label_vi)
                ? response.food_label_vi
                : response.food_item;

            if (hit)
            {
                string normalizedItem = FeedAppleVFX.NormalizeFoodItem(response.food_item);
                if (normalizedItem == "bottle")
                {
                    ShowBannerMessage($"Chọi trúng {foodName}! Pip ngã ngửa luôn rồi (-5 Vui)!");
                }
                else if (normalizedItem == "cup")
                {
                    ShowBannerMessage($"Chọi trúng {foodName}! Pip bị choáng quay cuồng (-5 Vui)!");
                }
                else
                {
                    ShowBannerMessage($"Pip đã ăn {foodName}! +{response.hunger_restore} No, +{response.mood_bonus} Vui, +{response.coin_bonus} Xu!");
                }
            }
            else
            {
                ShowBannerMessage($"Ném hụt {foodName} rồi! Vuốt hướng lên về phía Pip để ném lại nhé!");
            }
        }

        private void HandlePetPlaced(GameObject spawnedPet)
        {
            if (spawnedPet != null)
            {
                ResolveReferences();
                SubscribeEvents();
                RefreshPortalUi();
                ShowBannerMessage("Quay sang phải để gặp Pip, hoặc đi xuyên Cổng AR vào rừng!");
                petStats?.SyncPetIdleExpression();
            }
            else
            {
                UnsubscribePetEvents();
                HandleLocomotionChanged(LocomotionMode.None);
                RefreshPortalUi();
                ShowBannerMessage("Quét mặt bàn/sàn thật và chạm để đặt lại Cổng AR & Pip.");
            }
        }

        private void HandleResetPlaceClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            foodScanner?.CancelPendingFood(silent: true);
            placementController?.ResetPlacement();
        }

        private void HandleMuteClicked()
        {
            PetAudioManager audio = PetAudioManager.EnsureInstance();
            audio.ToggleMute();
            RefreshMuteLabel(audio.IsMuted);
        }

        private void RefreshMuteLabel(bool isMuted)
        {
            if (_muteLabel != null)
            {
                _muteLabel.text = isMuted ? "Loa: Tắt" : "Loa: Bật";
            }
        }

        private void HandleFeedClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            ARPetController pet = ARPetController.Instance;
            if (pet == null)
            {
                PetAudioManager.Instance?.PlayWarn();
                ShowBannerMessage("Hãy quét mặt bàn và chạm đặt Pip trước khi cho ăn nhé!");
                return;
            }

            if (pet.IsBusy)
            {
                PetAudioManager.Instance?.PlayWarn();
                ShowBannerMessage("Pip đang ăn hoặc phản hồi, đợi một chút nhé!");
                return;
            }

            if (!pet.FeedApple(out bool boughtWithCoin, out string failReason))
            {
                PetAudioManager.Instance?.PlayWarn();
                if (!string.IsNullOrEmpty(failReason))
                {
                    ShowBannerMessage(failReason);
                }
                return;
            }

            ShowBannerMessage(boughtWithCoin
                ? $"Đã mua 1 Táo (-{PetStats.AppleBuyPrice} Xu) cho Pip (+15 No, +5 Vui)..."
                : "Đang ném 1 Táo trong kho cho Pip (+15 No, +5 Vui)...");
        }

        private void HandleScanFoodClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            if (foodScanner == null)
            {
                PetAudioManager.Instance?.PlayWarn();
                ShowBannerMessage("Chưa gắn ARFoodScanner trong Scene.");
                return;
            }

            foodScanner.TriggerScan();
            UpdateScanButtonState(foodScanner.IsScanning);
        }

        private void HandleMiniGameClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            foodScanner?.CancelPendingFood(silent: true);

            if (portalController != null && portalController.IsInsidePortal)
            {
                portalController.ExitPortalImmediate();
            }

            if (OnMiniGameRequested != null)
            {
                OnMiniGameRequested.Invoke();
                return;
            }

            ShowBannerMessage("Menu Mini-Game chưa được gắn trong Scene.");
        }

        private void HandlePortalToggleClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            if (portalController == null)
            {
                portalController = ARPortalController.EnsureInstance();
                SubscribeEvents();
            }
            portalController.TogglePortal();
            RefreshPortalUi();
        }

        private void HandlePortalScaleClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            portalController?.CycleScaleMode();
            RefreshPortalUi();
        }

        private void HandlePortalTravelClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            portalController?.ToggleQuickEnterExit();
            RefreshPortalUi();
        }

        private void HandlePortalStateChanged(bool _) => RefreshPortalUi();
        private void HandlePortalScaleModeChanged(PortalScaleMode _) => RefreshPortalUi();

        private void RefreshPortalUi()
        {
            bool isOpen = portalController != null && portalController.IsPortalOpen;
            bool isInside = portalController != null && portalController.IsInsidePortal;
            PortalScaleMode mode = portalController != null ? portalController.ScaleMode : PortalScaleMode.FloorWalkIn;

            if (portalBarRoot != null && portalBarRoot.activeSelf != isOpen)
            {
                portalBarRoot.SetActive(isOpen);
            }
            if (_portalToggleLabel != null)
            {
                _portalToggleLabel.text = isOpen ? "Đóng Cổng" : "Cổng AR";
            }
            if (_portalScaleLabel != null)
            {
                _portalScaleLabel.text = mode == PortalScaleMode.FloorWalkIn ? "Cỡ: Sàn 1:1" : "Cỡ: Bàn Mini";
            }
            if (_portalTravelLabel != null)
            {
                _portalTravelLabel.text = isInside ? "Ra Ngoài" : "Vào Rừng";
            }
        }

        private void HandleLocomotionClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            ARPetController pet = ARPetController.Instance;
            if (pet == null)
            {
                PetAudioManager.Instance?.PlayWarn();
                ShowBannerMessage("Hãy quét mặt bàn và chạm đặt Pip trước khi di chuyển nhé!");
                return;
            }
            SubscribePetEvents();
            pet.CycleLocomotion();
        }

        private void HandleLocomotionChanged(LocomotionMode mode)
        {
            if (_locomotionLabel == null) return;
            _locomotionLabel.text = mode switch
            {
                LocomotionMode.Walk => "Đang Đi → Chạy",
                LocomotionMode.Run => "Đang Chạy → Dừng",
                _ => "Đi / Chạy"
            };
        }

        private void HandleThrowRandomClicked()
        {
            PetAudioManager.EnsureInstance().PlayUiClick();
            ResolveReferences();
            ARPetController pet = ARPetController.Instance;
            if (pet == null)
            {
                PetAudioManager.Instance?.PlayWarn();
                ShowBannerMessage("Hãy quét mặt bàn và chạm đặt Pip trước khi ném vật nhé!");
                return;
            }

            SubscribePetEvents();
            if (!pet.ThrowInteractiveItem(_slot2Item, out string failReason))
            {
                if (!string.IsNullOrEmpty(failReason))
                {
                    ShowBannerMessage(failReason);
                }
                return;
            }

            _slot2Item = PickNextRandomItem(_slot2Item);
            RefreshThrowSlotVisuals();
        }

        private static string PickNextRandomItem(string previousItem)
        {
            var candidates = new System.Collections.Generic.List<string>(RandomThrowPool.Length);
            for (int i = 0; i < RandomThrowPool.Length; i++)
            {
                if (RandomThrowPool[i] != previousItem)
                {
                    candidates.Add(RandomThrowPool[i]);
                }
            }

            return candidates.Count > 0
                ? candidates[UnityEngine.Random.Range(0, candidates.Count)]
                : RandomThrowPool[UnityEngine.Random.Range(0, RandomThrowPool.Length)];
        }

        private void RefreshThrowSlotVisuals()
        {
            ApplySlotStyle(_slot2Label, _slot2Image, throwSlot2Icon, _slot2Item);
        }

        private static void ApplySlotStyle(Text label, Image bg, Image icon, string itemKind)
        {
            if (icon != null)
            {
                icon.sprite = ProceduralUISprites.GetThrowItemIcon(itemKind);
                icon.preserveAspect = true;
                icon.color = Color.white;
            }
            switch (itemKind)
            {
                case "waterball":
                    if (label != null) label.text = "Bóng Nước";
                    if (bg != null) bg.color = new Color(0.18f, 0.58f, 0.88f, 1f);
                    break;
                case "leaf":
                    if (label != null) label.text = "Lá Khô";
                    if (bg != null) bg.color = new Color(0.82f, 0.46f, 0.16f, 1f);
                    break;
                default:
                    if (label != null) label.text = "Đá Nhỏ";
                    if (bg != null) bg.color = new Color(0.42f, 0.46f, 0.54f, 1f);
                    break;
            }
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
                scanButtonLabel.text = isScanning ? "Đang quét..." : "Quét AI";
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
