using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Unlit materials for the hover-run placeholder mesh. The project is URP, so the built-in
    /// default primitive material ignores Material.color (_Color) and stays flat white; these
    /// materials set _BaseColor on URP Unlit (with Unlit/Color and Sprites/Default fallbacks).
    /// The Resources/HoverRun/HoverUnlit material keeps the shader in player builds.
    /// </summary>
    public static class HoverRunMaterials
    {
        public const string ResourcesMaterial = "HoverRun/HoverUnlit";

        private static readonly string[] ShaderNames =
        {
            "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Lit",
            "Unlit/Color",
            "Legacy Shaders/Unlit/Color",
            "Sprites/Default"
        };

        public static Material Make(Color color, bool emissive = false)
        {
            var mat = InstantiateTemplate();
            ApplyColor(mat, color, emissive);
            return mat;
        }

        public static void ApplyColor(Material mat, Color color, bool emissive = false)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.color = color;
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 1.8f);
            }
        }

        private static Material InstantiateTemplate()
        {
            var template = Resources.Load<Material>(ResourcesMaterial);
            if (template != null && template.shader != null)
            {
                return new Material(template);
            }

            var shader = ResolveShader();
            return new Material(shader);
        }

        public static Shader ResolveShader()
        {
            var template = Resources.Load<Material>(ResourcesMaterial);
            if (template != null && template.shader != null && template.shader.isSupported)
            {
                return template.shader;
            }

            for (int i = 0; i < ShaderNames.Length; i++)
            {
                var s = Shader.Find(ShaderNames[i]);
                if (s != null && s.isSupported) return s;
            }

            return Shader.Find("Sprites/Default");
        }
    }
}
