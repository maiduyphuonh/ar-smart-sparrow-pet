using System;
using System.Collections;
using System.Collections.Generic;
using ARSmartPet.Core;
using UnityEngine;

namespace ARSmartPet.AR
{
    public enum TableInteractKind
    {
        TreeApple,
        Bug,
        ToyBall,
        WildFirefly
    }

    /// <summary>
    /// Đánh dấu các vật thể 3D tương tác trực tiếp trên bàn AR (Táo trên cây, Bọ, Quả Bóng, Đom Đóm).
    /// </summary>
    public class ARTableInteractable : MonoBehaviour
    {
        public TableInteractKind Kind { get; private set; }
        private Action<ARTableInteractable> _onTap;

        public void Setup(TableInteractKind kind, Action<ARTableInteractable> onTap)
        {
            Kind = kind;
            _onTap = onTap;
        }

        public void TriggerTap()
        {
            _onTap?.Invoke(this);
        }
    }

    /// <summary>
    /// Khu vườn 3D World-Space đặt cạnh chú chim trên bàn AR:
    /// 1. Cây Táo lớn 2.3x có rễ, 5 tán lá & bóng mềm (chạm Táo -> chim chạy tới gốc rồi nhảy bay lên ăn trực tiếp!).
    /// 2. 3 cụm Bông Hoa 3D rực rỡ: Đom Đóm phát sáng (PointLight) bay lượn giữa các bông hoa rồi đậu lên nhụy hoa nghỉ.
    /// 3. Bọ Cánh Cam 3D bò quanh gốc cây (sau khi ăn phải chờ 60 giây mới xuất hiện lại).
    /// 4. Quả Bóng Đồ Chơi 3D có Contact Shadow bám đất.
    /// </summary>
    public class ARTablePlayground : MonoBehaviour
    {
        private class TreeAppleSlot
        {
            public Vector3 LocalOffset;
            public GameObject AppleObj;
            public float SpawnTime;
        }

        [Header("Kích thước Sân chơi & Nhịp sinh (mét thật / giây)")]
        [SerializeField] private float arenaRadius = 0.50f;
        [SerializeField] private float treeAndFireflyIntervalMin = 12f;
        [SerializeField] private float treeAndFireflyIntervalMax = 16f;
        [SerializeField] private float bugLifeSeconds = 14f;
        [SerializeField] private float bugRespawnCooldownSeconds = 60f;

        private GameObject _arenaRoot;
        private GameObject _treeRoot;
        private GameObject _toyBallObj;
        private Transform _toyBallShadow;
        private GameObject _activeBugObj;
        private GameObject _wildFireflyObj;
        private GameObject _fireflyObj;
        private ParticleSystem _fireflyBurstFx;

        private readonly List<TreeAppleSlot> _appleSlots = new List<TreeAppleSlot>();
        private readonly List<Vector3> _flowerPerchLocals = new List<Vector3>();
        private readonly List<Material> _createdMaterials = new List<Material>();
        private Texture2D _sharedShadowTex;

        private Vector3 _arenaCenter;
        private Vector3 _bugOriginLocal;
        private float _bugExpireTime;
        private float _nextBugSpawnTime;
        private float _nextForageTime;

        // Trạng thái Đom Đóm bay & đậu trên bông hoa
        private bool _fireflyIsPerched;
        private float _fireflyStateTimer;
        private float _fireflyFlyDuration;
        private Vector3 _fireflyStartLocal;
        private Vector3 _fireflyTargetLocal;
        private int _fireflyFlowerIndex;
        private float _wildFireflyExpireTime;

        private bool _isHidden;
        private bool _isInitialized;
        private bool _ballBusy;
        private Coroutine _ballRollRoutine;

        private ARPetController _ownerPet;
        private Shader _litShader;

