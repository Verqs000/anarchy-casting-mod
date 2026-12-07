using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DevicularCaster
{
    /// <summary>
    /// The Caster Pro shader pack (BepInEx\Devicular\casterpro.shaders, built by ShaderKit with the game's Unity version).
    /// It carries URP's post-processing data and every post shader the game's build stripped, plus the Pro Grade uber
    /// shader. Loading it hands that data to the game's URP renderers, which turns native URP post-processing back on
    /// (the Native URP column), and gives Pro Grade its shader. Without the file nothing changes.
    /// </summary>
    internal static class ShaderPack
    {
        public static string PackFile => Path.Combine(Paths.BepInExRootPath, "Devicular", "casterpro.shaders");
        public static bool Tried { get; private set; }
        public static bool Loaded { get; private set; }
        public static int Renderers { get; private set; }
        public static string Status { get; private set; } = "Not loaded yet.";
        public static Shader Uber { get; private set; }

        private static AssetBundle bundle;
        private static PostProcessData data;

        public static void Load()
        {
            if (Tried) return;
            Tried = true;
            try
            {
                if (!File.Exists(PackFile))
                {
                    Status = "No shader pack installed. Native URP and Pro Grade need casterpro.shaders (see ShaderKit).";
                    return;
                }
                bundle = AssetBundle.LoadFromFile(PackFile);
                if (bundle == null)
                {
                    Status = "The shader pack couldn't be opened. It has to be built with the game's Unity version (6000.2.9f1).";
                    return;
                }
                foreach (var s in bundle.LoadAllAssets<Shader>())
                    if (s != null && s.name == "Hidden/CasterPro/Uber") Uber = s;
                if (Uber != null && !Uber.isSupported) Uber = null;
                var all = bundle.LoadAllAssets<PostProcessData>();
                data = all.Length > 0 ? all[0] : null;
                Loaded = true;
                Renderers = Inject();
                bool native = Shader.Find("Hidden/Universal Render Pipeline/UberPost") != null;
                Status = "Shader pack loaded" +
                         (native ? $"  ·  native URP on ({Renderers} renderer{(Renderers == 1 ? "" : "s")})" : "  ·  no URP post shaders inside") +
                         (Uber != null ? "  ·  Pro Grade ready" : "  ·  no Pro Grade shader");
            }
            catch (Exception e)
            {
                Status = "Shader pack failed: " + e.Message;
            }
            finally
            {
                Mod.Log?.LogInfo("Shader pack: " + Status);
            }
        }

        /// <summary>Gives the pack's post-processing data to every URP renderer the game has.</summary>
        private static int Inject()
        {
            if (data == null) return 0;
            var assets = new HashSet<UniversalRenderPipelineAsset>();
            void Add(RenderPipelineAsset a) { if (a is UniversalRenderPipelineAsset u) assets.Add(u); }
            Add(GraphicsSettings.defaultRenderPipeline);
            Add(GraphicsSettings.currentRenderPipeline);
            Add(QualitySettings.renderPipeline);
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                try { Add(QualitySettings.GetRenderPipelineAssetAt(i)); } catch { }
            }
            var listField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
            int n = 0;
            foreach (var a in assets)
            {
                if (!(listField?.GetValue(a) is ScriptableRendererData[] list)) continue;
                foreach (var r in list)
                {
                    if (!(r is UniversalRendererData u) || u.postProcessData == data) continue;
                    // The setter marks the renderer dirty, so URP rebuilds it with the post passes next frame.
                    u.postProcessData = data;
                    n++;
                }
            }
            return n;
        }
    }

    /// <summary>
    /// Pro Grade: a full color-grading engine in one GPU pass (the pack's uber shader), run inside Post FX before
    /// bloom: exposure and white balance, lift / gamma / gain wheels, log contrast with a pivot, saturation, vibrance,
    /// hue, split toning, shadows / mids / highlights, five tonemappers, sharpen, chromatic aberration, a shaped
    /// vignette, film grain and dithering. Settings live in devicular-visuals.cfg ("Pro Grade"), so saved looks carry them.
    /// </summary>
    internal sealed class ProGrade
    {
        public static ProGrade Current;
        public static readonly string[] Tonemaps = { "None", "ACES", "AgX", "Filmic", "Neutral" };
        public static readonly string[] PresetNames =
        {
            "Neutral", "Film", "Teal & Orange", "Punchy", "Bleach Bypass", "Noir", "Warm Sunset", "Cold Steel", "Pastel", "Vivid HDR",
            "Technicolor", "Cinema Print", "Retro CRT", "Comic", "Fisheye Cam", "Dreamy", "Night Vision", "Infrared"
        };

        public readonly ConfigEntry<bool> On, Dither;
        public readonly ConfigEntry<float> Exposure, Temperature, Tint, Contrast, Pivot, Saturation, Vibrance, Hue;
        public readonly ConfigEntry<float> LiftHue, LiftAmt, LiftMaster, GammaHue, GammaAmt, GammaMaster, GainHue, GainAmt, GainMaster;
        public readonly ConfigEntry<float> SplitShadowHue, SplitShadowAmt, SplitHighHue, SplitHighAmt, SplitBalance;
        public readonly ConfigEntry<float> ShadowsLevel, MidsLevel, HighsLevel;
        public readonly ConfigEntry<float> Sharpen, Aberration, Grain, GrainSize, GrainLuma, VigAmount, VigSmooth, VigRound;
        public readonly ConfigEntry<string> Tonemap, VigColor;
        // v2
        public readonly ConfigEntry<float> Distort, DistortZoom, Clarity, FakeHdr, Toon, Technicolor, Dpx, Duotone, DuoDarkHue, DuoLightHue, Posterize, Crt, CrtCurve;
        public readonly ConfigEntry<float> MixRR, MixRG, MixRB, MixGR, MixGG, MixGB, MixBR, MixBG, MixBB;
        public readonly ConfigEntry<string> Lut;
        public readonly ConfigEntry<float> LutAmount, AutoTarget, AutoSpeed, AutoMin, AutoMax;
        public readonly ConfigEntry<bool> AutoExposure;
        /// <summary>Every setting, for reset and share codes.</summary>
        public readonly List<ConfigEntryBase> All = new List<ConfigEntryBase>();

        private Material mat;
        private RenderTexture last;
        private static readonly int
            pExposure = Shader.PropertyToID("_Exposure"), pTemp = Shader.PropertyToID("_Temperature"), pTint = Shader.PropertyToID("_TintShift"),
            pLift = Shader.PropertyToID("_Lift"), pGamma = Shader.PropertyToID("_Gamma"), pGain = Shader.PropertyToID("_Gain"),
            pContrast = Shader.PropertyToID("_Contrast"), pPivot = Shader.PropertyToID("_Pivot"), pSat = Shader.PropertyToID("_Saturation"),
            pVib = Shader.PropertyToID("_Vibrance"), pHue = Shader.PropertyToID("_Hue"), pSplitS = Shader.PropertyToID("_SplitShadows"),
            pSplitH = Shader.PropertyToID("_SplitHighs"), pSplitB = Shader.PropertyToID("_SplitBalance"), pShadows = Shader.PropertyToID("_Shadows"),
            pMids = Shader.PropertyToID("_Mids"), pHighs = Shader.PropertyToID("_Highs"), pTone = Shader.PropertyToID("_Tonemap"),
            pSharpen = Shader.PropertyToID("_Sharpen"), pCa = Shader.PropertyToID("_Aberration"), pVigC = Shader.PropertyToID("_VigColor"),
            pVigA = Shader.PropertyToID("_VigAmount"), pVigS = Shader.PropertyToID("_VigSmooth"), pVigR = Shader.PropertyToID("_VigRound"),
            pGrain = Shader.PropertyToID("_Grain"), pGrainS = Shader.PropertyToID("_GrainSize"), pGrainL = Shader.PropertyToID("_GrainLuma"),
            pDither = Shader.PropertyToID("_Dither"), pSeed = Shader.PropertyToID("_Seed"),
            pDistort = Shader.PropertyToID("_Distort"), pZoom = Shader.PropertyToID("_DistortZoom"), pClarity = Shader.PropertyToID("_Clarity"),
            pHdr = Shader.PropertyToID("_FakeHdr"), pToon = Shader.PropertyToID("_Toon"), pMixR = Shader.PropertyToID("_MixR"),
            pMixG = Shader.PropertyToID("_MixG"), pMixB = Shader.PropertyToID("_MixB"), pTech = Shader.PropertyToID("_Technicolor"),
            pDpx = Shader.PropertyToID("_Dpx"), pLut = Shader.PropertyToID("_Lut"), pLutA = Shader.PropertyToID("_LutAmount"),
            pLutS = Shader.PropertyToID("_LutSize"), pDuoD = Shader.PropertyToID("_DuoDark"), pDuoL = Shader.PropertyToID("_DuoLight"),
            pDuo = Shader.PropertyToID("_Duotone"), pPoster = Shader.PropertyToID("_Posterize"), pCrt = Shader.PropertyToID("_Crt"),
            pCrtC = Shader.PropertyToID("_CrtCurve");

        public ProGrade(ConfigFile cfg)
        {
            const string S = "Pro Grade";
            On = cfg.Bind(S, "On", true, "Run the Pro Grade pass (needs the shader pack).");
            Exposure = cfg.Bind(S, "Exposure", 0f, "Stops, -2 ... 2.");
            Temperature = cfg.Bind(S, "Temperature", 0f, "-1 cool ... 1 warm.");
            Tint = cfg.Bind(S, "Tint", 0f, "-1 green ... 1 magenta.");
            Contrast = cfg.Bind(S, "Contrast", 0f, "-1 ... 1, in log space around the pivot.");
            Pivot = cfg.Bind(S, "Pivot", 0.18f, "Contrast pivot (mid grey), 0.05 ... 0.5.");
            Saturation = cfg.Bind(S, "Saturation", 0f, "-1 (grey) ... 1.");
            Vibrance = cfg.Bind(S, "Vibrance", 0f, "-1 ... 1: lifts dull colors more than vivid ones.");
            Hue = cfg.Bind(S, "Hue", 0f, "Hue shift in degrees, -180 ... 180.");
            LiftHue = cfg.Bind(S, "LiftHue", 0f, "Shadows wheel: hue 0 ... 360.");
            LiftAmt = cfg.Bind(S, "LiftAmount", 0f, "Shadows wheel: color strength 0 ... 1.");
            LiftMaster = cfg.Bind(S, "LiftMaster", 0f, "Shadows wheel: brightness -1 ... 1.");
            GammaHue = cfg.Bind(S, "GammaHue", 0f, "Midtones wheel: hue.");
            GammaAmt = cfg.Bind(S, "GammaAmount", 0f, "Midtones wheel: color strength.");
            GammaMaster = cfg.Bind(S, "GammaMaster", 0f, "Midtones wheel: brightness.");
            GainHue = cfg.Bind(S, "GainHue", 0f, "Highlights wheel: hue.");
            GainAmt = cfg.Bind(S, "GainAmount", 0f, "Highlights wheel: color strength.");
            GainMaster = cfg.Bind(S, "GainMaster", 0f, "Highlights wheel: brightness.");
            SplitShadowHue = cfg.Bind(S, "SplitShadowHue", 200f, "Split toning: shadow hue.");
            SplitShadowAmt = cfg.Bind(S, "SplitShadowAmount", 0f, "Split toning: shadow strength 0 ... 1.");
            SplitHighHue = cfg.Bind(S, "SplitHighlightHue", 35f, "Split toning: highlight hue.");
            SplitHighAmt = cfg.Bind(S, "SplitHighlightAmount", 0f, "Split toning: highlight strength 0 ... 1.");
            SplitBalance = cfg.Bind(S, "SplitBalance", 0f, "-1 more shadows ... 1 more highlights.");
            ShadowsLevel = cfg.Bind(S, "Shadows", 1f, "Shadows level 0.5 ... 1.5.");
            MidsLevel = cfg.Bind(S, "Midtones", 1f, "Midtones level 0.5 ... 1.5.");
            HighsLevel = cfg.Bind(S, "Highlights", 1f, "Highlights level 0.5 ... 1.5.");
            Tonemap = cfg.Bind(S, "Tonemap", "None", new ConfigDescription("Tonemapper.", new AcceptableValueList<string>(Tonemaps)));
            Sharpen = cfg.Bind(S, "Sharpen", 0f, "0 ... 1.");
            Aberration = cfg.Bind(S, "Aberration", 0f, "0 ... 1.");
            Grain = cfg.Bind(S, "Grain", 0f, "0 ... 1.");
            GrainSize = cfg.Bind(S, "GrainSize", 1.5f, "Grain size in pixels, 1 ... 4.");
            GrainLuma = cfg.Bind(S, "GrainLuma", 0.7f, "How much grain fades in the brights, 0 ... 1.");
            VigAmount = cfg.Bind(S, "Vignette", 0f, "0 ... 1.");
            VigSmooth = cfg.Bind(S, "VignetteSoftness", 0.5f, "0.05 ... 1.");
            VigRound = cfg.Bind(S, "VignetteRoundness", 0.6f, "0 follows the screen ... 1 a circle.");
            VigColor = cfg.Bind(S, "VignetteColor", "000000", "Vignette color (hex).");
            Dither = cfg.Bind(S, "Dither", true, "Removes banding in smooth gradients.");
            Distort = cfg.Bind(S, "LensDistortion", 0f, "-1 pincushion ... 1 barrel (fisheye).");
            DistortZoom = cfg.Bind(S, "LensZoom", 1f, "Zoom to hide the bent edges, 0.5 ... 1.5.");
            Clarity = cfg.Bind(S, "Clarity", 0f, "Local contrast in the midtones, -1 ... 1.");
            FakeHdr = cfg.Bind(S, "FakeHDR", 0f, "Lifts dark areas and tames bright ones, 0 ... 1.");
            Toon = cfg.Bind(S, "Toon", 0f, "Ink outlines, 0 ... 1.");
            Technicolor = cfg.Bind(S, "Technicolor", 0f, "Three-strip Technicolor, 0 ... 1.");
            Dpx = cfg.Bind(S, "CinemaPrint", 0f, "Cineon / DPX film print look, 0 ... 1.");
            Duotone = cfg.Bind(S, "Duotone", 0f, "Two-color picture, 0 ... 1.");
            DuoDarkHue = cfg.Bind(S, "DuotoneDarkHue", 240f, "Duotone shadow hue.");
            DuoLightHue = cfg.Bind(S, "DuotoneLightHue", 45f, "Duotone highlight hue.");
            Posterize = cfg.Bind(S, "Posterize", 0f, "Color levels (0 off, 2 ... 32).");
            Crt = cfg.Bind(S, "CRT", 0f, "Scanlines and an aperture-grille mask, 0 ... 1.");
            CrtCurve = cfg.Bind(S, "CRTCurve", 0f, "Curved tube screen, 0 ... 1.");
            MixRR = cfg.Bind(S, "MixRedFromRed", 1f, "Channel mixer."); MixRG = cfg.Bind(S, "MixRedFromGreen", 0f, "Channel mixer."); MixRB = cfg.Bind(S, "MixRedFromBlue", 0f, "Channel mixer.");
            MixGR = cfg.Bind(S, "MixGreenFromRed", 0f, "Channel mixer."); MixGG = cfg.Bind(S, "MixGreenFromGreen", 1f, "Channel mixer."); MixGB = cfg.Bind(S, "MixGreenFromBlue", 0f, "Channel mixer.");
            MixBR = cfg.Bind(S, "MixBlueFromRed", 0f, "Channel mixer."); MixBG = cfg.Bind(S, "MixBlueFromGreen", 0f, "Channel mixer."); MixBB = cfg.Bind(S, "MixBlueFromBlue", 1f, "Channel mixer.");
            Lut = cfg.Bind(S, "LUT", "", "A .cube file in BepInEx\\Devicular\\LUTs (empty: none).");
            LutAmount = cfg.Bind(S, "LUTAmount", 1f, "How much of the LUT, 0 ... 1.");
            AutoExposure = cfg.Bind(S, "AutoExposure", false, "Adapts exposure to the scene, like an eye or a camera.");
            AutoTarget = cfg.Bind(S, "AutoTarget", 0.4f, "The brightness auto exposure aims for, 0.1 ... 0.8.");
            AutoSpeed = cfg.Bind(S, "AutoSpeed", 1.5f, "How fast it adapts, 0.2 ... 6.");
            AutoMin = cfg.Bind(S, "AutoMin", -1.5f, "Lowest auto exposure, EV.");
            AutoMax = cfg.Bind(S, "AutoMax", 1.5f, "Highest auto exposure, EV.");
            foreach (var e in new ConfigEntryBase[]
                     {
                         Exposure, Temperature, Tint, Contrast, Pivot, Saturation, Vibrance, Hue, LiftHue, LiftAmt, LiftMaster, GammaHue, GammaAmt, GammaMaster,
                         GainHue, GainAmt, GainMaster, SplitShadowHue, SplitShadowAmt, SplitHighHue, SplitHighAmt, SplitBalance, ShadowsLevel, MidsLevel, HighsLevel,
                         Tonemap, Sharpen, Aberration, Grain, GrainSize, GrainLuma, VigAmount, VigSmooth, VigRound, VigColor, Dither,
                         Distort, DistortZoom, Clarity, FakeHdr, Toon, Technicolor, Dpx, Duotone, DuoDarkHue, DuoLightHue, Posterize, Crt, CrtCurve,
                         MixRR, MixRG, MixRB, MixGR, MixGG, MixGB, MixBR, MixBG, MixBB, Lut, LutAmount, AutoExposure, AutoTarget, AutoSpeed, AutoMin, AutoMax
                     })
                All.Add(e);
            Current = this;
        }

        public bool Available => ShaderPack.Uber != null;
        public bool Active => Available && On.Value;

        public string Status =>
            !ShaderPack.Loaded ? ShaderPack.Status :
            !Available ? "The shader pack has no Pro Grade shader (rebuild it with ShaderKit)." :
            On.Value ? "On  ·  runs inside Post FX, before bloom" : "Off";

        private static Vector4 Wheel(float hue, float amount, float master)
        {
            var c = Color.HSVToRGB(Mathf.Repeat(hue, 360f) / 360f, 1f, 1f);
            float mean = (c.r + c.g + c.b) / 3f;
            float a = Mathf.Clamp01(amount) * 0.5f;
            return new Vector4(0.5f + (c.r - mean) * a, 0.5f + (c.g - mean) * a, 0.5f + (c.b - mean) * a, master);
        }

        private static Vector4 Tone(float hue, float amount)
        {
            var c = Color.HSVToRGB(Mathf.Repeat(hue, 360f) / 360f, 0.7f, 1f);
            // Normalized so the toning shifts the color, not the brightness.
            float y = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
            float k = 0.5f / Mathf.Max(0.01f, y);
            return new Vector4(c.r * k, c.g * k, c.b * k, Mathf.Clamp01(amount));
        }

        /// <summary>The graded picture (a temporary texture, freed on the next call), or the input when Pro Grade is off.</summary>
        public Texture Apply(Texture src)
        {
            if (last != null)
            {
                RenderTexture.ReleaseTemporary(last);
                last = null;
            }
            if (!Active || src == null) return src;
            if (mat == null) mat = new Material(ShaderPack.Uber) { hideFlags = HideFlags.HideAndDontSave, name = "Pro Grade" };

            mat.SetFloat(pExposure, Mathf.Clamp(Exposure.Value, -2f, 2f));
            mat.SetFloat(pTemp, Mathf.Clamp(Temperature.Value, -1f, 1f));
            mat.SetFloat(pTint, Mathf.Clamp(Tint.Value, -1f, 1f));
            mat.SetVector(pLift, Wheel(LiftHue.Value, LiftAmt.Value, Mathf.Clamp(LiftMaster.Value, -1f, 1f)));
            mat.SetVector(pGamma, Wheel(GammaHue.Value, GammaAmt.Value, Mathf.Clamp(GammaMaster.Value, -1f, 1f) * 0.5f));
            mat.SetVector(pGain, Wheel(GainHue.Value, GainAmt.Value, Mathf.Clamp(GainMaster.Value, -1f, 1f) * 0.5f));
            mat.SetFloat(pContrast, Mathf.Clamp(Contrast.Value, -1f, 1f));
            mat.SetFloat(pPivot, Mathf.Clamp(Pivot.Value, 0.05f, 0.5f));
            mat.SetFloat(pSat, Mathf.Clamp(Saturation.Value, -1f, 1f));
            mat.SetFloat(pVib, Mathf.Clamp(Vibrance.Value, -1f, 1f));
            mat.SetFloat(pHue, Mathf.Clamp(Hue.Value, -180f, 180f));
            mat.SetVector(pSplitS, Tone(SplitShadowHue.Value, SplitShadowAmt.Value));
            mat.SetVector(pSplitH, Tone(SplitHighHue.Value, SplitHighAmt.Value));
            mat.SetFloat(pSplitB, Mathf.Clamp(SplitBalance.Value, -1f, 1f));
            float sh = Mathf.Clamp(ShadowsLevel.Value, 0.5f, 1.5f), mi = Mathf.Clamp(MidsLevel.Value, 0.5f, 1.5f), hi = Mathf.Clamp(HighsLevel.Value, 0.5f, 1.5f);
            mat.SetVector(pShadows, new Vector4(sh, sh, sh, 1f));
            mat.SetVector(pMids, new Vector4(mi, mi, mi, 1f));
            mat.SetVector(pHighs, new Vector4(hi, hi, hi, 1f));
            mat.SetFloat(pTone, Mathf.Max(0, Array.IndexOf(Tonemaps, Tonemap.Value)));
            mat.SetFloat(pSharpen, Mathf.Clamp01(Sharpen.Value));
            mat.SetFloat(pCa, Mathf.Clamp01(Aberration.Value));
            mat.SetColor(pVigC, Dev.Hex(VigColor.Value));
            mat.SetFloat(pVigA, Mathf.Clamp01(VigAmount.Value));
            mat.SetFloat(pVigS, Mathf.Clamp(VigSmooth.Value, 0.05f, 1f));
            mat.SetFloat(pVigR, Mathf.Clamp01(VigRound.Value));
            mat.SetFloat(pGrain, Mathf.Clamp01(Grain.Value));
            mat.SetFloat(pGrainS, Mathf.Clamp(GrainSize.Value, 1f, 4f));
            mat.SetFloat(pGrainL, Mathf.Clamp01(GrainLuma.Value));
            mat.SetFloat(pDither, Dither.Value ? 1f : 0f);
            mat.SetFloat(pSeed, (Time.frameCount % 977) * 0.137f);

            // v2
            mat.SetFloat(pDistort, Mathf.Clamp(Distort.Value, -1f, 1f));
            mat.SetFloat(pZoom, Mathf.Clamp(DistortZoom.Value, 0.5f, 1.5f));
            mat.SetFloat(pClarity, Mathf.Clamp(Clarity.Value, -1f, 1f));
            mat.SetFloat(pHdr, Mathf.Clamp01(FakeHdr.Value));
            mat.SetFloat(pToon, Mathf.Clamp01(Toon.Value));
            mat.SetVector(pMixR, new Vector4(MixRR.Value, MixRG.Value, MixRB.Value, 0f));
            mat.SetVector(pMixG, new Vector4(MixGR.Value, MixGG.Value, MixGB.Value, 0f));
            mat.SetVector(pMixB, new Vector4(MixBR.Value, MixBG.Value, MixBB.Value, 0f));
            mat.SetFloat(pTech, Mathf.Clamp01(Technicolor.Value));
            mat.SetFloat(pDpx, Mathf.Clamp01(Dpx.Value));
            mat.SetFloat(pDuo, Mathf.Clamp01(Duotone.Value));
            mat.SetColor(pDuoD, Color.HSVToRGB(Mathf.Repeat(DuoDarkHue.Value, 360f) / 360f, 0.75f, 0.22f));
            mat.SetColor(pDuoL, Color.HSVToRGB(Mathf.Repeat(DuoLightHue.Value, 360f) / 360f, 0.45f, 1f));
            float lv = Posterize.Value < 2f ? 0f : Mathf.Clamp(Mathf.Round(Posterize.Value), 2f, 32f);
            mat.SetFloat(pPoster, lv);
            mat.SetFloat(pCrt, Mathf.Clamp01(Crt.Value));
            mat.SetFloat(pCrtC, Mathf.Clamp01(CrtCurve.Value));
            var lut = Luts.Get(Lut.Value);
            mat.SetTexture(pLut, lut != null ? (Texture)lut : Luts.Identity);
            mat.SetFloat(pLutA, lut != null ? Mathf.Clamp01(LutAmount.Value) : 0f);
            mat.SetFloat(pLutS, lut != null ? lut.width : 2f);
            if (AutoExposure.Value)
            {
                Auto.Measure(src, Mathf.Clamp(AutoTarget.Value, 0.1f, 0.8f), Mathf.Clamp(AutoSpeed.Value, 0.2f, 6f), AutoMin.Value, AutoMax.Value);
                mat.SetFloat(pExposure, Mathf.Clamp(Exposure.Value, -2f, 2f) + Auto.Ev);
            }

            var desc = new RenderTextureDescriptor(src.width, src.height, src is RenderTexture rt ? rt.format : RenderTextureFormat.Default, 0) { msaaSamples = 1 };
            last = RenderTexture.GetTemporary(desc);
            last.filterMode = FilterMode.Bilinear;
            var prev = RenderTexture.active;
            Graphics.Blit(src, last, mat);
            RenderTexture.active = prev;
            return last;
        }

        public void Shutdown()
        {
            if (last != null) RenderTexture.ReleaseTemporary(last);
            last = null;
            if (mat != null) UnityEngine.Object.Destroy(mat);
            mat = null;
            Auto.Release();
        }

        /// <summary>The live auto exposure (EV), for the menu.</summary>
        public float AutoEv => Auto.Ev;
        private readonly AutoExposureMeter Auto = new AutoExposureMeter();

        /// <summary>The whole grade as one line (CPGRADE:base64) others can paste.</summary>
        public string ShareCode()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var e in All) sb.Append(e.Definition.Key).Append('=').Append(e.GetSerializedValue()).Append('\n');
            return "CPGRADE:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
        }

        public bool LoadCode(string code)
        {
            code = (code ?? "").Trim();
            if (!code.StartsWith("CPGRADE:")) return false;
            try
            {
                string text = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(code.Substring(8)));
                Reset();
                foreach (var line in text.Split('\n'))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq);
                    var e = All.Find(x => x.Definition.Key == key);
                    if (e != null)
                        try { e.SetSerializedValue(line.Substring(eq + 1)); }
                        catch { }
                }
                On.Value = true;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Reset()
        {
            foreach (var e in All)
                e.BoxedValue = e.DefaultValue;
        }

        public void ApplyPreset(string name)
        {
            Reset();
            On.Value = true;
            switch (name)
            {
                case "Film":
                    Tonemap.Value = "Filmic"; Contrast.Value = 0.12f; Saturation.Value = -0.08f; Grain.Value = 0.22f; VigAmount.Value = 0.3f;
                    LiftHue.Value = 210f; LiftAmt.Value = 0.25f; GainHue.Value = 40f; GainAmt.Value = 0.2f; Sharpen.Value = 0.15f;
                    break;
                case "Teal & Orange":
                    Tonemap.Value = "ACES"; Contrast.Value = 0.18f; Vibrance.Value = 0.2f;
                    SplitShadowHue.Value = 190f; SplitShadowAmt.Value = 0.45f; SplitHighHue.Value = 30f; SplitHighAmt.Value = 0.4f; VigAmount.Value = 0.25f;
                    break;
                case "Punchy":
                    Tonemap.Value = "ACES"; Exposure.Value = 0.15f; Contrast.Value = 0.3f; Vibrance.Value = 0.45f; Saturation.Value = 0.08f; Sharpen.Value = 0.35f; VigAmount.Value = 0.15f;
                    break;
                case "Bleach Bypass":
                    Tonemap.Value = "Filmic"; Contrast.Value = 0.4f; Saturation.Value = -0.55f; HighsLevel.Value = 1.08f; Grain.Value = 0.15f; Sharpen.Value = 0.25f;
                    break;
                case "Noir":
                    Tonemap.Value = "Filmic"; Saturation.Value = -1f; Contrast.Value = 0.45f; Grain.Value = 0.35f; GrainSize.Value = 2f; VigAmount.Value = 0.55f; VigSmooth.Value = 0.7f;
                    break;
                case "Warm Sunset":
                    Tonemap.Value = "AgX"; Temperature.Value = 0.45f; Tint.Value = 0.08f; GainHue.Value = 30f; GainAmt.Value = 0.35f; Vibrance.Value = 0.2f;
                    SplitShadowHue.Value = 280f; SplitShadowAmt.Value = 0.25f; VigAmount.Value = 0.25f; VigColor.Value = "1A0A05";
                    break;
                case "Cold Steel":
                    Tonemap.Value = "Neutral"; Temperature.Value = -0.45f; Saturation.Value = -0.25f; Contrast.Value = 0.2f; LiftHue.Value = 215f; LiftAmt.Value = 0.35f; Sharpen.Value = 0.2f;
                    break;
                case "Pastel":
                    Tonemap.Value = "AgX"; Contrast.Value = -0.25f; Saturation.Value = -0.15f; LiftMaster.Value = 0.25f; Vibrance.Value = 0.25f; SplitHighHue.Value = 330f; SplitHighAmt.Value = 0.2f;
                    break;
                case "Vivid HDR":
                    Tonemap.Value = "ACES"; Exposure.Value = 0.25f; Contrast.Value = 0.22f; Vibrance.Value = 0.6f; ShadowsLevel.Value = 1.15f; HighsLevel.Value = 0.95f; Sharpen.Value = 0.45f;
                    FakeHdr.Value = 0.45f; Clarity.Value = 0.3f;
                    break;
                case "Technicolor":
                    Tonemap.Value = "Filmic"; Technicolor.Value = 0.75f; Contrast.Value = 0.1f; Vibrance.Value = 0.15f; Grain.Value = 0.12f; VigAmount.Value = 0.2f;
                    break;
                case "Cinema Print":
                    Tonemap.Value = "None"; Dpx.Value = 0.85f; Temperature.Value = 0.08f; SplitShadowHue.Value = 195f; SplitShadowAmt.Value = 0.2f; Grain.Value = 0.18f;
                    VigAmount.Value = 0.3f; Clarity.Value = 0.1f;
                    break;
                case "Retro CRT":
                    Tonemap.Value = "Neutral"; Crt.Value = 0.7f; CrtCurve.Value = 0.6f; DistortZoom.Value = 0.96f; Aberration.Value = 0.4f; Saturation.Value = 0.1f;
                    VigAmount.Value = 0.45f; VigRound.Value = 0.2f; Grain.Value = 0.1f;
                    break;
                case "Comic":
                    Tonemap.Value = "Neutral"; Toon.Value = 0.8f; Posterize.Value = 6f; Saturation.Value = 0.35f; Contrast.Value = 0.15f; Sharpen.Value = 0.3f;
                    break;
                case "Fisheye Cam":
                    Tonemap.Value = "ACES"; Distort.Value = 0.75f; DistortZoom.Value = 1.12f; Aberration.Value = 0.35f; VigAmount.Value = 0.35f; Contrast.Value = 0.12f; Vibrance.Value = 0.3f;
                    break;
                case "Dreamy":
                    Tonemap.Value = "AgX"; Clarity.Value = -0.5f; LiftMaster.Value = 0.18f; Saturation.Value = -0.1f; SplitHighHue.Value = 320f; SplitHighAmt.Value = 0.3f;
                    Temperature.Value = 0.12f; VigAmount.Value = 0.2f; VigColor.Value = "1A0508";
                    break;
                case "Night Vision":
                    Tonemap.Value = "Neutral"; Duotone.Value = 1f; DuoDarkHue.Value = 120f; DuoLightHue.Value = 110f; Exposure.Value = 0.6f; Grain.Value = 0.45f; GrainSize.Value = 1.5f;
                    VigAmount.Value = 0.7f; VigRound.Value = 1f; Crt.Value = 0.25f; Contrast.Value = 0.2f;
                    break;
                case "Infrared":
                    Tonemap.Value = "Filmic"; MixRR.Value = 0f; MixRG.Value = 1f; MixRB.Value = 0f; MixGR.Value = 1f; MixGG.Value = 0f; MixBB.Value = 1f;
                    Hue.Value = 180f; Saturation.Value = 0.1f; Contrast.Value = 0.15f;
                    break;
                default: // Neutral: a clean, true-to-the-game picture with a soft tonemap and no banding.
                    Tonemap.Value = "Neutral";
                    break;
            }
        }
    }
}
