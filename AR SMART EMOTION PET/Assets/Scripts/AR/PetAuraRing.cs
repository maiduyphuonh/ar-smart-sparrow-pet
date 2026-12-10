using UnityEngine;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Tạo hiệu ứng đứng sân khấu tự nhiên ngay dưới chân chú chim AR:
    /// 1. Contact Shadow (bóng tiếp xúc tròn mềm) giúp chim bám chặt mặt bàn dù trong phòng thiếu sáng.
    /// 2. Shadow Catcher Plane (tùy chọn nhận bóng đổ Directional Light thật nếu gán URPShadowCatcher).
    /// 3. Vòng hào quang RingPulse phát sáng nhẹ xung quanh chim.
    /// </summary>
    public class PetAuraRing : MonoBehaviour
    {
        [Header("Contact Shadow (Bóng mềm dưới chân chim)")]
        [SerializeField] private bool enableContactShadow = true;
        [SerializeField] private float shadowSize = 1.1f;
        [SerializeField] private float shadowAlpha = 0.55f;

        [Header("Bóng đổ thời gian thực (Shadow Catcher Shader)")]
        [SerializeField] private bool enableRealtimeShadowPlane = true;
        [SerializeField] private float shadowPlaneSize = 3.4f;

        [Header("Vòng hào quang RingPulse")]
        [SerializeField] private bool enableAuraRing = true;
        [SerializeField] private float ringRadius = 1.05f;
        [SerializeField] private float ringWidth = 0.025f;
        [SerializeField] private Color ringColor = new Color(0.45f, 0.88f, 1f, 0.65f);
        [SerializeField] private float pulseSpeed = 2.2f;

        private LineRenderer _ring;
        private Material _ringMat;
        private Texture2D _shadowTex;
        private const int Segments = 48;

        public void SetLevelVisual(int level)
        {
            if (level >= 3)
            {
                ringColor = new Color(1f, 0.88f, 0.28f, 0.85f);
                ringWidth = 0.036f;
                pulseSpeed = 3.0f;
            }
            else if (level == 2)
            {
                ringColor = new Color(0.98f, 0.78f, 0.30f, 0.75f);
                ringWidth = 0.030f;
                pulseSpeed = 2.6f;
            }
            else
            {
                ringColor = new Color(0.45f, 0.88f, 1f, 0.65f);
                ringWidth = 0.025f;
                pulseSpeed = 2.2f;
            }

            if (_ring != null)
            {
                _ring.startWidth = ringWidth;
                _ring.endWidth = ringWidth;
            }
            if (_ringMat != null)
            {
                _ringMat.color = ringColor;
                if (_ringMat.HasProperty("_BaseColor")) _ringMat.SetColor("_BaseColor", ringColor);
            }
        }

        private void Awake()
        {
            if (enableContactShadow) BuildContactShadow();
            if (enableRealtimeShadowPlane) BuildRealtimeShadowCatcher();
            if (enableAuraRing) BuildAuraRing();
        }

        private void OnDestroy()
        {
            if (_shadowTex != null) Destroy(_shadowTex);
        }

        private void BuildContactShadow()
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "PetContactShadow";
            Destroy(quad.GetComponent<Collider>());

            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.003f, 0f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(shadowSize, shadowSize, 1f);

            _shadowTex = CreateRadialShadowTexture(64);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");

            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            if (shader != null)
            {
                Material mat = new Material(shader);
                ConfigureTransparentUnlitMaterial(mat, new Color(0f, 0f, 0f, shadowAlpha), _shadowTex);
                renderer.material = mat;
            }
        }

        private void BuildRealtimeShadowCatcher()
        {
            Shader shadowCatcher = Resources.Load<Shader>("Shaders/URPShadowCatcher")
                                ?? Shader.Find("Custom/URPShadowCatcher");
            if (shadowCatcher == null) return;

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plane.name = "PetRealtimeShadowCatcher";
            Destroy(plane.GetComponent<Collider>());

            plane.transform.SetParent(transform, false);
            plane.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            plane.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            plane.transform.localScale = new Vector3(shadowPlaneSize, shadowPlaneSize, 1f);

            var renderer = plane.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.material = new Material(shadowCatcher);
        }

        private void BuildAuraRing()
        {
            GameObject ringObj = new GameObject("PetAuraRingFX");
            ringObj.transform.SetParent(transform, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.006f, 0f);

            _ring = ringObj.AddComponent<LineRenderer>();
            _ring.useWorldSpace = false;
            _ring.loop = true;
            _ring.positionCount = Segments;
            _ring.startWidth = ringWidth;
            _ring.endWidth = ringWidth;
            _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ring.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _ringMat = new Material(shader);
                ConfigureTransparentUnlitMaterial(_ringMat, ringColor, null);
                _ring.material = _ringMat;
            }
            _ring.startColor = ringColor;
            _ring.endColor = ringColor;

            UpdateRingPoints(ringRadius);
        }

        private void Update()
        {
            if (_ring == null) return;

            float wave = Mathf.Sin(Time.time * pulseSpeed);
            float currentRadius = ringRadius + wave * 0.04f;
            UpdateRingPoints(currentRadius);

            Color c = ringColor;
            c.a = ringColor.a * (0.65f + 0.35f * (wave * 0.5f + 0.5f));
            _ring.startColor = c;
            _ring.endColor = c;
        }

        private void UpdateRingPoints(float radius)
        {
            float step = Mathf.PI * 2f / Segments;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * step;
                _ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }

        private static void ConfigureTransparentUnlitMaterial(Material mat, Color color, Texture2D tex)
        {
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
        }

        private static Texture2D CreateRadialShadowTexture(int size)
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
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha; // Mờ dần tự nhiên ra mép
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
