using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Creates runtime materials from a Resources asset so the shader is
    /// included in player builds and cannot be stripped after Shader.Find.
    /// </summary>
    public static class AeroForgeMaterials
    {
        private const string MaterialResource = "AeroForgeRuntimeMaterial";
        private static Material template;

        public static Material Create(Color color)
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
            return instance;
        }
    }
}