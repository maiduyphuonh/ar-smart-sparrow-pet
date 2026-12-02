using System;
using System.Collections.Generic;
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

        [Header("Thẩm Mỹ & Ẩn Lưới Vàng")]
        [SerializeField] private bool hidePlanesAfterPlace = true;
        [SerializeField] private bool autoAttachVisualHelpers = true;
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
        public void DisablePlacement() => _placementEnabled = false;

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
            if (_spawnedPet != null)
            {
                Destroy(_spawnedPet);
                _spawnedPet = null;
                _petController = null;
            }
            SetPlanesVisible(true);
            OnPetPlaced?.Invoke(null);
        }

        private void Update()
        {
            if (!_placementEnabled || Time.frameCount <= _ignoreTouchUntilFrame) return;

            if (!TryGetBeganTouch(out Vector2 touchPos, out int fingerId)) return;

            // Bỏ qua nếu người dùng đang bấm vào các nút UI 2D (Canvas uGUI hoặc OnGUI overlay)
            if (IsTouchOverBlockingUI(touchPos, fingerId))
            {
                return;
            }

            // ƯU TIÊN 1: Kiểm tra xem ngón tay có chạm trúng thân chú chim sẻ không
            if (_spawnedPet != null && _arCamera != null)
            {
                Ray ray = _arCamera.ScreenPointToRay(touchPos);
                if (Physics.Raycast(ray, out RaycastHit physHit, 10f))
                {
                    var hitPet = physHit.collider.GetComponentInParent<ARPetController>();
                    if (hitPet != null)
                    {
                        hitPet.OnPetted();
                        return;
                    }
                }
            }

            // Nếu đã đặt chim và đang khóa vị trí cố định -> không tự di chuyển khi chạm màn hình
            if (_spawnedPet != null && !allowTapToReposition)
            {
                return;
            }

            // ƯU TIÊN 2: Bắn tia AR xuống mặt bàn để đặt (hoặc di chuyển nếu allowTapToReposition = true)
            if (_raycastManager != null && _raycastManager.Raycast(touchPos, _arHits, TrackableType.Planes))
            {
                Pose hitPose = _arHits[0].pose;

                if (_spawnedPet == null)
                {
                    if (petPrefab == null)
                    {
                        Debug.LogWarning("[ARPlacement] Chưa gắn Pet Prefab vào ARPlacementController!");
                        return;
                    }

                    _spawnedPet = Instantiate(petPrefab, hitPose.position, hitPose.rotation);
                    _spawnedPet.transform.localScale = defaultScale;

                    // Tự động gắn ARPetController nếu prefab gốc chưa có
                    _petController = _spawnedPet.GetComponent<ARPetController>();
                    if (_petController == null)
                    {
                        _petController = _spawnedPet.AddComponent<ARPetController>();
                    }

                    _petController.LookAtCamera();
                    _petController.PlayAnim("Jump", 1.5f);
                    _petController.SetEye("Eyes_Happy");
                    _petController.BurstHearts(10);

                    if (hidePlanesAfterPlace)
                    {
                        SetPlanesVisible(false);
                    }
                    else if (placementReticle != null)
                    {
                        placementReticle.SetVisible(false);
                    }

                    OnPetPlaced?.Invoke(_spawnedPet);
                }
                else if (allowTapToReposition)
                {
                    _spawnedPet.transform.position = hitPose.position;
                    _petController?.LookAtCamera();
                    _petController?.PlayAnim("Bounce", 1.2f);
                }
            }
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
