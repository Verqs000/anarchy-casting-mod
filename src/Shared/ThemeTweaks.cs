using System;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace Devicular
{
    /// <summary>
    /// The theme editor: your own accent and panel colors on top of the picked palette, plus panel opacity, text size,
    /// backdrop dim and animation speed. Saved to BepInEx\config\devicular.theme-custom.cfg and shareable as a code.
    /// </summary>
    internal static class ThemeTweaks
    {
        private const string FileName = "devicular.theme-custom.cfg";
        private static string FilePath => Path.Combine(Paths.ConfigPath, FileName);

        // Accent: two ends of a gradient, as hue (0-360), saturation and brightness.
        public static bool CustomAccent;
        public static float AHue = 200f, ASat = 0.55f, AVal = 1f, BHue = 230f, BSat = 0.8f, BVal = 0.92f;

        // Panels: one base color; the gradient, text and lights are derived from it.
        public static bool CustomPanel;
        public static float PHue = 225f, PSat = 0.18f, PVal = 0.13f, GlowAHue = 220f, GlowBHue = 290f, GlowSat = 0.7f;

        public static float Opacity = 1f, Dim = 0.28f, AnimSpeed = 1f, Rounding = 1f;
        public static int TextSize;
        public static bool HeaderGlow = true;

        private static float dirtyAt = -1f, applyAt = -1f;

        public static Color Hsv(float h, float s, float v) => Color.HSVToRGB(Mathf.Repeat(h, 360f) / 360f, Mathf.Clamp01(s), Mathf.Clamp01(v));

        public static Color AccentTopColor => Hsv(AHue, ASat, AVal);
        public static Color AccentBottomColor => Hsv(BHue, BSat, BVal);
        public static Color PanelColor => Hsv(PHue, PSat, PVal);

        /// <summary>The accent in use: the picked one, or yours.</summary>
        public static Dev.Accent Accent(Dev.Accent picked) =>
            !CustomAccent ? picked : new Dev.Accent { Name = "Custom", Top = AccentTopColor, Bottom = AccentBottomColor };

        /// <summary>The palette in use: the picked one, or one made from your panel color (keeping its particles).</summary>
        public static Dev.Palette Palette(Dev.Palette picked)
        {
            if (!CustomPanel) return picked;
            bool dark = PVal < 0.55f;
            var top = PanelColor;
            var bottom = dark ? Hsv(PHue, PSat, PVal * 0.62f) : Hsv(PHue, PSat * 1.15f, PVal * 0.95f);
            var ga = Hsv(GlowAHue, GlowSat, dark ? 0.85f : 1f);
            var gb = Hsv(GlowBHue, GlowSat, dark ? 0.75f : 1f);
            return new Dev.Palette
            {
                Name = picked.Name, Vibe = picked.Vibe, Effect = picked.Effect, Dark = dark,
                PanelTop = top, PanelBottom = bottom, GlowA = ga, GlowB = gb,
                Ink = dark ? Hsv(PHue, 0.04f, 0.96f) : Hsv(PHue, 0.3f, 0.16f),
                Muted = dark ? Hsv(PHue, 0.1f, 0.68f) : Hsv(PHue, 0.12f, 0.52f),
                Faint = dark ? Hsv(PHue, 0.1f, 0.48f) : Hsv(PHue, 0.08f, 0.70f),
                Pill = dark ? Hsv(PHue, PSat, Mathf.Min(1f, PVal + 0.08f)) : Hsv(PHue, PSat * 1.3f, PVal * 0.92f),
                Snow = Color.Lerp(ga, Color.white, 0.4f)
            };
        }

        /// <summary>Called by a control when a setting changes: re-themes shortly, saves a moment later.</summary>
        public static void Changed()
        {
            applyAt = Time.unscaledTime + 0.06f;
            dirtyAt = Time.unscaledTime + 0.8f;
        }

        /// <summary>Every frame (from ThemeStore.Poll).</summary>
        public static void Tick()
        {
            float now = Time.unscaledTime;
            if (applyAt > 0f && now >= applyAt)
            {
                applyAt = -1f;
                Dev.Reapply();
            }
            if (dirtyAt > 0f && now >= dirtyAt)
            {
                dirtyAt = -1f;
                Save();
            }
        }

        public static void Reset()
        {
            CustomAccent = CustomPanel = false;
            AHue = 200f; ASat = 0.55f; AVal = 1f; BHue = 230f; BSat = 0.8f; BVal = 0.92f;
            PHue = 225f; PSat = 0.18f; PVal = 0.13f; GlowAHue = 220f; GlowBHue = 290f; GlowSat = 0.7f;
            Opacity = 1f; Dim = 0.28f; AnimSpeed = 1f; Rounding = 1f; TextSize = 0; HeaderGlow = true;
            Changed();
        }

        /// <summary>Starting points for the editor.</summary>
        public static readonly string[] PresetNames = { "Night Blue", "Vapor", "Matcha", "Blood Moon", "Paper", "OLED" };

        public static void Preset(string name)
        {
            CustomAccent = CustomPanel = true;
            switch (name)
            {
                case "Night Blue": Set(205, .5f, 1, 228, .8f, .95f, 224, .3f, .12f, 215, 265); break;
                case "Vapor": Set(310, .5f, 1, 190, .7f, 1, 265, .45f, .14f, 300, 190); break;
                case "Matcha": Set(95, .55f, .92f, 150, .7f, .75f, 140, .2f, .11f, 110, 170); break;
                case "Blood Moon": Set(355, .6f, 1, 15, .85f, .85f, 350, .5f, .09f, 0, 25); break;
                case "Paper": Set(30, .65f, .9f, 15, .8f, .75f, 40, .06f, .98f, 35, 200); break;
                case "OLED": Set(0, 0, 1, 0, 0, .7f, 0, 0, 0.02f, 220, 280); break;
            }
            Changed();
        }

        private static void Set(float ah, float a_s, float av, float bh, float bs, float bv, float ph, float ps, float pv, float ga, float gb)
        {
            AHue = ah; ASat = a_s; AVal = av; BHue = bh; BSat = bs; BVal = bv; PHue = ph; PSat = ps; PVal = pv; GlowAHue = ga; GlowBHue = gb;
        }

        // ---------- saving and share codes ----------

        private static string Serialize()
        {
            var sb = new StringBuilder();
            void W(string k, object v) => sb.Append(k).Append(" = ").Append(Convert.ToString(v, CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("## Anarchy theme editor (Tab > Client > Themes > Customize). Hues are 0-360, the rest 0-1.\n\n");
            W("CustomAccent", CustomAccent); W("AccentHue", AHue); W("AccentSat", ASat); W("AccentVal", AVal);
            W("Accent2Hue", BHue); W("Accent2Sat", BSat); W("Accent2Val", BVal);
            W("CustomPanel", CustomPanel); W("PanelHue", PHue); W("PanelSat", PSat); W("PanelVal", PVal);
            W("LightAHue", GlowAHue); W("LightBHue", GlowBHue); W("LightSat", GlowSat);
            W("Opacity", Opacity); W("BackdropDim", Dim); W("AnimSpeed", AnimSpeed); W("Rounding", Rounding);
            W("TextSize", TextSize); W("HeaderGlow", HeaderGlow);
            return sb.ToString();
        }

        private static void Parse(string text)
        {
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                float F(float d) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : d;
                bool B(bool d) => bool.TryParse(v, out var b) ? b : d;
                switch (k)
                {
                    case "CustomAccent": CustomAccent = B(CustomAccent); break;
                    case "AccentHue": AHue = F(AHue); break;
                    case "AccentSat": ASat = F(ASat); break;
                    case "AccentVal": AVal = F(AVal); break;
                    case "Accent2Hue": BHue = F(BHue); break;
                    case "Accent2Sat": BSat = F(BSat); break;
                    case "Accent2Val": BVal = F(BVal); break;
                    case "CustomPanel": CustomPanel = B(CustomPanel); break;
                    case "PanelHue": PHue = F(PHue); break;
                    case "PanelSat": PSat = F(PSat); break;
                    case "PanelVal": PVal = F(PVal); break;
                    case "LightAHue": GlowAHue = F(GlowAHue); break;
                    case "LightBHue": GlowBHue = F(GlowBHue); break;
                    case "LightSat": GlowSat = F(GlowSat); break;
                    case "Opacity": Opacity = Mathf.Clamp(F(Opacity), 0.4f, 1f); break;
                    case "BackdropDim": Dim = Mathf.Clamp01(F(Dim)); break;
                    case "AnimSpeed": AnimSpeed = Mathf.Clamp(F(AnimSpeed), 0.25f, 4f); break;
                    case "Rounding": Rounding = Mathf.Clamp(F(Rounding), 0.3f, 1.6f); break;
                    case "TextSize": TextSize = Mathf.Clamp(Mathf.RoundToInt(F(TextSize)), -2, 2); break;
                    case "HeaderGlow": HeaderGlow = B(HeaderGlow); break;
                }
            }
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath)) Parse(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Mod.Log?.LogWarning("Couldn't read the custom theme: " + e.Message);
            }
        }

        private static void Save()
        {
            try { File.WriteAllText(FilePath, Serialize()); }
            catch (Exception e) { Mod.Log?.LogWarning("Couldn't save the custom theme: " + e.Message); }
        }

        /// <summary>Copies the custom theme to the clipboard as one line others can paste.</summary>
        public static void CopyCode()
        {
            GUIUtility.systemCopyBuffer = "CPTHEME:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(Serialize()));
            Toasts.Show("Theme", "Code copied to the clipboard", Dev.Info);
        }

        /// <summary>Applies a theme code from the clipboard.</summary>
        public static void PasteCode()
        {
            string code = (GUIUtility.systemCopyBuffer ?? "").Trim();
            if (!code.StartsWith("CPTHEME:"))
            {
                Toasts.Show("Theme", "No theme code on the clipboard", Dev.Warn);
                return;
            }
            try
            {
                Parse(Encoding.UTF8.GetString(Convert.FromBase64String(code.Substring(8))));
                Changed();
                Toasts.Show("Theme", "Applied from the clipboard", Dev.Good);
            }
            catch
            {
                Toasts.Show("Theme", "That theme code is broken", Dev.Bad);
            }
        }
    }
}
