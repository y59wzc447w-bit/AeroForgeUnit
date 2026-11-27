using UnityEngine;
using UnityEngine.Rendering;
namespace AeroForge
{
    public static class AeroForgeGraphics
    {
        private const string PresetKey = "AeroForge_GraphicsPreset";
        private static Material skyboxMaterial;
        public static int CurrentPreset => Mathf.Clamp(PlayerPrefs.GetInt(PresetKey, 2), 0, 2);
        public static string CurrentPresetName
        {
            get { switch (CurrentPreset) { case 0: return "ПРОИЗВОДИТЕЛЬНОСТЬ"; case 1: return "ВЫСОКОЕ"; default: return "УЛЬТРА"; } }
        }
        public static string CurrentPresetDescription
        {
            get
            {
                switch (CurrentPreset)
                {
                    case 0: return "Упрощённые тени, сглаживание 2x и отключённые экранные эффекты. Для слабых ПК.";
                    case 1: return "Мягкие тени, сглаживание 4x и лёгкая цветокоррекция с умеренным свечением.";
                    default: return "Максимальные доступные настройки: мягкие каскадные тени, сглаживание 8x, HDR и кинематографическое свечение.";
                }
            }
        }
        public static void SetPreset(int preset, Camera camera = null)
        {
            PlayerPrefs.SetInt(PresetKey, Mathf.Clamp(preset, 0, 2));
            PlayerPrefs.Save();
            Apply(camera != null ? camera : Camera.main);
        }
        public static void Apply(Camera camera = null)
        {
            int preset = CurrentPreset;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = preset == 0 ? 2 : (preset == 1 ? 4 : 8);
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.masterTextureLimit = 0;
            QualitySettings.pixelLightCount = preset == 0 ? 2 : (preset == 1 ? 4 : 8);
            // Unity 2022.3 exposes HardOnly and All; there is no ShadowQuality.Hard enum member.
            QualitySettings.shadows = preset == 0 ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.shadowResolution = preset == 0 ? ShadowResolution.Low : (preset == 1 ? ShadowResolution.High : ShadowResolution.VeryHigh);
            QualitySettings.shadowCascades = preset == 0 ? 2 : 4;
            QualitySettings.shadowDistance = preset == 0 ? 65f : (preset == 1 ? 145f : 260f);
            QualitySettings.lodBias = preset == 0 ? 1f : (preset == 1 ? 1.5f : 2f);
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.softParticles = preset >= 1;
            Application.targetFrameRate = preset == 0 ? 120 : (preset == 1 ? 120 : 144);
            if (camera == null) return;
            camera.allowHDR = preset >= 1;
            camera.allowMSAA = true;
            camera.useOcclusionCulling = true;
            camera.renderingPath = RenderingPath.Forward;
            AeroForgeCinematicPost post = camera.GetComponent<AeroForgeCinematicPost>();
            if (post == null) post = camera.gameObject.AddComponent<AeroForgeCinematicPost>();
            post.enabled = preset >= 1;
            post.SetQuality(preset);
        }
        public static void ConfigureWorldLighting(Light sun)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.64f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.61f, 0.61f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.25f, 0.22f);
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.65f, 0.76f, 0.86f);
            RenderSettings.fogDensity = 0.00115f;
            Shader skyShader = Resources.Load<Shader>("AeroForgeSkybox");
            if (skyShader != null && skyShader.isSupported)
            {
                if (skyboxMaterial == null) skyboxMaterial = new Material(skyShader) { hideFlags = HideFlags.HideAndDontSave };
                skyboxMaterial.SetColor("_TopColor", new Color(0.19f, 0.42f, 0.70f));
                skyboxMaterial.SetColor("_HorizonColor", new Color(0.72f, 0.82f, 0.91f));
                skyboxMaterial.SetColor("_BottomColor", new Color(0.25f, 0.31f, 0.36f));
                skyboxMaterial.SetColor("_SunColor", new Color(1f, 0.78f, 0.52f));
                Vector3 sunDirection = sun != null ? -sun.transform.forward : new Vector3(0.2f, 0.7f, 0.5f);
                skyboxMaterial.SetVector("_SunDirection", new Vector4(sunDirection.x, sunDirection.y, sunDirection.z, 0f));
                skyboxMaterial.SetFloat("_SunIntensity", 1.25f);
                RenderSettings.skybox = skyboxMaterial;
            }
            DynamicGI.UpdateEnvironment();
        }
    }
}
