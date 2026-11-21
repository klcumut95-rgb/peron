using System.Collections.Generic;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>Maket paleti (spec §6: pastel zemin, krem binalar, mavi su, canlı hatlar). Claude'un kararı.</summary>
    public static class Palette
    {
        public static readonly Color Land = Hex("#EFE6D2");
        public static readonly Color CoastWall = Hex("#D9CCB0");
        public static readonly Color Sea = Hex("#8EC5E0");
        public static readonly Color InlandWater = Hex("#7FB8D6");
        public static readonly Color Park = Hex("#BFD9A8");
        public static readonly Color RoadMajor = Hex("#FFFFFF");
        public static readonly Color RoadMinor = Hex("#F7F2E6");
        public static readonly Color DistrictBorder = Hex("#D8C9AE");
        public static readonly Color Building = Hex("#FBF8F1");
        public static readonly Color Sky = Hex("#F4EFE4");
        public static readonly Color HeatPopulation = Hex("#E4572E");
        public static readonly Color HeatAttraction = Hex("#4C6EF5");

        public static readonly Color[] LineColors =
        {
            Hex("#E4572E"), Hex("#2E86AB"), Hex("#F2A541"), Hex("#3BB273"), Hex("#7768AE"), Hex("#E15A97"),
            Hex("#1B998B"), Hex("#ED6A5A"), Hex("#4C6EF5"), Hex("#9C6644"), Hex("#F25F5C"), Hex("#2D3047"),
        };

        /// <summary>Tür renkleri (depo binası). Sıra TransitMode ile aynı.</summary>
        public static readonly Color[] ModeColors =
        {
            Hex("#C8102E"), Hex("#E87722"), Hex("#7A3E9D"), Hex("#0072CE"), Hex("#6A8E23"), Hex("#00839A"),
        };

        public static Color ModeColor(Peron.Simulation.TransitMode m) => ModeColors[(int)m];

        public static Color LineColor(int lineId) => LineColors[(lineId % LineColors.Length + LineColors.Length) % LineColors.Length];

        /// <summary>Hattın rengi: ColorHex geçerliyse o, yoksa paletten.</summary>
        public static Color ColorOf(Peron.Simulation.Line line)
        {
            if (!string.IsNullOrEmpty(line.ColorHex) && ColorUtility.TryParseHtmlString(line.ColorHex, out var c)) return c;
            return LineColor(line.Id.Value);
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }

    /// <summary>
    /// Malzemeler: Resources/PeronMaterials altındaki taban malzemelerden (build'de shader'ın dahil olması için)
    /// renkli kopyalar; taban yoksa (testler) shader adından üretilir. Aynı renk + tür önbellekten döner.
    /// </summary>
    public static class Materials
    {
        public const string LitPath = "PeronMaterials/Lit";
        public const string UnlitTransparentPath = "PeronMaterials/UnlitTransparent";
        public const string LitShader = "Universal Render Pipeline/Lit";
        public const string UnlitShader = "Universal Render Pipeline/Unlit";

        static readonly Dictionary<(Color, bool), Material> Cache = new Dictionary<(Color, bool), Material>();

        public static Material Lit(Color color) => Get(color, false);
        public static Material Transparent(Color color) => Get(color, true);

        static Material Get(Color color, bool transparent)
        {
            if (Cache.TryGetValue((color, transparent), out var m) && m != null) return m;
            var baseMat = Resources.Load<Material>(transparent ? UnlitTransparentPath : LitPath);
            m = baseMat != null ? new Material(baseMat) : CreateFromShader(transparent);
            m.name = (transparent ? "Peron_T_" : "Peron_") + ColorUtility.ToHtmlStringRGBA(color);
            m.color = color;
            m.enableInstancing = true;
            Cache[(color, transparent)] = m;
            return m;
        }

        public static Material CreateFromShader(bool transparent)
        {
            var m = new Material(Shader.Find(transparent ? UnlitShader : LitShader));
            if (transparent) MakeTransparent(m);
            else
            {
                m.SetFloat("_Smoothness", 0.12f);
                m.SetFloat("_SpecularHighlights", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            return m;
        }

        public static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
