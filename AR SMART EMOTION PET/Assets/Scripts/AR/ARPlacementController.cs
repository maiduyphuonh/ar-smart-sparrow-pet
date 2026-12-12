using System;
using System.Collections.Generic;
using ARSmartPet.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
#endif

namespace ARSmartPet.AR
{
    /// <summary>
    /// Quản lý đặt thú cưng lên mặt phẳng AR và phân biệt thao tác:
    /// 1. Chạm thẳng vào thân chim -> Vuốt ve (Clicked + bắn tim)
    /// 2. Chạm vào mặt bàn -> Đặt hoặc di chuyển chú chim
    /// </summary>
    [RequireComponent(typeof(ARRaycastManager))]
    public class ARPlacementController : MonoBehaviour
    {
        public event Action<GameObject> OnPetPlaced;

        [Header("Cài đặt Prefab Thú Cưng")]
        [SerializeField] private GameObject petPrefab;
        [SerializeField] private Vector3 defaultScale = new Vector3(0.4f, 0.4f, 0.4f);

        [Header("Cài đặt Quét Mặt Phẳng (Ngang + Dọc + Vô hạn)")]
        [SerializeField] private bool detectVerticalPlanes = true;
        [SerializeField] private bool allowInfinitePlaneRaycast = true;

        [Header("Thẩm Mỹ, Cổng AR & Ẩn Lưới Vàng")]
        [SerializeField] private bool hidePlanesAfterPlace = true;
        [SerializeField] private bool autoAttachVisualHelpers = true;
        [Tooltip("Mở Cổng AR ngay tại điểm chạm đầu tiên và đặt khu vực của Pip ở bên phải cổng.")]
        [SerializeField] private bool spawnPortalWithPetOnPlace = true;
        [Tooltip("Tắt (mặc định) để chú chim đứng cố định sau khi đặt. Chỉ đổi chỗ khi bấm nút 'Đặt lại chỗ'.")]
        [SerializeField] private bool allowTapToReposition = false;
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private PlacementReticle placementReticle;

        private ARRaycastManager _raycastManager;
        private Camera _arCamera;
        private GameObject _spawnedPet;
        private ARPetController _petController;
        private bool _placementEnabled = true;
        private int _ignoreTouchUntilFrame = -1;
        private bool _trackingGesture;
        private bool _gestureTriggeredSwipe;
        private bool _isFireflyMode;
        private Vector2 _gestureStartPos;
        private float _gestureStartTime;
        private const float SwipeThresholdPx = 70f;
        private const float FireflyHoldSeconds = 0.22f;

        private static readonly List<ARRaycastHit> _arHits = new List<ARRaycastHit>();
        private static readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        private static readonly Dictionary<string, Rect> _guiBlockRects = new Dictionary<string, Rect>();

        public GameObject SpawnedPet => _spawnedPet;

        /// <summary>
        /// Đăng ký vùng OnGUI (tọa độ góc trên-trái) để chặn tia chạm AR xuyên qua các nút test OnGUI.
        /// </summary>
        public static void SetGuiBlockRect(string key, Rect guiRect)
        {
            if (string.IsNullOrEmpty(key)) return;
            _guiBlockRects[key] = guiRect;
        }

        public static void ClearGuiBlockRect(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _guiBlockRects.Remove(key);
        }

        private void Awake()
        {
            _raycastManager = GetComponent<ARRaycastManager>();
            _arCamera = Camera.main;

            if (planeManager == null)
            {
                planeManager = GetComponent<ARPlaneManager>() ?? FindFirstObjectByType<ARPlaneManager>();
            }

            // Bật quét đồng thời cả mặt phẳng ngang (bàn/sàn) & mặt phẳng dọc (tường/vách)
            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = detectVerticalPlanes
                    ? (PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical)
                    : PlaneDetectionMode.Horizontal;
            }

            if (autoAttachVisualHelpers)
            {
                if (placementReticle == null)
                {
                    placementReticle = GetComponent<PlacementReticle>() ?? FindFirstObjectByType<PlacementReticle>() ?? gameObject.AddComponent<PlacementReticle>();
                }
                if (FindFirstObjectByType<ARLightSync>() == null)
                {
                    gameObject.AddComponent<ARLightSync>();
                }
            }

