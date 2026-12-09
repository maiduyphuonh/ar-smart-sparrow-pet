using System;
using System.Collections.Generic;
using ARSmartPet.AR;
using ARSmartPet.Pet;
using ARSmartPet.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARSmartPet.MiniGame
{
    /// <summary>
    /// Mini-Game 2D Hứng Trái Cây 30 giây chạy trên Overlay Canvas ngay trong SampleScene.unity.
    /// Không đổi Scene để giữ nguyên ARSession và vị trí chú chim sẻ trên mặt bàn.
    /// </summary>
    public class CatchFruitOverlayUI : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private struct FruitSpec
        {
            public string Label;
            public Color BodyColor;
            public Color LeafColor;
            public float Radius;
        }

        private class FallingFruit
        {
            public RectTransform Rect;
            public float Speed;
            public float HalfSize;
        }

        private static readonly FruitSpec[] FruitCatalog =
        {
            new FruitSpec { Label = "Táo", BodyColor = new Color(0.94f, 0.24f, 0.26f, 1f), LeafColor = new Color(0.26f, 0.80f, 0.34f, 1f), Radius = 44f },
            new FruitSpec { Label = "Chuối", BodyColor = new Color(0.98f, 0.82f, 0.16f, 1f), LeafColor = new Color(0.55f, 0.38f, 0.14f, 1f), Radius = 44f },
            new FruitSpec { Label = "Cam", BodyColor = new Color(0.99f, 0.54f, 0.12f, 1f), LeafColor = new Color(0.24f, 0.76f, 0.28f, 1f), Radius = 44f },
            new FruitSpec { Label = "Dâu", BodyColor = new Color(0.96f, 0.30f, 0.52f, 1f), LeafColor = new Color(0.24f, 0.78f, 0.34f, 1f), Radius = 40f }
        };

        [Header("Tham chiếu Hệ thống (Tự tìm nếu bỏ trống)")]
        [SerializeField] private HUDController hudController;
        [SerializeField] private PetStats petStats;
        [SerializeField] private ARPlacementController placementController;

        [Header("UI Overlay & Khu vực chơi")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private RectTransform safeAreaRoot;
        [SerializeField] private RectTransform playAreaRect;
        [SerializeField] private RectTransform basketRect;
        [SerializeField] private Text timerText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text rewardText;
        [SerializeField] private Button closeHeaderButton;

        [Header("Bảng Tổng kết cuối ván")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultSummaryText;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button backToArButton;

        [Header("Tham số Gameplay")]
        [SerializeField] private float roundDurationSeconds = 30f;
        [SerializeField] private float spawnIntervalSeconds = 0.62f;
        [SerializeField] private float minFallSpeed = 460f;
        [SerializeField] private float maxFallSpeed = 760f;
        [SerializeField] private int coinPerFruit = 2;
        [SerializeField] private int moodPerFruit = 2;
        [SerializeField] private int maxMoodPerRound = 25;

        private readonly List<FallingFruit> _activeFruits = new List<FallingFruit>();
        private float _timeRemaining;
        private float _spawnTimer;
        private int _caughtCount;
        private int _earnedCoins;
        private int _earnedMood;
        private bool _isPlaying;
        private bool _rewardsCommitted;
        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private Font _runtimeOsFont;
        private bool _subscribedToHud;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        private void Awake()
        {
            ResolveReferences();
            ApplyDynamicVietnameseFont();
            BindButtons();

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            ResolveReferences();
            SubscribeHud();
        }

        private void OnDisable()
        {
            UnsubscribeHud();
            ClearActiveFruits();
            _isPlaying = false;
        }

        private void Update()
        {
            if (!_subscribedToHud)
            {
                ResolveReferences();
                SubscribeHud();
            }

            if (panelRoot == null || !panelRoot.activeSelf) return;

            ApplySafeArea(force: false);

            if (!_isPlaying) return;

            _timeRemaining -= Time.deltaTime;
            if (_timeRemaining <= 0f)
            {
                _timeRemaining = 0f;
                UpdateHudLabels();
                FinishRound();
                return;
            }

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = spawnIntervalSeconds;
                SpawnFruit();
            }

            UpdateFallingFruits();
            UpdateHudLabels();
        }

        public void OpenAndStart()
        {
            ResolveReferences();

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }

            ApplySafeArea(force: true);
            hudController?.SetHudVisible(false);
            placementController?.DisablePlacement();

            StartNewRound();
        }

        public void CloseOverlay()
        {
            if (!_rewardsCommitted && _caughtCount > 0)
            {
                CommitRewardsOnce();
            }

            bool hadProgress = _caughtCount > 0;
            int totalCaught = _caughtCount;
            int totalCoins = _earnedCoins;

            _isPlaying = false;
            ClearActiveFruits();

            if (resultPanel != null) resultPanel.SetActive(false);
            if (panelRoot != null) panelRoot.SetActive(false);

            hudController?.SetHudVisible(true);
            placementController?.EnablePlacement();

            if (hadProgress)
            {
                ARPetController pet = ARPetController.Instance;
                if (pet != null)
                {
                    pet.LookAtCamera();
                    pet.PlayAnim("Jump", 2.2f);
                    pet.SetEye("Eyes_Happy");
                    pet.BurstHearts(10);
                    pet.Speak($"Chíp chíp! Hứng được {totalCaught} quả (+{totalCoins} Xu)!", 3.2f);
                }

                hudController?.ShowBannerMessage($"Mini-Game xong: hứng {totalCaught} quả (+{totalCoins} Xu, +{ _earnedMood } Vui vẻ)!");
            }
            else
            {
                hudController?.ShowBannerMessage("Đã quay lại chế độ AR cùng chú chim Pip.");
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            MoveBasketToScreenPosition(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            MoveBasketToScreenPosition(eventData);
        }

        private void StartNewRound()
        {
            ClearActiveFruits();

            _timeRemaining = Mathf.Max(5f, roundDurationSeconds);
            _spawnTimer = 0.2f;
            _caughtCount = 0;
            _earnedCoins = 0;
            _earnedMood = 0;
            _rewardsCommitted = false;
            _isPlaying = true;

            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }

            if (basketRect != null)
            {
                Vector2 pos = basketRect.anchoredPosition;
                pos.x = 0f;
                basketRect.anchoredPosition = pos;
            }

            UpdateHudLabels();
        }

        private void FinishRound()
        {
            _isPlaying = false;
            ClearActiveFruits();
            CommitRewardsOnce();

            if (resultPanel != null)
            {
                resultPanel.SetActive(true);
            }

            if (resultSummaryText != null)
            {
                resultSummaryText.text = _caughtCount > 0
                    ? $"Hoàn thành!\nHứng được {_caughtCount} trái cây\n+{_earnedCoins} Xu   |   +{_earnedMood} Vui vẻ"
                    : "Hết giờ!\nChưa hứng được quả nào.\nThử lại nhé!";
            }
        }

        private void CommitRewardsOnce()
        {
            if (_rewardsCommitted) return;
            _rewardsCommitted = true;

            if (_earnedCoins <= 0 && _earnedMood <= 0) return;

            ResolveReferences();
            petStats?.ApplyMiniGameReward(_earnedCoins, _earnedMood, logEvent: true);
        }

        private void SpawnFruit()
        {
            if (playAreaRect == null) return;

            float areaWidth = playAreaRect.rect.width;
            float areaHeight = playAreaRect.rect.height;
            if (areaWidth <= 10f || areaHeight <= 10f) return;

            FruitSpec spec = FruitCatalog[UnityEngine.Random.Range(0, FruitCatalog.Length)];

            GameObject go = new GameObject($"Fruit_{spec.Label}", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);

            RectTransform rect = go.GetComponent<RectTransform>();
            float size = spec.Radius * 2f;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);

            float halfRangeX = Mathf.Max(40f, areaWidth * 0.5f - spec.Radius - 24f);
            float spawnX = UnityEngine.Random.Range(-halfRangeX, halfRangeX);
            float spawnY = areaHeight * 0.5f + spec.Radius;
            rect.anchoredPosition = new Vector2(spawnX, spawnY);

            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.color = spec.BodyColor;
            bg.raycastTarget = false;

            // Cuống/lá nhỏ phía trên
            GameObject leafObj = new GameObject("Leaf", typeof(RectTransform));
            leafObj.transform.SetParent(go.transform, false);
            RectTransform leafRect = leafObj.GetComponent<RectTransform>();
            leafRect.anchorMin = new Vector2(0.5f, 1f);
            leafRect.anchorMax = new Vector2(0.5f, 1f);
            leafRect.pivot = new Vector2(0.5f, 0f);
            leafRect.anchoredPosition = new Vector2(0f, -6f);
            leafRect.sizeDelta = new Vector2(26f, 14f);
            UnityEngine.UI.Image leafImg = leafObj.AddComponent<UnityEngine.UI.Image>();
            leafImg.color = spec.LeafColor;
            leafImg.raycastTarget = false;

            // Nhãn ngắn bằng chữ sạch (không dùng emoji Unicode để tránh lỗi ô vuông trên iOS)
            GameObject lblObj = new GameObject("Label", typeof(RectTransform));
            lblObj.transform.SetParent(go.transform, false);
            RectTransform lblRect = lblObj.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;

            Text lbl = lblObj.AddComponent<Text>();
            lbl.text = spec.Label;
            lbl.font = _runtimeOsFont != null ? _runtimeOsFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lbl.fontSize = 24;
            lbl.fontStyle = FontStyle.Bold;
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = spec.Label == "Chuối" ? new Color(0.22f, 0.16f, 0.04f, 1f) : Color.white;
            lbl.raycastTarget = false;

            _activeFruits.Add(new FallingFruit
            {
                Rect = rect,
                Speed = UnityEngine.Random.Range(minFallSpeed, maxFallSpeed),
                HalfSize = spec.Radius
            });
        }

        private void UpdateFallingFruits()
        {
            if (playAreaRect == null) return;

            float bottomLimit = -playAreaRect.rect.height * 0.5f - 80f;
            Vector2 basketPos = basketRect != null ? basketRect.anchoredPosition : Vector2.zero;
            Vector2 basketHalf = basketRect != null ? basketRect.rect.size * 0.5f : new Vector2(110f, 36f);

            for (int i = _activeFruits.Count - 1; i >= 0; i--)
            {
                FallingFruit fruit = _activeFruits[i];
                if (fruit.Rect == null)
                {
                    _activeFruits.RemoveAt(i);
                    continue;
                }

                Vector2 pos = fruit.Rect.anchoredPosition;
                pos.y -= fruit.Speed * Time.deltaTime;
                fruit.Rect.anchoredPosition = pos;

                bool hitBasket = basketRect != null &&
                    Mathf.Abs(pos.x - basketPos.x) <= (basketHalf.x + fruit.HalfSize * 0.65f) &&
                    Mathf.Abs(pos.y - basketPos.y) <= (basketHalf.y + fruit.HalfSize * 0.65f);

                if (hitBasket)
                {
                    OnFruitCaught();
                    Destroy(fruit.Rect.gameObject);
                    _activeFruits.RemoveAt(i);
                    continue;
                }

                if (pos.y < bottomLimit)
                {
                    Destroy(fruit.Rect.gameObject);
                    _activeFruits.RemoveAt(i);
                }
            }
        }

        private void OnFruitCaught()
        {
            _caughtCount++;
            _earnedCoins += Mathf.Max(0, coinPerFruit);
            _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + Mathf.Max(0, moodPerFruit));
        }

        private void MoveBasketToScreenPosition(PointerEventData eventData)
        {
            if (!_isPlaying || playAreaRect == null || basketRect == null) return;

            Camera cam = eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(playAreaRect, eventData.position, cam, out Vector2 localPoint))
            {
                return;
            }

            float halfArea = playAreaRect.rect.width * 0.5f;
            float halfBasket = basketRect.rect.width * 0.5f;
            float clampLimit = Mathf.Max(20f, halfArea - halfBasket - 12f);

            Vector2 pos = basketRect.anchoredPosition;
            pos.x = Mathf.Clamp(localPoint.x, -clampLimit, clampLimit);
            basketRect.anchoredPosition = pos;
        }

        private void UpdateHudLabels()
        {
            if (timerText != null)
            {
                int sec = Mathf.CeilToInt(_timeRemaining);
                timerText.text = $"Thời gian: {sec}s";
            }

            if (scoreText != null)
            {
                scoreText.text = $"Hứng được: {_caughtCount}";
            }

            if (rewardText != null)
            {
                rewardText.text = $"+{_earnedCoins} Xu  |  +{_earnedMood} Vui";
            }
        }

        private void ClearActiveFruits()
        {
            for (int i = 0; i < _activeFruits.Count; i++)
            {
                if (_activeFruits[i].Rect != null)
                {
                    Destroy(_activeFruits[i].Rect.gameObject);
                }
            }
            _activeFruits.Clear();
        }

        private void BindButtons()
        {
            if (closeHeaderButton != null)
            {
                closeHeaderButton.onClick.RemoveListener(CloseOverlay);
                closeHeaderButton.onClick.AddListener(CloseOverlay);
            }
            if (playAgainButton != null)
            {
                playAgainButton.onClick.RemoveListener(StartNewRound);
                playAgainButton.onClick.AddListener(StartNewRound);
            }
            if (backToArButton != null)
            {
                backToArButton.onClick.RemoveListener(CloseOverlay);
                backToArButton.onClick.AddListener(CloseOverlay);
            }
        }

        private void SubscribeHud()
        {
            if (_subscribedToHud || hudController == null) return;
            hudController.OnMiniGameRequested -= OpenAndStart;
            hudController.OnMiniGameRequested += OpenAndStart;
            _subscribedToHud = true;
        }

        private void UnsubscribeHud()
        {
            if (hudController != null)
            {
                hudController.OnMiniGameRequested -= OpenAndStart;
            }
            _subscribedToHud = false;
        }

        private void ResolveReferences()
        {
            if (hudController == null) hudController = HUDController.Instance ?? FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            if (petStats == null) petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>(FindObjectsInactive.Include);
            if (placementController == null) placementController = FindFirstObjectByType<ARPlacementController>(FindObjectsInactive.Include);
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
    }
}