        private void Awake()
        {
            _ownerPet = GetComponent<ARPetController>();
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        private void Start()
        {
            if (!_isInitialized)
            {
                InitializeArena(transform.position);
            }
        }

        private void Update()
        {
            if (!_isInitialized || _isHidden || _arenaRoot == null) return;

            // Bóng mềm dưới Quả Bóng luôn bám sát mặt đất
            if (_toyBallObj != null && _toyBallShadow != null)
            {
                Vector3 bp = _toyBallObj.transform.localPosition;
                _toyBallShadow.localPosition = new Vector3(bp.x, 0.004f, bp.z);
            }

            // Quả táo trên cây nhún nhẹ
            for (int i = 0; i < _appleSlots.Count; i++)
            {
                GameObject apple = _appleSlots[i].AppleObj;
                if (apple != null)
                {
                    float age = Time.time - _appleSlots[i].SpawnTime;
                    float grow = Mathf.Clamp01(age / 0.45f);
                    float pulse = 1f + Mathf.Sin(Time.time * 4.2f + i) * 0.07f;
                    apple.transform.localScale = Vector3.one * (grow * pulse);
                }
            }

            // Con bọ bò lượn quanh gốc cây
            if (_activeBugObj != null)
            {
                if (Time.time >= _bugExpireTime)
                {
                    Destroy(_activeBugObj);
                    _activeBugObj = null;
                    _nextBugSpawnTime = Time.time + bugRespawnCooldownSeconds;
                }
                else
                {
                    float t = Time.time * 2.1f;
                    Vector3 offset = new Vector3(Mathf.Cos(t) * 0.055f, 0f, Mathf.Sin(t * 1.4f) * 0.055f);
                    Vector3 nextPos = _bugOriginLocal + offset;
                    Vector3 moveDir = nextPos - _activeBugObj.transform.localPosition;
                    moveDir.y = 0f;
                    if (moveDir.sqrMagnitude > 0.00001f)
                    {
                        _activeBugObj.transform.localRotation = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                    }
                    _activeBugObj.transform.localPosition = nextPos;
                }
            }
            else if (Time.time >= _nextBugSpawnTime)
            {
                SpawnBugNearTree();
            }

            // Con Đom Đóm tự bay giữa các bông hoa rồi đậu lên nhụy hoa nghỉ
            UpdateWildFireflyBehavior();

            // Đom Đóm Laser (giữ tay) nhấp nháy
            if (_fireflyObj != null && _fireflyObj.activeSelf)
            {
                float s = 1f + Mathf.Sin(Time.time * 12f) * 0.20f;
                _fireflyObj.transform.localScale = Vector3.one * s;
            }

            // Sinh định kỳ Táo trên cây & Đom Đóm (tách riêng với Cooldown 60s của Bọ!)
            if (Time.time >= _nextForageTime)
            {
                _nextForageTime = Time.time + UnityEngine.Random.Range(treeAndFireflyIntervalMin, treeAndFireflyIntervalMax);
                TrySpawnTreeAppleAndFirefly(preferBoth: false);
            }
        }

        private void OnDestroy()
        {
            if (_arenaRoot != null)
            {
                Destroy(_arenaRoot);
                _arenaRoot = null;
            }
            for (int i = 0; i < _createdMaterials.Count; i++)
            {
                if (_createdMaterials[i] != null) Destroy(_createdMaterials[i]);
            }
            _createdMaterials.Clear();
            if (_sharedShadowTex != null)
            {
                Destroy(_sharedShadowTex);
                _sharedShadowTex = null;
            }
        }

        public void InitializeArena(Vector3 centerWorldPos)
        {
            _arenaCenter = centerWorldPos;
            _isInitialized = true;

            if (_arenaRoot != null) Destroy(_arenaRoot);
            _appleSlots.Clear();
            _flowerPerchLocals.Clear();
            _activeBugObj = null;
            _wildFireflyObj = null;

            _arenaRoot = new GameObject("ARTableArenaRoot");
            _arenaRoot.transform.position = centerWorldPos;

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - centerWorldPos;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                {
                    _arenaRoot.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }
            }

            BuildMiniAppleTree();
            BuildGardenFlowers();
            BuildToyBall();
            BuildFireflyOrb();

            // Ngay khi đặt chim: mọc sẵn Táo trên cây, 1 Con Đom Đóm đậu/bay quanh hoa & 1 Con Bọ để trải nghiệm ngay
            TrySpawnTreeAppleAndFirefly(preferBoth: true);
            SpawnBugNearTree();
            _nextForageTime = Time.time + UnityEngine.Random.Range(treeAndFireflyIntervalMin, treeAndFireflyIntervalMax);
        }

        public void SetArenaCenter(Vector3 centerWorldPos)
        {
            _arenaCenter = centerWorldPos;
            if (_arenaRoot != null) _arenaRoot.transform.position = centerWorldPos;
        }

        public void SetPlaygroundVisible(bool visible)
        {
            _isHidden = !visible;
            if (_arenaRoot != null) _arenaRoot.SetActive(visible);
        }

        public bool TryGetHideBehindTreePosition(Vector3 cameraWorldPos, out Vector3 hideWorldPos)
        {
            if (_treeRoot == null || _isHidden)
            {
                hideWorldPos = Vector3.zero;
                return false;
            }

            Vector3 treePos = _treeRoot.transform.position;
            Vector3 awayFromCam = treePos - cameraWorldPos;
            awayFromCam.y = 0f;
            if (awayFromCam.sqrMagnitude < 0.0001f) awayFromCam = Vector3.back;
            awayFromCam.Normalize();

            // Đứng sau thân cây và ló đầu sang bên phải thân cây (hướng về trung tâm vườn) để nhìn thấy rõ & dễ bấm
            Vector3 side = Vector3.Cross(Vector3.up, awayFromCam).normalized;
            Vector3 toCenter = _arenaCenter - treePos;
            toCenter.y = 0f;
            if (toCenter.sqrMagnitude > 0.0001f && Vector3.Dot(side, toCenter) < 0f)
            {
                side = -side;
            }

            hideWorldPos = new Vector3(
                treePos.x + awayFromCam.x * 0.16f + side.x * 0.13f,
                _arenaCenter.y,
                treePos.z + awayFromCam.z * 0.16f + side.z * 0.13f
            );
            return true;
        }

