using System.Collections.Generic;
using UnityEngine;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Trang trí tiểu cảnh xung quanh chú chim để góc nhìn AR sinh động hơn:
    /// - Nếu bạn đã tải Asset Store (cây, cỏ, nấm, đá, hoa) và kéo vào customPropPrefabs -> tự xếp vòng cung quanh chim.
    /// - Nếu chưa tải gì (customPropPrefabs trống) -> tự dựng tiểu cảnh Low-Poly mini (cụm cỏ xanh, hoa nhỏ, viên cuội).
    /// </summary>
    public class PetDioramaDecorator : MonoBehaviour
    {
        [Header("Bật/Tắt Tiểu Cảnh")]
        [SerializeField] private bool enableDiorama = true;

        [Header("Prefab Từ Asset Store (Tùy chọn - kéo vào sau khi tải pack Free)")]
        [SerializeField] private GameObject[] customPropPrefabs;
        [SerializeField] private float customPropScale = 0.35f;
        [SerializeField] private float ringDistance = 0.85f;

        [Header("Tiểu Cảnh Tự Động (Khi chưa kéo Asset Store)")]
        [SerializeField] private bool buildProceduralPropsWhenEmpty = false;
        [SerializeField] private int grassTuftCount = 7;
        [SerializeField] private int pebbleCount = 5;

        private GameObject _dioramaRoot;
        private readonly List<Material> _createdMaterials = new List<Material>();

        private void Start()
        {
            if (enableDiorama)
            {
                RebuildDiorama();
            }
        }

        private void OnDestroy()
        {
            foreach (var mat in _createdMaterials)
            {
                if (mat != null) Destroy(mat);
            }
            _createdMaterials.Clear();
        }

        public void RebuildDiorama()
        {
            if (_dioramaRoot != null)
            {
                Destroy(_dioramaRoot);
            }

            _dioramaRoot = new GameObject("PetDioramaProps");
            _dioramaRoot.transform.SetParent(transform, false);

            if (customPropPrefabs != null && customPropPrefabs.Length > 0)
            {
                SpawnCustomAssetStoreProps();
            }
            else if (buildProceduralPropsWhenEmpty)
            {
                BuildProceduralNatureProps();
            }
        }

        private void SpawnCustomAssetStoreProps()
        {
            int count = customPropPrefabs.Length;
            // Xếp vòng cung ở hai bên và phía sau chú chim để không che mặt trước
            float startAngle = 35f;
            float endAngle = 325f;

            for (int i = 0; i < count; i++)
            {
                GameObject prefab = customPropPrefabs[i];
                if (prefab == null) continue;

                float t = count == 1 ? 0.5f : (float)i / (count - 1);
                float angleDeg = Mathf.Lerp(startAngle, endAngle, t);
                float rad = angleDeg * Mathf.Deg2Rad;
                float dist = ringDistance + (i % 2 == 0 ? 0.08f : -0.05f);

                Vector3 localPos = new Vector3(Mathf.Sin(rad) * dist, 0f, Mathf.Cos(rad) * dist);
                GameObject item = Instantiate(prefab, _dioramaRoot.transform, false);
                item.transform.localPosition = localPos;
                item.transform.localRotation = Quaternion.Euler(0f, angleDeg + 180f, 0f);
                item.transform.localScale = Vector3.one * customPropScale;

                // Tắt collider trên đồ trang trí để không chắn thao tác chạm vuốt ve chú chim
                foreach (var col in item.GetComponentsInChildren<Collider>())
                {
                    col.enabled = false;
                }
            }
        }

        private void BuildProceduralNatureProps()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material grassMat = CreateLitMaterial(litShader, new Color(0.28f, 0.76f, 0.32f));
            Material stemMat = CreateLitMaterial(litShader, new Color(0.22f, 0.62f, 0.25f));
            Material stoneMat = CreateLitMaterial(litShader, new Color(0.58f, 0.6f, 0.64f));
            Material flowerYellow = CreateLitMaterial(litShader, new Color(1f, 0.85f, 0.22f));
            Material flowerPink = CreateLitMaterial(litShader, new Color(1f, 0.52f, 0.7f));

            // 1. Các cụm cỏ & hoa mini mọc thành vòng quanh ngoài hào quang (chừa lối phía trước +Z)
            for (int i = 0; i < grassTuftCount; i++)
            {
                float t = grassTuftCount == 1 ? 0.5f : (float)i / (grassTuftCount - 1);
                float angleDeg = Mathf.Lerp(40f, 320f, t);
                float rad = angleDeg * Mathf.Deg2Rad;
                float dist = ringDistance + ((i % 2 == 0) ? 0.05f : -0.06f);

                Vector3 basePos = new Vector3(Mathf.Sin(rad) * dist, 0f, Mathf.Cos(rad) * dist);
                CreateGrassTuft(basePos, angleDeg, grassMat, i % 2 == 0 ? flowerYellow : flowerPink, i % 3 == 0, stemMat);
            }

            // 2. Vài viên sỏi cuội nhỏ tạo cảm giác tự nhiên
            for (int i = 0; i < pebbleCount; i++)
            {
                float angleDeg = 55f + i * (250f / Mathf.Max(1, pebbleCount - 1));
                float rad = angleDeg * Mathf.Deg2Rad;
                float dist = ringDistance - 0.14f + (i % 2) * 0.06f;

                GameObject pebble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pebble.name = "Pebble_" + i;
                Destroy(pebble.GetComponent<Collider>());
                pebble.transform.SetParent(_dioramaRoot.transform, false);
                pebble.transform.localPosition = new Vector3(Mathf.Sin(rad) * dist, 0.02f, Mathf.Cos(rad) * dist);
                pebble.transform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
                pebble.transform.localScale = new Vector3(0.11f, 0.055f, 0.085f);
                pebble.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;
            }
        }

        private void CreateGrassTuft(Vector3 basePos, float yaw, Material grassMat, Material flowerMat, bool withFlower, Material stemMat)
        {
            GameObject tuft = new GameObject("GrassTuft");
            tuft.transform.SetParent(_dioramaRoot.transform, false);
            tuft.transform.localPosition = basePos;
            tuft.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // 3 ngọn cỏ chụm nhẹ theo góc khác nhau
            for (int b = 0; b < 3; b++)
            {
                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(blade.GetComponent<Collider>());
                blade.transform.SetParent(tuft.transform, false);
                float tiltX = -15f + b * 14f;
                float tiltZ = (b - 1) * 18f;
                float height = 0.12f + (b % 2) * 0.045f;
                blade.transform.localPosition = new Vector3((b - 1) * 0.02f, height * 0.45f, 0f);
                blade.transform.localRotation = Quaternion.Euler(tiltX, b * 35f, tiltZ);
                blade.transform.localScale = new Vector3(0.025f, height, 0.018f);
                blade.GetComponent<MeshRenderer>().sharedMaterial = b == 1 ? stemMat : grassMat;
            }

            if (withFlower)
            {
                GameObject blossom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(blossom.GetComponent<Collider>());
                blossom.transform.SetParent(tuft.transform, false);
                blossom.transform.localPosition = new Vector3(0.01f, 0.16f, 0.01f);
                blossom.transform.localScale = new Vector3(0.065f, 0.045f, 0.065f);
                blossom.GetComponent<MeshRenderer>().sharedMaterial = flowerMat;
            }
        }

        private Material CreateLitMaterial(Shader shader, Color color)
        {
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            _createdMaterials.Add(mat);
            return mat;
        }
    }
}
