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
        public static Material Create(Color color) { return Create(color, 0.16f, 0.48f); }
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
