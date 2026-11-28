using UnityEngine;
namespace AeroForge
{
    /// <summary>Build-safe runtime materials and procedural tiled ground surfaces.</summary>
    public static class AeroForgeMaterials
    {
        private const string MaterialResource = "AeroForgeRuntimeMaterial";
        private static Material template;
        private static Texture2D grassTexture;
        private static Texture2D asphaltTexture;
        private static Texture2D paintTexture;
        private static Texture2D metalTexture;
        private static Texture2D rubberTexture;
        public static Material Create(Color color) { return Create(color, 0.16f, 0.48f); }

        public static Material CreateAircraftPaint(Color color)
        {
            if (paintTexture == null) paintTexture = BuildFinishTexture("Aircraft Paint", 0);
            return CreateTextured(color, 0.28f, 0.68f, paintTexture, Vector2.one);
        }

        public static Material CreateBrushedMetal(Color color)
        {
            if (metalTexture == null) metalTexture = BuildFinishTexture("Brushed Aluminium", 1);
            return CreateTextured(color, 0.88f, 0.78f, metalTexture, Vector2.one);
        }

        public static Material CreateRubber()
        {
            if (rubberTexture == null) rubberTexture = BuildFinishTexture("Tyre Rubber", 2);
            return CreateTextured(new Color(0.13f, 0.145f, 0.15f), 0.02f, 0.24f,
                rubberTexture, Vector2.one);
        }

        public static Material CreateGlass(Color tint) { return Create(tint, 0.34f, 0.96f); }
        public static Material Create(Color color, float metallic, float smoothness) { return CreateInstance(color, metallic, smoothness); }
        public static Material CreateTextured(Color tint, float metallic, float smoothness, Texture texture, Vector2 tiling)
        {
            Material material = CreateInstance(tint, metallic, smoothness);
            if (material != null && texture != null)
            {
                material.SetTexture("_MainTex", texture);
                material.SetTextureScale("_MainTex", tiling);
            }
            return material;
        }
        public static Material CreateGrass(Vector2 tiling)
        {
            if (grassTexture == null) grassTexture = BuildTexture("AeroForge Grass", true);
            return CreateTextured(Color.white, 0.02f, 0.18f, grassTexture, tiling);
        }
        public static Material CreateAsphalt(Vector2 tiling)
        {
            if (asphaltTexture == null) asphaltTexture = BuildTexture("AeroForge Asphalt", false);
            return CreateTextured(Color.white, 0.08f, 0.27f, asphaltTexture, tiling);
        }
        public static Material CreateEmissive(Color color, float intensity)
        {
            Material material = CreateInstance(color, 0f, 0.72f);
            if (material != null && material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", color * Mathf.Max(0f, intensity));
                material.EnableKeyword("_EMISSION");
            }
            return material;
        }
        private static Texture2D BuildFinishTexture(string textureName, int type)
        {
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            texture.name = textureName;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float broad = Mathf.PerlinNoise(u * 7.3f + 2.4f, v * 7.3f + 8.1f);
                    float fine = Mathf.PerlinNoise(u * 79f + 1.3f, v * 79f + 5.7f);
                    float hash = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
                    float grain = hash - Mathf.Floor(hash);
                    float value;
                    if (type == 1)
                        value = 0.82f + Mathf.PerlinNoise(u * 110f + 4f, v * 5f + 1f) * 0.12f
                            + (fine - 0.5f) * 0.045f;
                    else if (type == 2)
                        value = 0.72f + broad * 0.13f + fine * 0.08f + (grain - 0.5f) * 0.06f;
                    else
                        value = 0.91f + broad * 0.055f + fine * 0.025f + (grain - 0.5f) * 0.025f;
                    value = Mathf.Clamp(value, 0.55f, 1f);
                    pixels[y * size + x] = new Color(value, value, value, 1f);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static Material CreateInstance(Color color, float metallic, float smoothness)
        {
            if (template == null)
            {
                template = Resources.Load<Material>(MaterialResource);
                if (template == null)
                {
                    Debug.LogError("AeroForge runtime material is missing from Resources.");
                    return null;
                }
            }
            Material instance = new Material(template);
            instance.color = color;
            if (instance.HasProperty("_Metallic")) instance.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            if (instance.HasProperty("_Glossiness")) instance.SetFloat("_Glossiness", Mathf.Clamp01(smoothness));
            return instance;
        }
        private static Texture2D BuildTexture(string textureName, bool grass)
        {
            const int size = 256;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            texture.name = textureName;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float broad = Mathf.PerlinNoise(u * 5.2f + 1.7f, v * 5.2f + 4.1f);
                    float detail = Mathf.PerlinNoise(u * 47f + 8.3f, v * 47f + 2.6f);
                    float hash = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
                    float grain = hash - Mathf.Floor(hash);
                    if (grass)
                    {
                        float variation = 0.78f + broad * 0.22f + detail * 0.07f + (grain - 0.5f) * 0.11f;
                        pixels[y * size + x] = new Color(0.135f * variation, 0.255f * variation, 0.115f * variation, 1f);
                    }
                    else
                    {
                        float variation = 0.72f + broad * 0.13f + detail * 0.12f + (grain - 0.5f) * 0.16f;
                        float gray = Mathf.Clamp01(0.17f * variation + Mathf.SmoothStep(0.82f, 0.99f, grain) * 0.035f);
                        pixels[y * size + x] = new Color(gray * 0.96f, gray * 0.98f, gray, 1f);
                    }
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }
    }
}
