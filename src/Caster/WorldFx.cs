using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.Rendering;

namespace DevicularCaster
{
    /// <summary>
    /// Seamless textures for the world: built-in looks made from noise (lava, galaxy, marble...) and your own images
    /// from BepInEx\Devicular\textures (png / jpg).
    /// </summary>
    internal static class TexGen
    {
        public static string Folder => Path.Combine(Paths.BepInExRootPath, "Devicular", "textures");

        public static readonly string[] Looks =
        {
            "Lava", "Ruby", "Amethyst", "Galaxy", "Ocean", "Toxic", "Candy", "Gold", "Ice", "Blood", "Neon Grid", "Camo", "Rainbow", "Storm", "Sakura", "Matrix",
        };

        public static readonly string[] CloudLooks = { "Soft Clouds", "Pink Clouds", "Purple Clouds", "Sunset Clouds", "Storm Clouds", "Red Clouds" };

        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        /// <summary>Built-in looks, then image files. A file is listed as "file:name.png".</summary>
        public static List<string> Choices(bool clouds)
        {
            var list = new List<string>(clouds ? CloudLooks : Looks);
            if (clouds) list.AddRange(Looks);
            try
            {
                if (Directory.Exists(Folder))
                    foreach (var f in Directory.GetFiles(Folder))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") list.Add("file:" + Path.GetFileName(f));
                    }
            }
            catch { }
            return list;
        }

        public static string Label(string choice) => choice != null && choice.StartsWith("file:") ? choice.Substring(5) : choice;

        public static string Step(string cur, int dir, bool clouds)
        {
            var list = Choices(clouds);
            int i = list.IndexOf(cur);
            i = i < 0 ? 0 : (i + dir + list.Count) % list.Count;
            return list[i];
        }

        public static Texture2D Get(string choice)
        {
            if (string.IsNullOrEmpty(choice)) return null;
            if (cache.TryGetValue(choice, out var t) && t != null) return t;
            try { t = choice.StartsWith("file:") ? LoadFile(choice.Substring(5)) : Make(choice, 256); }
            catch (Exception e) { Mod.Log?.LogWarning("Texture " + choice + ": " + e.Message); t = null; }
            if (t != null) cache[choice] = t;
            return t;
        }

        public static void Forget()
        {
            foreach (var kv in cache)
                if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
            cache.Clear();
        }

        private static Texture2D LoadFile(string name)
        {
            string path = Path.Combine(Folder, Path.GetFileName(name));
            if (!File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Anarchy " + name, wrapMode = TextureWrapMode.Repeat };
            if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false)) { UnityEngine.Object.Destroy(tex); return null; }
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        // ---------- seamless noise ----------

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Value noise that repeats every <paramref name="period"/> cells, so the texture tiles.</summary>
        private static float Noise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = Smooth(x - xi), fy = Smooth(y - yi);
            int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period;
            int x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Noise(u * p, v * p, p, seed + o * 31);
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        private static Color Ramp(float t, params Color[] stops)
        {
            t = Mathf.Clamp01(t) * (stops.Length - 1);
            int i = Mathf.Min(stops.Length - 2, Mathf.FloorToInt(t));
            return Color.Lerp(stops[i], stops[i + 1], t - i);
        }

        private static Color H(string hex) => Dev.Hex(hex);

