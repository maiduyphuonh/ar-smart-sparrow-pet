using System;
using System.Collections;
using ARSmartPet.Core;
using ARSmartPet.Pet;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARSmartPet.AR
{
    public enum PortalScaleMode
    {
        FloorWalkIn,
        TabletopMini
    }

    /// <summary>
    /// Bộ điều khiển Cổng AR Portal (URP Stencil):
    /// - Mở/đóng cổng ngay sau chỗ ở của Pip trên sàn hoặc thu gọn trên bàn.
    /// - Tự động phát hiện camera bước xuyên qua khung cổng (chống flicker near-clip) và đổi Stencil vào/ra.
    /// - Hỗ trợ nút "Vào Rừng / Ra Ngoài" nhanh cho phòng bảo vệ hẹp bằng cách dịch chuyển PortalRoot quanh ARCamera.
    /// - Kết nối Pip bay xuyên cổng theo chủ & tương tác Hồ Nước / Táo Vàng / Rương Kho Báu.
    /// </summary>
    public class ARPortalController : MonoBehaviour
    {
        public static ARPortalController Instance { get; private set; }

        public event Action<bool> OnPortalOpenChanged;
        public event Action<bool> OnInsideStateChanged;
        public event Action<PortalScaleMode> OnScaleModeChanged;
        public event Action<string> OnPortalFeedback;

        [Header("Cài đặt Kích thước, Khoảng cách & Dẫn đường")]
        [SerializeField] private float floorScale = 1.0f;
        [SerializeField] private float tabletopScale = 0.42f;
        [SerializeField] private float floorRightPetOffset = 1.25f;
        [SerializeField] private float floorForwardPetOffset = 0.28f;
        [SerializeField] private float tabletopRightPetOffset = 0.76f;
        [SerializeField] private float tabletopForwardPetOffset = 0.20f;
        [SerializeField] private bool guideAheadInsidePortal = true;
        [SerializeField] private float guideLeadDistance = 1.38f;
        [SerializeField] private float guideTriggerCloseDistance = 0.95f;

        [Header("Prefab Cảnh Quan Bổ Sung Bên Trong (Tùy chọn)")]
        [SerializeField] private GameObject[] customInteriorPrefabs;

        private GameObject _portalRoot;
        private ARPortalWorldBuilder _builder;
        private Transform _camTransform;
        private ARPlacementController _placementController;

        private bool _portalOpen;
        private bool _isInsidePortal;
        private bool _enteredViaQuickButton;
        private PortalScaleMode _scaleMode = PortalScaleMode.FloorWalkIn;

        private Vector3 _prevCamLocal;
        private bool _hasPrevCamLocal;
        private float _suppressCrossingUntil;

        private Vector3 _lastGuideCamFlat;
        private bool _hasLastGuideCamFlat;
        private Vector3 _lastGuideTargetWorld;
        private float _nextGuideCheckAt;
        private float _guidePauseUntil;
        private int _guideSwayIndex;

        private Vector3 _savedOutsidePos;
        private Quaternion _savedOutsideRot;
        private float _savedOutsideScale;
        private Coroutine _transitionRoutine;

        private float _pondReadyAt;
        private float _chestReadyAt;
        private bool _ballRolling;
        private Coroutine _ballRollRoutine;

        public bool IsPortalOpen => _portalOpen;
        public bool IsInsidePortal => _isInsidePortal;
        public PortalScaleMode ScaleMode => _scaleMode;
        public bool GuideAheadEnabled => guideAheadInsidePortal;

        public static ARPortalController EnsureInstance()
        {
            if (Instance != null) return Instance;
            ARPlacementController placer = FindFirstObjectByType<ARPlacementController>();
            if (placer != null)
            {
                return placer.GetComponent<ARPortalController>() ?? placer.gameObject.AddComponent<ARPortalController>();
            }
            GameObject go = new GameObject("ARPortalController");
            return go.AddComponent<ARPortalController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _placementController = GetComponent<ARPlacementController>() ?? FindFirstObjectByType<ARPlacementController>();
            if (Camera.main != null) _camTransform = Camera.main.transform;
        }

        private void OnDestroy()
        {
            CloseAndDestroyPortal();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_portalOpen || _portalRoot == null || _builder == null) return;

            _builder.TickVisualAnimations(Time.time, Time.deltaTime);
            RefreshCooldownVisuals();

            if (_camTransform == null && Camera.main != null)
            {
                _camTransform = Camera.main.transform;
            }
            if (_camTransform == null) return;

            UpdateDoorCrossing();
            if (_isInsidePortal && guideAheadInsidePortal)
            {
                UpdatePortalGuideAhead();
            }
        }

        public void TogglePortal()
        {
            if (_portalOpen)
            {
                ClosePortal();
            }
            else
            {
                OpenPortal();
            }
        }

        public void OpenPortal()
        {
            if (_camTransform == null && Camera.main != null) _camTransform = Camera.main.transform;
            if (_placementController == null) _placementController = FindFirstObjectByType<ARPlacementController>();

            ComputeOutsidePlacementPose(out Vector3 targetPos, out Quaternion targetRot);
            OpenPortalAtPose(targetPos, targetRot, spawnRightPetIfMissing: true);
        }

        /// <summary>
        /// Mở/đặt Cổng AR ngay tại pose đã chọn và tự đặt khu vực của Pip ở bên phải cổng nếu chưa có Pip.
        /// </summary>
        public void OpenPortalAtPose(Vector3 targetPos, Quaternion targetRot, bool spawnRightPetIfMissing = false)
        {
            if (_camTransform == null && Camera.main != null) _camTransform = Camera.main.transform;
            if (_placementController == null) _placementController = FindFirstObjectByType<ARPlacementController>();

            float targetScale = _scaleMode == PortalScaleMode.FloorWalkIn ? floorScale : tabletopScale;

            EnsureWorldBuilt();
            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }
            if (_ballRollRoutine != null)
            {
                StopCoroutine(_ballRollRoutine);
                _ballRollRoutine = null;
                _ballRolling = false;
            }

            _portalRoot.transform.SetPositionAndRotation(targetPos, targetRot);
            _portalRoot.transform.localScale = Vector3.one * targetScale;
            _portalRoot.SetActive(true);

            _savedOutsidePos = targetPos;
            _savedOutsideRot = targetRot;
            _savedOutsideScale = targetScale;

            _portalOpen = true;
            _enteredViaQuickButton = false;
            _hasPrevCamLocal = false;
            _hasLastGuideCamFlat = false;
            _suppressCrossingUntil = Time.time + 0.45f;

            if (spawnRightPetIfMissing && _placementController != null && _placementController.SpawnedPet == null)
            {
                Vector3 petPos = GetOutsideRightPetPosition();
                _placementController.SpawnPetFromPortal(petPos);
            }

            ApplyInsideState(inside: false, instant: true);
            OnPortalOpenChanged?.Invoke(true);

            PetAudioManager.EnsureInstance().PlaySuccessChime();
            EmitFeedback(_scaleMode == PortalScaleMode.FloorWalkIn
                ? "Đã đặt Cổng AR! Quay sang phải gặp Pip, hoặc đi xuyên cổng để Pip bay dẫn đường!"
                : "Đã đặt Cổng AR Bàn Mini! Quay sang phải gặp Pip hoặc bấm 'Vào Rừng'.");
        }

        /// <summary>
        /// Tính tọa độ đặt khu vực của Pip ở BÊN PHẢI cổng (theo góc nhìn người đứng trước cổng quay sang phải).
        /// </summary>
        public Vector3 GetOutsideRightPetPosition()
        {
            if (_portalRoot == null) return Vector3.zero;
            float rightOffset = _scaleMode == PortalScaleMode.FloorWalkIn ? floorRightPetOffset : tabletopRightPetOffset;
            float fwdOffset = _scaleMode == PortalScaleMode.FloorWalkIn ? floorForwardPetOffset : tabletopForwardPetOffset;

            Transform pt = _portalRoot.transform;
            // pt.forward hướng ra camera (+Z_local), nên bên phải người nhìn vào cổng là -pt.right
            return pt.position - pt.right * rightOffset + pt.forward * fwdOffset;
        }

        public void ClosePortal()
        {
            if (!_portalOpen) return;

            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }
            if (_ballRollRoutine != null)
            {
                StopCoroutine(_ballRollRoutine);
                _ballRollRoutine = null;
                _ballRolling = false;
            }

            if (_isInsidePortal)
            {
                ApplyInsideState(inside: false, instant: true);
            }

            _portalOpen = false;
            _enteredViaQuickButton = false;
            _hasPrevCamLocal = false;

            if (_portalRoot != null)
            {
                _portalRoot.SetActive(false);
            }

            OnPortalOpenChanged?.Invoke(false);
            EmitFeedback("Đã đóng Cổng AR Portal.");
        }

        public void ExitPortalImmediate()
        {
            if (!_portalOpen) return;

            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }
            if (_ballRollRoutine != null)
            {
                StopCoroutine(_ballRollRoutine);
                _ballRollRoutine = null;
                _ballRolling = false;
            }

            if (_isInsidePortal)
            {
                if (_portalRoot != null && _enteredViaQuickButton)
                {
                    _portalRoot.transform.SetPositionAndRotation(_savedOutsidePos, _savedOutsideRot);
                    _portalRoot.transform.localScale = Vector3.one * _savedOutsideScale;
                }
                _enteredViaQuickButton = false;
                _suppressCrossingUntil = Time.time + 0.5f;
                ApplyInsideState(inside: false, instant: true);
            }
        }

        public void CycleScaleMode()
        {
            PortalScaleMode next = _scaleMode == PortalScaleMode.FloorWalkIn
                ? PortalScaleMode.TabletopMini
                : PortalScaleMode.FloorWalkIn;
            SetScaleMode(next);
        }

        public void SetScaleMode(PortalScaleMode mode)
        {
            if (_scaleMode == mode) return;
            _scaleMode = mode;
            OnScaleModeChanged?.Invoke(_scaleMode);

            if (!_portalOpen || _portalRoot == null) return;

            if (_isInsidePortal)
            {
                ExitPortalImmediate();
            }

            ComputeOutsidePlacementPose(out Vector3 targetPos, out Quaternion targetRot);
            float targetScale = _scaleMode == PortalScaleMode.FloorWalkIn ? floorScale : tabletopScale;
            _savedOutsidePos = targetPos;
            _savedOutsideRot = targetRot;
            _savedOutsideScale = targetScale;

            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(AnimatePortalTransform(targetPos, targetRot, targetScale, 0.35f, onDone: null));

            if (ARPetController.Instance != null)
            {
                Vector3 syncedRightPos = targetPos
                    - (targetRot * Vector3.right) * (_scaleMode == PortalScaleMode.FloorWalkIn ? floorRightPetOffset : tabletopRightPetOffset)
                    + (targetRot * Vector3.forward) * (_scaleMode == PortalScaleMode.FloorWalkIn ? floorForwardPetOffset : tabletopForwardPetOffset);
                ARPetController.Instance.RelocateOutsideHome(syncedRightPos);
            }

            EmitFeedback(_scaleMode == PortalScaleMode.FloorWalkIn
                ? "Chuyển sang Cổng Sàn 1:1 — Pip bên phải cổng, bước qua cổng để Pip bay dẫn đường!"
                : "Chuyển sang Cổng Bàn Mini — Pip bên phải cổng, bấm 'Vào Rừng' để tham quan.");
        }

        /// <summary>
        /// Nút Vào/Ra nhanh cho phòng bảo vệ hẹp: dịch chuyển PortalRoot bao quanh camera ARKit (không chạm ARCamera).
        /// </summary>
        public void ToggleQuickEnterExit()
        {
            if (!_portalOpen)
            {
                OpenPortal();
            }
            if (_portalRoot == null || _camTransform == null) return;

            if (!_isInsidePortal)
            {
                _savedOutsidePos = _portalRoot.transform.position;
                _savedOutsideRot = _portalRoot.transform.rotation;
                _savedOutsideScale = _portalRoot.transform.localScale.x;
                _enteredViaQuickButton = true;
                _suppressCrossingUntil = Time.time + 0.85f;

                Vector3 camPos = _camTransform.position;
                Vector3 camForwardFlat = _camTransform.forward;
                camForwardFlat.y = 0f;
                if (camForwardFlat.sqrMagnitude < 0.001f) camForwardFlat = Vector3.forward;
                camForwardFlat.Normalize();

                // Đặt PortalRoot sao cho hướng -forward (vào rừng) trùng hướng nhìn hiện tại của camera,
                // và camera đứng cách khung cửa 1.55m bên trong rừng ở độ cao sàn chuẩn.
                Quaternion insideRot = Quaternion.LookRotation(-camForwardFlat, Vector3.up);
                Vector3 groundUnderCam = new Vector3(camPos.x, _savedOutsidePos.y, camPos.z);
                Vector3 insidePortalPos = groundUnderCam - camForwardFlat * 1.55f;

                ApplyInsideState(inside: true, instant: false);

                if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
                _transitionRoutine = StartCoroutine(AnimatePortalTransform(insidePortalPos, insideRot, floorScale, 0.45f, onDone: () =>
                {
                    _hasPrevCamLocal = false;
                    MovePetToInsideForest();
                }));

                EmitFeedback("Đã bước vào Thế Giới Rừng Của Pip! Xoay 360 độ để ngắm cảnh & chạm đồ vật.");
            }
            else
            {
                _suppressCrossingUntil = Time.time + 0.85f;
                bool restoreOutsidePose = _enteredViaQuickButton;
                _enteredViaQuickButton = false;

                ApplyInsideState(inside: false, instant: false);

                if (restoreOutsidePose)
                {
                    if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
                    _transitionRoutine = StartCoroutine(AnimatePortalTransform(_savedOutsidePos, _savedOutsideRot, _savedOutsideScale, 0.45f, onDone: () =>
                    {
                        _hasPrevCamLocal = false;
                    }));
                }

                EmitFeedback("Đã quay lại không gian phòng thật ngoài cổng!");
            }
        }

        private void EnsureWorldBuilt()
        {
            if (_portalRoot != null && _builder != null) return;

            _portalRoot = new GameObject("ARPortalRoot");
            _builder = new ARPortalWorldBuilder();
            _builder.Build(_portalRoot.transform, HandlePortalInteractableTap, customInteriorPrefabs);
        }

        private void CloseAndDestroyPortal()
        {
            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }
            if (_ballRollRoutine != null)
            {
                StopCoroutine(_ballRollRoutine);
                _ballRollRoutine = null;
                _ballRolling = false;
            }
            _portalOpen = false;
            _isInsidePortal = false;
            _builder?.Dispose();
            _builder = null;
            if (_portalRoot != null)
            {
                Destroy(_portalRoot);
                _portalRoot = null;
            }
        }

        private void ComputeOutsidePlacementPose(out Vector3 pos, out Quaternion rot)
        {
            GameObject petObj = _placementController != null ? _placementController.SpawnedPet : null;
            Vector3 camPos = _camTransform != null ? _camTransform.position : Vector3.zero;
            Vector3 camFlatFwd = _camTransform != null ? _camTransform.forward : Vector3.forward;
            camFlatFwd.y = 0f;
            if (camFlatFwd.sqrMagnitude < 0.001f) camFlatFwd = Vector3.forward;
            camFlatFwd.Normalize();

            float rightOffset = _scaleMode == PortalScaleMode.FloorWalkIn ? floorRightPetOffset : tabletopRightPetOffset;
            float fwdOffset = _scaleMode == PortalScaleMode.FloorWalkIn ? floorForwardPetOffset : tabletopForwardPetOffset;

            if (petObj != null)
            {
                // Khi đã có khu vực Pip: đặt cổng ở BÊN TRÁI Pip sao cho Pip luôn nằm BÊN PHẢI cổng khi quay qua
                Vector3 petPos = petObj.transform.position;
                Vector3 dirFromCam = petPos - camPos;
                dirFromCam.y = 0f;
                if (dirFromCam.sqrMagnitude < 0.01f) dirFromCam = camFlatFwd;
                dirFromCam.Normalize();
                Vector3 camRight = Vector3.Cross(Vector3.up, dirFromCam).normalized;

                pos = new Vector3(
                    petPos.x - camRight.x * rightOffset + dirFromCam.x * fwdOffset,
                    petPos.y,
                    petPos.z - camRight.z * rightOffset + dirFromCam.z * fwdOffset
                );
                rot = Quaternion.LookRotation(-dirFromCam, Vector3.up);
                return;
            }

            if (_placementController != null && _placementController.TryRaycastCenterPlane(out Vector3 planePoint))
            {
                Vector3 dirFromCam = planePoint - camPos;
                dirFromCam.y = 0f;
                if (dirFromCam.sqrMagnitude < 0.01f) dirFromCam = camFlatFwd;
                dirFromCam.Normalize();

                pos = planePoint;
                rot = Quaternion.LookRotation(-dirFromCam, Vector3.up);
                return;
            }

            float fallbackDist = _scaleMode == PortalScaleMode.FloorWalkIn ? 1.45f : 0.95f;
            float fallbackY = _camTransform != null ? camPos.y - 1.05f : 0f;
            pos = new Vector3(camPos.x + camFlatFwd.x * fallbackDist, fallbackY, camPos.z + camFlatFwd.z * fallbackDist);
            rot = Quaternion.LookRotation(-camFlatFwd, Vector3.up);
        }

        private void UpdateDoorCrossing()
        {
            if (Time.time < _suppressCrossingUntil) return;

            Vector3 localCam = _portalRoot.transform.InverseTransformPoint(_camTransform.position);
            bool inCorridorXZ = Mathf.Abs(localCam.x) <= ARPortalWorldBuilder.DoorHalfWidth - 0.02f;
            bool inDoorHeight = localCam.y >= -0.25f && localCam.y <= ARPortalWorldBuilder.DoorTotalHeight + 0.25f;
            bool inDoorwayCorridor = inCorridorXZ && inDoorHeight;

            if (_builder.NearClipBridgeBox != null)
            {
                bool showBridge = !_isInsidePortal && inDoorwayCorridor && localCam.z > -0.13f && localCam.z < 0.18f;
                if (_builder.NearClipBridgeBox.activeSelf != showBridge)
                {
                    _builder.NearClipBridgeBox.SetActive(showBridge);
                }
            }

            if (_hasPrevCamLocal && inDoorwayCorridor && _scaleMode == PortalScaleMode.FloorWalkIn)
            {
                if (!_isInsidePortal && _prevCamLocal.z > 0.01f && localCam.z <= -0.04f)
                {
                    _suppressCrossingUntil = Time.time + 0.55f;
                    ApplyInsideState(inside: true, instant: true);
                    PetAudioManager.EnsureInstance().PlaySuccessChime();
                    EmitFeedback("Chào mừng bạn bước vào Thế Giới Rừng Của Pip!");
                }
                else if (_isInsidePortal && _prevCamLocal.z < -0.01f && localCam.z >= 0.05f)
                {
                    _suppressCrossingUntil = Time.time + 0.55f;
                    ApplyInsideState(inside: false, instant: true);
                    PetAudioManager.EnsureInstance().PlayUiClick();
                    EmitFeedback("Bạn đã bước ra ngoài phòng thật!");
                }
            }

            _prevCamLocal = localCam;
            _hasPrevCamLocal = true;
        }

        private void ApplyInsideState(bool inside, bool instant)
        {
            _isInsidePortal = inside;
            _hasLastGuideCamFlat = false;
            _nextGuideCheckAt = Time.time + 0.55f;
            _guidePauseUntil = 0f;

            if (_builder != null)
            {
                _builder.SetStencilCompare(inside ? CompareFunction.NotEqual : CompareFunction.Equal);
                _builder.SetInteriorCollidersEnabled(inside);

                if (_builder.FrontDoorMask != null) _builder.FrontDoorMask.SetActive(!inside);
                if (_builder.BackExitMask != null) _builder.BackExitMask.SetActive(inside);
                if (_builder.NearClipBridgeBox != null) _builder.NearClipBridgeBox.SetActive(false);
                if (_builder.InsideBackSceneryRoot != null) _builder.InsideBackSceneryRoot.SetActive(inside);
            }

            ARPetController pet = ARPetController.Instance;
            if (pet != null)
            {
                if (inside)
                {
                    Vector3 insideSpot = ComputeGuideAheadTarget(preferCameraView: true);
                    _lastGuideTargetWorld = insideSpot;
                    pet.EnterPortalMode(insideSpot, flyImmediately: instant);
                }
                else
                {
                    pet.ExitPortalMode();
                }
            }

            OnInsideStateChanged?.Invoke(inside);
        }

        private void MovePetToInsideForest()
        {
            ARPetController pet = ARPetController.Instance;
            if (pet != null && _isInsidePortal)
            {
                Vector3 target = ComputeGuideAheadTarget(preferCameraView: true);
                _lastGuideTargetWorld = target;
                pet.MovePortalSpot(target);
            }
        }

        private Vector3 GetPetInsideWorldSpot()
        {
            if (_portalRoot == null || _builder == null) return Vector3.zero;
            return _portalRoot.transform.TransformPoint(_builder.PetInsideSpawnLocal);
        }

        private void UpdatePortalGuideAhead()
        {
            if (_portalRoot == null || _camTransform == null) return;
            ARPetController pet = ARPetController.Instance;
            if (pet == null || pet.IsKnockedOut || Time.time < _guidePauseUntil) return;

            Vector3 camFlat = new Vector3(_camTransform.position.x, _portalRoot.transform.position.y, _camTransform.position.z);
            if (!_hasLastGuideCamFlat)
            {
                _lastGuideCamFlat = camFlat;
                _hasLastGuideCamFlat = true;
                return;
            }

            if (Time.time < _nextGuideCheckAt) return;

            Vector3 moveDelta = camFlat - _lastGuideCamFlat;
            float moveDist = moveDelta.magnitude;
            _lastGuideCamFlat = camFlat;

            Vector3 petFlat = new Vector3(pet.transform.position.x, camFlat.y, pet.transform.position.z);
            float distToPet = Vector3.Distance(camFlat, petFlat);
            float distToPrevTarget = Vector3.Distance(camFlat, new Vector3(_lastGuideTargetWorld.x, camFlat.y, _lastGuideTargetWorld.z));

            Vector3 camFwdFlat = _camTransform.forward;
            camFwdFlat.y = 0f;
            if (camFwdFlat.sqrMagnitude < 0.001f) camFwdFlat = -_portalRoot.transform.forward;
            camFwdFlat.Normalize();

            Vector3 walkDir = moveDist >= 0.035f ? (moveDelta / moveDist) : camFwdFlat;
            Vector3 toPetDir = distToPet > 0.02f ? ((petFlat - camFlat) / distToPet) : walkDir;

            bool isWalkingForward = moveDist >= 0.03f && Vector3.Dot(walkDir, camFwdFlat) > 0.2f;
            bool needLeadAhead =
                (distToPet < guideTriggerCloseDistance && isWalkingForward) ||
                (isWalkingForward && Vector3.Dot(walkDir, toPetDir) < 0.18f && distToPrevTarget < 1.15f) ||
                distToPet > 2.75f;

            if (!needLeadAhead) return;

            Vector3 leadWorld = ComputeGuideAheadTarget(preferCameraView: !isWalkingForward, customDir: walkDir);
            if (Vector3.Distance(leadWorld, _lastGuideTargetWorld) < 0.35f) return;

            _lastGuideTargetWorld = leadWorld;
            _nextGuideCheckAt = Time.time + 0.80f;
            pet.FlyGuideAhead(leadWorld);
        }

        private Vector3 ComputeGuideAheadTarget(bool preferCameraView, Vector3 customDir = default)
        {
            if (_portalRoot == null) return Vector3.zero;
            if (_camTransform == null) return GetPetInsideWorldSpot();

            Vector3 dir = customDir;
            if (preferCameraView || dir.sqrMagnitude < 0.001f)
            {
                dir = _camTransform.forward;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) dir = -_portalRoot.transform.forward;
            }
            dir.Normalize();

            Vector3 rightSide = Vector3.Cross(Vector3.up, dir).normalized;
            _guideSwayIndex++;
            float sway = (_guideSwayIndex % 2 == 0 ? 1f : -1f) * 0.16f;

            Vector3 rawWorld = _camTransform.position + dir * guideLeadDistance + rightSide * sway;
            Vector3 local = _portalRoot.transform.InverseTransformPoint(rawWorld);
            local.y = 0f;
            local.x = Mathf.Clamp(local.x, -2.10f, 2.10f);
            local.z = Mathf.Clamp(local.z, -5.20f, -0.78f);

            local = SanitizeWalkableLocal(local);

            return _portalRoot.transform.TransformPoint(local);
        }

        /// <summary>
        /// Khi người dùng bấm xuống bãi cỏ trong khu vườn AR Portal: Pip đi bộ / chạy tới đúng điểm vừa bấm.
        /// </summary>
        public bool TryHandleGardenGroundTap(Ray screenRay)
        {
            if (!_portalOpen || !_isInsidePortal || _portalRoot == null) return false;

            Plane gardenGround = new Plane(Vector3.up, _portalRoot.transform.position);
            if (!gardenGround.Raycast(screenRay, out float enter) || enter < 0.08f || enter > 12f)
            {
                return false;
            }

            Vector3 hitWorld = screenRay.GetPoint(enter);
            Vector3 local = _portalRoot.transform.InverseTransformPoint(hitWorld);
            local.y = 0f;
            local.x = Mathf.Clamp(local.x, -2.15f, 2.15f);
            local.z = Mathf.Clamp(local.z, -4.95f, -0.65f);
            local = SanitizeWalkableLocal(local);

            Vector3 targetWorld = _portalRoot.transform.TransformPoint(local);
            _guidePauseUntil = Time.time + 4.8f;
            _lastGuideTargetWorld = targetWorld;

            ARPetController.Instance?.WalkOrRunToPoint(targetWorld);
            return true;
        }

        private static Vector3 SanitizeWalkableLocal(Vector3 local)
        {
            // Né gốc Đại Thụ (-0.95, -4.55), lòng Hồ Nước (1.22, -2.35), và 3 gốc Cây Táo
            local = PushOutOfCircleXZ(local, new Vector2(-0.95f, -4.55f), 0.72f);
            local = PushOutOfCircleXZ(local, new Vector2(1.22f, -2.35f), 0.72f);
            local = PushOutOfCircleXZ(local, new Vector2(-1.25f, -1.95f), 0.45f);
            local = PushOutOfCircleXZ(local, new Vector2(-1.72f, -3.25f), 0.48f);
            local = PushOutOfCircleXZ(local, new Vector2(1.62f, -3.55f), 0.48f);
            return local;
        }

        private static Vector3 PushOutOfCircleXZ(Vector3 localPos, Vector2 centerXZ, float minRadius)
        {
            Vector2 p = new Vector2(localPos.x, localPos.z);
            Vector2 diff = p - centerXZ;
            float dist = diff.magnitude;
            if (dist < minRadius)
            {
                Vector2 dir = dist > 0.001f ? (diff / dist) : Vector2.right;
                p = centerXZ + dir * minRadius;
                localPos.x = p.x;
                localPos.z = p.y;
            }
            return localPos;
        }

        private void HandlePortalInteractableTap(ARPortalInteractable item)
        {
            if (!_portalOpen || !_isInsidePortal || item == null || _builder == null) return;

            ARPetController pet = ARPetController.Instance;
            switch (item.Kind)
            {
                case PortalInteractKind.Pond:
                    if (Time.time < _pondReadyAt)
                    {
                        EmitFeedback("Pip vừa tắm mát xong, đợi vài giây rồi chạm lại Hồ Nước nhé!");
                        return;
                    }
                    _pondReadyAt = Time.time + 6f;
                    _guidePauseUntil = Time.time + 4.2f;
                    if (pet != null && _portalRoot != null)
                    {
                        Vector3 edge = _portalRoot.transform.TransformPoint(new Vector3(0.68f, 0f, -2.05f));
                        pet.InteractAtPortalSpot(edge, "Bounce", "Eyes_Happy", "Chíp! Nước hồ mát rượi luôn bạn ơi!");
                    }
                    PetAudioManager.EnsureInstance().PlaySplash();
                    PetStats.Instance?.ApplyForageOrPlayReward(0, 5, 0, 0, "portal_pond", "drink_water");
                    EmitFeedback("Hồ Nước Tiên Cảnh: Pip chạy lại tắm mát cực thích (+5 Vui vẻ)!");
                    break;

                case PortalInteractKind.GoldenApple:
                case PortalInteractKind.RedApple:
                    HandleHighAppleTapped(item.SlotIndex, pet);
                    break;

                case PortalInteractKind.FireflyFlower:
                    HandleFireflyFlowerTapped(item.SlotIndex, pet);
                    break;

                case PortalInteractKind.ToyBall:
                    HandleToyBallTapped(pet);
                    break;

                case PortalInteractKind.TreasureChest:
                    if (Time.time < _chestReadyAt)
                    {
                        int left = Mathf.CeilToInt(_chestReadyAt - Time.time);
                        EmitFeedback($"Rương Kho Báu đang tích xu mới ({left}s)...");
                        return;
                    }
                    _chestReadyAt = Time.time + 25f;
                    _guidePauseUntil = Time.time + 4.4f;
                    StartCoroutine(AnimateChestOpenBurst());
                    if (pet != null && _portalRoot != null)
                    {
                        Vector3 spot = _portalRoot.transform.TransformPoint(new Vector3(0.28f, 0f, -3.28f));
                        pet.InteractAtPortalSpot(spot, "Jump", "Eyes_Excited", "Á! Tìm thấy kho báu 10 Xu vàng trong khu vườn!");
                    }
                    PetAudioManager.EnsureInstance().PlaySuccessChime();
                    PetStats.Instance?.ApplyForageOrPlayReward(0, 5, 10, 0, "portal_chest", "treasure_10coin");
                    EmitFeedback("Rương Kho Báu: Nhận +10 Xu và +5 Vui vẻ!");
                    break;
            }
        }

        private void HandleHighAppleTapped(int slotIdx, ARPetController pet)
        {
            if (_builder == null || slotIdx < 0 || slotIdx >= _builder.AppleSlots.Count) return;
            var slot = _builder.AppleSlots[slotIdx];
            if (slot.AppleRoot == null || !slot.AppleRoot.activeSelf) return;

            _guidePauseUntil = Time.time + 4.6f;
            Vector3 appleWorldPos = slot.AppleRoot.transform.position;

            if (pet != null)
            {
                pet.ChaseAndJumpEatTreeApple(
                    appleWorldPos,
                    onAppleBitten: () =>
                    {
                        slot.RegrowAt = Time.time + (slot.IsGolden ? 16f : 12f);
                        _builder.SetAppleSlotVisible(slotIdx, false);
                    },
                    isGolden: slot.IsGolden
                );
            }
        }

        private void HandleFireflyFlowerTapped(int slotOrClusterIdx, ARPetController pet)
        {
            if (_builder == null || _builder.FireflyAgents.Count == 0) return;

            int chosenIdx = -1;
            if (slotOrClusterIdx >= 0 && slotOrClusterIdx < _builder.FireflyAgents.Count)
            {
                if (_builder.FireflyAgents[slotOrClusterIdx].Root != null &&
                    _builder.FireflyAgents[slotOrClusterIdx].Root.activeSelf)
                {
                    chosenIdx = slotOrClusterIdx;
                }
            }

            if (chosenIdx < 0 && _portalRoot != null)
            {
                int clusterIdx = Mathf.Clamp(-slotOrClusterIdx - 1, 0, Mathf.Max(0, _builder.FlowerPerchLocals.Count - 1));
                Vector3 refLocal = _builder.FlowerPerchLocals.Count > 0 ? _builder.FlowerPerchLocals[clusterIdx] : Vector3.zero;
                float bestDist = float.MaxValue;
                for (int i = 0; i < _builder.FireflyAgents.Count; i++)
                {
                    var ag = _builder.FireflyAgents[i];
                    if (ag.Root == null || !ag.Root.activeSelf) continue;
                    float d = Vector3.Distance(ag.Root.transform.localPosition, refLocal);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        chosenIdx = i;
                    }
                }
            }

            if (chosenIdx < 0)
            {
                EmitFeedback("Đom đóm đang bay về khóm hoa, đợi vài giây nhé!");
                return;
            }

            var targetAgent = _builder.FireflyAgents[chosenIdx];
            Vector3 catchWorldPos = targetAgent.Root.transform.position;
            _guidePauseUntil = Time.time + 4.4f;

            if (pet != null)
            {
                int capturedIdx = chosenIdx;
                pet.ChaseAndLeapCatchFirefly(
                    catchWorldPos,
                    onCaught: () =>
                    {
                        targetAgent.RespawnAt = Time.time + 7f;
                        _builder.SetFireflyAgentVisible(capturedIdx, false);
                    }
                );
            }
        }

        private void HandleToyBallTapped(ARPetController pet)
        {
            if (_builder?.ToyBallRoot == null || _ballRolling) return;

            _guidePauseUntil = Time.time + 4.4f;
            Vector3 ballWorld = _builder.ToyBallRoot.position;

            if (pet != null)
            {
                pet.ChaseAndKickBall(
                    ballWorld,
                    onKicked: () =>
                    {
                        if (_ballRollRoutine != null) StopCoroutine(_ballRollRoutine);
                        _ballRollRoutine = StartCoroutine(RollGardenBallRoutine(pet.transform.position));
                    }
                );
            }
        }

        private IEnumerator RollGardenBallRoutine(Vector3 kickerWorldPos)
        {
            if (_builder?.ToyBallRoot == null || _portalRoot == null) yield break;
            _ballRolling = true;

            Vector3 startLocal = _builder.ToyBallRoot.localPosition;
            Vector3 kickerLocal = _portalRoot.transform.InverseTransformPoint(kickerWorldPos);
            Vector3 kickDir = startLocal - new Vector3(kickerLocal.x, 0f, kickerLocal.z);
            kickDir.y = 0f;
            if (kickDir.sqrMagnitude < 0.001f)
            {
                kickDir = new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), 0f, -1f);
            }
            kickDir.Normalize();

            Vector3 endLocal = startLocal + kickDir * 1.10f;
            endLocal.y = 0f;
            // Phản xạ gọn trong bãi cỏ khu vườn để bóng không bao giờ lăn văng ra khỏi cổng
            if (endLocal.x < -1.80f || endLocal.x > 1.80f)
            {
                kickDir.x = -kickDir.x;
                endLocal.x = Mathf.Clamp(startLocal.x + kickDir.x * 0.95f, -1.80f, 1.80f);
            }
            if (endLocal.z > -0.95f || endLocal.z < -4.15f)
            {
                kickDir.z = -kickDir.z;
                endLocal.z = Mathf.Clamp(startLocal.z + kickDir.z * 0.95f, -4.15f, -0.95f);
            }
            endLocal = SanitizeWalkableLocal(endLocal);

            Vector3 rollAxis = Vector3.Cross(Vector3.up, (endLocal - startLocal).normalized);
            if (rollAxis.sqrMagnitude < 0.001f) rollAxis = Vector3.right;

            float duration = 0.78f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easeOut = 1f - Mathf.Pow(1f - t, 2.2f);
                Vector3 cur = Vector3.Lerp(startLocal, endLocal, easeOut);
                cur.y = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)) * (1f - t) * 0.14f;
                _builder.ToyBallRoot.localPosition = cur;

                if (_builder.ToyBallSphereVisual != null)
                {
                    _builder.ToyBallSphereVisual.Rotate(rollAxis, 520f * (1f - t * 0.65f) * Time.deltaTime, Space.Self);
                }
                yield return null;
            }

            endLocal.y = 0f;
            _builder.ToyBallRoot.localPosition = endLocal;
            _ballRolling = false;
            _ballRollRoutine = null;
        }

        private void RefreshCooldownVisuals()
        {
            if (_builder == null) return;

            for (int i = 0; i < _builder.AppleSlots.Count; i++)
            {
                var slot = _builder.AppleSlots[i];
                if (slot.AppleRoot != null && !slot.AppleRoot.activeSelf && Time.time >= slot.RegrowAt)
                {
                    _builder.SetAppleSlotVisible(i, true);
                }
            }

            if (_builder.ChestCoinsVisual != null && !_builder.ChestCoinsVisual.gameObject.activeSelf && Time.time >= _chestReadyAt)
            {
                _builder.ChestCoinsVisual.gameObject.SetActive(true);
                if (_builder.ChestLidPivot != null) _builder.ChestLidPivot.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            }
        }

        private IEnumerator AnimateChestOpenBurst()
        {
            if (_builder?.ChestLidPivot == null) yield break;

            float t = 0f;
            while (t < 0.28f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 0.28f);
                _builder.ChestLidPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-16f, -74f, k), 0f, 0f);
                if (_builder.ChestCoinsVisual != null)
                {
                    _builder.ChestCoinsVisual.localPosition = new Vector3(0f, 0.32f + Mathf.Sin(k * Mathf.PI) * 0.22f, 0f);
                }
                yield return null;
            }

            yield return new WaitForSeconds(0.55f);
            if (_builder?.ChestCoinsVisual != null)
            {
                _builder.ChestCoinsVisual.localPosition = new Vector3(0f, 0.32f, 0f);
                _builder.ChestCoinsVisual.gameObject.SetActive(false);
            }
            if (_builder?.ChestLidPivot != null)
            {
                _builder.ChestLidPivot.localRotation = Quaternion.Euler(-4f, 0f, 0f);
            }
        }

        private IEnumerator AnimatePortalTransform(Vector3 targetPos, Quaternion targetRot, float targetScale, float duration, Action onDone)
        {
            if (_portalRoot == null) yield break;

            Vector3 startPos = _portalRoot.transform.position;
            Quaternion startRot = _portalRoot.transform.rotation;
            float startScale = _portalRoot.transform.localScale.x;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                _portalRoot.transform.position = Vector3.Lerp(startPos, targetPos, k);
                _portalRoot.transform.rotation = Quaternion.Slerp(startRot, targetRot, k);
                _portalRoot.transform.localScale = Vector3.one * Mathf.Lerp(startScale, targetScale, k);
                yield return null;
            }

            _portalRoot.transform.SetPositionAndRotation(targetPos, targetRot);
            _portalRoot.transform.localScale = Vector3.one * targetScale;
            _transitionRoutine = null;
            onDone?.Invoke();
        }

        private void EmitFeedback(string message)
        {
            OnPortalFeedback?.Invoke(message);
        }
    }
}
