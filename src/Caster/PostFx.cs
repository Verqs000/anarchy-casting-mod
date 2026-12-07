using System;
using System.Collections.Generic;
using Devicular;
using UnityEngine;
using UnityEngine.Rendering;

namespace DevicularCaster
{
    /// <summary>
    /// Post FX: real post-processing on the caster's picture.
    ///
    /// The caster camera draws into a texture (<see cref="scene"/>) instead of the screen. Every frame, before any
    /// overlay, that picture is processed on the graphics card and put on the screen:
    ///
    ///  - Bloom: a half-size copy is "thresholded" by multiplying it with itself (x², x⁴, x⁸: only bright parts stay),
    ///    blurred down a pyramid of smaller copies, added back up, and screen-blended over the picture.
    ///  - Anamorphic streaks: the bright copy squeezed only sideways, so lights smear into long horizontal flares.
    ///  - Lens dirt: the wide bloom multiplied by a generated dirt and bokeh texture.
    ///  - Soft glow (Orton), tilt-shift (blur above and below a focus band), motion trails (the last frames fade out),
    ///    real chromatic aberration (red, green and blue drawn at slightly different sizes), and contrast (the picture
    ///    multiplied by a blend of itself and white, then lifted back so mid-grey stays put).
    ///  - Supersampling works for VR players too, because the texture can be bigger than the screen.
    ///
    /// The game's build has no post-processing shaders, so blending uses URP's own Unlit shader (its blend modes can
    /// be set from code), and plain copies use IMGUI. If the camera never draws into the texture, or URP Unlit doesn't
    /// blend correctly on this PC, it turns that part off by itself and says why in the menu.
    /// </summary>
    internal sealed class PostFx
    {
        private readonly Visuals v;

        /// <summary>For the menu: what Post FX is doing, or why not.</summary>
        public string Status = "Off";
        /// <summary>True while the caster camera draws into our texture (so the quality code leaves render scale alone).</summary>
        public bool Attached => cam != null && scene != null && cam.targetTexture == scene;
        /// <summary>False when URP Unlit isn't usable: bloom, streaks, dirt, contrast and aberration are off then.</summary>
        public bool FullEffects => add != null;