        /// <summary>A built-in look as a seamless texture.</summary>
        public static Texture2D Make(string look, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Anarchy " + look, wrapMode = TextureWrapMode.Repeat };
            var px = new Color[size * size];
            int seed = look.GetHashCode() & 0xFFFF;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    // Domain warp: two noises push the lookup around, which gives the swirly, liquid look.
                    float wx = Fbm(u, v, 3, 4, seed + 7), wy = Fbm(u, v, 3, 4, seed + 13);
                    float n = Fbm(u + (wx - 0.5f) * 0.35f, v + (wy - 0.5f) * 0.35f, 4, 5, seed);
                    float marble = 0.5f + 0.5f * Mathf.Sin((u * 2f + n * 3.2f) * Mathf.PI * 2f);
                    Color c;
                    float a = 1f;
                    switch (look)
                    {
                        case "Lava": c = Ramp(Mathf.Pow(n, 1.3f) * 1.25f, H("2A0500"), H("8F1A00"), H("E8540A"), H("FF9E2C"), H("FFE08A")); break;
                        case "Ruby": c = Ramp(marble * 0.7f + n * 0.5f, H("4A0010"), H("C0102A"), H("FF2A55"), H("FF6FD8")); break;
                        case "Amethyst": c = Ramp(marble * 0.6f + n * 0.5f, H("4B2A7A"), H("8E62C9"), H("C9A8F0"), H("F4ECFF")); break;
                        case "Galaxy":
                        {
                            c = Ramp(n, H("05030F"), H("1B0B3D"), H("4A1E8C"), H("C0399B"), H("FF8AD0"));
                            float star = Hash(x, y, seed + 99);
                            if (star > 0.995f) c = Color.Lerp(c, Color.white, (star - 0.995f) / 0.005f);
                            break;
                        }
                        case "Ocean": c = Ramp(marble * 0.5f + n * 0.6f, H("021C3A"), H("0A5A8C"), H("1FA3C9"), H("9EF0FF")); break;
                        case "Toxic": c = Ramp(Mathf.Pow(n, 1.6f) * 1.4f, H("050A02"), H("1E4A05"), H("5DD612"), H("D9FF4F")); break;
                        case "Candy": c = Ramp(0.5f + 0.5f * Mathf.Sin((u + v + n * 0.3f) * Mathf.PI * 12f), H("FF4F9A"), H("FFFFFF")); break;
                        case "Gold": c = Ramp(marble * 0.6f + n * 0.5f, H("4A3000"), H("B07A10"), H("F2C14E"), H("FFF2B0")); break;
                        case "Ice": c = Ramp(marble * 0.5f + n * 0.6f, H("6FA8DC"), H("A9D4F5"), H("E3F5FF"), H("FFFFFF")); break;
                        case "Blood": c = Ramp(Mathf.Pow(n, 1.4f) * 1.3f, H("120002"), H("4A000A"), H("9C0016"), H("E0384B")); break;
                        case "Neon Grid":
                        {
                            float gx = Mathf.Abs(((u * 8f) % 1f) - 0.5f), gy = Mathf.Abs(((v * 8f) % 1f) - 0.5f);
                            float line = Mathf.Max(Mathf.SmoothStep(0.44f, 0.5f, gx), Mathf.SmoothStep(0.44f, 0.5f, gy));
                            c = Color.Lerp(Ramp(n, H("05010F"), H("140630")), H("23F0FF"), line);
                            break;
                        }
                        case "Camo":
                        {
                            float k = Fbm(u, v, 5, 3, seed);
                            c = k < 0.42f ? H("2F3B1E") : k < 0.52f ? H("5B6B34") : k < 0.6f ? H("8C7A4B") : H("1C2414");
                            break;
                        }
                        case "Rainbow": c = Color.HSVToRGB(Mathf.Repeat(u + n * 0.6f, 1f), 0.85f, 1f); break;
                        case "Storm": c = Ramp(n, H("1A1D24"), H("3B414D"), H("737B8A"), H("B8C0CC")); break;
                        case "Sakura": c = Ramp(marble * 0.5f + n * 0.6f, H("FF8FB8"), H("FFC2D6"), H("FFE6EE"), H("FFFFFF")); break;
                        case "Matrix":
                        {
                            float col = Hash(Mathf.FloorToInt(u * 32f), 0, seed);
                            float drip = Mathf.Repeat(v * 2f + col * 7f, 1f);
                            float glyph = Hash(Mathf.FloorToInt(u * 32f), Mathf.FloorToInt(v * 64f), seed) > 0.45f ? 1f : 0.2f;
                            c = Color.Lerp(H("000800"), H("37FF62"), Mathf.Pow(drip, 3f) * glyph);
                            break;
                        }
                        // Cloud looks: white-ish puffs whose alpha is the cloud.
                        case "Soft Clouds": c = Color.white; a = Mathf.SmoothStep(0.42f, 0.75f, n); break;
                        case "Pink Clouds": c = Ramp(n, H("FFB3D1"), H("FFE3EF")); a = Mathf.SmoothStep(0.4f, 0.72f, n); break;
                        case "Purple Clouds": c = Ramp(n, H("7A5CC2"), H("D9C8FF")); a = Mathf.SmoothStep(0.4f, 0.72f, n); break;
                        case "Sunset Clouds": c = Ramp(n, H("FF6A3D"), H("FFB36B"), H("FFE4B8")); a = Mathf.SmoothStep(0.4f, 0.72f, n); break;
                        case "Storm Clouds": c = Ramp(n, H("2E323A"), H("6B7180")); a = Mathf.SmoothStep(0.3f, 0.6f, n); break;
                        case "Red Clouds": c = Ramp(n, H("7A0010"), H("FF4F5E")); a = Mathf.SmoothStep(0.38f, 0.7f, n); break;
                        default: c = Ramp(n, Color.black, Color.white); break;
                    }
                    c.a = a;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }
    }

    /// <summary>
    /// The World tab: custom leaf textures, a custom sky and clouds, world colors and fog, weather (the game's own
    /// rain, plus snow, rain and thunder around the camera) and a time-of-day cycle. All of it only changes your own
    /// game (and so your stream); nothing is sent to anyone else.
    /// </summary>
    internal static class WorldFx
    {
        // ---------- settings ----------
        public static bool LeavesOn;
        public static string LeavesLook = "Ruby";
        public static float LeavesDetail = 0.5f, LeavesScale = 1f;

        public static bool SkyOn;
        public static string SkyLook = "Galaxy";
        public static bool CloudsOn;
        public static string CloudsLook = "Pink Clouds";

        public static bool TintOn;
        public static float TintHue = 280f, TintSat = 0.45f, TintAmount = 0.5f, TintBright = 1f;
        public static bool FogOn;
        public static float FogHue = 280f, FogSat = 0.3f, FogValue = 0.55f, FogDensity = 0.02f;

        public static bool GameRain, Snow, Rain, Thunder;
        public static float WeatherAmount = 0.6f, ThunderEvery = 25f, ThunderVolume = 0.7f;

        public static string Status = "";

        public static Func<Camera> StreamCam;

        // ---------- state ----------
        private static readonly Dictionary<Material, (string prop, Texture tex)> leafOriginals = new Dictionary<Material, (string, Texture)>();
        private static readonly Dictionary<Texture, Texture2D> leafMade = new Dictionary<Texture, Texture2D>();
        private static string leafApplied = "";
        private static float nextScan;

        private static readonly string[] skyProps = { "_GlobalDayNightSkyTex1", "_GlobalDayNightSkyTex2", "_GlobalDayNightSky3Tex1", "_GlobalDayNightSky3Tex2" };
        private static readonly string[] cloudProps = { "_GlobalDayNightSky2Tex1", "_GlobalDayNightSky2Tex2" };
        private static readonly Dictionary<string, Texture> globalOriginals = new Dictionary<string, Texture>();
        private static bool skyWas, cloudsWas, hooked;

        private static readonly Dictionary<Material, (string prop, Color color)> tintOriginals = new Dictionary<Material, (string, Color)>();
        private static string tintApplied = "";
        private static bool fogWas;
        private static bool fogSaved;
        private static bool fogOrigOn;
        private static Color fogOrigColor;
        private static float fogOrigDensity;
        private static FogMode fogOrigMode;

        private static bool gameRainWas;
        private static float nextRainCheck;
        private static ParticleSystem snowPs, rainPs;
        private static Texture2D dotTex, streakTex;
        private static float nextThunder = -1f, flash;
        private static AudioSource thunderAudio;
        private static AudioClip thunderClip;

        public static void Tick()
        {
            if (!hooked)
            {
                hooked = true;
                RenderPipelineManager.beginCameraRendering += (ctx, cam) => PushSky();
            }
            float now = Time.unscaledTime;
            bool scan = now >= nextScan;
            if (scan) nextScan = now + 3f;

            // Leaves.
            string leafKey = LeavesOn ? LeavesLook + "|" + LeavesDetail.ToString("0.00") + "|" + LeavesScale.ToString("0.00") : "";
            if (leafKey != leafApplied) { RestoreLeaves(); leafApplied = leafKey; scan = true; }
            if (LeavesOn && scan) ApplyLeaves();

            // Sky and clouds.
            if (skyWas && !SkyOn) RestoreGlobals(skyProps);
            if (cloudsWas && !CloudsOn) RestoreGlobals(cloudProps);
            skyWas = SkyOn;
            cloudsWas = CloudsOn;
            PushSky();

            // World colors.
            string tintKey = TintOn ? $"{TintHue:0}|{TintSat:0.00}|{TintAmount:0.00}|{TintBright:0.00}" : "";
            if (tintKey != tintApplied) { RestoreTint(); tintApplied = tintKey; scan = true; }
            if (TintOn && scan) ApplyTint();
            Fog();

            // Weather.
            GameRainTick(now);
            Particles();
            ThunderTick(now);
        }

        // ---------- leaves ----------

        private static bool IsLeaf(Renderer r)
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) return false;
            string n = r.gameObject.name.ToLowerInvariant();
            bool leafy = (n.Contains("leaves") || n.Contains("leaf") || n.Contains("foliage")) && !n.Contains("pile") && !n.Contains("particle");
            if (!leafy)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && !leafy; i++)
                {
                    if (mats[i] == null) continue;
                    string m = mats[i].name.ToLowerInvariant();
                    leafy = (m.Contains("leaves") || m.Contains("leaf") || m.Contains("foliage")) && !m.Contains("pile") && !m.Contains("particle");
                }
            }
            return leafy && r.GetComponentInParent<VRRig>() == null;
        }

        private static void ApplyLeaves()
        {
            var look = TexGen.Get(LeavesLook);
            if (look == null) { Status = "That texture couldn't be loaded."; return; }
            int found = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r == null || !IsLeaf(r)) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || leafOriginals.ContainsKey(m)) continue;
                    string prop = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? "_BaseMap" : m.HasProperty("_MainTex") ? "_MainTex" : null;
                    if (prop == null) continue;
                    var orig = m.GetTexture(prop);
                    leafOriginals[m] = (prop, orig);
                    var made = LeafTexture(orig, look);
                    if (made != null) { m.SetTexture(prop, made); found++; }
                }
            }
            Status = leafOriginals.Count > 0 ? $"Leaves: {leafOriginals.Count} materials changed." : "No leaves found on this map yet.";
        }

        /// <summary>The look, cut to the shape of the original leaves (their alpha), with some of their shading kept.</summary>
        private static Texture2D LeafTexture(Texture orig, Texture2D look)
        {
            if (orig == null) return look;
            if (leafMade.TryGetValue(orig, out var cached) && cached != null) return cached;
            int w = Mathf.Clamp(orig.width, 16, 512), h = Mathf.Clamp(orig.height, 16, 512);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(orig, rt);
            RenderTexture.active = rt;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            read.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var src = read.GetPixels();
            var lookPx = look.isReadable ? look.GetPixels() : null;
            int lw = look.width, lh = look.height;
            var outPx = new Color[w * h];
            float scale = Mathf.Max(0.1f, LeavesScale);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var s = src[y * w + x];
                    Color p;
                    if (lookPx != null)
                    {
                        int lx = (int)Mathf.Repeat(x * scale * lw / w, lw), ly = (int)Mathf.Repeat(y * scale * lh / h, lh);
                        p = lookPx[ly * lw + lx];
                    }
                    else p = Color.magenta;
                    float lum = s.r * 0.3f + s.g * 0.59f + s.b * 0.11f;
                    float shade = Mathf.Lerp(1f, Mathf.Clamp(lum * 2.2f, 0.2f, 1.4f), LeavesDetail);
                    outPx[y * w + x] = new Color(p.r * shade, p.g * shade, p.b * shade, s.a);
                }
            UnityEngine.Object.Destroy(read);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Anarchy Leaves", wrapMode = orig.wrapMode, filterMode = orig.filterMode };
            tex.SetPixels(outPx);
            tex.Apply(true, false);
            leafMade[orig] = tex;
            return tex;
        }

        private static void RestoreLeaves()
        {
            foreach (var kv in leafOriginals)
                if (kv.Key != null) kv.Key.SetTexture(kv.Value.prop, kv.Value.tex);
            leafOriginals.Clear();
            foreach (var t in leafMade.Values)
                if (t != null) UnityEngine.Object.Destroy(t);
            leafMade.Clear();
        }

        // ---------- sky ----------

        private static void PushSky()
        {
            if (SkyOn) SetGlobals(skyProps, TexGen.Get(SkyLook));
            if (CloudsOn) SetGlobals(cloudProps, TexGen.Get(CloudsLook));
        }

        private static void SetGlobals(string[] props, Texture2D tex)
        {
            if (tex == null) return;
            foreach (var p in props)
            {
                if (!globalOriginals.ContainsKey(p)) globalOriginals[p] = Shader.GetGlobalTexture(p);
                Shader.SetGlobalTexture(p, tex);
            }
        }

        private static void RestoreGlobals(string[] props)
        {
            foreach (var p in props)
                if (globalOriginals.TryGetValue(p, out var t))
                {
                    if (t != null) Shader.SetGlobalTexture(p, t);
                    globalOriginals.Remove(p);
                }
        }

        // ---------- world colors and fog ----------

        public static Color TintColor => Color.HSVToRGB(Mathf.Repeat(TintHue / 360f, 1f), TintSat, 1f);

        private static void ApplyTint()
        {
            var tint = TintColor * TintBright;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (r.GetComponentInParent<VRRig>() != null || r.GetComponentInParent<Canvas>() != null) continue;
                if (r.gameObject.name.StartsWith("Anarchy") || r.gameObject.name.StartsWith("Devicular")) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || tintOriginals.ContainsKey(m)) continue;
                    string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : m.HasProperty("_Color") ? "_Color" : null;
                    if (prop == null) continue;
                    var orig = m.GetColor(prop);
                    tintOriginals[m] = (prop, orig);
                    var c = Color.Lerp(orig, orig * tint, TintAmount);
                    c.a = orig.a;
                    m.SetColor(prop, c);
                }
            }
        }

        private static void RestoreTint()
        {
            foreach (var kv in tintOriginals)
                if (kv.Key != null) kv.Key.SetColor(kv.Value.prop, kv.Value.color);
            tintOriginals.Clear();
        }

        private static void Fog()
        {
            if (FogOn)
            {
                if (!fogSaved)
                {
                    fogSaved = true;
                    fogOrigOn = RenderSettings.fog;
                    fogOrigColor = RenderSettings.fogColor;
                    fogOrigDensity = RenderSettings.fogDensity;
                    fogOrigMode = RenderSettings.fogMode;
                }
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = Color.HSVToRGB(Mathf.Repeat(FogHue / 360f, 1f), FogSat, FogValue);
                RenderSettings.fogDensity = FogDensity;
            }
            else if (fogWas && fogSaved)
            {
                RenderSettings.fog = fogOrigOn;
                RenderSettings.fogColor = fogOrigColor;
                RenderSettings.fogDensity = fogOrigDensity;
                RenderSettings.fogMode = fogOrigMode;
                fogSaved = false;
            }
            fogWas = FogOn;
        }

        // ---------- weather ----------

        private static void GameRainTick(float now)
        {
            if (GameRain == gameRainWas && (!GameRain || now < nextRainCheck)) return;
            nextRainCheck = now + 5f;
            try
            {
                var m = BetterDayNightManager.instance;
                if (m == null) return;
                if (GameRain)
                {
                    if (m.CurrentWeather() != BetterDayNightManager.WeatherType.Raining)
                        m.SetFixedWeather(BetterDayNightManager.WeatherType.Raining, true);
                }
                else m.ClearFixedWeather(true);
                gameRainWas = GameRain;
            }
            catch (Exception e)
            {
                GameRain = gameRainWas = false;
                Mod.Log?.LogWarning("Game rain: " + e.Message);
            }
        }

        private static Camera ViewCam()
        {
            Camera c = null;
            try { c = StreamCam?.Invoke(); } catch { }
            return c != null ? c : Camera.main;
        }

        private static Material ParticleMat(Texture2D tex)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            return shader != null ? new Material(shader) { mainTexture = tex } : null;
        }

        private static ParticleSystem MakeParticles(string name, bool rain)
        {
            var go = new GameObject(name);
            UnityEngine.Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6000;
            main.startLifetime = rain ? 1.6f : 9f;
            main.startSpeed = 0f;
            main.startSize = rain ? 0.035f : 0.07f;
            main.startColor = rain ? new Color(0.75f, 0.82f, 0.95f, 0.55f) : new Color(1f, 1f, 1f, 0.9f);
            main.gravityModifier = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 1f, 36f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = rain ? new ParticleSystem.MinMaxCurve(-0.5f, 0.5f) : new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            vel.y = rain ? new ParticleSystem.MinMaxCurve(-16f, -12f) : new ParticleSystem.MinMaxCurve(-1.6f, -0.9f);
            vel.z = rain ? new ParticleSystem.MinMaxCurve(-0.5f, 0.5f) : new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            if (!rain)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.4f;
                noise.frequency = 0.3f;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = rain ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (rain) { r.lengthScale = 1f; r.velocityScale = 0.05f; }
            r.material = ParticleMat(rain ? (streakTex ??= Streak()) : (dotTex ??= Dot()));
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void Particles()
        {
            var cam = ViewCam();
            Weather(ref snowPs, Snow, false, cam);
            Weather(ref rainPs, Rain, true, cam);
        }

        private static void Weather(ref ParticleSystem ps, bool on, bool rain, Camera cam)
        {
            if (!on)
            {
                if (ps != null && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            if (ps == null) ps = MakeParticles(rain ? "Anarchy Rain" : "Anarchy Snow", rain);
            if (cam != null) ps.transform.position = cam.transform.position + Vector3.up * (rain ? 14f : 9f);
            var em = ps.emission;
            em.rateOverTime = (rain ? 2600f : 900f) * Mathf.Clamp01(WeatherAmount);
            if (!ps.isPlaying) ps.Play(true);
        }

        private static Texture2D Dot()
        {
            const int s = 32;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "Anarchy Dot", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d * d)));
                }
            t.Apply();
            return t;
        }

        private static Texture2D Streak()
        {
            const int w = 8, h = 64;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Anarchy Streak", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float across = 1f - Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float along = Mathf.Sin((y + 0.5f) / h * Mathf.PI);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, across * along));
                }
            t.Apply();
            return t;
        }

        private static void ThunderTick(float now)
        {
            flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime * 3.5f);
            if (!Thunder) { nextThunder = -1f; return; }
            if (nextThunder < 0f) nextThunder = now + UnityEngine.Random.Range(3f, 8f);
            if (now < nextThunder) return;
            nextThunder = now + ThunderEvery * UnityEngine.Random.Range(0.5f, 1.5f);
            Strike();
        }

        /// <summary>A lightning flash, then the rumble a moment later.</summary>
        public static void Strike()
        {
            flash = 1f;
            if (thunderAudio == null)
            {
                var go = new GameObject("Anarchy Thunder");
                UnityEngine.Object.DontDestroyOnLoad(go);
                thunderAudio = go.AddComponent<AudioSource>();
                thunderAudio.spatialBlend = 0f;
                thunderAudio.playOnAwake = false;
            }
            thunderClip ??= Rumble();
            thunderAudio.volume = ThunderVolume;
            thunderAudio.clip = thunderClip;
            thunderAudio.PlayDelayed(UnityEngine.Random.Range(0.3f, 1.2f));
        }

        /// <summary>A thunder rumble from filtered noise: a crack, then a long low roll.</summary>
        private static AudioClip Rumble()
        {
            const int rate = 22050;
            int n = rate * 5;
            var data = new float[n];
            var rng = new System.Random(7);
            float low = 0f, low2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (white - low) * 0.02f;
                low2 += (low - low2) * 0.05f;
                float crack = t < 0.25f ? white * (1f - t / 0.25f) * 0.5f : 0f;
                float env = Mathf.Exp(-t * 0.8f) * (0.6f + 0.4f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 2.1f));
                data[i] = Mathf.Clamp(crack + low2 * 9f * env, -1f, 1f);
            }
            var clip = AudioClip.Create("Anarchy Thunder", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Draws the lightning flash over the picture (called from OnGUI).</summary>
        public static void Draw()
        {
            if (flash <= 0.01f || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            float f = flash > 0.75f ? 1f : flash / 0.75f;
            GUI.color = new Color(0.9f, 0.92f, 1f, 0.55f * f * f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Redoes the leaves (after the images were reloaded); the sky picks the new textures up by itself.</summary>
        public static void Reapply()
        {
            RestoreLeaves();
            leafApplied = "";
            nextScan = 0f;
        }

        public static void Shutdown()
        {
            RestoreLeaves();
            RestoreGlobals(skyProps);
            RestoreGlobals(cloudProps);
            RestoreTint();
            if (fogSaved) { FogOn = false; Fog(); }
            if (gameRainWas) { GameRain = false; nextRainCheck = 0f; GameRainTick(Time.unscaledTime); }
            if (snowPs != null) UnityEngine.Object.Destroy(snowPs.gameObject);
            if (rainPs != null) UnityEngine.Object.Destroy(rainPs.gameObject);
        }
    }
}
