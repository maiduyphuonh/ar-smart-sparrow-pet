using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ARSmartPet.UI
{
    /// <summary>
    /// Hiệu ứng nút bấm nhún đàn hồi (Spring Punch) tạo cảm giác bấm sướng tay kiểu game thương mại.
    /// </summary>
    public class UIButtonPunch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Vector3 _baseScale = Vector3.one;
        private bool _captured;
        private float _targetMul = 1f;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (_baseScale == Vector3.zero) _baseScale = Vector3.one;
            _captured = true;
        }

        private void OnEnable()
        {
            if (_captured) transform.localScale = _baseScale;
            _targetMul = 1f;
        }

        private void Update()
        {
            if (!_captured) return;
            Vector3 desired = _baseScale * _targetMul;
            if ((transform.localScale - desired).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, desired, Mathf.Clamp01(Time.unscaledDeltaTime * 20f));
            }
        }

        public void OnPointerDown(PointerEventData eventData) => _targetMul = 0.92f;
        public void OnPointerUp(PointerEventData eventData) => _targetMul = 1f;
        public void OnPointerExit(PointerEventData eventData) => _targetMul = 1f;
    }

    /// <summary>
    /// Thư viện Sprite 2D phong cách Cozy Casual Mobile Game (HD 96-256px, có bevel 3D, viền outline & gradient).
    /// Tự tổng hợp tại runtime/Editor, không dùng emoji Unicode để tránh lỗi ô vuông trên iOS.
    /// </summary>
    public static class ProceduralUISprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly List<Texture2D> Textures = new List<Texture2D>();

        // --- Panel, Nút 3D Glossy, Thanh trượt ---
        public static Sprite RoundedPanel => GetOrCreate("StyledCard", () => BuildStyledCardSprite(96, 24f, 26));
        public static Sprite RoundedButton => GetOrCreate("GlossyButton", () => BuildGlossyButtonSprite(96, 26f, 28));
        public static Sprite PillBar => GetOrCreate("PillBar", () => BuildPillSprite(64, 18));
        public static Sprite Circle => GetOrCreate("Circle", () => BuildCircleSprite(96, Color.white, Color.clear, 0f));
        public static Sprite SunGlow => GetOrCreate("SunGlow", BuildSunGlowSprite);
        public static Sprite TreeHole => GetOrCreate("TreeHole", BuildTreeHoleSprite);

        // --- Background 2D cho 2 Mini-Game ---
        public static Sprite SkyGradient => GetOrCreate("SkyGradient", BuildSkyGradientSprite);
        public static Sprite SunsetGradient => GetOrCreate("SunsetGradient", BuildSunsetGradientSprite);
        public static Sprite GardenGradient => GetOrCreate("GardenGradient", BuildGardenGradientSprite);
        public static Sprite MenuGradient => GetOrCreate("MenuGradient", BuildMenuGradientSprite);
        public static Sprite HillFar => GetOrCreate("HillFar", () => BuildHillSprite("HillFar", 256, 128, new Color(0.28f, 0.66f, 0.56f), new Color(0.20f, 0.52f, 0.46f), 1.0f, 0.55f));
        public static Sprite HillNear => GetOrCreate("HillNear", () => BuildHillSprite("HillNear", 256, 128, new Color(0.24f, 0.64f, 0.34f), new Color(0.16f, 0.48f, 0.24f), 2.0f, 0.38f));
        public static Sprite SunsetHillFar => GetOrCreate("SunsetHillFar", () => BuildHillSprite("SunsetHillFar", 256, 128, new Color(0.42f, 0.24f, 0.48f), new Color(0.28f, 0.14f, 0.36f), 1.0f, 0.54f));
        public static Sprite SunsetHillNear => GetOrCreate("SunsetHillNear", () => BuildHillSprite("SunsetHillNear", 256, 128, new Color(0.24f, 0.12f, 0.32f), new Color(0.14f, 0.08f, 0.22f), 2.0f, 0.38f));
        public static Sprite FluffyCloud => GetOrCreate("FluffyCloud", BuildFluffyCloudSprite);
        public static Sprite GrassStrip => GetOrCreate("GrassStrip", BuildGrassStripSprite);
        public static Sprite SparkleDot => GetOrCreate("SparkleDot", BuildSparkleDotSprite);

        // --- Bộ Icon 2D HD có viền dark outline ---
        public static Sprite Apple => GetOrCreate("Icon_Apple", () => BuildAppleIcon(false));
        public static Sprite GoldenApple => GetOrCreate("Icon_GoldenApple", () => BuildAppleIcon(true));
        public static Sprite Rock => GetOrCreate("Icon_Rock", BuildRockIcon);
        public static Sprite Leaf => GetOrCreate("Icon_Leaf", BuildLeafIcon);
        public static Sprite WaterBall => GetOrCreate("Icon_WaterBall", BuildWaterBallIcon);
        public static Sprite Coin => GetOrCreate("Icon_Coin", BuildCoinIcon);
        public static Sprite Heart => GetOrCreate("Icon_Heart", BuildHeartIcon);
        public static Sprite HungerFood => GetOrCreate("Icon_Hunger", BuildHungerIcon);
        public static Sprite Worm => GetOrCreate("Icon_Worm", BuildWormIcon);
        public static Sprite Grain => GetOrCreate("Icon_Grain", BuildGrainIcon);
        public static Sprite Strawberry => GetOrCreate("Icon_Strawberry", BuildStrawberryIcon);
        public static Sprite Wasp => GetOrCreate("Icon_Wasp", BuildWaspIcon);
        public static Sprite Thorn => GetOrCreate("Icon_Thorn", BuildThornIcon);
        public static Sprite Pause => GetOrCreate("Icon_Pause", BuildPauseIcon);
        public static Sprite Crown => GetOrCreate("Icon_Crown", BuildCrownIcon);
        public static Sprite Star => GetOrCreate("Icon_Star", BuildStarIcon);
        public static Sprite StormCloud => GetOrCreate("Icon_StormCloud", BuildStormCloudIcon);
        public static Sprite SoccerBall => GetOrCreate("Icon_SoccerBall", BuildSoccerBallIcon);
        public static Sprite WoodPaddle => GetOrCreate("WoodPaddle", BuildWoodPaddleSprite);
        public static Sprite CanopyArch => GetOrCreate("CanopyArch", BuildCanopyArchSprite);

        public static Sprite GetThrowItemIcon(string itemKind)
        {
            return itemKind switch
            {
                "waterball" => WaterBall,
                "leaf" => Leaf,
                "rock" => Rock,
                _ => Apple
            };
        }

        private static Sprite GetOrCreate(string key, System.Func<Sprite> factory)
        {
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null) return existing;
            Sprite created = factory();
            if (created != null) Cache[key] = created;
            return created;
        }

        private static Sprite FinishSprite(string name, Texture2D tex, Vector4 border = default, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            tex.name = name;
            tex.wrapMode = wrap;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            Textures.Add(tex);

            Rect rect = new Rect(0f, 0f, tex.width, tex.height);
            Sprite sp = border == default
                ? Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f)
                : Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sp.name = name;
            return sp;
        }

        /// <summary>
        /// Thẻ nền bo tròn có viền sáng nhẹ ở trên và viền mảnh xung quanh (nhân với Image.color).
        /// </summary>
        private static Sprite BuildStyledCardSprite(int size, float radius, int borderPx)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float innerHalf = half - radius;

            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - innerHalf, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - innerHalf, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    if (alpha <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Gradient dọc nhẹ + viền sáng mỏng quanh mép
                    float v = Mathf.Lerp(0.88f, 1.04f, ny);
                    if (dist > -2.6f)
                    {
                        v = ny > 0.5f ? 1.18f : 0.78f;
                    }
                    tex.SetPixel(x, y, new Color(v, v, v, alpha));
                }
            }
            return FinishSprite("StyledCard", tex, new Vector4(borderPx, borderPx, borderPx, borderPx));
        }

        /// <summary>
        /// Nút bấm 3D kiểu Casual Mobile Game: cạnh trên có ánh sáng bóng, cạnh đáy có viền nổi tạo chiều sâu.
        /// </summary>
        private static Sprite BuildGlossyButtonSprite(int size, float radius, int borderPx)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float innerHalf = half - radius;

            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - innerHalf, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - innerHalf, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    if (alpha <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float shade = Mathf.Lerp(0.84f, 1.08f, ny);
                    // Viền đáy đậm giả lập nút 3D dày
                    if (ny < 0.14f) shade *= 0.76f;
                    // Dải ánh sáng bóng phía trên nút
                    else if (ny > 0.76f && dist < -4f) shade = Mathf.Min(1.22f, shade + 0.14f);
                    // Viền mảnh ngoài cùng
                    if (dist > -2.4f) shade *= 0.85f;

                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }
            return FinishSprite("GlossyButton", tex, new Vector4(borderPx, borderPx, borderPx, borderPx));
        }

        private static Sprite BuildPillSprite(int size, int borderPx)
        {
            return BuildStyledCardSprite(size, size * 0.45f, borderPx);
        }

        private static Sprite BuildCircleSprite(int size, Color fill, Color rim, float rimWidth)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float r = half - 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                    float a = Mathf.Clamp01(r - d + 0.8f);
                    Color c = (rimWidth > 0f && d > r - rimWidth) ? rim : fill;
                    c.a *= a;
                    tex.SetPixel(x, y, c);
                }
            }
            return FinishSprite("Circle", tex);
        }

        private static Sprite BuildSunGlowSprite()
        {
            int s = 128;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(s * 0.5f, s * 0.5f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / (s * 0.5f);
                    if (d >= 1f) { tex.SetPixel(x, y, Color.clear); continue; }

                    Color core = new Color(1f, 0.96f, 0.68f, 1f);
                    Color mid = new Color(1f, 0.84f, 0.30f, 1f);
                    if (d < 0.46f) tex.SetPixel(x, y, Color.Lerp(core, mid, d / 0.46f));
                    else
                    {
                        float halo = Mathf.Pow(1f - (d - 0.46f) / 0.54f, 2.2f) * 0.58f;
                        tex.SetPixel(x, y, new Color(1f, 0.88f, 0.40f, halo));
                    }
                }
            }
            return FinishSprite("SunGlow", tex);
        }

        private static Sprite BuildSkyGradientSprite()
        {
            int w = 8, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color top = new Color(0.16f, 0.54f, 0.92f);
            Color mid = new Color(0.45f, 0.80f, 0.98f);
            Color horizon = new Color(0.96f, 0.92f, 0.74f);
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                Color c = t < 0.42f ? Color.Lerp(horizon, mid, t / 0.42f) : Color.Lerp(mid, top, (t - 0.42f) / 0.58f);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            return FinishSprite("SkyGradient", tex);
        }

        private static Sprite BuildGardenGradientSprite()
        {
            int w = 64, h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color top = new Color(0.14f, 0.42f, 0.28f);
            Color mid = new Color(0.22f, 0.54f, 0.30f);
            Color bot = new Color(0.12f, 0.30f, 0.18f);
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                Color baseCol = ny < 0.5f ? Color.Lerp(bot, mid, ny * 2f) : Color.Lerp(mid, top, (ny - 0.5f) * 2f);
                for (int x = 0; x < w; x++)
                {
                    float nx = ((float)x / (w - 1) - 0.5f) * 2f;
                    float vig = 1f - nx * nx * 0.18f;
                    tex.SetPixel(x, y, new Color(baseCol.r * vig, baseCol.g * vig, baseCol.b * vig, 1f));
                }
            }
            return FinishSprite("GardenGradient", tex);
        }

        private static Sprite BuildMenuGradientSprite()
        {
            int w = 8, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color top = new Color(0.11f, 0.22f, 0.36f);
            Color mid = new Color(0.16f, 0.36f, 0.48f);
            Color bot = new Color(0.10f, 0.26f, 0.26f);
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                Color c = t < 0.5f ? Color.Lerp(bot, mid, t * 2f) : Color.Lerp(mid, top, (t - 0.5f) * 2f);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            return FinishSprite("MenuGradient", tex);
        }

        private static Sprite BuildHillSprite(string name, int w, int h, Color topColor, Color botColor, float waves, float baseHeight)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float hillTop = baseHeight + Mathf.Sin(u * Mathf.PI * 2f * waves) * 0.16f + Mathf.Cos(u * Mathf.PI * 4f * waves) * 0.06f;
                float pixelTop = hillTop * h;
                for (int y = 0; y < h; y++)
                {
                    float diff = pixelTop - y;
                    if (diff <= -1f) { tex.SetPixel(x, y, Color.clear); continue; }
                    float a = Mathf.Clamp01(diff + 1f);
                    float grad = Mathf.Clamp01((float)y / Mathf.Max(1f, pixelTop));
                    Color c = Color.Lerp(botColor, topColor, grad);
                    if (diff < 3.5f) c = Color.Lerp(c, Color.white, 0.12f);
                    c.a = a;
                    tex.SetPixel(x, y, c);
                }
            }
            return FinishSprite(name, tex, default, TextureWrapMode.Repeat);
        }

        private static Sprite BuildFluffyCloudSprite()
        {
            int w = 160, h = 80;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector3[] puffs =
            {
                new Vector3(44f, 34f, 24f),
                new Vector3(74f, 44f, 30f),
                new Vector3(106f, 40f, 26f),
                new Vector3(126f, 32f, 20f)
            };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float minD = 999f;
                    for (int i = 0; i < puffs.Length; i++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(puffs[i].x, puffs[i].y)) - puffs[i].z;
                        if (d < minD) minD = d;
                    }
                    // Làm phẳng đáy mây nhẹ
                    if (y < 20f) minD = Mathf.Max(minD, 20f - y);

                    float a = Mathf.Clamp01(1f - minD * 0.6f);
                    if (a <= 0.01f) { tex.SetPixel(x, y, Color.clear); continue; }
                    float ny = Mathf.Clamp01((y - 20f) / 50f);
                    Color c = Color.Lerp(new Color(0.86f, 0.93f, 1f, a), new Color(1f, 1f, 1f, a), ny);
                    tex.SetPixel(x, y, c);
                }
            }
            return FinishSprite("FluffyCloud", tex);
        }

        private static Sprite BuildGrassStripSprite()
        {
            int w = 128, h = 96;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color grassLight = new Color(0.32f, 0.78f, 0.32f);
            Color grassDark = new Color(0.18f, 0.56f, 0.24f);
            Color dirtTop = new Color(0.46f, 0.30f, 0.16f);
            Color dirtBot = new Color(0.32f, 0.20f, 0.10f);

            for (int x = 0; x < w; x++)
            {
                float wave = Mathf.Sin(x * 0.22f) * 3.5f + Mathf.Cos(x * 0.45f) * 2.0f;
                float grassBorder = 62f + wave;
                for (int y = 0; y < h; y++)
                {
                    if (y >= h - 4)
                    {
                        tex.SetPixel(x, y, Color.Lerp(grassLight, Color.white, 0.15f));
                    }
                    else if (y > grassBorder)
                    {
                        float t = (y - grassBorder) / (h - grassBorder);
                        tex.SetPixel(x, y, Color.Lerp(grassDark, grassLight, t));
                    }
                    else
                    {
                        float t = (float)y / Mathf.Max(1f, grassBorder);
                        Color c = Color.Lerp(dirtBot, dirtTop, t);
                        if (((x / 8 + y / 8) % 3) == 0 && (x % 8 < 4) && (y % 8 < 4)) c *= 0.92f;
                        tex.SetPixel(x, y, c);
                    }
                }
            }
            return FinishSprite("GrassStrip", tex, default, TextureWrapMode.Repeat);
        }

        private static Sprite BuildTreeHoleSprite()
        {
            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(size * 0.5f, size * 0.46f);

            Color grassTop = new Color(0.34f, 0.74f, 0.28f);
            Color grassRim = new Color(0.22f, 0.52f, 0.20f);
            Color woodOuter = new Color(0.54f, 0.34f, 0.18f);
            Color woodDark = new Color(0.30f, 0.18f, 0.08f);
            Color holeDeep = new Color(0.09f, 0.06f, 0.04f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;
                    float ellipseR = Mathf.Sqrt((p.x * p.x) / (56f * 56f) + (p.y * p.y) / (46f * 46f));
                    float a = Mathf.Clamp01((1.03f - ellipseR) * 28f);
                    if (a <= 0.01f) { tex.SetPixel(x, y, Color.clear); continue; }

                    Color c;
                    if (ellipseR > 0.84f)
                    {
                        c = p.y > 0f ? Color.Lerp(grassRim, grassTop, Mathf.Clamp01(p.y / 42f)) : woodOuter;
                    }
                    else if (ellipseR > 0.72f)
                    {
                        c = woodDark;
                    }
                    else
                    {
                        float depth = Mathf.Clamp01(1f - ellipseR / 0.72f);
                        c = Color.Lerp(woodDark * 0.45f, holeDeep, depth);
                    }
                    c.a = a;
                    tex.SetPixel(x, y, c);
                }
            }
            return FinishSprite("TreeHole", tex);
        }

        private static Sprite BuildAppleIcon(bool golden)
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.24f, 0.08f, 0.06f);
            Color body = golden ? new Color(1f, 0.84f, 0.16f) : new Color(0.95f, 0.22f, 0.24f);
            Color shade = golden ? new Color(0.84f, 0.52f, 0.04f) : new Color(0.68f, 0.08f, 0.12f);
            Color highlight = new Color(1f, 0.98f, 0.90f);
            Color stem = new Color(0.42f, 0.24f, 0.10f);
            Color leaf = new Color(0.24f, 0.84f, 0.34f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;

                    float dLeft = Vector2.Distance(new Vector2(nx, ny * 0.96f), new Vector2(-0.18f, -0.10f)) - 0.53f;
                    float dRight = Vector2.Distance(new Vector2(nx, ny * 0.96f), new Vector2(0.18f, -0.10f)) - 0.53f;
                    float dApple = Mathf.Min(dLeft, dRight);

                    Color outCol = Color.clear;
                    if (dApple < 0.07f)
                    {
                        float a = Mathf.Clamp01((0.07f - dApple) * 28f);
                        if (dApple > -0.01f)
                        {
                            outCol = outline;
                        }
                        else
                        {
                            float grad = Mathf.Clamp01((nx * 0.35f + ny * 0.45f) + 0.55f);
                            outCol = Color.Lerp(shade, body, grad);
                            float spec = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.27f, 0.12f));
                            if (spec < 0.15f) outCol = Color.Lerp(outCol, highlight, (1f - spec / 0.15f) * 0.80f);
                        }
                        outCol.a = a;
                    }

                    if (Mathf.Abs(nx) < 0.07f && ny > 0.28f && ny < 0.72f) outCol = stem;
                    float dLeaf = Vector2.Distance(new Vector2((nx - 0.25f) * 0.88f, (ny - 0.60f) * 1.55f), Vector2.zero);
                    if (dLeaf < 0.26f) outCol = dLeaf > 0.20f ? new Color(0.12f, 0.46f, 0.16f) : leaf;

                    tex.SetPixel(x, y, outCol);
                }
            }
            return FinishSprite(golden ? "GoldenApple" : "Apple", tex);
        }

        private static Sprite BuildRockIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.18f, 0.20f, 0.24f);
            Color baseC = new Color(0.56f, 0.60f, 0.66f);
            Color darkC = new Color(0.36f, 0.40f, 0.46f);
            Color lightC = new Color(0.80f, 0.84f, 0.90f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float poly = Mathf.Abs(nx * 0.92f) + Mathf.Abs(ny * 1.12f) * 0.74f;
                    float circ = Mathf.Sqrt(nx * nx * 0.88f + ny * ny * 1.12f);
                    float d = Mathf.Lerp(poly, circ, 0.44f) - 0.72f;

                    if (d < 0.06f)
                    {
                        float a = Mathf.Clamp01((0.06f - d) * 28f);
                        Color c = d > -0.01f ? outline : (ny > 0.10f ? (nx < 0.05f ? lightC : baseC) : darkC);
                        c.a = a;
                        tex.SetPixel(x, y, c);
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Rock", tex);
        }

        private static Sprite BuildLeafIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.42f, 0.18f, 0.04f);
            Color leaf = new Color(0.95f, 0.58f, 0.18f);
            Color leafLit = new Color(1f, 0.74f, 0.30f);
            Color vein = new Color(0.56f, 0.26f, 0.06f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float rx = nx * 0.82f + ny * 0.57f;
                    float ry = -nx * 0.57f + ny * 0.82f;
                    float d = (rx * rx) / 0.50f + (ry * ry) / 0.15f - 1f;

                    if (d < 0.12f)
                    {
                        float a = Mathf.Clamp01((0.12f - d) * 14f);
                        Color c = d > -0.02f ? outline : (Mathf.Abs(ry) < 0.04f ? vein : (ry > 0f ? leafLit : leaf));
                        c.a = a;
                        tex.SetPixel(x, y, c);
                    }
                    else if (Mathf.Abs(ry) < 0.045f && rx > -0.84f && rx < -0.48f) tex.SetPixel(x, y, vein);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Leaf", tex);
        }

        private static Sprite BuildWaterBallIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color rim = new Color(0.06f, 0.32f, 0.68f);
            Color top = new Color(0.42f, 0.90f, 1f);
            Color bot = new Color(0.12f, 0.54f, 0.94f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny) - 0.72f;
                    if (d < 0.06f)
                    {
                        float a = Mathf.Clamp01((0.06f - d) * 28f);
                        Color c = d > -0.01f ? rim : Color.Lerp(bot, top, ny * 0.5f + 0.5f);
                        float spec = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.24f, 0.28f));
                        if (spec < 0.18f && d < -0.01f) c = Color.Lerp(c, Color.white, (1f - spec / 0.18f) * 0.85f);
                        c.a = a;
                        tex.SetPixel(x, y, c);
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("WaterBall", tex);
        }

        private static Sprite BuildCoinIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.55f, 0.32f, 0.02f);
            Color gold = new Color(1f, 0.84f, 0.18f);
            Color rim = new Color(0.88f, 0.58f, 0.06f);
            Color glint = new Color(1f, 0.98f, 0.72f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny) - 0.74f;
                    if (d < 0.06f)
                    {
                        float a = Mathf.Clamp01((0.06f - d) * 28f);
                        Color c = d > -0.01f ? outline : (d > -0.15f ? rim : gold);
                        if (Mathf.Abs(nx) < 0.09f && Mathf.Abs(ny) < 0.36f && d < -0.15f) c = glint;
                        c.a = a;
                        tex.SetPixel(x, y, c);
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Coin", tex);
        }

        private static Sprite BuildHeartIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.50f, 0.06f, 0.18f);
            Color pink = new Color(1f, 0.36f, 0.52f);
            Color deep = new Color(0.84f, 0.14f, 0.32f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = ((y + 0.5f) / s * 2f - 1f) - 0.12f;
                    float d = nx * nx + Mathf.Pow(ny - Mathf.Sqrt(Mathf.Abs(nx)) * 0.65f, 2f) * 1.25f - 0.52f;
                    if (d < 0.08f)
                    {
                        float a = Mathf.Clamp01((0.08f - d) * 22f);
                        Color c = d > -0.01f ? outline : Color.Lerp(deep, pink, ny * 0.5f + 0.5f);
                        c.a = a;
                        tex.SetPixel(x, y, c);
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Heart", tex);
        }

        private static Sprite BuildHungerIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.46f, 0.24f, 0.04f);
            Color bowl = new Color(0.98f, 0.62f, 0.18f);
            Color food = new Color(1f, 0.96f, 0.84f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float db = (nx * nx / 0.64f + ny * ny / 0.44f) - 1f;
                    float df = (nx * nx / 0.44f + (ny - 0.02f) * (ny - 0.02f) / 0.22f) - 1f;
                    if (ny <= 0.06f && db < 0.10f) tex.SetPixel(x, y, db > -0.02f ? outline : bowl);
                    else if (ny > -0.02f && df < 0.08f) tex.SetPixel(x, y, df > -0.03f ? outline : food);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Hunger", tex);
        }

        private static Sprite BuildWormIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.08f, 0.34f, 0.12f);
            Color body = new Color(0.32f, 0.88f, 0.38f);
            Color stripe = new Color(0.18f, 0.62f, 0.24f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float waveY = Mathf.Sin(nx * 4.5f) * 0.22f;
                    float d = Mathf.Sqrt(Mathf.Pow(Mathf.Max(0f, Mathf.Abs(nx) - 0.48f), 2f) + Mathf.Pow(ny - waveY, 2f)) - 0.24f;
                    if (d < 0.06f)
                    {
                        Color c = d > -0.01f ? outline : ((Mathf.Abs(nx * 5f - Mathf.Round(nx * 5f)) < 0.18f) ? stripe : body);
                        if (nx > 0.38f && Mathf.Abs(ny - waveY - 0.07f) < 0.07f) c = Color.black;
                        c.a = Mathf.Clamp01((0.06f - d) * 24f);
                        tex.SetPixel(x, y, c);
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Worm", tex);
        }

        private static Sprite BuildGrainIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.48f, 0.28f, 0.02f);
            Color gold = new Color(0.98f, 0.84f, 0.22f);
            Color line = new Color(0.72f, 0.48f, 0.06f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float rx = nx * 0.7f + ny * 0.7f;
                    float ry = -nx * 0.7f + ny * 0.7f;
                    float d = (rx * rx) / 0.46f + (ry * ry) / 0.16f - 1f;
                    if (d < 0.12f)
                    {
                        Color c = d > -0.02f ? outline : (Mathf.Abs(ry) < 0.04f ? line : gold);
                        c.a = Mathf.Clamp01((0.12f - d) * 14f);
                        tex.SetPixel(x, y, c);
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Grain", tex);
        }

        private static Sprite BuildStrawberryIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.46f, 0.06f, 0.14f);
            Color red = new Color(0.96f, 0.22f, 0.38f);
            Color green = new Color(0.24f, 0.82f, 0.34f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float width = Mathf.Lerp(0.18f, 0.68f, Mathf.Clamp01((ny + 0.7f) / 1.15f));
                    bool inBody = ny > -0.72f && ny < 0.45f && Mathf.Abs(nx) < width;
                    bool inBorder = ny > -0.78f && ny < 0.48f && Mathf.Abs(nx) < width + 0.07f;
                    bool inCrown = ny >= 0.38f && ny < 0.68f && Mathf.Abs(nx) < 0.44f;
                    if (inCrown) tex.SetPixel(x, y, green);
                    else if (inBody)
                    {
                        bool seed = ((x + y * 3) % 13 == 0);
                        tex.SetPixel(x, y, seed ? new Color(1f, 0.94f, 0.55f) : red);
                    }
                    else if (inBorder) tex.SetPixel(x, y, outline);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Strawberry", tex);
        }

        private static Sprite BuildWaspIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color yellow = new Color(1f, 0.80f, 0.14f);
            Color dark = new Color(0.14f, 0.13f, 0.18f);
            Color wing = new Color(0.86f, 0.96f, 1f, 0.88f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    bool inWing = ny > 0.08f && ((nx * nx / 0.46f + (ny - 0.35f) * (ny - 0.35f) / 0.14f) < 1f);
                    float bd = (nx * nx / 0.48f + (ny + 0.10f) * (ny + 0.10f) / 0.22f) - 1f;
                    if (bd < 0.10f) tex.SetPixel(x, y, bd > -0.02f ? dark : ((Mathf.FloorToInt((nx + 1f) * 4f) % 2 == 0) ? yellow : dark));
                    else if (inWing) tex.SetPixel(x, y, wing);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Wasp", tex);
        }

        private static Sprite BuildThornIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.24f, 0.06f, 0.28f);
            Color purple = new Color(0.56f, 0.20f, 0.64f);
            Color tip = new Color(0.98f, 0.30f, 0.36f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    float spike = 0.42f + 0.34f * Mathf.Abs(Mathf.Sin(ang * 3f));
                    if (r < spike + 0.05f)
                    {
                        tex.SetPixel(x, y, r > spike ? outline : (r > 0.52f ? tip : purple));
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            return FinishSprite("Thorn", tex);
        }

        private static Sprite BuildPauseIcon()
        {
            int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool barL = x >= 16 && x <= 26 && y >= 14 && y <= 50;
                    bool barR = x >= 38 && x <= 48 && y >= 14 && y <= 50;
                    tex.SetPixel(x, y, (barL || barR) ? Color.white : Color.clear);
                }
            }
            return FinishSprite("Pause", tex);
        }

        private static Sprite BuildCrownIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color gold = new Color(1f, 0.84f, 0.16f);
            Color rim = new Color(0.68f, 0.42f, 0.04f);
            Color gem = new Color(0.96f, 0.24f, 0.36f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float topEdge = 0.25f + 0.35f * Mathf.Abs(Mathf.Cos(nx * Mathf.PI * 1.5f));
                    bool inCrown = ny >= -0.45f && ny <= topEdge && Mathf.Abs(nx) <= 0.72f;
                    if (!inCrown) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (ny < -0.32f) tex.SetPixel(x, y, rim);
                    else if (Mathf.Abs(nx) < 0.10f && Mathf.Abs(ny + 0.08f) < 0.10f) tex.SetPixel(x, y, gem);
                    else tex.SetPixel(x, y, gold);
                }
            }
            return FinishSprite("Crown", tex);
        }

        private static Sprite BuildSunsetGradientSprite()
        {
            int w = 16;
            int h = 192;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color topNight = new Color(0.12f, 0.11f, 0.34f, 1f);
            Color midViolet = new Color(0.46f, 0.22f, 0.52f, 1f);
            Color lowRose = new Color(0.92f, 0.44f, 0.48f, 1f);
            Color horizonGold = new Color(1f, 0.78f, 0.44f, 1f);

            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                Color c;
                if (t < 0.28f) c = Color.Lerp(horizonGold, lowRose, t / 0.28f);
                else if (t < 0.64f) c = Color.Lerp(lowRose, midViolet, (t - 0.28f) / 0.36f);
                else c = Color.Lerp(midViolet, topNight, (t - 0.64f) / 0.36f);

                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            return FinishSprite("SunsetGradient", tex);
        }

        private static Sprite BuildSparkleDotSprite()
        {
            int s = 48;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float glow = Mathf.Pow(Mathf.Clamp01(1f - d), 1.9f);
                    float cross = Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(nx) * 4.5f + Mathf.Abs(ny), Mathf.Abs(ny) * 4.5f + Mathf.Abs(nx))) * 0.65f;
                    float a = Mathf.Clamp01(glow + cross);
                    tex.SetPixel(x, y, new Color(1f, 0.98f, 0.85f, a));
                }
            }
            return FinishSprite("SparkleDot", tex);
        }

        private static Sprite BuildStarIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.62f, 0.32f, 0.04f, 1f);
            Color gold = new Color(1f, 0.86f, 0.16f, 1f);
            Color inner = new Color(1f, 0.98f, 0.68f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx) - Mathf.PI * 0.5f;
                    float sector = Mathf.Abs(((ang % (Mathf.PI * 0.4f)) + Mathf.PI * 0.4f) % (Mathf.PI * 0.4f) - Mathf.PI * 0.2f);
                    float starR = 0.38f / Mathf.Cos(sector) * (1f - 0.55f * (sector / (Mathf.PI * 0.2f))) + 0.36f * (1f - sector / (Mathf.PI * 0.2f));
                    float halo = Mathf.Clamp01(1f - r * 1.05f) * 0.38f;

                    if (r <= starR)
                    {
                        Color col = r < 0.28f ? inner : gold;
                        tex.SetPixel(x, y, col);
                    }
                    else if (r <= starR + 0.075f)
                    {
                        tex.SetPixel(x, y, outline);
                    }
                    else if (halo > 0.02f)
                    {
                        tex.SetPixel(x, y, new Color(1f, 0.92f, 0.42f, halo));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            return FinishSprite("Star", tex);
        }

        private static Sprite BuildStormCloudIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.10f, 0.12f, 0.20f, 1f);
            Color darkBody = new Color(0.24f, 0.29f, 0.42f, 1f);
            Color topLight = new Color(0.42f, 0.48f, 0.64f, 1f);
            Color boltGold = new Color(1f, 0.90f, 0.22f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;

                    // Tia sét vàng bên dưới đám mây
                    bool boltTop = ny < 0.02f && ny > -0.45f && Mathf.Abs(nx + (ny + 0.22f) * 0.55f + 0.04f) < 0.12f;
                    bool boltBot = ny <= -0.30f && ny > -0.84f && Mathf.Abs(nx + (ny + 0.56f) * 0.48f - 0.08f) < 0.09f;
                    if (boltTop || boltBot)
                    {
                        tex.SetPixel(x, y, boltGold);
                        continue;
                    }

                    // 4 cụm tròn tạo đám mây bão dày
                    float d1 = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.42f, 0.14f)) - 0.34f;
                    float d2 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.0f, 0.30f)) - 0.42f;
                    float d3 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.44f, 0.14f)) - 0.32f;
                    float d4 = Mathf.Max(Mathf.Abs(nx) - 0.50f, Mathf.Abs(ny - 0.06f) - 0.22f);
                    float d = Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4));

                    if (d < 0f)
                    {
                        float shade = Mathf.Clamp01((ny + 0.18f) * 1.2f);
                        tex.SetPixel(x, y, Color.Lerp(darkBody, topLight, shade));
                    }
                    else if (d < 0.075f)
                    {
                        tex.SetPixel(x, y, outline);
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            return FinishSprite("StormCloud", tex);
        }

        private static Sprite BuildSoccerBallIcon()
        {
            int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color outline = new Color(0.10f, 0.14f, 0.24f, 1f);
            Color white = new Color(0.98f, 0.99f, 1f, 1f);
            Color shade = new Color(0.80f, 0.86f, 0.94f, 1f);
            Color stripeBlue = new Color(0.18f, 0.56f, 0.94f, 1f);
            Color stripeOrange = new Color(0.98f, 0.48f, 0.18f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / s * 2f - 1f;
                    float ny = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 0.88f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    if (r > 0.78f)
                    {
                        tex.SetPixel(x, y, outline);
                        continue;
                    }

                    Color col = Color.Lerp(shade, white, Mathf.Clamp01((ny + 0.65f) * 0.72f));
                    if (Mathf.Abs(ny + nx * 0.25f) < 0.22f) col = stripeBlue;
                    else if (Mathf.Abs(nx - ny * 0.25f) < 0.20f) col = stripeOrange;

                    // Điểm sáng bóng mượt góc trên-trái
                    float hi = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.28f, 0.30f));
                    if (hi < 0.22f) col = Color.Lerp(col, Color.white, (1f - hi / 0.22f) * 0.75f);
                    tex.SetPixel(x, y, col);
                }
            }
            return FinishSprite("SoccerBall", tex);
        }

        private static Sprite BuildWoodPaddleSprite()
        {
            int w = 160;
            int h = 44;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color outline = new Color(0.24f, 0.13f, 0.05f, 1f);
            Color woodTop = new Color(0.86f, 0.58f, 0.28f, 1f);
            Color woodBot = new Color(0.56f, 0.34f, 0.14f, 1f);
            Color grassRim = new Color(0.32f, 0.84f, 0.34f, 1f);
            float rad = h * 0.48f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - rad));
                    float dy = Mathf.Abs(y + 0.5f - h * 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - rad;
                    if (d > 0f) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d > -3.5f) { tex.SetPixel(x, y, outline); continue; }

                    float t = y / (float)(h - 1);
                    Color c = t > 0.74f ? grassRim : Color.Lerp(woodBot, woodTop, t / 0.74f);
                    tex.SetPixel(x, y, c);
                }
            }
            return FinishSprite("WoodPaddle", tex);
        }

        private static Sprite BuildCanopyArchSprite()
        {
            int w = 256;
            int h = 112;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color leafDark = new Color(0.14f, 0.46f, 0.20f, 0.96f);
            Color leafBright = new Color(0.24f, 0.66f, 0.28f, 0.96f);
            Color leafRim = new Color(0.10f, 0.34f, 0.15f, 0.98f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float scallops = 0.22f + 0.16f * Mathf.Abs(Mathf.Sin(nx * Mathf.PI * 5f)) + 0.08f * Mathf.Sin(nx * Mathf.PI * 3f);
                    if (ny < scallops - 0.04f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    if (ny < scallops + 0.03f)
                    {
                        tex.SetPixel(x, y, leafRim);
                        continue;
                    }
                    float t = Mathf.Clamp01((ny - scallops) / (1f - scallops));
                    tex.SetPixel(x, y, Color.Lerp(leafDark, leafBright, t));
                }
            }
            return FinishSprite("CanopyArch", tex);
        }
    }
}
