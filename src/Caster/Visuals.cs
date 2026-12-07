using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DevicularCaster
{
    /// <summary>
    /// Visuals: the look of the caster's picture.
    ///
    /// Gorilla Tag's build ships without URP's post-processing shaders (no UberPost/Bloom), and new shaders can only be
    /// compiled with the matching Unity editor, so this engine works with what the game has:
    ///
    ///  - Image quality, done by the render pipeline itself: supersampling (render scale), MSAA, texture filtering,
    ///    level of detail, shadow distance, frame cap.
    ///  - A grading stack drawn on the GPU over the finished frame with blend modes (Hidden/Internal-Colored):
    ///    exposure (dst * (1 + e)), warmth and tint (multiply), fade / shadow lift (screen).
    ///  - Screen effects: vignette, film grain, scanlines, chromatic edge fringe, warm light leaks, cinematic bars and a
    ///    accent frame.
    ///  - Post FX (<see cref="PostFx"/>): the caster camera draws into a texture, which gets real bloom, anamorphic
    ///    streaks, lens dirt, soft glow, contrast, chromatic aberration, tilt-shift and motion trails.
    ///
    /// Everything is saved in BepInEx\config\gtr-visuals.cfg. Presets set the whole stack; any slider after that makes
    /// it "Custom".
    /// </summary>
    /// <summary>The colors the light leaks and frame use.</summary>
    internal static class Brand
    {
        public static readonly Color Red = Dev.Hex("FF315F");
        public static readonly Color Magenta = Dev.Hex("D80072");
        public static readonly Color Blue = Dev.Hex("6E78FF");
    }

    internal sealed class Visuals
    {
        public static readonly string[] Presets = { "Custom", "Off", "Broadcast", "Esports Pop", "Neon Night", "Cinematic", "Anamorphic", "Dreamy", "Miniature", "Retro VHS", "Night", "Clean HD" };

        private readonly ConfigFile cfg;
        /// <summary>The settings file, so saved configs and looks carry every visual setting.</summary>
        public ConfigFile File => cfg;
        public readonly ConfigEntry<bool> On;
        public readonly ConfigEntry<string> Preset;
        // Grading
        public readonly ConfigEntry<float> Exposure, Warmth, Fade, TintAmount, Vignette, Grain, Scanlines, Fringe, LightLeak, Bars;
        public readonly ConfigEntry<string> Tint;
        public readonly ConfigEntry<bool> Frame;
        // Quality
        public readonly ConfigEntry<float> RenderScale, LodBias, ShadowDistance;
        public readonly ConfigEntry<int> Msaa, FrameCap;
        public readonly ConfigEntry<bool> SharpTextures;
        // Post FX
        public readonly ConfigEntry<bool> PostFx;
        public readonly ConfigEntry<float> Bloom, BloomThreshold, BloomSize, Streaks, LensDirt, SoftGlow, Contrast, Aberration, TiltShift, TiltFocus, Trails;
        public readonly ConfigEntry<string> BloomTint, StreakTint;
        public readonly PostFx Post;

        private Material colored;
        private bool triedMaterial;
        private Texture2D vignetteTex, scanTex, leakTex, fringeTex;
        private Texture2D[] grainTex;
        private int vignetteW, vignetteH;

        // What the game had before, to put back.
        private bool captured;
        private float baseScale = 1f, baseShadow = 50f, baseLod = 1f;
        private int baseMsaa = 1, baseFrameRate = -1, baseVsync;
        private AnisotropicFiltering baseAniso;
        private string appliedKey = "";

        public Visuals()
        {
            cfg = new ConfigFile(Path.Combine(Paths.ConfigPath, "devicular-visuals.cfg"), true);
            On = cfg.Bind("Visuals", "On", true, "Use the visuals below.");
            Preset = cfg.Bind("Visuals", "Preset", "Broadcast", "The last preset picked (Custom once a slider was moved).");
            Exposure = cfg.Bind("Grade", "Exposure", 0.06f, "-0.5 darker ... 1 brighter.");
            Warmth = cfg.Bind("Grade", "Warmth", 0f, "-1 cool ... 1 warm.");
            Fade = cfg.Bind("Grade", "Fade", 0f, "Lifts the blacks (0 ... 0.3).");
            Tint = cfg.Bind("Grade", "Tint", "FF315F", "Tint color (hex).");
            TintAmount = cfg.Bind("Grade", "TintAmount", 0f, "0 ... 0.5");
            Vignette = cfg.Bind("Effects", "Vignette", 0.25f, "0 ... 1");
            Grain = cfg.Bind("Effects", "Grain", 0f, "0 ... 1");
            Scanlines = cfg.Bind("Effects", "Scanlines", 0f, "0 ... 1");
            Fringe = cfg.Bind("Effects", "Fringe", 0f, "Chromatic edge fringe, 0 ... 1");
            LightLeak = cfg.Bind("Effects", "LightLeak", 0f, "Warm red/magenta light leaks, 0 ... 1");
            Bars = cfg.Bind("Effects", "Bars", 0f, "Cinematic bars, 0 ... 0.15 of the height.");
            Frame = cfg.Bind("Effects", "Frame", false, "A thin accent frame around the picture.");
            RenderScale = cfg.Bind("Quality", "RenderScale", 1f, "Supersampling: 1 = native, 2 = render at twice the resolution (sharper, slower).");
            Msaa = cfg.Bind("Quality", "Msaa", 4, "Anti-aliasing samples: 1, 2, 4 or 8.");
            LodBias = cfg.Bind("Quality", "LodBias", 2f, "Higher keeps detailed models further away.");
            ShadowDistance = cfg.Bind("Quality", "ShadowDistance", 60f, "How far shadows are drawn (meters).");
            SharpTextures = cfg.Bind("Quality", "SharpTextures", true, "16x texture filtering for sharp floors and walls at angles.");
            FrameCap = cfg.Bind("Quality", "FrameCap", 0, "0 = the game's own; otherwise the PC's frame cap (e.g. 60, 120, 144).");
            PostFx = cfg.Bind("Post FX", "On", true, "Real post-processing: the caster camera draws into a texture that gets bloom, streaks and the rest.");
            Bloom = cfg.Bind("Post FX", "Bloom", 0.25f, "Glow around bright things, 0 ... 1.5");
            BloomThreshold = cfg.Bind("Post FX", "BloomThreshold", 0.5f, "0 = everything glows ... 1 = only the brightest lights.");
            BloomSize = cfg.Bind("Post FX", "BloomSize", 0.6f, "0 tight ... 1 wide.");
            BloomTint = cfg.Bind("Post FX", "BloomTint", "FFFFFF", "Bloom color (hex).");
            Streaks = cfg.Bind("Post FX", "Streaks", 0f, "Anamorphic lens streaks, 0 ... 1");
            StreakTint = cfg.Bind("Post FX", "StreakTint", "6E78FF", "Streak color (hex).");
            LensDirt = cfg.Bind("Post FX", "LensDirt", 0f, "Dirt and bokeh lit up by the bloom, 0 ... 1");
            SoftGlow = cfg.Bind("Post FX", "SoftGlow", 0f, "Dreamy soft focus (Orton), 0 ... 1");
            Contrast = cfg.Bind("Post FX", "Contrast", 0.15f, "Punchier darks and brights, 0 ... 1");
            Aberration = cfg.Bind("Post FX", "Aberration", 0f, "Real chromatic aberration (red/blue split at the edges), 0 ... 1");
            TiltShift = cfg.Bind("Post FX", "TiltShift", 0f, "Blur above and below the focus band (miniature look), 0 ... 1");
            TiltFocus = cfg.Bind("Post FX", "TiltFocus", 0.5f, "Where the sharp band is: 0 top ... 1 bottom.");
            Trails = cfg.Bind("Post FX", "Trails", 0f, "Motion trails (the last frames fade out), 0 ... 0.95");
            Post = new PostFx(this);
            // Pro Grade binds into this same file, so saved looks carry its settings too.
            Pro = new ProGrade(cfg);
            // The launcher can pick the look the game starts with: it's applied once, then cleared.
            var start = cfg.Bind("Visuals", "ApplyOnStart", "", "A preset or saved look to apply the next time the game starts (the launcher sets this).");
            if (!string.IsNullOrEmpty(start.Value))
            {
                string n = start.Value.Trim();
                start.Value = "";
                if (Array.IndexOf(Presets, n) > 0) ApplyPreset(n);
                else if (System.IO.File.Exists(Path.Combine(LooksFolder, n + ".look"))) LoadLook(n);
            }
        }

        public static string Tip =>
            "The look of your picture: image quality (supersampling, anti-aliasing, detail, shadows) and a grading stack " +
            "drawn over the frame (exposure, warmth, tint, fade, vignette, grain, scanlines, fringe, light leaks, bars, frame), " +
            "plus Post FX: real bloom, anamorphic streaks, lens dirt, soft glow, contrast, aberration, tilt-shift and trails.";

        // ---------- presets ----------

        /// <summary>The shader-pack grade (lift / gamma / gain, tonemappers, split toning...).</summary>
        public ProGrade Pro;

        public void ApplyPreset(string name)
        {
            float e = 0, w = 0, f = 0, ta = 0, v = 0, g = 0, s = 0, fr = 0, l = 0, b = 0, rs = 1f, lod = 2f, sd = 60f;
            // Post FX: bloom, threshold, size, streaks, dirt, soft glow, contrast, aberration, tilt, focus, trails
            float bl = 0.25f, bt = 0.5f, bs = 0.6f, st = 0f, ld = 0f, sg = 0f, ct = 0.15f, ab = 0f, ts = 0f, tf = 0.5f, trl = 0f;
            int msaa = 4;
            bool frame = false, on = true;
            string tint = "FF315F", bloomTint = "FFFFFF", streakTint = "6E78FF";
            switch (name)
            {
                case "Off": on = false; msaa = 1; lod = 1f; sd = 50f; bl = 0f; ct = 0f; break;
                case "Broadcast": e = 0.04f; v = 0.25f; rs = 1.25f; bl = 0.25f; ct = 0.15f; break;
                case "Esports Pop": e = 0.05f; v = 0.2f; rs = 1.5f; bl = 0.35f; bt = 0.65f; bs = 0.5f; ct = 0.4f; lod = 3f; break;
                case "Neon Night": e = 0.08f; v = 0.35f; l = 0.4f; ta = 0.06f; tint = "D80072"; fr = 0.1f; frame = true; rs = 1.25f;
                    bl = 0.75f; bt = 0.35f; bs = 0.75f; bloomTint = "FF315F"; st = 0.35f; streakTint = "D80072"; ld = 0.3f; ct = 0.25f; break;
                case "Cinematic": e = 0.02f; w = 0.3f; f = 0.04f; v = 0.5f; g = 0.18f; b = 0.1f; rs = 1.5f; lod = 3f; sd = 90f;
                    bl = 0.35f; bs = 0.8f; st = 0.2f; ct = 0.3f; ab = 0.15f; break;
                case "Anamorphic": w = -0.1f; v = 0.35f; b = 0.1f; rs = 1.5f; lod = 3f; sd = 90f;
                    bl = 0.4f; bt = 0.55f; bs = 0.7f; st = 0.85f; streakTint = "6E78FF"; ld = 0.25f; ct = 0.25f; ab = 0.1f; break;
                case "Dreamy": e = 0.05f; w = 0.25f; f = 0.06f; v = 0.3f; rs = 1.25f;
                    bl = 0.5f; bt = 0.25f; bs = 0.95f; sg = 0.6f; ct = 0f; ld = 0.15f; break;
                case "Miniature": e = 0.05f; v = 0.2f; rs = 1.25f; bl = 0.2f; ct = 0.35f; ts = 0.9f; tf = 0.55f; break;
                case "Retro VHS": f = 0.1f; w = 0.15f; g = 0.35f; s = 0.4f; fr = 0.3f; v = 0.35f; rs = 0.75f; msaa = 1;
                    bl = 0.35f; bt = 0.3f; ab = 0.6f; trl = 0.35f; ct = 0.1f; break;
                case "Night": e = -0.06f; w = -0.45f; v = 0.45f; ta = 0.06f; tint = "6E78FF"; bl = 0.45f; bt = 0.45f; bloomTint = "6E78FF"; ct = 0.2f; break;
                case "Clean HD": rs = 2f; msaa = 8; lod = 4f; sd = 120f; bl = 0.1f; ct = 0.1f; break;
                default: return;
            }
            On.Value = on;
            Exposure.Value = e; Warmth.Value = w; Fade.Value = f; TintAmount.Value = ta; Tint.Value = tint;
            Vignette.Value = v; Grain.Value = g; Scanlines.Value = s; Fringe.Value = fr; LightLeak.Value = l; Bars.Value = b; Frame.Value = frame;
            RenderScale.Value = rs; Msaa.Value = msaa; LodBias.Value = lod; ShadowDistance.Value = sd;
            Bloom.Value = bl; BloomThreshold.Value = bt; BloomSize.Value = bs; BloomTint.Value = bloomTint;
            Streaks.Value = st; StreakTint.Value = streakTint; LensDirt.Value = ld; SoftGlow.Value = sg; Contrast.Value = ct;
            Aberration.Value = ab; TiltShift.Value = ts; TiltFocus.Value = tf; Trails.Value = trl;
            Preset.Value = name;
        }

        // ---------- my looks (BepInEx\Devicular\looks\*.look) ----------

        public static string LooksFolder => Path.Combine(Paths.BepInExRootPath, "Devicular", "looks");
        public string LookStatus = "";

        public System.Collections.Generic.List<string> MyLooks()
        {
            var list = new System.Collections.Generic.List<string>();
            try
            {
                if (Directory.Exists(LooksFolder))
                    foreach (var f in Directory.GetFiles(LooksFolder, "*.look")) list.Add(Path.GetFileNameWithoutExtension(f));
                list.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch { }
            return list;
        }

        /// <summary>Writes every visual setting (section/key=value) to a .look file you can share.</summary>
        public void SaveLook(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) { LookStatus = "Type a name for the look first."; return; }
            try
            {
                Directory.CreateDirectory(LooksFolder);
                var sb = new System.Text.StringBuilder();
                foreach (var kv in cfg)
                    if (kv.Key.Key != "Preset") sb.Append(kv.Key.Section).Append('/').Append(kv.Key.Key).Append('=').AppendLine(kv.Value.GetSerializedValue());
                System.IO.File.WriteAllText(Path.Combine(LooksFolder, name + ".look"), sb.ToString());
                Preset.Value = name;
                LookStatus = $"Saved the look \"{name}\".";
                Devicular.Toasts.Show("Look saved", name, Dev.Good);
            }
            catch (Exception e) { LookStatus = "Couldn't save: " + e.Message; }
        }

        public void LoadLook(string name)
        {
            try
            {
                foreach (var line in System.IO.File.ReadAllLines(Path.Combine(LooksFolder, name + ".look")))
                {
                    int slash = line.IndexOf('/'), eq = line.IndexOf('=');
                    if (slash <= 0 || eq <= slash) continue;
                    var def = new ConfigDefinition(line.Substring(0, slash), line.Substring(slash + 1, eq - slash - 1));
                    if (!cfg.ContainsKey(def)) continue;
                    try { cfg[def].SetSerializedValue(line.Substring(eq + 1)); } catch { }
                }
                Preset.Value = name;
                LookStatus = $"Look: {name}";
            }
            catch (Exception e) { LookStatus = $"Couldn't load \"{name}\": {e.Message}"; }
        }

        public void DeleteLook(string name)
        {
            try { System.IO.File.Delete(Path.Combine(LooksFolder, name + ".look")); LookStatus = $"Deleted \"{name}\"."; }
            catch (Exception e) { LookStatus = "Couldn't delete: " + e.Message; }
        }

        public void OpenLooksFolder()
        {
            try { Directory.CreateDirectory(LooksFolder); Application.OpenURL("file:///" + LooksFolder.Replace(Path.DirectorySeparatorChar, '/')); } catch { }
        }

        /// <summary>Steps through the built-in presets and your saved looks (F7 / Shift+F7).</summary>
        public string Cycle(int dir)
        {
            var all = new System.Collections.Generic.List<string>();
            for (int i = 1; i < Presets.Length; i++) all.Add(Presets[i]);
            all.AddRange(MyLooks());
            int at = all.IndexOf(Preset.Value);
            at = ((at < 0 ? 0 : at + dir) % all.Count + all.Count) % all.Count;
            string n = all[at];
            if (Array.IndexOf(Presets, n) > 0) ApplyPreset(n);
            else LoadLook(n);
            if (n != "Off") On.Value = true;
            return n;
        }

        public void Set(ConfigEntry<float> entry, float value)
        {
            if (Mathf.Approximately(entry.Value, value)) return;
            entry.Value = value;
            Preset.Value = "Custom";
        }

        // ---------- quality (render pipeline) ----------

        /// <summary>Every frame from Update: applies quality settings when they change.</summary>
        public void Tick(Camera casterCamera)
        {
            Post.Tick(casterCamera);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!captured)
            {
                captured = true;
                if (urp != null)
                {
                    baseScale = urp.renderScale;
                    baseMsaa = urp.msaaSampleCount;
                    baseShadow = urp.shadowDistance;
                }
                baseLod = QualitySettings.lodBias;
                baseAniso = QualitySettings.anisotropicFiltering;
                baseFrameRate = Application.targetFrameRate;
                baseVsync = QualitySettings.vSyncCount;
            }

            bool on = On.Value;
            string key = on ? $"{Post.Attached}|{RenderScale.Value:0.00}|{Msaa.Value}|{LodBias.Value:0.0}|{ShadowDistance.Value:0}|{SharpTextures.Value}|{FrameCap.Value}" : "off";
            if (key == appliedKey) return;
            appliedKey = key;
            try
            {
                if (urp != null)
                {
                    // Supersampling: with Post FX the caster picture's own texture is bigger (works in VR too).
                    // Without it, only in flat (PC) view: VR players' eyes use their own resolution scale.
                    urp.renderScale = on && !Post.Attached && !UnityEngine.XR.XRSettings.enabled ? Mathf.Clamp(RenderScale.Value, 0.5f, 2f) : baseScale;
                    urp.msaaSampleCount = on ? NearestMsaa(Msaa.Value) : baseMsaa;
                    urp.shadowDistance = on ? Mathf.Clamp(ShadowDistance.Value, 10f, 200f) : baseShadow;
                }
                QualitySettings.lodBias = on ? Mathf.Clamp(LodBias.Value, 0.5f, 6f) : baseLod;
                QualitySettings.anisotropicFiltering = on && SharpTextures.Value ? AnisotropicFiltering.ForceEnable : baseAniso;
                if (on && FrameCap.Value > 0)
                {
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = Mathf.Clamp(FrameCap.Value, 30, 360);
                }
                else
                {
                    QualitySettings.vSyncCount = baseVsync;
                    Application.targetFrameRate = baseFrameRate;
                }
            }
            catch (Exception e)
            {
                Mod.Log?.LogWarning("Visuals: couldn't apply quality settings: " + e.Message);
            }
        }

        internal static int NearestMsaa(int v) => v >= 8 ? 8 : v >= 4 ? 4 : v >= 2 ? 2 : 1;

        public void Restore()
        {
            Post.Shutdown();
            if (!captured) return;
            appliedKey = "";
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            try
            {
                if (urp != null)
                {
                    urp.renderScale = baseScale;
                    urp.msaaSampleCount = baseMsaa;
                    urp.shadowDistance = baseShadow;
                }
                QualitySettings.lodBias = baseLod;
                QualitySettings.anisotropicFiltering = baseAniso;
                QualitySettings.vSyncCount = baseVsync;
                Application.targetFrameRate = baseFrameRate;
            }
            catch
            {
                // Closing.
            }
        }

        // ---------- the grading stack (OnGUI, Repaint) ----------

        /// <summary>Draws the grade and screen effects over the frame. Call first in OnGUI, before any overlay.</summary>
        public void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            // Post FX first: it puts the caster camera's picture on the screen (with bloom and the rest).
            if (Post.Attached) Post.Composite();
            if (!On.Value) return;
            float w = Screen.width, h = Screen.height;

            // Grade: GPU blend modes over the finished picture.
            if (Material())
            {
                float e = Mathf.Clamp(Exposure.Value, -0.5f, 1f);
                if (e > 0.001f) Quad(BlendMode.DstColor, BlendMode.One, new Color(e, e, e, 1f));
                else if (e < -0.001f) Quad(BlendMode.DstColor, BlendMode.Zero, new Color(1f + e, 1f + e, 1f + e, 1f));

                float t = Mathf.Clamp(Warmth.Value, -1f, 1f);
                if (Mathf.Abs(t) > 0.001f)
                {
                    var c = t > 0 ? new Color(1f, 1f - 0.07f * t, 1f - 0.2f * t, 1f) : new Color(1f + 0.18f * t, 1f + 0.05f * t, 1f, 1f);
                    Quad(BlendMode.DstColor, BlendMode.Zero, c);
                }

                float ta = Mathf.Clamp(TintAmount.Value, 0f, 0.5f);
                if (ta > 0.001f)
                {
                    var tc = Dev.Hex(Tint.Value);
                    Quad(BlendMode.DstColor, BlendMode.Zero, Color.Lerp(Color.white, tc, ta));
                }

                float f = Mathf.Clamp(Fade.Value, 0f, 0.3f);
                if (f > 0.001f) Quad(BlendMode.OneMinusDstColor, BlendMode.One, new Color(f, f, f * 1.05f, 1f));
            }

            var old = GUI.color;
            float vg = Mathf.Clamp01(Vignette.Value);
            if (vg > 0.001f)
            {
                GUI.color = new Color(1f, 1f, 1f, vg);
                GUI.DrawTexture(new Rect(0, 0, w, h), VignetteTex(), ScaleMode.StretchToFill, true);
            }

            float fr = Mathf.Clamp01(Fringe.Value);
            if (fr > 0.001f)
            {
                GUI.color = new Color(1f, 1f, 1f, fr * 0.55f);
                GUI.DrawTexture(new Rect(0, 0, w, h), FringeTex(), ScaleMode.StretchToFill, true);
            }

            float lk = Mathf.Clamp01(LightLeak.Value);
            if (lk > 0.001f)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 0.6f);
                GUI.color = new Color(1f, 1f, 1f, lk * pulse);
                GUI.DrawTexture(new Rect(0, 0, w, h), LeakTex(), ScaleMode.StretchToFill, true);
            }

            float sc = Mathf.Clamp01(Scanlines.Value);
            if (sc > 0.001f)
            {
                GUI.color = new Color(1f, 1f, 1f, sc * 0.5f);
                var tex = ScanTex();
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), tex, new Rect(0, Time.unscaledTime * 0.02f, 1f, h / 3f));
            }

            float gr = Mathf.Clamp01(Grain.Value);
            if (gr > 0.001f)
            {
                var tex = GrainTex(Mathf.FloorToInt(Time.unscaledTime * 24f));
                GUI.color = new Color(1f, 1f, 1f, gr * 0.35f);
                float ox = UnityEngine.Random.value, oy = UnityEngine.Random.value;
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), tex, new Rect(ox, oy, w / 256f, h / 256f));
            }

            float bars = Mathf.Clamp(Bars.Value, 0f, 0.15f);
            if (bars > 0.001f)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, w, h * bars), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, h * (1f - bars), w, h * bars), Texture2D.whiteTexture);
            }

            if (Frame.Value)
            {
                float t = Mathf.Max(2f, h / 360f);
                GUI.color = new Color(Brand.Red.r, Brand.Red.g, Brand.Red.b, 0.9f);
                GUI.DrawTexture(new Rect(0, 0, w, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, 0, t, h), Texture2D.whiteTexture);
                GUI.color = new Color(Brand.Magenta.r, Brand.Magenta.g, Brand.Magenta.b, 0.9f);
                GUI.DrawTexture(new Rect(0, h - t, w, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(w - t, 0, t, h), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        private bool Material()
        {
            if (colored != null) return true;
            if (triedMaterial) return false;
            triedMaterial = true;
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                Mod.Log?.LogWarning("Visuals: Hidden/Internal-Colored isn't in this build; exposure, warmth, tint and fade are off. The other effects still work.");
                return false;
            }
            colored = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            colored.SetInt("_Cull", (int)CullMode.Off);
            colored.SetInt("_ZWrite", 0);
            colored.SetInt("_ZTest", (int)CompareFunction.Always);
            return true;
        }

        private void Quad(BlendMode src, BlendMode dst, Color c)
        {
            colored.SetInt("_SrcBlend", (int)src);
            colored.SetInt("_DstBlend", (int)dst);
            colored.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.QUADS);
            GL.Color(c);
            GL.Vertex3(0, 0, 0);
            GL.Vertex3(0, Screen.height, 0);
            GL.Vertex3(Screen.width, Screen.height, 0);
            GL.Vertex3(Screen.width, 0, 0);
            GL.End();
            GL.PopMatrix();
        }

        // ---------- generated textures ----------

        private static Texture2D NewTex(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = wrap, filterMode = FilterMode.Bilinear };

        private Texture2D VignetteTex()
        {
            int w = 256, h = Mathf.Clamp(Mathf.RoundToInt(256f * Screen.height / Mathf.Max(1, Screen.width)), 64, 256);
            if (vignetteTex != null && vignetteW == w && vignetteH == h) return vignetteTex;
            if (vignetteTex != null) UnityEngine.Object.Destroy(vignetteTex);
            vignetteTex = NewTex(w, h);
            vignetteW = w;
            vignetteH = h;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.45f, d));
                px[y * w + x] = new Color32(0, 0, 0, (byte)(a * 255));
            }
            vignetteTex.SetPixels32(px);
            vignetteTex.Apply();
            return vignetteTex;
        }

        private Texture2D FringeTex()
        {
            if (fringeTex != null) return fringeTex;
            const int s = 128;
            fringeTex = NewTex(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                float edge = Mathf.InverseLerp(0.62f, 1f, Mathf.Max(Mathf.Abs(u * 2 - 1), Mathf.Abs(v * 2 - 1)));
                edge = edge * edge;
                // Red on the left/top, blue on the right/bottom: like a lens splitting colors at the edges.
                float r = Mathf.Clamp01(1f - u + (1f - v) * 0.3f), b = Mathf.Clamp01(u + v * 0.3f);
                px[y * s + x] = new Color32((byte)(255 * r), (byte)(40), (byte)(255 * b), (byte)(edge * 160));
            }
            fringeTex.SetPixels32(px);
            fringeTex.Apply();
            return fringeTex;
        }

        private Texture2D LeakTex()
        {
            if (leakTex != null) return leakTex;
            const int w = 256, h = 144;
            leakTex = NewTex(w, h);
            var px = new Color32[w * h];
            var red = Brand.Red;
            var mag = Brand.Magenta;
            var blue = Brand.Blue;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w, v = (float)y / h;
                // Warm leak from the top left, magenta along the top, a cool touch at the bottom right.
                float a1 = Mathf.Clamp01(1f - Mathf.Sqrt(u * u * 1.6f + (1 - v) * (1 - v) * 2.2f)) * 0.75f;
                float a2 = Mathf.Clamp01(1f - Mathf.Sqrt((u - 0.55f) * (u - 0.55f) * 3f + (1 - v) * (1 - v) * 9f)) * 0.45f;
                float a3 = Mathf.Clamp01(1f - Mathf.Sqrt((1 - u) * (1 - u) * 2.5f + v * v * 3f)) * 0.35f;
                float a = Mathf.Clamp01(a1 + a2 + a3);
                var c = a <= 0.0001f ? red : (red * a1 + mag * a2 + blue * a3) / Mathf.Max(0.0001f, a1 + a2 + a3);
                px[y * w + x] = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(a * 200));
            }
            leakTex.SetPixels32(px);
            leakTex.Apply();
            return leakTex;
        }

        private Texture2D ScanTex()
        {
            if (scanTex != null) return scanTex;
            scanTex = NewTex(1, 3, TextureWrapMode.Repeat);
            scanTex.filterMode = FilterMode.Point;
            scanTex.SetPixels32(new[] { new Color32(0, 0, 0, 200), new Color32(0, 0, 0, 40), new Color32(0, 0, 0, 0) });
            scanTex.Apply();
            return scanTex;
        }

        private Texture2D GrainTex(int frame)
        {
            if (grainTex == null)
            {
                grainTex = new Texture2D[4];
                var rng = new System.Random(1533390);
                for (int i = 0; i < grainTex.Length; i++)
                {
                    const int s = 256;
                    var t = NewTex(s, s, TextureWrapMode.Repeat);
                    t.filterMode = FilterMode.Point;
                    var px = new Color32[s * s];
                    for (int p = 0; p < px.Length; p++)
                    {
                        byte g = (byte)rng.Next(0, 256);
                        px[p] = new Color32(g, g, g, (byte)(Math.Abs(g - 128) * 2));
                    }
                    t.SetPixels32(px);
                    t.Apply();
                    grainTex[i] = t;
                }
            }
            return grainTex[((frame % grainTex.Length) + grainTex.Length) % grainTex.Length];
        }
    }
}
