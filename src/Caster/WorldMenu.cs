using System;
using System.IO;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>The World tab: leaves, sky, clouds, world colors, fog, weather and the time of day.</summary>
    internal static class WorldMenu
    {
        public static void AddTips()
        {
            Ui.Tips["Leaf Textures"] = "Repaints the leaves on every tree with a look (lava, ruby, galaxy...) or your own image. The leaf shapes stay; only the picture inside changes. Only your game sees it.";
            Ui.Tips["Custom Sky"] = "Replaces the sky with a look or your own image. Drop .png / .jpg files into BepInEx\\Devicular\\textures to use them here.";
            Ui.Tips["Clouds"] = "Replaces the cloud layer: soft, pink, purple, sunset, storm or red clouds, or any other look.";
            Ui.Tips["World Colors"] = "Tints the whole map (not the players) with one color, like a purple or blood-red world.";
            Ui.Tips["Fog"] = "Distance fog in any color. Some maps' shaders ignore fog.";
            Ui.Tips["Weather"] = "The game's own rain (local only), plus snow, rain and thunder around the camera.";
            Ui.Tips["Time Cycle"] = "Runs through dawn, day, dusk and night on its own, at your speed. Only your game sees it.";
            Ui.Tips["Textures Folder"] = "Your own images for leaves and the sky. Any png or jpg works; seamless (tiling) images look best.";
        }

        private static void Picker(string what, string cur, bool clouds, Action<string> set)
        {
            Ui.Info(what + ": " + TexGen.Label(cur));
            Ui.ButtonRow(("‹ Previous", () => set(TexGen.Step(cur, -1, clouds))), ("Next ›", () => set(TexGen.Step(cur, 1, clouds))));
        }

        public static Column Column(CasterController c)
        {
            var col = new Column { Title = "World", Tab = "World" };
            col.Modules.Add(new Module
            {
                Name = "Leaf Textures",
                Keywords = "leaves leaf tree texture custom foliage coca lava ruby",
                IsOn = () => WorldFx.LeavesOn,
                OnClick = () => WorldFx.LeavesOn = !WorldFx.LeavesOn,
                DrawSettings = () =>
                {
                    Picker("Look", WorldFx.LeavesLook, false, v => WorldFx.LeavesLook = v);
                    Ui.Slider("Leaf shading", WorldFx.LeavesDetail, 0f, 1f, v => WorldFx.LeavesDetail = v, 100f, "%");
                    Ui.Slider("Pattern size", WorldFx.LeavesScale, 0.25f, 4f, v => WorldFx.LeavesScale = v, 100f, "%");
                    if (WorldFx.LeavesOn && WorldFx.Status.Length > 0) Ui.Info(WorldFx.Status);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Custom Sky",
                Keywords = "sky skybox texture custom galaxy space image",
                IsOn = () => WorldFx.SkyOn,
                OnClick = () => WorldFx.SkyOn = !WorldFx.SkyOn,
                DrawSettings = () => Picker("Sky", WorldFx.SkyLook, false, v => WorldFx.SkyLook = v),
            });
            col.Modules.Add(new Module
            {
                Name = "Clouds",
                Keywords = "clouds sky pink purple storm sunset",
                IsOn = () => WorldFx.CloudsOn,
                OnClick = () => WorldFx.CloudsOn = !WorldFx.CloudsOn,
                DrawSettings = () => Picker("Clouds", WorldFx.CloudsLook, true, v => WorldFx.CloudsLook = v),
            });
            col.Modules.Add(new Module
            {
                Name = "World Colors",
                Keywords = "environment color changer tint world map hue",
                IsOn = () => WorldFx.TintOn,
                OnClick = () => WorldFx.TintOn = !WorldFx.TintOn,
                Swatch = () => WorldFx.TintColor,
                DrawSettings = () =>
                {
                    Ui.Slider("Hue", WorldFx.TintHue, 0f, 360f, v => WorldFx.TintHue = v, 1f, "°");
                    Ui.Slider("Color", WorldFx.TintSat, 0f, 1f, v => WorldFx.TintSat = v, 100f, "%");
                    Ui.Slider("Strength", WorldFx.TintAmount, 0f, 1f, v => WorldFx.TintAmount = v, 100f, "%");
                    Ui.Slider("Brightness", WorldFx.TintBright, 0.3f, 1.6f, v => WorldFx.TintBright = v, 100f, "%");
                    Ui.ButtonRow(("Purple", () => { WorldFx.TintHue = 275f; WorldFx.TintSat = 0.5f; }), ("Blood", () => { WorldFx.TintHue = 355f; WorldFx.TintSat = 0.7f; }), ("Toxic", () => { WorldFx.TintHue = 100f; WorldFx.TintSat = 0.6f; }));
                    Ui.ButtonRow(("Ocean", () => { WorldFx.TintHue = 200f; WorldFx.TintSat = 0.55f; }), ("Gold", () => { WorldFx.TintHue = 42f; WorldFx.TintSat = 0.55f; }), ("Night", () => { WorldFx.TintHue = 230f; WorldFx.TintSat = 0.4f; WorldFx.TintBright = 0.6f; }));
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Fog",
                Keywords = "fog haze mist atmosphere distance",
                IsOn = () => WorldFx.FogOn,
                OnClick = () => WorldFx.FogOn = !WorldFx.FogOn,
                DrawSettings = () =>
                {
                    Ui.Slider("Hue", WorldFx.FogHue, 0f, 360f, v => WorldFx.FogHue = v, 1f, "°");
                    Ui.Slider("Color", WorldFx.FogSat, 0f, 1f, v => WorldFx.FogSat = v, 100f, "%");
                    Ui.Slider("Brightness", WorldFx.FogValue, 0f, 1f, v => WorldFx.FogValue = v, 100f, "%");
                    Ui.Slider("Thickness", WorldFx.FogDensity, 0f, 0.15f, v => WorldFx.FogDensity = v, 1000f);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Weather",
                Keywords = "rain snow thunder lightning storm weather",
                IsOn = () => WorldFx.GameRain || WorldFx.Snow || WorldFx.Rain || WorldFx.Thunder,
                DrawSettings = () =>
                {
                    Ui.Check("The game's rain (forest)", WorldFx.GameRain, v => WorldFx.GameRain = v);
                    Ui.Check("Rain around the camera", WorldFx.Rain, v => WorldFx.Rain = v);
                    Ui.Check("Snow around the camera", WorldFx.Snow, v => WorldFx.Snow = v);
                    Ui.Slider("Amount", WorldFx.WeatherAmount, 0.05f, 1f, v => WorldFx.WeatherAmount = v, 100f, "%");
                    Ui.Check("Thunder and lightning", WorldFx.Thunder, v => WorldFx.Thunder = v);
                    if (WorldFx.Thunder)
                    {
                        Ui.Slider("Strike every (s)", WorldFx.ThunderEvery, 5f, 90f, v => WorldFx.ThunderEvery = v);
                        Ui.Slider("Thunder volume", WorldFx.ThunderVolume, 0f, 1f, v => WorldFx.ThunderVolume = v, 100f, "%");
                    }
                    Ui.Button("Strike now", WorldFx.Strike);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Time Cycle",
                Keywords = "time of day cycle day night dawn dusk changer",
                IsOn = () => WorldTime.Override,
                OnClick = () => WorldTime.Override = !WorldTime.Override,
                DrawSettings = () =>
                {
                    int n = WorldTime.Count;
                    Ui.Slider("Time", WorldTime.Index, 0f, n - 1, v => { WorldTime.Index = Mathf.RoundToInt(v); WorldTime.Override = true; });
                    Ui.Info("Now: " + WorldTime.Name(Mathf.Clamp(WorldTime.Index, 0, n - 1)));
                    Ui.Check("Cycle through the day", WorldTime.Cycle, v => { WorldTime.Cycle = v; if (v) WorldTime.Override = true; });
                    if (WorldTime.Cycle) Ui.Slider("Each step (s)", WorldTime.CycleSeconds, 2f, 120f, v => WorldTime.CycleSeconds = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Textures Folder",
                Keywords = "textures folder images custom png jpg",
                DrawSettings = () =>
                {
                    Ui.Info("Put .png or .jpg images in BepInEx\\Devicular\\textures. They show up in the leaf, sky and cloud pickers.");
                    Ui.ButtonRow(("Open folder", () =>
                    {
                        try { Directory.CreateDirectory(TexGen.Folder); Application.OpenURL("file:///" + TexGen.Folder.Replace('\\', '/')); }
                        catch { }
                    }), ("Reload images", () => { TexGen.Forget(); WorldFx.Reapply(); }));
                }
            });
            return col;
        }
    }
}
