using UnityEngine;
namespace AeroForge
{
    [RequireComponent(typeof(Camera))]
    public sealed class AeroForgeCinematicPost : MonoBehaviour
    {
        [Range(0.1f, 2f)] public float BloomThreshold = 0.9f;
        [Range(0f, 1.5f)] public float BloomIntensity = 0.45f;
        [Range(0.8f, 1.4f)] public float Contrast = 1.06f;
        [Range(0.7f, 1.3f)] public float Saturation = 1.04f;
        [Range(0f, 0.5f)] public float Vignette = 0.12f;
        private Material effectMaterial;
        private void OnEnable() { CreateMaterial(); }
        public void SetQuality(int preset)
        {
            BloomThreshold = preset == 1 ? 1.05f : 0.88f;
            BloomIntensity = preset == 1 ? 0.22f : 0.48f;
            Contrast = preset == 1 ? 1.035f : 1.075f;
            Saturation = preset == 1 ? 1.02f : 1.07f;
            Vignette = preset == 1 ? 0.06f : 0.13f;
        }
        private void CreateMaterial()
        {
            if (effectMaterial != null) return;
            Shader shader = Resources.Load<Shader>("AeroForgeCinematicPost");
            if (shader == null || !shader.isSupported) { Debug.LogWarning("AeroForge post-processing shader is unavailable."); return; }
            effectMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (effectMaterial == null || !enabled || BloomIntensity <= 0f) { Graphics.Blit(source, destination); return; }
            int width = Mathf.Max(1, source.width / 2), height = Mathf.Max(1, source.height / 2);
            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR)
                ? RenderTextureFormat.DefaultHDR : source.format;
            RenderTexture bloom = RenderTexture.GetTemporary(width, height, 0, format, RenderTextureReadWrite.Default);
            bloom.filterMode = FilterMode.Bilinear;
            effectMaterial.SetFloat("_BloomThreshold", BloomThreshold);
            effectMaterial.SetFloat("_BloomIntensity", BloomIntensity);
            effectMaterial.SetFloat("_Contrast", Contrast);
            effectMaterial.SetFloat("_Saturation", Saturation);
            effectMaterial.SetFloat("_Vignette", Vignette);
            Graphics.Blit(source, bloom, effectMaterial, 0);
            effectMaterial.SetTexture("_BloomTex", bloom);
            Graphics.Blit(source, destination, effectMaterial, 1);
            effectMaterial.SetTexture("_BloomTex", null);
            RenderTexture.ReleaseTemporary(bloom);
        }
        private void OnDisable()
        {
            if (effectMaterial == null) return;
            if (Application.isPlaying) Destroy(effectMaterial); else DestroyImmediate(effectMaterial);
            effectMaterial = null;
        }
    }
}
