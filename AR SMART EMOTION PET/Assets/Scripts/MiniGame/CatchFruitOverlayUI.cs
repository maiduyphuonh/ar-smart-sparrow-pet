using System;
using System.Collections;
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
    /// Nhận thao tác chạm/kéo ngang trên vùng sân cỏ Tree Bounce (không xung đột với nút Tạm dừng trên Header).
    /// </summary>
    public class TreeBouncePad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public event Action<Vector2, Camera> OnMovePointer;
        public event Action OnTapLaunch;

        public void OnPointerDown(PointerEventData eventData)
        {
            OnMovePointer?.Invoke(eventData.position, eventData.pressEventCamera);
            OnTapLaunch?.Invoke();
        }

        public void OnDrag(PointerEventData eventData)
        {
            OnMovePointer?.Invoke(eventData.position, eventData.pressEventCamera);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            // Giữ vị trí hiện tại khi nhấc tay
        }
    }

    /// <summary>
    /// Bộ điều phối Khu Vui Chơi Mini-Game 2D + Game 1 "Đá Bóng Hái Táo Trên Tán Cây" (Tree Bounce):
    /// - Kéo Pip trái/phải dưới đáy sân cỏ đỡ & sút bóng nảy lên đập rụng Táo Đỏ, Dâu Tây, Táo Vàng, Sao trên tán cây.
    /// - Giữ nguyên tên class CatchFruitOverlayUI & trường bestRunnerScore để tương thích 100% Scene/Firebase.
    /// </summary>
    public class CatchFruitOverlayUI : MonoBehaviour
    {
        private enum TargetKind
        {
            RedApple,
            Strawberry,
            GoldenApple,
            Star
        }

        private class HangingTarget
        {
            public RectTransform Rect;
            public TargetKind Kind;
            public Vector2 BasePos;
            public Vector2 HalfSize;
            public float Phase;
        }

        private class FallingBonus
        {
            public RectTransform Rect;
            public bool IsApple;
            public float Speed;
        }

        private class BouncePopup
        {
            public RectTransform Rect;
            public Text Label;
            public float Age;
        }

        private class BallTrailDot
        {
            public RectTransform Rect;
            public Image Img;
            public float Age;
            public float Life;
        }

        [Header("Tham chiếu Hệ thống (Tự tìm nếu bỏ trống)")]
        [SerializeField] private HUDController hudController;
        [SerializeField] private PetStats petStats;
        [SerializeField] private ARPlacementController placementController;
        [SerializeField] private GameObject sparrowPrefab;

        [Header("Menu Khu Vui Chơi Cozy Hub & Game 2 (Sky Glide)")]
        [SerializeField] private GameObject menuPanel;
        [SerializeField] private Text menuHintText;
        [SerializeField] private Text menuStatusText;
        [SerializeField] private Button playRunnerButton;
        [SerializeField] private Text runnerInfoText;
        [SerializeField] private Text runnerBestTagText;
        [SerializeField] private Button playQuickPeckButton;
        [SerializeField] private Text quickPeckInfoText;
        [SerializeField] private Text quickPeckBestTagText;
        [SerializeField] private Button menuBackToArButton;
        [SerializeField] private GameObject runnerContentRoot;
        [SerializeField] private QuickPeckMiniGameUI quickPeckUI;

        [Header("UI Overlay & Khu vực chơi (Game 1: Tree Bounce)")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private RectTransform safeAreaRoot;
        [SerializeField] private RectTransform playAreaRect;
        [SerializeField] private RectTransform groundRect;
        [SerializeField] private RectTransform runnerBirdRect;
        [SerializeField] private Text timerText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text rewardText;
        [SerializeField] private Image[] ballHeartIcons = new Image[3];
        [SerializeField] private Button closeHeaderButton;

        [Header("Bảng Tạm dừng (Pause)")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button pauseResumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseMenuButton;
        [SerializeField] private Button pauseExitArButton;

        [Header("Bảng Tổng kết cuối ván")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultSummaryText;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button runnerBackToMenuButton;
        [SerializeField] private Button backToArButton;

        [Header("Tham số Tree Bounce")]
        [SerializeField] private int maxHearts = 3;
        [SerializeField] private float baseBallSpeed = 820f;
        [SerializeField] private float maxBallSpeed = 1220f;
        [SerializeField] private float paddleWidth = 236f;
        [SerializeField] private float paddleHeight = 36f;
        [SerializeField] private float ballRadius = 32f;
        [SerializeField] private int maxMoodPerRound = 25;

        private readonly List<HangingTarget> _targets = new List<HangingTarget>();
        private readonly List<FallingBonus> _drops = new List<FallingBonus>();
        private readonly List<BouncePopup> _popups = new List<BouncePopup>();
        private readonly List<BallTrailDot> _ballTrails = new List<BallTrailDot>();
        private readonly List<RectTransform> _skyClouds = new List<RectTransform>();

        private TreeBouncePad _touchPad;
        private RectTransform _sceneryRoot;
        private RectTransform _paddleRect;
        private RectTransform _ballRect;
        private Text _launchHintText;

        private float _paddleX;
        private float _targetPaddleX;
        private float _paddleY;
        private Vector2 _ballPos;
        private Vector2 _ballVel;
        private float _ballSpeed;
        private float _trailTimer;
        private bool _ballLaunched;

        private float _shakeRemaining;
        private Vector2 _playAreaBasePos;
        private bool _hasPlayAreaBasePos;

        private int _wave = 1;
        private int _hearts = 3;
        private int _combo;
        private int _score;
        private int _bestScore;
        private int _earnedApples;
        private int _earnedCoins;
        private int _earnedMood;
        private bool _isPlaying;
        private bool _isPaused;
        private bool _crashed;
        private bool _rewardsCommitted;
        private bool _subscribedToHud;

        private GameObject _studioRoot;
        private Camera _studioCamera;
        private RenderTexture _studioRT;
        private PetAnimationStateMachine _studioAnim;
        private FaceShapekeyController _studioFace;
        private RawImage _birdRawImage;
        private Image _birdFallbackImage;
        private Coroutine _gameOverDelayRoutine;

        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private Font _runtimeOsFont;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        private void Awake()
        {
            ResolveReferences();
            ApplyDynamicVietnameseFont();
            ApplyRuntimeUiStyling();
            BindButtons();
            EnsureTouchPad();

            if (panelRoot != null) panelRoot.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        private void ApplyRuntimeUiStyling()
        {
            Sprite panelSp = ProceduralUISprites.RoundedPanel;
            Sprite btnSp = ProceduralUISprites.RoundedButton;

            Image[] images = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null) continue;
                string n = img.gameObject.name;

                if (n == "MiniGameMenuPanel") { img.sprite = ProceduralUISprites.MenuGradient; img.color = Color.white; continue; }
                if (n == "PanelRoot" || n == "PlayArea") { img.sprite = ProceduralUISprites.SkyGradient; img.color = Color.white; continue; }
                if (n == "QuickPeckPanel" || n == "PeckPlayArea") { img.sprite = ProceduralUISprites.SunsetGradient; img.color = Color.white; continue; }
                if (n == "RunnerGround") { img.sprite = ProceduralUISprites.GrassStrip; img.color = Color.white; continue; }
                if (n == "TimerBarBg") { img.sprite = ProceduralUISprites.PillBar; img.type = Image.Type.Sliced; continue; }
                if (n == "TimerBarFill")
                {
                    img.sprite = ProceduralUISprites.PillBar;
                    img.type = Image.Type.Filled;
                    img.fillMethod = Image.FillMethod.Horizontal;
                    img.fillOrigin = (int)Image.OriginHorizontal.Left;
                    continue;
                }
                if (n.StartsWith("SkyHeart_") || n.StartsWith("BounceHeart_")) { img.sprite = ProceduralUISprites.Heart; img.preserveAspect = true; continue; }
                if (n == "PauseIcon") { img.sprite = ProceduralUISprites.Pause; img.preserveAspect = true; continue; }
                if (n == "RunnerCardIcon") { img.sprite = ProceduralUISprites.SoccerBall; img.preserveAspect = true; continue; }
                if (n == "PeckCardIcon") { img.sprite = ProceduralUISprites.Star; img.preserveAspect = true; continue; }
                if (n == "MenuHungerIcon") { img.sprite = ProceduralUISprites.HungerFood; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "MenuAppleIcon") { img.sprite = ProceduralUISprites.Apple; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "MenuCoinIcon") { img.sprite = ProceduralUISprites.Coin; img.preserveAspect = true; img.color = Color.white; continue; }
                if (n == "IconCircle") { img.sprite = ProceduralUISprites.Circle; continue; }
                if (n == "MenuStatusPill" || n.StartsWith("TagPill"))
                {
                    img.sprite = ProceduralUISprites.PillBar;
                    img.type = Image.Type.Sliced;
                    continue;
                }

                if (img.GetComponent<Button>() != null)
                {
                    img.sprite = btnSp;
                    img.type = Image.Type.Sliced;
                    if (img.GetComponent<UIButtonPunch>() == null) img.gameObject.AddComponent<UIButtonPunch>();
                }
                else if (n == "MiniGameHeader" || n == "ResultPanel" || n == "PauseCard" || n == "PeckHeader" || n == "PeckResultPanel" || n == "GameCardRunner" || n == "GameCardSkyGlide")
                {
                    img.sprite = panelSp;
                    img.type = Image.Type.Sliced;
                }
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
            StopGameOverCoroutine();
            ClearEntities();
            SetStudioActive(false);
            _isPlaying = false;
        }

        private void OnDestroy()
        {
            if (_studioRoot != null)
            {
                Destroy(_studioRoot);
                _studioRoot = null;
            }
            if (_studioRT != null)
            {
                _studioRT.Release();
                Destroy(_studioRT);
                _studioRT = null;
            }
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
            UpdateBouncePopups(Time.deltaTime);
            UpdateBallTrails(Time.deltaTime);
            UpdatePlayAreaShake(Time.deltaTime);

            if (!_isPlaying || _isPaused) return;

            float dt = Time.deltaTime;
            UpdateSkyClouds(dt);
            UpdateKeyboardControl(dt);
            UpdatePaddleAndBird(dt);
            UpdateTargetSway();
            UpdateBallPhysics(dt);
            UpdateFallingDrops(dt);
            UpdateHudLabels();
        }

        public void OpenAndStart()
        {
            ResolveReferences();

            if (panelRoot != null) panelRoot.SetActive(true);
            ApplySafeArea(force: true);
            hudController?.SetHudVisible(false);
            placementController?.DisablePlacement();
            ARPetController.Instance?.SetAutonomyPaused(true);

            if (menuPanel != null)
            {
                ShowMenu();
            }
            else
            {
                StartRunnerFromMenu();
            }
        }

        private void ShowMenu()
        {
            StopGameOverCoroutine();
            _isPlaying = false;
            ClearEntities();
            SetStudioActive(false);

            if (runnerContentRoot != null) runnerContentRoot.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            _isPaused = false;
            quickPeckUI?.HidePanel();
            if (menuPanel != null) menuPanel.SetActive(true);

            RefreshMenuLabels();
        }

        private void RefreshMenuLabels()
        {
            int hunger = petStats != null ? petStats.Hunger : 80;
            int apples = petStats != null ? petStats.Apples : 2;
            int coins = petStats != null ? petStats.Coin : 10;
            int bestBounce = petStats != null ? petStats.BestRunnerScore : 0;
            int bestSky = petStats != null ? petStats.BestPeckScore : 0;

            if (menuStatusText != null)
            {
                menuStatusText.text = $"Độ no: {hunger}%   |   {apples} Táo   |   {coins} Xu";
            }

            if (menuHintText != null)
            {
                menuHintText.text = "Chọn 1 trò chơi bên dưới để kiếm thêm Táo & Xu cho Pip!";
                menuHintText.color = new Color(0.92f, 0.96f, 1f, 0.92f);
            }

            if (runnerInfoText != null)
            {
                runnerInfoText.text = "Kéo Pip đỡ & sút bóng đập rụng Táo, Dâu trên tán cây";
            }

            if (runnerBestTagText != null)
            {
                runnerBestTagText.text = $"Kỷ lục: {bestBounce}";
            }

            if (quickPeckInfoText != null)
            {
                quickPeckInfoText.text = "Chạm giữ bay lượn hứng Sao, Táo & né Mây Sét";
            }

            if (quickPeckBestTagText != null)
            {
                quickPeckBestTagText.text = $"Kỷ lục: {bestSky}";
            }
        }

        private void StartRunnerFromMenu()
        {
            ResolveReferences();
            if (petStats != null && !petStats.CanPlayMiniGame(out string reason))
            {
                PetAudioManager.Instance?.PlayWarn();
                if (menuHintText != null)
                {
                    menuHintText.text = reason;
                    menuHintText.color = new Color(1f, 0.44f, 0.40f, 1f);
                }
                else
                {
                    hudController?.ShowBannerMessage(reason);
                }
                return;
            }

            if (menuPanel != null) menuPanel.SetActive(false);
            quickPeckUI?.HidePanel();
            if (runnerContentRoot != null) runnerContentRoot.SetActive(true);

            EnsureTouchPad();
            EnsureBounceScenery();
            EnsurePaddleAndBall();
            EnsureRunnerStudio();
            SetStudioActive(true);

            StartNewRound();
        }

        private void StartQuickPeckFromMenu()
        {
            ResolveReferences();
            if (petStats != null && !petStats.CanPlayPeckGame(out string reason))
            {
                PetAudioManager.Instance?.PlayWarn();
                if (menuHintText != null)
                {
                    menuHintText.text = reason;
                    menuHintText.color = new Color(1f, 0.44f, 0.40f, 1f);
                }
                else
                {
                    hudController?.ShowBannerMessage(reason);
                }
                return;
            }

            if (menuPanel != null) menuPanel.SetActive(false);
            if (runnerContentRoot != null) runnerContentRoot.SetActive(false);
            SetStudioActive(false);

            if (quickPeckUI != null)
            {
                quickPeckUI.OpenAndStart(sparrowPrefab);
            }
        }

        private void HandleQuickPeckClosedToAr(int apples, int coins, int mood, bool crashed)
        {
            if (menuPanel != null) menuPanel.SetActive(false);
            if (runnerContentRoot != null) runnerContentRoot.SetActive(false);
            if (panelRoot != null) panelRoot.SetActive(false);

            hudController?.SetHudVisible(true);
            placementController?.EnablePlacement();

            ARPetController pet = ARPetController.Instance;
            if (pet != null)
            {
                pet.SetAutonomyPaused(false);
                pet.ReactToMiniGameReturn(crashed, apples, coins);
            }

            if (apples > 0 || coins > 0)
            {
                hudController?.ShowBannerMessage($"Bay Lượn xong: +{apples} Táo, +{coins} Xu, +{mood} Vui vẻ!");
            }
            else
            {
                hudController?.ShowBannerMessage("Đã quay lại chế độ AR cùng chú chim Pip.");
            }
        }

        public void CloseOverlay()
        {
            StopGameOverCoroutine();

            if (!_rewardsCommitted && (_isPlaying || _crashed || _score > 0 || _earnedApples > 0 || _earnedCoins > 0))
            {
                CommitRewardsOnce();
            }

            int totalApples = _earnedApples;
            int totalCoins = _earnedCoins;
            int totalMood = _earnedMood;
            bool wasCrashed = _crashed;

            _isPlaying = false;
            ClearEntities();
            SetStudioActive(false);
            quickPeckUI?.HidePanel();

            if (menuPanel != null) menuPanel.SetActive(false);
            if (runnerContentRoot != null) runnerContentRoot.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
            if (panelRoot != null) panelRoot.SetActive(false);
            _isPaused = false;

            hudController?.SetHudVisible(true);
            placementController?.EnablePlacement();

            ARPetController pet = ARPetController.Instance;
            if (pet != null)
            {
                pet.SetAutonomyPaused(false);
                if (totalApples > 0 || totalCoins > 0 || wasCrashed)
                {
                    pet.ReactToMiniGameReturn(wasCrashed, totalApples, totalCoins);
                }
            }

            if (totalApples > 0 || totalCoins > 0)
            {
                hudController?.ShowBannerMessage($"Đá Bóng Hái Táo: +{totalApples} Táo, +{totalCoins} Xu, +{totalMood} Vui vẻ!");
            }
            else
            {
                hudController?.ShowBannerMessage("Đã quay lại chế độ AR cùng chú chim Pip.");
            }
        }

        private void StartNewRound()
        {
            StopGameOverCoroutine();
            ClearEntities();

            _wave = 1;
            _hearts = Mathf.Max(1, maxHearts);
            _combo = 0;
            _score = 0;
            _bestScore = petStats != null ? petStats.BestRunnerScore : 0;
            _earnedApples = 0;
            _earnedCoins = 0;
            _earnedMood = 0;
            _ballSpeed = baseBallSpeed;
            _isPlaying = true;
            _isPaused = false;
            _crashed = false;
            _rewardsCommitted = false;

            if (resultPanel != null) resultPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);

            float groundTop = GetGroundTopLocalY();
            _paddleY = groundTop + 56f;
            _paddleX = 0f;
            _targetPaddleX = 0f;

            SpawnFruitWave();
            ResetBallOnPaddle();
            UpdateHeartIcons();
            UpdateHudLabels();

            PlayStudioAnim("Idle_A", "Eyes_Excited", loopAsIdle: true);
        }

        private void ResetBallOnPaddle()
        {
            _ballLaunched = false;
            _ballVel = Vector2.zero;
            _ballPos = new Vector2(_paddleX, _paddleY + paddleHeight * 0.5f + ballRadius + 10f);
            if (_ballRect != null)
            {
                _ballRect.anchoredPosition = _ballPos;
                _ballRect.localRotation = Quaternion.identity;
            }
            if (_launchHintText != null)
            {
                _launchHintText.text = "Chạm sân để sút bóng — kéo trái/phải đỡ bóng hái Táo!";
                _launchHintText.gameObject.SetActive(true);
            }
        }

        private void LaunchBallIfReady()
        {
            if (!_isPlaying || _isPaused || _ballLaunched) return;

            _ballLaunched = true;
            float angleDeg = UnityEngine.Random.Range(-28f, 28f);
            if (Mathf.Abs(angleDeg) < 10f) angleDeg = angleDeg >= 0f ? 16f : -16f;
            float rad = angleDeg * Mathf.Deg2Rad;
            _ballVel = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)).normalized * _ballSpeed;

            PlayStudioAnim("Attack", "Eyes_Excited", loopAsIdle: false);
            PetAudioManager.Instance?.PlayBallKick();
            if (_launchHintText != null) _launchHintText.gameObject.SetActive(false);
        }

        private void EnsureTouchPad()
        {
            if (playAreaRect == null) return;

            _touchPad = playAreaRect.GetComponent<TreeBouncePad>();
            if (_touchPad == null) _touchPad = playAreaRect.gameObject.AddComponent<TreeBouncePad>();

            _touchPad.OnMovePointer -= HandlePointerMove;
            _touchPad.OnMovePointer += HandlePointerMove;
            _touchPad.OnTapLaunch -= LaunchBallIfReady;
            _touchPad.OnTapLaunch += LaunchBallIfReady;
        }

        private void HandlePointerMove(Vector2 screenPos, Camera uiCam)
        {
            if (!_isPlaying || _isPaused || playAreaRect == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(playAreaRect, screenPos, uiCam, out Vector2 localPt))
            {
                float maxX = Mathf.Max(80f, playAreaRect.rect.width * 0.5f - paddleWidth * 0.5f - 14f);
                _targetPaddleX = Mathf.Clamp(localPt.x, -maxX, maxX);
            }
        }

        private void UpdateKeyboardControl(float dt)
        {
            float move = 0f;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) move -= 1f;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) move += 1f;
            if (Mathf.Abs(move) > 0.01f && playAreaRect != null)
            {
                float maxX = Mathf.Max(80f, playAreaRect.rect.width * 0.5f - paddleWidth * 0.5f - 14f);
                _targetPaddleX = Mathf.Clamp(_targetPaddleX + move * 920f * dt, -maxX, maxX);
            }
            if (Input.GetKeyDown(KeyCode.Space))
            {
                LaunchBallIfReady();
            }
        }

        private void UpdatePaddleAndBird(float dt)
        {
            float prevX = _paddleX;
            _paddleX = Mathf.Lerp(_paddleX, _targetPaddleX, Mathf.Clamp01(dt * 24f));
            float velX = (_paddleX - prevX) / Mathf.Max(0.0001f, dt);

            if (_paddleRect != null)
            {
                _paddleRect.anchoredPosition = new Vector2(_paddleX, _paddleY);
            }

            if (runnerBirdRect != null)
            {
                runnerBirdRect.anchoredPosition = new Vector2(_paddleX, _paddleY + 62f);
                float tilt = Mathf.Clamp(-velX * 0.015f, -14f, 14f);
                runnerBirdRect.localRotation = Quaternion.Lerp(
                    runnerBirdRect.localRotation,
                    Quaternion.Euler(0f, 0f, tilt),
                    Mathf.Clamp01(dt * 14f)
                );
            }

            if (!_ballLaunched)
            {
                _ballPos = new Vector2(_paddleX, _paddleY + paddleHeight * 0.5f + ballRadius + 10f);
                if (_ballRect != null) _ballRect.anchoredPosition = _ballPos;
            }
        }

        private void SpawnFruitWave()
        {
            ClearTargetsOnly();
            if (playAreaRect == null) return;

            float areaW = Mathf.Max(920f, playAreaRect.rect.width);
            float halfH = Mathf.Max(520f, playAreaRect.rect.height * 0.5f);

            int cols = 5;
            int rows = 4;
            float spacingX = (areaW - 180f) / (cols - 1);
            float startX = -((cols - 1) * spacingX) * 0.5f;
            float topY = halfH - 138f;
            float spacingY = 104f;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    TargetKind kind;
                    if (r == 0) kind = (c == 2 || (_wave >= 2 && c % 2 == 0)) ? TargetKind.GoldenApple : TargetKind.Star;
                    else if (r == 1) kind = TargetKind.Strawberry;
                    else if (r == 2) kind = TargetKind.RedApple;
                    else kind = (c % 2 == 0) ? TargetKind.RedApple : TargetKind.Star;

                    Vector2 pos = new Vector2(startX + c * spacingX, topY - r * spacingY);
                    CreateHangingTarget(kind, pos);
                }
            }

            if (_ballRect != null) _ballRect.SetAsLastSibling();
            if (_paddleRect != null) _paddleRect.SetAsLastSibling();
            if (runnerBirdRect != null) runnerBirdRect.SetAsLastSibling();
        }

        private void CreateHangingTarget(TargetKind kind, Vector2 basePos)
        {
            GameObject go = new GameObject($"Target_{kind}", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = basePos;

            Image img = go.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = Color.white;

            Vector2 size;
            switch (kind)
            {
                case TargetKind.GoldenApple:
                    img.sprite = ProceduralUISprites.GoldenApple;
                    size = new Vector2(90f, 90f);
                    break;
                case TargetKind.Strawberry:
                    img.sprite = ProceduralUISprites.Strawberry;
                    size = new Vector2(82f, 82f);
                    break;
                case TargetKind.Star:
                    img.sprite = ProceduralUISprites.Star;
                    size = new Vector2(80f, 80f);
                    break;
                default:
                    img.sprite = ProceduralUISprites.Apple;
                    size = new Vector2(82f, 82f);
                    break;
            }

            rt.sizeDelta = size;
            _targets.Add(new HangingTarget
            {
                Rect = rt,
                Kind = kind,
                BasePos = basePos,
                HalfSize = size * 0.44f,
                Phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f)
            });
        }

        private void UpdateTargetSway()
        {
            float t = Time.time;
            for (int i = 0; i < _targets.Count; i++)
            {
                HangingTarget tg = _targets[i];
                if (tg.Rect == null) continue;
                float dy = Mathf.Sin(t * 2.4f + tg.Phase) * 5.5f;
                tg.Rect.anchoredPosition = new Vector2(tg.BasePos.x, tg.BasePos.y + dy);
            }
        }

        private void UpdateBallPhysics(float dt)
        {
            if (!_ballLaunched || playAreaRect == null || _ballRect == null) return;

            _ballPos += _ballVel * dt;

            float halfW = playAreaRect.rect.width * 0.5f;
            float halfH = playAreaRect.rect.height * 0.5f;

            // Đập tường trái / phải
            if (_ballPos.x - ballRadius < -halfW + 10f)
            {
                _ballPos.x = -halfW + 10f + ballRadius;
                _ballVel.x = Mathf.Abs(_ballVel.x);
                PetAudioManager.Instance?.PlayUiClick();
            }
            else if (_ballPos.x + ballRadius > halfW - 10f)
            {
                _ballPos.x = halfW - 10f - ballRadius;
                _ballVel.x = -Mathf.Abs(_ballVel.x);
                PetAudioManager.Instance?.PlayUiClick();
            }

            // Đập trần tán cây phía trên
            if (_ballPos.y + ballRadius > halfH - 12f)
            {
                _ballPos.y = halfH - 12f - ballRadius;
                _ballVel.y = -Mathf.Abs(_ballVel.y);
                PetAudioManager.Instance?.PlayUiClick();
            }

            // Đập vào ván gỗ / Pip phía dưới -> sút bật lên theo góc chạm
            if (_ballVel.y < 0f)
            {
                float padHalfW = paddleWidth * 0.5f + 16f;
                float padTop = _paddleY + paddleHeight * 0.5f + 10f;
                float padBot = _paddleY - paddleHeight * 0.5f - 18f;

                if (_ballPos.x + ballRadius >= _paddleX - padHalfW &&
                    _ballPos.x - ballRadius <= _paddleX + padHalfW &&
                    _ballPos.y - ballRadius <= padTop &&
                    _ballPos.y + ballRadius >= padBot)
                {
                    float offset = Mathf.Clamp((_ballPos.x - _paddleX) / (paddleWidth * 0.5f), -0.88f, 0.88f);
                    Vector2 bounceDir = new Vector2(offset * 0.92f, 1f).normalized;
                    _ballSpeed = Mathf.Min(maxBallSpeed, _ballSpeed + 8f);
                    _ballVel = bounceDir * _ballSpeed;
                    _ballPos.y = padTop + ballRadius + 2f;
                    _combo = 0; // Đập mỗi lượt sút mới tính lại combo chạm nhiều trái liên tiếp

                    PlayStudioAnim("Attack", "Eyes_Excited", loopAsIdle: false);
                    PetAudioManager.Instance?.PlayBallKick();
                }
            }

            // Kiểm tra va chạm với các trái cây treo trên tán
            for (int i = _targets.Count - 1; i >= 0; i--)
            {
                HangingTarget tg = _targets[i];
                if (tg.Rect == null)
                {
                    _targets.RemoveAt(i);
                    continue;
                }

                Vector2 tPos = tg.Rect.anchoredPosition;
                float dx = _ballPos.x - tPos.x;
                float dy = _ballPos.y - tPos.y;
                float sumX = tg.HalfSize.x + ballRadius;
                float sumY = tg.HalfSize.y + ballRadius;

                if (Mathf.Abs(dx) <= sumX && Mathf.Abs(dy) <= sumY)
                {
                    // Phản xạ theo trục ít xuyên sâu hơn
                    float penX = sumX - Mathf.Abs(dx);
                    float penY = sumY - Mathf.Abs(dy);
                    if (penX < penY) _ballVel.x = -_ballVel.x;
                    else _ballVel.y = -_ballVel.y;

                    // Đảm bảo bóng không bị kẹt bay ngang hoàn toàn
                    if (Mathf.Abs(_ballVel.y) < _ballSpeed * 0.28f)
                    {
                        _ballVel.y = (_ballVel.y >= 0f ? 1f : -1f) * _ballSpeed * 0.35f;
                        _ballVel = _ballVel.normalized * _ballSpeed;
                    }

                    TargetKind hitKind = tg.Kind;
                    Destroy(tg.Rect.gameObject);
                    _targets.RemoveAt(i);
                    HandleTargetBroken(tPos, hitKind);
                    break;
                }
            }

            // Rơi xuống dưới đáy sân -> mất 1 Tim bóng
            if (_ballPos.y + ballRadius < -halfH - 20f)
            {
                HandleMissedBall();
                return;
            }

            _ballRect.anchoredPosition = _ballPos;
            _ballRect.Rotate(0f, 0f, -_ballVel.x * 0.35f * dt);

            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = 0.035f;
                SpawnBallTrail(_ballPos);
            }
        }

        private void HandleTargetBroken(Vector2 pos, TargetKind kind)
        {
            _combo++;
            int mult = _combo >= 4 ? 3 : (_combo >= 2 ? 2 : 1);
            _shakeRemaining = 0.12f;

            switch (kind)
            {
                case TargetKind.GoldenApple:
                {
                    int pts = 25 * mult;
                    _score += pts;
                    _earnedApples += 1;
                    _earnedCoins += 2;
                    _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 3);
                    PetAudioManager.Instance?.PlayPickup(true);
                    SpawnPopup(pos, $"+1 Táo Vàng! (+{pts})", new Color(1f, 0.88f, 0.22f, 1f));
                    SpawnFallingDrop(pos, isApple: true);
                    break;
                }
                case TargetKind.Strawberry:
                {
                    int pts = 15 * mult;
                    _score += pts;
                    _earnedApples += 1;
                    _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 2);
                    PetAudioManager.Instance?.PlayPickup(true);
                    SpawnPopup(pos, $"+1 Dâu (+{pts})", new Color(1f, 0.56f, 0.74f, 1f));
                    break;
                }
                case TargetKind.Star:
                {
                    int pts = 12 * mult;
                    _score += pts;
                    _earnedCoins += 1;
                    _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 1);
                    PetAudioManager.Instance?.PlayPickup(false);
                    SpawnPopup(pos, $"+1 Xu (+{pts})", new Color(1f, 0.92f, 0.36f, 1f));
                    if (_combo % 3 == 0) SpawnFallingDrop(pos, isApple: false);
                    break;
                }
                default:
                {
                    int pts = 12 * mult;
                    _score += pts;
                    _earnedApples += 1;
                    _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 1);
                    PetAudioManager.Instance?.PlayPickup(false);
                    SpawnPopup(pos, $"+1 Táo (+{pts})", new Color(1f, 0.62f, 0.48f, 1f));
                    break;
                }
            }

            if (_score > _bestScore) _bestScore = _score;

            // Phá sạch cả tán cây -> mừng đợt mới & mọc trái mới!
            if (_targets.Count == 0)
            {
                _wave++;
                _earnedApples += 2;
                _earnedCoins += 5;
                _earnedMood = Mathf.Min(maxMoodPerRound, _earnedMood + 4);
                _ballSpeed = Mathf.Min(maxBallSpeed, baseBallSpeed + (_wave - 1) * 75f);
                PetAudioManager.Instance?.PlaySuccessChime();
                PlayStudioAnim("Spin", "Eyes_Happy", loopAsIdle: false);
                SpawnPopup(new Vector2(0f, 80f), $"Sạch Tán! Đợt {_wave} (+2 Táo +5 Xu)", new Color(0.45f, 1f, 0.68f, 1f));
                SpawnFruitWave();
                ResetBallOnPaddle();
            }
        }

        private void SpawnFallingDrop(Vector2 pos, bool isApple)
        {
            if (playAreaRect == null) return;
            GameObject go = new GameObject(isApple ? "BonusAppleDrop" : "BonusCoinDrop", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(64f, 64f);

            Image img = go.AddComponent<Image>();
            img.sprite = isApple ? ProceduralUISprites.Apple : ProceduralUISprites.Coin;
            img.preserveAspect = true;
            img.raycastTarget = false;

            _drops.Add(new FallingBonus { Rect = rt, IsApple = isApple, Speed = 340f });
        }

        private void UpdateFallingDrops(float dt)
        {
            if (playAreaRect == null) return;
            float halfH = playAreaRect.rect.height * 0.5f;

            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                FallingBonus d = _drops[i];
                if (d.Rect == null)
                {
                    _drops.RemoveAt(i);
                    continue;
                }

                Vector2 p = d.Rect.anchoredPosition;
                p.y -= d.Speed * dt;
                d.Rect.anchoredPosition = p;

                // Hứng bằng ván / Pip
                if (Mathf.Abs(p.x - _paddleX) <= paddleWidth * 0.55f + 26f &&
                    Mathf.Abs(p.y - _paddleY) <= 72f)
                {
                    if (d.IsApple)
                    {
                        _earnedApples += 1;
                        _score += 20;
                        SpawnPopup(p, "Hứng +1 Táo!", new Color(1f, 0.62f, 0.50f, 1f));
                    }
                    else
                    {
                        _earnedCoins += 2;
                        _score += 15;
                        SpawnPopup(p, "Hứng +2 Xu!", new Color(1f, 0.90f, 0.30f, 1f));
                    }
                    PetAudioManager.Instance?.PlayPickup(true);
                    Destroy(d.Rect.gameObject);
                    _drops.RemoveAt(i);
                    continue;
                }

                if (p.y < -halfH - 40f)
                {
                    Destroy(d.Rect.gameObject);
                    _drops.RemoveAt(i);
                }
            }
        }

        private void HandleMissedBall()
        {
            _hearts = Mathf.Max(0, _hearts - 1);
            _combo = 0;
            _shakeRemaining = 0.28f;
            UpdateHeartIcons();

            if (_hearts <= 0)
            {
                _isPlaying = false;
                _crashed = true;
                PlayStudioAnim("Hit", "Eyes_Cry", loopAsIdle: false);
                PetAudioManager.Instance?.PlayKnockout();
                CommitRewardsOnce();
                StopGameOverCoroutine();
                _gameOverDelayRoutine = StartCoroutine(ShowResultDelayed());
            }
            else
            {
                PlayStudioAnim("Fear", "Eyes_Sad", loopAsIdle: false);
                PetAudioManager.Instance?.PlayHit();
                SpawnPopup(new Vector2(_paddleX, _paddleY + 110f), "Hụt bóng! -1 Tim", new Color(1f, 0.42f, 0.42f, 1f));
                ResetBallOnPaddle();
            }
        }

        private IEnumerator ShowResultDelayed()
        {
            yield return new WaitForSeconds(0.42f);
            if (resultPanel != null) resultPanel.SetActive(true);
            if (resultSummaryText != null)
            {
                resultSummaryText.text =
                    $"Hết bóng ở Đợt {_wave}!\n" +
                    $"Điểm: {_score}  (Kỷ lục: {_bestScore})\n" +
                    $"Mang về: +{_earnedApples} Táo  |  +{_earnedCoins} Xu  |  +{_earnedMood} Vui vẻ";
            }
        }

        private void StopGameOverCoroutine()
        {
            if (_gameOverDelayRoutine != null)
            {
                StopCoroutine(_gameOverDelayRoutine);
                _gameOverDelayRoutine = null;
            }
        }

        private void CommitRewardsOnce()
        {
            if (_rewardsCommitted) return;
            _rewardsCommitted = true;

            ResolveReferences();
            petStats?.ApplyMiniGameReward(_earnedApples, _earnedCoins, _earnedMood, _score, _crashed, logEvent: true);
        }

        private void EnsureBounceScenery()
        {
            if (playAreaRect == null || _sceneryRoot != null) return;

            GameObject root = new GameObject("BounceScenery", typeof(RectTransform));
            root.transform.SetParent(playAreaRect, false);
            root.transform.SetAsFirstSibling();
            _sceneryRoot = root.GetComponent<RectTransform>();
            _sceneryRoot.anchorMin = Vector2.zero;
            _sceneryRoot.anchorMax = Vector2.one;
            _sceneryRoot.offsetMin = Vector2.zero;
            _sceneryRoot.offsetMax = Vector2.zero;

            float groundTop = GetGroundTopLocalY();

            // Mặt trời ấm góc trên phải
            GameObject sunObj = new GameObject("BounceSun", typeof(RectTransform));
            sunObj.transform.SetParent(_sceneryRoot, false);
            RectTransform srt = sunObj.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(1f, 1f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.pivot = new Vector2(1f, 1f);
            srt.anchoredPosition = new Vector2(-28f, -24f);
            srt.sizeDelta = new Vector2(280f, 280f);
            Image simg = sunObj.AddComponent<Image>();
            simg.sprite = ProceduralUISprites.SunGlow;
            simg.color = new Color(1f, 0.96f, 0.72f, 0.78f);
            simg.raycastTarget = false;

            // Đồi xanh xa & gần phía trên mặt cỏ
            GameObject hillFar = new GameObject("BounceHillFar", typeof(RectTransform));
            hillFar.transform.SetParent(_sceneryRoot, false);
            RectTransform hfrt = hillFar.GetComponent<RectTransform>();
            hfrt.anchorMin = new Vector2(0.5f, 0.5f);
            hfrt.anchorMax = new Vector2(0.5f, 0.5f);
            hfrt.pivot = new Vector2(0.5f, 0f);
            hfrt.anchoredPosition = new Vector2(0f, groundTop - 16f);
            hfrt.sizeDelta = new Vector2(1140f, 260f);
            Image hfi = hillFar.AddComponent<Image>();
            hfi.sprite = ProceduralUISprites.HillFar;
            hfi.color = new Color(1f, 1f, 1f, 0.76f);
            hfi.raycastTarget = false;

            GameObject hillNear = new GameObject("BounceHillNear", typeof(RectTransform));
            hillNear.transform.SetParent(_sceneryRoot, false);
            RectTransform hnrt = hillNear.GetComponent<RectTransform>();
            hnrt.anchorMin = new Vector2(0.5f, 0.5f);
            hnrt.anchorMax = new Vector2(0.5f, 0.5f);
            hnrt.pivot = new Vector2(0.5f, 0f);
            hnrt.anchoredPosition = new Vector2(0f, groundTop - 22f);
            hnrt.sizeDelta = new Vector2(1140f, 180f);
            Image hni = hillNear.AddComponent<Image>();
            hni.sprite = ProceduralUISprites.HillNear;
            hni.color = new Color(1f, 1f, 1f, 0.88f);
            hni.raycastTarget = false;

            // 3 đám mây bồng bềnh trôi chậm
            _skyClouds.Clear();
            for (int i = 0; i < 3; i++)
            {
                GameObject cObj = new GameObject($"BounceCloud_{i}", typeof(RectTransform));
                cObj.transform.SetParent(_sceneryRoot, false);
                RectTransform crt = cObj.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0.5f, 0.5f);
                crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.sizeDelta = new Vector2(UnityEngine.Random.Range(170f, 240f), UnityEngine.Random.Range(90f, 125f));
                crt.anchoredPosition = new Vector2(-340f + i * 340f, UnityEngine.Random.Range(60f, 240f));
                Image ci = cObj.AddComponent<Image>();
                ci.sprite = ProceduralUISprites.FluffyCloud;
                ci.color = new Color(1f, 1f, 1f, 0.68f);
                ci.raycastTarget = false;
                _skyClouds.Add(crt);
            }

            // Vòm Tán Cây Táo rủ xuống từ đỉnh vùng chơi (treo các quả Táo)
            GameObject canopyObj = new GameObject("TreeCanopyTop", typeof(RectTransform));
            canopyObj.transform.SetParent(_sceneryRoot, false);
            RectTransform cr = canopyObj.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0f, 1f);
            cr.anchorMax = new Vector2(1f, 1f);
            cr.pivot = new Vector2(0.5f, 1f);
            cr.anchoredPosition = new Vector2(0f, 10f);
            cr.sizeDelta = new Vector2(40f, 290f);
            Image cimg = canopyObj.AddComponent<Image>();
            cimg.sprite = ProceduralUISprites.CanopyArch;
            cimg.color = Color.white;
            cimg.raycastTarget = false;

            if (groundRect != null) groundRect.SetSiblingIndex(1);
        }

        private void EnsurePaddleAndBall()
        {
            if (playAreaRect == null) return;

            if (_paddleRect == null)
            {
                GameObject pObj = new GameObject("WoodBouncePaddle", typeof(RectTransform));
                pObj.transform.SetParent(playAreaRect, false);
                _paddleRect = pObj.GetComponent<RectTransform>();
                _paddleRect.anchorMin = new Vector2(0.5f, 0.5f);
                _paddleRect.anchorMax = new Vector2(0.5f, 0.5f);
                _paddleRect.sizeDelta = new Vector2(paddleWidth, paddleHeight);
                Image pImg = pObj.AddComponent<Image>();
                pImg.sprite = ProceduralUISprites.WoodPaddle;
                pImg.color = Color.white;
                pImg.raycastTarget = false;
            }

            if (_ballRect == null)
            {
                GameObject bObj = new GameObject("BounceBall", typeof(RectTransform));
                bObj.transform.SetParent(playAreaRect, false);
                _ballRect = bObj.GetComponent<RectTransform>();
                _ballRect.anchorMin = new Vector2(0.5f, 0.5f);
                _ballRect.anchorMax = new Vector2(0.5f, 0.5f);
                _ballRect.sizeDelta = new Vector2(ballRadius * 2f, ballRadius * 2f);
                Image bImg = bObj.AddComponent<Image>();
                bImg.sprite = ProceduralUISprites.SoccerBall;
                bImg.preserveAspect = true;
                bImg.raycastTarget = false;
            }

            if (_launchHintText == null)
            {
                Transform existingHint = playAreaRect.Find("DragHintText");
                if (existingHint != null) _launchHintText = existingHint.GetComponent<Text>();
            }
        }

        private void UpdateSkyClouds(float dt)
        {
            float halfW = playAreaRect != null ? playAreaRect.rect.width * 0.5f : 520f;
            for (int i = 0; i < _skyClouds.Count; i++)
            {
                if (_skyClouds[i] == null) continue;
                Vector2 p = _skyClouds[i].anchoredPosition;
                p.x -= (34f + i * 10f) * dt;
                if (p.x < -halfW - 160f) p.x = halfW + 160f;
                _skyClouds[i].anchoredPosition = p;
            }
        }

        private void SpawnBallTrail(Vector2 pos)
        {
            if (playAreaRect == null) return;
            GameObject go = new GameObject("BallTrail", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);
            if (_sceneryRoot != null) go.transform.SetSiblingIndex(_sceneryRoot.GetSiblingIndex() + 2);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(28f, 28f);

            Image img = go.AddComponent<Image>();
            img.sprite = ProceduralUISprites.SparkleDot;
            img.color = new Color(1f, 0.94f, 0.65f, 0.72f);
            img.raycastTarget = false;

            _ballTrails.Add(new BallTrailDot { Rect = rt, Img = img, Age = 0f, Life = 0.24f });
        }

        private void UpdateBallTrails(float dt)
        {
            for (int i = _ballTrails.Count - 1; i >= 0; i--)
            {
                BallTrailDot d = _ballTrails[i];
                d.Age += dt;
                if (d.Rect == null || d.Age >= d.Life)
                {
                    if (d.Rect != null) Destroy(d.Rect.gameObject);
                    _ballTrails.RemoveAt(i);
                    continue;
                }
                float t = d.Age / d.Life;
                d.Rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, t);
                Color c = d.Img.color;
                c.a = Mathf.Lerp(0.72f, 0f, t);
                d.Img.color = c;
            }
        }

        private void SpawnPopup(Vector2 pos, string text, Color color)
        {
            if (playAreaRect == null) return;
            GameObject go = new GameObject("BouncePopup", typeof(RectTransform));
            go.transform.SetParent(playAreaRect, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos + new Vector2(0f, 26f);
            rt.sizeDelta = new Vector2(340f, 54f);

            Text lbl = go.AddComponent<Text>();
            lbl.text = text;
            lbl.font = _runtimeOsFont != null ? _runtimeOsFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lbl.fontSize = 28;
            lbl.fontStyle = FontStyle.Bold;
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = color;
            lbl.raycastTarget = false;

            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2f, -2f);

            _popups.Add(new BouncePopup { Rect = rt, Label = lbl, Age = 0f });
        }

        private void UpdateBouncePopups(float dt)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                BouncePopup p = _popups[i];
                p.Age += dt;
                if (p.Rect == null || p.Age >= 0.72f)
                {
                    if (p.Rect != null) Destroy(p.Rect.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }
                p.Rect.anchoredPosition += new Vector2(0f, 88f * dt);
                Color c = p.Label.color;
                c.a = Mathf.Clamp01(1f - p.Age / 0.72f);
                p.Label.color = c;
            }
        }

        private void UpdatePlayAreaShake(float dt)
        {
            if (playAreaRect == null) return;
            if (!_hasPlayAreaBasePos)
            {
                _playAreaBasePos = playAreaRect.anchoredPosition;
                _hasPlayAreaBasePos = true;
            }
            if (_shakeRemaining > 0f)
            {
                _shakeRemaining -= dt;
                float amp = 10f * Mathf.Clamp01(_shakeRemaining / 0.25f);
                playAreaRect.anchoredPosition = _playAreaBasePos + UnityEngine.Random.insideUnitCircle * amp;
            }
            else
            {
                playAreaRect.anchoredPosition = _playAreaBasePos;
            }
        }

        private void ClearTargetsOnly()
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                if (_targets[i].Rect != null) Destroy(_targets[i].Rect.gameObject);
            }
            _targets.Clear();
        }

        private void ClearEntities()
        {
            ClearTargetsOnly();

            for (int i = 0; i < _drops.Count; i++)
            {
                if (_drops[i].Rect != null) Destroy(_drops[i].Rect.gameObject);
            }
            _drops.Clear();

            for (int i = 0; i < _popups.Count; i++)
            {
                if (_popups[i].Rect != null) Destroy(_popups[i].Rect.gameObject);
            }
            _popups.Clear();

            for (int i = 0; i < _ballTrails.Count; i++)
            {
                if (_ballTrails[i].Rect != null) Destroy(_ballTrails[i].Rect.gameObject);
            }
            _ballTrails.Clear();
        }

        private float GetGroundTopLocalY()
        {
            if (playAreaRect != null)
            {
                float groundH = groundRect != null ? Mathf.Max(80f, groundRect.rect.height) : 108f;
                return -playAreaRect.rect.height * 0.5f + groundH;
            }
            return -520f;
        }

        private void UpdateHeartIcons()
        {
            if (ballHeartIcons == null) return;
            for (int i = 0; i < ballHeartIcons.Length; i++)
            {
                if (ballHeartIcons[i] == null) continue;
                ballHeartIcons[i].sprite = ProceduralUISprites.Heart;
                ballHeartIcons[i].preserveAspect = true;
                ballHeartIcons[i].color = i < _hearts
                    ? Color.white
                    : new Color(0.24f, 0.24f, 0.30f, 0.42f);
            }
        }

        private void UpdateHudLabels()
        {
            if (timerText != null) timerText.text = $"Đợt {_wave}  |  Điểm: {_score}";
            if (scoreText != null) scoreText.text = $"Kỷ lục: {_bestScore}";
            if (rewardText != null) rewardText.text = $"+{_earnedApples} Táo | +{_earnedCoins} Xu";
        }

        private void EnsureRunnerStudio()
        {
            if (_studioRoot == null)
            {
                _studioRoot = new GameObject("SparrowBounceStudio");
                _studioRoot.transform.position = new Vector3(0f, -500f, 0f);

                _studioRT = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32);
                _studioRT.Create();

                GameObject camObj = new GameObject("BounceStudioCam");
                camObj.transform.SetParent(_studioRoot.transform, false);
                camObj.transform.localPosition = new Vector3(0f, 0.32f, 1.55f);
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
                    GameObject lightObj = new GameObject("BounceStudioLight");
                    lightObj.transform.SetParent(_studioRoot.transform, false);
                    lightObj.transform.localPosition = new Vector3(-0.6f, 0.9f, 1.5f);
                    Light studioLight = lightObj.AddComponent<Light>();
                    studioLight.type = LightType.Point;
                    studioLight.range = 8f;
                    studioLight.intensity = 2.6f;
                    studioLight.color = new Color(1f, 0.98f, 0.92f, 1f);

                    GameObject bird = Instantiate(sparrowPrefab, _studioRoot.transform, false);
                    bird.name = "BounceSparrowModel";
                    bird.transform.localPosition = new Vector3(0f, -0.15f, 0f);
                    // Xoay nhẹ 3/4 nhìn vui vẻ hướng lên đón bóng
                    bird.transform.localRotation = Quaternion.Euler(0f, 165f, 0f);
                    bird.transform.localScale = Vector3.one * 0.78f;

                    var arCtrl = bird.GetComponent<ARPetController>();
                    if (arCtrl != null) Destroy(arCtrl);
                    foreach (var col in bird.GetComponentsInChildren<Collider>()) Destroy(col);

                    _studioAnim = bird.GetComponent<PetAnimationStateMachine>() ?? bird.AddComponent<PetAnimationStateMachine>();
                    _studioFace = bird.GetComponent<FaceShapekeyController>() ?? bird.AddComponent<FaceShapekeyController>();
                }
            }

            if (runnerBirdRect != null)
            {
                _birdRawImage = runnerBirdRect.GetComponent<RawImage>();
                _birdFallbackImage = runnerBirdRect.GetComponent<Image>();

                if (_studioRT != null && _studioAnim != null)
                {
                    if (_birdFallbackImage != null) _birdFallbackImage.enabled = false;
                    if (_birdRawImage == null) _birdRawImage = runnerBirdRect.gameObject.AddComponent<RawImage>();
                    _birdRawImage.texture = _studioRT;
                    _birdRawImage.color = Color.white;
                    _birdRawImage.raycastTarget = false;
                    _birdRawImage.enabled = true;
                }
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
            if (_studioFace != null && !string.IsNullOrEmpty(eyeName))
            {
                _studioFace.SetShape(eyeName);
            }
        }

        private void TogglePause()
        {
            if (!_isPlaying) return;
            PetAudioManager.Instance?.PlayUiClick();
            _isPaused = !_isPaused;
            if (pausePanel != null) pausePanel.SetActive(_isPaused);
        }

        private void ResolveReferences()
        {
            if (hudController == null) hudController = HUDController.Instance ?? FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            if (petStats == null) petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>(FindObjectsInactive.Include);
            if (placementController == null) placementController = FindFirstObjectByType<ARPlacementController>(FindObjectsInactive.Include);
            if (quickPeckUI == null) quickPeckUI = GetComponent<QuickPeckMiniGameUI>() ?? FindFirstObjectByType<QuickPeckMiniGameUI>(FindObjectsInactive.Include);
        }

        private void SubscribeHud()
        {
            if (_subscribedToHud || hudController == null) return;
            hudController.OnMiniGameRequested += OpenAndStart;
            if (quickPeckUI != null)
            {
                quickPeckUI.OnSessionClosedToAr -= HandleQuickPeckClosedToAr;
                quickPeckUI.OnSessionClosedToAr += HandleQuickPeckClosedToAr;
                quickPeckUI.OnBackToMenuRequested -= ShowMenu;
                quickPeckUI.OnBackToMenuRequested += ShowMenu;
            }
            _subscribedToHud = true;
        }

        private void UnsubscribeHud()
        {
            if (!_subscribedToHud) return;
            if (hudController != null) hudController.OnMiniGameRequested -= OpenAndStart;
            if (quickPeckUI != null)
            {
                quickPeckUI.OnSessionClosedToAr -= HandleQuickPeckClosedToAr;
                quickPeckUI.OnBackToMenuRequested -= ShowMenu;
            }
            _subscribedToHud = false;
        }

        private void BindButtons()
        {
            if (playRunnerButton != null)
            {
                playRunnerButton.onClick.RemoveAllListeners();
                playRunnerButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    StartRunnerFromMenu();
                });
            }
            if (playQuickPeckButton != null)
            {
                playQuickPeckButton.onClick.RemoveAllListeners();
                playQuickPeckButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    StartQuickPeckFromMenu();
                });
            }
            if (menuBackToArButton != null)
            {
                menuBackToArButton.onClick.RemoveAllListeners();
                menuBackToArButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    CloseOverlay();
                });
            }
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
                    ShowMenu();
                });
            }
            if (pauseExitArButton != null)
            {
                pauseExitArButton.onClick.RemoveAllListeners();
                pauseExitArButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    CloseOverlay();
                });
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
            if (runnerBackToMenuButton != null)
            {
                runnerBackToMenuButton.onClick.RemoveAllListeners();
                runnerBackToMenuButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    ShowMenu();
                });
            }
            if (backToArButton != null)
            {
                backToArButton.onClick.RemoveAllListeners();
                backToArButton.onClick.AddListener(() =>
                {
                    PetAudioManager.Instance?.PlayUiClick();
                    CloseOverlay();
                });
            }
        }

        private void ApplySafeArea(bool force)
        {
            if (safeAreaRoot == null) return;
            Rect safe = Screen.safeArea;
            Vector2Int screenSize = new Vector2Int(Screen.width, Screen.height);
            if (!force && safe == _lastSafeArea && screenSize == _lastScreenSize) return;

            _lastSafeArea = safe;
            _lastScreenSize = screenSize;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 anchorMin = safe.position;
            Vector2 anchorMax = safe.position + safe.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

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
                if (allTexts[i] != null) allTexts[i].font = _runtimeOsFont;
            }
        }
    }
}
