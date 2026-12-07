using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>The menu's Look tab: the shader engine (Shaders, Effects) and the Broadcast overlays.</summary>
    internal static class ShaderMenu
    {
        /// <summary>The next name in the list after this one (then none, then the first again).</summary>
        private static string Next(List<string> list, string cur)
        {
            if (list.Count == 0) return "";
            int i = list.IndexOf(cur);
            return i < 0 ? list[0] : i + 1 < list.Count ? list[i + 1] : "";
        }

        private static string saveName = "";

        public static void AddTips()
        {
            var t = Ui.Tips;
            t["Engine"] = "The shader engine: Unity's own URP post-processing, only on the stream camera. Your headset view and everyone else see the game as normal. F5 toggles it, hold Shift+F5 to compare.";
            t["Engine/Shaders on  [F5]"] = "Turns the whole engine on or off. Off puts the stream camera back exactly as the game had it.";
            t["Engine/Blend"] = "How much of the look is mixed in. 0 is the raw game, 100 the full look.";
            t["Engine/Hold to compare"] = "Hold Shift+F5 to see the raw game picture, let go to see the look again.";
            t["Looks"] = "Ready-made looks, and your own saved ones. F7 and Shift+F7 step through all of them.";
            t["Looks/Randomize"] = "Makes a random (but sensible) look. Save it if you like it.";
            t["Looks/Save look"] = "Saves every shader setting as a look with this name.";
            t["Looks/Open folder"] = "Opens the folder your looks are saved in (BepInEx\\Devicular\\shaders). Share the .json files with other casters.";
            t["caster-look-name"] = "The name to save this look under.";
            t["Looks/*"] = "Loads this look. Right click deletes it.";
            t["Tone & Color"] = "Tone mapping and the main color controls.";
            t["Tone & Color/Exposure"] = "Brightens or darkens the whole picture, in stops x100.";
            t["Tone & Color/Contrast"] = "Pushes darks and brights apart.";
            t["Tone & Color/Saturation"] = "How strong the colors are. -100 is black and white.";
            t["Tone & Color/Hue shift"] = "Rotates every color around the color wheel.";
            t["White Balance"] = "Warms or cools the picture, and tints it green or magenta.";
            t["Split Toning"] = "Tints the shadows and the highlights with two different colors, like film.";
            t["Lift Gamma Gain"] = "Brightens or darkens the shadows (lift), the midtones (gamma) and the highlights (gain) on their own.";
            t["Stream Camera"] = "Anti-aliasing, dithering, shadows and draw distance for the stream camera only.";
            t["Stream Camera/Anti-aliasing"] = "Smooths jagged edges. SMAA is the sharpest, FXAA the cheapest.";
            t["Stream Camera/Dithering"] = "A tiny noise that removes color banding in the sky and fog. Nearly free.";
            t["Stream Camera/Shadows"] = "Off skips shadow rendering on the stream camera for more FPS.";
            t["Stream Camera/Draw distance (m)"] = "How far the stream camera draws. 0 keeps the game's own; lower is faster.";
            t["Bloom"] = "A glow around bright things: the sky, lava, lights.";
            t["Vignette"] = "Darkens the edges of the picture to pull the eye to the middle.";
            t["Depth of Field"] = "Blurs what's behind the player you follow. Auto focus keeps them sharp as they move.";
            t["Depth of Field/Auto focus"] = "Focuses on the player you follow (Spectator and Orbit). Off: a fixed focus distance.";
            t["Depth of Field/Mode"] = "Gaussian: soft and fast. Bokeh: real lens blur with round highlights, costs more.";
            t["Chromatic Aberration"] = "Color fringes toward the edges, like a cheap lens.";
            t["Film Grain"] = "Moving film grain.";
            t["Lens Distortion"] = "Bends the picture like a wide or fisheye lens.";
            t["Panini Projection"] = "Straightens the stretched edges you get at a very wide field of view. Great above 110.";
            t["Motion Blur"] = "Blurs the picture as the camera moves fast.";
            t["Letterbox"] = "Black cinematic bars at the top and bottom. F8 slides them in and out.";
            t["Target Card"] = "A lower-third card for the player you're spectating: name, team, number, speed and whether they're tagged.";
            t["Tag Feed"] = "A feed in the corner of who tagged who, like a kill feed.";
            t["Transitions"] = "What the screen does when the camera moves on to another player.";
            t["LIVE Bug"] = "A pulsing LIVE badge with your event's name in the top-left corner.";
            t["caster-event-name"] = "Your event or channel name, shown next to LIVE.";
        }

        private static void Do(ShaderEngine e, Action a)
        {
            a();
            e.Dirty();
        }

        private static void ColorEdit(ShaderEngine e, string label, Color c, Action<Color> set)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            Ui.Section(label);
            Ui.Slider(label + " hue", h * 360f, 0f, 360f, x => Do(e, () => set(Color.HSVToRGB(x / 360f, s, v))));
            Ui.Slider(label + " strength", s * 100f, 0f, 100f, x => Do(e, () => set(Color.HSVToRGB(h, x / 100f, v))));
            Ui.Slider(label + " brightness", v * 100f, 0f, 100f, x => Do(e, () => set(Color.HSVToRGB(h, s, x / 100f))));
        }

        private static Module Effect(ShaderEngine e, string name, string keywords, Func<bool> on, Action<bool> set, Action draw) => new Module
        {
            Name = name,
            Keywords = "shader effect post " + keywords,
            IsOn = () => e.Enabled && on(),
            OnClick = () =>
            {
                bool v = !on();
                Do(e, () => set(v));
                if (v) e.Enabled = true;
            },
            DrawSettings = () =>
            {
                Ui.Check(name + " on", on(), v => Do(e, () => set(v)));
                if (on()) draw();
            }
        };

        public static Column ShadersColumn(CasterController c)
        {
            var e = c.Shaders;
            var col = new Column { Title = "Native URP", Tab = "Look" };
            col.Modules.Add(new Module
            {
                Name = "Engine",
                Keywords = "shader engine post processing on off blend compare urp",
                IsOn = () => e.Enabled,
                OnClick = () => e.Enabled = !e.Enabled,
                Badge = () => e.Enabled ? (e.Bypass ? "RAW" : e.S.name.ToUpperInvariant()) : "OFF",
                BadgeColor = () => e.Enabled ? Dev.Info : Dev.Bad,
                DrawSettings = () =>
                {
                    Ui.Check("Shaders on  [F5]", e.Enabled, v => e.Enabled = v);
                    Ui.Slider("Blend", e.S.master, 0f, 1f, v => Do(e, () => e.S.master = v), 100f, "%");
                    Ui.Button(e.Bypass ? "Showing the raw game..." : "Hold to compare", () => { }, tip: "Hold Shift+F5 to compare with the raw game.");
                    if (!string.IsNullOrEmpty(e.Status)) Ui.Info(e.Status);
                    else Ui.Info(e.S.dof ? $"Running on the stream camera. Focus {e.FocusDistance:0.0} m." : "Running on the stream camera only.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Looks",
                Keywords = "preset look style cinematic vibrant noir retro neon sunset arctic dreamy tournament save load",
                Badge = () => e.Enabled ? e.S.name.ToUpperInvariant() : "",
                BadgeColor = () => Dev.Info,
                DrawSettings = () =>
                {
                    int sel = Array.IndexOf(ShaderPresets.Names, e.S.name);
                    Ui.Options("Built-in", sel, ShaderPresets.Names, i => e.LoadPreset(ShaderPresets.Names[i]));
                    if (sel >= 0) Ui.Info(ShaderPresets.Blurbs[sel]);
                    Ui.Button("Randomize", e.Randomize);
                    Ui.Section("My looks");
                    saveName = CasterConfigs.Clean(Ui.Field("caster-look-name", saveName, CasterConfigs.MaxName));
                    Ui.ButtonRow(("Save look", () => e.SaveCustom(saveName)), ("Open folder", e.OpenFolder));
                    foreach (var n in e.CustomPresets.Take(10).ToList())
                    {
                        string name = n;
                        Ui.Button((name == e.S.name ? "✓  " : "") + name, () => e.LoadCustom(name), rightClick: () => e.DeleteCustom(name),
                            tip: "Loads this look. Right click deletes it.");
                    }
                    if (!string.IsNullOrEmpty(e.PresetStatus)) Ui.Info(e.PresetStatus);
                }
            });
            var s0 = e;
            col.Modules.Add(Effect(e, "Tone & Color", "color grading tonemap aces exposure contrast saturation hue",
                () => s0.S.color || s0.S.tonemap, v => { s0.S.color = v; s0.S.tonemap = v; }, () =>
                {
                    var s = e.S;
                    Ui.Options("Tone mapping", s.tonemapMode, ShaderEngine.ToneModes, i => Do(e, () => s.tonemapMode = i));
                    Ui.Slider("Exposure", s.exposure, -2f, 2f, v => Do(e, () => s.exposure = v), 100f);
                    Ui.Slider("Contrast", s.contrast, -100f, 100f, v => Do(e, () => s.contrast = v));
                    Ui.Slider("Saturation", s.saturation, -100f, 100f, v => Do(e, () => s.saturation = v));
                    Ui.Slider("Hue shift", s.hueShift, -180f, 180f, v => Do(e, () => s.hueShift = v));
                    ColorEdit(e, "Color filter", s.filter, x => s.filter = x);
                }));
            col.Modules.Add(Effect(e, "White Balance", "temperature warm cold tint", () => e.S.whiteBalance, v => e.S.whiteBalance = v, () =>
            {
                var s = e.S;
                Ui.Slider("Temperature", s.temperature, -100f, 100f, v => Do(e, () => s.temperature = v));
                Ui.Slider("Tint", s.tint, -100f, 100f, v => Do(e, () => s.tint = v));
            }));
            col.Modules.Add(Effect(e, "Split Toning", "shadows highlights film tint", () => e.S.splitTone, v => e.S.splitTone = v, () =>
            {
                var s = e.S;
                ColorEdit(e, "Shadows", s.splitShadows, x => s.splitShadows = x);
                ColorEdit(e, "Highlights", s.splitHighlights, x => s.splitHighlights = x);
                Ui.Slider("Balance", s.splitBalance, -100f, 100f, v => Do(e, () => s.splitBalance = v));
            }));
            col.Modules.Add(Effect(e, "Lift Gamma Gain", "lift gamma gain shadows midtones highlights", () => e.S.lgg, v => e.S.lgg = v, () =>
            {
                var s = e.S;
                Ui.Slider("Lift", s.lift, -1f, 1f, v => Do(e, () => s.lift = v), 100f);
                Ui.Slider("Gamma", s.gamma, -1f, 1f, v => Do(e, () => s.gamma = v), 100f);
                Ui.Slider("Gain", s.gain, -1f, 1f, v => Do(e, () => s.gain = v), 100f);
            }));
            col.Modules.Add(new Module
            {
                Name = "Stream Camera",
                Keywords = "anti aliasing smaa fxaa dithering shadows draw distance performance fps",
                DrawSettings = () =>
                {
                    var s = e.S;
                    Ui.Options("Anti-aliasing", s.antiAliasing, ShaderEngine.AAModes, i => Do(e, () => s.antiAliasing = i));
                    if (s.antiAliasing == 2) Ui.Options("SMAA quality", s.smaaQuality, ShaderEngine.Quality, i => Do(e, () => s.smaaQuality = i));
                    Ui.Check("Dithering", s.dithering, v => Do(e, () => s.dithering = v));
                    Ui.Check("Shadows", s.shadows, v => Do(e, () => s.shadows = v));
                    Ui.Slider("Draw distance (m)", s.farClip, 0f, 1000f, v => Do(e, () => s.farClip = v < 20f ? 0f : Mathf.Round(v / 10f) * 10f));
                }
            });
            return col;
        }

        public static Column EffectsColumn(CasterController c)
        {
            var e = c.Shaders;
            var col = new Column { Title = "Effects", Tab = "Look" };
            col.Modules.Add(Effect(e, "Bloom", "glow light", () => e.S.bloom, v => e.S.bloom = v, () =>
            {
                var s = e.S;
                Ui.Slider("Intensity", s.bloomIntensity, 0f, 5f, v => Do(e, () => s.bloomIntensity = v), 100f);
                Ui.Slider("Threshold", s.bloomThreshold, 0.3f, 1.5f, v => Do(e, () => s.bloomThreshold = v), 100f);
                Ui.Slider("Scatter", s.bloomScatter, 0f, 1f, v => Do(e, () => s.bloomScatter = v), 100f);
                Ui.Check("High quality", s.bloomHighQuality, v => Do(e, () => s.bloomHighQuality = v));
                ColorEdit(e, "Bloom tint", s.bloomTint, x => s.bloomTint = x);
            }));
            col.Modules.Add(Effect(e, "Vignette", "edges dark frame", () => e.S.vignette, v => e.S.vignette = v, () =>
            {
                var s = e.S;
                Ui.Slider("Intensity", s.vignetteIntensity, 0f, 1f, v => Do(e, () => s.vignetteIntensity = v), 100f);
                Ui.Slider("Smoothness", s.vignetteSmoothness, 0.01f, 1f, v => Do(e, () => s.vignetteSmoothness = v), 100f);
                Ui.Check("Rounded", s.vignetteRounded, v => Do(e, () => s.vignetteRounded = v));
                ColorEdit(e, "Vignette color", s.vignetteColor, x => s.vignetteColor = x);
            }));
            col.Modules.Add(Effect(e, "Depth of Field", "dof blur focus bokeh background", () => e.S.dof, v => e.S.dof = v, () =>
            {
                var s = e.S;
                Ui.Options("Mode", s.dofMode, ShaderEngine.DofModes, i => Do(e, () => s.dofMode = i));
                Ui.Check("Auto focus", s.dofAutoFocus, v => Do(e, () => s.dofAutoFocus = v));
                if (!s.dofAutoFocus) Ui.Slider("Focus (m)", s.dofFocus, 0.3f, 30f, v => Do(e, () => s.dofFocus = v), 10f);
                if (s.dofMode == 0)
                {
                    Ui.Slider("Sharp past focus (m)", s.dofFalloff, 0f, 10f, v => Do(e, () => s.dofFalloff = v), 10f);
                    Ui.Slider("Full blur at (m)", s.dofBlurEnd, 2f, 60f, v => Do(e, () => s.dofBlurEnd = v));
                    Ui.Slider("Blur amount", s.dofMaxRadius, 0.5f, 1.5f, v => Do(e, () => s.dofMaxRadius = v), 100f);
                }
                else
                {
                    Ui.Slider("Aperture (f)", s.dofAperture, 1f, 16f, v => Do(e, () => s.dofAperture = v), 10f);
                    Ui.Slider("Focal length (mm)", s.dofFocalLength, 10f, 200f, v => Do(e, () => s.dofFocalLength = v));
                }
            }));
            col.Modules.Add(Effect(e, "Chromatic Aberration", "color fringe rgb split", () => e.S.chromatic, v => e.S.chromatic = v, () =>
                Ui.Slider("Intensity", e.S.chromaticIntensity, 0f, 1f, v => Do(e, () => e.S.chromaticIntensity = v), 100f)));
            col.Modules.Add(Effect(e, "Film Grain", "noise grain film", () => e.S.grain, v => e.S.grain = v, () =>
            {
                var s = e.S;
                Ui.Slider("Type", s.grainType, 0f, ShaderEngine.GrainTypes.Length - 1, v => Do(e, () => s.grainType = Mathf.RoundToInt(v)));
                Ui.Info("Grain: " + ShaderEngine.GrainTypes[Mathf.Clamp(s.grainType, 0, ShaderEngine.GrainTypes.Length - 1)]);
                Ui.Slider("Intensity", s.grainIntensity, 0f, 1f, v => Do(e, () => s.grainIntensity = v), 100f);
                Ui.Slider("Response", s.grainResponse, 0f, 1f, v => Do(e, () => s.grainResponse = v), 100f);
            }));
            col.Modules.Add(Effect(e, "Lens Distortion", "fisheye barrel pincushion lens", () => e.S.lens, v => e.S.lens = v, () =>
            {
                var s = e.S;
                Ui.Slider("Intensity", s.lensIntensity, -1f, 1f, v => Do(e, () => s.lensIntensity = v), 100f);
                Ui.Slider("Scale", s.lensScale, 0.5f, 1.5f, v => Do(e, () => s.lensScale = v), 100f);
            }));
            col.Modules.Add(Effect(e, "Panini Projection", "wide fov stretch edges", () => e.S.panini, v => e.S.panini = v, () =>
            {
                var s = e.S;
                Ui.Slider("Distance", s.paniniDistance, 0f, 1f, v => Do(e, () => s.paniniDistance = v), 100f);
                Ui.Check("Crop to fit", s.paniniCrop, v => Do(e, () => s.paniniCrop = v));
            }));
            col.Modules.Add(Effect(e, "Motion Blur", "motion blur speed", () => e.S.motionBlur, v => e.S.motionBlur = v, () =>
            {
                var s = e.S;
                Ui.Slider("Intensity", s.motionIntensity, 0f, 1f, v => Do(e, () => s.motionIntensity = v), 100f);
                Ui.Options("Quality", s.motionQuality, ShaderEngine.Quality, i => Do(e, () => s.motionQuality = i));
            }));
            return col;
        }

        /// <summary>
        /// The native URP tier in one column. When this game build doesn't ship URP's post shaders (the usual case),
        /// only the Engine row shows, saying so, instead of a column of switches that would do nothing.
        /// </summary>
        public static Column NativeColumn(CasterController c)
        {
            var col = ShadersColumn(c);
            var fx = EffectsColumn(c);
            var all = col.Modules.Concat(fx.Modules).ToList();
            var engineOnly = new System.Collections.Generic.List<Module> { col.Modules[0] };
            col.Dynamic = () => c.Shaders.PostShadersFound && c.Shaders.IsUrp ? all : engineOnly;
            return col;
        }

        private static readonly Color Orange = new Color(1f, 0.71f, 0.28f);

        private static void Pct(Visuals v, string label, BepInEx.Configuration.ConfigEntry<float> e, float min, float max)
            => Ui.Slider(label, e.Value, min, max, x => v.Set(e, x), 100f, "%");

        private static string lookName = "";

        /// <summary>The main shader engine: looks, grade, screen effects and image quality.</summary>
        public static Column VisualsColumn(CasterController c)
        {
            var v = c.Visuals;
            var col = new Column { Title = "Shaders", Tab = "Look" };
            col.Modules.Add(new Module
            {
                Name = "Shader Engine",
                Keywords = "visuals shaders engine on off status",
                IsOn = () => v.On.Value,
                OnClick = () => v.On.Value = !v.On.Value,
                Badge = () => v.On.Value ? (v.Preset.Value ?? "").ToUpperInvariant() : "OFF",
                BadgeColor = () => v.On.Value ? Dev.Info : Dev.Bad,
                DrawSettings = () =>
                {
                    Ui.Check("Shaders on  [F5]", v.On.Value, x => v.On.Value = x);
                    Ui.Info("Post FX: " + v.Post.Status);
                    Ui.Info(c.Shaders.PostShadersFound ? "Native URP: available (Native URP column)." : "Native URP: not in this build; Post FX does the work.");
                    Ui.Info("Only the stream camera is changed. Your headset view stays exactly the game's.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Looks",
                Keywords = "preset look style cinematic broadcast esports neon anamorphic dreamy miniature retro vhs night clean hd save load share",
                Badge = () => (v.Preset.Value ?? "").ToUpperInvariant(),
                BadgeColor = () => Dev.Info,
                DrawSettings = () =>
                {
                    var names = Visuals.Presets.Skip(1).ToArray();
                    int sel = Array.IndexOf(names, v.Preset.Value);
                    Ui.Options("Built-in", sel, names, i => { v.ApplyPreset(names[i]); Toasts.Show("Look", names[i], Dev.Info); });
                    Ui.Section("My looks");
                    lookName = CasterConfigs.Clean(Ui.Field("caster-visual-look", lookName, CasterConfigs.MaxName));
                    Ui.ButtonRow(("Save look", () => v.SaveLook(CasterConfigs.Clean(lookName))), ("Open folder", v.OpenLooksFolder));
                    foreach (var n in v.MyLooks().Take(10))
                    {
                        string name = n;
                        Ui.Button((name == v.Preset.Value ? "✓  " : "") + name, () => v.LoadLook(name), rightClick: () => v.DeleteLook(name),
                            tip: "Loads this look. Right click deletes it. .look files can be shared with other casters.");
                    }
                    if (!string.IsNullOrEmpty(v.LookStatus)) Ui.Info(v.LookStatus);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Grade",
                Keywords = "exposure warmth fade tint color grade",
                DrawSettings = () =>
                {
                    Ui.Slider("Exposure", v.Exposure.Value, -0.5f, 1f, x => v.Set(v.Exposure, x), 100f);
                    Ui.Slider("Warmth", v.Warmth.Value, -1f, 1f, x => v.Set(v.Warmth, x), 100f);
                    Ui.Slider("Fade", v.Fade.Value, 0f, 0.3f, x => v.Set(v.Fade, x), 100f);
                    Ui.Slider("Tint amount", v.TintAmount.Value, 0f, 0.5f, x => v.Set(v.TintAmount, x), 100f);
                    HexColor(v, "Tint color", v.Tint);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Screen FX",
                Keywords = "vignette grain scanlines fringe light leak bars frame",
                DrawSettings = () =>
                {
                    Pct(v, "Vignette", v.Vignette, 0f, 1f);
                    Pct(v, "Film grain", v.Grain, 0f, 1f);
                    Pct(v, "Scanlines", v.Scanlines, 0f, 1f);
                    Pct(v, "Edge fringe", v.Fringe, 0f, 1f);
                    Pct(v, "Light leaks", v.LightLeak, 0f, 1f);
                    Pct(v, "Bars", v.Bars, 0f, 0.15f);
                    Ui.Check("Accent frame", v.Frame.Value, x => { v.Frame.Value = x; v.Preset.Value = "Custom"; });
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Quality",
                Keywords = "render scale supersampling msaa anti aliasing lod shadows textures frame cap fps performance",
                DrawSettings = () =>
                {
                    Ui.Slider("Render scale", v.RenderScale.Value, 0.5f, 2f, x => v.Set(v.RenderScale, Mathf.Round(x * 20f) / 20f), 100f, "%");
                    int[] ms = { 1, 2, 4, 8 };
                    Ui.Options("MSAA", Array.IndexOf(ms, Visuals.NearestMsaa(v.Msaa.Value)), new[] { "Off", "2x", "4x", "8x" }, i => { v.Msaa.Value = ms[i]; v.Preset.Value = "Custom"; });
                    Ui.Slider("Detail (LOD bias)", v.LodBias.Value, 0.5f, 6f, x => v.Set(v.LodBias, x), 10f);
                    Ui.Slider("Shadow distance (m)", v.ShadowDistance.Value, 10f, 200f, x => v.Set(v.ShadowDistance, Mathf.Round(x)));
                    Ui.Check("Sharp textures (16x)", v.SharpTextures.Value, x => v.SharpTextures.Value = x);
                    int[] caps = { 0, 60, 90, 120, 144, 165, 240 };
                    int ci = Array.IndexOf(caps, v.FrameCap.Value);
                    Ui.Options("Frame cap", ci < 0 ? 0 : ci, new[] { "Game", "60", "90", "120", "144", "165", "240" }, i => v.FrameCap.Value = caps[i]);
                    Ui.Info("Render scale above 100% supersamples only the stream picture. Frame cap only matters without a headset.");
                }
            });
            return col;
        }

        private static readonly string[] HexNames = { "White", "Red", "Magenta", "Orange", "Gold", "Green", "Cyan", "Blue", "Purple" };
        private static readonly string[] HexValues = { "FFFFFF", "FF315F", "D80072", "FF7A18", "FFC94A", "3DDC84", "38D6E8", "6E78FF", "A66BFF" };

        private static void HexColor(Visuals v, string label, BepInEx.Configuration.ConfigEntry<string> e)
        {
            int sel = Array.FindIndex(HexValues, h => string.Equals(h, e.Value, StringComparison.OrdinalIgnoreCase));
            Ui.ColorDots(label, HexValues.Select(Dev.Hex).ToArray(), sel, i => { e.Value = HexValues[i]; v.Preset.Value = "Custom"; }, HexNames);
        }

        /// <summary>Post FX: the caster picture rendered to a texture and processed on the GPU.</summary>
        public static Column PostFxColumn(CasterController c)
        {
            var v = c.Visuals;
            var col = new Column { Title = "Post FX", Tab = "Look" };
            col.Modules.Add(new Module
            {
                Name = "Post FX",
                Keywords = "post fx processing render texture",
                IsOn = () => v.On.Value && v.PostFx.Value,
                OnClick = () =>
                {
                    v.PostFx.Value = !v.PostFx.Value;
                    if (v.PostFx.Value) { v.On.Value = true; v.Post.Retry(); }
                },
                Badge = () => !v.On.Value || !v.PostFx.Value ? "" : v.Post.Attached ? (v.Post.FullEffects ? "LIVE" : "BASIC") : "WAIT",
                BadgeColor = () => v.Post.Attached && v.Post.FullEffects ? Dev.Good : Orange,
                DrawSettings = () =>
                {
                    Ui.Info(v.Post.Status);
                    if (!v.Post.FullEffects && v.Post.Attached) Ui.Info("Basic mode: soft glow, tilt-shift, trails and supersampling work; the rest needs URP Unlit.");
                    Ui.Button("Retry", v.Post.Retry, tip: "Turns Post FX back on after it switched itself off.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Bloom",
                Keywords = "glow bright light bloom",
                IsOn = () => v.Bloom.Value > 0.001f,
                DrawSettings = () =>
                {
                    Pct(v, "Intensity", v.Bloom, 0f, 1.5f);
                    Pct(v, "Threshold", v.BloomThreshold, 0f, 1f);
                    Pct(v, "Size", v.BloomSize, 0f, 1f);
                    HexColor(v, "Bloom color", v.BloomTint);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Anamorphic Streaks",
                Keywords = "lens flare streaks anamorphic",
                IsOn = () => v.Streaks.Value > 0.001f,
                DrawSettings = () =>
                {
                    Pct(v, "Streaks", v.Streaks, 0f, 1f);
                    HexColor(v, "Streak color", v.StreakTint);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Lens",
                Keywords = "dirt bokeh aberration chromatic glow orton",
                IsOn = () => v.LensDirt.Value > 0.001f || v.Aberration.Value > 0.001f || v.SoftGlow.Value > 0.001f,
                DrawSettings = () =>
                {
                    Pct(v, "Lens dirt", v.LensDirt, 0f, 1f);
                    Pct(v, "Chromatic aberration", v.Aberration, 0f, 1f);
                    Pct(v, "Soft glow", v.SoftGlow, 0f, 1f);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Contrast",
                Keywords = "contrast punch",
                IsOn = () => v.Contrast.Value > 0.001f,
                DrawSettings = () => Pct(v, "Contrast", v.Contrast, 0f, 1f)
            });
            col.Modules.Add(new Module
            {
                Name = "Tilt-Shift",
                Keywords = "miniature tilt shift blur focus",
                IsOn = () => v.TiltShift.Value > 0.001f,
                DrawSettings = () =>
                {
                    Pct(v, "Amount", v.TiltShift, 0f, 1f);
                    Pct(v, "Focus band", v.TiltFocus, 0f, 1f);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Motion Trails",
                Keywords = "trails ghost echo motion",
                IsOn = () => v.Trails.Value > 0.001f,
                DrawSettings = () => Pct(v, "Trails", v.Trails, 0f, 0.95f)
            });
            return col;
        }

        public static Column BroadcastColumn(CasterController c)
        {
            var k = c.Cine;
            var col = new Column { Title = "Broadcast", Tab = "Cast" };
            col.Modules.Add(new Module
            {
                Name = "Letterbox",
                Keywords = "cinematic bars black f8",
                IsOn = () => k.Letterbox,
                OnClick = () => k.Letterbox = !k.Letterbox,
                DrawSettings = () => Ui.Slider("Bar size", k.LetterboxSize, 0.04f, 0.18f, v => k.LetterboxSize = v, 100f, "%")
            });
            col.Modules.Add(new Module
            {
                Name = "Target Card",
                Keywords = "lower third spectating name speed",
                IsOn = () => k.TargetCard,
                OnClick = () => k.TargetCard = !k.TargetCard,
                DrawSettings = () =>
                {
                    Ui.Check("Show speed", k.CardSpeed, v => k.CardSpeed = v);
                    Ui.Slider("Size", k.CardSize, 0.6f, 1.6f, v => k.CardSize = v, 100f, "%");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Tag Feed",
                Keywords = "kill feed tags tagged",
                IsOn = () => k.TagFeed,
                OnClick = () => k.TagFeed = !k.TagFeed,
                DrawSettings = () =>
                {
                    Ui.Options("Side", k.FeedLeft ? 0 : 1, new[] { "Left", "Right" }, i => k.FeedLeft = i == 0);
                    Ui.Slider("Show for (s)", k.FeedSeconds, 2f, 12f, v => k.FeedSeconds = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Transitions",
                Keywords = "cut glide flash dip switch player",
                DrawSettings = () =>
                {
                    Ui.Options("When switching players", c.Camera.CutOnSwitch ? 1 : 0, new[] { "Glide", "Cut" }, i => c.Camera.CutOnSwitch = i == 1);
                    Ui.Options("Effect", k.Transition, Cinematics.Transitions, i => k.Transition = i);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "LIVE Bug",
                Keywords = "live badge event name channel watermark",
                IsOn = () => k.LiveBug,
                OnClick = () => k.LiveBug = !k.LiveBug,
                DrawSettings = () => { k.EventName = Ui.Field("caster-event-name", k.EventName, 24); }
            });
            var pip = c.Pip;
            col.Modules.Add(new Module
            {
                Name = "Picture in Picture",
                Keywords = "pip second camera chase cam window corner f6",
                IsOn = () => pip.On,
                OnClick = () => pip.On = !pip.On,
                DrawSettings = () =>
                {
                    Ui.Options("Shows", pip.Subject, PipCam.Subjects, i => pip.Subject = i);
                    Ui.Options("Corner", pip.Corner, PipCam.Corners, i => pip.Corner = i);
                    Ui.Slider("Size", pip.Size, 0.15f, 0.42f, v => pip.Size = v, 100f, "%");
                    Ui.Check("Half frame rate (faster)", pip.HalfRate, v => pip.HalfRate = v);
                }
            });
            var obs = c.Obs;
            col.Modules.Add(new Module
            {
                Name = "OBS",
                Keywords = "obs websocket scene switch record stream replay buffer clip",
                IsOn = () => obs.On,
                OnClick = () => obs.On = !obs.On,
                Badge = () => !obs.On ? "" : !obs.Connected ? "OFFLINE" : obs.Streaming ? "LIVE" : obs.Recording ? "REC" : "READY",
                BadgeColor = () => !obs.Connected ? Dev.Warn : obs.Streaming || obs.Recording ? Dev.Bad : Dev.Good,
                DrawSettings = () =>
                {
                    Ui.Info(obs.On ? obs.State : "In OBS: Tools \u203A WebSocket Server Settings \u203A Enable. Then switch this on.");
                    obs.Host = Ui.Field("caster-obs-host", obs.Host, 64);
                    string port = Ui.Field("caster-obs-port", obs.Port.ToString(), 5);
                    if (int.TryParse(port, out int pv) && pv > 0 && pv < 65536) obs.Port = pv;
                    obs.Password = Ui.PasswordField("caster-obs-password", obs.Password, 64);
                    if (!obs.Connected) return;

                    Ui.Section("Outputs");
                    Ui.ButtonRow((obs.Recording ? "Stop recording" : "Record", obs.ToggleRecord), (obs.Streaming ? "End stream" : "Go live", obs.ToggleStream));
                    Ui.ButtonRow((obs.ReplayBuffer ? "Stop replay buffer" : "Start replay buffer", obs.ToggleReplayBuffer), ("Save replay", obs.SaveReplay));
                    Ui.Check("Save a replay after every tag", obs.ReplayOnTag, v => obs.ReplayOnTag = v);
                    if (obs.ReplayOnTag)
                    {
                        Ui.Slider("Wait after the tag", obs.ReplayDelay, 0f, 8f, v => obs.ReplayDelay = Mathf.Round(v * 2f) / 2f, 1f, " s");
                        if (!obs.ReplayBuffer) Ui.Info("Start the replay buffer first (OBS: Settings \u203A Output \u203A Replay Buffer).");
                    }

                    Ui.Section("Scenes  \u00B7  click to cut");
                    foreach (var s in obs.Scenes)
                    {
                        string name = s;
                        Ui.Check(name, name == obs.CurrentScene, v => obs.SetScene(name));
                    }
                    Ui.Check("Switch scenes with scene cards", obs.SceneWithCards, v => obs.SceneWithCards = v);
                    if (obs.SceneWithCards)
                    {
                        Ui.Button("Game scene: " + (obs.GameScene.Length > 0 ? obs.GameScene : "none"), () => obs.GameScene = Next(obs.Scenes, obs.GameScene));
                        Ui.Button("Card scene: " + (obs.CardScene.Length > 0 ? obs.CardScene : "none"), () => obs.CardScene = Next(obs.Scenes, obs.CardScene));
                    }
                    Ui.Button("Refresh scenes", obs.RefreshScenes);
                }
            });
            var rc = c.Remote;
            col.Modules.Add(new Module
            {
                Name = "Stream Deck",
                Keywords = "stream deck remote http api companion touch portal phone control web",
                IsOn = () => rc.On,
                OnClick = () => rc.On = !rc.On,
                DrawSettings = () =>
                {
                    Ui.Info(rc.On ? rc.State : "A remote over HTTP: Stream Deck (Website or API Ninja action), Bitfocus Companion, Touch Portal, or your phone's browser.");
                    string port = Ui.Field("caster-remote-port", rc.Port.ToString(), 5);
                    if (int.TryParse(port, out int pv) && pv >= 1024 && pv < 65536) rc.Port = pv;
                    Ui.Check("Allow other devices (phone, second PC)", rc.Lan, v => rc.Lan = v);
                    if (rc.Lan) Ui.Info("Others need the key in the link. Windows may ask once to allow the game through the firewall.");
                    if (rc.On)
                    {
                        Ui.ButtonRow(("Copy link", () => { GUIUtility.systemCopyBuffer = rc.Url; Toasts.Show("Remote", "Link copied", Dev.Info); }),
                                     ("Open remote", () => Application.OpenURL(rc.Url)));
                        if (rc.Lan) Ui.Button("New key", () => rc.Key = RemoteControl.NewKey());
                        Ui.Info("Stream Deck: a Website action set to GET in background, e.g. " + $"http://127.0.0.1:{rc.Port}/shot/1" + ". Every command is a button on the remote page.");
                    }
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Markers",
                Keywords = "markers tags highlights csv chapters edit timestamps",
                IsOn = () => c.Marks.On,
                OnClick = () => c.Marks.On = !c.Marks.On,
                Badge = () => c.Marks.Count > 0 ? c.Marks.Count.ToString() : "",
                BadgeColor = () => Dev.Info,
                DrawSettings = () =>
                {
                    Ui.Info("Every tag goes into a CSV (with the OBS recording time while recording), so you can find the plays when editing.");
                    Ui.Check("Chapter markers in OBS recordings", c.Marks.ObsChapters, v => c.Marks.ObsChapters = v);
                    Ui.ButtonRow(("Add marker", () => c.Marks.Add("Marker")), ("Open folder", () =>
                    {
                        try { System.IO.Directory.CreateDirectory(Markers.Folder); Application.OpenURL("file:///" + Markers.Folder.Replace('\\', '/')); }
                        catch { }
                    }));
                }
            });
            var chat = c.Chat;
            col.Modules.Add(new Module
            {
                Name = "Twitch Chat",
                Keywords = "twitch chat irc stream viewers messages overlay",
                IsOn = () => chat.On,
                OnClick = () => chat.On = !chat.On,
                Badge = () => chat.On && chat.State.StartsWith("Connected") ? "LIVE" : "",
                BadgeColor = () => Dev.Good,
                DrawSettings = () =>
                {
                    chat.Channel = Ui.Field("caster-twitch-channel", chat.Channel, 25);
                    Ui.Info(string.IsNullOrEmpty(chat.Channel) ? "Type a Twitch channel name. It reads chat anonymously: no login or token." : chat.State);
                    Ui.Options("Corner", chat.Corner, PipCam.Corners, i => chat.Corner = i);
                    Ui.Slider("Lines", chat.Rows, 3f, 14f, v => chat.Rows = Mathf.RoundToInt(v));
                    Ui.Slider("Fade after", chat.Seconds, 0f, 120f, v => chat.Seconds = Mathf.Round(v), 1f, " s");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Chase Meter",
                Keywords = "chase distance tag meter close runner tagger gap",
                IsOn = () => c.Chase.On,
                OnClick = () => c.Chase.On = !c.Chase.On,
                DrawSettings = () => Ui.Info("Under the player you follow: how far the nearest tagger is (or, when they're it, the nearest runner). The bar fills and turns red as the gap closes.")
            });
            col.Modules.Add(new Module
            {
                Name = "Join Feed",
                Keywords = "join leave joined left notifications players feed",
                IsOn = () => c.Joins.On,
                OnClick = () => c.Joins.On = !c.Joins.On,
                DrawSettings = () => Ui.Info("Shows who joins and leaves the room, bottom left. Quiet for a few seconds after you join so it doesn't list everyone.")
            });
            col.Modules.Add(new Module
            {
                Name = "Talk Indicators",
                Keywords = "voice talking speaking mic microphone speaker",
                IsOn = () => c.Talk.On,
                OnClick = () => c.Talk.On = !c.Talk.On,
                DrawSettings = () => Ui.Info("A green dot over each player while they talk, pulsing with how loud they are.")
            });
            var st = c.Stats;
            col.Modules.Add(new Module
            {
                Name = "Leaderboard",
                Keywords = "session stats leaders tags caught speed run survival f9",
                IsOn = () => st.Board,
                OnClick = () => st.Board = !st.Board,
                Badge = () => st.Count > 0 ? st.Count + " PLAYERS" : "",
                BadgeColor = () => Dev.Info,
                DrawSettings = () =>
                {
                    Ui.Slider("Rows", st.Rows, 3f, 12f, v => st.Rows = Mathf.RoundToInt(v));
                    Ui.Button("Reset session stats", st.Reset, true);
                }
            });
            var sc = c.Scenes;
            col.Modules.Add(new Module
            {
                Name = "Scene Cards",
                Keywords = "starting soon brb be right back intermission ending countdown screen f10",
                IsOn = () => sc.Showing,
                OnClick = sc.Toggle,
                DrawSettings = () =>
                {
                    Ui.Options("Card", sc.Kind, SceneCards.Kinds, i => sc.Kind = i);
                    if (sc.Kind == SceneCards.Kinds.Length - 1) sc.CustomTitle = Ui.Field("caster-scene-title", sc.CustomTitle, 28);
                    sc.Subtitle = Ui.Field("caster-scene-sub", sc.Subtitle, 48);
                    Ui.Check("Countdown", sc.Countdown, v => sc.Countdown = v);
                    if (sc.Countdown) Ui.Slider("Minutes", sc.Minutes, 1f, 30f, v => sc.Minutes = Mathf.Round(v));
                    Ui.Slider("Dim the game", sc.Dim, 0.3f, 1f, v => sc.Dim = v, 100f, "%");
                    Ui.Button(sc.Showing ? "Back to the game" : "Show now", sc.Toggle);
                    Ui.Info("The subtitle line falls back to your LIVE bug's event name.");
                }
            });
            return col;
        }
    }
}