        private Camera cam;
        private RenderTexture scene, history;
        private Material add, mul, scr;
        private int pass;
        private float nextShaderTry;
        private bool shaderTested, shaderBroken;
        private string shaderNote = "";
        private int renderedFrame = -1, attachedFrame = -1;
        private bool historyFilled;
        private bool failed;
        private Texture2D dirtTex;
        private readonly List<RenderTexture> temps = new List<RenderTexture>();

        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public PostFx(Visuals visuals)
        {
            v = visuals;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private bool Wanted => v.On.Value && v.PostFx.Value && !failed;

        private void OnEndCamera(ScriptableRenderContext context, Camera c)
        {
            if (c != null && c == cam && scene != null && c.targetTexture == scene) renderedFrame = Time.frameCount;
        }

        /// <summary>Lets Post FX try again after it turned itself off (the menu's switch calls this).</summary>
        public void Retry()
        {
            failed = false;
            shaderTested = false;
            shaderBroken = false;
            nextShaderTry = 0f;
        }

        // ---------- every frame (Update) ----------

        public void Tick(Camera c)
        {
            if (!Wanted)
            {
                Detach();
                FreeScene();
                if (!failed) Status = v.On.Value ? "Off" : "Off (Visuals are off)";
                return;
            }
            if (c == null || !c.isActiveAndEnabled)
            {
                Detach();
                Status = "Waiting for the caster camera (first person shows the normal picture).";
                return;
            }
            if (cam != null && cam != c) Detach();
            cam = c;
            if (cam.targetTexture != null && cam.targetTexture != scene)
            {
                Status = "Another mod is using the caster camera's picture, so Post FX is waiting.";
                return;
            }

            try
            {
                Size(out int rw, out int rh);
                int aa = Visuals.NearestMsaa(v.Msaa.Value);
                if (scene == null || scene.width != rw || scene.height != rh || scene.antiAliasing != aa)
                {
                    Detach();
                    FreeScene();
                    scene = new RenderTexture(rw, rh, 24, Format())
                    {
                        name = "Post FX",
                        antiAliasing = aa,
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    scene.Create();
                }
                if (cam.targetTexture != scene)
                {
                    cam.targetTexture = scene;
                    attachedFrame = Time.frameCount;
                }
                ScreenTarget.Texture = scene;

                // The camera has to really draw into it, or the screen would stay black.
                if (Time.frameCount - attachedFrame > 90 && Time.frameCount - renderedFrame > 90)
                {
                    Fail("The caster camera didn't draw into the Post FX picture, so Post FX turned itself off. Switch it on again to retry.");
                    return;
                }
                Status = $"On  ·  {rw}x{rh}" + (FullEffects ? "" : shaderNote.Length > 0 ? "  ·  " + shaderNote : "");
            }
            catch (Exception e)
            {
                Fail("Post FX couldn't start: " + e.Message);
            }
        }

        private void Size(out int w, out int h)
        {
            float s = Mathf.Clamp(v.RenderScale.Value, 0.5f, 2f);
            w = Mathf.Max(64, Mathf.RoundToInt(Screen.width * s));
            h = Mathf.Max(64, Mathf.RoundToInt(Screen.height * s));
            int max = Mathf.Min(8192, SystemInfo.maxTextureSize);
            if (w > max || h > max)
            {
                float k = (float)max / Mathf.Max(w, h);
                w = Mathf.RoundToInt(w * k);
                h = Mathf.RoundToInt(h * k);
            }
        }

        /// <summary>A format without alpha (so blends never depend on what the camera wrote there), HDR when possible.</summary>
        private static RenderTextureFormat Format()
        {
            if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)) return RenderTextureFormat.RGB111110Float;
            if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB565)) return RenderTextureFormat.RGB565;
            return RenderTextureFormat.Default;
        }

        private void Fail(string why)
        {
            failed = true;
            Status = why;
            Mod.Log?.LogWarning("Post FX: " + why);
            Detach();
            FreeScene();
        }

        private void Detach()
        {
            if (cam != null && scene != null && cam.targetTexture == scene) cam.targetTexture = null;
            if (ScreenTarget.Texture == scene) ScreenTarget.Texture = null;
            historyFilled = false;
        }

        private void FreeScene()
        {
            Free(ref scene);
            Free(ref history);
        }

        private static void Free(ref RenderTexture rt)
        {
            if (rt == null) return;
            if (RenderTexture.active == rt) RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            rt = null;
        }

        public void Shutdown()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            Detach();
            FreeScene();
            foreach (var m in new[] { add, mul, scr })
                if (m != null) UnityEngine.Object.Destroy(m);
            add = mul = scr = null;
            if (dirtTex != null) UnityEngine.Object.Destroy(dirtTex);
            dirtTex = null;
            v.Pro?.Shutdown();
        }

        // ---------- the picture (OnGUI, Repaint, before the grade and overlays) ----------

        /// <summary>Puts the processed picture on the screen. Returns false when Post FX isn't drawing this frame.</summary>
        public bool Composite()
        {
            // Only when the camera drew into our picture this frame (first person, for one, shows the normal picture).
            if (!Attached || !cam.isActiveAndEnabled || Time.frameCount - renderedFrame > 2) return false;
            var prevActive = RenderTexture.active;
            var oldColor = GUI.color;
            float W = Screen.width, H = Screen.height;
            var full = new Rect(0, 0, W, H);
            try
            {
                Shaders();

                Texture src = scene;

                // Motion trails: fade the last frames out behind the new one.
                float tr = Mathf.Clamp(v.Trails.Value, 0f, 0.95f);
                if (tr > 0.001f)
                {
                    if (history == null || history.width != Screen.width || history.height != Screen.height)
                    {
                        Free(ref history);
                        history = new RenderTexture(Screen.width, Screen.height, 0, Format()) { name = "Post FX trails", hideFlags = HideFlags.HideAndDontSave };
                        history.Create();
                        historyFilled = false;
                    }
                    RenderTexture.active = history;
                    GUI.color = new Color(1f, 1f, 1f, historyFilled ? 1f - tr : 1f);
                    GUI.DrawTexture(full, scene, ScaleMode.StretchToFill, true);
                    historyFilled = true;
                    src = history;
                }
                else historyFilled = false;

                // Pro Grade (shader pack): the full color grade in one GPU pass, before bloom and the lens effects.
                if (v.Pro != null) src = v.Pro.Apply(src);

                float bloom = Mathf.Clamp(v.Bloom.Value, 0f, 1.5f);
                float streaks = FullEffects ? Mathf.Clamp01(v.Streaks.Value) : 0f;
                float dirt = FullEffects ? Mathf.Clamp01(v.LensDirt.Value) : 0f;
                float glow = Mathf.Clamp01(v.SoftGlow.Value);
                float tilt = Mathf.Clamp01(v.TiltShift.Value);
                float contrast = FullEffects ? Mathf.Clamp01(v.Contrast.Value) : 0f;
                float ca = FullEffects ? Mathf.Clamp01(v.Aberration.Value) : 0f;

                // Soft blur of the whole picture, for glow and tilt-shift.
                Texture soft = null;
                if (glow > 0.001f || tilt > 0.001f) soft = SoftBlur(src);

                // Bloom, streaks and lens dirt all start from the bright parts.
                Texture bloomTex = null, streakTex = null, dirtRt = null;
                if (bloom > 0.001f || streaks > 0.001f || dirt > 0.001f) Bloom(src, streaks > 0.001f, dirt > 0.001f, out bloomTex, out streakTex, out dirtRt);

                // Contrast: lerp(white, picture, c), multiplied in on the screen below.
                RenderTexture contrastTex = null;
                if (contrast > 0.001f)
                {
                    contrastTex = Temp(Screen.width, Screen.height);
                    RenderTexture.active = contrastTex;
                    GL.Clear(false, true, Color.white);
                    GUI.color = new Color(1f, 1f, 1f, contrast * 0.75f);
                    GUI.DrawTexture(full, src, ScaleMode.StretchToFill, true);
                }

                // ---- onto the screen ----
                RenderTexture.active = prevActive;
                GL.Clear(true, false, Color.black);

                if (ca > 0.001f)
                {
                    // Red drawn a little bigger than green, green a little bigger than blue: colors split towards the edges.
                    float k = ca * 0.012f;
                    GUI.color = Color.black;
                    GUI.DrawTexture(full, Texture2D.whiteTexture);
                    Blend(add, src, Scaled(full, 1f + 2f * k), new Color(1f, 0f, 0f, 1f));
                    Blend(add, src, Scaled(full, 1f + k), new Color(0f, 1f, 0f, 1f));
                    Blend(add, src, full, new Color(0f, 0f, 1f, 1f));
                }
                else
                {
                    GUI.color = Color.white;
                    GUI.DrawTexture(full, src, ScaleMode.StretchToFill, false);
                }

                if (contrastTex != null)
                {
                    float c = contrast * 0.75f;
                    Blend(mul, contrastTex, full, Color.white);
                    // Lift back by half the strength: mid-grey stays where it was, darks go darker, brights brighter.
                    Blend(add, src, full, Grey(c * 0.5f));
                }

                if (soft != null && tilt > 0.001f) TiltShift(soft, tilt, Mathf.Clamp01(v.TiltFocus.Value), W, H);

                if (soft != null && glow > 0.001f)
                {
                    GUI.color = new Color(1f, 1f, 1f, glow * 0.5f);
                    GUI.DrawTexture(full, soft, ScaleMode.StretchToFill, true);
                    if (scr != null) Blend(scr, soft, full, Grey(glow * 0.35f));
                }

                if (bloomTex != null && bloom > 0.001f)
                {
                    var tint = Dev.Hex(v.BloomTint.Value) * (bloom * 0.55f);
                    tint.a = 1f;
                    if (scr != null) Blend(scr, bloomTex, full, tint);
                    else
                    {
                        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(bloom * 0.5f));
                        GUI.DrawTexture(full, bloomTex, ScaleMode.StretchToFill, true);
                    }
                }

                if (streakTex != null)
                {
                    var tint = Dev.Hex(v.StreakTint.Value) * (streaks * 1.4f);
                    tint.a = 1f;
                    Blend(scr, streakTex, full, tint);
                }

                if (dirtRt != null) Blend(scr, dirtRt, full, Grey(dirt * 1.6f));
                return true;
            }
            catch (Exception e)
            {
                RenderTexture.active = prevActive;
                Fail("Post FX stopped: " + e.Message);
                return false;
            }
            finally
            {
                RenderTexture.active = prevActive;
                GUI.color = oldColor;
                foreach (var t in temps) RenderTexture.ReleaseTemporary(t);
                temps.Clear();
            }
        }

        // ---------- passes ----------

        /// <summary>Quarter-size soft blur: down to 1/16, then back up step by step so it stays smooth.</summary>
        private Texture SoftBlur(Texture src)
        {
            int w = Screen.width, h = Screen.height;
            var a = Temp(w / 2, h / 2);
            var b = Temp(w / 4, h / 4);
            var c = Temp(w / 8, h / 8);
            var d = Temp(w / 16, h / 16);
            Copy(src, a);
            Copy(a, b);
            Copy(b, c);
            Copy(c, d);
            Mix(d, c, 0.7f);
            Mix(c, b, 0.7f);
            return b;
        }

        private void Bloom(Texture src, bool wantStreaks, bool wantDirt, out Texture bloom, out Texture streaks, out Texture dirt)
        {
            int w = Screen.width, h = Screen.height;
            streaks = null;
            dirt = null;

            // Bright parts: multiply the half-size copy with itself. Each pass squares it (x², x⁴, x⁸).
            var bright = Temp(w / 2, h / 2);
            Copy(src, bright);
            int passes = mul == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(v.BloomThreshold.Value * 3f), 0, 3);
            for (int i = 0; i < passes; i++)
            {
                var copy = Temp(w / 2, h / 2);
                Copy(bright, copy);
                RenderTexture.active = bright;
                Blend(mul, copy, Full, Color.white);
            }

            // Anamorphic streaks: squeeze only sideways, then add the steps back up.
            if (wantStreaks && add != null)
            {
                var chain = new List<RenderTexture>();
                int sw = w / 4, sh = Mathf.Max(8, h / 6);
                var first = Temp(sw, sh);
                Copy(bright, first);
                chain.Add(first);
                while (sw > 16 && chain.Count < 6)
                {
                    sw /= 2;
                    var next = Temp(sw, sh);
                    Copy(chain[chain.Count - 1], next);
                    chain.Add(next);
                }
                for (int i = chain.Count - 1; i > 0; i--)
                {
                    RenderTexture.active = chain[i - 1];
                    Blend(add, chain[i], Full, Grey(0.85f));
                }
                streaks = chain[0];
            }

            // Bloom pyramid: halve down, then add each level back into the one above.
            int levels = 3 + Mathf.Clamp(Mathf.RoundToInt(v.BloomSize.Value * 4f), 0, 4);
            var down = new List<RenderTexture> { bright };
            for (int i = 1; i < levels; i++)
            {
                int lw = Mathf.Max(2, (w / 2) >> i), lh = Mathf.Max(2, (h / 2) >> i);
                var t = Temp(lw, lh);
                Copy(down[i - 1], t);
                down.Add(t);
                if (lw <= 4 || lh <= 4) break;
            }
            for (int i = down.Count - 1; i > 0; i--)
            {
                if (add != null)
                {
                    RenderTexture.active = down[i - 1];
                    Blend(add, down[i], Full, Grey(0.8f));
                }
                else Mix(down[i], down[i - 1], 0.5f);
            }
            bloom = down[0];

            // Lens dirt: the wide bloom, multiplied by dirt and bokeh.
            if (wantDirt && mul != null && down.Count > 1)
            {
                var d = Temp(w / 4, h / 4);
                Copy(down[1], d);
                RenderTexture.active = d;
                Blend(mul, DirtTex(), Full, Color.white);
                dirt = d;
            }
        }

        /// <summary>Blur above and below the focus band, in thin strips so the change is smooth.</summary>
        private static void TiltShift(Texture soft, float amount, float focus, float W, float H)
        {
            const int strips = 48;
            float sh = H / strips;
            for (int i = 0; i < strips; i++)
            {
                float y0 = i * sh, yc = (i + 0.5f) / strips;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.07f, 0.42f, Mathf.Abs(yc - focus))) * amount;
                if (a < 0.01f) continue;
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.DrawTextureWithTexCoords(new Rect(0, y0, W, sh + 1f), soft, new Rect(0f, 1f - (y0 + sh) / H, 1f, sh / H));
            }
        }

        // ---------- helpers ----------

        /// <summary>The whole screen in GUI coordinates; drawing it into any texture fills that texture.</summary>
        private static Rect Full => new Rect(0, 0, Screen.width, Screen.height);

        private static Color Grey(float g) => new Color(g, g, g, 1f);

        private static Rect Scaled(Rect r, float s)
        {
            float w = r.width * s, h = r.height * s;
            return new Rect(r.center.x - w / 2f, r.center.y - h / 2f, w, h);
        }

        private RenderTexture Temp(int w, int h)
        {
            var t = RenderTexture.GetTemporary(Mathf.Max(2, w), Mathf.Max(2, h), 0, Format());
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            temps.Add(t);
            return t;
        }

        /// <summary>Copies (and resizes, with bilinear filtering) a picture into a texture.</summary>
        private static void Copy(Texture from, RenderTexture to)
        {
            RenderTexture.active = to;
            GUI.color = Color.white;
            GUI.DrawTexture(Full, from, ScaleMode.StretchToFill, false);
        }

        /// <summary>Draws one picture over another texture with some transparency.</summary>
        private static void Mix(Texture from, RenderTexture to, float alpha)
        {
            RenderTexture.active = to;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(Full, from, ScaleMode.StretchToFill, true);
        }

        /// <summary>Draws a texture with one of the URP Unlit blend materials (add, multiply, screen) into the active target.</summary>
        private void Blend(Material m, Texture tex, Rect r, Color tint)
        {
            if (m == null) return;
            m.SetTexture(BaseMap, tex);
            m.SetTexture(MainTex, tex);
            m.SetColor(BaseColor, tint);
            Graphics.DrawTexture(r, tex, new Rect(0, 0, 1, 1), 0, 0, 0, 0, Color.white, m, pass);
        }

        // ---------- materials ----------

        private void Shaders()
        {
            if (add != null || shaderBroken || Time.unscaledTime < nextShaderTry) return;
            nextShaderTry = Time.unscaledTime + 5f;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null)
                foreach (var s in Resources.FindObjectsOfTypeAll<Shader>())
                    if (s != null && s.name == "Universal Render Pipeline/Unlit") { sh = s; break; }
            if (sh == null || !sh.isSupported)
            {
                shaderNote = "basic mode (URP Unlit not loaded yet)";
                return;
            }
            var a = Make(sh, BlendMode.One, BlendMode.One);
            pass = a.FindPass("Unlit");
            if (pass < 0) pass = 0;
            if (!shaderTested)
            {
                shaderTested = true;
                if (!Works(a))
                {
                    UnityEngine.Object.Destroy(a);
                    shaderBroken = true;
                    shaderNote = "basic mode (URP Unlit doesn't blend on this PC)";
                    Mod.Log?.LogWarning("Post FX: URP Unlit failed its self-test; bloom, streaks, dirt, contrast and aberration are off. Soft glow, tilt-shift, trails and supersampling still work.");
                    return;
                }
            }
            add = a;
            mul = Make(sh, BlendMode.DstColor, BlendMode.Zero);
            scr = Make(sh, BlendMode.OneMinusDstColor, BlendMode.One);
            shaderNote = "";
            Mod.Log?.LogInfo("Post FX: full effects ready.");
        }

        private static Material Make(Shader sh, BlendMode src, BlendMode dst)
        {
            var m = new Material(sh) { hideFlags = HideFlags.HideAndDontSave, name = "Post FX " + src + "/" + dst };
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_ZTest", (float)CompareFunction.Always);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetColor(BaseColor, Color.white);
            return m;
        }

        /// <summary>
        /// Once: adds a grey picture onto black in a tiny texture and reads it back. It must come out grey all over;
        /// anything else means the shader isn't drawing where (or what) it should, so it isn't used.
        /// </summary>
        private bool Works(Material m)
        {
            var prev = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32);
            var read = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.black);
                Blend(m, Texture2D.whiteTexture, Full, Grey(0.5f));
                read.ReadPixels(new Rect(0, 0, 8, 8), 0, 0, false);
                read.Apply(false);
                foreach (var p in read.GetPixels32())
                    if (p.r < 100 || p.r > 155 || Mathf.Abs(p.r - p.g) > 12 || Mathf.Abs(p.r - p.b) > 12) return false;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(read);
            }
        }

        /// <summary>A lens with some dust, smudges and soft bokeh rings on it.</summary>
        private Texture2D DirtTex()
        {
            if (dirtTex != null) return dirtTex;
            const int w = 320, h = 180;
            var f = new float[w * h];
            var rng = new System.Random(0x67747221);
            for (int i = 0; i < f.Length; i++) f[i] = 0.08f;
            void Blob(float cx, float cy, float r, float strength, bool ring)
            {
                int x0 = Mathf.Max(0, (int)(cx - r - 1)), x1 = Mathf.Min(w - 1, (int)(cx + r + 1));
                int y0 = Mathf.Max(0, (int)(cy - r - 1)), y1 = Mathf.Min(h - 1, (int)(cy + r + 1));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                    if (d >= 1f) continue;
                    float a = ring ? Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(d - 0.82f) / 0.18f) * 0.8f + (1f - d) * 0.25f : Mathf.SmoothStep(0f, 1f, 1f - d);
                    f[y * w + x] += a * strength;
                }
            }
            for (int i = 0; i < 26; i++) Blob(rng.Next(w), rng.Next(h), 6 + rng.Next(18), 0.25f + (float)rng.NextDouble() * 0.5f, rng.Next(3) == 0);
            for (int i = 0; i < 140; i++) Blob(rng.Next(w), rng.Next(h), 1 + rng.Next(3), 0.4f + (float)rng.NextDouble() * 0.6f, false);
            for (int i = 0; i < 5; i++)
            {
                // Smudges: soft diagonal wipes.
                float sx = rng.Next(w), sy = rng.Next(h), dx = (float)rng.NextDouble() * 2f - 1f, dy = (float)rng.NextDouble() * 0.6f - 0.3f;
                for (int s = 0; s < 40; s++) Blob(sx + dx * s * 2.5f, sy + dy * s * 2.5f, 10f, 0.03f, false);
            }
            dirtTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                float a = Mathf.Clamp01(f[i]);
                px[i] = new Color32((byte)(a * 255), (byte)(a * 245), (byte)(a * 230), 255);
            }
            dirtTex.SetPixels32(px);
            dirtTex.Apply(false, true);
            return dirtTex;
        }
    }
}