        /// <summary>
        /// Vị trí bước ra ngang hàng với thân cây sau khi người chơi bấm vào Pip đang ló đầu trốn tìm.
        /// </summary>
        public bool TryGetBesideTreePosition(Vector3 cameraWorldPos, out Vector3 besideWorldPos)
        {
            if (_treeRoot == null || _isHidden)
            {
                besideWorldPos = Vector3.zero;
                return false;
            }

            Vector3 treePos = _treeRoot.transform.position;
            Vector3 awayFromCam = treePos - cameraWorldPos;
            awayFromCam.y = 0f;
            if (awayFromCam.sqrMagnitude < 0.0001f) awayFromCam = Vector3.back;
            awayFromCam.Normalize();

            Vector3 side = Vector3.Cross(Vector3.up, awayFromCam).normalized;
            Vector3 toCenter = _arenaCenter - treePos;
            toCenter.y = 0f;
            if (toCenter.sqrMagnitude > 0.0001f && Vector3.Dot(side, toCenter) < 0f)
            {
                side = -side;
            }

            // Bước ra đúng khoảng cách ngang hàng với cây (cùng chiều sâu với gốc cây, lệch sang khoảng trống bên cạnh)
            besideWorldPos = new Vector3(
                treePos.x + side.x * 0.30f,
                _arenaCenter.y,
                treePos.z + side.z * 0.30f
            );
            return true;
        }

        public void SetFireflyTarget(Vector3 worldPos, bool visible)
        {
            if (_fireflyObj == null) return;
            _fireflyObj.SetActive(visible);
            if (visible) _fireflyObj.transform.position = worldPos;
        }

        public void BurstFireflyCatch(Vector3 worldPos)
        {
            if (_fireflyBurstFx != null)
            {
                _fireflyBurstFx.transform.position = worldPos;
                _fireflyBurstFx.Emit(18);
            }
        }

