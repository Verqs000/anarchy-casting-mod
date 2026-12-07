using System;
using BepInEx.Configuration;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>The Pro Grade column (Look tab): every control of the shader-pack grade, grouped like a grading panel.</summary>
    internal static class ProGradeMenu
    {
        private static void S(string label, ConfigEntry<float> e, float min, float max, float shown = 1f, string suffix = "")
            => Ui.Slider(label, e.Value, min, max, x => e.Value = x, shown, suffix);

        private static void Wheel(string name, ConfigEntry<float> hue, ConfigEntry<float> amt, ConfigEntry<float> master)
        {
            Ui.Section(name);
            S(name + " hue", hue, 0f, 360f, 1f, "°");
            S(name + " color", amt, 0f, 1f, 100f, "%");
            S(name + " level", master, -1f, 1f, 100f, "%");
        }

        public static void AddTips()
        {
            Ui.Tips["Pro Grade"] = "A full color-grading engine in one GPU pass, from the Anarchy shader pack. It runs inside Post FX, before bloom, so the glow is graded too. Its settings save with your looks.";
            Ui.Tips["Grade Presets"] = "Starting points for the whole Pro Grade stack. Every slider stays editable afterwards.";
            Ui.Tips["Tone"] = "Exposure, white balance, contrast around a mid-grey pivot, and the tonemapper that rolls highlights off smoothly instead of clipping.";
            Ui.Tips["Color"] = "Saturation, vibrance (boosts dull colors more than vivid ones), hue shift, and separate shadows / midtones / highlights levels.";
            Ui.Tips["Color Wheels"] = "Lift, gamma and gain: tint and brighten the shadows, midtones and highlights separately, like a colorist's wheels.";
            Ui.Tips["Split Toning"] = "One color pushed into the shadows and another into the highlights (teal and orange, for one).";
            Ui.Tips["Detail"] = "Sharpen (luminance only, no color fringes), lens chromatic aberration, film grain that fades in the brights, and dithering against banding.";
            Ui.Tips["Lens & Screen"] = "Lens distortion (fisheye or pincushion) with a zoom to hide the edges, and a CRT tube look: scanlines, an RGB mask and a curved screen.";
            Ui.Tips["Local Contrast"] = "Clarity sharpens or softens midtone detail; Fake HDR opens shadows and tames highlights like an HDR photo.";
            Ui.Tips["Film Looks"] = "Three-strip Technicolor, a Cineon/DPX film print, a two-color duotone, posterize and toon ink outlines.";
            Ui.Tips["Channel Mixer"] = "Build each output channel from the input red, green and blue: swap channels, infrared looks or custom monochrome.";
            Ui.Tips["LUTs"] = "Load 3D LUTs (.cube) from BepInEx\\Devicular\\LUTs, the same files Resolve and Premiere use.";
            Ui.Tips["Auto Exposure"] = "Adapts brightness to the scene like a real camera: dark areas brighten, bright sky calms down.";
            Ui.Tips["Share Grade"] = "Copy the whole grade as one code, or paste a code to use someone else's grade.";
            Ui.Tips["Pro Vignette"] ="A shaped vignette: amount, softness, roundness (circle or screen-shaped) and its color.";
        }

        public static Column Column(CasterController c)
        {
            var g = c.Visuals.Pro;
            var col = new Column { Title = "Pro Grade", Tab = "Look" };
            col.Modules.Add(new Module
            {
                Name = "Pro Grade",
                Keywords = "shader pack grade color grading uber engine",
                IsOn = () => g.Active,
                OnClick = () => g.On.Value = !g.On.Value,
                Badge = () => g.Available ? "" : "NEEDS PACK",
                BadgeColor = () => Dev.Warn,
                DrawSettings = () =>
                {
                    Ui.Info(g.Status);
                    Ui.Info(ShaderPack.Status);
                    if (!g.Available)
                        Ui.Info("Build the pack once with ShaderKit\\build-shaders.ps1 (needs Unity 6000.2.9f1), then put casterpro.shaders next to the launcher and press Install.");
                    else if (!c.Visuals.PostFx.Value)
                        Ui.Info("Post FX is off. Pro Grade runs inside Post FX, so switch that on (Look › Post FX).");
                    Ui.Button("Reset the grade", g.Reset, true);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Grade Presets",
                Keywords = "film teal orange punchy noir bleach sunset steel pastel vivid hdr",
                DrawSettings = () =>
                {
                    for (int i = 0; i < ProGrade.PresetNames.Length; i += 2)
                    {
                        string a = ProGrade.PresetNames[i];
                        if (i + 1 < ProGrade.PresetNames.Length)
                        {
                            string b = ProGrade.PresetNames[i + 1];
                            Ui.ButtonRow((a, () => g.ApplyPreset(a)), (b, () => g.ApplyPreset(b)));
                        }
                        else Ui.Button(a, () => g.ApplyPreset(a));
                    }
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Tone",
                Keywords = "exposure temperature white balance tint contrast pivot tonemap aces agx filmic",
                DrawSettings = () =>
                {
                    Ui.Options("Tonemap", Math.Max(0, Array.IndexOf(ProGrade.Tonemaps, g.Tonemap.Value)), ProGrade.Tonemaps, i => g.Tonemap.Value = ProGrade.Tonemaps[i]);
                    S("Exposure", g.Exposure, -2f, 2f, 1f, " EV");
                    S("Temperature", g.Temperature, -1f, 1f, 100f);
                    S("Tint", g.Tint, -1f, 1f, 100f);
                    S("Contrast", g.Contrast, -1f, 1f, 100f, "%");
                    S("Contrast pivot", g.Pivot, 0.05f, 0.5f, 100f);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Color",
                Keywords = "saturation vibrance hue shadows midtones highlights levels",
                DrawSettings = () =>
                {
                    S("Saturation", g.Saturation, -1f, 1f, 100f, "%");
                    S("Vibrance", g.Vibrance, -1f, 1f, 100f, "%");
                    S("Hue shift", g.Hue, -180f, 180f, 1f, "°");
                    S("Shadows", g.ShadowsLevel, 0.5f, 1.5f, 100f, "%");
                    S("Midtones", g.MidsLevel, 0.5f, 1.5f, 100f, "%");
                    S("Highlights", g.HighsLevel, 0.5f, 1.5f, 100f, "%");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Color Wheels",
                Keywords = "lift gamma gain wheels colorist",
                DrawSettings = () =>
                {
                    Wheel("Lift", g.LiftHue, g.LiftAmt, g.LiftMaster);
                    Wheel("Gamma", g.GammaHue, g.GammaAmt, g.GammaMaster);
                    Wheel("Gain", g.GainHue, g.GainAmt, g.GainMaster);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Split Toning",
                Keywords = "split tone teal orange shadows highlights",
                DrawSettings = () =>
                {
                    S("Shadow hue", g.SplitShadowHue, 0f, 360f, 1f, "°");
                    S("Shadow strength", g.SplitShadowAmt, 0f, 1f, 100f, "%");
                    S("Highlight hue", g.SplitHighHue, 0f, 360f, 1f, "°");
                    S("Highlight strength", g.SplitHighAmt, 0f, 1f, 100f, "%");
                    S("Balance", g.SplitBalance, -1f, 1f, 100f);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Detail",
                Keywords = "sharpen aberration grain dither banding",
                DrawSettings = () =>
                {
                    S("Sharpen", g.Sharpen, 0f, 1f, 100f, "%");
                    S("Chromatic aberration", g.Aberration, 0f, 1f, 100f, "%");
                    S("Grain", g.Grain, 0f, 1f, 100f, "%");
                    S("Grain size", g.GrainSize, 1f, 4f, 1f, " px");
                    S("Grain in the brights", g.GrainLuma, 0f, 1f, 100f, "%");
                    Ui.Check("Dither (no banding)", g.Dither.Value, v => g.Dither.Value = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Pro Vignette",
                Keywords = "vignette shape roundness softness color",
                DrawSettings = () =>
                {
                    S("Amount", g.VigAmount, 0f, 1f, 100f, "%");
                    S("Softness", g.VigSmooth, 0.05f, 1f, 100f, "%");
                    S("Roundness", g.VigRound, 0f, 1f, 100f, "%");
                    Ui.Options("Color", Array.IndexOf(VigHex, g.VigColor.Value.ToUpperInvariant()), VigNames, i => g.VigColor.Value = VigHex[i]);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Lens & Screen",
                Keywords = "lens distortion fisheye barrel pincushion zoom crt scanlines retro tube curve",
                DrawSettings = () =>
                {
                    S("Lens distortion", g.Distort, -1f, 1f, 100f);
                    S("Lens zoom", g.DistortZoom, 0.5f, 1.5f, 100f, "%");
                    S("CRT scanlines", g.Crt, 0f, 1f, 100f, "%");
                    S("CRT curve", g.CrtCurve, 0f, 1f, 100f, "%");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Local Contrast",
                Keywords = "clarity fake hdr local contrast detail dehaze soften",
                DrawSettings = () =>
                {
                    S("Clarity", g.Clarity, -1f, 1f, 100f, "%");
                    S("Fake HDR", g.FakeHdr, 0f, 1f, 100f, "%");
                    Ui.Info("Clarity below 0 softens (a dreamy glow); above 0 crisps up the midtones. Fake HDR opens up shadows and tames bright sky.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Film Looks",
                Keywords = "technicolor cineon dpx print duotone posterize toon comic cel outline",
                DrawSettings = () =>
                {
                    S("Technicolor", g.Technicolor, 0f, 1f, 100f, "%");
                    S("Cinema print (DPX)", g.Dpx, 0f, 1f, 100f, "%");
                    Ui.Section("Duotone");
                    S("Duotone", g.Duotone, 0f, 1f, 100f, "%");
                    S("Dark hue", g.DuoDarkHue, 0f, 360f, 1f, "°");
                    S("Light hue", g.DuoLightHue, 0f, 360f, 1f, "°");
                    Ui.Section("Stylize");
                    S("Posterize levels", g.Posterize, 0f, 32f, 1f);
                    S("Toon outlines", g.Toon, 0f, 1f, 100f, "%");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Channel Mixer",
                Keywords = "channel mixer rgb swap infrared mono",
                DrawSettings = () =>
                {
                    Ui.Section("Red out");
                    S("Red from red", g.MixRR, -2f, 2f, 100f, "%"); S("Red from green", g.MixRG, -2f, 2f, 100f, "%"); S("Red from blue", g.MixRB, -2f, 2f, 100f, "%");
                    Ui.Section("Green out");
                    S("Green from red", g.MixGR, -2f, 2f, 100f, "%"); S("Green from green", g.MixGG, -2f, 2f, 100f, "%"); S("Green from blue", g.MixGB, -2f, 2f, 100f, "%");
                    Ui.Section("Blue out");
                    S("Blue from red", g.MixBR, -2f, 2f, 100f, "%"); S("Blue from green", g.MixBG, -2f, 2f, 100f, "%"); S("Blue from blue", g.MixBB, -2f, 2f, 100f, "%");
                    Ui.Button("Reset the mixer", () =>
                    {
                        g.MixRR.Value = g.MixGG.Value = g.MixBB.Value = 1f;
                        g.MixRG.Value = g.MixRB.Value = g.MixGR.Value = g.MixGB.Value = g.MixBR.Value = g.MixBG.Value = 0f;
                    });
                }
            });
            col.Modules.Add(new Module
            {
                Name = "LUTs",
                Keywords = "lut cube 3d lookup resolve premiere color look",
                Badge = () => string.IsNullOrEmpty(g.Lut.Value) ? "" : "ON",
                BadgeColor = () => Dev.Info,
                DrawSettings = () =>
                {
                    var names = Luts.Names;
                    if (names.Length == 0)
                        Ui.Info("No .cube files yet. Drop 3D LUTs (from Resolve, Premiere or any LUT pack) into BepInEx\\Devicular\\LUTs and press Reload.");
                    else
                    {
                        var opts = new string[names.Length + 1];
                        opts[0] = "None";
                        Array.Copy(names, 0, opts, 1, names.Length);
                        int cur = string.IsNullOrEmpty(g.Lut.Value) ? 0 : Array.FindIndex(names, n => string.Equals(n, g.Lut.Value, StringComparison.OrdinalIgnoreCase)) + 1;
                        for (int i = 0; i < opts.Length; i++)
                        {
                            int k = i;
                            Ui.Check(opts[i], cur == i, v => { if (v) g.Lut.Value = k == 0 ? "" : names[k - 1]; });
                        }
                        S("Amount", g.LutAmount, 0f, 1f, 100f, "%");
                    }
                    if (Luts.LastError.Length > 0) Ui.Info("Couldn't read " + Luts.LastError);
                    Ui.ButtonRow(("Reload", Luts.Reload), ("Open folder", () =>
                    {
                        try { System.IO.Directory.CreateDirectory(Luts.Folder); Application.OpenURL("file:///" + Luts.Folder.Replace('\\', '/')); }
                        catch { }
                    }));
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Auto Exposure",
                Keywords = "auto exposure eye adaptation brightness adapt",
                IsOn = () => g.AutoExposure.Value,
                OnClick = () => g.AutoExposure.Value = !g.AutoExposure.Value,
                DrawSettings = () =>
                {
                    Ui.Info(g.AutoExposure.Value ? $"Now {g.AutoEv:+0.00;-0.00} EV on top of your exposure." : "Off: the exposure slider alone sets the brightness.");
                    S("Target brightness", g.AutoTarget, 0.1f, 0.8f, 100f, "%");
                    S("Adapt speed", g.AutoSpeed, 0.2f, 6f, 1f, "x");
                    S("Lowest", g.AutoMin, -3f, 0f, 1f, " EV");
                    S("Highest", g.AutoMax, 0f, 3f, 1f, " EV");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Share Grade",
                Keywords = "share code copy paste export import grade",
                DrawSettings = () =>
                {
                    Ui.Info("Copy your whole grade as one line, or paste one a friend sent you.");
                    Ui.ButtonRow(("Copy code", () =>
                    {
                        GUIUtility.systemCopyBuffer = g.ShareCode();
                        Toasts.Show("Pro Grade", "Grade code copied", Dev.Info);
                    }), ("Paste code", () =>
                    {
                        bool ok = g.LoadCode(GUIUtility.systemCopyBuffer);
                        Toasts.Show("Pro Grade", ok ? "Grade applied" : "No grade code on the clipboard", ok ? Dev.Good : Dev.Warn);
                    }));
                }
            });
            return col;
        }

        private static readonly string[] VigNames = { "Black", "Ink", "Wine", "Ember" };
        private static readonly string[] VigHex = { "000000", "05070F", "1A0508", "1A0A05" };
    }
}
