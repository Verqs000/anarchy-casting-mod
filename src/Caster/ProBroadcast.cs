using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DevicularCaster
{
    /// <summary>Shared look for the Pro broadcast panels: one dark glass panel and cached text styles.</summary>
    internal static class ProStyle
    {
        private static int built = -1;
        public static GUIStyle Panel, Chip, Fill;

        public static void Init()
        {
            if (built == Dev.Version && Panel != null) return;
            built = Dev.Version;
            Panel = Box(12, Dev.VGradientTex(12, new Color(0.09f, 0.1f, 0.13f, 0.9f), new Color(0.03f, 0.035f, 0.05f, 0.93f), 64, 0, new Color(1f, 1f, 1f, 0.09f)));
            Chip = Box(8, Dev.RoundTex(8, new Color(1f, 1f, 1f, 0.1f), Color.clear));
            Fill = Box(8, Dev.RoundTex(8, Color.white, Color.clear));
        }

        private static GUIStyle Box(int r, Texture2D tex)
        {
            var s = new GUIStyle(GUIStyle.none) { border = new RectOffset(r, r, r, r) };
            s.normal.background = tex;
            return s;
        }

        public static GUIStyle Text(int size, TextAnchor anchor, bool bold = true)
        {
            var s = new GUIStyle(Dev.Skin.label) { fontSize = size, alignment = anchor, richText = false, wordWrap = false, clipping = TextClipping.Overflow };
            if (bold) Dev.Strong(s);
            s.normal.textColor = Color.white;
            s.margin = new RectOffset(0, 0, 0, 0);
            s.padding = new RectOffset(0, 0, 0, 0);
            return s;
        }

        public static void Draw(GUIStyle s, Rect r)
        {
            if (Event.current.type == EventType.Repaint) s.Draw(r, false, false, false, false);
        }
    }

    /// <summary>
    /// Picture-in-picture: a second, cheap camera in a rounded window in a corner. Chase cam shows the player chasing
    /// (or being chased by) the one you follow, from behind them; it can also hold a saved shot or follow the next player.
    /// It renders at the window's own size (never more than 640 wide), without shadows or post, and at half rate by
    /// default, and its camera only exists while the window is on.
    /// </summary>
    internal sealed class PipCam
    {
        public bool On;
        public int Subject;
        public static readonly string[] Subjects = { "Chase cam", "Saved shot 1", "Next player" };
        public int Corner = 1; // 0 top-left, 1 top-right, 2 bottom-left, 3 bottom-right
        public static readonly string[] Corners = { "Top left", "Top right", "Bottom left", "Bottom right" };
        public float Size = 0.26f;
        public bool HalfRate = true;

        private Camera pc;
        private GameObject go;
        private RenderTexture rt;
        private int frame;
        private Vector3 pos;
        private Quaternion rot = Quaternion.identity;
        private bool hasPose;
        private int lastSubjectActor = int.MinValue;
        private float alpha;
        private string label = "";
        private Color labelColor = Color.white;
        private GUIStyle labelStyle;
        private int styled = -1;
        private string measured;
        private float measuredW;

        public void LateUpdate(CasterCamera cam, bool hidden)
        {
            bool want = On && !hidden && cam.Ready && cam.Cam != null;
            if (!want)
            {
                alpha = Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime * 6f);
                if (alpha <= 0f) Release();
                else if (pc != null) pc.enabled = false;
                return;
            }
            if (!Place(cam, out var goalPos, out var goalRot, out int actor))
            {
                alpha = Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime * 6f);
                if (pc != null) pc.enabled = false;
                return;
            }
            Ensure(cam.Cam);
            if (pc == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (!hasPose || actor != lastSubjectActor)
            {
                pos = goalPos;
                rot = goalRot;
                hasPose = true;
                lastSubjectActor = actor;
            }
            else
            {
                pos = Vector3.Lerp(pos, goalPos, 1f - Mathf.Exp(-10f * dt));
                rot = Quaternion.Slerp(rot, goalRot, 1f - Mathf.Exp(-8f * dt));
            }
            pc.transform.SetPositionAndRotation(pos, rot);
            // Half rate: the window keeps its last picture on the frames it skips.
            frame++;
            pc.enabled = !HalfRate || (frame & 1) == 0;
            alpha = Mathf.MoveTowards(alpha, 1f, Time.unscaledDeltaTime * 5f);
        }

        private Rect Area()
        {
            float w = Mathf.Round(Screen.width * Mathf.Clamp(Size, 0.15f, 0.42f));
            float h = Mathf.Round(w * 9f / 16f);
            float m = 22f;
            float x = Corner == 0 || Corner == 2 ? m : Screen.width - w - m;
            float y = Corner < 2 ? m + 54f : Screen.height - h - m - 60f;
            return new Rect(x, y, w, h);
        }

        private void Ensure(Camera main)
        {
            var area = Area();
            int w = Mathf.Clamp(Mathf.RoundToInt(area.width), 160, 640);
            int h = Mathf.Max(90, Mathf.RoundToInt(w * 9f / 16f));
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null)
                {
                    if (pc != null) pc.targetTexture = null;
                    rt.Release();
                    Object.Destroy(rt);
                }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "CasterPro PiP", antiAliasing = 2 };
                rt.Create();
            }
            if (pc == null)
            {
                go = new GameObject("CasterPro PiP");
                Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                pc = go.AddComponent<Camera>();
                pc.CopyFrom(main);
                pc.fieldOfView = 75f;
                pc.nearClipPlane = 0.05f;
                pc.farClipPlane = Mathf.Min(main.farClipPlane, 400f);
                pc.depth = main.depth - 2f;
                try
                {
                    var data = pc.GetUniversalAdditionalCameraData();
                    data.renderShadows = false;
                    data.renderPostProcessing = false;
                    data.antialiasing = AntialiasingMode.None;
                    data.requiresDepthTexture = false;
                    data.requiresColorTexture = false;
                }
                catch { }
                hasPose = false;
            }
            pc.targetTexture = rt;
        }

        public void Release()
        {
            if (go != null) Object.Destroy(go);
            go = null;
            pc = null;
            if (rt != null)
            {
                rt.Release();
                Object.Destroy(rt);
            }
            rt = null;
            hasPose = false;
            alpha = 0f;
        }

        private static Vector3 At(CastPlayer p) => p.Body != null ? p.Body.position : p.Head.position;

        private int labelActor = int.MinValue;
        private float nextLabel;

        /// <summary>The label text is rebuilt 4 times a second (or when the subject changes), not every frame.</summary>
        private bool Relabel(int actor)
        {
            if (actor == labelActor && Time.unscaledTime < nextLabel) return false;
            labelActor = actor;
            nextLabel = Time.unscaledTime + 0.25f;
            return true;
        }

        /// <summary>Where the window's camera goes, and what its label says.</summary>
        private bool Place(CasterCamera cam, out Vector3 goalPos, out Quaternion goalRot, out int actor)
        {
            goalPos = default;
            goalRot = Quaternion.identity;
            actor = int.MinValue;
            var players = Roster.Players;
            if (Subject == 1)
            {
                if (!cam.ShotSet[0]) return false;
                goalPos = cam.ShotPos[0];
                goalRot = Quaternion.Euler(cam.ShotRot[0].x, cam.ShotRot[0].y, 0f);
                actor = -2;
                if (Relabel(-2)) label = "WIDE";
                labelColor = Dev.Info;
                return true;
            }
            var target = cam.TargetPlayer;
            if (Subject == 0)
            {
                // The chase: the nearest player on the other side of the tag from the one you follow.
                if (target == null || target.Head == null) return false;
                CastPlayer other = null;
                float best = 25f;
                var tp = At(target);
                foreach (var p in players)
                {
                    if (p == target || p.Head == null || p.Tagged == target.Tagged) continue;
                    float d = Vector3.Distance(tp, At(p));
                    if (d < best)
                    {
                        best = d;
                        other = p;
                    }
                }
                if (other == null) return false;
                // Over the shoulder of the other player, looking at the one you follow.
                var op = At(other);
                var dir = tp - op;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-3f) dir = other.Head.forward;
                dir.Normalize();
                float s = Mathf.Max(0.3f, other.Scale);
                goalPos = op - dir * (1.4f * s) + Vector3.up * (0.75f * s) + Vector3.Cross(Vector3.up, dir) * (0.3f * s);
                var look = tp + Vector3.up * (0.25f * target.Scale) - goalPos;
                goalRot = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : dir, Vector3.up);
                actor = other.Actor;
                if (Relabel(other.Actor)) label = (other.Tagged ? "CHASER  ·  " : "RUNNER  ·  ") + Str.Clean(other.Name).ToUpperInvariant() + "  ·  " + best.ToString("0.0", CultureInfo.InvariantCulture) + " M";
                labelColor = other.Tagged ? new Color(1f, 0.45f, 0.18f) : other.Color;
                return true;
            }
            // Next player: the one after the player you follow, from behind their head.
            var ordered = Roster.Ordered;
            if (ordered.Count < 2) return false;
            int at = target == null ? -1 : ordered.IndexOf(target);
            CastPlayer next = null;
            for (int k = 1; k <= ordered.Count; k++)
            {
                var c = ordered[(at + k + ordered.Count) % ordered.Count];
                if (c != target && c.Head != null && !c.IsLocal)
                {
                    next = c;
                    break;
                }
            }
            if (next == null) return false;
            var head = next.Head;
            float sc = Mathf.Max(0.3f, next.Scale);
            goalPos = head.position + (head.forward * -1.6f + Vector3.up * 0.35f) * sc;
            goalRot = Quaternion.LookRotation(head.forward * 1.6f + Vector3.up * -0.15f, Vector3.up);
            actor = next.Actor;
            if (Relabel(next.Actor)) label = Str.Clean(next.Name).ToUpperInvariant() + (next.Tagged ? "  ·  TAGGED" : "");
            labelColor = next.Team > 0 ? next.TeamColor : next.Color;
            return true;
        }

        public void Draw()
        {
            if (alpha <= 0.001f || rt == null || Event.current.type != EventType.Repaint) return;
            ProStyle.Init();
            if (styled != Dev.Version || labelStyle == null)
            {
                styled = Dev.Version;
                labelStyle = ProStyle.Text(11, TextAnchor.MiddleLeft);
            }
            var r = Area();
            float e = Mathf.SmoothStep(0f, 1f, alpha);
            r.y += (1f - e) * 12f;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, e);
            if (Dev.GlowOn) Dev.Glow(r, labelColor, 0.2f * e);
            // The picture, with rounded corners, then a hairline frame.
            GUI.DrawTexture(r, rt, ScaleMode.ScaleAndCrop, false, 0f, new Color(1f, 1f, 1f, e), 0f, 12f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, 0.14f * e), 1.5f, 12f);
            // Label chip, inside the top-left corner.
            if (!ReferenceEquals(label, measured))
            {
                measured = label;
                measuredW = labelStyle.CalcSize(new GUIContent(label)).x;
            }
            var size = new Vector2(measuredW, 22f);
            var chip = new Rect(r.x + 10f, r.y + 10f, size.x + 30f, 22f);
            ProStyle.Draw(ProStyle.Panel, chip);
            Dev.Dot(new Rect(chip.x + 9f, chip.y + 7f, 8f, 8f), new Color(labelColor.r, labelColor.g, labelColor.b, e));
            GUI.Label(new Rect(chip.x + 22f, chip.y, size.x + 4f, chip.height), label, labelStyle);
            GUI.color = old;
        }
    }

    /// <summary>
    /// Session stats: tags, times caught, top speed, distance and the longest run without being tagged, for every
    /// player seen this session. Shown as a leaderboard (F9). Sorted twice a second, never per frame.
    /// </summary>
    internal sealed class SessionStats
    {
        public bool Board;
        public int Rows = 8;

        public sealed class Stat
        {
            public int Actor;
            public string Name;
            public Color Color;
            public int Tags, Caught;
            public float Top, Distance, Best, RunStart = -1f, Speed;
            public Vector3 Last;
            public bool Has;

            public float BestNow => RunStart >= 0f ? Mathf.Max(Best, Time.unscaledTime - RunStart) : Best;
        }

        private readonly Dictionary<int, Stat> stats = new Dictionary<int, Stat>();
        private readonly List<Stat> sorted = new List<Stat>();
        private float nextSort, alpha;
        private int built = -1;
        private GUIStyle title, head, cell, cellRight, rank;

        public SessionStats()
        {
            Cinematics.Tagged += OnTagged;
        }

        public Stat Of(int actor) => stats.TryGetValue(actor, out var s) ? s : null;

        public int Count => stats.Count;

        public void Reset()
        {
            stats.Clear();
            sorted.Clear();
        }

        private Stat Get(CastPlayer p)
        {
            if (!stats.TryGetValue(p.Actor, out var s))
            {
                s = new Stat { Actor = p.Actor };
                stats[p.Actor] = s;
            }
            s.Name = Str.Clean(p.Name);
            s.Color = p.Team > 0 ? p.TeamColor : p.Color;
            return s;
        }

        private void OnTagged(CastPlayer tagger, CastPlayer runner)
        {
            if (Roster.Replaying) return;
            if (tagger != null) Get(tagger).Tags++;
            if (runner != null) Get(runner).Caught++;
        }

        public void Tick()
        {
            if (Roster.Replaying) return;
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            foreach (var p in Roster.Players)
            {
                if (p.Head == null || p.Ghost) continue;
                var s = Get(p);
                var pos = p.Body != null ? p.Body.position : p.Head.position;
                if (s.Has && dt > 1e-4f)
                {
                    float d = Vector3.Distance(pos, s.Last);
                    // Teleports (respawns, map changes) aren't movement.
                    if (d < 3f)
                    {
                        s.Distance += d;
                        s.Speed = Mathf.Lerp(s.Speed, d / dt, 1f - Mathf.Exp(-5f * dt));
                        if (s.Speed > s.Top && s.Speed < 40f) s.Top = s.Speed;
                    }
                }
                s.Last = pos;
                s.Has = true;
                if (!p.Tagged && s.RunStart < 0f) s.RunStart = now;
                else if (p.Tagged && s.RunStart >= 0f)
                {
                    s.Best = Mathf.Max(s.Best, now - s.RunStart);
                    s.RunStart = -1f;
                }
            }
            if (Board && now >= nextSort)
            {
                nextSort = now + 0.5f;
                sorted.Clear();
                sorted.AddRange(stats.Values);
                sorted.Sort((a, b) =>
                {
                    int c = b.Tags.CompareTo(a.Tags);
                    return c != 0 ? c : b.BestNow.CompareTo(a.BestNow);
                });
            }
            alpha = Mathf.MoveTowards(alpha, Board ? 1f : 0f, dt * 5f);
        }

        private static string Clock(float secs)
        {
            int s = Mathf.FloorToInt(secs);
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        public void Draw(bool hidden)
        {
            if (alpha <= 0.001f || hidden || Event.current.type != EventType.Repaint) return;
            ProStyle.Init();
            if (built != Dev.Version || title == null)
            {
                built = Dev.Version;
                title = ProStyle.Text(15, TextAnchor.MiddleLeft);
                head = ProStyle.Text(10, TextAnchor.MiddleRight);
                head.normal.textColor = new Color(1f, 1f, 1f, 0.45f);
                cell = ProStyle.Text(13, TextAnchor.MiddleLeft);
                cellRight = ProStyle.Text(13, TextAnchor.MiddleRight);
                rank = ProStyle.Text(12, TextAnchor.MiddleCenter);
            }
            int rows = Mathf.Min(Mathf.Clamp(Rows, 3, 12), sorted.Count);
            float rowH = 30f, w = 470f;
            float h = 58f + Mathf.Max(1, rows) * rowH + 12f;
            float e = Mathf.SmoothStep(0f, 1f, alpha);
            var r = new Rect(28f - (1f - e) * 24f, (Screen.height - h) / 2f, w, h);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, e);
            if (Dev.GlowOn) Dev.Glow(r, Dev.AccentTop, 0.18f * e);
            ProStyle.Draw(ProStyle.Panel, r);
            // Accent bar along the top edge.
            GUI.color = new Color(Dev.AccentTop.r, Dev.AccentTop.g, Dev.AccentTop.b, e);
            GUI.DrawTexture(new Rect(r.x + 18f, r.y + 14f, 4f, 18f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, e);
            GUI.Label(new Rect(r.x + 30f, r.y + 12f, 260f, 22f), "SESSION LEADERS", title);

            float cTags = r.xMax - 248f, cCaught = r.xMax - 184f, cTop = r.xMax - 112f, cRun = r.xMax - 22f;
            GUI.Label(new Rect(cTags - 50f, r.y + 38f, 50f, 14f), "TAGS", head);
            GUI.Label(new Rect(cCaught - 60f, r.y + 38f, 60f, 14f), "CAUGHT", head);
            GUI.Label(new Rect(cTop - 70f, r.y + 38f, 70f, 14f), "TOP M/S", head);
            GUI.Label(new Rect(cRun - 80f, r.y + 38f, 80f, 14f), "BEST RUN", head);

            if (rows == 0)
            {
                cell.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
                GUI.Label(new Rect(r.x + 30f, r.y + 58f, w - 60f, rowH), "Nobody yet. Join a room.", cell);
                cell.normal.textColor = Color.white;
            }
            var ci = CultureInfo.InvariantCulture;
            for (int i = 0; i < rows; i++)
            {
                var s = sorted[i];
                float y = r.y + 58f + i * rowH;
                // Each row slides in a beat after the one above.
                float re = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(alpha * 1.6f - i * 0.08f));
                GUI.color = new Color(1f, 1f, 1f, re * e);
                if ((i & 1) == 0)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.035f * re * e);
                    GUI.DrawTexture(new Rect(r.x + 12f, y + 2f, w - 24f, rowH - 4f), Texture2D.whiteTexture);
                    GUI.color = new Color(1f, 1f, 1f, re * e);
                }
                Color medal = i == 0 ? new Color(1f, 0.82f, 0.3f) : i == 1 ? new Color(0.8f, 0.85f, 0.92f) : i == 2 ? new Color(0.86f, 0.55f, 0.32f) : new Color(1f, 1f, 1f, 0.35f);
                rank.normal.textColor = medal;
                GUI.Label(new Rect(r.x + 14f, y, 26f, rowH), (i + 1).ToString(ci), rank);
                Dev.Dot(new Rect(r.x + 46f, y + 11f, 8f, 8f), new Color(s.Color.r, s.Color.g, s.Color.b, re * e));
                GUI.Label(new Rect(r.x + 60f, y, cTags - r.x - 120f, rowH), s.Name.ToUpperInvariant(), cell);
                GUI.Label(new Rect(cTags - 50f, y, 50f, rowH), s.Tags.ToString(ci), cellRight);
                GUI.Label(new Rect(cCaught - 60f, y, 60f, rowH), s.Caught.ToString(ci), cellRight);
                GUI.Label(new Rect(cTop - 70f, y, 70f, rowH), s.Top.ToString("0.0", ci), cellRight);
                GUI.Label(new Rect(cRun - 80f, y, 80f, rowH), Clock(s.BestNow), cellRight);
            }
            GUI.color = old;
        }
    }

    /// <summary>
    /// Full-screen scene cards for the stream: Starting Soon, Be Right Back, Intermission, Thanks for Watching or your
    /// own title, with an optional countdown. Drawn over the live picture (dimmed), with slow drifting light. F10.
    /// </summary>
    internal sealed class SceneCards
    {
        public bool Showing { get; private set; }
        public int Kind;
        public static readonly string[] Kinds = { "Starting Soon", "Be Right Back", "Intermission", "Thanks for Watching", "Custom" };
        public string CustomTitle = "";
        public string Subtitle = "";
        public bool Countdown = true;
        public float Minutes = 5f;
        public float Dim = 0.82f;

        private float endAt, alpha;
        private int built = -1;
        private GUIStyle titleStyle, subStyle, clockStyle, smallStyle;
        private Texture2D shade;

        public void Toggle()
        {
            if (Showing) Hide();
            else Show();
        }

        public void Show()
        {
            Showing = true;
            endAt = Time.unscaledTime + Mathf.Max(0f, Minutes) * 60f;
        }

        public void Hide() => Showing = false;

        public string Title => Kind == Kinds.Length - 1 ? (string.IsNullOrEmpty(CustomTitle) ? "Stand By" : CustomTitle) : Kinds[Mathf.Clamp(Kind, 0, Kinds.Length - 1)];

        public void Tick() => alpha = Mathf.MoveTowards(alpha, Showing ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);

        public void Draw(string eventName)
        {
            if (alpha <= 0.001f || Event.current.type != EventType.Repaint) return;
            float k = Screen.height / 1080f;
            if (built != Dev.Version || titleStyle == null || Mathf.Abs(titleStyle.fontSize - Mathf.RoundToInt(92 * k)) > 0)
            {
                built = Dev.Version;
                titleStyle = ProStyle.Text(Mathf.RoundToInt(92 * k), TextAnchor.MiddleCenter);
                subStyle = ProStyle.Text(Mathf.RoundToInt(26 * k), TextAnchor.MiddleCenter, false);
                subStyle.normal.textColor = new Color(1f, 1f, 1f, 0.65f);
                clockStyle = ProStyle.Text(Mathf.RoundToInt(64 * k), TextAnchor.MiddleCenter);
                smallStyle = ProStyle.Text(Mathf.RoundToInt(15 * k), TextAnchor.MiddleCenter);
                smallStyle.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
                if (shade == null) shade = Dev.VGradientTex(0, new Color(0.03f, 0.04f, 0.08f, 1f), new Color(0.01f, 0.01f, 0.02f, 1f), 64);
            }
            float e = Mathf.SmoothStep(0f, 1f, alpha);
            var full = new Rect(0f, 0f, Screen.width, Screen.height);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, e * Mathf.Clamp(Dim, 0.3f, 1f));
            GUI.DrawTexture(full, shade);

            // Two slow lights drifting behind the title, in the accent color.
            float t = Time.unscaledTime;
            var acc = Dev.AccentTop;
            float big = Screen.height * 1.1f;
            Dev.SoftDot(new Rect(Screen.width * (0.25f + 0.08f * Mathf.Sin(t * 0.13f)) - big / 2f, Screen.height * (0.35f + 0.06f * Mathf.Cos(t * 0.11f)) - big / 2f, big, big), new Color(acc.r, acc.g, acc.b, 0.22f * e));
            Dev.SoftDot(new Rect(Screen.width * (0.75f + 0.07f * Mathf.Cos(t * 0.09f)) - big / 2f, Screen.height * (0.65f + 0.05f * Mathf.Sin(t * 0.12f)) - big / 2f, big, big), new Color(0.55f, 0.36f, 1f, 0.16f * e));

            float cy = Screen.height * 0.44f;
            GUI.color = new Color(1f, 1f, 1f, e);
            string ttl = Title.ToUpperInvariant();
            GUI.Label(new Rect(0f, cy - 70f * k + (1f - e) * 20f * k, Screen.width, 110f * k), ttl, titleStyle);
            // Accent rule under the title, growing out from the middle.
            float tw = titleStyle.CalcSize(new GUIContent(ttl)).x;
            float rw = tw * 0.35f * e;
            GUI.color = new Color(acc.r, acc.g, acc.b, e);
            GUI.DrawTexture(new Rect((Screen.width - rw) / 2f, cy + 44f * k, rw, Mathf.Max(2f, 4f * k)), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, e);

            string sub = !string.IsNullOrEmpty(Subtitle) ? Subtitle : Str.Clean(eventName ?? "");
            if (sub.Length > 0) GUI.Label(new Rect(0f, cy + 64f * k, Screen.width, 40f * k), sub, subStyle);

            if (Countdown && Minutes > 0f)
            {
                float left = Mathf.Max(0f, endAt - Time.unscaledTime);
                int s = Mathf.CeilToInt(left);
                string clock = left > 0f ? (s / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture) : "ANY SECOND";
                GUI.Label(new Rect(0f, cy + 120f * k, Screen.width, 80f * k), clock, clockStyle);
            }
            GUI.Label(new Rect(0f, Screen.height - 64f * k, Screen.width, 30f * k), "GORILLA TAG  ·  LIVE BROADCAST", smallStyle);
            GUI.color = old;
        }
    }
}
