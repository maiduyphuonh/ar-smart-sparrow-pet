using System;
using System.Collections;
using UnityEngine;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Hiệu ứng ném quả táo 3D theo đường cong Bezier tới mỏ chú chim khi nhấn "Cho Ăn".
    /// Tự động dùng prefab từ Asset Store nếu được gắn vào customApplePrefab; nếu để trống sẽ tự dựng quả táo 3D Low-Poly.
    /// </summary>
    public class FeedAppleVFX : MonoBehaviour
    {
        [Header("Prefab Đồ Ăn Tùy Chọn (Kéo từ Asset Store nếu có)")]
        [SerializeField] private GameObject customApplePrefab;

        [Header("Cấu hình Đường Bay")]
        [SerializeField] private float flyDuration = 0.65f;
        [SerializeField] private float arcHeight = 0.35f;
        [SerializeField] private Vector3 mouthLocalOffset = new Vector3(0f, 0.42f, 0.28f);

        private bool _isFeeding = false;
        private ParticleSystem _crumbParticles;

        public bool IsFeeding => _isFeeding;

        public void TriggerFeed(Action onEaten = null)
        {
            if (_isFeeding) return;
            StartCoroutine(FeedRoutine(onEaten));
        }

        private IEnumerator FeedRoutine(Action onEaten)
        {
            _isFeeding = true;
            EnsureCrumbParticles();

            Camera cam = Camera.main;
            Vector3 targetPos = transform.TransformPoint(mouthLocalOffset);
            Vector3 startPos = cam != null
                ? cam.transform.position + cam.transform.forward * 0.35f - cam.transform.up * 0.12f
                : targetPos + transform.forward * 0.6f + Vector3.up * 0.3f;

            Vector3 midPos = Vector3.Lerp(startPos, targetPos, 0.5f) + Vector3.up * arcHeight;

            GameObject apple = SpawnAppleObject(startPos);
            Vector3 initialScale = apple.transform.localScale;

            float elapsed = 0f;
            while (elapsed < flyDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flyDuration);
                targetPos = transform.TransformPoint(mouthLocalOffset);

                // Nội suy Bezier bậc 2: P0 -> P1 -> P2
                Vector3 a = Vector3.Lerp(startPos, midPos, t);
                Vector3 b = Vector3.Lerp(midPos, targetPos, t);
                apple.transform.position = Vector3.Lerp(a, b, t);
                apple.transform.Rotate(Vector3.up, 360f * Time.deltaTime, Space.World);

                // Thu nhỏ ở 20% cuối khi chim đớp
                if (t > 0.8f)
                {
                    float shrink = 1f - ((t - 0.8f) / 0.2f);
                    apple.transform.localScale = initialScale * Mathf.Max(0.1f, shrink);
                }

                yield return null;
            }

            if (_crumbParticles != null)
            {
                _crumbParticles.transform.position = transform.TransformPoint(mouthLocalOffset);
                _crumbParticles.Emit(14);
            }

            Destroy(apple);
            onEaten?.Invoke();

            yield return new WaitForSeconds(0.4f);
            _isFeeding = false;
        }

        private GameObject SpawnAppleObject(Vector3 pos)
        {
            if (customApplePrefab != null)
            {
                GameObject custom = Instantiate(customApplePrefab, pos, Quaternion.identity);
                return custom;
            }

            // Tự tạo quả táo 3D Low-Poly bằng URP Material (không cần tải asset ngoài)
            GameObject root = new GameObject("ProceduralApple");
            root.transform.position = pos;
            float s = Mathf.Max(0.045f, transform.lossyScale.x * 0.18f);
            root.transform.localScale = Vector3.one * s;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "AppleBody";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(1f, 0.92f, 1f);
            ApplyColor(body, litShader, new Color(0.92f, 0.18f, 0.2f));

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "AppleStem";
            Destroy(stem.GetComponent<Collider>());
            stem.transform.SetParent(root.transform, false);
            stem.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            stem.transform.localScale = new Vector3(0.14f, 0.28f, 0.14f);
            ApplyColor(stem, litShader, new Color(0.38f, 0.22f, 0.1f));

            GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "AppleLeaf";
            Destroy(leaf.GetComponent<Collider>());
            leaf.transform.SetParent(root.transform, false);
            leaf.transform.localPosition = new Vector3(0.22f, 0.68f, 0f);
            leaf.transform.localRotation = Quaternion.Euler(15f, 0f, -30f);
            leaf.transform.localScale = new Vector3(0.42f, 0.08f, 0.24f);
            ApplyColor(leaf, litShader, new Color(0.24f, 0.78f, 0.26f));

            return root;
        }

        private void EnsureCrumbParticles()
        {
            if (_crumbParticles != null) return;

            GameObject psObj = new GameObject("AppleCrumbFX");
            psObj.transform.SetParent(transform, false);
            _crumbParticles = psObj.AddComponent<ParticleSystem>();

            var main = _crumbParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.026f);
            main.gravityModifier = 0.6f;
            main.startColor = new Color(1f, 0.85f, 0.45f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;

            var emission = _crumbParticles.emission;
            emission.enabled = false;

            var shape = _crumbParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;
        }

        private static void ApplyColor(GameObject obj, Shader shader, Color color)
        {
            var r = obj.GetComponent<MeshRenderer>();
            if (r == null || shader == null) return;
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            r.material = mat;
        }
    }
}
