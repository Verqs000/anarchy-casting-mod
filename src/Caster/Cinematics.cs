using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>
    /// The broadcast layer on top of the picture: cinematic letterbox bars, a lower-third card for the player you're
    /// spectating (name, team, speed, tagged), a tag feed ("A tagged B"), a cut transition when the camera moves on to
    /// someone else, and a LIVE bug with your event's name. All of it is drawn with IMGUI on cached textures: no
    /// allocations per frame beyond the strings that change.
    /// </summary>
    internal sealed class Cinematics
    {
        // Letterbox
        public bool Letterbox;
        public float LetterboxSize = 0.1f;
        private float letterboxNow;

        // Lower third
        public bool TargetCard = true;
        public bool CardSpeed = true;
        public float CardSize = 1f;

        // Tag feed
        public bool TagFeed = true;
        public bool FeedLeft;
        public float FeedSeconds = 5f;

        // Transition: 0 none, 1 flash, 2 dip to black
        public int Transition = 1;
        public static readonly string[] Transitions = { "None", "Flash", "Dip" };
        private float transitionAt = -10f;

        // LIVE bug
        public bool LiveBug;
        public string EventName = "";

        private sealed class FeedItem
        {
            public string Tagger, Runner;
            public Color TaggerColor, RunnerColor;
            public float At;
            // Text widths, measured once instead of every frame.
            public float TW = -1f, VW, RW;
        }

        /// <summary>A tag was seen: (tagger or null, runner). Session stats count these.</summary>
        public static event System.Action<CastPlayer, CastPlayer> Tagged;

        private readonly List<FeedItem> feed = new List<FeedItem>();
        private readonly Dictionary<int, bool> wasTagged = new Dictionary<int, bool>();
        private readonly List<int> gone = new List<int>();
        private int lastCount = -1;
        private float cardAt = -10f;
        private int cardActor = int.MinValue;

        private int built = -1;
        private Texture2D white;
        private GUIStyle panel, stripe, chip, nameStyle, subStyle, feedName, feedArrow, liveText, eventText, pillTag;

        public Cinematics()
        {
            CasterCamera.TargetChanged += OnTargetChanged;
        }

        private void OnTargetChanged(CastPlayer p)
        {
            transitionAt = Time.unscaledTime;
            cardAt = Time.unscaledTime;
            cardActor = p != null ? p.Actor : int.MinValue;
        }

        private static GUIStyle Box(int r, Texture2D tex)
        {
            var s = new GUIStyle(GUIStyle.none) { border = new RectOffset(r, r, r, r) };
            s.normal.background = tex;
            return s;
        }

        private static GUIStyle Text(int size, TextAnchor anchor, bool bold = true)
        {
            var s = new GUIStyle(Dev.Skin.label) { fontSize = size, alignment = anchor, richText = false, wordWrap = false, clipping = TextClipping.Clip };
            if (bold) Dev.Strong(s);
            s.normal.textColor = Color.white;
            s.margin = new RectOffset(0, 0, 0, 0);
            s.padding = new RectOffset(0, 0, 0, 0);
            return s;
        }

        private void Init()
        {
            if (built == Dev.Version && panel != null) return;
            built = Dev.Version;
            white = Texture2D.whiteTexture;
            panel = Box(12, Dev.VGradientTex(12, new Color(0.09f, 0.1f, 0.13f, 0.9f), new Color(0.03f, 0.035f, 0.05f, 0.92f), 64, 0, new Color(1f, 1f, 1f, 0.09f)));
            stripe = Box(4, Dev.RoundTex(4, Color.white, Color.clear));
            chip = Box(8, Dev.RoundTex(8, new Color(1f, 1f, 1f, 0.12f), Color.clear));
            pillTag = Box(8, Dev.RoundTex(8, Color.white, Color.clear));
            nameStyle = Text(22, TextAnchor.MiddleLeft);
            subStyle = Text(11, TextAnchor.MiddleLeft);
            feedName = Text(13, TextAnchor.MiddleLeft);
            feedArrow = Text(13, TextAnchor.MiddleCenter);
            liveText = Text(12, TextAnchor.MiddleLeft);
            eventText = Text(14, TextAnchor.MiddleLeft);
        }

        /// <summary>Main thread, every frame: watches for tags so the feed can show them.</summary>
        public void Tick()
        {
            var players = Roster.Players;
            // Joining a room (or a replay starting) shouldn't flood the feed with everyone already in lava.
            bool fresh = lastCount <= 0 && players.Count > 0;
            lastCount = players.Count;
            gone.Clear();
            foreach (var k in wasTagged.Keys) gone.Add(k);
            foreach (var p in players)
            {
                gone.Remove(p.Actor);
                bool before = wasTagged.TryGetValue(p.Actor, out bool b) && b;
                if (!fresh && p.Tagged && !before && wasTagged.ContainsKey(p.Actor)) AddTag(p, players);
                wasTagged[p.Actor] = p.Tagged;
            }
            foreach (var k in gone) wasTagged.Remove(k);
            float now = Time.unscaledTime;
            feed.RemoveAll(f => now - f.At > FeedSeconds + 0.5f);
            letterboxNow = Mathf.MoveTowards(letterboxNow, Letterbox ? LetterboxSize : 0f, Time.unscaledDeltaTime * 0.35f);
        }

        private void AddTag(CastPlayer runner, List<CastPlayer> players)
        {
            // Whoever already in lava is closest to them is the one who tagged them.
            CastPlayer tagger = null;
            float best = 4f;
            var at = runner.Body != null ? runner.Body.position : runner.Head != null ? runner.Head.position : Vector3.zero;
            foreach (var o in players)
            {
                if (o == runner || !o.Tagged || o.Head == null) continue;
                if (wasTagged.TryGetValue(o.Actor, out bool t) && !t) continue;
                float d = Vector3.Distance(at, o.Body != null ? o.Body.position : o.Head.position);
                if (d < best)
                {
                    best = d;
                    tagger = o;
                }
            }
            try { Tagged?.Invoke(tagger, runner); } catch { }
            feed.Add(new FeedItem
            {
                Tagger = tagger != null ? Str.Clean(tagger.Name).ToUpperInvariant() : "",
                TaggerColor = tagger != null ? tagger.Color : Color.white,
                Runner = Str.Clean(runner.Name).ToUpperInvariant(),
                RunnerColor = runner.Color,
                At = Time.unscaledTime
            });
            if (feed.Count > 6) feed.RemoveAt(0);
        }

        /// <summary>Drawn under the score bar and player list (the letterbox) ...</summary>
        public void DrawUnder()
        {
            if (Event.current.type != EventType.Repaint) return;
            Init();
            if (letterboxNow > 0.001f)
            {
                float h = Mathf.Round(Screen.height * letterboxNow);
                var old = GUI.color;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, h), white);
                GUI.DrawTexture(new Rect(0f, Screen.height - h, Screen.width, h), white);
                GUI.color = old;
            }
            DrawTransition();
        }

        /// <summary>... and over them (the card, the feed, the LIVE bug).</summary>
        public void DrawOver(CasterCamera cam, Overlays o)
        {
            if (Event.current.type != EventType.Repaint || o.HideAll) return;
            Init();
            if (LiveBug) DrawLive();
            if (TagFeed && feed.Count > 0) DrawFeed(o);
            if (TargetCard && cam.Following) DrawCard(cam, o);
        }

        private void DrawTransition()
        {
            float age = Time.unscaledTime - transitionAt;
            if (Transition == 0 || age < 0f || age > 0.45f) return;
            float a;
            Color c;
            if (Transition == 1)
            {
                a = Mathf.Clamp01(1f - age / 0.22f) * 0.55f;
                c = Color.white;
            }
            else
            {
                a = age < 0.12f ? age / 0.12f : Mathf.Clamp01(1f - (age - 0.12f) / 0.33f);
                c = Color.black;
            }
            if (a <= 0f) return;
            var old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, a);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = old;
        }

        private void DrawLive()
        {
            float y = 16f + Mathf.Round(Screen.height * letterboxNow);
            var r = new Rect(18f, y, 70f, 28f);
            string ev = Str.Clean(EventName ?? "").ToUpperInvariant();
            float evW = ev.Length > 0 ? eventText.CalcSize(new GUIContent(ev)).x + 22f : 0f;
            panel.Draw(new Rect(r.x, r.y, r.width + evW, r.height), false, false, false, false);
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            Dev.SoftDot(new Rect(r.x + 4f, r.y + 4f, 20f, 20f), new Color(1f, 0.2f, 0.25f, 0.5f * pulse));
            Dev.Dot(new Rect(r.x + 10f, r.y + 10f, 8f, 8f), new Color(1f, 0.27f, 0.3f, 1f));
            GUI.Label(new Rect(r.x + 26f, r.y, 40f, r.height), "LIVE", liveText);
            if (ev.Length > 0)
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(r.xMax - 4f, r.y + 6f, 1f, r.height - 12f), white);
                GUI.color = old;
                GUI.Label(new Rect(r.xMax + 8f, r.y, evW, r.height), ev, eventText);
            }
        }

        private void DrawFeed(Overlays o)
        {
            float now = Time.unscaledTime;
            float y = 74f + Mathf.Round(Screen.height * letterboxNow);
            var old = GUI.color;
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                var f = feed[i];
                float age = now - f.At;
                if (age > FeedSeconds + 0.5f) continue;
                float a = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((FeedSeconds + 0.5f - age) / 0.5f);
                float slide = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.25f))) * 30f * (FeedLeft ? -1f : 1f);
                string verb = f.Tagger.Length > 0 ? "TAGGED" : "IS IT";
                if (f.TW < 0f)
                {
                    feedArrow.fontSize = 10;
                    f.TW = f.Tagger.Length > 0 ? feedName.CalcSize(new GUIContent(f.Tagger)).x : 0f;
                    f.VW = feedArrow.CalcSize(new GUIContent(verb)).x + 16f;
                    f.RW = feedName.CalcSize(new GUIContent(f.Runner)).x;
                }
                float tw = f.TW, vw = f.VW, rw = f.RW;
                float w = 24f + (tw > 0 ? tw + 18f : 0f) + vw + rw + 18f + 14f;
                float x = FeedLeft ? 18f : Screen.width - w - 18f;
                var r = new Rect(x + slide, y, w, 30f);
                GUI.color = new Color(1f, 1f, 1f, a * old.a);
                panel.Draw(r, false, false, false, false);
                float cx = r.x + 12f;
                if (tw > 0f)
                {
                    Dev.Dot(new Rect(cx, r.y + 11f, 8f, 8f), new Color(f.TaggerColor.r, f.TaggerColor.g, f.TaggerColor.b, a));
                    GUI.Label(new Rect(cx + 14f, r.y, tw + 2f, r.height), f.Tagger, feedName);
                    cx += tw + 18f;
                }
                var lava = new Color(1f, 0.45f, 0.18f, a);
                GUI.backgroundColor = lava;
                pillTag.Draw(new Rect(cx + 4f, r.y + 7f, vw - 6f, 16f), false, false, false, false);
                GUI.backgroundColor = Color.white;
                var vs = feedArrow.normal.textColor;
                feedArrow.fontSize = 10;
                GUI.Label(new Rect(cx + 4f, r.y + 7f, vw - 6f, 16f), verb, feedArrow);
                cx += vw + 4f;
                Dev.Dot(new Rect(cx, r.y + 11f, 8f, 8f), new Color(f.RunnerColor.r, f.RunnerColor.g, f.RunnerColor.b, a));
                GUI.Label(new Rect(cx + 14f, r.y, rw + 2f, r.height), f.Runner, feedName);
                y += 36f;
            }
            GUI.color = old;
        }

        private void DrawCard(CasterCamera cam, Overlays o)
        {
            var p = cam.TargetPlayer;
            if (p == null) return;
            float k = Mathf.Clamp(CardSize, 0.6f, 1.6f);
            float age = Time.unscaledTime - (p.Actor == cardActor ? cardAt : -10f);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.35f));
            float w = 340f * k, h = 62f * k;
            float bottom = Screen.height - 26f - Mathf.Round(Screen.height * letterboxNow);
            // Above a score bar at the bottom of the screen.
            if (o.ScoreBar && o.ScoreBarBottom) bottom -= 110f * o.ScoreBarSize;
            var r = new Rect((Screen.width - w) / 2f, bottom - h + (1f - t) * 18f, w, h);

            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, t * old.a);
            if (Dev.GlowOn) Dev.Glow(r, p.Team > 0 ? p.TeamColor : p.Color, 0.28f * t);
            panel.Draw(r, false, false, false, false);
            var accent = p.Team > 0 ? p.TeamColor : p.Color;
            GUI.backgroundColor = new Color(accent.r, accent.g, accent.b, 1f);
            stripe.Draw(new Rect(r.x + 8f * k, r.y + 9f * k, 5f * k, h - 18f * k), false, false, false, false);
            GUI.backgroundColor = Color.white;

            nameStyle.fontSize = Mathf.RoundToInt(22 * k);
            subStyle.fontSize = Mathf.RoundToInt(11 * k);
            string name = Str.Clean(p.Name).ToUpperInvariant();
            float left = r.x + 24f * k;

            // Right side: the TAGGED pill and the speed.
            float right = r.xMax - 14f * k;
            if (p.Tagged)
            {
                float pw = 64f * k;
                GUI.backgroundColor = new Color(1f, 0.45f, 0.18f, 1f);
                pillTag.Draw(new Rect(right - pw, r.y + (h - 20f * k) / 2f, pw, 20f * k), false, false, false, false);
                GUI.backgroundColor = Color.white;
                feedArrow.fontSize = Mathf.RoundToInt(10 * k);
                GUI.Label(new Rect(right - pw, r.y + (h - 20f * k) / 2f, pw, 20f * k), "TAGGED", feedArrow);
                right -= pw + 10f * k;
            }
            if (CardSpeed)
            {
                string sp = cam.TargetSpeed.ToString("0.0", CultureInfo.InvariantCulture);
                var bigSpeed = nameStyle;
                float sw = bigSpeed.CalcSize(new GUIContent(sp)).x;
                GUI.Label(new Rect(right - sw, r.y + 6f * k, sw + 2f, h * 0.6f), sp, bigSpeed);
                subStyle.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
                subStyle.alignment = TextAnchor.MiddleRight;
                GUI.Label(new Rect(right - 60f * k, r.y + h * 0.58f, 60f * k, h * 0.3f), "M/S", subStyle);
                subStyle.alignment = TextAnchor.MiddleLeft;
                // A speed bar along the bottom edge.
                float frac = Mathf.Clamp01(cam.TargetSpeed / 12f);
                GUI.color = new Color(1f, 1f, 1f, 0.1f * t);
                GUI.DrawTexture(new Rect(r.x + 24f * k, r.yMax - 6f * k, w - 38f * k, 2f * k), white);
                GUI.color = new Color(accent.r, accent.g, accent.b, t);
                GUI.DrawTexture(new Rect(r.x + 24f * k, r.yMax - 6f * k, (w - 38f * k) * frac, 2f * k), white);
                GUI.color = new Color(1f, 1f, 1f, t * old.a);
                right -= sw + 14f * k;
            }

            GUI.Label(new Rect(left, r.y + 6f * k, right - left, h * 0.6f), name, nameStyle);
            subStyle.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
            string sub = (cam.Mode == CamMode.Orbit ? "ORBIT" : "SPECTATING") +
                         (p.Team > 0 && !string.IsNullOrEmpty(p.TeamName) ? "  ·  " + Str.Clean(p.TeamName).ToUpperInvariant() : "") +
                         (p.Index >= 0 ? "  ·  #" + p.Index.ToString(CultureInfo.InvariantCulture) : "");
            GUI.Label(new Rect(left, r.y + h * 0.56f, right - left, h * 0.3f), sub, subStyle);
            GUI.color = old;
        }
    }
}
