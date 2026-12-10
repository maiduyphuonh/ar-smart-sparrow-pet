using System;
using System.Collections.Generic;
using ARSmartPet.AR;
using ARSmartPet.Core;
using ARSmartPet.Pet;
using ARSmartPet.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARSmartPet.MiniGame
{
    /// <summary>
    /// Nhận thao tác chạm giữ / thả trên riêng vùng bay PlayArea (không bị xung đột khi bấm nút Tạm dừng trên Header).
    /// </summary>
    public class SkyGlideTouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHolding { get; private set; }
        public event Action OnPressStarted;

        public void ResetHold()
        {
            IsHolding = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            IsHolding = true;
            OnPressStarted?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            IsHolding = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            IsHolding = false;
        }
    }

    /// <summary>
    /// Mini-Game 2D "Chim Bay Lượn Hứng Sao & Trái Cây" (Sky Glide):
    /// Chạm giữ để Pip vỗ cánh bay lên, thả tay để lượn xuống mượt mà trên bầu trời hoàng hôn;
    /// hứng Ngôi Sao, Táo, Dâu Tây, Táo Vàng để tích Combo & thưởng về AR; né Mây Sấm Sét & Gai (3 Tim mạng, 35 giây).
    /// Giữ tên class QuickPeckMiniGameUI để tương thích 100% GUID/Scene/Firebase (bestPeckScore).
    /// </summary>
    public class QuickPeckMiniGameUI : MonoBehaviour
    {
        private enum SkyItemKind
        {
            Star,
            RedApple,
            Strawberry,
            GoldenApple,
            StormCloud,
            ThornOrb
        }

        private class SkyEntity
        {
            public RectTransform Rect;
            public SkyItemKind Kind;
            public Vector2 HalfSize;
            public float BaseY;
            public float BobAmp;
            public float BobFreq;
            public float Phase;
            public float SpeedMul;
            public float SpinSpeed;
            public bool IsHazard => Kind == SkyItemKind.StormCloud || Kind == SkyItemKind.ThornOrb;
        }

        private class TwinkleStar
        {
            public Image Img;
            public float Phase;
            public float Speed;
            public float BaseAlpha;
        }

        private class TrailSpark
        {
            public RectTransform Rect;
            public Image Img;
            public float Age;
            public float Life;
        }

        private class FloatingPopup
        {
            public RectTransform Rect;
            public Text Label;
            public float Age;
        }

        public event Action<int, int, int, bool> OnSessionClosedToAr;
        public event Action OnBackToMenuRequested;

        [Header("Tham chiếu Hệ thống")]
        [SerializeField] private PetStats petStats;
        [SerializeField] private GameObject sparrowPrefab;

        [Header("UI Panel & Header")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text timerText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text comboText;
        [SerializeField] private Text rewardText;
        [SerializeField] private Text phaseBannerText;
        [SerializeField] private Image timerBarFill;
        [SerializeField] private Image[] heartIcons = new Image[3];
        [SerializeField] private Button closeHeaderButton;

        [Header("Khu vực Bay Lượn & Chim 3D")]
        [SerializeField] private RectTransform playAreaRect;
        [SerializeField] private RectTransform peckBirdRect;

        [Header("Bảng Tạm dừng (Pause)")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button pauseResumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseMenuButton;
        [SerializeField] private Button pauseExitArButton;

        [Header("Bảng Tổng kết")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultSummaryText;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button backToMenuButton;
        [SerializeField] private Button backToArButton;

        [Header("Tham số Gameplay Sky Glide")]
        [SerializeField] private float roundDurationSeconds = 35f;
        [SerializeField] private int maxHearts = 3;
        [SerializeField] private int maxMoodPerRound = 25;
        [SerializeField] private float baseScrollSpeed = 420f;
        [SerializeField] private float frenzyScrollSpeed = 590f;
        [SerializeField] private float liftAcceleration = 2650f;
        [SerializeField] private float glideGravity = -1750f;
        [SerializeField] private float maxVerticalSpeed = 680f;

        private readonly List<SkyEntity> _entities = new List<SkyEntity>();
        private readonly List<RectTransform> _farHills = new List<RectTransform>();
        private readonly List<RectTransform> _nearHills = new List<RectTransform>();
        private readonly List<RectTransform> _clouds = new List<RectTransform>();
        private readonly List<TwinkleStar> _bgStars = new List<TwinkleStar>();
        private readonly List<TrailSpark> _trailSparks = new List<TrailSpark>();
        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();

        private SkyGlideTouchPad _touchPad;
        private RectTransform _backdropRoot;
        private RectTransform _sunRect;

        private GameObject _studioRoot;
        private Camera _studioCamera;
        private RenderTexture _studioRT;
        private PetAnimationStateMachine _studioAnim;
        private FaceShapekeyController _studioFace;
        private RawImage _birdRawImage;

        private float _timeRemaining;
        private float _spawnTimer;
        private float _trailTimer;
        private float _birdY;
        private float _birdVelY;
        private float _invulnRemaining;
        private float _restoreFlyAt;
        private float _comboPunchScale = 1f;
        private float _shakeRemaining;
        private Vector2 _playAreaBasePos;
        private bool _hasPlayAreaBasePos;

        private int _hearts;
        private int _score;
        private int _combo;
        private int _maxCombo;
        private int _earnedApples;
        private int _earnedCoins;
        private int _earnedMood;
        private bool _isPlaying;
        private bool _isPaused;
        private bool _rewardsCommitted;
        private bool _lostAllHearts;
        private bool _wasHolding;
        private Font _runtimeOsFont;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        private void Awake()
        {
            if (petStats == null) petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>(FindObjectsInactive.Include);
            ApplyDynamicVietnameseFont();
            BindButtons();
            EnsureTouchPad();

            if (resultPanel != null) resultPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void OnDisable()
        {
            _isPlaying = false;
            _isPaused = false;
            if (_touchPad != null) _touchPad.ResetHold();
            ClearDynamicEntities();
            SetStudioActive(false);
        }

        private void OnDestroy()
        {
            if (_studioRoot != null) Destroy(_studioRoot);
            if (_studioRT != null)
            {
                _studioRT.Release();
                Destroy(_studioRT);
            }
        }

        private void Update()
        {
            if (panelRoot == null || !panelRoot.activeSelf) return;

            float dt = Time.deltaTime;
            UpdateTwinklingStars(dt);
            UpdateTrailSparks(dt);
            UpdatePopups(dt);
            UpdateJuiceEffects(dt);

            if (!_isPlaying || _isPaused) return;

            _timeRemaining -= dt;
            if (_timeRemaining <= 0f)
            {
                _timeRemaining = 0f;
                UpdateHudLabels();
                FinishRound(lostHearts: false);
                return;
            }

            bool frenzy = _timeRemaining <= 10f;
            float scrollSpeed = frenzy
                ? frenzyScrollSpeed
                : Mathf.Lerp(baseScrollSpeed, frenzyScrollSpeed * 0.88f, 1f - (_timeRemaining / Mathf.Max(1f, roundDurationSeconds)));

            UpdateBackdropParallax(scrollSpeed, dt);
            UpdateBirdFlight(dt);
            UpdateSpawnLogic(frenzy, dt);
            UpdateEntitiesAndCollisions(scrollSpeed, dt);

            if (phaseBannerText != null)
            {
                phaseBannerText.text = frenzy
                    ? "10 GIÂY CUỐI: MƯA SAO BĂNG! LƯỢN HỐT SAO!"
                    : "Chạm giữ để bay lên, thả tay lượn xuống — né Mây Sét & Gai!";
                phaseBannerText.color = frenzy
                    ? new Color(1f, 0.90f, 0.30f, 1f)
                    : new Color(1f, 0.95f, 0.88f, 0.92f);
            }

            UpdateHudLabels();
        }

        public void OpenAndStart(GameObject overrideSparrowPrefab = null)
        {
            if (overrideSparrowPrefab != null && sparrowPrefab == null)
            {
                sparrowPrefab = overrideSparrowPrefab;
            }
            if (petStats == null) petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>(FindObjectsInactive.Include);

            if (panelRoot != null) panelRoot.SetActive(true);
            EnsureTouchPad();
            EnsureSunsetBackdrop();
            EnsureSkyStudio();
            SetStudioActive(true);
            StartNewRound();
        }

        public void HidePanel()
        {
            _isPlaying = false;
            _isPaused = false;
            if (_touchPad != null) _touchPad.ResetHold();
            ClearDynamicEntities();
            SetStudioActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void StartNewRound()
        {
            ClearDynamicEntities();

            _timeRemaining = roundDurationSeconds;
            _hearts = Mathf.Max(1, maxHearts);
            _score = 0;
            _combo = 0;
            _maxCombo = 0;
            _earnedApples = 0;
            _earnedCoins = 0;
            _earnedMood = 0;
            _isPlaying = true;
            _isPaused = false;
            _rewardsCommitted = false;
            _lostAllHearts = false;
            _invulnRemaining = 0f;
            _spawnTimer = 0.55f;
            _trailTimer = 0f;
            _birdY = 40f;
            _birdVelY = 120f;
            _wasHolding = false;

            if (_touchPad != null) _touchPad.ResetHold();
            if (resultPanel != null) resultPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);

            if (peckBirdRect != null)
            {
                float birdX = playAreaRect != null ? -playAreaRect.rect.width * 0.28f : -270f;
                peckBirdRect.anchoredPosition = new Vector2(birdX, _birdY);
                peckBirdRect.localRotation = Quaternion.identity;
                peckBirdRect.SetAsLastSibling();
            }

            if (_birdRawImage != null) _birdRawImage.color = Color.white;
            PlayStudioAnim("Fly", "Eyes_Excited", loopAsIdle: true);

            // Sinh ngay 1 dải sao chào sân để người chơi thấy hấp dẫn tức thì
            SpawnStarArc(frenzy: false);
            UpdateHeartIcons();
            UpdateHudLabels();
        }

        private void EnsureTouchPad()
        {
            if (playAreaRect == null) return;

            Image bg = playAreaRect.GetComponent<Image>();
            if (bg == null)
            {
                bg = playAreaRect.gameObject.AddComponent<Image>();
                bg.color = new Color(1f, 1f, 1f, 0f);
            }
            bg.raycastTarget = true;

            _touchPad = playAreaRect.GetComponent<SkyGlideTouchPad>();
            if (_touchPad == null)
            {
                _touchPad = playAreaRect.gameObject.AddComponent<SkyGlideTouchPad>();
            }
            _touchPad.OnPressStarted -= HandleFlapBoost;
            _touchPad.OnPressStarted += HandleFlapBoost;
        }

        private void HandleFlapBoost()
        {
            if (!_isPlaying || _isPaused) return;
            // Cú vỗ cánh nhẹ tức thì khi vừa chạm màn hình để điều khiển nhạy & đã tay
            _birdVelY = Mathf.Max(_birdVelY + 260f, 320f);
            PetAudioManager.Instance?.PlayWingFlap();
        }

        private void UpdateBirdFlight(float dt)
        {
            if (playAreaRect == null || peckBirdRect == null) return;

            bool holding = (_touchPad != null && _touchPad.IsHolding) || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.UpArrow);
            if (holding && !_wasHolding)
            {
                // Bắt phím Space trong Editor
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow))
                {
                    HandleFlapBoost();
                }
            }
            _wasHolding = holding;

            float accel = holding ? liftAcceleration : glideGravity;
            _birdVelY = Mathf.Clamp(_birdVelY + accel * dt, -maxVerticalSpeed, maxVerticalSpeed);
            _birdY += _birdVelY * dt;

            float halfH = playAreaRect.rect.height * 0.5f;
            float minY = -halfH + 115f;
            float maxY = halfH - 95f;
            if (_birdY < minY)
            {
                _birdY = minY;
                if (_birdVelY < 0f) _birdVelY = 0f;
            }
            else if (_birdY > maxY)
            {
                _birdY = maxY;
                if (_birdVelY > 0f) _birdVelY = 0f;
            }

            float birdX = -playAreaRect.rect.width * 0.28f;
            peckBirdRect.anchoredPosition = new Vector2(birdX, _birdY);

            // Nghiêng mũi chim mượt theo hướng bay lên / lượn xuống
            float targetAngle = Mathf.Clamp(_birdVelY * 0.040f, -24f, 26f);
            Quaternion targetRot = Quaternion.Euler(0f, 0f, targetAngle);
            peckBirdRect.localRotation = Quaternion.Lerp(peckBirdRect.localRotation, targetRot, Mathf.Clamp01(dt * 12f));

            // Khôi phục động tác vỗ cánh Fly sau khi diễn Hit ngắn
            if (_restoreFlyAt > 0f && Time.time >= _restoreFlyAt)
            {
                _restoreFlyAt = 0f;
                PlayStudioAnim("Fly", "Eyes_Excited", loopAsIdle: true);
            }

            // Nhấp nháy khi đang bất tử sau khi chạm mây sét
            if (_invulnRemaining > 0f)
            {
                _invulnRemaining -= dt;
                if (_birdRawImage != null)
                {
                    bool flash = Mathf.FloorToInt(Time.time * 16f) % 2 == 0;
                    _birdRawImage.color = flash ? new Color(1f, 0.55f, 0.55f, 0.55f) : Color.white;
                }
            }
            else if (_birdRawImage != null && _birdRawImage.color != Color.white)
            {
                _birdRawImage.color = Color.white;
            }

            // Vệt hạt sao lấp lánh bay ra từ sau cánh chim
            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = holding ? 0.048f : 0.085f;
                SpawnTrailSpark(new Vector2(birdX - 48f, _birdY - 8f + UnityEngine.Random.Range(-16f, 16f)), holding);
            }
        }

        private void UpdateSpawnLogic(bool frenzy, float dt)
        {
            _spawnTimer -= dt;
            if (_spawnTimer > 0f) return;

            if (frenzy)
            {
                // 10 giây cuối: dải Mưa Sao Băng hình sóng sin + ít mây sét hơn
                float r = UnityEngine.Random.value;
                if (r < 0.62f)
                {
                    SpawnStarArc(frenzy: true);
                    _spawnTimer = 1.05f;
                }
                else if (r < 0.85f)
                {
                    SpawnSingleItem(UnityEngine.Random.value < 0.45f ? SkyItemKind.GoldenApple : SkyItemKind.Strawberry);
                    _spawnTimer = 0.52f;
                }
                else
                {
                    SpawnHazardPair(frenzy: true);
                    _spawnTimer = 0.72f;
                }
            }
            else
            {
                float r = UnityEngine.Random.value;
                if (r < 0.34f)
                {
                    SpawnStarArc(frenzy: false);
                    _spawnTimer = 1.25f;
                }
                else if (r < 0.64f)
                {
                    SkyItemKind fruit = UnityEngine.Random.value < 0.52f ? SkyItemKind.RedApple : SkyItemKind.Strawberry;
                    if (UnityEngine.Random.value < 0.16f) fruit = SkyItemKind.GoldenApple;
                    SpawnSingleItem(fruit);
                    _spawnTimer = 0.74f;
                }
                else
                {
                    SpawnHazardPair(frenzy: false);
                    _spawnTimer = 0.96f;
                }
            }
        }

        private void SpawnStarArc(bool frenzy)
        {
            if (playAreaRect == null) return;
            float halfW = playAreaRect.rect.width * 0.5f;
            float halfH = playAreaRect.rect.height * 0.5f;
            int count = frenzy ? 5 : 3;
            float centerY = UnityEngine.Random.Range(-halfH + 220f, halfH - 220f);
            float amp = UnityEngine.Random.Range(55f, 115f) * (UnityEngine.Random.value < 0.5f ? 1f : -1f);

            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? i / (float)(count - 1) : 0.5f;
                float x = halfW + 100f + i * 110f;
                float y = Mathf.Clamp(centerY + Mathf.Sin(t * Mathf.PI) * amp, -halfH + 140f, halfH - 120f);
                SkyItemKind kind = (frenzy && i == count / 2) ? SkyItemKind.GoldenApple : SkyItemKind.Star;
                CreateSkyEntity(kind, new Vector2(x, y), speedMul: 1f);
            }
        }

        private void SpawnSingleItem(SkyItemKind kind)
        {
            if (playAreaRect == null) return;
            float halfW = playAreaRect.rect.width * 0.5f;
            float halfH = playAreaRect.rect.height * 0.5f;
            float y = UnityEngine.Random.Range(-halfH + 160f, halfH - 140f);
            CreateSkyEntity(kind, new Vector2(halfW + 110f, y), speedMul: UnityEngine.Random.Range(0.95f, 1.12f));
        }

        private void SpawnHazardPair(bool frenzy)
        {
            if (playAreaRect == null) return;
            float halfW = playAreaRect.rect.width * 0.5f;
            float halfH = playAreaRect.rect.height * 0.5f;
            float hazardY = UnityEngine.Random.Range(-halfH + 170f, halfH - 160f);
            SkyItemKind hazKind = UnityEngine.Random.value < 0.62f ? SkyItemKind.StormCloud : SkyItemKind.ThornOrb;
            CreateSkyEntity(hazKind, new Vector2(halfW + 120f, hazardY), speedMul: frenzy ? 1.08f : 1.0f);

            // Đặt 1 phần thưởng ở khoảng hở đối diện để khuyến khích người chơi lượn né đẹp mắt
            float safeY = hazardY > 0f
                ? UnityEngine.Random.Range(-halfH + 165f, hazardY - 220f)
                : UnityEngine.Random.Range(hazardY + 220f, halfH - 145f);
            safeY = Mathf.Clamp(safeY, -halfH + 150f, halfH - 135f);
            SkyItemKind bonus = UnityEngine.Random.value < 0.55f ? SkyItemKind.Star : SkyItemKind.RedApple;
            CreateSkyEntity(bonus, new Vector2(halfW + 155f, safeY), speedMul: 1f);
        }

        private void CreateSkyEntity(SkyItemKind kind, Vector2 startPos, float speedMul)
        {
            if (playAreaRect == null) return;

            GameObject go = new GameObject($"Sky_{kind}", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = startPos;

            Image img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.color = Color.white;

            Vector2 size;
            Vector2 halfHit;
            float bobAmp = 14f;
            float spin = 0f;

            switch (kind)
            {
                case SkyItemKind.Star:
                    img.sprite = ProceduralUISprites.Star;
                    size = new Vector2(82f, 82f);
                    halfHit = new Vector2(34f, 34f);
                    spin = 36f;
                    break;
                case SkyItemKind.RedApple:
                    img.sprite = ProceduralUISprites.Apple;
                    size = new Vector2(84f, 84f);
                    halfHit = new Vector2(34f, 34f);
                    break;
                case SkyItemKind.Strawberry:
                    img.sprite = ProceduralUISprites.Strawberry;
                    size = new Vector2(84f, 84f);
                    halfHit = new Vector2(34f, 34f);
                    break;
                case SkyItemKind.GoldenApple:
                    img.sprite = ProceduralUISprites.GoldenApple;
                    size = new Vector2(96f, 96f);
                    halfHit = new Vector2(38f, 38f);
                    bobAmp = 20f;
                    break;
                case SkyItemKind.StormCloud:
                    img.sprite = ProceduralUISprites.StormCloud;
                    size = new Vector2(138f, 138f);
                    halfHit = new Vector2(44f, 40f); // Hitbox gọn hơn hình ảnh để công bằng khi lượn sát
                    bobAmp = 24f;
                    break;
                default:
                    img.sprite = ProceduralUISprites.Thorn;
                    size = new Vector2(96f, 96f);
                    halfHit = new Vector2(34f, 34f);
                    bobAmp = 18f;
                    spin = -95f;
                    break;
            }

            rt.sizeDelta = size;
            if (peckBirdRect != null) peckBirdRect.SetAsLastSibling();

            _entities.Add(new SkyEntity
            {
                Rect = rt,
                Kind = kind,
                HalfSize = halfHit,
                BaseY = startPos.y,
                BobAmp = bobAmp,
                BobFreq = UnityEngine.Random.Range(2.2f, 3.6f),
                Phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                SpeedMul = speedMul,
                SpinSpeed = spin
            });
        }

        private void UpdateEntitiesAndCollisions(float scrollSpeed, float dt)
        {
            if (playAreaRect == null || peckBirdRect == null) return;

            float despawnX = -playAreaRect.rect.width * 0.5f - 160f;
            Vector2 birdPos = peckBirdRect.anchoredPosition;
            Vector2 birdHalf = new Vector2(54f, 48f);

            for (int i = _entities.Count - 1; i >= 0; i--)
            {
                SkyEntity e = _entities[i];
                if (e.Rect == null)
                {
                    _entities.RemoveAt(i);
                    continue;
                }

                Vector2 pos = e.Rect.anchoredPosition;
                pos.x -= scrollSpeed * e.SpeedMul * dt;
                pos.y = e.BaseY + Mathf.Sin(Time.time * e.BobFreq + e.Phase) * e.BobAmp;
                e.Rect.anchoredPosition = pos;

                if (Mathf.Abs(e.SpinSpeed) > 0.1f)
                {
                    e.Rect.Rotate(0f, 0f, e.SpinSpeed * dt);
                }

                if (pos.x < despawnX)
                {
                    Destroy(e.Rect.gameObject);
                    _entities.RemoveAt(i);
                    continue;
                }

                bool overlapX = Mathf.Abs(pos.x - birdPos.x) < (birdHalf.x + e.HalfSize.x);
                bool overlapY = Mathf.Abs(pos.y - birdPos.y) < (birdHalf.y + e.HalfSize.y);
                if (!overlapX || !overlapY) continue;

                if (e.IsHazard)
                {
                    if (_invulnRemaining <= 0f)
                    {
                        Destroy(e.Rect.gameObject);
                        _entities.RemoveAt(i);
                        HandleHazardHit(pos, e.Kind);
                        if (!_isPlaying) return;
                    }
                }
                else
                {
                    SkyItemKind k = e.Kind;
                    Destroy(e.Rect.gameObject);
                    _entities.RemoveAt(i);
                    HandleCollectible(pos, k);
                }
            }
        }

        private void HandleCollectible(Vector2 pos, SkyItemKind kind)
        {
            _combo += kind == SkyItemKind.GoldenApple ? 2 : 1;
            if (_combo > _maxCombo) _maxCombo = _combo;
            if (_combo >= 2) _comboPunchScale = 1.38f;
            int mult = _combo >= 6 ? 3 : (_combo >= 3 ? 2 : 1);

            PlayStudioAnim("Fly", "Eyes_Happy", loopAsIdle: true);

            switch (kind)
            {
                case SkyItemKind.Star:
                {
                    int pts = 10 * mult;
                    _score += pts;
                    _earnedCoins += 1;
                    _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 1);
                    PetAudioManager.Instance?.PlayPickup(false);
                    SpawnPopup(pos, $"+{pts} (+1 Xu)", new Color(1f, 0.92f, 0.34f, 1f));
                    break;
                }
                case SkyItemKind.RedApple:
                case SkyItemKind.Strawberry:
                {
                    int pts = 15 * mult;
                    _score += pts;
                    _earnedApples += 1;
                    _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 2);
                    PetAudioManager.Instance?.PlayPickup(true);
                    string label = kind == SkyItemKind.Strawberry ? $"+1 Táo! (+{pts})" : $"+1 Táo (+{pts})";
                    SpawnPopup(pos, label, new Color(1f, 0.58f, 0.72f, 1f));
                    break;
                }
                case SkyItemKind.GoldenApple:
                {
                    int pts = 30 * mult;
                    _score += pts;
                    _earnedApples += 2;
                    _earnedCoins += 3;
                    _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 4);
                    PetAudioManager.Instance?.PlaySuccessChime();
                    SpawnPopup(pos, $"+2 Táo +3 Xu!", new Color(1f, 0.88f, 0.22f, 1f));
                    break;
                }
            }
        }

        private void HandleHazardHit(Vector2 pos, SkyItemKind kind)
        {
            _hearts = Mathf.Max(0, _hearts - 1);
            _combo = 0;
            _invulnRemaining = 1.25f;
            _shakeRemaining = 0.28f;

            PlayStudioAnim("Hit", "Eyes_Cry", loopAsIdle: false);
            _restoreFlyAt = Time.time + 0.46f;
            PetAudioManager.Instance?.PlayHit();
            SpawnPopup(pos, kind == SkyItemKind.StormCloud ? "Trúng Sét! -1 Tim" : "Trúng Gai! -1 Tim", new Color(1f, 0.42f, 0.42f, 1f));
            UpdateHeartIcons();

            if (_hearts <= 0)
            {
                _lostAllHearts = true;
                UpdateHudLabels();
                FinishRound(lostHearts: true);
            }
        }

        private void FinishRound(bool lostHearts)
        {
            _isPlaying = false;
            _isPaused = false;
            if (_touchPad != null) _touchPad.ResetHold();
            CommitRewardsOnce();

            PlayStudioAnim(lostHearts ? "Hit" : "Spin", lostHearts ? "Eyes_Sad" : "Eyes_Happy", loopAsIdle: true);
            if (lostHearts) PetAudioManager.Instance?.PlayKnockout();
            else PetAudioManager.Instance?.PlaySuccessChime();

            if (resultPanel != null) resultPanel.SetActive(true);
            if (resultSummaryText != null)
            {
                int best = petStats != null ? petStats.BestPeckScore : _score;
                string header = lostHearts ? "Hết Tim mất rồi!" : "Chuyến bay tuyệt vời!";
                resultSummaryText.text =
                    $"{header}\n" +
                    $"Điểm: {_score}  (Kỷ lục: {best})  |  Max Combo x{_maxCombo}\n" +
                    $"Mang về: +{_earnedApples} Táo  |  +{_earnedCoins} Xu  |  +{_earnedMood} Vui vẻ";
            }
        }

        private void CommitRewardsOnce()
        {
            if (_rewardsCommitted) return;
            _rewardsCommitted = true;

            if (petStats == null) petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>(FindObjectsInactive.Include);
            petStats?.ApplyPeckGameReward(_earnedApples, _earnedCoins, _earnedMood, _score, _maxCombo, logEvent: true);
        }

        private void EnsureSunsetBackdrop()
        {
            if (playAreaRect == null || _backdropRoot != null) return;

            GameObject root = new GameObject("SunsetBackdrop", typeof(RectTransform));
            root.transform.SetParent(playAreaRect, false);
            root.transform.SetAsFirstSibling();
            _backdropRoot = root.GetComponent<RectTransform>();
            _backdropRoot.anchorMin = Vector2.zero;
            _backdropRoot.anchorMax = Vector2.one;
            _backdropRoot.offsetMin = Vector2.zero;
            _backdropRoot.offsetMax = Vector2.zero;

            float w = Mathf.Max(1040f, playAreaRect.rect.width);
            float h = Mathf.Max(1300f, playAreaRect.rect.height);

            // 1. Mặt trời hoàng hôn dịu sáng phía chân trời phải
            GameObject sunObj = new GameObject("SunsetSun", typeof(RectTransform));
            sunObj.transform.SetParent(_backdropRoot, false);
            _sunRect = sunObj.GetComponent<RectTransform>();
            _sunRect.anchorMin = new Vector2(0.5f, 0.5f);
            _sunRect.anchorMax = new Vector2(0.5f, 0.5f);
            _sunRect.anchoredPosition = new Vector2(w * 0.22f, h * 0.22f);
            _sunRect.sizeDelta = new Vector2(360f, 360f);
            Image sunImg = sunObj.AddComponent<Image>();
            sunImg.sprite = ProceduralUISprites.SunGlow;
            sunImg.color = new Color(1f, 0.86f, 0.56f, 0.78f);
            sunImg.raycastTarget = false;

            // 2. 14 ngôi sao nhỏ lấp lánh tầng trời tím phía trên
            _bgStars.Clear();
            for (int i = 0; i < 14; i++)
            {
                GameObject sObj = new GameObject($"Twinkle_{i}", typeof(RectTransform));
                sObj.transform.SetParent(_backdropRoot, false);
                RectTransform srt = sObj.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.5f, 0.5f);
                srt.anchorMax = new Vector2(0.5f, 0.5f);
                float sx = UnityEngine.Random.Range(-w * 0.46f, w * 0.46f);
                float sy = UnityEngine.Random.Range(h * 0.04f, h * 0.45f);
                float sz = UnityEngine.Random.Range(14f, 28f);
                srt.anchoredPosition = new Vector2(sx, sy);
                srt.sizeDelta = new Vector2(sz, sz);

                Image simg = sObj.AddComponent<Image>();
                simg.sprite = ProceduralUISprites.SparkleDot;
                simg.raycastTarget = false;
                float baseAlpha = UnityEngine.Random.Range(0.45f, 0.92f);
                simg.color = new Color(1f, 0.96f, 0.82f, baseAlpha);
                _bgStars.Add(new TwinkleStar
                {
                    Img = simg,
                    Phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                    Speed = UnityEngine.Random.Range(1.8f, 4.2f),
                    BaseAlpha = baseAlpha
                });
            }

            // 3. 2 lớp đồi tím-cam hoàng hôn trôi parallax dưới đáy
            _farHills.Clear();
            _nearHills.Clear();
            float tileW = 1120f;
            for (int i = 0; i < 2; i++)
            {
                GameObject farObj = new GameObject($"SunsetHillFar_{i}", typeof(RectTransform));
                farObj.transform.SetParent(_backdropRoot, false);
                RectTransform frt = farObj.GetComponent<RectTransform>();
                frt.anchorMin = new Vector2(0.5f, 0f);
                frt.anchorMax = new Vector2(0.5f, 0f);
                frt.pivot = new Vector2(0.5f, 0f);
                frt.sizeDelta = new Vector2(tileW, 290f);
                frt.anchoredPosition = new Vector2(i * tileW - tileW * 0.5f, 24f);
                Image fi = farObj.AddComponent<Image>();
                fi.sprite = ProceduralUISprites.SunsetHillFar;
                fi.color = new Color(1f, 1f, 1f, 0.82f);
                fi.raycastTarget = false;
                _farHills.Add(frt);

                GameObject nearObj = new GameObject($"SunsetHillNear_{i}", typeof(RectTransform));
                nearObj.transform.SetParent(_backdropRoot, false);
                RectTransform nrt = nearObj.GetComponent<RectTransform>();
                nrt.anchorMin = new Vector2(0.5f, 0f);
                nrt.anchorMax = new Vector2(0.5f, 0f);
                nrt.pivot = new Vector2(0.5f, 0f);
                nrt.sizeDelta = new Vector2(tileW, 195f);
                nrt.anchoredPosition = new Vector2(i * tileW - tileW * 0.5f, 0f);
                Image ni = nearObj.AddComponent<Image>();
                ni.sprite = ProceduralUISprites.SunsetHillNear;
                ni.color = new Color(1f, 1f, 1f, 0.94f);
                ni.raycastTarget = false;
                _nearHills.Add(nrt);
            }

            // 4. 4 cụm mây hoàng hôn hồng cam bồng bềnh
            _clouds.Clear();
            for (int i = 0; i < 4; i++)
            {
                GameObject cObj = new GameObject($"SunsetCloud_{i}", typeof(RectTransform));
                cObj.transform.SetParent(_backdropRoot, false);
                RectTransform crt = cObj.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0.5f, 0.5f);
                crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.sizeDelta = new Vector2(UnityEngine.Random.Range(180f, 270f), UnityEngine.Random.Range(95f, 140f));
                crt.anchoredPosition = new Vector2(UnityEngine.Random.Range(-w * 0.45f, w * 0.45f), UnityEngine.Random.Range(-h * 0.12f, h * 0.36f));
                Image ci = cObj.AddComponent<Image>();
                ci.sprite = ProceduralUISprites.FluffyCloud;
                ci.color = new Color(1f, 0.82f, 0.78f, 0.56f);
                ci.raycastTarget = false;
                _clouds.Add(crt);
            }
        }

        private void UpdateBackdropParallax(float scrollSpeed, float dt)
        {
            float tileW = 1120f;
            for (int i = 0; i < _farHills.Count; i++)
            {
                if (_farHills[i] == null) continue;
                Vector2 p = _farHills[i].anchoredPosition;
                p.x -= scrollSpeed * 0.14f * dt;
                if (p.x <= -tileW) p.x += tileW * 2f;
                _farHills[i].anchoredPosition = p;
            }
            for (int i = 0; i < _nearHills.Count; i++)
            {
                if (_nearHills[i] == null) continue;
                Vector2 p = _nearHills[i].anchoredPosition;
                p.x -= scrollSpeed * 0.32f * dt;
                if (p.x <= -tileW) p.x += tileW * 2f;
                _nearHills[i].anchoredPosition = p;
            }

            float halfW = playAreaRect != null ? playAreaRect.rect.width * 0.5f : 520f;
            for (int i = 0; i < _clouds.Count; i++)
            {
                if (_clouds[i] == null) continue;
                Vector2 p = _clouds[i].anchoredPosition;
                p.x -= scrollSpeed * (0.20f + (i % 2) * 0.08f) * dt;
                if (p.x < -halfW - 180f)
                {
                    p.x = halfW + 180f;
                    p.y = UnityEngine.Random.Range(-120f, 380f);
                }
                _clouds[i].anchoredPosition = p;
            }
        }

        private void UpdateTwinklingStars(float dt)
        {
            for (int i = 0; i < _bgStars.Count; i++)
            {
                TwinkleStar s = _bgStars[i];
                if (s.Img == null) continue;
                float a = s.BaseAlpha * (0.55f + 0.45f * Mathf.Sin(Time.time * s.Speed + s.Phase));
                Color c = s.Img.color;
                c.a = a;
                s.Img.color = c;
            }
        }

        private void SpawnTrailSpark(Vector2 pos, bool boosted)
        {
            if (playAreaRect == null) return;
            GameObject go = new GameObject("TrailSpark", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);
            if (_backdropRoot != null) go.transform.SetSiblingIndex(_backdropRoot.GetSiblingIndex() + 1);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            float sz = boosted ? UnityEngine.Random.Range(24f, 36f) : UnityEngine.Random.Range(14f, 22f);
            rt.sizeDelta = new Vector2(sz, sz);

            Image img = go.AddComponent<Image>();
            img.sprite = ProceduralUISprites.SparkleDot;
            img.color = boosted ? new Color(1f, 0.92f, 0.40f, 0.92f) : new Color(1f, 0.86f, 0.72f, 0.65f);
            img.raycastTarget = false;

            _trailSparks.Add(new TrailSpark { Rect = rt, Img = img, Age = 0f, Life = boosted ? 0.42f : 0.32f });
        }

        private void UpdateTrailSparks(float dt)
        {
            for (int i = _trailSparks.Count - 1; i >= 0; i--)
            {
                TrailSpark sp = _trailSparks[i];
                sp.Age += dt;
                if (sp.Rect == null || sp.Age >= sp.Life)
                {
                    if (sp.Rect != null) Destroy(sp.Rect.gameObject);
                    _trailSparks.RemoveAt(i);
                    continue;
                }

                float t = sp.Age / sp.Life;
                sp.Rect.anchoredPosition += new Vector2(-210f * dt, -18f * dt);
                sp.Rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, t);
                Color c = sp.Img.color;
                c.a = Mathf.Lerp(0.9f, 0f, t);
                sp.Img.color = c;
            }
        }

        private void SpawnPopup(Vector2 localPos, string text, Color color)
        {
            if (playAreaRect == null) return;

            GameObject go = new GameObject("SkyPopup", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(300f, 56f);
            rt.anchoredPosition = localPos + new Vector2(0f, 38f);

            Text lbl = go.AddComponent<Text>();
            lbl.text = text;
            lbl.font = _runtimeOsFont != null ? _runtimeOsFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lbl.fontSize = 30;
            lbl.fontStyle = FontStyle.Bold;
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = color;
            lbl.raycastTarget = false;

            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2f, -2f);

            _popups.Add(new FloatingPopup { Rect = rt, Label = lbl, Age = 0f });
        }

        private void UpdatePopups(float dt)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = _popups[i];
                p.Age += dt;
                if (p.Rect == null || p.Age >= 0.72f)
                {
                    if (p.Rect != null) Destroy(p.Rect.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }

                p.Rect.anchoredPosition += new Vector2(0f, 95f * dt);
                Color c = p.Label.color;
                c.a = Mathf.Clamp01(1f - p.Age / 0.72f);
                p.Label.color = c;
            }
        }

        private void UpdateJuiceEffects(float dt)
        {
            if (comboText != null && _comboPunchScale > 1.001f)
            {
                _comboPunchScale = Mathf.Lerp(_comboPunchScale, 1f, Mathf.Clamp01(dt * 12f));
                comboText.rectTransform.localScale = Vector3.one * _comboPunchScale;
            }

            if (playAreaRect != null)
            {
                if (!_hasPlayAreaBasePos)
                {
                    _playAreaBasePos = playAreaRect.anchoredPosition;
                    _hasPlayAreaBasePos = true;
                }

                if (_shakeRemaining > 0f)
                {
                    _shakeRemaining -= dt;
                    float amp = 14f * Mathf.Clamp01(_shakeRemaining / 0.28f);
                    playAreaRect.anchoredPosition = _playAreaBasePos + UnityEngine.Random.insideUnitCircle * amp;
                }
                else
                {
                    playAreaRect.anchoredPosition = _playAreaBasePos;
                }
            }
        }

        private void ClearDynamicEntities()
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i].Rect != null) Destroy(_entities[i].Rect.gameObject);
            }
            _entities.Clear();

            for (int i = 0; i < _trailSparks.Count; i++)
            {
                if (_trailSparks[i].Rect != null) Destroy(_trailSparks[i].Rect.gameObject);
            }
            _trailSparks.Clear();

            for (int i = 0; i < _popups.Count; i++)
            {
                if (_popups[i].Rect != null) Destroy(_popups[i].Rect.gameObject);
            }
            _popups.Clear();
        }

        private void UpdateHeartIcons()
        {
            if (heartIcons == null) return;
            for (int i = 0; i < heartIcons.Length; i++)
            {
                if (heartIcons[i] == null) continue;
                heartIcons[i].sprite = ProceduralUISprites.Heart;
                heartIcons[i].preserveAspect = true;
                heartIcons[i].color = i < _hearts
                    ? Color.white
                    : new Color(0.26f, 0.22f, 0.34f, 0.42f);
            }
        }

        private void UpdateHudLabels()
        {
            if (timerText != null) timerText.text = $"Bay: {Mathf.CeilToInt(_timeRemaining)}s";
            if (scoreText != null) scoreText.text = $"Điểm: {_score}";
            if (comboText != null)
            {
                comboText.text = _combo >= 2 ? $"Combo x{_combo}!" : $"Tim: {_hearts}/{maxHearts}";
                comboText.color = _combo >= 6
                    ? new Color(1f, 0.46f, 0.26f, 1f)
                    : (_combo >= 3 ? new Color(1f, 0.86f, 0.26f, 1f) : new Color(1f, 0.72f, 0.82f, 1f));
            }
            if (rewardText != null) rewardText.text = $"+{_earnedApples} Táo | +{_earnedCoins} Xu";

            if (timerBarFill != null)
            {
                float ratio = Mathf.Clamp01(_timeRemaining / Mathf.Max(1f, roundDurationSeconds));
                timerBarFill.fillAmount = ratio;
                timerBarFill.color = _timeRemaining <= 10f
                    ? new Color(1f, 0.42f, 0.30f, 1f)
                    : Color.Lerp(new Color(1f, 0.80f, 0.28f, 1f), new Color(0.32f, 0.90f, 0.62f, 1f), ratio);
            }
        }

        private void EnsureSkyStudio()
        {
            if (_studioRoot == null)
            {
                _studioRoot = new GameObject("SparrowSkyGlideStudio");
                _studioRoot.transform.position = new Vector3(0f, -650f, 0f);

                _studioRT = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32);
                _studioRT.Create();

                GameObject camObj = new GameObject("SkyStudioCam");
                camObj.transform.SetParent(_studioRoot.transform, false);
                camObj.transform.localPosition = new Vector3(0f, 0.30f, 1.55f);
                camObj.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);

                _studioCamera = camObj.AddComponent<Camera>();
                _studioCamera.clearFlags = CameraClearFlags.SolidColor;
                _studioCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _studioCamera.orthographic = false;
                _studioCamera.fieldOfView = 30f;
                _studioCamera.nearClipPlane = 0.1f;
                _studioCamera.farClipPlane = 6f;
                _studioCamera.targetTexture = _studioRT;

                if (sparrowPrefab != null)
                {
                    GameObject lightObj = new GameObject("SkyStudioLight");
                    lightObj.transform.SetParent(_studioRoot.transform, false);
                    lightObj.transform.localPosition = new Vector3(-0.6f, 0.9f, 1.5f);
                    Light studioLight = lightObj.AddComponent<Light>();
                    studioLight.type = LightType.Point;
                    studioLight.range = 8f;
                    studioLight.intensity = 2.8f;
                    studioLight.color = new Color(1f, 0.94f, 0.84f, 1f);

                    GameObject bird = Instantiate(sparrowPrefab, _studioRoot.transform, false);
                    bird.name = "SkySparrowModel";
                    bird.transform.localPosition = new Vector3(0f, -0.14f, 0f);
                    // Xoay -100 độ (đồng bộ với Runner) để chim quay mặt sang PHẢI màn hình
                    bird.transform.localRotation = Quaternion.Euler(0f, -100f, 0f);
                    bird.transform.localScale = Vector3.one * 0.80f;

                    var arCtrl = bird.GetComponent<ARPetController>();
                    if (arCtrl != null) Destroy(arCtrl);
                    foreach (var col in bird.GetComponentsInChildren<Collider>()) Destroy(col);

                    _studioAnim = bird.GetComponent<PetAnimationStateMachine>() ?? bird.AddComponent<PetAnimationStateMachine>();
                    _studioFace = bird.GetComponent<FaceShapekeyController>() ?? bird.AddComponent<FaceShapekeyController>();
                }
            }

            if (peckBirdRect != null && _studioRT != null)
            {
                _birdRawImage = peckBirdRect.GetComponent<RawImage>() ?? peckBirdRect.gameObject.AddComponent<RawImage>();
                _birdRawImage.texture = _studioRT;
                _birdRawImage.color = Color.white;
                _birdRawImage.raycastTarget = false;
            }
        }

        private void SetStudioActive(bool active)
        {
            if (_studioRoot != null) _studioRoot.SetActive(active);
            if (_studioCamera != null) _studioCamera.enabled = active;
        }

        private void PlayStudioAnim(string animName, string eyeName, bool loopAsIdle = false)
        {
            if (_studioAnim != null)
            {
                _studioAnim.Play(animName, holdSeconds: loopAsIdle ? 10f : 0.45f, loopAsIdle: loopAsIdle);
            }
            if (_studioFace != null && !string.IsNullOrEmpty(eyeName)) _studioFace.SetShape(eyeName);
        }

        private void TogglePause()
        {
            if (!_isPlaying) return;
            PetAudioManager.Instance?.PlayUiClick();
            _isPaused = !_isPaused;
            if (_isPaused && _touchPad != null) _touchPad.ResetHold();
            if (pausePanel != null) pausePanel.SetActive(_isPaused);
        }

        private void BindButtons()
        {
            if (closeHeaderButton != null)
            {
                closeHeaderButton.onClick.RemoveAllListeners();
                closeHeaderButton.onClick.AddListener(TogglePause);
            }
            if (pauseResumeButton != null)
            {
                pauseResumeButton.onClick.RemoveAllListeners();
                pauseResumeButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    _isPaused = false;
                    if (pausePanel != null) pausePanel.SetActive(false);
                });
            }
            if (pauseRestartButton != null)
            {
                pauseRestartButton.onClick.RemoveAllListeners();
                pauseRestartButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    StartNewRound();
                });
            }
            if (pauseMenuButton != null)
            {
                pauseMenuButton.onClick.RemoveAllListeners();
                pauseMenuButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    if (!_rewardsCommitted && (_score > 0 || _earnedApples > 0 || _earnedCoins > 0)) CommitRewardsOnce();
                    HidePanel();
                    OnBackToMenuRequested?.Invoke();
                });
            }
            if (pauseExitArButton != null)
            {
                pauseExitArButton.onClick.RemoveAllListeners();
                pauseExitArButton.onClick.AddListener(CloseToAr);
            }
            if (playAgainButton != null)
            {
                playAgainButton.onClick.RemoveAllListeners();
                playAgainButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    StartNewRound();
                });
            }
            if (backToMenuButton != null)
            {
                backToMenuButton.onClick.RemoveAllListeners();
                backToMenuButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    if (!_rewardsCommitted && (_score > 0 || _earnedApples > 0 || _earnedCoins > 0)) CommitRewardsOnce();
                    HidePanel();
                    OnBackToMenuRequested?.Invoke();
                });
            }
            if (backToArButton != null)
            {
                backToArButton.onClick.RemoveAllListeners();
                backToArButton.onClick.AddListener(CloseToAr);
            }
        }

        private void CloseToAr()
        {
            PetAudioManager.Instance?.PlayUiClick();
            if (!_rewardsCommitted && (_isPlaying || _score > 0 || _earnedApples > 0 || _earnedCoins > 0))
            {
                CommitRewardsOnce();
            }

            int apples = _earnedApples;
            int coins = _earnedCoins;
            int mood = _earnedMood;
            bool hadProgress = _score > 0 || apples > 0 || coins > 0;
            bool crashed = _lostAllHearts && !hadProgress;

            HidePanel();
            OnSessionClosedToAr?.Invoke(apples, coins, mood, crashed);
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
                if (allTexts[i] != null) allTexts[i].font = _runtimeOsFont;
            }
        }
    }
}