        private void BuildMiniAppleTree()
        {
            _treeRoot = new GameObject("MiniAppleTree");
            _treeRoot.transform.SetParent(_arenaRoot.transform, false);
            // Cây lớn 2.3x đặt góc sau-trái, tạo điểm nhấn khu vườn thật đẹp
            _treeRoot.transform.localPosition = new Vector3(-0.42f, 0f, -0.22f);
            _treeRoot.transform.localScale = Vector3.one * 2.3f;

            CreateContactShadow(_treeRoot.transform, Vector3.zero, 0.22f, 0.48f);

            Color barkColor = new Color(0.45f, 0.27f, 0.14f);
            Color rootColor = new Color(0.38f, 0.22f, 0.11f);
            Color leafDeep = new Color(0.18f, 0.62f, 0.24f);
            Color leafBright = new Color(0.30f, 0.80f, 0.32f);

            // Thân chính, 3 rễ bám đất & 2 cành vươn
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Cylinder, "Trunk",
                new Vector3(0f, 0.11f, 0f), new Vector3(0f, 0f, 3f), new Vector3(0.040f, 0.115f, 0.040f), barkColor);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Cylinder, "RootA",
                new Vector3(-0.028f, 0.014f, 0.012f), new Vector3(12f, 20f, 65f), new Vector3(0.016f, 0.032f, 0.016f), rootColor);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Cylinder, "RootB",
                new Vector3(0.026f, 0.014f, 0.016f), new Vector3(-15f, -25f, -62f), new Vector3(0.016f, 0.032f, 0.016f), rootColor);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Cylinder, "RootC",
                new Vector3(0f, 0.014f, -0.026f), new Vector3(-66f, 0f, 0f), new Vector3(0.016f, 0.030f, 0.016f), rootColor);

            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Cylinder, "BranchL",
                new Vector3(-0.036f, 0.185f, 0.01f), new Vector3(0f, 0f, 36f), new Vector3(0.018f, 0.056f, 0.018f), barkColor);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Cylinder, "BranchR",
                new Vector3(0.036f, 0.195f, -0.01f), new Vector3(0f, 0f, -32f), new Vector3(0.018f, 0.056f, 0.018f), barkColor);

            // 5 cụm tán lá xếp tầng 2 sắc độ xanh
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Sphere, "CanopyMain",
                new Vector3(0f, 0.255f, 0f), Vector3.zero, new Vector3(0.19f, 0.145f, 0.19f), leafDeep);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Sphere, "CanopyTop",
                new Vector3(0.01f, 0.315f, 0.01f), Vector3.zero, new Vector3(0.14f, 0.105f, 0.14f), leafBright);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Sphere, "CanopyLeft",
                new Vector3(-0.072f, 0.225f, 0.028f), Vector3.zero, new Vector3(0.14f, 0.115f, 0.14f), leafBright);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Sphere, "CanopyRight",
                new Vector3(0.072f, 0.235f, -0.015f), Vector3.zero, new Vector3(0.14f, 0.115f, 0.14f), leafBright);
            CreatePrimitiveNoCollider(_treeRoot.transform, PrimitiveType.Sphere, "CanopyFront",
                new Vector3(0.005f, 0.23f, 0.068f), Vector3.zero, new Vector3(0.12f, 0.10f, 0.11f), leafDeep);

            // Vị trí 3 quả táo rủ thấp vừa tầm để chim nhảy lên ăn rõ đẹp
            _appleSlots.Add(new TreeAppleSlot { LocalOffset = new Vector3(0.062f, 0.185f, 0.078f) });
            _appleSlots.Add(new TreeAppleSlot { LocalOffset = new Vector3(-0.068f, 0.180f, 0.072f) });
            _appleSlots.Add(new TreeAppleSlot { LocalOffset = new Vector3(0.010f, 0.235f, 0.105f) });
        }

        private void BuildGardenFlowers()
        {
            // 2 cụm bông hoa rực rỡ hai bên & phía sau vườn (mặt trước thoáng tầm nhìn; Đom Đóm bay qua lại đậu trên nhụy!)
            SpawnFlowerCluster(new Vector3(0.36f, 0f, -0.14f), new Color(1f, 0.84f, 0.22f), 0.14f);   // Hoa Vàng
            SpawnFlowerCluster(new Vector3(0.10f, 0f, -0.34f), new Color(0.72f, 0.56f, 0.98f), 0.13f); // Hoa Tím
        }

        private void SpawnFlowerCluster(Vector3 baseLocalPos, Color petalColor, float stemHeight)
        {
            GameObject cluster = new GameObject("GardenFlower");
            cluster.transform.SetParent(_arenaRoot.transform, false);
            cluster.transform.localPosition = baseLocalPos;

            CreateContactShadow(cluster.transform, Vector3.zero, 0.11f, 0.35f);

            Color stemGreen = new Color(0.22f, 0.68f, 0.26f);
            Color leafGreen = new Color(0.28f, 0.78f, 0.32f);
            Color centerGold = new Color(1f, 0.72f, 0.12f);

            // Thân hoa & 2 lá
            CreatePrimitiveNoCollider(cluster.transform, PrimitiveType.Cylinder, "Stem",
                new Vector3(0f, stemHeight * 0.5f, 0f), Vector3.zero, new Vector3(0.012f, stemHeight * 0.5f, 0.012f), stemGreen);
            CreatePrimitiveNoCollider(cluster.transform, PrimitiveType.Cube, "LeafL",
                new Vector3(-0.028f, stemHeight * 0.38f, 0f), new Vector3(12f, 0f, 34f), new Vector3(0.052f, 0.008f, 0.026f), leafGreen);
            CreatePrimitiveNoCollider(cluster.transform, PrimitiveType.Cube, "LeafR",
                new Vector3(0.028f, stemHeight * 0.48f, 0.008f), new Vector3(-10f, 15f, -32f), new Vector3(0.050f, 0.008f, 0.026f), leafGreen);

            // Đầu bông hoa (6 cánh tròn xòe quanh nhụy vàng)
            GameObject bloom = new GameObject("Bloom");
            bloom.transform.SetParent(cluster.transform, false);
            bloom.transform.localPosition = new Vector3(0f, stemHeight, 0f);

            CreatePrimitiveNoCollider(bloom.transform, PrimitiveType.Sphere, "Center",
                Vector3.zero, Vector3.zero, new Vector3(0.036f, 0.024f, 0.036f), centerGold);

            for (int i = 0; i < 6; i++)
            {
                float a = i * (Mathf.PI * 2f / 6f);
                Vector3 p = new Vector3(Mathf.Cos(a) * 0.032f, 0.002f, Mathf.Sin(a) * 0.032f);
                CreatePrimitiveNoCollider(bloom.transform, PrimitiveType.Sphere, $"Petal_{i}",
                    p, Vector3.zero, new Vector3(0.032f, 0.012f, 0.032f), petalColor);
            }

            // Lưu tọa độ đậu trên đỉnh nhụy hoa cho Đom Đóm
            _flowerPerchLocals.Add(baseLocalPos + new Vector3(0f, stemHeight + 0.034f, 0f));
        }

        private void BuildToyBall()
        {
            _toyBallShadow = CreateContactShadow(_arenaRoot.transform, new Vector3(0.30f, 0f, 0.20f), 0.13f, 0.42f);

            _toyBallObj = new GameObject("ToyBall");
            _toyBallObj.transform.SetParent(_arenaRoot.transform, false);
            _toyBallObj.transform.localPosition = new Vector3(0.30f, 0.048f, 0.20f);
            _toyBallObj.transform.localScale = Vector3.one * 1.35f;

            CreatePrimitiveNoCollider(_toyBallObj.transform, PrimitiveType.Sphere, "BallBase",
                Vector3.zero, Vector3.zero, new Vector3(0.072f, 0.072f, 0.072f), new Color(0.96f, 0.98f, 1f));
            CreatePrimitiveNoCollider(_toyBallObj.transform, PrimitiveType.Sphere, "BallStripeA",
                Vector3.zero, new Vector3(20f, 15f, 0f), new Vector3(0.075f, 0.026f, 0.075f), new Color(0.18f, 0.58f, 0.94f));
            CreatePrimitiveNoCollider(_toyBallObj.transform, PrimitiveType.Sphere, "BallStripeB",
                Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.075f, 0.022f, 0.075f), new Color(0.96f, 0.46f, 0.18f));

            SphereCollider col = _toyBallObj.AddComponent<SphereCollider>();
            col.radius = 0.072f;

            ARTableInteractable interact = _toyBallObj.AddComponent<ARTableInteractable>();
            interact.Setup(TableInteractKind.ToyBall, HandleItemTapped);
        }

        private void BuildFireflyOrb()
        {
            _fireflyObj = new GameObject("ARFireflyOrb");
            _fireflyObj.transform.SetParent(_arenaRoot.transform, false);
            BuildFireflyVisualParts(_fireflyObj.transform, addLight: true);

            GameObject fxObj = new GameObject("FireflyCatchFX");
            fxObj.transform.SetParent(_arenaRoot.transform, false);
            _fireflyBurstFx = fxObj.AddComponent<ParticleSystem>();
            var main = _fireflyBurstFx.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.032f);
            main.startColor = new Color(1f, 0.92f, 0.28f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _fireflyBurstFx.emission;
            emission.enabled = false;

            _fireflyObj.SetActive(false);
        }

        private void BuildFireflyVisualParts(Transform parent, bool addLight)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? _litShader;
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "FireflyCore";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(parent, false);
            core.transform.localScale = Vector3.one * 0.052f;

            MeshRenderer r = core.GetComponent<MeshRenderer>();
            if (r != null && unlit != null)
            {
                Material m = new Material(unlit);
                Color glow = new Color(1f, 0.94f, 0.28f, 1f);
                m.color = glow;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", glow);
                r.material = m;
                _createdMaterials.Add(m);
            }

            CreatePrimitiveNoCollider(parent, PrimitiveType.Cube, "WingL",
                new Vector3(-0.028f, 0.014f, 0f), new Vector3(15f, 0f, 25f), new Vector3(0.042f, 0.005f, 0.020f), new Color(0.86f, 1f, 0.92f));
            CreatePrimitiveNoCollider(parent, PrimitiveType.Cube, "WingR",
                new Vector3(0.028f, 0.014f, 0f), new Vector3(15f, 0f, -25f), new Vector3(0.042f, 0.005f, 0.020f), new Color(0.86f, 1f, 0.92f));

            if (addLight)
            {
                Light pt = parent.gameObject.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1f, 0.88f, 0.34f);
                pt.range = 0.58f;
                pt.intensity = 1.65f;
            }
        }

        private void TrySpawnTreeAppleAndFirefly(bool preferBoth)
        {
            if (_treeRoot == null) return;

            int activeApples = 0;
            for (int i = 0; i < _appleSlots.Count; i++)
            {
                if (_appleSlots[i].AppleObj != null) activeApples++;
            }

            bool spawnApple = preferBoth || (activeApples < 2 && (activeApples == 0 || UnityEngine.Random.value < 0.78f));
            if (spawnApple) SpawnAppleOnTree();

            bool spawnFirefly = preferBoth || (_wildFireflyObj == null && UnityEngine.Random.value < 0.82f);
            if (spawnFirefly && _wildFireflyObj == null) SpawnWildFirefly();
        }

        private void SpawnAppleOnTree()
        {
            var freeSlots = new List<TreeAppleSlot>();
            for (int i = 0; i < _appleSlots.Count; i++)
            {
                if (_appleSlots[i].AppleObj == null) freeSlots.Add(_appleSlots[i]);
            }
            if (freeSlots.Count == 0) return;

            TreeAppleSlot slot = freeSlots[UnityEngine.Random.Range(0, freeSlots.Count)];
            GameObject apple = new GameObject("TreeApple");
            apple.transform.SetParent(_treeRoot.transform, false);
            apple.transform.localPosition = slot.LocalOffset;

            CreatePrimitiveNoCollider(apple.transform, PrimitiveType.Sphere, "Body",
                Vector3.zero, Vector3.zero, new Vector3(0.042f, 0.038f, 0.042f), new Color(0.92f, 0.18f, 0.20f));
            CreatePrimitiveNoCollider(apple.transform, PrimitiveType.Cylinder, "Stem",
                new Vector3(0f, 0.022f, 0f), Vector3.zero, new Vector3(0.006f, 0.011f, 0.006f), new Color(0.40f, 0.24f, 0.12f));
            CreatePrimitiveNoCollider(apple.transform, PrimitiveType.Cube, "Leaf",
                new Vector3(0.011f, 0.026f, 0f), new Vector3(15f, 0f, -25f), new Vector3(0.018f, 0.005f, 0.011f), new Color(0.24f, 0.80f, 0.28f));

            SphereCollider col = apple.AddComponent<SphereCollider>();
            col.radius = 0.060f;

            ARTableInteractable interact = apple.AddComponent<ARTableInteractable>();
            interact.Setup(TableInteractKind.TreeApple, HandleItemTapped);

            slot.AppleObj = apple;
            slot.SpawnTime = Time.time;
        }

        private void SpawnBugNearTree()
        {
            if (_activeBugObj != null) return;

            GameObject bug = new GameObject("WildBug");
            bug.transform.SetParent(_arenaRoot.transform, false);

            _bugOriginLocal = new Vector3(-0.24f + UnityEngine.Random.Range(-0.06f, 0.08f), 0.018f, 0.09f + UnityEngine.Random.Range(-0.05f, 0.08f));
            bug.transform.localPosition = _bugOriginLocal;
            bug.transform.localScale = Vector3.one * 1.32f;

            CreatePrimitiveNoCollider(bug.transform, PrimitiveType.Sphere, "Shell",
                Vector3.zero, Vector3.zero, new Vector3(0.038f, 0.024f, 0.044f), new Color(0.96f, 0.36f, 0.14f));
            CreatePrimitiveNoCollider(bug.transform, PrimitiveType.Sphere, "Head",
                new Vector3(0f, 0.002f, 0.022f), Vector3.zero, new Vector3(0.022f, 0.018f, 0.020f), new Color(0.16f, 0.16f, 0.18f));
            CreatePrimitiveNoCollider(bug.transform, PrimitiveType.Sphere, "SpotL",
                new Vector3(-0.010f, 0.010f, 0f), Vector3.zero, new Vector3(0.010f, 0.006f, 0.010f), new Color(0.14f, 0.14f, 0.16f));
            CreatePrimitiveNoCollider(bug.transform, PrimitiveType.Sphere, "SpotR",
                new Vector3(0.010f, 0.010f, -0.005f), Vector3.zero, new Vector3(0.010f, 0.006f, 0.010f), new Color(0.14f, 0.14f, 0.16f));

            SphereCollider col = bug.AddComponent<SphereCollider>();
            col.radius = 0.075f;

            ARTableInteractable interact = bug.AddComponent<ARTableInteractable>();
            interact.Setup(TableInteractKind.Bug, HandleItemTapped);

            _activeBugObj = bug;
            _bugExpireTime = Time.time + bugLifeSeconds;
            _nextBugSpawnTime = _bugExpireTime + bugRespawnCooldownSeconds;
        }

        private void SpawnWildFirefly()
        {
            GameObject ff = new GameObject("WildFirefly");
            ff.transform.SetParent(_arenaRoot.transform, false);
            BuildFireflyVisualParts(ff.transform, addLight: true);

            _fireflyFlowerIndex = _flowerPerchLocals.Count > 0 ? UnityEngine.Random.Range(0, _flowerPerchLocals.Count) : 0;
            Vector3 startPos = _flowerPerchLocals.Count > 0
                ? _flowerPerchLocals[_fireflyFlowerIndex] + new Vector3(0f, 0.16f, 0f)
                : new Vector3(0.15f, 0.24f, 0.10f);

            ff.transform.localPosition = startPos;
            _fireflyStartLocal = startPos;
            _fireflyTargetLocal = _flowerPerchLocals.Count > 0 ? _flowerPerchLocals[_fireflyFlowerIndex] : startPos;
            _fireflyIsPerched = false;
            _fireflyStateTimer = 0f;
            _fireflyFlyDuration = 2.0f;

            SphereCollider col = ff.AddComponent<SphereCollider>();
            col.radius = 0.09f;

            ARTableInteractable interact = ff.AddComponent<ARTableInteractable>();
            interact.Setup(TableInteractKind.WildFirefly, HandleItemTapped);

            _wildFireflyObj = ff;
            _wildFireflyExpireTime = Time.time + 28f;
        }

        private void UpdateWildFireflyBehavior()
        {
            if (_wildFireflyObj == null) return;

            if (Time.time >= _wildFireflyExpireTime)
            {
                Destroy(_wildFireflyObj);
                _wildFireflyObj = null;
                return;
            }

            _fireflyStateTimer += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(Time.time * (_fireflyIsPerched ? 4.5f : 12f)) * 0.12f;
            _wildFireflyObj.transform.localScale = Vector3.one * pulse;

            if (_fireflyIsPerched)
            {
                // Đậu êm trên nhụy hoa nghỉ, nhún nhẹ nhàng
                Vector3 perch = _fireflyTargetLocal;
                perch.y += Mathf.Sin(Time.time * 4f) * 0.005f;
                _wildFireflyObj.transform.localPosition = perch;

                if (_fireflyStateTimer >= _fireflyFlyDuration)
                {
                    // Cất cánh bay sang bông hoa kế tiếp
                    _fireflyIsPerched = false;
                    _fireflyStateTimer = 0f;
                    _fireflyFlyDuration = UnityEngine.Random.Range(2.2f, 3.3f);
                    _fireflyStartLocal = _wildFireflyObj.transform.localPosition;
                    if (_flowerPerchLocals.Count > 1)
                    {
                        _fireflyFlowerIndex = (_fireflyFlowerIndex + UnityEngine.Random.Range(1, _flowerPerchLocals.Count)) % _flowerPerchLocals.Count;
                        _fireflyTargetLocal = _flowerPerchLocals[_fireflyFlowerIndex];
                    }
                }
            }
            else
            {
                float t = Mathf.Clamp01(_fireflyStateTimer / Mathf.Max(0.4f, _fireflyFlyDuration));
                float smooth = t * t * (3f - 2f * t);
                Vector3 p = Vector3.Lerp(_fireflyStartLocal, _fireflyTargetLocal, smooth);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.16f + Mathf.Sin(Time.time * 8f) * 0.015f;
                p.x += Mathf.Sin(t * Mathf.PI * 2f) * 0.06f;
                _wildFireflyObj.transform.localPosition = p;

                if (t >= 1f)
                {
                    // Đã đáp nhẹ lên nhụy hoa!
                    _fireflyIsPerched = true;
                    _fireflyStateTimer = 0f;
                    _fireflyFlyDuration = UnityEngine.Random.Range(2.6f, 4.0f);
                }
            }
        }

        private void HandleItemTapped(ARTableInteractable item)
        {
            if (item == null || _ownerPet == null) return;

            if (_ownerPet.IsKnockedOut)
            {
                PetAudioManager.Instance?.PlayWarn();
                _ownerPet.Speak("Pip đang xỉu rồi! Hãy chạm vuốt ve hoặc cho ăn Táo trước nhé!", 3f);
                return;
            }

            switch (item.Kind)
            {
                case TableInteractKind.TreeApple:
                    HandleTreeAppleTapped(item.gameObject);
                    break;
                case TableInteractKind.Bug:
                    HandleBugTapped(item.gameObject);
                    break;
                case TableInteractKind.ToyBall:
                    HandleToyBallTapped();
                    break;
                case TableInteractKind.WildFirefly:
                    HandleWildFireflyTapped(item.gameObject);
                    break;
            }
        }

        private void HandleTreeAppleTapped(GameObject appleObj)
        {
            if (appleObj == null || _ownerPet.IsBusy) return;

            Collider col = appleObj.GetComponent<Collider>();
            if (col != null) col.enabled = false;

            Vector3 appleWorld = appleObj.transform.position;
            _ownerPet.ChaseAndJumpEatTreeApple(appleWorld, () =>
            {
                BurstFireflyCatch(appleWorld);
                for (int i = 0; i < _appleSlots.Count; i++)
                {
                    if (_appleSlots[i].AppleObj == appleObj)
                    {
                        _appleSlots[i].AppleObj = null;
                        break;
                    }
                }
                if (appleObj != null) Destroy(appleObj);
            });
        }

        private void HandleBugTapped(GameObject bugObj)
        {
            if (bugObj == null || _ownerPet.IsBusy) return;

            Collider col = bugObj.GetComponent<Collider>();
            if (col != null) col.enabled = false;

            Vector3 targetWorld = bugObj.transform.position;
            _ownerPet.ChaseAndCatchBug(targetWorld, () =>
            {
                if (bugObj != null)
                {
                    if (_activeBugObj == bugObj) _activeBugObj = null;
                    Destroy(bugObj);
                }
                // Ăn bọ xong đúng 60 giây (1 phút) sau mới xuất hiện bọ mới!
                _nextBugSpawnTime = Time.time + bugRespawnCooldownSeconds;
            });
        }

        private void HandleWildFireflyTapped(GameObject fireflyObj)
        {
            if (fireflyObj == null || _ownerPet.IsBusy) return;

            Collider col = fireflyObj.GetComponent<Collider>();
            if (col != null) col.enabled = false;

            Vector3 targetWorld = fireflyObj.transform.position;
            _ownerPet.ChaseAndLeapCatchFirefly(targetWorld, () =>
            {
                BurstFireflyCatch(targetWorld);
                if (fireflyObj != null)
                {
                    if (_wildFireflyObj == fireflyObj) _wildFireflyObj = null;
                    Destroy(fireflyObj);
                }
            });
        }

        private void HandleToyBallTapped()
        {
            if (_toyBallObj == null || _ballBusy || _ownerPet.IsBusy) return;

            _ballBusy = true;
            Vector2 randomDir = UnityEngine.Random.insideUnitCircle.normalized;
            if (randomDir.sqrMagnitude < 0.01f) randomDir = Vector2.right;

            Vector3 targetLocal = new Vector3(
                Mathf.Clamp(randomDir.x * 0.36f, -arenaRadius, arenaRadius),
                0.048f,
                Mathf.Clamp(randomDir.y * 0.34f, -0.16f, arenaRadius)
            );
            if (targetLocal.x < -0.22f && targetLocal.z < 0.02f)
            {
                targetLocal.x = Mathf.Abs(targetLocal.x) + 0.14f;
            }

            if (_ballRollRoutine != null) StopCoroutine(_ballRollRoutine);
            _ballRollRoutine = StartCoroutine(BallPlaySequenceRoutine(targetLocal));
        }

        private IEnumerator BallPlaySequenceRoutine(Vector3 firstBounceLocal)
        {
            PetAudioManager.Instance?.PlayJump(false);
            yield return StartCoroutine(RollBallToLocalRoutine(firstBounceLocal, 0.35f, bounceHeight: 0.055f));

            Vector3 ballWorldPos = _toyBallObj != null ? _toyBallObj.transform.position : _arenaCenter;
            bool kicked = false;

            _ownerPet.ChaseAndKickBall(ballWorldPos, () =>
            {
                kicked = true;
                PetAudioManager.Instance?.PlayBallKick();
            });

            float timeout = 2.6f;
            while (!kicked && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (kicked && _toyBallObj != null)
            {
                Vector3 kickDir = (_toyBallObj.transform.position - _ownerPet.transform.position);
                kickDir.y = 0f;
                if (kickDir.sqrMagnitude < 0.001f) kickDir = Vector3.forward;
                Vector3 kickLocalDir = _arenaRoot.transform.InverseTransformDirection(kickDir.normalized);

                Vector3 afterKickLocal = _toyBallObj.transform.localPosition + kickLocalDir * 0.18f;
                afterKickLocal.x = Mathf.Clamp(afterKickLocal.x, -arenaRadius, arenaRadius);
                afterKickLocal.y = 0.048f;
                afterKickLocal.z = Mathf.Clamp(afterKickLocal.z, -0.12f, arenaRadius);

                yield return StartCoroutine(RollBallToLocalRoutine(afterKickLocal, 0.30f, bounceHeight: 0.055f));
            }

            _ballBusy = false;
            _ballRollRoutine = null;
        }

        private IEnumerator RollBallToLocalRoutine(Vector3 targetLocal, float duration, float bounceHeight)
        {
            if (_toyBallObj == null) yield break;

            Vector3 startLocal = _toyBallObj.transform.localPosition;
            float elapsed = 0f;
            while (elapsed < duration && _toyBallObj != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 p = Vector3.Lerp(startLocal, targetLocal, t);
                p.y = 0.048f + Mathf.Sin(t * Mathf.PI) * bounceHeight;
                _toyBallObj.transform.localPosition = p;
                _toyBallObj.transform.Rotate(new Vector3(1f, 0.4f, 0.6f), 540f * Time.deltaTime, Space.Self);
                yield return null;
            }

            if (_toyBallObj != null) _toyBallObj.transform.localPosition = targetLocal;
        }

        private Transform CreateContactShadow(Transform parent, Vector3 localPos, float diameter, float alpha)
        {
            if (_sharedShadowTex == null) _sharedShadowTex = CreateRadialShadowTex(64);
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "GroundContactShadow";
            Destroy(quad.GetComponent<Collider>());

            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(localPos.x, 0.003f, localPos.z);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(diameter, diameter, 1f);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            MeshRenderer r = quad.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            if (unlit != null)
            {
                Material mat = new Material(unlit);
                mat.mainTexture = _sharedShadowTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _sharedShadowTex);
                Color c = new Color(0f, 0f, 0f, alpha);
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
                r.material = mat;
                _createdMaterials.Add(mat);
            }
            return quad.transform;
        }

        private static Texture2D CreateRadialShadowTex(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            return tex;
        }

        private GameObject CreatePrimitiveNoCollider(
            Transform parent,
            PrimitiveType type,
            string partName,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;

            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            MeshRenderer r = go.GetComponent<MeshRenderer>();
            if (r != null && _litShader != null)
            {
                Material mat = new Material(_litShader);
                mat.color = color;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                r.material = mat;
                _createdMaterials.Add(mat);
            }
            return go;
        }
    }
}
