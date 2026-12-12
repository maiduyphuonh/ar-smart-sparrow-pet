using System;
using System.Collections;
using ARSmartPet.Core;
using ARSmartPet.Pet;
using ARSmartPet.UI;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ARSmartPet.AR
{
    public enum LocomotionMode
    {
        None,
        Walk,
        Run
    }

    /// <summary>
    /// Bộ điều khiển trung tâm trên chú chim sẻ Sparrow 3D.
    /// Tự động gắn Collider, xử lý 18 Animation, Biểu cảm mắt, Cử chỉ vuốt, Khay ném vật, Ngủ gật và Đi/Chạy.
    /// </summary>
    [RequireComponent(typeof(PetAnimationStateMachine))]
    [RequireComponent(typeof(FaceShapekeyController))]
    public class ARPetController : MonoBehaviour
    {
        public static ARPetController Instance { get; private set; }

        public event Action<LocomotionMode> OnLocomotionChanged;
        public event Action<string> OnFeedbackMessage;

        [Header("Effects & UI")]
        [SerializeField] private ParticleSystem heartParticles;
        [SerializeField] private SpeechBubbleUI speechBubble;

        [Header("Hành vi tự nhiên trên bàn AR")]
        [SerializeField] private float strollRadius = 0.45f;
        [SerializeField] private float walkSpeed = 0.16f;
        [SerializeField] private float runSpeed = 0.36f;
        [SerializeField] private float minIdleInterval = 4.5f;
        [SerializeField] private float maxIdleInterval = 8.0f;
        [SerializeField] private float sleepAfterIdleSeconds = 20f;

        [Header("Follow & Peek-a-Boo (Khoảng cách Camera AR)")]
        [SerializeField] private bool enableOutsideTablePlayground = false;
        [SerializeField] private float comeHereMinDistance = 1.15f;
        [SerializeField] private float peekTriggerDistance = 0.42f;

        private PetAnimationStateMachine _animMachine;
        private FaceShapekeyController _faceController;
        private FeedAppleVFX _feedVfx;
        private ARTablePlayground _playground;
        private PetAuraRing _auraRing;
        private GameObject _miniCrownObj;
        private Transform _camTransform;
        private Coroutine _shakeRoutine;
        private Coroutine _walkRoutine;
        private Coroutine _flyRoutine;
        private Coroutine _chaseRoutine;
        private Coroutine _comeHereRoutine;
        private Coroutine _fireflyRoutine;
        private Vector3 _homePosition;
        private bool _hasHomePosition;
        private Vector3 _outsideHomePosition;
        private bool _hasOutsideHome;
        private bool _isInPortal;
        private bool _autonomyPaused;
        private float _nextAutonomyTime;
        private float _lastInteractionTime;
        private float _locomotionHungerTimer;
        private int _jumpToggleIndex;
        private int _rockHitCount;
        private bool _isSleeping;
        private bool _isKnockedOut;
        private bool _isPeeking;
        private bool _isFireflyActive;
        private Vector3 _fireflyWorldPos;
        private float _fireflyCatchCooldownUntil;
        private bool _wasOutsidePeekZone;
        private float _peekCooldownUntil;
        private LocomotionMode _locomotionMode = LocomotionMode.None;

        public LocomotionMode CurrentLocomotion => _locomotionMode;
        public bool IsKnockedOut => _isKnockedOut;
        public bool IsInPortal => _isInPortal;
        public bool HasOutsidePlayground => _playground != null && !_isInPortal;

        public bool IsBusy =>
            (_feedVfx != null && _feedVfx.IsFeeding) ||
            (_animMachine != null && _animMachine.IsPlayingAction) ||
            _flyRoutine != null ||
            _chaseRoutine != null ||
            _comeHereRoutine != null ||
            _isFireflyActive;

        private void Awake()
        {
            Instance = this;
            _animMachine = GetComponent<PetAnimationStateMachine>();
            _faceController = GetComponent<FaceShapekeyController>();

            if (Camera.main != null)
            {
                _camTransform = Camera.main.transform;
            }

            EnsureCollider();
            EnsureHeartParticles();
            EnsureVisualDecorations();
            _homePosition = transform.position;
            _hasHomePosition = true;
            _lastInteractionTime = Time.time;
            ScheduleNextAutonomy();
        }

        private void Update()
        {
            if (_autonomyPaused) return;

            CheckCameraDistanceAndShake();

            if (_locomotionMode != LocomotionMode.None)
            {
                TickLocomotionHungerDrain();
                return;
            }

            if (_isKnockedOut || _isPeeking || IsBusy) return;

            if (!_isSleeping && (Time.time - _lastInteractionTime) >= sleepAfterIdleSeconds)
            {
                EnterSleepIdle();
                return;
            }

            if (_isSleeping) return;

            if (Time.time >= _nextAutonomyTime)
            {
                ScheduleNextAutonomy();
                TriggerAutonomousBehavior();
            }
        }

        private void Start()
        {
            if (PetStats.Instance != null)
            {
                PetStats.Instance.OnLevelUp -= HandleLevelUp;
                PetStats.Instance.OnLevelUp += HandleLevelUp;
                ApplyLevelVisuals(PetStats.Instance.Level);
            }
        }

        private void OnEnable()
        {
            if (_animMachine != null)
            {
                _animMachine.OnAnimFinished += HandleAnimFinished;
            }
            if (PetStats.Instance != null)
            {
                PetStats.Instance.OnLevelUp -= HandleLevelUp;
                PetStats.Instance.OnLevelUp += HandleLevelUp;
                ApplyLevelVisuals(PetStats.Instance.Level);
            }
        }

        private void OnDisable()
        {
            if (_animMachine != null)
            {
                _animMachine.OnAnimFinished -= HandleAnimFinished;
            }
            if (PetStats.Instance != null)
            {
                PetStats.Instance.OnLevelUp -= HandleLevelUp;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleAnimFinished(string finishedAction)
        {
            if (_isKnockedOut || _isSleeping || _isPeeking || _locomotionMode != LocomotionMode.None) return;
            PetStats.Instance?.SyncPetIdleExpression();
        }

        private void EnsureVisualDecorations()
        {
            _auraRing = GetComponent<PetAuraRing>();
            if (_auraRing == null)
            {
                _auraRing = gameObject.AddComponent<PetAuraRing>();
            }
            _feedVfx = GetComponent<FeedAppleVFX>();
            if (_feedVfx == null)
            {
                _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            }

            if (enableOutsideTablePlayground)
            {
                if (GetComponent<PetDioramaDecorator>() == null)
                {
                    gameObject.AddComponent<PetDioramaDecorator>();
                }
                _playground = GetComponent<ARTablePlayground>();
                if (_playground == null)
                {
                    _playground = gameObject.AddComponent<ARTablePlayground>();
                }
            }
            else
            {
                var existingDiorama = GetComponent<PetDioramaDecorator>();
                if (existingDiorama != null) existingDiorama.enabled = false;
                var existingPlayground = GetComponent<ARTablePlayground>();
                if (existingPlayground != null)
                {
                    existingPlayground.SetPlaygroundVisible(false);
                    existingPlayground.enabled = false;
                }
                _playground = null;
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            ApplyLevelVisuals(newLevel);
            LookAtCamera();
            PlayAnim("Spin", 2.4f);
            SetEye("Eyes_Excited");
            BurstHearts(18);
            PetAudioManager.Instance?.PlaySuccessChime();
            PetAudioManager.Instance?.PlayChirp(excited: true);

            string rewardNote = newLevel == 2
                ? "Hào quang đã hóa Vàng Kim!"
                : (newLevel >= 3 ? "Pip đã mở khóa Vương Miện Hoàng Kim 3D!" : "Pip ngày càng mạnh khỏe!");
            Speak($"Chúc mừng! Pip vừa lên Cấp {newLevel}! {rewardNote}", 4.2f);
            EmitFeedback($"LÊN CẤP {newLevel}! {rewardNote}");
        }

        private void ApplyLevelVisuals(int level)
        {
            _auraRing?.SetLevelVisual(level);
            if (level >= 3)
            {
                EnsureMiniCrown();
                if (_miniCrownObj != null) _miniCrownObj.SetActive(true);
            }
            else if (_miniCrownObj != null)
            {
                _miniCrownObj.SetActive(false);
            }
        }

        private void EnsureMiniCrown()
        {
            if (_miniCrownObj != null) return;

            Transform headBone = FindHeadBone(transform);
            _miniCrownObj = new GameObject("PetMiniCrown3D");
            if (headBone != null)
            {
                _miniCrownObj.transform.SetParent(headBone, false);
                _miniCrownObj.transform.localPosition = new Vector3(0f, 0.22f, 0.02f);
                _miniCrownObj.transform.localScale = Vector3.one * 0.24f;
            }
            else
            {
                _miniCrownObj.transform.SetParent(transform, false);
                _miniCrownObj.transform.localPosition = new Vector3(0f, 0.56f, 0.06f);
                _miniCrownObj.transform.localScale = Vector3.one * 0.22f;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color gold = new Color(1f, 0.84f, 0.14f);
            Color ruby = new Color(0.95f, 0.18f, 0.30f);

            CreateCrownPart(_miniCrownObj.transform, PrimitiveType.Cylinder, "CrownBand",
                Vector3.zero, Vector3.zero, new Vector3(0.70f, 0.16f, 0.70f), gold, shader);

            for (int i = 0; i < 5; i++)
            {
                float ang = i * (Mathf.PI * 2f / 5f);
                Vector3 spikePos = new Vector3(Mathf.Cos(ang) * 0.28f, 0.20f, Mathf.Sin(ang) * 0.28f);
                CreateCrownPart(_miniCrownObj.transform, PrimitiveType.Cube, $"Spike_{i}",
                    spikePos, new Vector3(0f, -ang * Mathf.Rad2Deg, 0f), new Vector3(0.14f, 0.28f, 0.14f), gold, shader);
            }

            CreateCrownPart(_miniCrownObj.transform, PrimitiveType.Sphere, "FrontGem",
                new Vector3(0f, 0.04f, 0.36f), Vector3.zero, new Vector3(0.16f, 0.16f, 0.12f), ruby, shader);
        }

        private static Transform FindHeadBone(Transform root)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string lower = all[i].name.ToLowerInvariant();
                if (lower.Contains("head"))
                {
                    return all[i];
                }
            }
            return null;
        }

        private static void CreateCrownPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 euler, Vector3 scale, Color color, Shader shader)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;

            MeshRenderer r = go.GetComponent<MeshRenderer>();
            if (r != null && shader != null)
            {
                Material m = new Material(shader);
                m.color = color;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                r.material = m;
            }
        }

        private void EnsureCollider()
        {
            if (GetComponent<Collider>() != null) return;

            var cap = gameObject.AddComponent<CapsuleCollider>();
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                Bounds b = smr.bounds;
                cap.center = transform.InverseTransformPoint(b.center);
                Vector3 localSize = transform.InverseTransformVector(b.size);
                cap.height = Mathf.Max(0.2f, Mathf.Abs(localSize.y));
                cap.radius = Mathf.Max(0.15f, Mathf.Max(Mathf.Abs(localSize.x), Mathf.Abs(localSize.z)) * 0.6f);
            }
            else
            {
                cap.center = new Vector3(0f, 0.15f, 0f);
                cap.height = 0.35f;
                cap.radius = 0.2f;
            }
        }

        private void EnsureHeartParticles()
        {
            if (heartParticles != null) return;

            GameObject psObj = new GameObject("HeartBurstFX");
            psObj.transform.SetParent(transform);
            psObj.transform.localPosition = new Vector3(0f, 0.3f, 0f);

            heartParticles = psObj.AddComponent<ParticleSystem>();
            var main = heartParticles.main;
            main.playOnAwake = false;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = 1.2f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new Color(1f, 0.35f, 0.55f, 1f); // Hồng phấn đáng yêu
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;

            var emission = heartParticles.emission;
            emission.enabled = false;

            var shape = heartParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;
        }

        /// <summary>
        /// Kích hoạt Animation thân thể (Idle_A, Eat, Jump, Bounce, Clicked, Sit...)
        /// </summary>
        public void PlayAnim(string actionName, float holdSeconds = 2.5f, bool loopAsIdle = false)
        {
            _animMachine?.Play(actionName, holdSeconds, loopAsIdle);
        }

        /// <summary>
        /// Kích hoạt Biểu cảm mắt (Eyes_Happy, Eyes_Sad, Eyes_Cry, Eyes_Sleep...)
        /// </summary>
        public void SetEye(string eyeName)
        {
            _faceController?.SetShape(eyeName);
        }

        /// <summary>
        /// Xoay mặt chú chim nhìn về phía Camera AR (chỉ xoay trục Y)
        /// </summary>
        public void LookAtCamera()
        {
            if (_camTransform == null && Camera.main != null)
            {
                _camTransform = Camera.main.transform;
            }
            if (_camTransform == null) return;

            Vector3 dir = _camTransform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        public void SetHomePosition(Vector3 worldPos)
        {
            _homePosition = worldPos;
            _hasHomePosition = true;
            if (!_isInPortal)
            {
                _playground?.SetArenaCenter(worldPos);
            }
        }

        public void SetAutonomyPaused(bool paused)
        {
            _autonomyPaused = paused;
            _playground?.SetPlaygroundVisible(!paused && !_isInPortal);
            if (paused)
            {
                SetLocomotion(LocomotionMode.None);
                StopMotionRoutines();
            }
            else
            {
                MarkInteracted();
                ScheduleNextAutonomy();
            }
        }

        private void MarkInteracted()
        {
            _lastInteractionTime = Time.time;
            if (_isSleeping)
            {
                _isSleeping = false;
            }
        }

        private void EnterSleepIdle()
        {
            _isSleeping = true;
            PlayAnim("Sit", 10f, loopAsIdle: true);
            SetEye("Eyes_Sleep");
        }

        private void ScheduleNextAutonomy()
        {
            _nextAutonomyTime = Time.time + UnityEngine.Random.Range(minIdleInterval, maxIdleInterval);
        }

        private void StopMotionRoutines()
        {
            if (_walkRoutine != null)
            {
                StopCoroutine(_walkRoutine);
                _walkRoutine = null;
            }
            if (_flyRoutine != null)
            {
                StopCoroutine(_flyRoutine);
                _flyRoutine = null;
                if (_hasHomePosition)
                {
                    Vector3 pos = transform.position;
                    pos.y = _homePosition.y;
                    transform.position = pos;
                }
            }
            if (_chaseRoutine != null)
            {
                StopCoroutine(_chaseRoutine);
                _chaseRoutine = null;
            }
            if (_comeHereRoutine != null)
            {
                StopCoroutine(_comeHereRoutine);
                _comeHereRoutine = null;
            }
            if (_fireflyRoutine != null)
            {
                StopCoroutine(_fireflyRoutine);
                _fireflyRoutine = null;
                _isFireflyActive = false;
                _playground?.SetFireflyTarget(Vector3.zero, false);
                if (_hasHomePosition)
                {
                    Vector3 pos = transform.position;
                    pos.y = _homePosition.y;
                    transform.position = pos;
                }
            }
        }

        private void TriggerAutonomousBehavior()
        {
            PetStats stats = PetStats.Instance;
            int hunger = stats != null ? stats.Hunger : 80;
            int mood = stats != null ? stats.Mood : 85;

            if (hunger < 30)
            {
                int pick = UnityEngine.Random.Range(0, 3);
                if (pick == 0)
                {
                    PlayAnim("Idle_B", 2.8f, loopAsIdle: true);
                    SetEye("Sweat_L");
                }
                else if (pick == 1)
                {
                    PlayAnim("Sit", 2.8f, loopAsIdle: true);
                    SetEye("Eyes_Sad");
                }
                else
                {
                    PlayAnim("Fear", 1.8f);
                    SetEye("Eyes_Sad");
                }
                return;
            }

            if (mood < 35)
            {
                PlayAnim(UnityEngine.Random.value < 0.5f ? "Sit" : "Idle_B", 2.8f, loopAsIdle: true);
                SetEye(UnityEngine.Random.value < 0.5f ? "Teardrop_L" : "Eyes_Cry");
                return;
            }

            int roll = UnityEngine.Random.Range(0, 3);
            if (roll == 0)
            {
                PlayAnim("Idle_A", 3.0f, loopAsIdle: true);
                SetEye(mood >= 75 ? "Eyes_Happy" : "Eyes_Blink");
            }
            else if (roll == 1)
            {
                PlayAnim("Idle_C", 3.0f, loopAsIdle: true);
                SetEye("Eyes_Blink");
            }
            else
            {
                PlayAnim("Sit", 3.0f, loopAsIdle: true);
                SetEye(mood >= 75 ? "Eyes_Happy" : "Eyes_Blink");
            }
        }

        /// <summary>
        /// Nút Đi / Chạy (Cycle): Đi bộ (Walk) -> Chạy nhanh (Run) -> Dừng.
        /// Khi di chuyển sẽ trừ dần Độ no.
        /// </summary>
        public void CycleLocomotion()
        {
            MarkInteracted();
            if (_isKnockedOut)
            {
                EmitFeedback("Pip đang xỉu! Hãy chạm vuốt ve hoặc ném Táo dỗ Pip dậy nhé.");
                return;
            }

            if (_feedVfx != null && _feedVfx.IsFeeding)
            {
                EmitFeedback("Pip đang ăn, đợi một chút nhé!");
                return;
            }

            LocomotionMode next = _locomotionMode switch
            {
                LocomotionMode.None => LocomotionMode.Walk,
                LocomotionMode.Walk => LocomotionMode.Run,
                _ => LocomotionMode.None
            };

            if (next != LocomotionMode.None)
            {
                int hunger = PetStats.Instance != null ? PetStats.Instance.Hunger : 80;
                if (hunger < 15)
                {
                    SetLocomotion(LocomotionMode.None);
                    LookAtCamera();
                    PlayAnim("Fear", 1.8f);
                    SetEye("Sweat_L");
                    Speak("Đói quá không đi nổi đâu! Cho Pip ăn Táo đi!", 3f);
                    EmitFeedback("Pip quá đói (< 15%), hãy cho ăn trước khi đi/chạy!");
                    return;
                }
            }

            SetLocomotion(next);

            if (next == LocomotionMode.Walk)
            {
                EmitFeedback("Pip đang đi dạo quanh bàn (bấm lần nữa để Chạy nhanh).");
            }
            else if (next == LocomotionMode.Run)
            {
                EmitFeedback("Pip đang chạy tăng tốc! (bấm lần nữa để Dừng).");
            }
            else
            {
                EmitFeedback("Pip đã dừng nghỉ.");
            }
        }

        private void SetLocomotion(LocomotionMode mode)
        {
            _locomotionMode = mode;
            _locomotionHungerTimer = 0f;
            StopMotionRoutines();

            if (mode == LocomotionMode.None)
            {
                LookAtCamera();
                PlayAnim("Idle_A", 2.5f, loopAsIdle: true);
                PetStats.Instance?.SyncPetIdleExpression();
            }
            else
            {
                _walkRoutine = StartCoroutine(LocomotionLoopRoutine(mode));
            }

            OnLocomotionChanged?.Invoke(_locomotionMode);
        }

        private IEnumerator LocomotionLoopRoutine(LocomotionMode mode)
        {
            if (!_hasHomePosition)
            {
                _homePosition = transform.position;
                _hasHomePosition = true;
            }

            bool isRun = mode == LocomotionMode.Run;
            float moveSpeed = isRun ? runSpeed : walkSpeed;
            string animName = isRun ? "Run" : "Walk";
            PlayAnim(animName, 10f, loopAsIdle: true);
            SetEye(isRun ? "Eyes_Excited" : "Eyes_Happy");

            while (_locomotionMode == mode)
            {
                Vector2 offset2D = UnityEngine.Random.insideUnitCircle * strollRadius;
                Vector3 target = new Vector3(_homePosition.x + offset2D.x, _homePosition.y, _homePosition.z + offset2D.y);
                float dist = Vector3.Distance(transform.position, target);
                if (dist < 0.05f)
                {
                    yield return null;
                    continue;
                }

                Vector3 dir = (target - transform.position).normalized;
                if (dir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                }

                while (_locomotionMode == mode && Vector3.Distance(transform.position, target) > 0.015f)
                {
                    transform.position = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
                    PetAudioManager.Instance?.PlayFootstep(isRun);
                    yield return null;
                }

                yield return null;
            }

            _walkRoutine = null;
        }

        private void TickLocomotionHungerDrain()
        {
            float interval = _locomotionMode == LocomotionMode.Run ? 1.8f : 2.6f;
            int cost = _locomotionMode == LocomotionMode.Run ? 2 : 1;

            _locomotionHungerTimer += Time.deltaTime;
            if (_locomotionHungerTimer < interval) return;
            _locomotionHungerTimer -= interval;

            if (PetStats.Instance != null && !PetStats.Instance.TryPerformTrick(_locomotionMode.ToString(), cost, 1, out string failReason))
            {
                SetLocomotion(LocomotionMode.None);
                LookAtCamera();
                PlayAnim("Fear", 1.8f);
                SetEye("Sweat_L");
                PetAudioManager.Instance?.PlayFear();
                Speak("Hết hơi rồi! Cho Pip ăn Táo đi bạn ơi!", 3f);
                EmitFeedback(failReason);
            }
        }

        /// <summary>
        /// Xử lý cử chỉ vuốt tay trực tiếp trên màn hình AR:
        /// Vuốt lên = Fly | Vuốt xuống = Roll | Vuốt ngang Trái/Phải = Spin.
        /// </summary>
        public void HandleSwipeGesture(Vector2 swipeDelta)
        {
            MarkInteracted();
            if (_isKnockedOut)
            {
                EmitFeedback("Pip đang xỉu rồi! Hãy chạm vuốt ve hoặc ném Táo để Pip tỉnh lại.");
                return;
            }

            string failReason;
            if (Mathf.Abs(swipeDelta.y) > Mathf.Abs(swipeDelta.x))
            {
                if (swipeDelta.y > 0f)
                {
                    PerformTrick("Fly", "vỗ cánh bay", 6, 4, out failReason);
                }
                else
                {
                    PerformTrick("Roll", "nhào lộn", 5, 4, out failReason);
                }
            }
            else
            {
                PerformTrick("Spin", "xoay vòng", 4, 3, out failReason);
            }

            if (!string.IsNullOrEmpty(failReason))
            {
                EmitFeedback(failReason);
            }
        }

        /// <summary>
        /// Kích hoạt chủ động 1 động tác (Nhảy, Nhún, Bay, Nhào lộn, Xoay).
        /// Mỗi động tác tiêu hao Độ no và tăng nhẹ Vui vẻ.
        /// </summary>
        public bool PerformTrick(string animName, string trickLabel, int hungerCost, int moodGain, out string failReason)
        {
            failReason = string.Empty;
            MarkInteracted();

            if (_isKnockedOut)
            {
                failReason = "Pip đang xỉu! Chạm vuốt ve hoặc cho ăn Táo để Pip tỉnh dậy.";
                return false;
            }

            if (IsBusy)
            {
                failReason = "Pip đang làm động tác khác, đợi một chút nhé!";
                return false;
            }

            if (PetStats.Instance != null && !PetStats.Instance.TryPerformTrick(animName, hungerCost, moodGain, out failReason))
            {
                LookAtCamera();
                PlayAnim("Fear", 1.8f);
                SetEye("Sweat_L");
                PetAudioManager.Instance?.PlayWarn();
                Speak("Đói quá không đủ sức làm trò đâu! Cho Pip ăn Táo đi!", 3f);
                return false;
            }

            SetLocomotion(LocomotionMode.None);
            ScheduleNextAutonomy();

            if (string.Equals(animName, "Fly", System.StringComparison.OrdinalIgnoreCase))
            {
                LookAtCamera();
                _flyRoutine = StartCoroutine(FlyHoverRoutine());
            }
            else
            {
                LookAtCamera();
                PlayAnim(animName, 2.0f);
                SetEye("Eyes_Happy");
                BurstHearts(6);
                if (animName == "Spin" || animName == "Roll")
                {
                    PetAudioManager.Instance?.PlayWhoosh();
                    PetAudioManager.Instance?.PlayChirp(excited: true);
                }
                else
                {
                    PetAudioManager.Instance?.PlayJump(false);
                }
            }

            Speak($"Chíp chíp! Pip {trickLabel}! (-{hungerCost} No, +{moodGain} Vui)", 2.8f);
            EmitFeedback($"Pip vừa {trickLabel}! (-{hungerCost} Độ no, +{moodGain} Vui vẻ)");
            return true;
        }

        private IEnumerator FlyHoverRoutine()
        {
            float baseY = _hasHomePosition ? _homePosition.y : transform.position.y;
            PlayAnim("Fly", 2.1f);
            SetEye("Eyes_Excited");
            BurstHearts(6);
            PetAudioManager.Instance?.PlayWingFlap();
            PetAudioManager.Instance?.PlayChirp(excited: true);

            float duration = 2.0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float lift = Mathf.Sin(t * Mathf.PI) * 0.22f;
                Vector3 p = transform.position;
                p.y = baseY + lift;
                transform.position = p;
                yield return null;
            }

            Vector3 endPos = transform.position;
            endPos.y = baseY;
            transform.position = endPos;
            _flyRoutine = null;
            PetStats.Instance?.SyncPetIdleExpression();
        }

        /// <summary>
        /// Ném vật tương tác từ Khay 3 Ô (waterball = Swim, leaf = Fear, rock = Hit -> Death).
        /// </summary>
        public bool ThrowInteractiveItem(string itemKind, out string failReason)
        {
            failReason = string.Empty;
            MarkInteracted();

            if (_feedVfx == null) _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            if (_feedVfx.IsFeeding)
            {
                failReason = "Đợi Pip phản hồi xong vật vừa ném nhé!";
                return false;
            }

            SetLocomotion(LocomotionMode.None);
            LookAtCamera();
            ScheduleNextAutonomy();

            string kind = string.IsNullOrWhiteSpace(itemKind) ? "waterball" : itemKind.Trim().ToLowerInvariant();
            _feedVfx.TriggerFeed(kind, () =>
            {
                if (kind == "waterball")
                {
                    _isKnockedOut = false;
                    _rockHitCount = 0;
                    PlayAnim("Swim", 2.4f);
                    SetEye("Eyes_Happy");
                    BurstHearts(8);
                    PetAudioManager.Instance?.PlaySplash();
                    PetAudioManager.Instance?.PlayChirp(excited: true);
                    Speak("Chíp chíp! Bóng nước mát quá!", 3f);
                    PetStats.Instance?.ApplyInteractiveThrow("waterball", -3, 4, "happy");
                    EmitFeedback("Ném Bóng Nước: Pip vẫy tắm thích thú (+4 Vui, -3 No)!");
                }
                else if (kind == "leaf")
                {
                    PlayAnim("Fear", 2.1f);
                    SetEye("Eyes_Shrink");
                    Shake();
                    PetAudioManager.Instance?.PlayFear();
                    Speak("Ối! Chiếc lá bay tới làm Pip giật mình!", 3f);
                    PetStats.Instance?.ApplyInteractiveThrow("leaf", -3, -2, "sad");
                    EmitFeedback("Ném Lá Khô: Pip giật mình hoảng hốt (-3 No, -2 Vui)!");
                }
                else
                {
                    _rockHitCount++;
                    if (_rockHitCount >= 2)
                    {
                        _isKnockedOut = true;
                        PlayAnim("Death", 10f, loopAsIdle: true);
                        SetEye("Eyes_Dead");
                        Shake();
                        PetAudioManager.Instance?.PlayHit();
                        PetAudioManager.Instance?.PlayKnockout();
                        Speak("Á... Pip xỉu rồi! Hãy chạm vuốt ve hoặc cho ăn Táo để tỉnh lại!", 4f);
                        PetStats.Instance?.ApplyInteractiveThrow("rock_ko", 0, -12, "sad");
                        EmitFeedback("Ném Đá trúng 2 lần: Pip đã ngã xỉu! Vuốt ve hoặc ném Táo để dỗ Pip dậy.");
                    }
                    else
                    {
                        PlayAnim("Hit", 2.2f);
                        SetEye("Eyes_Spin");
                        Shake();
                        PetAudioManager.Instance?.PlayHit();
                        Speak("Á! Đá cứng quá, đừng ném nữa bạn ơi!", 3.2f);
                        PetStats.Instance?.ApplyInteractiveThrow("rock_hit", 0, -8, "dizzy");
                        EmitFeedback("Ném Đá trúng Pip: Pip bị đau choáng (-8 Vui)! Ném thêm sẽ xỉu đấy!");
                    }
                }
            });

            return true;
        }

        /// <summary>
        /// Gọi khi người dùng chạm/vuốt ve trực tiếp lên chú chim trên màn hình AR
        /// </summary>
        public void OnPetted()
        {
            bool wasSleeping = _isSleeping;
            bool wasKnockedOut = _isKnockedOut;
            bool wasPeeking = _isPeeking;
            MarkInteracted();
            SetLocomotion(LocomotionMode.None);

            // Nếu Pip đang nấp ló đầu sau cây -> chạm vào Pip sẽ gọi Pip chạy ra ngang hàng với cây!
            if (wasPeeking)
            {
                ExitPeekABoo();
                return;
            }

            LookAtCamera();

            if (wasKnockedOut)
            {
                _isKnockedOut = false;
                _rockHitCount = 0;
                PlayAnim("Jump", 2.0f);
                SetEye("Eyes_Happy");
                BurstHearts(12);
                PetAudioManager.Instance?.PlaySuccessChime();
                PetAudioManager.Instance?.PlayChirp(excited: true);
                Speak("Chíp chíp! Cảm ơn bạn đã dỗ Pip tỉnh lại!", 3.2f);
                PetStats.Instance?.ApplyPetting();
                EmitFeedback("Bạn đã vuốt ve dỗ Pip tỉnh dậy (+5 Vui vẻ)!");
                ScheduleNextAutonomy();
                return;
            }

            string[] petAnims = { "Clicked", "Jump", "Bounce" };
            int idx = _jumpToggleIndex % petAnims.Length;
            string anim = petAnims[idx];
            _jumpToggleIndex++;

            PlayAnim(anim, 1.8f);
            SetEye("Eyes_Happy");
            BurstHearts(8);

            if (anim == "Jump" || anim == "Bounce")
            {
                PetAudioManager.Instance?.PlayJump(false);
                PetAudioManager.Instance?.PlayChirp(excited: true);
                PetStats.Instance?.TryPerformTrick(anim, 3, 5, out _);
                string label = anim == "Jump" ? "nhảy cẫng" : "nhún nhảy";
                Speak(wasSleeping ? $"Ơ? Pip dậy rồi, {label} chào bạn!" : $"Chíp chíp! Pip {label} vui quá!", 2.5f);
                EmitFeedback($"Chạm Pip: {label}! (-3 Độ no, +5 Vui vẻ)");
            }
            else
            {
                PetAudioManager.Instance?.PlayChirp(excited: false);
                PetStats.Instance?.ApplyPetting();
                Speak(wasSleeping ? "Ơ? Pip vừa ngủ gật, chào bạn nhé!" : "Chíp chíp! Thích quá bạn ơi!", 2.5f);
                EmitFeedback(wasSleeping ? "Pip tỉnh giấc và vui vẻ (+5 Vui vẻ)!" : "Đã vuốt ve Pip (+5 Vui vẻ)!");
            }

            ScheduleNextAutonomy();
        }

        public void BurstHearts(int count = 8)
        {
            if (heartParticles != null)
            {
                heartParticles.Emit(count);
            }
        }

        /// <summary>
        /// Phản hồi khi đóng Mini-game quay lại AR (crashed: choáng váng, ngược lại: ăn mừng).
        /// </summary>
        public void ReactToMiniGameReturn(bool crashed, int applesEarned, int coinsEarned)
        {
            MarkInteracted();
            _isKnockedOut = false;
            _rockHitCount = 0;
            SetLocomotion(LocomotionMode.None);
            LookAtCamera();
            ScheduleNextAutonomy();

            if (crashed)
            {
                PlayAnim("Hit", 2.4f);
                SetEye("Eyes_Spin");
                Shake();
                string bonusNote = (applesEarned > 0 || coinsEarned > 0)
                    ? $" (vẫn giữ +{applesEarned} Táo, +{coinsEarned} Xu!)"
                    : string.Empty;
                Speak($"Á! Đụng chướng ngại vật rồi, choáng quá{bonusNote}", 3.5f);
                return;
            }

            if (applesEarned > 0 || coinsEarned > 0)
            {
                PlayAnim("Spin", 2.2f);
                SetEye("Eyes_Happy");
                BurstHearts(10);
                Speak($"Chíp chíp! Lụm được +{applesEarned} Táo và +{coinsEarned} Xu!", 3.2f);
            }
        }

        /// <summary>
        /// Ném quả táo bay vào mỏ chú chim (dùng 1 Táo trong kho hoặc mua 5 Xu) với combo Attack -> Eat.
        /// </summary>
        public bool FeedApple(out bool boughtWithCoin, out string failReason)
        {
            boughtWithCoin = false;
            failReason = string.Empty;
            _isPeeking = false;
            MarkInteracted();
            SetLocomotion(LocomotionMode.None);
            LookAtCamera();

            if (_feedVfx == null)
            {
                _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            }

            if (_feedVfx.IsFeeding)
            {
                failReason = "Pip đang ăn, đợi một chút nhé!";
                return false;
            }

            if (PetStats.Instance != null && !PetStats.Instance.TryManualFeed(out boughtWithCoin, out failReason))
            {
                PlayAnim("Fear", 1.8f);
                SetEye("Eyes_Sad");
                Speak("Hết Táo rồi! Chơi Mini-Game kiếm Táo hoặc Quét AI nhé!", 3.2f);
                return false;
            }

            _isKnockedOut = false;
            _rockHitCount = 0;
            bool usedCoin = boughtWithCoin;
            SetEye("Eyes_Excited");
            _feedVfx.TriggerFeed(
                "apple",
                onEaten: () =>
                {
                    PlayAnim("Eat", 2.3f);
                    SetEye("Eyes_Happy");
                    BurstHearts(8);
                    PetAudioManager.Instance?.PlayEatCrunch();
                    PetAudioManager.Instance?.PlayChirp(excited: true);
                    Speak(usedCoin ? "Chíp! Đã mua 1 Táo (5 Xu), ngon quá!" : "Chíp chíp! Táo giòn ngọt quá!", 3f);
                },
                onApproaching: () =>
                {
                    PlayAnim("Attack", 0.45f);
                    PetAudioManager.Instance?.PlayPeck();
                }
            );

            ScheduleNextAutonomy();
            return true;
        }

        public void FeedApple()
        {
            FeedApple(out _, out _);
        }

        /// <summary>
        /// Ném món ăn/đồ uống 3D bay vào mỏ chim kèm combo Attack -> Eat từ kết quả AI Vision.
        /// </summary>
        public void FeedWithVisionResult(string animationName, string eyeName, string speechMessage, string foodItem = "apple")
        {
            MarkInteracted();
            _isKnockedOut = false;
            _rockHitCount = 0;
            SetLocomotion(LocomotionMode.None);
            LookAtCamera();
            ScheduleNextAutonomy();
            if (_feedVfx == null)
            {
                _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            }

            string animToPlay = string.IsNullOrWhiteSpace(animationName) ? "Eat" : animationName;
            string eyeToShow = string.IsNullOrWhiteSpace(eyeName) ? "Eyes_Excited" : eyeName;
            string speech = string.IsNullOrWhiteSpace(speechMessage) ? "Chíp chíp! Ngon quá đi!" : speechMessage;

            SetEye(eyeToShow);

            if (_feedVfx.IsFeeding)
            {
                PlayAnim(animToPlay, 2.5f);
                BurstHearts(8);
                Speak(speech, 3.5f);
                return;
            }

            _feedVfx.TriggerFeed(
                foodItem,
                onEaten: () =>
                {
                    PlayAnim(animToPlay, 2.5f);
                    SetEye(eyeToShow);
                    BurstHearts(10);
                    PetAudioManager.Instance?.PlayEatCrunch();
                    PetAudioManager.Instance?.PlayChirp(excited: true);
                    Speak(speech, 3.5f);
                },
                onApproaching: () =>
                {
                    PlayAnim("Attack", 0.45f);
                    PetAudioManager.Instance?.PlayPeck();
                }
            );
        }

        /// <summary>
        /// Vị trí tâm mỏ/đầu chim dùng để kiểm tra ném trúng thức ăn 3D từ luồng Quét AI.
        /// </summary>
        public Vector3 GetFoodTargetWorldPosition()
        {
            if (_feedVfx == null)
            {
                _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            }
            return _feedVfx.MouthWorldPosition;
        }

        /// <summary>
        /// Kích hoạt phản ứng khi người chơi vuốt ném trúng món 3D từ Quét AI:
        /// - Đồ ăn (apple/banana/orange/sandwich/cake): Pip ăn ngon và thả tim.
        /// - Chai nước (bottle): Pip bị chọi ngã ngửa.
        /// - Ly nước (cup): Pip bị chọi choáng váng quay cuồng.
        /// </summary>
        public void OnThrownFoodHit(string animationName, string eyeName, string speechMessage, string foodItem = "apple")
        {
            MarkInteracted();
            _isKnockedOut = false;
            _rockHitCount = 0;
            SetLocomotion(LocomotionMode.None);
            LookAtCamera();
            ScheduleNextAutonomy();

            if (_feedVfx == null)
            {
                _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            }

            string normalizedItem = FeedAppleVFX.NormalizeFoodItem(foodItem);
            _feedVfx.EmitCrumbBurstAt(_feedVfx.MouthWorldPosition, normalizedItem, 16);

            if (normalizedItem == "bottle")
            {
                PlayAnim("Death", 3.5f);
                SetEye("Eyes_Dead");
                Shake();
                PetAudioManager.Instance?.PlayHit();
                PetAudioManager.Instance?.PlayKnockout();
                Speak("Á! Chọi chai nước trúng đầu Pip ngã ngửa luôn rồi!", 3.5f);
                return;
            }

            if (normalizedItem == "cup")
            {
                PlayAnim("Hit", 2.5f);
                SetEye("Eyes_Spin");
                Shake();
                PetAudioManager.Instance?.PlayHit();
                Speak("Ối! Chọi cái ly làm Pip choáng váng quay cuồng luôn!", 3.5f);
                return;
            }

            string animToPlay = string.IsNullOrWhiteSpace(animationName) ? "Eat" : animationName;
            string eyeToShow = string.IsNullOrWhiteSpace(eyeName) ? "Eyes_Excited" : eyeName;
            string speech = string.IsNullOrWhiteSpace(speechMessage) ? "Chíp chíp! Ngon quá đi!" : speechMessage;

            PlayAnim(animToPlay, 2.5f);
            SetEye(eyeToShow);
            BurstHearts(10);
            PetAudioManager.Instance?.PlayEatCrunch();
            PetAudioManager.Instance?.PlayChirp(excited: true);
            Speak(speech, 3.5f);
        }

        private void EmitFeedback(string msg)
        {
            if (!string.IsNullOrEmpty(msg))
            {
                OnFeedbackMessage?.Invoke(msg);
            }
        }

        /// <summary>
        /// Chạm vào Quả Táo trên cây cao (trong khu vườn hoặc sân chơi): chim chạy tới dưới bóng quả táo rồi nhảy bật vút lên ăn trực tiếp!
        /// </summary>
        public void ChaseAndJumpEatTreeApple(Vector3 appleWorldPos, Action onAppleBitten, bool isGolden = false)
        {
            if (_isKnockedOut || _autonomyPaused) return;
            MarkInteracted();
            _isPeeking = false;
            SetLocomotion(LocomotionMode.None);
            StopMotionRoutines();
            ScheduleNextAutonomy();

            _chaseRoutine = StartCoroutine(JumpEatTreeAppleRoutine(appleWorldPos, onAppleBitten, isGolden));
        }

        private IEnumerator JumpEatTreeAppleRoutine(Vector3 appleWorldPos, Action onAppleBitten, bool isGolden)
        {
            float baseY = _hasHomePosition ? _homePosition.y : transform.position.y;
            Vector3 underApple = new Vector3(appleWorldPos.x, baseY, appleWorldPos.z);
            float flatDist = Vector3.Distance(new Vector3(transform.position.x, baseY, transform.position.z), underApple);
            float moveSpeed = Mathf.Max(runSpeed * 1.4f, Mathf.Clamp(flatDist * 0.95f, 0.70f, 2.15f));

            LookAtWorldFlat(underApple);
            PlayAnim(flatDist > 0.75f ? "Run" : "Walk", 3.5f, loopAsIdle: true);
            SetEye("Eyes_LookUp");

            float elapsed = 0f;
            while (elapsed < 3.6f && Vector3.Distance(transform.position, underApple) > 0.14f)
            {
                elapsed += Time.deltaTime;
                LookAtWorldFlat(underApple);
                transform.position = Vector3.MoveTowards(transform.position, underApple, moveSpeed * Time.deltaTime);
                PetAudioManager.Instance?.PlayFootstep(fastRun: flatDist > 0.75f);
                yield return null;
            }

            // Nhảy bật / vỗ cánh vút lên đúng độ cao của quả táo trên cành cao (hỗ trợ cả cây lớn 1.5m+ trong khu vườn)
            Vector3 leapStart = transform.position;
            float peakHeight = Mathf.Clamp(appleWorldPos.y - baseY - 0.05f, 0.22f, 1.75f);
            float leapDur = Mathf.Clamp(0.40f + peakHeight * 0.22f, 0.42f, 0.82f);

            PlayAnim(peakHeight > 0.55f ? "Fly" : "Jump", leapDur + 0.15f);
            SetEye("Eyes_Excited");
            PetAudioManager.Instance?.PlayJump(true);
            if (peakHeight > 0.55f) PetAudioManager.Instance?.PlayWingFlap();

            float tAcc = 0f;
            bool bitten = false;
            while (tAcc < leapDur)
            {
                tAcc += Time.deltaTime;
                float t = Mathf.Clamp01(tAcc / leapDur);
                Vector3 p = Vector3.Lerp(leapStart, underApple, t);
                p.y = baseY + Mathf.Sin(t * Mathf.PI) * peakHeight;
                transform.position = p;

                if (!bitten && t >= 0.48f)
                {
                    bitten = true;
                    onAppleBitten?.Invoke();
                    _feedVfx?.EmitCrumbBurstAt(appleWorldPos, "apple", 12);
                    PlayAnim("Attack", 0.40f);
                    PetAudioManager.Instance?.PlayPeck();
                }
                yield return null;
            }

            transform.position = underApple;
            if (_isInPortal)
            {
                _homePosition = underApple;
                _hasHomePosition = true;
            }
            LookAtCamera();
            PlayAnim("Eat", 2.0f);
            SetEye("Eyes_Happy");
            BurstHearts(10);
            PetAudioManager.Instance?.PlayEatCrunch();
            PetAudioManager.Instance?.PlayPickup(rare: isGolden);

            if (isGolden)
            {
                PetStats.Instance?.ApplyForageOrPlayReward(15, 5, 0, 1, "portal_apple", "golden_apple");
                Speak("Măm măm! Pip nhảy vút lên hái Táo Vàng thơm ngọt (+15 No, +1 Táo)!", 3.2f);
                EmitFeedback("Cây Táo Vàng: Pip nhảy lên ăn +15 Độ no, +1 Táo vào kho, +5 Vui vẻ!");
            }
            else
            {
                bool isFull = PetStats.Instance != null && PetStats.Instance.Hunger >= 95;
                if (isFull)
                {
                    PetStats.Instance?.ApplyForageOrPlayReward(0, 4, 0, 1, "portal_apple", "red_apple_stored");
                    Speak("No căng rồi! Pip nhảy lên hái cất +1 Táo Đỏ vào kho!", 3.2f);
                    EmitFeedback("Cây Táo Đỏ: Pip đã no nên cất +1 Táo vào kho, +4 Vui vẻ!");
                }
                else
                {
                    PetStats.Instance?.ApplyForageOrPlayReward(12, 4, 0, 0, "portal_apple", "red_apple_eaten");
                    Speak("Chíp chíp! Tự nhảy lên cành cao ăn táo đỏ giòn ngọt quá!", 3.2f);
                    EmitFeedback("Cây Táo Đỏ: Pip nhảy lên ăn +12 Độ no, +4 Vui vẻ!");
                }
            }

            yield return new WaitForSeconds(0.55f);
            _chaseRoutine = null;
        }

        /// <summary>
        /// Chạm vào Quả Táo trên cây AR: táo bay cong Bezier thẳng vào mỏ chim (tương thích ngược).
        /// </summary>
        public void EatAppleFromWorld(Vector3 appleWorldPos)
        {
            MarkInteracted();
            SetLocomotion(LocomotionMode.None);
            ScheduleNextAutonomy();

            if (_feedVfx == null) _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            if (_feedVfx.IsFeeding) return;

            LookAtWorldFlat(appleWorldPos);
            SetEye("Eyes_Excited");

            bool isFull = PetStats.Instance != null && PetStats.Instance.Hunger >= 95;
            _feedVfx.TriggerFeedFromWorld(
                appleWorldPos,
                "apple",
                onEaten: () =>
                {
                    LookAtCamera();
                    PlayAnim("Eat", 2.2f);
                    SetEye("Eyes_Happy");
                    BurstHearts(10);
                    PetAudioManager.Instance?.PlayEatCrunch();
                    PetAudioManager.Instance?.PlayPickup(false);
                    if (isFull)
                    {
                        PetStats.Instance?.ApplyForageOrPlayReward(0, 3, 2, 1, "forage", "tree_apple_stored");
                        Speak("No căng rồi! Pip cất +1 Táo vào kho (+2 Xu) nhé!", 3.2f);
                        EmitFeedback("Hái Táo trên cây: +1 Táo vào kho, +2 Xu, +3 Vui vẻ!");
                    }
                    else
                    {
                        PetStats.Instance?.ApplyForageOrPlayReward(10, 3, 2, 0, "forage", "tree_apple_eaten");
                        Speak("Chíp chíp! Táo tươi trên cây ngọt quá!", 3.0f);
                        EmitFeedback("Hái Táo trên cây: +10 Độ no, +2 Xu, +3 Vui vẻ!");
                    }
                },
                onApproaching: () =>
                {
                    PlayAnim("Attack", 0.45f);
                    PetAudioManager.Instance?.PlayPeck();
                }
            );
        }

        /// <summary>
        /// Chạm vào Con Đom Đóm đang bay trên không: chim chạy Run tới dưới bóng rồi bật bay lên mổ (Fly + Attack).
        /// </summary>
        public void ChaseAndLeapCatchFirefly(Vector3 fireflyWorldPos, Action onCaught)
        {
            if (_isKnockedOut || _autonomyPaused) return;
            MarkInteracted();
            _isPeeking = false;
            SetLocomotion(LocomotionMode.None);
            StopMotionRoutines();
            ScheduleNextAutonomy();

            _chaseRoutine = StartCoroutine(LeapCatchFireflyRoutine(fireflyWorldPos, onCaught));
        }

        private IEnumerator LeapCatchFireflyRoutine(Vector3 fireflyWorldPos, Action onCaught)
        {
            float baseY = _hasHomePosition ? _homePosition.y : transform.position.y;
            Vector3 groundDest = new Vector3(fireflyWorldPos.x, baseY, fireflyWorldPos.z);
            float flatDist = Vector3.Distance(new Vector3(transform.position.x, baseY, transform.position.z), groundDest);
            float moveSpeed = Mathf.Max(runSpeed * 1.4f, Mathf.Clamp(flatDist * 0.95f, 0.70f, 2.15f));

            LookAtWorldFlat(groundDest);
            PlayAnim(flatDist > 0.75f ? "Run" : "Walk", 3.5f, loopAsIdle: true);
            SetEye("Eyes_LookUp");

            float elapsed = 0f;
            while (elapsed < 3.6f && Vector3.Distance(transform.position, groundDest) > 0.14f)
            {
                elapsed += Time.deltaTime;
                LookAtWorldFlat(groundDest);
                transform.position = Vector3.MoveTowards(transform.position, groundDest, moveSpeed * Time.deltaTime);
                PetAudioManager.Instance?.PlayFootstep(fastRun: flatDist > 0.75f);
                yield return null;
            }

            // Nhảy bật lên không trung đớp đom đóm trên cụm hoa cao!
            Vector3 leapStart = transform.position;
            float peakHeight = Mathf.Clamp(fireflyWorldPos.y - baseY, 0.22f, 1.55f);
            float leapDur = Mathf.Clamp(0.32f + peakHeight * 0.22f, 0.34f, 0.72f);
            PlayAnim("Fly", leapDur + 0.12f);
            SetEye("Eyes_Excited");
            PetAudioManager.Instance?.PlayJump(true);

            float tAcc = 0f;
            bool attacked = false;
            while (tAcc < leapDur)
            {
                tAcc += Time.deltaTime;
                float t = Mathf.Clamp01(tAcc / leapDur);
                Vector3 p = Vector3.Lerp(leapStart, groundDest, t);
                p.y = baseY + Mathf.Sin(t * Mathf.PI) * peakHeight;
                transform.position = p;

                if (!attacked && t >= 0.48f)
                {
                    attacked = true;
                    onCaught?.Invoke();
                    PlayAnim("Attack", 0.40f);
                    PetAudioManager.Instance?.PlayPeck();
                }
                yield return null;
            }

            transform.position = groundDest;
            if (_isInPortal)
            {
                _homePosition = groundDest;
                _hasHomePosition = true;
            }
            BurstHearts(10);
            PetAudioManager.Instance?.PlayPickup(rare: true);
            PetStats.Instance?.ApplyForageOrPlayReward(0, 6, 0, 0, "portal_firefly", "flower_firefly");
            PlayAnim("Bounce", 1.1f);
            SetEye("Eyes_Happy");
            Speak("Chíp! Nhảy đớp trúng đom đóm trên khóm hoa rồi (+6 Vui vẻ)!", 2.8f);
            EmitFeedback("Đom Đóm Hoa: Pip nhảy lên bắt đom đóm cực vui (+6 Vui vẻ)!");

            yield return new WaitForSeconds(0.45f);
            LookAtCamera();
            _chaseRoutine = null;
        }

        /// <summary>
        /// Chạm vào Con Bọ trên bàn AR: chim chạy Run tới mổ bắt (Attack) và kiếm Xu.
        /// </summary>
        public void ChaseAndCatchBug(Vector3 bugWorldPos, Action onCaught)
        {
            MarkInteracted();
            SetLocomotion(LocomotionMode.None);
            ScheduleNextAutonomy();

            if (_chaseRoutine != null) StopCoroutine(_chaseRoutine);
            _chaseRoutine = StartCoroutine(ChaseToPointRoutine(bugWorldPos, 0.11f, () =>
            {
                onCaught?.Invoke();
                PlayAnim("Attack", 0.7f);
                SetEye("Eyes_Excited");
                BurstHearts(8);
                PetAudioManager.Instance?.PlayPeck();
                PetAudioManager.Instance?.PlaySuccessChime();
                PetStats.Instance?.ApplyForageOrPlayReward(3, 4, 3, 0, "forage", "wild_bug");
                Speak("Chíp! Bắt được con bọ rồi (+3 Xu)!", 2.8f);
                EmitFeedback("Bắt Bọ thành công: +3 Xu, +4 Vui vẻ, +3 Độ no!");
            }));
        }

        /// <summary>
        /// Chạm vào Quả Bóng 3D: chim chạy Run đuổi theo sút bóng (Attack) rồi nhảy mừng.
        /// </summary>
        public void ChaseAndKickBall(Vector3 ballWorldPos, Action onKicked)
        {
            if (_isKnockedOut || _autonomyPaused) return;
            MarkInteracted();
            _isPeeking = false;
            SetLocomotion(LocomotionMode.None);
            StopMotionRoutines();
            ScheduleNextAutonomy();

            _chaseRoutine = StartCoroutine(ChaseToPointRoutine(ballWorldPos, 0.16f, () =>
            {
                PlayAnim("Attack", 0.65f);
                SetEye("Eyes_Happy");
                BurstHearts(8);
                PetAudioManager.Instance?.PlayBallKick();
                onKicked?.Invoke();
                PetStats.Instance?.ApplyForageOrPlayReward(0, 6, 0, 0, "portal_ball", "kick_ball");
                Speak("Chíp chíp! Sút bóng lăn trên bãi cỏ vui quá (+6 Vui vẻ)!", 2.6f);
                EmitFeedback("Quả Bóng Khu Vườn: Pip chạy tới sút bóng (+6 Vui vẻ)!");
            }));
        }

        private IEnumerator ChaseToPointRoutine(Vector3 targetWorldPos, float stopDist, Action onArrived)
        {
            float baseY = _hasHomePosition ? _homePosition.y : transform.position.y;
            Vector3 dest = new Vector3(targetWorldPos.x, baseY, targetWorldPos.z);
            float flatDist = Vector3.Distance(new Vector3(transform.position.x, baseY, transform.position.z), dest);
            float moveSpeed = Mathf.Max(runSpeed * 1.35f, Mathf.Clamp(flatDist * 0.95f, 0.68f, 2.15f));

            LookAtWorldFlat(dest);
            PlayAnim(flatDist > 0.75f ? "Run" : "Walk", 3.5f, loopAsIdle: true);
            SetEye("Eyes_Excited");

            float elapsed = 0f;
            while (elapsed < 3.6f && Vector3.Distance(transform.position, dest) > stopDist)
            {
                elapsed += Time.deltaTime;
                LookAtWorldFlat(dest);
                transform.position = Vector3.MoveTowards(transform.position, dest, moveSpeed * Time.deltaTime);
                PetAudioManager.Instance?.PlayFootstep(fastRun: flatDist > 0.75f);
                yield return null;
            }

            if (_isInPortal)
            {
                _homePosition = transform.position;
                _hasHomePosition = true;
            }

            onArrived?.Invoke();
            yield return new WaitForSeconds(0.45f);
            LookAtCamera();
            _chaseRoutine = null;
        }

        /// <summary>
        /// Bấm xuống mặt đất / bãi cỏ: Pip đi bộ hoặc chạy lại đúng vị trí vừa bấm (thay cho cơ chế lắc máy cũ).
        /// </summary>
        public void WalkOrRunToPoint(Vector3 targetWorldPos)
        {
            if (_isKnockedOut || _autonomyPaused) return;
            MarkInteracted();
            _isPeeking = false;
            SetLocomotion(LocomotionMode.None);
            StopMotionRoutines();
            ScheduleNextAutonomy();

            float baseY = _hasHomePosition ? _homePosition.y : transform.position.y;
            Vector3 dest = new Vector3(targetWorldPos.x, baseY, targetWorldPos.z);
            _comeHereRoutine = StartCoroutine(WalkOrRunToPointRoutine(dest));
        }

        private IEnumerator WalkOrRunToPointRoutine(Vector3 dest)
        {
            float dist = Vector3.Distance(transform.position, dest);
            if (dist < 0.06f)
            {
                LookAtCamera();
                _comeHereRoutine = null;
                yield break;
            }

            bool useRun = dist >= 0.85f;
            float speed = useRun
                ? Mathf.Clamp(dist * 0.92f, 0.75f, 2.05f)
                : Mathf.Max(walkSpeed * 2.4f, 0.44f);

            LookAtWorldFlat(dest);
            PlayAnim(useRun ? "Run" : "Walk", 4.0f, loopAsIdle: true);
            SetEye(useRun ? "Eyes_Excited" : "Eyes_Happy");
            PetAudioManager.Instance?.PlayChirp(excited: false);

            float elapsed = 0f;
            while (elapsed < 3.8f && Vector3.Distance(transform.position, dest) > 0.04f)
            {
                elapsed += Time.deltaTime;
                LookAtWorldFlat(dest);
                transform.position = Vector3.MoveTowards(transform.position, dest, speed * Time.deltaTime);
                PetAudioManager.Instance?.PlayFootstep(fastRun: useRun);
                yield return null;
            }

            transform.position = dest;
            if (_isInPortal)
            {
                _homePosition = dest;
                _hasHomePosition = true;
            }
            else
            {
                SetHomePosition(dest);
            }

            LookAtCamera();
            PlayAnim("Bounce", 1.1f);
            SetEye("Eyes_Happy");
            BurstHearts(6);
            Speak("Chíp! Pip đi tới chỗ bạn gọi rồi nè!", 2.2f);
            ScheduleNextAutonomy();
            _comeHereRoutine = null;
        }

        private void LookAtWorldFlat(Vector3 worldTarget)
        {
            Vector3 dir = worldTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0005f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        /// <summary>
        /// Gọi chim bay / nhảy lò cò từ xa lại gần mép bàn trước mặt người chơi (Come Here).
        /// </summary>
        public void ComeHereTo(Vector3 targetWorldPos)
        {
            if (_isKnockedOut || _autonomyPaused) return;

            MarkInteracted();
            _isPeeking = false;
            SetLocomotion(LocomotionMode.None);

            float tableY = _hasHomePosition ? _homePosition.y : transform.position.y;
            Vector3 dest = new Vector3(targetWorldPos.x, tableY, targetWorldPos.z);

            if (_comeHereRoutine != null) StopCoroutine(_comeHereRoutine);
            _comeHereRoutine = StartCoroutine(ComeHereRoutine(dest));
        }

        private IEnumerator ComeHereRoutine(Vector3 dest)
        {
            Vector3 start = transform.position;
            float dist = Vector3.Distance(start, dest);
            if (dist < 0.15f)
            {
                _comeHereRoutine = null;
                yield break;
            }

            LookAtWorldFlat(dest);
            PlayAnim("Fly", 3.0f, loopAsIdle: true);
            SetEye("Eyes_Excited");
            PetAudioManager.Instance?.PlayWingFlap();
            PetAudioManager.Instance?.PlayChirp(excited: true);

            float duration = Mathf.Clamp(dist / 0.85f, 0.55f, 1.8f);
            float arcPeak = Mathf.Clamp(dist * 0.14f, 0.08f, 0.22f);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 pos = Vector3.Lerp(start, dest, t);
                pos.y = dest.y + Mathf.Sin(t * Mathf.PI) * arcPeak;
                transform.position = pos;
                yield return null;
            }

            transform.position = dest;
            SetHomePosition(dest);
            LookAtCamera();
            PlayAnim("Jump", 1.4f);
            SetEye("Eyes_Happy");
            BurstHearts(10);
            PetAudioManager.Instance?.PlayJump(false);
            Speak("Chíp chíp! Pip bay lại gần bạn đây!", 2.8f);
            EmitFeedback("Gọi chim lại gần: Pip đã bay tới trước mặt bạn!");
            ScheduleNextAutonomy();
            _comeHereRoutine = null;
        }

        public void EnterPortalMode(Vector3 insideWorldPos, bool flyImmediately)
        {
            if (!_isInPortal)
            {
                _outsideHomePosition = _hasHomePosition ? _homePosition : transform.position;
                _hasOutsideHome = true;
            }

            _isInPortal = true;
            _isPeeking = false;
            MarkInteracted();
            SetLocomotion(LocomotionMode.None);
            _playground?.SetPlaygroundVisible(false);
            _homePosition = insideWorldPos;
            _hasHomePosition = true;

            if (flyImmediately)
            {
                MovePortalSpot(insideWorldPos);
            }
        }

        public void MovePortalSpot(Vector3 insideWorldPos)
        {
            if (!_isInPortal) return;
            _homePosition = insideWorldPos;
            _hasHomePosition = true;
            StopMotionRoutines();
            _comeHereRoutine = StartCoroutine(FlyToPortalSpotRoutine(
                insideWorldPos,
                "Bounce",
                "Eyes_Happy",
                "Chíp chíp! Khu rừng trong cổng đẹp quá bạn ơi!"
            ));
        }

        public void ExitPortalMode()
        {
            if (!_isInPortal) return;

            _isInPortal = false;
            _isPeeking = false;
            MarkInteracted();
            SetLocomotion(LocomotionMode.None);
            _playground?.SetPlaygroundVisible(!_autonomyPaused);

            if (_hasOutsideHome)
            {
                _homePosition = _outsideHomePosition;
                _hasHomePosition = true;
                StopMotionRoutines();
                _comeHereRoutine = StartCoroutine(FlyToPortalSpotRoutine(
                    _outsideHomePosition,
                    "Jump",
                    "Eyes_Happy",
                    "Chíp! Pip quay lại góc bàn quen rồi nè!"
                ));
            }
        }

        public void InteractAtPortalSpot(Vector3 spotWorldPos, string finishAnim, string finishEye, string speech)
        {
            if (_isKnockedOut || _autonomyPaused) return;
            MarkInteracted();
            _isPeeking = false;
            SetLocomotion(LocomotionMode.None);
            StopMotionRoutines();
            _chaseRoutine = StartCoroutine(ChaseToPointRoutine(spotWorldPos, 0.10f, () =>
            {
                LookAtCamera();
                PlayAnim(finishAnim, 1.8f);
                SetEye(finishEye);
                BurstHearts(10);
                PetAudioManager.Instance?.PlayChirp(excited: true);
                if (!string.IsNullOrEmpty(speech)) Speak(speech, 3.0f);
                ScheduleNextAutonomy();
            }));
        }

        /// <summary>
        /// Bay dẫn đường phía trước mặt người chơi khi tiếp tục đi bộ trong rừng AR Portal.
        /// </summary>
        public void FlyGuideAhead(Vector3 destWorldPos)
        {
            if (!_isInPortal || _isKnockedOut || _autonomyPaused) return;
            MarkInteracted();
            SetLocomotion(LocomotionMode.None);
            _homePosition = destWorldPos;
            _hasHomePosition = true;
            StopMotionRoutines();
            _comeHereRoutine = StartCoroutine(FlyToPortalSpotRoutine(destWorldPos, "Idle_A", "Eyes_Happy", speech: null, silentBurst: true));
        }

        /// <summary>
        /// Đồng bộ vị trí khu vực chim ngoài cổng khi người dùng chuyển giữa cỡ Sàn 1:1 và Bàn Mini.
        /// </summary>
        public void RelocateOutsideHome(Vector3 outsidePos)
        {
            _outsideHomePosition = outsidePos;
            _hasOutsideHome = true;
            if (!_isInPortal)
            {
                transform.position = outsidePos;
                SetHomePosition(outsidePos);
                LookAtCamera();
            }
        }

        private IEnumerator FlyToPortalSpotRoutine(Vector3 dest, string finishAnim, string finishEye, string speech, bool silentBurst = false)
        {
            Vector3 start = transform.position;
            float dist = Vector3.Distance(start, dest);

            if (dist >= 0.08f)
            {
                LookAtWorldFlat(dest);
                PlayAnim("Fly", 2.5f, loopAsIdle: true);
                SetEye("Eyes_Excited");
                PetAudioManager.Instance?.PlayWingFlap();

                float duration = Mathf.Clamp(dist / 1.45f, 0.32f, 1.05f);
                float arcPeak = Mathf.Clamp(dist * 0.14f, 0.06f, 0.24f);
                float elapsed = 0f;

                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    Vector3 p = Vector3.Lerp(start, dest, t);
                    p.y = dest.y + Mathf.Sin(t * Mathf.PI) * arcPeak;
                    transform.position = p;
                    yield return null;
                }
            }

            transform.position = dest;
            LookAtCamera();
            PlayAnim(finishAnim, 1.6f, loopAsIdle: finishAnim == "Idle_A");
            SetEye(finishEye);
            if (!silentBurst)
            {
                BurstHearts(10);
                PetAudioManager.Instance?.PlayChirp(excited: true);
            }
            if (!string.IsNullOrEmpty(speech)) Speak(speech, 3.0f);
            ScheduleNextAutonomy();
            _comeHereRoutine = null;
        }

        private void CheckCameraDistanceAndShake()
        {
            if (_camTransform == null && Camera.main != null)
            {
                _camTransform = Camera.main.transform;
            }
            if (_camTransform == null || _isKnockedOut) return;

            if (_isInPortal || _playground == null) return;

            Vector3 camPos = _camTransform.position;
            float dist = Vector3.Distance(camPos, transform.position);

            // Peek-a-Boo (chỉ bật khi sân chơi ngoài cổng có cây để ló đầu)
            if (!_isPeeking && dist >= 0.52f)
            {
                _wasOutsidePeekZone = true;
            }

            if (_isPeeking)
            {
                // Khi đang ló đầu sau cây thì luôn hướng mắt nhìn tò mò về camera
                if (_comeHereRoutine == null)
                {
                    LookAtCamera();
                }
                return;
            }

            if (_wasOutsidePeekZone && Time.time >= _peekCooldownUntil && !IsBusy && _locomotionMode == LocomotionMode.None)
            {
                if (dist < peekTriggerDistance && dist > 0.05f)
                {
                    StartPeekABoo(camPos);
                }
            }
        }

        private void StartPeekABoo(Vector3 camPos)
        {
            _isPeeking = true;
            _wasOutsidePeekZone = false;
            _peekCooldownUntil = Time.time + 5.0f;
            MarkInteracted();

            float tableY = _hasHomePosition ? _homePosition.y : transform.position.y;
            Vector3 hidePos;
            if (_playground == null || !_playground.TryGetHideBehindTreePosition(camPos, out hidePos))
            {
                Vector3 away = transform.position - camPos;
                away.y = 0f;
                if (away.sqrMagnitude < 0.001f) away = Vector3.back;
                away.Normalize();
                hidePos = new Vector3(transform.position.x + away.x * 0.24f, tableY, transform.position.z + away.z * 0.24f);
            }

            if (_comeHereRoutine != null) StopCoroutine(_comeHereRoutine);
            _comeHereRoutine = StartCoroutine(PeekHideRoutine(hidePos));
        }

        private IEnumerator PeekHideRoutine(Vector3 hidePos)
        {
            // Pha 1: Kề sát quá đột ngột -> Pip choáng váng, mắt xoáy, rung nhẹ
            LookAtCamera();
            PlayAnim("Hit", 0.65f);
            SetEye("Eyes_Spin");
            Shake();
            PetAudioManager.Instance?.PlayHit();
            Speak("Á! Kề sát quá làm Pip choáng váng luôn!", 2.4f);
            EmitFeedback("Bạn kề quá sát! Pip bị choáng rồi lùi ra sau cây...");

            yield return new WaitForSeconds(0.62f);

            // Pha 2: Giật mình nhảy lùi ra sau thân cây & ló đầu ra ngoài
            PlayAnim("Fear", 0.45f);
            SetEye("Eyes_Shrink");
            PetAudioManager.Instance?.PlayFear();

            Vector3 start = transform.position;
            float elapsed = 0f;
            float duration = 0.42f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 p = Vector3.Lerp(start, hidePos, t);
                p.y = hidePos.y + Mathf.Sin(t * Mathf.PI) * 0.08f;
                transform.position = p;
                yield return null;
            }

            transform.position = hidePos;
            LookAtCamera();
            PlayAnim("Idle_C", 10f, loopAsIdle: true);
            SetEye("Eyes_LookOut");
            Speak("Pip đang ló đầu sau cây nè... chạm vào Pip đi!", 4.2f);
            EmitFeedback("Pip đang ló đầu sau cây! Hãy bấm vào Pip để gọi Pip đi ra nhé.");
            _comeHereRoutine = null;
        }

        private void ExitPeekABoo()
        {
            _isPeeking = false;
            _peekCooldownUntil = Time.time + 5.0f;
            MarkInteracted();

            Vector3 camPos = _camTransform != null ? _camTransform.position : transform.position + Vector3.forward;
            Vector3 exitPos;
            if (_playground == null || !_playground.TryGetBesideTreePosition(camPos, out exitPos))
            {
                exitPos = _hasHomePosition ? _homePosition : transform.position;
            }

            if (_comeHereRoutine != null) StopCoroutine(_comeHereRoutine);
            _comeHereRoutine = StartCoroutine(PeekExitRoutine(exitPos));
        }

        private IEnumerator PeekExitRoutine(Vector3 returnPos)
        {
            Vector3 start = transform.position;
            LookAtWorldFlat(returnPos);
            PlayAnim("Walk", 0.8f);
            PetAudioManager.Instance?.PlayJump(false);

            float elapsed = 0f;
            float duration = 0.42f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 p = Vector3.Lerp(start, returnPos, t);
                p.y = returnPos.y + Mathf.Sin(t * Mathf.PI) * 0.04f;
                transform.position = p;
                yield return null;
            }

            transform.position = returnPos;
            LookAtCamera();
            PlayAnim("Bounce", 1.8f);
            SetEye("Eyes_Happy");
            BurstHearts(10);
            PetAudioManager.Instance?.PlayChirp(excited: true);
            PetStats.Instance?.ApplyForageOrPlayReward(0, 4, 0, 0, "play", "peekaboo");
            Speak("Ú òa! Bạn tìm thấy Pip rồi nhé!", 2.8f);
            EmitFeedback("Tìm thấy Pip! Pip đã bước ra ngang hàng với cây (+4 Vui vẻ).");
            ScheduleNextAutonomy();
            _comeHereRoutine = null;
        }

        /// <summary>
        /// Chiếu Đom Đóm / Đốm Sáng 3D bay cao hơn chim khi người chơi chạm giữ & rê trên mặt bàn AR.
        /// Chim sẽ dõi theo, chạy đuổi rồi bật nhảy/bay lên mổ bắt kiếm Xu & Vui vẻ.
        /// </summary>
        public void UpdateFireflyChase(Vector3 planeHitWorldPos)
        {
            if (_isKnockedOut || _autonomyPaused) return;
            if (_feedVfx != null && _feedVfx.IsFeeding) return;

            MarkInteracted();
            _isPeeking = false;
            if (_locomotionMode != LocomotionMode.None)
            {
                SetLocomotion(LocomotionMode.None);
            }

            float tableY = _hasHomePosition ? _homePosition.y : transform.position.y;
            Vector3 flatTarget = new Vector3(planeHitWorldPos.x, tableY, planeHitWorldPos.z);

            // Giữ đom đóm trong phạm vi an toàn quanh sân chơi bàn AR (0.85m)
            if (_hasHomePosition)
            {
                Vector3 offset = flatTarget - _homePosition;
                offset.y = 0f;
                if (offset.magnitude > 0.85f)
                {
                    flatTarget = _homePosition + offset.normalized * 0.85f;
                }
            }

            _fireflyWorldPos = new Vector3(flatTarget.x, tableY + 0.22f, flatTarget.z);
            _isFireflyActive = true;

            bool showOrb = Time.time >= _fireflyCatchCooldownUntil;
            _playground?.SetFireflyTarget(_fireflyWorldPos, showOrb);

            if (_fireflyRoutine == null)
            {
                _fireflyRoutine = StartCoroutine(FireflyChaseLoopRoutine());
            }
        }

        public void StopFireflyChase()
        {
            _isFireflyActive = false;
            _playground?.SetFireflyTarget(Vector3.zero, false);

            if (_fireflyRoutine != null)
            {
                StopCoroutine(_fireflyRoutine);
                _fireflyRoutine = null;
            }

            if (_hasHomePosition)
            {
                Vector3 pos = transform.position;
                pos.y = _homePosition.y;
                transform.position = pos;
            }

            LookAtCamera();
            if (!_isKnockedOut)
            {
                PetStats.Instance?.SyncPetIdleExpression();
            }
            ScheduleNextAutonomy();
        }

        private IEnumerator FireflyChaseLoopRoutine()
        {
            float tableY = _hasHomePosition ? _homePosition.y : transform.position.y;
            PlayAnim("Run", 10f, loopAsIdle: true);
            SetEye("Eyes_LookUp");

            while (_isFireflyActive)
            {
                if (Time.time < _fireflyCatchCooldownUntil)
                {
                    yield return null;
                    continue;
                }

                _playground?.SetFireflyTarget(_fireflyWorldPos, true);
                Vector3 groundDest = new Vector3(_fireflyWorldPos.x, tableY, _fireflyWorldPos.z);
                float distXZ = Vector3.Distance(new Vector3(transform.position.x, tableY, transform.position.z), groundDest);

                LookAtWorldFlat(groundDest);

                if (distXZ > 0.16f)
                {
                    PlayAnim("Run", 2f, loopAsIdle: true);
                    SetEye("Eyes_LookUp");
                    transform.position = Vector3.MoveTowards(transform.position, groundDest, runSpeed * 1.25f * Time.deltaTime);
                    PetAudioManager.Instance?.PlayFootstep(fastRun: true);
                    yield return null;
                    continue;
                }

                // Đã vào tầm -> bật nhảy / vỗ cánh bay lên mổ đom đóm trên không!
                Vector3 leapStart = transform.position;
                PlayAnim("Fly", 0.55f);
                SetEye("Eyes_Excited");
                PetAudioManager.Instance?.PlayJump(true);

                float leapDur = 0.26f;
                float elapsed = 0f;
                bool attackedAtPeak = false;
                while (elapsed < leapDur && _isFireflyActive)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / leapDur);
                    Vector3 p = Vector3.Lerp(leapStart, groundDest, t);
                    p.y = tableY + Mathf.Sin(t * Mathf.PI) * 0.19f;
                    transform.position = p;

                    if (!attackedAtPeak && t >= 0.48f)
                    {
                        attackedAtPeak = true;
                        PlayAnim("Attack", 0.35f);
                        PetAudioManager.Instance?.PlayPeck();
                    }
                    yield return null;
                }

                Vector3 landPos = groundDest;
                landPos.y = tableY;
                transform.position = landPos;

                if (_isFireflyActive)
                {
                    _playground?.SetFireflyTarget(Vector3.zero, false);
                    _playground?.BurstFireflyCatch(_fireflyWorldPos);
                    BurstHearts(10);
                    PetAudioManager.Instance?.PlayPickup(rare: true);
                    PetStats.Instance?.ApplyForageOrPlayReward(-2, 4, 2, 0, "play", "firefly_chase");
                    Speak("Chíp! Đớp trúng đom đóm rồi (+2 Xu)!", 2.4f);
                    EmitFeedback("Bắt Đom Đóm AR: +2 Xu, +4 Vui vẻ, -2 Độ no!");
                    _fireflyCatchCooldownUntil = Time.time + 0.85f;
                    PlayAnim("Bounce", 0.65f);
                    SetEye("Eyes_Happy");
                    yield return new WaitForSeconds(0.55f);
                }
            }

            _fireflyRoutine = null;
        }

        public void Speak(string text, float duration = 3.5f)
        {
            if (speechBubble != null)
            {
                speechBubble.Show(text, duration);
            }
        }

        /// <summary>
        /// Rung nhẹ khi chú chim buồn hoặc sợ
        /// </summary>
        public void Shake()
        {
            if (_shakeRoutine != null) StopCoroutine(_shakeRoutine);
            _shakeRoutine = StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            Vector3 origin = transform.localPosition;
            float elapsed = 0f;
            while (elapsed < 0.35f)
            {
                elapsed += Time.deltaTime;
                float offset = Mathf.Sin(elapsed * 50f) * 0.015f;
                transform.localPosition = origin + new Vector3(offset, 0f, 0f);
                yield return null;
            }
            transform.localPosition = origin;
        }
    }
}
