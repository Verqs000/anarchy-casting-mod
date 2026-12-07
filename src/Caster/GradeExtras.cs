using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.Rendering;

namespace DevicularCaster
{
    /// <summary>
    /// 3D LUTs for Pro Grade: .cube files (Resolve, Premiere, Photoshop and most LUT packs export them) in
    /// BepInEx\Devicular\LUTs. Each is parsed once into a Texture3D and kept until the list is reloaded.
    /// </summary>
    internal static class Luts
    {
        public static string Folder => Path.Combine(Paths.BepInExRootPath, "Devicular", "LUTs");

        private static readonly Dictionary<string, Texture3D> cache = new Dictionary<string, Texture3D>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static string[] names;
        private static Texture3D identity;
        public static string LastError = "";

        /// <summary>A 2³ identity LUT, bound when no LUT is picked (the shader never reads it then).</summary>
        public static Texture3D Identity
        {
            get
            {
                if (identity != null) return identity;
                identity = new Texture3D(2, 2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[8];
                for (int b = 0; b < 2; b++)
                    for (int g = 0; g < 2; g++)
                        for (int r = 0; r < 2; r++)
                            px[r + g * 2 + b * 4] = new Color(r, g, b, 1f);
                identity.SetPixels(px);
                identity.Apply(false, true);
                return identity;
            }
        }

        /// <summary>The .cube files in the folder (names without the extension).</summary>
        public static string[] Names
        {
            get
            {
                if (names != null) return names;
                try
                {
                    Directory.CreateDirectory(Folder);
                    var list = new List<string>();
                    foreach (var f in Directory.GetFiles(Folder, "*.cube")) list.Add(Path.GetFileNameWithoutExtension(f));
                    list.Sort(StringComparer.OrdinalIgnoreCase);
                    names = list.ToArray();
                }
                catch
                {
                    names = new string[0];
                }
                return names;
            }
        }

        public static void Reload()
        {
            foreach (var t in cache.Values)
                if (t != null) UnityEngine.Object.Destroy(t);
            cache.Clear();
            failed.Clear();
            names = null;
            LastError = "";
        }

        public static Texture3D Get(string name)
        {
            if (string.IsNullOrEmpty(name) || failed.Contains(name)) return null;
            if (cache.TryGetValue(name, out var tex) && tex != null) return tex;
            try
            {
                tex = Parse(Path.Combine(Folder, name + ".cube"));
                cache[name] = tex;
                return tex;
            }
            catch (Exception e)
            {
                failed.Add(name);
                LastError = name + ": " + e.Message;
                Mod.Log?.LogWarning("LUT " + LastError);
                return null;
            }
        }

        private static Texture3D Parse(string path)
        {
            int size = 0;
            Vector3 dmin = Vector3.zero, dmax = Vector3.one;
            var data = new List<Color>(33 * 33 * 33);
            foreach (var raw in File.ReadLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (char.IsLetter(line[0]))
                {
                    var p = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (p[0] == "LUT_3D_SIZE") size = int.Parse(p[1], CultureInfo.InvariantCulture);
                    else if (p[0] == "LUT_1D_SIZE") throw new Exception("1D LUTs aren't supported, only 3D.");
                    else if (p[0] == "DOMAIN_MIN" && p.Length >= 4) dmin = V(p);
                    else if (p[0] == "DOMAIN_MAX" && p.Length >= 4) dmax = V(p);
                    continue;
                }
                var v = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (v.Length < 3) continue;
                float r = F(v[0]), g = F(v[1]), b = F(v[2]);
                data.Add(new Color(
                    Mathf.InverseLerp(dmin.x, dmax.x, r), Mathf.InverseLerp(dmin.y, dmax.y, g), Mathf.InverseLerp(dmin.z, dmax.z, b), 1f));
            }
            if (size < 2 || size > 128) throw new Exception("no LUT_3D_SIZE (or a size over 128).");
            if (data.Count != size * size * size) throw new Exception($"expected {size * size * size} entries, found {data.Count}.");
            // .cube order is red fastest, then green, then blue: the same as Texture3D's x, y, z.
            var tex = new Texture3D(size, size, size, TextureFormat.RGBAHalf, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = Path.GetFileName(path)
            };
            tex.SetPixels(data.ToArray());
            tex.Apply(false, true);
            return tex;
        }

        private static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        private static Vector3 V(string[] p) => new Vector3(F(p[1]), F(p[2]), F(p[3]));
    }

    /// <summary>
    /// Auto exposure: a few times a second the picture is shrunk to 32x18 and read back asynchronously (no stall);
    /// the center-weighted log-average brightness sets a target exposure the grade eases towards.
    /// </summary>
    internal sealed class AutoExposureMeter
    {
        public float Ev;
        private float targetEv, lastRequest, lastTick;
        private bool pending;
        private RenderTexture small;
        private float target = 0.4f, min = -1.5f, max = 1.5f;

        public void Measure(Texture src, float key, float speed, float evMin, float evMax)
        {
            target = key;
            min = Mathf.Min(evMin, evMax);
            max = Mathf.Max(evMin, evMax);
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - lastTick, 0f, 0.1f);
            lastTick = now;
            Ev = Mathf.Lerp(Ev, targetEv, 1f - Mathf.Exp(-speed * dt));

            if (pending || now - lastRequest < 0.2f || !SystemInfo.supportsAsyncGPUReadback) return;
            lastRequest = now;
            if (small == null)
            {
                small = new RenderTexture(32, 18, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "AutoExposure" };
                small.Create();
            }
            // Two steps down, so the average covers the whole picture instead of 576 lucky pixels.
            var mid = RenderTexture.GetTemporary(256, 144, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Graphics.Blit(src, mid);
            Graphics.Blit(mid, small);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(mid);
            pending = true;
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, OnRead);
        }

        private void OnRead(AsyncGPUReadbackRequest req)
        {
            pending = false;
            if (req.hasError) return;
            var px = req.GetData<Color32>();
            double sum = 0, wsum = 0;
            for (int y = 0; y < 18; y++)
                for (int x = 0; x < 32; x++)
                {
                    var c = px[y * 32 + x];
                    float l = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
                    float dx = (x + 0.5f) / 32f - 0.5f, dy = (y + 0.5f) / 18f - 0.5f;
                    float w = 1f - Mathf.Clamp01((dx * dx + dy * dy) * 2.2f) * 0.75f;
                    sum += Math.Log(Math.Max(l, 0.002f)) * w;
                    wsum += w;
                }
            float avg = (float)Math.Exp(sum / Math.Max(wsum, 1e-4));
            // Measured before the grade, so this is the absolute exposure the picture needs.
            targetEv = Mathf.Clamp(Mathf.Log(target / Mathf.Max(avg, 0.002f), 2f), min, max);
        }

        public void Release()
        {
            if (small != null) UnityEngine.Object.Destroy(small);
            small = null;
            pending = false;
        }
    }
}
