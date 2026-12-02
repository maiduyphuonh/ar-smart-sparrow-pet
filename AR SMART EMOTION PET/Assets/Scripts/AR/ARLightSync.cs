using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Đồng bộ ánh sáng thật ngoài đời (ARKit / ARCore Light Estimation) vào Directional Light của Scene
    /// để chú chim sẻ 3D hòa quyện tự nhiên theo độ sáng và nhiệt độ màu trong phòng.
    /// </summary>
    public class ARLightSync : MonoBehaviour
    {
        [Header("Tham chiếu Ánh sáng (Tự động tìm nếu bỏ trống)")]
        [SerializeField] private ARCameraManager arCameraManager;
        [SerializeField] private Light sceneDirectionalLight;

        [Header("Cân chỉnh mượt")]
        [SerializeField] private float minIntensity = 0.45f;
        [SerializeField] private float maxIntensity = 1.65f;
        [SerializeField] private float smoothSpeed = 6f;

        private float _targetIntensity = 1.0f;
        private Color _targetColor = Color.white;
        private bool _hasEstimate = false;

        private void Awake()
        {
            if (arCameraManager == null)
            {
                arCameraManager = FindFirstObjectByType<ARCameraManager>();
            }
            if (sceneDirectionalLight == null)
            {
                sceneDirectionalLight = FindMainDirectionalLight();
            }
        }

        private void OnEnable()
        {
            if (arCameraManager == null) return;

            // Yêu cầu AR Foundation 6.3+ ước lượng độ sáng & nhiệt độ màu môi trường
            arCameraManager.requestedLightEstimation =
                LightEstimation.AmbientIntensity |
                LightEstimation.AmbientColor |
                LightEstimation.MainLightDirection |
                LightEstimation.MainLightIntensity;

            arCameraManager.frameReceived += OnCameraFrameReceived;
        }

        private void OnDisable()
        {
            if (arCameraManager != null)
            {
                arCameraManager.frameReceived -= OnCameraFrameReceived;
            }
        }

        private void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            ARLightEstimationData le = args.lightEstimation;

            if (le.averageBrightness.HasValue)
            {
                _targetIntensity = Mathf.Clamp(le.averageBrightness.Value * 1.4f, minIntensity, maxIntensity);
                _hasEstimate = true;
            }
            else if (le.averageMainLightBrightness.HasValue)
            {
                _targetIntensity = Mathf.Clamp(le.averageMainLightBrightness.Value * 1.4f, minIntensity, maxIntensity);
                _hasEstimate = true;
            }

            if (le.colorCorrection.HasValue)
            {
                _targetColor = le.colorCorrection.Value;
                _hasEstimate = true;
            }
            else if (le.averageColorTemperature.HasValue)
            {
                _targetColor = Mathf.CorrelatedColorTemperatureToRGB(le.averageColorTemperature.Value);
                _hasEstimate = true;
            }
            else if (le.mainLightColor.HasValue)
            {
                _targetColor = le.mainLightColor.Value;
                _hasEstimate = true;
            }

            if (sceneDirectionalLight != null && le.mainLightDirection.HasValue)
            {
                sceneDirectionalLight.transform.rotation = Quaternion.LookRotation(le.mainLightDirection.Value);
            }
        }

        private void Update()
        {
            if (!_hasEstimate || sceneDirectionalLight == null) return;

            sceneDirectionalLight.intensity = Mathf.Lerp(sceneDirectionalLight.intensity, _targetIntensity, Time.deltaTime * smoothSpeed);
            sceneDirectionalLight.color = Color.Lerp(sceneDirectionalLight.color, _targetColor, Time.deltaTime * smoothSpeed);
        }

        private static Light FindMainDirectionalLight()
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in lights)
            {
                if (l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                {
                    return l;
                }
            }
            return null;
        }
    }
}