            #if ENABLE_INPUT_SYSTEM
            EnhancedTouchSupport.Enable();
            #endif
        }

        private bool _planesHidden = false;

        private void OnEnable()
        {
            if (planeManager != null)
            {
                planeManager.trackablesChanged.AddListener(OnPlanesChanged);
            }
        }

        private void OnDisable()
        {
            if (planeManager != null)
            {
                planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
            }
        }

        private void OnDestroy()
        {
            #if ENABLE_INPUT_SYSTEM
            EnhancedTouchSupport.Disable();
            #endif
        }

        public void EnablePlacement() => _placementEnabled = true;
        public void DisablePlacement()
        {
            _placementEnabled = false;
            if (_isFireflyMode)
            {
                _isFireflyMode = false;
                _petController?.StopFireflyChase();
            }
            _trackingGesture = false;
        }

        public void SetPlanesVisible(bool visible)
        {
            _planesHidden = !visible;
            if (placementReticle != null)
            {
                placementReticle.SetVisible(visible && _spawnedPet == null);
            }

            if (planeManager == null) return;
            foreach (var plane in planeManager.trackables)
            {
                ApplyPlaneVisibility(plane, visible);
            }
        }

        private void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            if (!_planesHidden) return;
            foreach (var plane in args.added)
            {
                ApplyPlaneVisibility(plane, false);
            }
        }

        private static void ApplyPlaneVisibility(ARPlane plane, bool visible)
        {
            if (plane == null) return;
            var meshVis = plane.GetComponent<ARPlaneMeshVisualizer>();
            if (meshVis != null) meshVis.enabled = visible;
            var mr = plane.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = visible;
            var lr = plane.GetComponent<LineRenderer>();
            if (lr != null) lr.enabled = visible;
        }

        public void ResetPlacement()
        {
            _ignoreTouchUntilFrame = Time.frameCount + 1;
            ARFoodScanner.Instance?.CancelPendingFood(silent: true);
            ARPortalController.Instance?.ClosePortal();
            if (_spawnedPet != null)
            {
                Destroy(_spawnedPet);
                _spawnedPet = null;
                _petController = null;
            }
            SetPlanesVisible(true);
            OnPetPlaced?.Invoke(null);
        }

        public bool TryRaycastCenterPlane(out Vector3 worldPoint)
        {
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (RaycastArPlane(center, out ARRaycastHit hit))
            {
                worldPoint = hit.pose.position;
                return true;
            }
            worldPoint = Vector3.zero;
            return false;
        }

        private void Update()
        {
            if (!_placementEnabled || Time.frameCount <= _ignoreTouchUntilFrame)
            {
                if (_isFireflyMode)
                {
                    _isFireflyMode = false;
                    _petController?.StopFireflyChase();
                }
                _trackingGesture = false;
                return;
            }

            if (_spawnedPet == null)
            {
                if (!TryGetBeganTouch(out Vector2 touchPos, out int fingerId)) return;
                if (IsTouchOverBlockingUI(touchPos, fingerId)) return;
                TryPlaceOrMovePet(touchPos);
                return;
            }

            if (!TryGetActivePointer(out Vector2 pointerPos, out int ptrFingerId, out bool isBegan, out bool isEnded))
            {
                return;
            }

            if (isBegan)
            {
                if (IsTouchOverBlockingUI(pointerPos, ptrFingerId))
                {
                    _trackingGesture = false;
                    return;
                }
                _trackingGesture = true;
                _gestureTriggeredSwipe = false;
                _isFireflyMode = false;
                _gestureStartPos = pointerPos;
                _gestureStartTime = Time.time;
            }

            if (!_trackingGesture) return;

            float heldDuration = Time.time - _gestureStartTime;
            Vector2 delta = pointerPos - _gestureStartPos;

            ARFoodScanner foodScanner = ARFoodScanner.Instance;
            if (foodScanner != null && foodScanner.HasPendingFood)
            {
                if (_isFireflyMode)
                {
                    _isFireflyMode = false;
                    _petController?.StopFireflyChase();
                }

                if (isEnded)
                {
                    if (foodScanner.IsAwaitingSwipeThrow && delta.magnitude >= 40f)
                    {
                        foodScanner.TryThrowPendingFood(_gestureStartPos, delta);
                    }
                    else if (delta.magnitude < 40f)
                    {
                        HandleTapOnPetOrPlane(pointerPos);
                    }
                    _trackingGesture = false;
                }
                return;
            }

            // 1. Vuốt nhanh (< 0.24s) -> Swipe (Fly / Spin / Roll)
            if (!_isFireflyMode && !_gestureTriggeredSwipe && heldDuration < 0.24f && delta.magnitude >= SwipeThresholdPx)
            {
                _gestureTriggeredSwipe = true;
                _petController?.HandleSwipeGesture(delta);
            }

            // 2. Chạm giữ >= 0.22s trên mặt bàn -> Chiếu Đom Đóm 3D (chỉ bật khi sân chơi ngoài bàn đang mở)
            if (!_gestureTriggeredSwipe &&
                !_isFireflyMode &&
                _petController != null &&
                _petController.HasOutsidePlayground &&
                heldDuration >= FireflyHoldSeconds)
            {
                _isFireflyMode = true;
            }

            if (_isFireflyMode && !isEnded)
            {
                if (TryRaycastTablePoint(pointerPos, out Vector3 tablePoint))
                {
                    _petController?.UpdateFireflyChase(tablePoint);
                }
            }

            if (isEnded)
            {
                if (_isFireflyMode)
                {
                    _isFireflyMode = false;
                    _petController?.StopFireflyChase();
                }
                else if (!_gestureTriggeredSwipe)
                {
                    HandleTapOnPetOrPlane(pointerPos);
                }
                _trackingGesture = false;
            }
        }

        private bool RaycastArPlane(Vector2 screenPos, out ARRaycastHit hit)
        {
            hit = default;
            if (_raycastManager == null) return false;

            // Ưu tiên mặt phẳng trong vùng đa giác thực tế trước
            if (_raycastManager.Raycast(screenPos, _arHits, TrackableType.PlaneWithinPolygon) && _arHits.Count > 0)
            {
                hit = _arHits[0];
                return true;
            }

            // Fallback sang mặt phẳng vô hạn (PlaneWithinInfinity) để chạm mở rộng mượt mà hơn
            if (allowInfinitePlaneRaycast &&
                _raycastManager.Raycast(screenPos, _arHits, TrackableType.PlaneWithinInfinity) &&
                _arHits.Count > 0)
            {
                hit = _arHits[0];
                return true;
            }

            return false;
        }

        private bool TryRaycastTablePoint(Vector2 screenPos, out Vector3 worldPoint)
        {
            if (RaycastArPlane(screenPos, out ARRaycastHit hit))
            {
                worldPoint = hit.pose.position;
                return true;
            }

            if (_arCamera != null && _spawnedPet != null)
            {
                Plane tablePlane = new Plane(Vector3.up, _spawnedPet.transform.position);
                Ray ray = _arCamera.ScreenPointToRay(screenPos);
                if (tablePlane.Raycast(ray, out float enter) && enter > 0.1f && enter < 8f)
                {
                    worldPoint = ray.GetPoint(enter);
                    return true;
                }
            }

            worldPoint = Vector3.zero;
            return false;
        }

        private void HandleTapOnPetOrPlane(Vector2 touchPos)
        {
            // ƯU TIÊN 1: Kiểm tra xem ngón tay có chạm trúng vật thể tương tác trong vườn (Táo trên cao / Hoa Đom Đóm / Bóng / Hồ / Rương) hoặc thân chim không
            if (_spawnedPet != null && _arCamera != null)
            {
                Ray ray = _arCamera.ScreenPointToRay(touchPos);
                if (Physics.Raycast(ray, out RaycastHit physHit, 12f))
                {
                    var portalItem = physHit.collider.GetComponentInParent<ARPortalInteractable>();
                    if (portalItem != null)
                    {
                        portalItem.TriggerTap();
                        return;
                    }

                    var interactable = physHit.collider.GetComponentInParent<ARTableInteractable>();
                    if (interactable != null)
                    {
                        interactable.TriggerTap();
                        return;
                    }

                    var hitPet = physHit.collider.GetComponentInParent<ARPetController>();
                    if (hitPet != null)
                    {
                        hitPet.OnPetted();
                        return;
                    }
                }

                // ƯU TIÊN 2: Bấm xuống bãi cỏ trong khu vườn AR Portal -> Pip đi bộ / chạy tới đúng điểm vừa bấm
                if (ARPortalController.Instance != null &&
                    ARPortalController.Instance.IsInsidePortal &&
                    ARPortalController.Instance.TryHandleGardenGroundTap(ray))
                {
                    return;
                }
            }

            // ƯU TIÊN 3: Ở ngoài cổng, bấm xuống mặt bàn / mặt sàn -> Pip đi bộ / chạy lại chỗ vừa bấm (thay cho lắc máy)
            if (_spawnedPet != null && _petController != null && !allowTapToReposition)
            {
                if (TryRaycastTablePoint(touchPos, out Vector3 tablePoint))
                {
                    Vector3 petPos = _spawnedPet.transform.position;
                    Vector3 clampedTarget = Vector3.MoveTowards(
                        petPos,
                        new Vector3(tablePoint.x, petPos.y, tablePoint.z),
                        3.2f
                    );
                    _petController.WalkOrRunToPoint(clampedTarget);
                }
                return;
            }

            TryPlaceOrMovePet(touchPos);
        }

        private void TryPlaceOrMovePet(Vector2 touchPos)
        {
            // ƯU TIÊN 2: Bắn tia AR xuống mặt phẳng (ngang/dọc/vô hạn) để đặt (hoặc di chuyển nếu allowTapToReposition = true)
            if (RaycastArPlane(touchPos, out ARRaycastHit arHit))
            {
                Pose hitPose = arHit.pose;
                // Luôn giữ chim đứng thẳng trục Vector3.up (không bị nghiêng ngang khi đặt sát mặt phẳng dọc/tường)
                Quaternion uprightRot = Quaternion.identity;
                if (_arCamera != null)
                {
                    Vector3 toCam = _arCamera.transform.position - hitPose.position;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                    {
                        uprightRot = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                    }
                }

                if (_spawnedPet == null)
                {
                    if (spawnPortalWithPetOnPlace)
                    {
                        ARPortalController portal = ARPortalController.EnsureInstance();
                        portal.OpenPortalAtPose(hitPose.position, uprightRot, spawnRightPetIfMissing: true);
                        return;
                    }

                    SpawnPetInternal(hitPose.position, uprightRot);
                }
                else if (allowTapToReposition)
                {
                    _spawnedPet.transform.position = hitPose.position;
                    _petController?.SetHomePosition(hitPose.position);
                    _petController?.LookAtCamera();
                    _petController?.PlayAnim("Bounce", 1.2f);
                }
            }
        }

        /// <summary>
        /// Sinh khu vực chú chim (Sparrow + ARTablePlayground) tại vị trí do ARPortalController chỉ định (bên phải cổng).
        /// </summary>
        public bool SpawnPetFromPortal(Vector3 worldPos)
        {
            if (_spawnedPet != null) return true;
            if (_arCamera == null) _arCamera = Camera.main;

            Quaternion uprightRot = Quaternion.identity;
            if (_arCamera != null)
            {
                Vector3 toCam = _arCamera.transform.position - worldPos;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                {
                    uprightRot = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }
            }

            return SpawnPetInternal(worldPos, uprightRot);
        }

        private bool SpawnPetInternal(Vector3 worldPos, Quaternion uprightRot)
        {
            if (petPrefab == null)
            {
                Debug.LogWarning("[ARPlacement] Chưa gắn Pet Prefab vào ARPlacementController!");
                return false;
            }

            _spawnedPet = Instantiate(petPrefab, worldPos, uprightRot);
            _spawnedPet.transform.localScale = defaultScale;

            _petController = _spawnedPet.GetComponent<ARPetController>();
            if (_petController == null)
            {
                _petController = _spawnedPet.AddComponent<ARPetController>();
            }

            _petController.LookAtCamera();
            _petController.PlayAnim("Jump", 1.5f);
            _petController.SetEye("Eyes_Happy");
            _petController.BurstHearts(10);
            PetAudioManager.EnsureInstance().PlayPlacePet();

            if (hidePlanesAfterPlace)
            {
                SetPlanesVisible(false);
            }
            else if (placementReticle != null)
            {
                placementReticle.SetVisible(false);
            }

            OnPetPlaced?.Invoke(_spawnedPet);
            return true;
        }

        private bool TryGetActivePointer(out Vector2 screenPos, out int fingerId, out bool isBegan, out bool isEnded)
        {
            #if ENABLE_INPUT_SYSTEM
            if (Touch.activeTouches.Count > 0)
            {
                var touch = Touch.activeTouches[0];
                screenPos = touch.screenPosition;
                fingerId = touch.finger.index;
                isBegan = touch.phase == UnityEngine.InputSystem.TouchPhase.Began;
                isEnded = touch.phase == UnityEngine.InputSystem.TouchPhase.Ended || touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled;
                return true;
            }
            if (Touchscreen.current != null)
            {
                var pt = Touchscreen.current.primaryTouch;
                bool pressed = pt.press.isPressed;
                bool began = pt.press.wasPressedThisFrame;
                bool ended = pt.press.wasReleasedThisFrame;
                if (pressed || began || ended)
                {
                    screenPos = pt.position.ReadValue();
                    fingerId = pt.touchId.ReadValue();
                    isBegan = began;
                    isEnded = ended;
                    return true;
                }
            }
            #endif

            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                screenPos = t.position;
                fingerId = t.fingerId;
                isBegan = t.phase == UnityEngine.TouchPhase.Began;
                isEnded = t.phase == UnityEngine.TouchPhase.Ended || t.phase == UnityEngine.TouchPhase.Canceled;
                return true;
            }

            #if UNITY_EDITOR
            if (Mouse.current != null)
            {
                bool began = Mouse.current.leftButton.wasPressedThisFrame;
                bool held = Mouse.current.leftButton.isPressed;
                bool ended = Mouse.current.leftButton.wasReleasedThisFrame;
                if (began || held || ended)
                {
                    screenPos = Mouse.current.position.ReadValue();
                    fingerId = -1;
                    isBegan = began;
                    isEnded = ended;
                    return true;
                }
            }
            #endif

            screenPos = Vector2.zero;
            fingerId = -1;
            isBegan = false;
            isEnded = false;
            return false;
        }

        private static bool IsTouchOverBlockingUI(Vector2 screenPos, int fingerId)
        {
            // 1. Kiểm tra các vùng OnGUI đã đăng ký (tọa độ GUI có gốc y=0 ở cạnh trên)
            Vector2 guiPos = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var rect in _guiBlockRects.Values)
            {
                if (rect.Contains(guiPos))
                {
                    return true;
                }
            }

            // 2. Kiểm tra Canvas uGUI bằng RaycastAll (chính xác 100% với cả New Input System lẫn Touch trên iOS)
            if (EventSystem.current != null)
            {
                if (EventSystem.current.IsPointerOverGameObject(fingerId))
                {
                    return true;
                }

                var eventData = new PointerEventData(EventSystem.current) { position = screenPos };
                _uiHits.Clear();
                EventSystem.current.RaycastAll(eventData, _uiHits);
                if (_uiHits.Count > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryGetBeganTouch(out Vector2 screenPos, out int fingerId)
        {
            #if ENABLE_INPUT_SYSTEM
            if (Touch.activeTouches.Count > 0)
            {
                var touch = Touch.activeTouches[0];
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    screenPos = touch.screenPosition;
                    fingerId = touch.finger.index;
                    return true;
                }
            }
            else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                screenPos = Touchscreen.current.primaryTouch.position.ReadValue();
                fingerId = Touchscreen.current.primaryTouch.touchId.ReadValue();
                return true;
            }
            #endif

            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                if (t.phase == UnityEngine.TouchPhase.Began)
                {
                    screenPos = t.position;
                    fingerId = t.fingerId;
                    return true;
                }
            }

            #if UNITY_EDITOR
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                screenPos = Mouse.current.position.ReadValue();
                fingerId = -1;
                return true;
            }
            #endif

            screenPos = Vector2.zero;
            fingerId = -1;
            return false;
        }
    }
}
