using System;
using System.Collections;
using System.Collections.Generic;
using ARSmartPet.Core;
using UnityEngine;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Hiệu ứng ném món ăn/đồ uống 3D theo đường cong Bezier tới mỏ chú chim khi nhấn "Cho Ăn" hoặc quét AI Vision.
    /// Hỗ trợ 7 món COCO (apple, banana, orange, sandwich, bottle, cup, cake) dựng procedural Low-Poly URP.
    /// </summary>
    public class FeedAppleVFX : MonoBehaviour
    {
        [Header("Prefab Đồ Ăn Tùy Chọn (Chỉ dùng cho nút Cho Ăn táo thủ công nếu có)")]
        [SerializeField] private GameObject customApplePrefab;

        [Header("Cấu hình Đường Bay")]
        [SerializeField] private float flyDuration = 0.65f;
        [SerializeField] private float arcHeight = 0.35f;
        [SerializeField] private Vector3 mouthLocalOffset = new Vector3(0f, 0.42f, 0.28f);

        private bool _isFeeding = false;
        private ParticleSystem _crumbParticles;
        private GameObject _activeFoodObject;
        private readonly List<Material> _activeMaterials = new List<Material>();

        public bool IsFeeding => _isFeeding;
        public Vector3 MouthWorldPosition => transform.TransformPoint(mouthLocalOffset);

        public void EmitCrumbBurstAt(Vector3 worldPos, string foodItem, int count = 14)
        {
            EnsureCrumbParticles();
            if (_crumbParticles == null) return;

            var main = _crumbParticles.main;
            main.startColor = GetCrumbColor(NormalizeFoodItem(foodItem));
            _crumbParticles.transform.position = worldPos;
            _crumbParticles.Emit(Mathf.Max(1, count));
        }

        public void TriggerFeed(Action onEaten = null)
        {
            TriggerFeed("apple", onEaten, null);
        }

        public void TriggerFeed(string foodItem, Action onEaten = null, Action onApproaching = null)
        {
            if (_isFeeding) return;
            string normalizedItem = NormalizeFoodItem(foodItem);
            StartCoroutine(FeedRoutine(normalizedItem, null, onEaten, onApproaching));
        }

        /// <summary>
        /// Cho vật có sẵn ngoài cảnh (VD: quả táo trên cây AR) bay thẳng từ vị trí hiện tại tới mỏ chim.
        /// </summary>
        public void TriggerFeedFromWorld(Vector3 startWorldPos, string foodItem, Action onEaten = null, Action onApproaching = null)
        {
            if (_isFeeding) return;
            string normalizedItem = NormalizeFoodItem(foodItem);
            StartCoroutine(FeedRoutine(normalizedItem, startWorldPos, onEaten, onApproaching));
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            CleanupActiveFood();
            _isFeeding = false;
        }

        private IEnumerator FeedRoutine(string foodItem, Vector3? customStartWorldPos, Action onEaten, Action onApproaching)
        {
            _isFeeding = true;
            EnsureCrumbParticles();
            PetAudioManager.EnsureInstance().PlayWhoosh();

            Camera cam = Camera.main;
            Vector3 targetPos = transform.TransformPoint(mouthLocalOffset);
            Vector3 startPos = customStartWorldPos.HasValue
                ? customStartWorldPos.Value
                : (cam != null
                    ? cam.transform.position + cam.transform.forward * 0.35f - cam.transform.up * 0.12f
                    : targetPos + transform.forward * 0.6f + Vector3.up * 0.3f);

            Vector3 midPos = Vector3.Lerp(startPos, targetPos, 0.5f) + Vector3.up * arcHeight;

            _activeFoodObject = SpawnFoodObject(foodItem, startPos);
            Vector3 initialScale = _activeFoodObject.transform.localScale;

            bool approachedTriggered = false;
            float elapsed = 0f;
            while (elapsed < flyDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flyDuration);
                targetPos = transform.TransformPoint(mouthLocalOffset);

                if (!approachedTriggered && t >= 0.70f)
                {
                    approachedTriggered = true;
                    onApproaching?.Invoke();
                }

                // Nội suy Bezier bậc 2: P0 -> P1 -> P2
                Vector3 a = Vector3.Lerp(startPos, midPos, t);
                Vector3 b = Vector3.Lerp(midPos, targetPos, t);
                _activeFoodObject.transform.position = Vector3.Lerp(a, b, t);
                _activeFoodObject.transform.Rotate(Vector3.up, 360f * Time.deltaTime, Space.World);

                // Thu nhỏ ở 20% cuối khi chim đớp
                if (t > 0.8f)
                {
                    float shrink = 1f - ((t - 0.8f) / 0.2f);
                    _activeFoodObject.transform.localScale = initialScale * Mathf.Max(0.1f, shrink);
                }

                yield return null;
            }

            EmitCrumbBurstAt(transform.TransformPoint(mouthLocalOffset), foodItem, 14);

            CleanupActiveFood();
            onEaten?.Invoke();

            yield return new WaitForSeconds(0.35f);
            _isFeeding = false;
        }

        public static Color GetCrumbColor(string foodItem)
        {
            bool isDrinkOrWater = foodItem == "bottle" || foodItem == "cup" || foodItem == "waterball";
            if (isDrinkOrWater)
            {
                return new Color(0.45f, 0.85f, 1f, 1f);
            }
            if (foodItem == "rock")
            {
                return new Color(0.72f, 0.74f, 0.78f, 1f);
            }
            return new Color(1f, 0.85f, 0.45f, 1f);
        }

        public static string NormalizeFoodItem(string foodItem)
        {
            if (string.IsNullOrWhiteSpace(foodItem))
            {
                return "apple";
            }

            switch (foodItem.Trim().ToLowerInvariant())
            {
                case "bottle":
                case "cup":
                case "banana":
                case "orange":
                case "sandwich":
                case "cake":
                case "apple":
                case "waterball":
                case "leaf":
                case "rock":
                    return foodItem.Trim().ToLowerInvariant();
                default:
                    return "apple";
            }
        }

        private GameObject SpawnFoodObject(string foodItem, Vector3 pos)
        {
            CleanupActiveFood();

            if (foodItem == "apple" && customApplePrefab != null)
            {
                return Instantiate(customApplePrefab, pos, Quaternion.identity);
            }

            float s = Mathf.Max(0.045f, transform.lossyScale.x * 0.18f);
            return CreateFoodVisual(foodItem, pos, s, _activeMaterials);
        }

        /// <summary>
        /// Tạo mô hình 3D procedural Low-Poly URP (không gắn Collider) cho món ăn/đồ uống tại vị trí chỉ định.
        /// </summary>
        public static GameObject CreateFoodVisual(string foodItem, Vector3 pos, float uniformScale, List<Material> outMaterials)
        {
            string normalized = NormalizeFoodItem(foodItem);
            GameObject root = new GameObject($"Procedural_{normalized}");
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * Mathf.Max(0.01f, uniformScale);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            switch (normalized)
            {
                case "bottle":
                    BuildBottle(root.transform, litShader, outMaterials);
                    break;
                case "cup":
                    BuildCup(root.transform, litShader, outMaterials);
                    break;
                case "banana":
                    BuildBanana(root.transform, litShader, outMaterials);
                    break;
                case "orange":
                    BuildOrange(root.transform, litShader, outMaterials);
                    break;
                case "sandwich":
                    BuildSandwich(root.transform, litShader, outMaterials);
                    break;
                case "cake":
                    BuildCake(root.transform, litShader, outMaterials);
                    break;
                case "waterball":
                    BuildWaterBall(root.transform, litShader, outMaterials);
                    break;
                case "leaf":
                    BuildLeaf(root.transform, litShader, outMaterials);
                    break;
                case "rock":
                    BuildRock(root.transform, litShader, outMaterials);
                    break;
                default:
                    BuildApple(root.transform, litShader, outMaterials);
                    break;
            }

            return root;
        }

        public static void ReleaseMaterials(List<Material> materials)
        {
            if (materials == null) return;
            for (int i = 0; i < materials.Count; i++)
            {
                if (materials[i] != null)
                {
                    Destroy(materials[i]);
                }
            }
            materials.Clear();
        }

        private static void BuildApple(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Sphere, "AppleBody", Vector3.zero, Vector3.zero, new Vector3(1f, 0.92f, 1f), new Color(0.92f, 0.18f, 0.2f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "AppleStem", new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.14f, 0.28f, 0.14f), new Color(0.38f, 0.22f, 0.1f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cube, "AppleLeaf", new Vector3(0.22f, 0.68f, 0f), new Vector3(15f, 0f, -30f), new Vector3(0.42f, 0.08f, 0.24f), new Color(0.24f, 0.78f, 0.26f), shader, outMaterials);
        }

        private static void BuildBottle(Transform root, Shader shader, List<Material> outMaterials)
        {
            Color waterBlue = new Color(0.26f, 0.74f, 0.96f);
            CreatePart(root, PrimitiveType.Cylinder, "BottleBody", Vector3.zero, Vector3.zero, new Vector3(0.62f, 0.68f, 0.62f), waterBlue, shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "BottleLabel", new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.65f, 0.22f, 0.65f), new Color(0.96f, 0.98f, 1f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Sphere, "BottleShoulder", new Vector3(0f, 0.64f, 0f), Vector3.zero, new Vector3(0.62f, 0.34f, 0.62f), waterBlue, shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "BottleNeck", new Vector3(0f, 0.86f, 0f), Vector3.zero, new Vector3(0.26f, 0.18f, 0.26f), new Color(0.55f, 0.86f, 0.99f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "BottleCap", new Vector3(0f, 1.04f, 0f), Vector3.zero, new Vector3(0.30f, 0.11f, 0.30f), new Color(0.10f, 0.38f, 0.85f), shader, outMaterials);
        }

        private static void BuildCup(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Cylinder, "CupBody", Vector3.zero, Vector3.zero, new Vector3(0.76f, 0.52f, 0.76f), new Color(0.98f, 0.62f, 0.18f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "CupLid", new Vector3(0f, 0.52f, 0f), Vector3.zero, new Vector3(0.82f, 0.08f, 0.82f), new Color(0.96f, 0.96f, 0.96f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "CupStraw", new Vector3(0.14f, 0.82f, 0f), new Vector3(0f, 0f, -16f), new Vector3(0.10f, 0.42f, 0.10f), new Color(0.92f, 0.24f, 0.26f), shader, outMaterials);
        }

        private static void BuildBanana(Transform root, Shader shader, List<Material> outMaterials)
        {
            Color yellow = new Color(0.98f, 0.84f, 0.16f);
            Color warmYellow = new Color(0.95f, 0.78f, 0.12f);
            CreatePart(root, PrimitiveType.Capsule, "BananaMid", Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.34f, 0.48f, 0.34f), yellow, shader, outMaterials);
            CreatePart(root, PrimitiveType.Capsule, "BananaLeft", new Vector3(-0.46f, 0.16f, 0f), new Vector3(0f, 0f, 62f), new Vector3(0.28f, 0.34f, 0.28f), warmYellow, shader, outMaterials);
            CreatePart(root, PrimitiveType.Capsule, "BananaRight", new Vector3(0.46f, 0.16f, 0f), new Vector3(0f, 0f, 118f), new Vector3(0.28f, 0.34f, 0.28f), warmYellow, shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "BananaStem", new Vector3(0.72f, 0.32f, 0f), new Vector3(0f, 0f, -55f), new Vector3(0.14f, 0.14f, 0.14f), new Color(0.38f, 0.24f, 0.12f), shader, outMaterials);
        }

        private static void BuildOrange(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Sphere, "OrangeBody", Vector3.zero, Vector3.zero, new Vector3(1f, 0.95f, 1f), new Color(0.98f, 0.52f, 0.08f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "OrangeStem", new Vector3(0f, 0.50f, 0f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), new Color(0.26f, 0.48f, 0.18f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cube, "OrangeLeaf", new Vector3(0.18f, 0.54f, 0f), new Vector3(10f, 0f, -24f), new Vector3(0.36f, 0.07f, 0.20f), new Color(0.22f, 0.76f, 0.26f), shader, outMaterials);
        }

        private static void BuildSandwich(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Cube, "BreadBottom", new Vector3(0f, -0.22f, 0f), Vector3.zero, new Vector3(1.10f, 0.18f, 0.95f), new Color(0.86f, 0.64f, 0.34f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cube, "MeatLayer", new Vector3(0f, -0.07f, 0f), Vector3.zero, new Vector3(1.02f, 0.12f, 0.88f), new Color(0.68f, 0.26f, 0.18f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cube, "CheeseLayer", new Vector3(0f, 0.03f, 0f), new Vector3(0f, 12f, 0f), new Vector3(1.08f, 0.06f, 0.92f), new Color(0.98f, 0.80f, 0.20f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cube, "LettuceLayer", new Vector3(0f, 0.11f, 0f), new Vector3(0f, -8f, 0f), new Vector3(1.14f, 0.08f, 0.96f), new Color(0.28f, 0.78f, 0.28f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cube, "BreadTop", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(1.10f, 0.18f, 0.95f), new Color(0.88f, 0.66f, 0.36f), shader, outMaterials);
        }

        private static void BuildCake(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Cylinder, "CakeBase", new Vector3(0f, -0.10f, 0f), Vector3.zero, new Vector3(1.05f, 0.36f, 1.05f), new Color(0.96f, 0.82f, 0.58f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "CakeFrosting", new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(1.08f, 0.14f, 1.08f), new Color(0.98f, 0.94f, 0.96f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Sphere, "CakeBerry", new Vector3(0f, 0.54f, 0f), Vector3.zero, new Vector3(0.32f, 0.32f, 0.32f), new Color(0.92f, 0.16f, 0.26f), shader, outMaterials);
        }

        private static void BuildWaterBall(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Sphere, "WaterCore", Vector3.zero, Vector3.zero, new Vector3(0.95f, 0.95f, 0.95f), new Color(0.24f, 0.72f, 0.98f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Sphere, "WaterHighlight", new Vector3(-0.22f, 0.26f, 0.25f), Vector3.zero, new Vector3(0.28f, 0.28f, 0.28f), new Color(0.84f, 0.96f, 1f), shader, outMaterials);
        }

        private static void BuildLeaf(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Cube, "LeafBlade", Vector3.zero, new Vector3(12f, 18f, -15f), new Vector3(1.1f, 0.10f, 0.65f), new Color(0.82f, 0.46f, 0.16f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cylinder, "LeafStem", new Vector3(-0.62f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.08f, 0.26f, 0.08f), new Color(0.42f, 0.24f, 0.10f), shader, outMaterials);
        }

        private static void BuildRock(Transform root, Shader shader, List<Material> outMaterials)
        {
            CreatePart(root, PrimitiveType.Cube, "RockCore", Vector3.zero, new Vector3(18f, 24f, 12f), new Vector3(0.85f, 0.72f, 0.78f), new Color(0.46f, 0.48f, 0.52f), shader, outMaterials);
            CreatePart(root, PrimitiveType.Cube, "RockChip", new Vector3(0.26f, 0.22f, 0.14f), new Vector3(-20f, 35f, 10f), new Vector3(0.48f, 0.42f, 0.44f), new Color(0.58f, 0.60f, 0.64f), shader, outMaterials);
        }

        private static void CreatePart(
            Transform parent,
            PrimitiveType primitiveType,
            string partName,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Color color,
            Shader shader,
            List<Material> outMaterials)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = partName;

            Collider col = part.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.Euler(localEuler);
            part.transform.localScale = localScale;

            ApplyColor(part, shader, color, outMaterials);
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

        private static void ApplyColor(GameObject obj, Shader shader, Color color, List<Material> outMaterials)
        {
            var r = obj.GetComponent<MeshRenderer>();
            if (r == null || shader == null) return;
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            r.material = mat;
            outMaterials?.Add(mat);
        }

        private void CleanupActiveFood()
        {
            if (_activeFoodObject != null)
            {
                Destroy(_activeFoodObject);
                _activeFoodObject = null;
            }

            ReleaseMaterials(_activeMaterials);
        }
    }
}
