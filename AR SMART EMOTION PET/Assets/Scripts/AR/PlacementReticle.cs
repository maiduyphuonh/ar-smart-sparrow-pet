using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Vòng hồng tâm AR ngắm xuống mặt bàn bằng tia raycast ở chính giữa màn hình.
    /// Tự động hiển thị khi đang tìm mặt bàn và tự ẩn sau khi chú chim đã được đặt.
    /// </summary>
    public class PlacementReticle : MonoBehaviour
    {
        [Header("Cấu hình Hồng Tâm")]
        [SerializeField] private ARRaycastManager raycastManager;
        [SerializeField] private float radius = 0.08f;
        [SerializeField] private float lineWidth = 0.005f;
        [SerializeField] private Color reticleColor = new Color(0.25f, 0.92f, 0.72f, 0.9f);
        [SerializeField] private int segments = 40;

        private GameObject _visualRoot;
        private LineRenderer _ringRenderer;
        private static readonly List<ARRaycastHit> _hits = new List<ARRaycastHit>();
        private bool _isActive = true;

        public bool HasValidPose { get; private set; }
        public Pose CurrentPose { get; private set; }

        private void Awake()
        {
            if (raycastManager == null)
            {
                raycastManager = FindFirstObjectByType<ARRaycastManager>();
            }
            BuildVisual();
        }

        private void BuildVisual()
        {
            _visualRoot = new GameObject("ARPlacementReticleVisual");
            _visualRoot.transform.SetParent(transform, false);

            _ringRenderer = _visualRoot.AddComponent<LineRenderer>();
            _ringRenderer.useWorldSpace = false;
            _ringRenderer.loop = true;
            _ringRenderer.positionCount = segments;
            _ringRenderer.startWidth = lineWidth;
            _ringRenderer.endWidth = lineWidth;
            _ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ringRenderer.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                Material mat = new Material(shader);
                mat.color = reticleColor;
                _ringRenderer.material = mat;
            }
            _ringRenderer.startColor = reticleColor;
            _ringRenderer.endColor = reticleColor;

            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * step;
                _ringRenderer.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.004f, Mathf.Sin(angle) * radius));
            }

            _visualRoot.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            _isActive = visible;
            if (!visible && _visualRoot != null)
            {
                _visualRoot.SetActive(false);
                HasValidPose = false;
            }
        }

        private void Update()
        {
            if (!_isActive || raycastManager == null || _visualRoot == null) return;

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            bool hitPlane = raycastManager.Raycast(center, _hits, TrackableType.PlaneWithinPolygon)
                         || raycastManager.Raycast(center, _hits, TrackableType.PlaneWithinInfinity);
            if (hitPlane && _hits.Count > 0)
            {
                CurrentPose = _hits[0].pose;
                HasValidPose = true;

                _visualRoot.SetActive(true);
                _visualRoot.transform.SetPositionAndRotation(CurrentPose.position, CurrentPose.rotation);

                // Đổi sắc nhẹ để nhận biết mặt phẳng dọc (tường) so với mặt phẳng ngang (bàn)
                if (_ringRenderer != null)
                {
                    bool isVertical = Mathf.Abs(Vector3.Dot(CurrentPose.up, Vector3.up)) < 0.5f;
                    Color c = isVertical ? new Color(0.42f, 0.76f, 1f, 0.92f) : reticleColor;
                    _ringRenderer.startColor = c;
                    _ringRenderer.endColor = c;
                    if (_ringRenderer.material != null) _ringRenderer.material.color = c;
                }

                // Nhịp thở nhẹ để người dùng biết đang quét đúng mặt phẳng
                float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.08f;
                _visualRoot.transform.localScale = Vector3.one * pulse;
            }
            else
            {
                HasValidPose = false;
                _visualRoot.SetActive(false);
            }
        }
    }
}
