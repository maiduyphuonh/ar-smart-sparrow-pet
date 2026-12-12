using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using ARSmartPet.Cloud;
using ARSmartPet.Core;
using ARSmartPet.Net;
using ARSmartPet.Pet;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Chụp khung hình camera AR (XRCpuImage <= 640px, chuẩn hóa hướng Portrait trên iOS),
    /// gửi tới YOLOv8n ONNX Vision Backend qua BackendClient, kích hoạt chim ăn táo 3D
    /// và đồng bộ chỉ số + nhật ký "vision" lên Firebase Realtime Database REST.
    /// </summary>
    public class ARFoodScanner : MonoBehaviour
    {
        private enum PendingFoodState
        {
            None,
            Hovering,
            Throwing
        }

        public static ARFoodScanner Instance { get; private set; }

        public event Action<VisionResponseDto> OnScanCompleted;
        public event Action<VisionResponseDto, bool> OnPendingThrowResolved;
        public event Action<string> OnStatusChanged;

        [Header("Tham chiếu Hệ thống (Tự động tìm nếu bỏ trống)")]
        [SerializeField] private ARCameraManager arCameraManager;
        [SerializeField] private BackendClient backendClient;
        [SerializeField] private FirebaseRestClient firebaseClient;

        [Header("Cấu hình Chụp & Nén Ảnh Vision")]
        [Tooltip("Cạnh dài tối đa (pixel) trước khi nén JPG gửi lên YOLOv8n.")]
        [Range(320, 1024)]
        [SerializeField] private int maxImageDimension = 640;

        [Range(40, 95)]
        [SerializeField] private int jpgQuality = 75;

        [Tooltip("Xoay 90 độ theo chiều kim đồng hồ cho ảnh XRCpuImage cảm biến Landscape khi iPhone cầm dọc Portrait.")]
        [SerializeField] private bool rotatePortraitOnIOS = true;

        [Tooltip("Thời gian chờ tối thiểu (giây) giữa 2 lần quét AI liên tiếp.")]
        [Range(0.5f, 5f)]
        [SerializeField] private float scanCooldownSeconds = 1.5f;

        [Header("Tích hợp Stats & Test Nhanh (N3 — tắt khi N4 nối HUDController & PetStats)")]
        [Tooltip("Tạm cộng trực tiếp hunger/mood/coin vào FirebaseRestClient.LatestStats nếu chưa có PetStats.")]
        [SerializeField] private bool applyStatsDirectly = false;

        [Tooltip("Hiện nút OnGUI tạm 'Quet Do An (AI)' để kiểm chứng trên iPhone ở N3 (tắt ở N4 khi có Canvas HUD).")]
        [SerializeField] private bool showDebugScanOverlay = false;

        [Header("Cấu hình Hiện Món Chờ & Vuốt Ném 3D")]
        [SerializeField] private float hoverDistance = 0.44f;
        [SerializeField] private float hoverVerticalOffset = -0.11f;
        [SerializeField] private float hoverVisualScale = 0.068f;
        [SerializeField] private float minSwipeUpPixels = 55f;

        [Header("Fallback Test trong Unity Editor (Tùy chọn)")]
        [Tooltip("Kéo 1 ảnh đồ ăn (táo/chuối/chai nước) vào đây để test trực tiếp với Docker backend từ Unity Editor.")]
        [SerializeField] private Texture2D editorTestFoodTexture;

        private bool _isScanning;
        private bool _requestDispatched;
        private float _scanStartedTime;
        private float _lastScanEndTime = -10f;
        private Coroutine _scanCoroutine;
        private Coroutine _throwCoroutine;
        private PendingFoodState _pendingState = PendingFoodState.None;
        private VisionResponseDto _pendingResponse;
        private string _pendingItemName;
        private float _pendingConfidence;
        private GameObject _pendingFoodObj;
        private readonly List<Material> _pendingMaterials = new List<Material>();
        private GUIStyle _statusBoxStyle;
        private GUIStyle _scanBtnStyle;

        public bool IsScanning => _isScanning;
        public bool HasPendingFood => _pendingState != PendingFoodState.None;
        public bool IsAwaitingSwipeThrow => _pendingState == PendingFoodState.Hovering;
        public bool IsThrowingFood => _pendingState == PendingFoodState.Throwing;
        public string LastStatusText { get; private set; } = "AI Vision: San sang quet do an";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveDependencies();
        }

        private void Update()
        {
            // Guard chống kẹt _isScanning nếu BackendClient bị disable độc lập giữa chừng
            if (_isScanning && _requestDispatched)
            {
                bool backendInactive = backendClient == null || !backendClient.isActiveAndEnabled;
                bool orphanedRequest = backendClient != null && !backendClient.IsRequestInFlight && (Time.unscaledTime - _scanStartedTime > 1f);
                if (backendInactive || orphanedRequest)
                {
                    _isScanning = false;
                    _requestDispatched = false;
                    _lastScanEndTime = Time.unscaledTime;
                    SetStatus("AI Vision: Yeu cau bi gian doan, thu lai nhe");
                }
            }
        }

        private void LateUpdate()
        {
            if (_pendingState != PendingFoodState.Hovering || _pendingFoodObj == null)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 targetPos = GetHoverWorldPosition(cam);
                _pendingFoodObj.transform.position = Vector3.Lerp(_pendingFoodObj.transform.position, targetPos, Time.unscaledDeltaTime * 18f);
            }

            _pendingFoodObj.transform.Rotate(Vector3.up, 72f * Time.unscaledDeltaTime, Space.World);
        }

        private void OnDisable()
        {
            if (_scanCoroutine != null)
            {
                StopCoroutine(_scanCoroutine);
                _scanCoroutine = null;
            }
            CancelPendingFood(silent: true);
            _isScanning = false;
            _requestDispatched = false;
            ARPlacementController.ClearGuiBlockRect("ARFoodScanner");
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void ResolveDependencies()
        {
            if (arCameraManager == null)
            {
                arCameraManager = FindFirstObjectByType<ARCameraManager>();
            }
            if (backendClient == null)
            {
                backendClient = BackendClient.Instance ?? FindFirstObjectByType<BackendClient>();
            }
            if (firebaseClient == null)
            {
                firebaseClient = FirebaseRestClient.Instance ?? FindFirstObjectByType<FirebaseRestClient>();
            }
        }

        /// <summary>
        /// Gọi từ nút UI (N4 HUDController) hoặc nút OnGUI tạm (N3) để chụp ảnh camera AR và nhận diện đồ ăn.
        /// </summary>
        public void TriggerScan()
        {
            ResolveDependencies();

            if (_isScanning)
            {
                Debug.Log("[ARFoodScanner] Đang xử lý quét AI, bỏ qua lần bấm trùng.");
                return;
            }

            if (Time.unscaledTime - _lastScanEndTime < scanCooldownSeconds)
            {
                return;
            }

            if (backendClient == null)
            {
                SetStatus("AI Vision: Chua gan BackendClient trong Scene");
                Debug.LogWarning("[ARFoodScanner] Không tìm thấy BackendClient trong Scene.");
                return;
            }

            // Chặn trước để tránh bị BackendClient bỏ qua mà không gọi callback onComplete
            if (backendClient.IsRequestInFlight)
            {
                Debug.LogWarning("[ARFoodScanner] BackendClient đang bận request khác.");
                return;
            }

            CancelPendingFood(silent: true);

            _isScanning = true;
            _requestDispatched = false;
            _scanStartedTime = Time.unscaledTime;
            SetStatus("AI Vision: Dang chup & phan tich...");
            PetAudioManager.EnsureInstance().PlayCameraShutter();

            if (_scanCoroutine != null)
            {
                StopCoroutine(_scanCoroutine);
            }
            _scanCoroutine = StartCoroutine(CaptureAndSendRoutine());
        }

        /// <summary>
        /// Đợi WaitForEndOfFrame trước khi chụp ảnh để tránh gọi cam.Render/ReadPixels giữa pha OnGUI (SRP/URP).
        /// </summary>
        private IEnumerator CaptureAndSendRoutine()
        {
            yield return new WaitForEndOfFrame();
            _scanCoroutine = null;

            if (backendClient == null || !backendClient.isActiveAndEnabled || backendClient.IsRequestInFlight)
            {
                _isScanning = false;
                _requestDispatched = false;
                _lastScanEndTime = Time.unscaledTime;
                SetStatus("AI Vision: Backend dang ban hoac chua san sang");
                yield break;
            }

            byte[] jpgBytes = CaptureCameraFrameJpg();
            if (jpgBytes == null || jpgBytes.Length == 0)
            {
                _isScanning = false;
                _requestDispatched = false;
                _lastScanEndTime = Time.unscaledTime;
                SetStatus("AI Vision: Khong chup duoc khung hinh camera");
                Debug.LogWarning("[ARFoodScanner] Không thu được khung hình JPG để gửi Vision API.");
                yield break;
            }

            Debug.Log($"[ARFoodScanner] Đã chụp khung hình JPG ({jpgBytes.Length / 1024f:0.1} KB), đang gửi tới {backendClient.Config.GetVisionUrl()}");
            _requestDispatched = true;
            _scanStartedTime = Time.unscaledTime;
            backendClient.ScanFoodImage(jpgBytes, HandleVisionResponse);
        }

        private void HandleVisionResponse(VisionResponseDto response)
        {
            _isScanning = false;
            _requestDispatched = false;
            _lastScanEndTime = Time.unscaledTime;

            if (response == null)
            {
                SetStatus("AI Vision: Loi phan hoi may chu");
                PetAudioManager.Instance?.PlayWarn();
                return;
            }

            ARPetController pet = ARPetController.Instance;

            if (response.found)
            {
                PetAudioManager.Instance?.PlaySuccessChime();
                string itemName = string.IsNullOrWhiteSpace(response.food_item) ? "food" : response.food_item.Trim();
                float clampedConf = Mathf.Clamp01(response.confidence);
                int percent = Mathf.RoundToInt(clampedConf * 100f);

                _pendingResponse = response;
                _pendingItemName = itemName;
                _pendingConfidence = clampedConf;
                ShowPendingFoodHover();

                string guideStatus = pet != null
                    ? $"AI: {itemName} ({percent}%) - Vuot len de nem cho Pip!"
                    : $"AI: {itemName} ({percent}%) - Dat Pip len ban roi vuot nem!";
                SetStatus(guideStatus);
                Debug.Log($"[ARFoodScanner] Đã nhận diện {itemName} ({clampedConf:0.00}), đang hiện món 3D chờ người chơi vuốt ném.");
            }
            else
            {
                PetAudioManager.Instance?.PlayWarn();
                SetStatus("AI: Chua thay do an (thu dua gan hon / Cho An)");
                Debug.Log($"[ARFoodScanner] Không phát hiện đồ ăn hoặc fallback offline: {response.message}");

                if (pet != null)
                {
                    pet.LookAtCamera();
                    pet.PlayAnim(string.IsNullOrWhiteSpace(response.animation) ? "Bounce" : response.animation, 1.8f);
                    pet.SetEye(string.IsNullOrWhiteSpace(response.eyes) ? "Eyes_Blink" : response.eyes);
                    string fallbackMsg = string.IsNullOrWhiteSpace(response.message)
                        ? "Chíp chíp! Mình chưa thấy đồ ăn nào, bạn thử đưa lại gần hơn nhé!"
                        : response.message;
                    pet.Speak(fallbackMsg, 3.5f);
                }
            }

            OnScanCompleted?.Invoke(response);
        }

        /// <summary>
        /// Thử ném món ăn 3D đang lơ lửng trước màn hình theo thao tác vuốt của người dùng.
        /// Trả về true nếu sự kiện vuốt đã được xử lý (tránh kích hoạt nhầm swipe của Pip).
        /// </summary>
        public bool TryThrowPendingFood(Vector2 swipeStartScreenPos, Vector2 swipeDeltaScreen)
        {
            if (_pendingState != PendingFoodState.Hovering || _pendingResponse == null)
            {
                return false;
            }

            if (swipeDeltaScreen.y < minSwipeUpPixels)
            {
                if (swipeDeltaScreen.magnitude >= minSwipeUpPixels)
                {
                    SetStatus("Hay vuot huong len ve phia Pip de nem!");
                }
                return true;
            }

            ARPetController pet = ARPetController.Instance;
            if (pet == null)
            {
                PetAudioManager.Instance?.PlayWarn();
                SetStatus("Hay dat Pip len ban truoc roi vuot nem nhe!");
                return true;
            }

            if (_pendingFoodObj == null)
            {
                ShowPendingFoodHover();
            }

            if (_throwCoroutine != null)
            {
                StopCoroutine(_throwCoroutine);
            }
            _pendingState = PendingFoodState.Throwing;
            PetAudioManager.EnsureInstance().PlayWhoosh();
            _throwCoroutine = StartCoroutine(ThrowFoodRoutine(pet, swipeStartScreenPos, swipeDeltaScreen));
            return true;
        }

        /// <summary>
        /// Hủy món ăn đang chờ ném (khi chuyển sang Mini-Game, Reset chỗ đứng, hoặc quét món mới).
        /// </summary>
        public void CancelPendingFood(bool silent = false)
        {
            if (_throwCoroutine != null)
            {
                StopCoroutine(_throwCoroutine);
                _throwCoroutine = null;
            }

            DestroyPendingFoodVisual();
            _pendingResponse = null;
            _pendingItemName = null;
            _pendingConfidence = 0f;
            _pendingState = PendingFoodState.None;

            if (!silent)
            {
                SetStatus("AI Vision: San sang quet do an");
            }
        }

        private void ShowPendingFoodHover()
        {
            DestroyPendingFoodVisual();
            if (_pendingResponse == null)
            {
                _pendingState = PendingFoodState.None;
                return;
            }

            Camera cam = Camera.main;
            Vector3 spawnPos = cam != null ? GetHoverWorldPosition(cam) : Vector3.forward * hoverDistance;
            _pendingFoodObj = FeedAppleVFX.CreateFoodVisual(_pendingItemName, spawnPos, hoverVisualScale, _pendingMaterials);
            _pendingState = PendingFoodState.Hovering;
        }

        private Vector3 GetHoverWorldPosition(Camera cam)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 3.2f) * 0.012f;
            return cam.transform.position
                + cam.transform.forward * hoverDistance
                + cam.transform.up * (hoverVerticalOffset + bob);
        }

        private void DestroyPendingFoodVisual()
        {
            if (_pendingFoodObj != null)
            {
                Destroy(_pendingFoodObj);
                _pendingFoodObj = null;
            }
            FeedAppleVFX.ReleaseMaterials(_pendingMaterials);
        }

        private IEnumerator ThrowFoodRoutine(ARPetController pet, Vector2 swipeStartScreenPos, Vector2 swipeDeltaScreen)
        {
            Camera cam = Camera.main;
            if (cam == null || _pendingFoodObj == null || _pendingResponse == null)
            {
                _throwCoroutine = null;
                if (_pendingResponse != null)
                {
                    ShowPendingFoodHover();
                }
                else
                {
                    _pendingState = PendingFoodState.None;
                }
                yield break;
            }

            Vector3 startPos = _pendingFoodObj.transform.position;
            Vector3 petTarget = pet.GetFoodTargetWorldPosition();
            Vector3 petScreen = cam.WorldToScreenPoint(petTarget);
            bool petInFront = petScreen.z > 0.12f;

            float targetDist = petInFront
                ? Mathf.Clamp(Vector3.Distance(startPos, petTarget), 0.45f, 3.8f)
                : 1.4f;
            float flightTime = Mathf.Lerp(0.42f, 0.62f, Mathf.Clamp01((targetDist - 0.5f) / 2.2f));
            float swipePower01 = Mathf.Clamp01((swipeDeltaScreen.y - minSwipeUpPixels) / (Mathf.Max(200f, Screen.height) * 0.35f));

            float aimScreenX = Mathf.Clamp(
                swipeStartScreenPos.x + swipeDeltaScreen.x * 1.15f,
                -Screen.width * 0.35f,
                Screen.width * 1.35f
            );

            float aimScreenY;
            if (petInFront)
            {
                float shortThrowDrop = swipePower01 < 0.15f
                    ? Screen.height * 0.12f * (1f - swipePower01 / 0.15f)
                    : 0f;
                float overThrowLift = swipePower01 > 0.85f
                    ? Screen.height * 0.08f * ((swipePower01 - 0.85f) / 0.15f)
                    : 0f;
                aimScreenY = petScreen.y - shortThrowDrop + overThrowLift;
            }
            else
            {
                aimScreenY = Screen.height * Mathf.Lerp(0.42f, 0.62f, swipePower01);
            }

            Vector3 aimPoint = cam.ScreenPointToRay(new Vector2(aimScreenX, aimScreenY)).GetPoint(targetDist);
            Vector3 gravity = new Vector3(0f, -4.4f, 0f);
            Vector3 velocity = (aimPoint - startPos - 0.5f * gravity * (flightTime * flightTime)) / flightTime;

            Vector3 pos = startPos;
            float maxFlightTime = Mathf.Max(1.05f, flightTime + 0.55f);
            float elapsed = 0f;
            bool hitPet = false;

            while (elapsed < maxFlightTime)
            {
                if (pet == null || _pendingFoodObj == null)
                {
                    break;
                }

                float dt = Time.deltaTime;
                elapsed += dt;
                Vector3 prevPos = pos;

                velocity += gravity * dt;
                pos += velocity * dt;
                _pendingFoodObj.transform.position = pos;
                _pendingFoodObj.transform.Rotate(new Vector3(1f, 0.7f, 0.3f), 420f * dt, Space.World);

                Vector3 currentTarget = pet.GetFoodTargetWorldPosition();
                float hitRadius = Mathf.Clamp(pet.transform.lossyScale.x * 0.68f, 0.22f, 0.45f);
                if (DistancePointToSegment(currentTarget, prevPos, pos) <= hitRadius)
                {
                    hitPet = true;
                    break;
                }

                float floorY = pet.transform.position.y - 0.03f;
                if (elapsed > 0.18f && pos.y <= floorY && velocity.y < 0f)
                {
                    break;
                }

                yield return null;
            }

            _throwCoroutine = null;
            DestroyPendingFoodVisual();

            VisionResponseDto resolvedResponse = _pendingResponse;
            string resolvedItem = _pendingItemName ?? "food";
            float resolvedConf = _pendingConfidence;

            if (hitPet && pet != null && resolvedResponse != null)
            {
                _pendingResponse = null;
                _pendingItemName = null;
                _pendingConfidence = 0f;
                _pendingState = PendingFoodState.None;

                int percent = Mathf.RoundToInt(resolvedConf * 100f);
                if (IsHardDrinkContainer(resolvedItem))
                {
                    SetStatus($"AI: Choi trung {resolvedItem} ({percent}%) -5M");
                }
                else
                {
                    SetStatus($"AI: {resolvedItem} ({percent}%) +{resolvedResponse.hunger_restore}H +{resolvedResponse.mood_bonus}M +{resolvedResponse.coin_bonus}C");
                }
                pet.OnThrownFoodHit(resolvedResponse.animation, resolvedResponse.eyes, resolvedResponse.message, resolvedItem);
                SyncVisionSuccessToFirebase(resolvedResponse, resolvedItem, resolvedConf);
                OnPendingThrowResolved?.Invoke(resolvedResponse, true);
                yield break;
            }

            PetAudioManager.Instance?.PlayWarn();
            if (resolvedResponse != null)
            {
                SetStatus($"AI: Nem hut {resolvedItem}! Vuot huong ve Pip de thu lai");
                OnPendingThrowResolved?.Invoke(resolvedResponse, false);
                yield return new WaitForSeconds(0.22f);

                if (_pendingResponse == resolvedResponse && _pendingState == PendingFoodState.Throwing)
                {
                    ShowPendingFoodHover();
                }
            }
            else
            {
                _pendingState = PendingFoodState.None;
            }
        }

        private static float DistancePointToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float sqrLen = ab.sqrMagnitude;
            if (sqrLen <= 1e-6f)
            {
                return Vector3.Distance(point, a);
            }

            float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / sqrLen);
            Vector3 projection = a + ab * t;
            return Vector3.Distance(point, projection);
        }

        public static bool IsHardDrinkContainer(string foodItem)
        {
            string normalized = FeedAppleVFX.NormalizeFoodItem(foodItem);
            return normalized == "bottle" || normalized == "cup";
        }

        private void SyncVisionSuccessToFirebase(VisionResponseDto response, string itemName, float confidence)
        {
            bool isHardContainer = IsHardDrinkContainer(itemName);
            PetStats petStats = PetStats.Instance ?? FindFirstObjectByType<PetStats>();
            if (petStats != null)
            {
                if (isHardContainer)
                {
                    string emotion = FeedAppleVFX.NormalizeFoodItem(itemName) == "bottle" ? "sad" : "dizzy";
                    petStats.ApplyInteractiveThrow(itemName, 0, -5, emotion);
                }
                else
                {
                    petStats.ApplyVisionReward(response);
                }
            }

            if (firebaseClient == null)
            {
                firebaseClient = FirebaseRestClient.Instance ?? FindFirstObjectByType<FirebaseRestClient>();
            }
            if (firebaseClient == null) return;

            if (petStats == null && applyStatsDirectly)
            {
                FirebasePetStatsDto stats = firebaseClient.LatestStats ?? FirebasePetStatsDto.CreateDefault();
                if (isHardContainer)
                {
                    stats.mood = Mathf.Clamp(stats.mood - 5, 0, 100);
                    stats.lastEmotion = "dizzy";
                }
                else
                {
                    stats.hunger = Mathf.Clamp(stats.hunger + Mathf.Max(0, response.hunger_restore), 0, 100);
                    stats.mood = Mathf.Clamp(stats.mood + Mathf.Max(0, response.mood_bonus), 0, 100);
                    stats.coin = Mathf.Max(0, stats.coin + Mathf.Max(0, response.coin_bonus));
                    stats.lastEmotion = "excited";
                }
                firebaseClient.SaveStats(stats, immediate: true);
            }

            string eventDetail = string.Format(CultureInfo.InvariantCulture, "{0} ({1:0.00})", itemName, confidence);
            firebaseClient.LogEvent("vision", eventDetail);
        }

        private void SetStatus(string statusText)
        {
            LastStatusText = statusText;
            OnStatusChanged?.Invoke(statusText);
        }

        /// <summary>
        /// Ưu tiên chụp XRCpuImage từ ARCameraManager (ảnh camera thật sạch UI/3D trên iOS ARKit).
        /// Nếu không có AR camera (VD Unity Editor), fallback sang editorTestFoodTexture hoặc Camera.main.
        /// </summary>
        private byte[] CaptureCameraFrameJpg()
        {
            if (TryCaptureFromARCameraCpuImage(out byte[] arBytes))
            {
                return arBytes;
            }

            return CaptureEditorOrCameraFallbackJpg();
        }

        private bool TryCaptureFromARCameraCpuImage(out byte[] jpgBytes)
        {
            jpgBytes = null;

            if (arCameraManager == null || !arCameraManager.TryAcquireLatestCpuImage(out XRCpuImage cpuImage))
            {
                return false;
            }

            Texture2D rawTex = null;
            Texture2D finalTex = null;
            GCHandle pinnedHandle = default;

            using (cpuImage)
            {
                try
                {
                    Vector2Int outDims = ComputeDownscaledDimensions(cpuImage.width, cpuImage.height, maxImageDimension);
                    TextureFormat targetFormat = cpuImage.FormatSupported(TextureFormat.RGB24)
                        ? TextureFormat.RGB24
                        : TextureFormat.RGBA32;

                    var conversionParams = new XRCpuImage.ConversionParams
                    {
                        inputRect = new RectInt(0, 0, cpuImage.width, cpuImage.height),
                        outputDimensions = outDims,
                        outputFormat = targetFormat,
                        // Lật trục X (đảo thứ tự hàng) để khớp gốc tọa độ bottom-left của Texture2D Unity
                        transformation = XRCpuImage.Transformation.MirrorX
                    };

                    int requiredBytes = cpuImage.GetConvertedDataSize(conversionParams);
                    byte[] rawBuffer = new byte[requiredBytes];

                    pinnedHandle = GCHandle.Alloc(rawBuffer, GCHandleType.Pinned);
                    cpuImage.Convert(conversionParams, pinnedHandle.AddrOfPinnedObject(), rawBuffer.Length);

                    rawTex = new Texture2D(outDims.x, outDims.y, targetFormat, false);
                    rawTex.LoadRawTextureData(rawBuffer);
                    rawTex.Apply(false, false);

                    bool shouldRotatePortrait =
                        rotatePortraitOnIOS &&
                        Application.platform == RuntimePlatform.IPhonePlayer &&
                        outDims.x > outDims.y &&
                        Screen.height > Screen.width;

                    finalTex = shouldRotatePortrait ? RotateTexture90CW(rawTex) : rawTex;
                    jpgBytes = finalTex.EncodeToJPG(jpgQuality);
                    return jpgBytes != null && jpgBytes.Length > 0;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[ARFoodScanner] Lỗi convert XRCpuImage: {e.Message}");
                    jpgBytes = null;
                    return false;
                }
                finally
                {
                    if (pinnedHandle.IsAllocated)
                    {
                        pinnedHandle.Free();
                    }
                    if (finalTex != null && finalTex != rawTex)
                    {
                        Destroy(finalTex);
                    }
                    if (rawTex != null)
                    {
                        Destroy(rawTex);
                    }
                }
            }
        }

        private byte[] CaptureEditorOrCameraFallbackJpg()
        {
            // 1. Nếu có ảnh test trong Inspector (chỉ dùng test nhanh trên Editor hoặc khi không có ARKit)
            if (editorTestFoodTexture != null)
            {
                return EncodeTextureResizedToJpg(editorTestFoodTexture, maxImageDimension, jpgQuality);
            }

            // 2. Chụp khung hình hiện tại từ Camera.main
            Camera cam = Camera.main;
            if (cam == null)
            {
                return null;
            }

            Vector2Int dims = ComputeDownscaledDimensions(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height), maxImageDimension);
            RenderTexture rt = RenderTexture.GetTemporary(dims.x, dims.y, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            Texture2D tex = null;

            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(dims.x, dims.y, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, dims.x, dims.y), 0, 0);
                tex.Apply(false, false);
                return tex.EncodeToJPG(jpgQuality);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ARFoodScanner] Lỗi chụp fallback Camera.main: {e.Message}");
                return null;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null)
                {
                    Destroy(tex);
                }
            }
        }

        private static byte[] EncodeTextureResizedToJpg(Texture2D source, int maxDim, int quality)
        {
            Vector2Int dims = ComputeDownscaledDimensions(source.width, source.height, maxDim);
            RenderTexture rt = RenderTexture.GetTemporary(dims.x, dims.y, 0, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            Texture2D readable = null;

            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                readable = new Texture2D(dims.x, dims.y, TextureFormat.RGB24, false);
                readable.ReadPixels(new Rect(0, 0, dims.x, dims.y), 0, 0);
                readable.Apply(false, false);
                return readable.EncodeToJPG(quality);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ARFoodScanner] Lỗi encode editorTestFoodTexture: {e.Message}");
                return null;
            }
            finally
            {
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (readable != null)
                {
                    Destroy(readable);
                }
            }
        }

        private static Vector2Int ComputeDownscaledDimensions(int srcWidth, int srcHeight, int maxDim)
        {
            int w = Mathf.Max(1, srcWidth);
            int h = Mathf.Max(1, srcHeight);
            int longest = Mathf.Max(w, h);
            if (longest <= maxDim)
            {
                return new Vector2Int(w, h);
            }

            float scale = (float)maxDim / longest;
            int outW = Mathf.Clamp(Mathf.RoundToInt(w * scale), 1, w);
            int outH = Mathf.Clamp(Mathf.RoundToInt(h * scale), 1, h);
            return new Vector2Int(outW, outH);
        }

        /// <summary>
        /// Xoay Texture2D 90 độ theo chiều kim đồng hồ (CW) trong hệ tọa độ bottom-left của Unity
        /// để ảnh cảm biến camera sau ARKit (Landscape) dựng thẳng Portrait trước khi gửi YOLOv8n.
        /// </summary>
        private static Texture2D RotateTexture90CW(Texture2D source)
        {
            int srcW = source.width;
            int srcH = source.height;
            Color32[] srcPixels = source.GetPixels32();
            Color32[] dstPixels = new Color32[srcW * srcH];

            for (int y = 0; y < srcH; y++)
            {
                int rowOffset = y * srcW;
                for (int x = 0; x < srcW; x++)
                {
                    int newX = y;
                    int newY = srcW - 1 - x;
                    dstPixels[newY * srcH + newX] = srcPixels[rowOffset + x];
                }
            }

            Texture2D rotated = new Texture2D(srcH, srcW, TextureFormat.RGB24, false);
            rotated.SetPixels32(dstPixels);
            rotated.Apply(false, false);
            return rotated;
        }

        private void OnGUI()
        {
            if (!showDebugScanOverlay)
            {
                ARPlacementController.ClearGuiBlockRect("ARFoodScanner");
                return;
            }

            float w = Screen.width;
            float h = Screen.height;
            float barH = 92f;
            float btnW = 270f;
            // Đặt phía trên thanh debug FirebaseRestClient (y = h - 103) và dưới ChatPanelUI (y = 0..415)
            float y = Mathf.Max(430f, h - 220f);

            ARPlacementController.SetGuiBlockRect("ARFoodScanner", new Rect(0f, y - 8f, w, barH + 16f));

            if (_statusBoxStyle == null)
            {
                _statusBoxStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 20,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = true
                };
            }

            if (_scanBtnStyle == null)
            {
                _scanBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 22
                };
            }

            GUI.Box(new Rect(20f, y, w - btnW - 55f, barH), LastStatusText, _statusBoxStyle);

            bool prevEnabled = GUI.enabled;
            GUI.enabled = !_isScanning;
            string btnLabel = _isScanning ? "Dang quet AI..." : "Quet Do An (AI)";
            if (GUI.Button(new Rect(w - btnW - 20f, y, btnW, barH), btnLabel, _scanBtnStyle))
            {
                TriggerScan();
            }
            GUI.enabled = prevEnabled;
        }
    }
}
