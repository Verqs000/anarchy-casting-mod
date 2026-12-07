using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DevicularCaster
{
    /// <summary>
    /// Every knob of the shader engine. Plain fields so it saves with JsonUtility (presets, configs).
    /// Each effect has an on switch; an effect that's off is not rendered at all, so it costs nothing.
    /// </summary>
    [Serializable]
    internal sealed class ShaderSettings
    {
        public string name = "Custom";
        /// <summary>How much of the look is blended in, 0 to 1.</summary>
        public float master = 1f;

        // Tone mapping
        public bool tonemap = true;
        public int tonemapMode = 1; // 0 Neutral, 1 ACES

        // Color grading
        public bool color = true;
        public float exposure;
        public float contrast;
        public float saturation;
        public float hueShift;
        public Color filter = Color.white;

        public bool whiteBalance;
        public float temperature;
        public float tint;

        public bool splitTone;
        public Color splitShadows = new Color(0.5f, 0.5f, 0.5f, 1f);
        public Color splitHighlights = new Color(0.5f, 0.5f, 0.5f, 1f);
        public float splitBalance;

        public bool lgg;
        public float lift;
        public float gamma;
        public float gain;

        // Bloom
        public bool bloom;
        public float bloomIntensity = 0.6f;
        public float bloomThreshold = 0.95f;
        public float bloomScatter = 0.65f;
        public Color bloomTint = Color.white;
        public bool bloomHighQuality;

        // Lens
        public bool vignette;
        public float vignetteIntensity = 0.3f;
        public float vignetteSmoothness = 0.45f;
        public Color vignetteColor = Color.black;
        public bool vignetteRounded;

        public bool chromatic;
        public float chromaticIntensity = 0.12f;

        public bool grain;
        public int grainType; // FilmGrainLookup index
        public float grainIntensity = 0.25f;
        public float grainResponse = 0.8f;

        public bool lens;
        public float lensIntensity = -0.12f;
        public float lensScale = 1f;

        public bool panini;
        public float paniniDistance = 0.35f;
        public bool paniniCrop = true;

        // Depth of field
        public bool dof;
        public int dofMode; // 0 Gaussian (fast), 1 Bokeh (cinematic)
        public bool dofAutoFocus = true;
        public float dofFocus = 3f;
        public float dofFalloff = 2.5f;
        public float dofBlurEnd = 18f;
        public float dofMaxRadius = 1.1f;
        public float dofAperture = 4f;
        public float dofFocalLength = 60f;

        // Motion
        public bool motionBlur;
        public float motionIntensity = 0.25f;
        public int motionQuality = 1;

        // Stream camera
        public int antiAliasing = 2; // 0 Off, 1 FXAA, 2 SMAA
        public int smaaQuality = 2; // 0 Low, 1 Medium, 2 High
        public bool dithering = true;
        public bool shadows = true;
        /// <summary>Draw distance in meters; 0 keeps the game's own.</summary>
        public float farClip;

        public ShaderSettings Clone() => JsonUtility.FromJson<ShaderSettings>(JsonUtility.ToJson(this));
    }

    /// <summary>The built-in looks. Each one starts from the clean defaults and changes only what makes it.</summary>
    internal static class ShaderPresets
    {
        public static readonly string[] Names =
        {
            "Off", "Natural", "Tournament", "Cinematic", "Vibrant", "Sunset", "Arctic", "Noir", "Dreamy", "Retro", "Neon", "Performance"
        };

        public static readonly string[] Blurbs =
        {
            "No post-processing at all: the game's own picture.",
            "A gentle filmic tone curve with a touch of contrast. Looks like the game, only better.",
            "Clean and crisp for competitive casts: punchy colors, sharp edges, nothing that hides the action.",
            "Film look: ACES, soft bloom, a vignette and background blur behind the player you follow.",
            "Bright, saturated and glowing. Great for highlight reels.",
            "Golden hour: warm whites, orange highlights and a soft glow.",
            "Cold and clean: blue shadows, crisp whites, a frosty feel.",
            "Black and white with heavy contrast and grain.",
            "Soft, bright and hazy, with a big bloom and pastel colors.",
            "VHS energy: grain, color fringes, lens curve and faded colors.",
            "Night-club neon: deep contrast, strong bloom and shifted hues.",
            "Turns off every effect and the anti-aliasing, for the fastest frames.",
        };

        public static ShaderSettings Make(string name)
        {
            var s = new ShaderSettings { name = name };
            switch (name)
            {
                case "Off":
                    s.tonemap = false;
                    s.color = false;
                    s.master = 0f;
                    break;
                case "Natural":
                    s.tonemapMode = 0;
                    s.contrast = 8f;
                    s.saturation = 6f;
                    break;
                case "Tournament":
                    s.tonemapMode = 0;
                    s.contrast = 14f;
                    s.saturation = 18f;
                    s.exposure = 0.1f;
                    s.vignette = true;
                    s.vignetteIntensity = 0.14f;
                    break;
                case "Cinematic":
                    s.contrast = 12f;
                    s.saturation = -4f;
                    s.exposure = 0.15f;
                    s.bloom = true;
                    s.bloomIntensity = 0.5f;
                    s.bloomThreshold = 1f;
                    s.vignette = true;
                    s.vignetteIntensity = 0.32f;
                    s.dof = true;
                    s.splitTone = true;
                    s.splitShadows = new Color(0.42f, 0.5f, 0.58f, 1f);
                    s.splitHighlights = new Color(0.6f, 0.53f, 0.44f, 1f);
                    s.splitBalance = -10f;
                    break;
                case "Vibrant":
                    s.tonemapMode = 0;
                    s.contrast = 18f;
                    s.saturation = 38f;
                    s.exposure = 0.2f;
                    s.bloom = true;
                    s.bloomIntensity = 0.8f;
                    s.bloomThreshold = 0.9f;
                    break;
                case "Sunset":
                    s.exposure = 0.25f;
                    s.contrast = 10f;
                    s.saturation = 12f;
                    s.whiteBalance = true;
                    s.temperature = 32f;
                    s.tint = 6f;
                    s.bloom = true;
                    s.bloomIntensity = 0.9f;
                    s.bloomTint = new Color(1f, 0.82f, 0.62f, 1f);
                    s.vignette = true;
                    s.vignetteIntensity = 0.28f;
                    s.vignetteColor = new Color(0.18f, 0.06f, 0.02f, 1f);
                    break;
                case "Arctic":
                    s.tonemapMode = 0;
                    s.contrast = 14f;
                    s.saturation = -8f;
                    s.exposure = 0.15f;
                    s.whiteBalance = true;
                    s.temperature = -30f;
                    s.splitTone = true;
                    s.splitShadows = new Color(0.36f, 0.48f, 0.64f, 1f);
                    s.splitHighlights = new Color(0.5f, 0.52f, 0.55f, 1f);
                    s.bloom = true;
                    s.bloomIntensity = 0.35f;
                    break;
                case "Noir":
                    s.contrast = 42f;
                    s.saturation = -100f;
                    s.vignette = true;
                    s.vignetteIntensity = 0.45f;
                    s.vignetteSmoothness = 0.5f;
                    s.grain = true;
                    s.grainType = 2;
                    s.grainIntensity = 0.45f;
                    break;
                case "Dreamy":
                    s.exposure = 0.35f;
                    s.contrast = -12f;
                    s.saturation = -6f;
                    s.bloom = true;
                    s.bloomIntensity = 2.2f;
                    s.bloomThreshold = 0.7f;
                    s.bloomScatter = 0.85f;
                    s.bloomTint = new Color(1f, 0.9f, 0.97f, 1f);
                    s.vignette = true;
                    s.vignetteIntensity = 0.2f;
                    s.vignetteColor = new Color(0.32f, 0.22f, 0.35f, 1f);
                    break;
                case "Retro":
                    s.tonemapMode = 0;
                    s.contrast = -6f;
                    s.saturation = -22f;
                    s.chromatic = true;
                    s.chromaticIntensity = 0.45f;
                    s.grain = true;
                    s.grainType = 6;
                    s.grainIntensity = 0.55f;
                    s.lens = true;
                    s.lensIntensity = -0.22f;
                    s.lensScale = 1.04f;
                    s.vignette = true;
                    s.vignetteIntensity = 0.38f;
                    s.vignetteRounded = true;
                    s.splitTone = true;
                    s.splitShadows = new Color(0.4f, 0.5f, 0.55f, 1f);
                    s.splitHighlights = new Color(0.62f, 0.55f, 0.42f, 1f);
                    break;
                case "Neon":
                    s.contrast = 30f;
                    s.saturation = 45f;
                    s.hueShift = -12f;
                    s.exposure = -0.1f;
                    s.bloom = true;
                    s.bloomIntensity = 2.6f;
                    s.bloomThreshold = 0.75f;
                    s.bloomScatter = 0.75f;
                    s.bloomTint = new Color(0.85f, 0.7f, 1f, 1f);
                    s.chromatic = true;
                    s.chromaticIntensity = 0.18f;
                    s.vignette = true;
                    s.vignetteIntensity = 0.36f;
                    s.vignetteColor = new Color(0.08f, 0f, 0.15f, 1f);
                    break;
                case "Performance":
                    s.tonemap = false;
                    s.color = false;
                    s.antiAliasing = 0;
                    s.dithering = false;
                    s.master = 0f;
                    break;
            }
            return s;
        }
    }

    /// <summary>
    /// The shader engine: Unity's own URP post-processing stack (the game is built on URP), driven from one private
    /// global Volume. It only ever applies to the stream camera: just before each camera renders, the volume's weight
    /// is set to the blend for the caster camera and to 0 for every other one (the headset, the minimap, mirrors), so
    /// the person in VR and everyone else in the lobby see the game exactly as normal and pay nothing for it.
    ///
    /// Effects that are off are switched off in the profile, and URP skips their passes entirely. With the whole
    /// engine off, the camera is put back exactly as the game had it.
    /// </summary>
    internal sealed class ShaderEngine
    {
        public static ShaderEngine Current;

        public ShaderSettings S = ShaderPresets.Make("Natural");
        public bool Enabled = true;
        /// <summary>Held compare (F5 held / A-B button): renders the raw game picture while true.</summary>
        public bool Bypass;
        public string Status = "";
        public string PresetStatus = "";

        private GameObject host;
        private Volume volume;
        private VolumeProfile profile;
        private Tonemapping tonemapping;
        private ColorAdjustments colorAdjust;
        private WhiteBalance whiteBalance;
        private SplitToning splitToning;
        private LiftGammaGain liftGammaGain;
        private Bloom bloom;
        private Vignette vignette;
        private ChromaticAberration chromatic;
        private FilmGrain grain;
        private LensDistortion lensDistortion;
        private PaniniProjection panini;
        private DepthOfField dof;
        private MotionBlur motionBlur;

        private Camera bound;
        private UniversalAdditionalCameraData data;
        private bool saved;
        private bool origPost, origDither, origShadows, origStopNaN;
        private AntialiasingMode origAA;
        private AntialiasingQuality origAAQuality;
        private LayerMask origVolumeMask;
        private float origFar;
        private bool hooked;
        private bool dirty = true;
        private float focusNow = 3f;
        private bool? postShaders;

        public static readonly string[] AAModes = { "Off", "FXAA", "SMAA" };
        public static readonly string[] Quality = { "Low", "Medium", "High" };
        public static readonly string[] DofModes = { "Gaussian", "Bokeh" };
        public static readonly string[] ToneModes = { "Neutral", "ACES" };
        public static readonly string[] GrainTypes = Enum.GetNames(typeof(FilmGrainLookup)).Where(n => n != "Custom").ToArray();

        public static string Folder => Path.Combine(Paths.BepInExRootPath, "Devicular", "shaders");

        public void Dirty() => dirty = true;

        /// <summary>The blend the stream camera gets right now.</summary>
        private float Weight => Enabled && !Bypass ? Mathf.Clamp01(S.master) : 0f;

        public bool PostShadersFound
        {
            get
            {
                if (postShaders == null)
                {
                    try { postShaders = Shader.Find("Hidden/Universal Render Pipeline/UberPost") != null; }
                    catch { postShaders = false; }
                }
                return postShaders.Value;
            }
        }

        public bool IsUrp => GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset;

        private void Build()
        {
            if (volume != null) return;
            host = new GameObject("DevicularShaderEngine") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(host);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            tonemapping = profile.Add<Tonemapping>(true);
            colorAdjust = profile.Add<ColorAdjustments>(true);
            whiteBalance = profile.Add<WhiteBalance>(true);
            splitToning = profile.Add<SplitToning>(true);
            liftGammaGain = profile.Add<LiftGammaGain>(true);
            bloom = profile.Add<Bloom>(true);
            vignette = profile.Add<Vignette>(true);
            chromatic = profile.Add<ChromaticAberration>(true);
            grain = profile.Add<FilmGrain>(true);
            lensDistortion = profile.Add<LensDistortion>(true);
            panini = profile.Add<PaniniProjection>(true);
            dof = profile.Add<DepthOfField>(true);
            motionBlur = profile.Add<MotionBlur>(true);
            volume = host.AddComponent<Volume>();
            volume.isGlobal = true;
            // Above anything the game's own scenes put down, so the look is the same on every map.
            volume.priority = 1000f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            if (!hooked)
            {
                RenderPipelineManager.beginCameraRendering += OnBegin;
                RenderPipelineManager.endCameraRendering += OnEnd;
                hooked = true;
            }
            dirty = true;
        }

        private void OnBegin(ScriptableRenderContext ctx, Camera camera)
        {
            if (volume == null) return;
            // The stream camera gets the look; every other camera gets nothing.
            volume.weight = camera != null && camera == bound ? Weight : 0f;
        }

        private void OnEnd(ScriptableRenderContext ctx, Camera camera)
        {
            if (volume != null) volume.weight = 0f;
        }

        /// <summary>Main thread, once a frame (LateUpdate, after the caster camera has moved).</summary>
        public void Tick(CasterCamera caster)
        {
            Current = this;
            try
            {
                var cam = caster != null && caster.Ready ? caster.Cam : null;
                bool want = Enabled && cam != null && IsUrp && PostShadersFound;
                if (!want)
                {
                    Unbind();
                    if (!IsUrp) Status = "This game build isn't on URP, so the native engine can't run.";
                    else if (!PostShadersFound) Status = "This game build strips URP's post-processing shaders. Install the Anarchy shader pack (casterpro.shaders) to turn native URP on. " + ShaderPack.Status;
                    else if (cam == null) Status = "Waiting for the stream camera...";
                    return;
                }
                Build();
                if (cam != bound) Bind(cam);
                if (dirty) Apply();
                if (S.dof) Focus(caster);
                Status = "";
            }
            catch (Exception e)
            {
                Status = "Shader engine error: " + e.Message;
                Plugin.Log?.LogWarning("Shader engine: " + e);
                Enabled = false;
                Unbind();
            }
        }

        private void Bind(Camera cam)
        {
            Unbind();
            bound = cam;
            data = cam.GetUniversalAdditionalCameraData();
            if (data == null) return;
            origPost = data.renderPostProcessing;
            origAA = data.antialiasing;
            origAAQuality = data.antialiasingQuality;
            origDither = data.dithering;
            origShadows = data.renderShadows;
            origStopNaN = data.stopNaN;
            origVolumeMask = data.volumeLayerMask;
            origFar = cam.farClipPlane;
            saved = true;
            dirty = true;
        }

        private void Unbind()
        {
            if (saved && bound != null && data != null)
            {
                try
                {
                    data.renderPostProcessing = origPost;
                    data.antialiasing = origAA;
                    data.antialiasingQuality = origAAQuality;
                    data.dithering = origDither;
                    data.renderShadows = origShadows;
                    data.stopNaN = origStopNaN;
                    data.volumeLayerMask = origVolumeMask;
                    bound.farClipPlane = origFar;
                }
                catch { }
            }
            saved = false;
            bound = null;
            data = null;
            if (volume != null) volume.weight = 0f;
        }

        private static void Set<T>(VolumeParameter<T> p, T v) => p.Override(v);

        /// <summary>Pushes the settings into the profile and the stream camera. Only runs when something changed.</summary>
        private void Apply()
        {
            dirty = false;
            var s = S;
            if (data != null)
            {
                bool anyEffect = s.master > 0.001f;
                // Post-processing on the camera only while it's needed: SMAA/FXAA and dithering are URP post passes too.
                data.renderPostProcessing = anyEffect || s.antiAliasing > 0 || s.dithering;
                data.antialiasing = s.antiAliasing == 1 ? AntialiasingMode.FastApproximateAntialiasing
                    : s.antiAliasing == 2 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                    : AntialiasingMode.None;
                data.antialiasingQuality = (AntialiasingQuality)Mathf.Clamp(s.smaaQuality, 0, 2);
                data.dithering = s.dithering;
                data.renderShadows = s.shadows && origShadows;
                // Bloom on very bright pixels can spread NaNs into black squares; this stops that.
                data.stopNaN = s.bloom || origStopNaN;
                data.volumeLayerMask = origVolumeMask | (1 << host.layer);
                if (bound != null) bound.farClipPlane = s.farClip > 1f ? s.farClip : origFar;
            }

            tonemapping.active = s.tonemap;
            Set(tonemapping.mode, s.tonemapMode == 1 ? TonemappingMode.ACES : TonemappingMode.Neutral);

            colorAdjust.active = s.color;
            Set(colorAdjust.postExposure, s.exposure);
            Set(colorAdjust.contrast, s.contrast);
            Set(colorAdjust.saturation, s.saturation);
            Set(colorAdjust.hueShift, s.hueShift);
            Set(colorAdjust.colorFilter, s.filter);

            whiteBalance.active = s.whiteBalance;
            Set(whiteBalance.temperature, s.temperature);
            Set(whiteBalance.tint, s.tint);

            splitToning.active = s.splitTone;
            Set(splitToning.shadows, s.splitShadows);
            Set(splitToning.highlights, s.splitHighlights);
            Set(splitToning.balance, s.splitBalance);

            liftGammaGain.active = s.lgg;
            Set(liftGammaGain.lift, new Vector4(1f, 1f, 1f, s.lift));
            Set(liftGammaGain.gamma, new Vector4(1f, 1f, 1f, s.gamma));
            Set(liftGammaGain.gain, new Vector4(1f, 1f, 1f, s.gain));

            bloom.active = s.bloom;
            Set(bloom.intensity, s.bloom ? s.bloomIntensity : 0f);
            Set(bloom.threshold, s.bloomThreshold);
            Set(bloom.scatter, s.bloomScatter);
            Set(bloom.tint, s.bloomTint);
            Set(bloom.highQualityFiltering, s.bloomHighQuality);

            vignette.active = s.vignette;
            Set(vignette.intensity, s.vignette ? s.vignetteIntensity : 0f);
            Set(vignette.smoothness, s.vignetteSmoothness);
            Set(vignette.color, s.vignetteColor);
            Set(vignette.rounded, s.vignetteRounded);

            chromatic.active = s.chromatic;
            Set(chromatic.intensity, s.chromatic ? s.chromaticIntensity : 0f);

            grain.active = s.grain;
            FilmGrainLookup lookup;
            if (!Enum.TryParse(GrainTypes[Mathf.Clamp(s.grainType, 0, GrainTypes.Length - 1)], out lookup)) lookup = FilmGrainLookup.Thin1;
            Set(grain.type, lookup);
            Set(grain.intensity, s.grain ? s.grainIntensity : 0f);
            Set(grain.response, s.grainResponse);

            lensDistortion.active = s.lens;
            Set(lensDistortion.intensity, s.lens ? s.lensIntensity : 0f);
            Set(lensDistortion.scale, s.lensScale);

            panini.active = s.panini;
            Set(panini.distance, s.panini ? s.paniniDistance : 0f);
            Set(panini.cropToFit, s.paniniCrop ? 1f : 0f);

            dof.active = s.dof;
            Set(dof.mode, s.dof ? (s.dofMode == 1 ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Gaussian) : DepthOfFieldMode.Off);
            Set(dof.gaussianMaxRadius, s.dofMaxRadius);
            Set(dof.highQualitySampling, s.dofMode == 0);
            Set(dof.aperture, s.dofAperture);
            Set(dof.focalLength, s.dofFocalLength);
            ApplyFocus(s.dofAutoFocus ? focusNow : s.dofFocus);

            motionBlur.active = s.motionBlur;
            Set(motionBlur.mode, MotionBlurMode.CameraOnly);
            Set(motionBlur.intensity, s.motionBlur ? s.motionIntensity : 0f);
            Set(motionBlur.quality, (MotionBlurQuality)Mathf.Clamp(s.motionQuality, 0, 2));
        }

        /// <summary>Auto focus: keeps the player you follow sharp and blurs what's behind them.</summary>
        private void Focus(CasterCamera caster)
        {
            float goal = S.dofFocus;
            if (S.dofAutoFocus)
            {
                var t = caster.TargetPlayer;
                if (t != null && t.Head != null && caster.Cam != null && (caster.Mode == CamMode.Follow || caster.Mode == CamMode.Orbit))
                    goal = Vector3.Distance(caster.Cam.transform.position, t.Head.position);
                else goal = Mathf.Max(2f, S.dofFocus);
            }
            focusNow = Mathf.Lerp(focusNow, goal, 1f - Mathf.Exp(-10f * Mathf.Min(Time.unscaledDeltaTime, 0.1f)));
            ApplyFocus(focusNow);
        }

        private void ApplyFocus(float d)
        {
            d = Mathf.Max(0.1f, d);
            Set(dof.focusDistance, d);
            Set(dof.gaussianStart, d + Mathf.Max(0f, S.dofFalloff));
            Set(dof.gaussianEnd, Mathf.Max(d + S.dofFalloff + 0.5f, d + S.dofBlurEnd));
        }

        public float FocusDistance => focusNow;

        public void Load(ShaderSettings s)
        {
            if (s == null) return;
            S = s.Clone();
            dirty = true;
        }

        public void LoadPreset(string name)
        {
            Load(ShaderPresets.Make(name));
            if (name != "Off" && name != "Performance") Enabled = true;
            PresetStatus = "Look: " + name;
        }

        public void CyclePreset(int dir)
        {
            var all = ShaderPresets.Names.Concat(CustomPresets).ToList();
            int i = all.IndexOf(S.name);
            i = ((i < 0 ? 0 : i) + dir + all.Count) % all.Count;
            string n = all[i];
            if (ShaderPresets.Names.Contains(n)) LoadPreset(n);
            else LoadCustom(n);
            Toasts.Show("Shaders", n, Dev.Info);
        }

        // ---- Custom presets (BepInEx\Devicular\shaders\*.json) ----

        private readonly List<string> custom = new List<string>();
        private float nextScan;

        public IReadOnlyList<string> CustomPresets
        {
            get
            {
                if (Time.unscaledTime >= nextScan) Scan();
                return custom;
            }
        }

        private void Scan()
        {
            nextScan = Time.unscaledTime + 2f;
            custom.Clear();
            try
            {
                if (!Directory.Exists(Folder)) return;
                foreach (var f in new DirectoryInfo(Folder).GetFiles("*.json").OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                    custom.Add(Path.GetFileNameWithoutExtension(f.Name));
            }
            catch { }
        }

        public void SaveCustom(string name)
        {
            name = CasterConfigs.Clean(name).Trim();
            if (name.Length == 0)
            {
                PresetStatus = "Type a name for the look first.";
                return;
            }
            if (ShaderPresets.Names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
            {
                PresetStatus = "That's a built-in look's name; pick another.";
                return;
            }
            try
            {
                Directory.CreateDirectory(Folder);
                S.name = name;
                File.WriteAllText(Path.Combine(Folder, name + ".json"), JsonUtility.ToJson(S, true));
                PresetStatus = $"Saved the look \"{name}\".";
                Toasts.Show("Look saved", name, Dev.Good);
            }
            catch (Exception e)
            {
                PresetStatus = "Couldn't save: " + e.Message;
            }
            Scan();
        }

        public void LoadCustom(string name)
        {
            try
            {
                var s = ShaderPresets.Make("Natural");
                JsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(Folder, name + ".json")), s);
                s.name = name;
                Load(s);
                Enabled = true;
                PresetStatus = "Look: " + name;
            }
            catch (Exception e)
            {
                PresetStatus = $"Couldn't load \"{name}\": {e.Message}";
            }
        }

        public void DeleteCustom(string name)
        {
            try
            {
                File.Delete(Path.Combine(Folder, name + ".json"));
                PresetStatus = $"Deleted \"{name}\".";
            }
            catch (Exception e)
            {
                PresetStatus = "Couldn't delete: " + e.Message;
            }
            Scan();
        }

        public void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                Application.OpenURL("file:///" + Folder.Replace('\\', '/'));
            }
            catch { }
        }

        /// <summary>A random but tasteful look, for when you want ideas.</summary>
        public void Randomize()
        {
            var r = new System.Random();
            float F(float a, float b) => (float)(a + r.NextDouble() * (b - a));
            var s = ShaderPresets.Make("Natural");
            s.name = "Custom";
            s.tonemapMode = r.Next(2);
            s.exposure = F(-0.2f, 0.4f);
            s.contrast = F(-10f, 35f);
            s.saturation = F(-30f, 40f);
            s.whiteBalance = r.NextDouble() < 0.6;
            s.temperature = F(-35f, 35f);
            s.tint = F(-12f, 12f);
            s.bloom = r.NextDouble() < 0.7;
            s.bloomIntensity = F(0.3f, 2f);
            s.bloomThreshold = F(0.75f, 1.1f);
            s.vignette = r.NextDouble() < 0.7;
            s.vignetteIntensity = F(0.15f, 0.4f);
            s.splitTone = r.NextDouble() < 0.5;
            s.splitShadows = Color.HSVToRGB((float)r.NextDouble(), 0.25f, 0.55f);
            s.splitHighlights = Color.HSVToRGB((float)r.NextDouble(), 0.25f, 0.6f);
            s.chromatic = r.NextDouble() < 0.25;
            s.grain = r.NextDouble() < 0.3;
            Load(s);
            Enabled = true;
            PresetStatus = "A random look. Save it if you like it.";
        }

        public void Shutdown()
        {
            Unbind();
            if (hooked)
            {
                RenderPipelineManager.beginCameraRendering -= OnBegin;
                RenderPipelineManager.endCameraRendering -= OnEnd;
                hooked = false;
            }
            if (host != null) UnityEngine.Object.Destroy(host);
            if (profile != null) UnityEngine.Object.Destroy(profile);
            host = null;
            volume = null;
            profile = null;
        }
    }
}
