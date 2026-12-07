using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>
    /// The "Pro" score bar: a slanted midnight-navy bar with each team's
    /// color washing in from its end, a slanted score tile in each team's color, and in the middle the clock on the
    /// red-to-magenta block, with a tab under it for the time to beat (or the round's state, the same line the
    /// Classic and Band bars show). The crest sits on the left end.
    ///
    ///   [crest] /▌ TEAM A          [ 3 ] [  02:31  ] [ 1 ]          TEAM B ▐/
    ///                                     \ 01:58 /
    ///
    /// Everything is sized from the bar's height. Shapes are drawn into textures at their exact pixel size (and
    /// remade only when the size changes), so slanted edges stay crisp at any Size.
    /// </summary>
    internal static class ScoreBarPro
    {
        private const float BarHeight = 46f;
        // In bar heights.
        private const float HalfWidth = 6.7f, TileW = 1.3f, CenterHalf = 1.5f, TileGap = 0.12f, Slant = 0.32f;

        private static readonly Color DefaultA = new Color(0.25f, 0.42f, 1f);
        private static readonly Color DefaultB = new Color(1f, 0.19f, 0.37f);
        private static readonly Color White = new Color(0.97f, 0.97f, 0.98f);
        private static readonly Color Navy = new Color(0.035f, 0.043f, 0.09f, 0.9f);
        private static readonly Color GoodTint = new Color(0.45f, 0.95f, 0.66f);
        private static readonly Color WarnTint = new Color(1f, 0.85f, 0.42f);
        private static readonly Color BadTint = new Color(1f, 0.5f, 0.56f);

        private static readonly Dictionary<string, Texture2D> shapes = new Dictionary<string, Texture2D>();
        private static GUIStyle nameStyle, scoreStyle, clockStyle, belowStyle, tagStyle;

        /// <summary>The bar's size on screen at this scale, including the tab under the clock.</summary>
        public static Vector2 Measure(float scale)
        {
            float h = BarHeight * scale;
            return new Vector2(h * HalfWidth * 2f, h * 1.62f);
        }

        /// <summary>Draws the bar centered across the screen, its top edge at <paramref name="top"/>.</summary>
        public static void Draw(ScoreView v, float scale, float top)
        {
            Init();
            float h = Mathf.Round(BarHeight * scale);
            float cx = Mathf.Round(Screen.width / 2f);
            float half = Mathf.Round(h * HalfWidth), slant = Mathf.Round(h * Slant);
            var colorA = Solid(v.ColorA ?? DefaultA);
            var colorB = Solid(v.ColorB ?? DefaultB);

            // The bar, then each team's color washing in from its end.
            var bar = new Rect(cx - half, top, half * 2f, h);
            Paint(bar, Shape("bar", bar, slant, (x, y, w, hh) => Color.Lerp(Navy, new Color(0.09f, 0.1f, 0.18f, 0.92f), y / hh), new Color(0.64f, 0.68f, 0.85f, 0.22f)), Color.white);
            float washW = Mathf.Round(half * 0.82f);
            Paint(new Rect(bar.x, top, washW, h), Shape("washL", new Rect(0, 0, washW, h), slant, (x, y, w, hh) => new Color(1f, 1f, 1f, 0.55f * Mathf.Pow(1f - x / w, 1.6f)), default, rightStraight: true), colorA);
            Paint(new Rect(bar.xMax - washW, top, washW, h), Shape("washR", new Rect(0, 0, washW, h), slant, (x, y, w, hh) => new Color(1f, 1f, 1f, 0.55f * Mathf.Pow(x / w, 1.6f)), default, leftStraight: true), colorB);
            // A solid team stripe on each end.
            float stripe = Mathf.Round(h * 0.16f);
            Paint(new Rect(bar.x, top, slant + stripe, h), Shape("stripe", new Rect(0, 0, slant + stripe, h), slant, (x, y, w, hh) => Color.white), colorA);
            Paint(new Rect(bar.xMax - slant - stripe, top, slant + stripe, h), Shape("stripe", new Rect(0, 0, slant + stripe, h), slant, (x, y, w, hh) => Color.white), colorB);

            // The score tiles, in each team's color, either side of the clock.
            float tileW = Mathf.Round(h * TileW), centerHalf = Mathf.Round(h * CenterHalf), gap = Mathf.Round(h * TileGap);
            var tileA = new Rect(cx - centerHalf - gap - tileW, top, tileW, h);
            var tileB = new Rect(cx + centerHalf + gap, top, tileW, h);
            var tileTex = Shape("tile", tileA, slant, (x, y, w, hh) => Color.Lerp(new Color(0.78f, 0.78f, 0.8f), Color.white, y / hh));
            Paint(tileA, tileTex, colorA);
            Paint(tileB, tileTex, colorB);
            scoreStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(h * 0.66f));
            Text(tileA, Math.Max(0, v.PointsA).ToString(CultureInfo.InvariantCulture), scoreStyle, OnColor(colorA));
            Text(tileB, Math.Max(0, v.PointsB).ToString(CultureInfo.InvariantCulture), scoreStyle, OnColor(colorB));

            // The clock on the block (a little taller than the bar), and the tab under it.
            float lift = Mathf.Round(h * 0.08f);
            var center = new Rect(cx - centerHalf, top - lift, centerHalf * 2f, h + lift * 2f);
            Paint(center, Shape("center", center, slant, (x, y, w, hh) => Color.Lerp(Brand.Magenta, Brand.Red, Mathf.Clamp01(0.25f + 0.75f * (x / w) * 0.6f + 0.4f * (y / hh))), new Color(1f, 1f, 1f, 0.18f)), Color.white);
            clockStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(h * 0.6f));
            Text(center, Mmss(v.Time), clockStyle, v.Paused ? new Color(1f, 0.86f, 0.88f) : White);

            string below = Below(v, out var belowColor);
            float tabW = Mathf.Round(centerHalf * 1.6f), tabH = Mathf.Round(h * 0.5f);
            var tab = new Rect(cx - tabW / 2f, center.yMax - 1f, tabW, tabH);
            Paint(tab, Shape("tab", tab, -Mathf.Round(slant * 0.6f), (x, y, w, hh) => Navy, new Color(0.64f, 0.68f, 0.85f, 0.22f)), Color.white);
            belowStyle.fontSize = Mathf.Max(6, Mathf.RoundToInt(h * 0.3f));
            Text(tab, below, belowStyle, belowColor);

            // Team names, between the end stripe and the score tile, shrinking to fit.
            float nameLeftA = bar.x + slant + stripe + h * 0.35f;
            float nameRightB = bar.xMax - slant - stripe - h * 0.35f;
            TeamName(new Rect(nameLeftA, top, tileA.x - nameLeftA - h * 0.3f, h), NameOf(v.NameA, "TEAM A", colorA), TextAnchor.MiddleLeft);
            TeamName(new Rect(tileB.xMax + h * 0.3f, top, nameRightB - tileB.xMax - h * 0.3f, h), NameOf(v.NameB, "TEAM B", colorB), TextAnchor.MiddleRight);
        }

        /// <summary>The line under the clock: the same as the Classic and Band bars show, in the same order.</summary>
        private static string Below(ScoreView v, out Color color)
        {
            color = White;
            var lap = ScoreView.CompareLap(v.Time, v.Lap, v.Margin);
            if (lap != LapState.None)
            {
                color = lap == LapState.Ahead ? GoodTint : lap == LapState.Close ? WarnTint : BadTint;
                return "BEAT " + Mmss(v.Lap);
            }
            if (!string.IsNullOrEmpty(v.Note)) return v.Note.ToUpperInvariant();
            if (v.Paused)
            {
                color = BadTint;
                return "PAUSED";
            }
            if (v.HeadStart && v.Running) return "HEAD START";
            if (v.Finished) return "FINAL";
            return "LAST " + Mmss(double.IsNaN(v.Last) ? 0.0 : v.Last);
        }

        private static string NameOf(string name, string defaultName, Color color)
        {
            string n = Str.Clean(name ?? "").Trim();
            if (n.Length == 0 || string.Equals(n, defaultName, StringComparison.OrdinalIgnoreCase))
                n = ColorCode.FromColor(color).Name;
            return n.ToUpperInvariant();
        }

        private static void TeamName(Rect r, string text, TextAnchor anchor)
        {
            if (r.width <= 4f) return;
            int size = Mathf.Max(7, Mathf.RoundToInt(r.height * 0.5f));
            nameStyle.fontSize = size;
            float w = nameStyle.CalcSize(new GUIContent(text)).x;
            if (w > r.width) nameStyle.fontSize = Mathf.Max(7, Mathf.FloorToInt(size * r.width / w));
            Text(r, text, nameStyle, White, anchor);
        }

        /// <summary>Minutes and seconds, like 01:05. A countdown (before the round starts) shows as -00:05.</summary>
        private static string Mmss(double t)
        {
            if (double.IsNaN(t) || double.IsInfinity(t)) t = 0;
            bool negative = t < 0;
            int total = negative ? (int)Math.Ceiling(-t) : (int)Math.Floor(t);
            total = Math.Min(total, 99 * 60 + 59);
            string s = (total / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (total % 60).ToString("00", CultureInfo.InvariantCulture);
            return negative && total > 0 ? "-" + s : s;
        }

        private static Color Solid(Color c) => new Color(c.r, c.g, c.b, 1f);

        /// <summary>White text, or near-black on a very light team color, so the score always reads.</summary>
        private static Color OnColor(Color c) => Dev.Lum(c) > 0.72f ? new Color(0.06f, 0.07f, 0.12f) : White;

        private static void Text(Rect r, string text, GUIStyle style, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            style.alignment = anchor;
            // A soft shadow so it reads on any team color.
            style.normal.textColor = new Color(0f, 0f, 0f, 0.35f * color.a);
            GUI.Label(new Rect(r.x + 1f, r.y + 1.5f, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        private static void Paint(Rect r, Texture2D tex, Color tint)
        {
            if (tex == null) return;
            var old = GUI.color;
            GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * old.a);
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        /// <summary>
        /// A parallelogram slanted like "/" on both ends (a negative slant leans the other way, like "\"), filled by
        /// <paramref name="fill"/> (x, y from the bottom-left, width, height), with an optional 1 px edge. Made at the
        /// rect's own pixel size and kept until that size changes.
        /// </summary>
        private static Texture2D Shape(string key, Rect r, float slant, Func<float, float, float, float, Color> fill, Color edge = default,
            bool leftStraight = false, bool rightStraight = false)
        {
            int w = Mathf.Max(4, Mathf.RoundToInt(r.width)), h = Mathf.Max(4, Mathf.RoundToInt(r.height));
            string id = key + ":" + w + "x" + h + ":" + slant.ToString(CultureInfo.InvariantCulture);
            if (shapes.TryGetValue(id, out var cached) && cached != null) return cached;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            float s = Mathf.Abs(slant);
            for (int y = 0; y < h; y++)
            {
                float t = (y + 0.5f) / h;
                // "/" : the left edge moves right going up; "\" : it moves left.
                float left = leftStraight ? 0f : slant >= 0 ? s * t : s * (1f - t);
                float right = rightStraight ? w : slant >= 0 ? w - s + s * t : w - s * t;
                for (int x = 0; x < w; x++)
                {
                    float cxp = x + 0.5f;
                    float a = Mathf.Clamp01(cxp - left + 0.5f) * Mathf.Clamp01(right - cxp + 0.5f);
                    if (a <= 0f) { px[y * w + x] = Color.clear; continue; }
                    var c = fill(cxp, y + 0.5f, w, h);
                    if (edge.a > 0f)
                    {
                        float d = Mathf.Min(Mathf.Min(cxp - left, right - cxp), Mathf.Min(y + 0.5f, h - y - 0.5f));
                        if (d < 1.2f) c = Color.Lerp(c, new Color(edge.r, edge.g, edge.b, Mathf.Max(c.a, edge.a)), edge.a * Mathf.Clamp01(1.2f - d) * 2f);
                    }
                    c.a *= a;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            if (shapes.Count > 40)
            {
                foreach (var old in shapes.Values) if (old != null) UnityEngine.Object.Destroy(old);
                shapes.Clear();
            }
            shapes[id] = tex;
            return tex;
        }

        private static void Init()
        {
            if (nameStyle != null) return;
            // Bahnschrift: Windows' sporty DIN-style font (the menus' Sport font). Shared copies (see Dev.SharedFont).
            var sport = Dev.SharedFont("Bahnschrift", "Segoe UI", "Arial");
            nameStyle = Style(sport, FontStyle.Bold);
            scoreStyle = Style(sport, FontStyle.Bold);
            clockStyle = Style(sport, FontStyle.Bold);
            belowStyle = Style(sport, FontStyle.Bold);
            tagStyle = Style(sport, FontStyle.Bold);
        }

        private static GUIStyle Style(Font font, FontStyle fontStyle) => new GUIStyle(GUIStyle.none)
        {
            font = font,
            fontStyle = fontStyle,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Overflow,
            richText = false,
            wordWrap = false
        };
    }
}
