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
        /// <summary>Emisyonlu taban (_EMISSION açık, gerçek zamanlı emisyon): build'e emisyon varyantını taşır.</summary>
        public const string GlowPath = "PeronMaterials/Glow";
        public const string LitShader = "Universal Render Pipeline/Lit";
        public const string UnlitShader = "Universal Render Pipeline/Unlit";

        /// <summary>Plain: düz; Transparent: saydam; Glow: gece kendi renginde yanar (hat); Windows: gece sıcak sarı (bina).</summary>
        enum Kind { Plain, Transparent, Glow, Windows }

        static readonly Dictionary<(Color, Kind), Material> Cache = new Dictionary<(Color, Kind), Material>();
        static float _night;

        public static Material Lit(Color color) => Get(color, Kind.Plain);
        public static Material Transparent(Color color) => Get(color, Kind.Transparent);
        /// <summary>Hat tüpü: gece kendi renginde ışır (bloom ile parlar).</summary>
        public static Material Glow(Color color) => Get(color, Kind.Glow);
        /// <summary>Bina: gece pencere ışığı gibi sıcak sarı yanar.</summary>
        public static Material Windows(Color color) => Get(color, Kind.Windows);

        public static readonly Color WindowLight = new Color(1f, 0.74f, 0.40f);
        public const float WindowGlow = 0.45f, LineGlow = 1.1f;

        static Material Get(Color color, Kind kind)
        {
            if (Cache.TryGetValue((color, kind), out var m) && m != null) return m;
            bool transparent = kind == Kind.Transparent, glowing = kind == Kind.Glow || kind == Kind.Windows;
            var baseMat = Resources.Load<Material>(transparent ? UnlitTransparentPath : glowing ? GlowPath : LitPath);
            m = baseMat != null ? new Material(baseMat) : CreateFromShader(transparent);
            if (glowing)
            {
                // Editörün malzeme doğrulaması anahtarı silmiş olsa da çalışma anında açık olsun.
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            m.name = (transparent ? "Peron_T_" : kind == Kind.Glow ? "Peron_G_" : kind == Kind.Windows ? "Peron_W_" : "Peron_")
                     + ColorUtility.ToHtmlStringRGBA(color);
            m.color = color;
            m.enableInstancing = true;
            Cache[(color, kind)] = m;
            if (glowing) ApplyEmission(m, color, kind, _night);
            return m;
        }

        /// <summary>Gece miktarı (0–1): parlayan malzemelerin emisyonunu yazar (yalnız değişince).</summary>
        public static void SetNight(float night)
        {
            night = float.IsNaN(night) ? 0f : Mathf.Clamp01(night);
            if (Mathf.Abs(night - _night) < 1e-4f) return;
            _night = night;
            foreach (var kv in Cache)
                if (kv.Value != null && (kv.Key.Item2 == Kind.Glow || kv.Key.Item2 == Kind.Windows))
                    ApplyEmission(kv.Value, kv.Key.Item1, kv.Key.Item2, night);
        }

        public static float Night => _night;

        /// <summary>Testler ve duman: malzemenin şu anki emisyonu.</summary>
        public static Color EmissionOf(Material m) => m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        static void ApplyEmission(Material m, Color color, Kind kind, float night)
        {
            var c = kind == Kind.Windows ? WindowLight * (WindowGlow * night) : color * (LineGlow * night);
            c.a = 1f;
            m.SetColor(EmissionId, c);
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
