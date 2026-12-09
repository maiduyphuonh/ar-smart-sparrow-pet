using System.Collections;
using ARSmartPet.Pet;
using ARSmartPet.UI;
using UnityEngine;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Bộ điều khiển trung tâm trên chú chim sẻ Sparrow 3D.
    /// Tự động gắn Collider, xử lý Animation, Biểu cảm mắt, Vuốt ve và Bắn tim.
    /// </summary>
    [RequireComponent(typeof(PetAnimationStateMachine))]
    [RequireComponent(typeof(FaceShapekeyController))]
    public class ARPetController : MonoBehaviour
    {
        public static ARPetController Instance { get; private set; }

        [Header("Effects & UI")]
        [SerializeField] private ParticleSystem heartParticles;
        [SerializeField] private SpeechBubbleUI speechBubble;

        private PetAnimationStateMachine _animMachine;
        private FaceShapekeyController _faceController;
        private FeedAppleVFX _feedVfx;
        private Transform _camTransform;
        private Coroutine _shakeRoutine;

        public bool IsBusy =>
            (_feedVfx != null && _feedVfx.IsFeeding) ||
            (_animMachine != null && _animMachine.IsPlayingAction);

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
        }

        private void OnEnable()
        {
            if (_animMachine != null)
            {
                _animMachine.OnAnimFinished += HandleAnimFinished;
            }
        }

        private void OnDisable()
        {
            if (_animMachine != null)
            {
                _animMachine.OnAnimFinished -= HandleAnimFinished;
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
            PetStats.Instance?.SyncPetIdleExpression();
        }

        private void EnsureVisualDecorations()
        {
            if (GetComponent<PetAuraRing>() == null)
            {
                gameObject.AddComponent<PetAuraRing>();
            }
            if (GetComponent<PetDioramaDecorator>() == null)
            {
                gameObject.AddComponent<PetDioramaDecorator>();
            }
            _feedVfx = GetComponent<FeedAppleVFX>();
            if (_feedVfx == null)
            {
                _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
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

        /// <summary>
        /// Gọi khi người dùng chạm/vuốt ve trực tiếp lên chú chim trên màn hình AR
        /// </summary>
        public void OnPetted()
        {
            LookAtCamera();
            PlayAnim("Clicked", 1.8f);
            SetEye("Eyes_Happy");
            BurstHearts(8);
            Speak("Chíp chíp! Thích quá bạn ơi!", 2.5f);
            PetStats.Instance?.ApplyPetting();
        }

        public void BurstHearts(int count = 8)
        {
            if (heartParticles != null)
            {
                heartParticles.Emit(count);
            }
        }

        /// <summary>
        /// Ném quả táo bay vào mỏ chú chim và kích hoạt hoạt ảnh ăn mừng
        /// </summary>
        public void FeedApple()
        {
            LookAtCamera();
            if (_feedVfx == null)
            {
                _feedVfx = gameObject.AddComponent<FeedAppleVFX>();
            }

            if (_feedVfx.IsFeeding)
            {
                return;
            }

            SetEye("Eyes_Excited");
            _feedVfx.TriggerFeed(() =>
            {
                PlayAnim("Eat", 2.5f);
                SetEye("Eyes_Happy");
                BurstHearts(8);
                Speak("Chíp chíp! Táo giòn ngọt quá!", 3f);
                PetStats.Instance?.ApplyManualFeed();
            });
        }

        /// <summary>
        /// Ném món ăn/đồ uống 3D bay vào mỏ chim kèm animation, biểu cảm mắt và lời thoại từ kết quả AI Vision.
        /// Nếu món trước đang bay thì vẫn phát phản hồi ngay để không bỏ lỡ kết quả nhận diện.
        /// </summary>
        public void FeedWithVisionResult(string animationName, string eyeName, string speechMessage, string foodItem = "apple")
        {
            LookAtCamera();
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

            _feedVfx.TriggerFeed(foodItem, () =>
            {
                PlayAnim(animToPlay, 2.5f);
                SetEye(eyeToShow);
                BurstHearts(10);
                Speak(speech, 3.5f);
            });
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
