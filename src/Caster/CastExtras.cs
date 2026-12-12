using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace DevicularCaster
{
    /// <summary>A "joined" / "left" feed in a corner, so viewers see who comes and goes. Quiet for a moment after you join.</summary>
    internal sealed class JoinFeed
    {
        public bool On = true;
        private readonly Dictionary<int, (string name, Color color)> known = new Dictionary<int, (string, Color)>();
        private readonly List<(string text, Color color, bool join, float born)> items = new List<(string, Color, bool, float)>();
        private float nextPoll, quietUntil;
        private bool inRoom;
        private GUIStyle text;
        private int built = -1;

        public void Tick()
        {
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 0.4f;
            var ns = NetworkSystem.Instance;
            bool now = ns != null && ns.InRoom && !Roster.Replaying;
            if (!now)
            {
                inRoom = false;
                known.Clear();
                return;
            }
            if (!inRoom)
            {
                inRoom = true;
                quietUntil = Time.unscaledTime + 3f;
            }
            Roster.Refresh();
            var seen = new HashSet<int>();
            foreach (var p in Roster.Players)
            {
                seen.Add(p.Actor);
                if (!known.ContainsKey(p.Actor))
                {
                    if (Time.unscaledTime > quietUntil) Add(p.Name, p.Color, true);
                }
                known[p.Actor] = (p.Name, p.Color);
            }
            var gone = new List<int>();
            foreach (var kv in known)
                if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (int a in gone)
            {
                if (Time.unscaledTime > quietUntil) Add(known[a].name, known[a].color, false);
                known.Remove(a);
            }
        }

        private void Add(string name, Color c, bool join)
        {
            items.Add((Str.Clean(name), c, join, Time.unscaledTime));
            if (items.Count > 5) items.RemoveAt(0);
        }

        public void Draw(bool hidden)
        {
            if (!On || hidden || items.Count == 0 || Event.current.type != EventType.Repaint) return;
            ProStyle.Init();
            if (built != Dev.Version || text == null)
            {
                built = Dev.Version;
                text = ProStyle.Text(13, TextAnchor.MiddleLeft);
            }
            float y = Screen.height - 70f;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                float age = Time.unscaledTime - it.born;
                if (age > 5f) { items.RemoveAt(i); continue; }
                float a = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((5f - age) / 0.5f);
                float slide = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.25f))) * -30f;
                string label = it.text + (it.join ? "  joined" : "  left");
                float w = text.CalcSize(new GUIContent(label)).x + 40f;
                var r = new Rect(18f + slide, y, w, 30f);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                ProStyle.Draw(ProStyle.Panel, r);
                GUI.color = new Color(1f, 1f, 1f, a);
                Dev.Dot(new Rect(r.x + 10f, r.y + 10f, 10f, 10f), new Color(it.color.r, it.color.g, it.color.b, a));
                text.normal.textColor = it.join ? Color.white : new Color(1f, 1f, 1f, 0.6f);
                GUI.Label(new Rect(r.x + 28f, r.y, w - 30f, r.height), label, text);
                GUI.color = old;
                y -= 36f;
            }
        }
    }

    /// <summary>
    /// Twitch chat on the stream: reads a channel's chat anonymously (read-only, no login, no token) over Twitch's
    /// public IRC and shows the latest lines in a panel with each chatter's color.
    /// </summary>
    internal sealed class TwitchChat
    {
        public bool On;
        public string Channel = "";
        public int Rows = 8;
        public int Corner = 2;
        public float Seconds = 30f;
        public string State = "Off";

        private readonly ConcurrentQueue<(string user, Color color, string text)> incoming = new ConcurrentQueue<(string, Color, string)>();
        private readonly List<(string user, Color color, string text, float born)> lines = new List<(string, Color, string, float)>();
        private Thread thread;
        private volatile bool stop;
        private string running = "";
        private GUIStyle nameStyle, msgStyle;
        private int built = -1;

        public void Tick()
        {
            string want = On ? (Channel ?? "").Trim().TrimStart('#').ToLowerInvariant() : "";
            if (want != running)
            {
                Stop();
                running = want;
                if (want.Length > 0) Start(want);
                else State = "Off";
            }
            while (incoming.TryDequeue(out var m))
            {
                lines.Add((m.user, m.color, m.text, Time.unscaledTime));
                while (lines.Count > 30) lines.RemoveAt(0);
            }
        }

        private void Start(string channel)
        {
            stop = false;
            State = "Connecting to #" + channel + "...";
            thread = new Thread(() => Run(channel)) { IsBackground = true, Name = "CasterPro Twitch" };
            thread.Start();
        }

        public void Stop()
        {
            stop = true;
            thread = null;
        }

        private void Run(string channel)
        {
            int backoff = 2;
            while (!stop)
            {
                try
                {
                    using (var tcp = new TcpClient())
                    {
                        tcp.Connect("irc.chat.twitch.tv", 6667);
                        tcp.ReceiveTimeout = 1000;
                        var stream = tcp.GetStream();
                        var reader = new StreamReader(stream, Encoding.UTF8);
                        var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
                        writer.WriteLine("CAP REQ :twitch.tv/tags");
                        writer.WriteLine("PASS SCHMOOPIIE");
                        writer.WriteLine("NICK justinfan" + new System.Random().Next(10000, 99999));
                        writer.WriteLine("JOIN #" + channel);
                        State = "Connected to #" + channel;
                        backoff = 2;
                        while (!stop && tcp.Connected)
                        {
                            string line;
                            try { line = reader.ReadLine(); }
                            catch (IOException) { continue; } // read timeout: check stop and go on
                            if (line == null) break;
                            if (line.StartsWith("PING")) { writer.WriteLine("PONG" + line.Substring(4)); continue; }
                            Parse(line);
                        }
                    }
                }
                catch (Exception e)
                {
                    State = "Chat disconnected (" + e.GetType().Name + "), retrying...";
                }
                for (int i = 0; i < backoff * 10 && !stop; i++) Thread.Sleep(100);
                backoff = Math.Min(backoff * 2, 30);
            }
        }

        private void Parse(string line)
        {
            // @tags :nick!nick@nick.tmi.twitch.tv PRIVMSG #chan :text
            string tags = "";
            if (line.StartsWith("@"))
            {
                int sp = line.IndexOf(' ');
                if (sp < 0) return;
                tags = line.Substring(1, sp - 1);
                line = line.Substring(sp + 1);
            }
            int pm = line.IndexOf(" PRIVMSG ", StringComparison.Ordinal);
            if (pm < 0 || !line.StartsWith(":")) return;
            int colon = line.IndexOf(" :", pm, StringComparison.Ordinal);
            if (colon < 0) return;
            string nick = line.Substring(1, line.IndexOf('!') > 0 ? line.IndexOf('!') - 1 : pm - 1);
            string text = line.Substring(colon + 2);
            if (text.StartsWith("\u0001ACTION ")) text = text.Substring(8).TrimEnd('\u0001');
            Color color = Color.HSVToRGB((nick.GetHashCode() & 0xFFFF) / 65535f, 0.55f, 1f);
            foreach (var t in tags.Split(';'))
            {
                if (t.StartsWith("display-name=") && t.Length > 13) nick = t.Substring(13);
                else if (t.StartsWith("color=#") && t.Length >= 13 && ColorUtility.TryParseHtmlString(t.Substring(6), out var c))
                {
                    // Very dark chat colors don't read on the dark panel.
                    Color.RGBToHSV(c, out var h, out var s, out var v);
                    color = Color.HSVToRGB(h, s, Mathf.Max(v, 0.6f));
                }
            }
            if (text.Length > 160) text = text.Substring(0, 157) + "...";
            incoming.Enqueue((nick, color, text));
        }

        public void Draw(bool hidden)
        {
            if (!On || hidden || Event.current.type != EventType.Repaint) return;
            ProStyle.Init();
            if (built != Dev.Version || nameStyle == null)
            {
                built = Dev.Version;
                nameStyle = ProStyle.Text(13, TextAnchor.UpperLeft);
                msgStyle = ProStyle.Text(13, TextAnchor.UpperLeft, false);
                msgStyle.wordWrap = true;
            }
            float w = Mathf.Clamp(Screen.width * 0.22f, 280f, 420f);
            var shown = new List<(string user, Color color, string text, float born, float h)>();
            float total = 0f;
            for (int i = lines.Count - 1; i >= 0 && shown.Count < Rows; i--)
            {
                var l = lines[i];
                if (Seconds > 0f && Time.unscaledTime - l.born > Seconds) break;
                float h = msgStyle.CalcHeight(new GUIContent(l.user + ": " + l.text), w - 24f) + 4f;
                shown.Add((l.user, l.color, l.text, l.born, h));
                total += h;
            }
            if (shown.Count == 0) return;
            float ph = total + 16f;
            float x = Corner % 2 == 0 ? 18f : Screen.width - w - 18f;
            float y = Corner < 2 ? 80f : Screen.height - ph - 110f;
            ProStyle.Draw(ProStyle.Panel, new Rect(x, y, w, ph));
            float cy = y + 8f;
            var old = GUI.color;
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                var l = shown[i];
                float a = Mathf.Clamp01((Time.unscaledTime - l.born) / 0.25f);
                if (Seconds > 0f) a *= Mathf.Clamp01((Seconds - (Time.unscaledTime - l.born)) / 1.5f);
                GUI.color = new Color(1f, 1f, 1f, a);
                // The name in its color, then the message wrapping under the whole line.
                nameStyle.normal.textColor = l.color;
                float nw = nameStyle.CalcSize(new GUIContent(l.user + ":")).x;
                msgStyle.normal.textColor = new Color(0.92f, 0.94f, 0.97f);
                GUI.Label(new Rect(x + 12f, cy, w - 24f, l.h), PadFor(l.user) + l.text, msgStyle);
                GUI.Label(new Rect(x + 12f, cy, nw + 4f, 20f), l.user + ":", nameStyle);
                cy += l.h;
            }
            GUI.color = old;
        }

        /// <summary>Spaces wide enough to leave room for the bold name drawn over the start of the line.</summary>
        private string PadFor(string user)
        {
            float nw = nameStyle.CalcSize(new GUIContent(user + ": ")).x;
            float sw = Mathf.Max(1f, msgStyle.CalcSize(new GUIContent(" ")).x);
            return new string(' ', Mathf.CeilToInt(nw / sw) + 1);
        }
    }

    /// <summary>
    /// The chase meter: under the player you follow, how close the nearest tagger is (or, when they're it, the
    /// nearest runner), with a bar that fills and turns red as the gap closes.
    /// </summary>
    internal sealed class ChaseMeter
    {
        public bool On = true;
        private GUIStyle big, small;
        private int built = -1;
        private float shownDist = -1f;

        public void Draw(CasterCamera cam, bool hidden)
        {
            if (!On || hidden || Event.current.type != EventType.Repaint) return;
            var me = cam.Following ? cam.TargetPlayer : null;
            if (me == null || me.Body == null) { shownDist = -1f; return; }
            CastPlayer best = null;
            float bestD = float.MaxValue;
            foreach (var p in Roster.Players)
            {
                if (p == me || p.Body == null || p.Tagged == me.Tagged) continue;
                float d = Vector3.Distance(p.Body.position, me.Body.position);
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best == null) { shownDist = -1f; return; }
            shownDist = shownDist < 0f ? bestD : Mathf.Lerp(shownDist, bestD, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));

            ProStyle.Init();
            if (built != Dev.Version || big == null)
            {
                built = Dev.Version;
                big = ProStyle.Text(15, TextAnchor.MiddleLeft);
                small = ProStyle.Text(11, TextAnchor.MiddleRight, false);
            }
            float close = 1f - Mathf.InverseLerp(1f, 12f, shownDist);
            Color hot = Color.Lerp(new Color(0.35f, 0.8f, 0.5f), new Color(1f, 0.3f, 0.3f), close);
            float w = 300f, h = 46f;
            var r = new Rect((Screen.width - w) / 2f, Screen.height - h - 150f, w, h);
            ProStyle.Draw(ProStyle.Panel, r);
            string who = Str.Clean(best.Name);
            big.normal.textColor = Color.white;
            GUI.Label(new Rect(r.x + 14f, r.y + 4f, w - 28f, 22f), (me.Tagged ? "Chasing " : "Chased by ") + who, big);
            small.normal.textColor = hot;
            GUI.Label(new Rect(r.x + 14f, r.y + 4f, w - 28f, 22f), shownDist.ToString("0.0") + " m", small);
            var track = new Rect(r.x + 14f, r.y + 30f, w - 28f, 6f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.12f);
            ProStyle.Draw(ProStyle.Fill, track);
            GUI.color = hot;
            ProStyle.Draw(ProStyle.Fill, new Rect(track.x, track.y, Mathf.Max(6f, track.width * close), track.height));
            GUI.color = old;
        }
    }

    /// <summary>A small pulsing speaker dot over players who are talking (from the game's own voice loudness).</summary>
    internal sealed class TalkIcons
    {
        public bool On = true;
        private readonly Dictionary<VRRig, GorillaSpeakerLoudness> speakers = new Dictionary<VRRig, GorillaSpeakerLoudness>();
        private readonly Dictionary<int, float> level = new Dictionary<int, float>();
        private float nextClean;

        public void Draw(Camera cam, bool hidden)
        {
            if (!On || hidden || cam == null || Event.current.type != EventType.Repaint || Roster.Replaying) return;
            if (Time.unscaledTime > nextClean)
            {
                nextClean = Time.unscaledTime + 5f;
                var dead = new List<VRRig>();
                foreach (var k in speakers.Keys) if (k == null) dead.Add(k);
                foreach (var k in dead) speakers.Remove(k);
            }
            var old = GUI.color;
            foreach (var p in Roster.Players)
            {
                if (p.Rig == null || p.Head == null) continue;
                float loud = Loudness(p.Rig);
                level.TryGetValue(p.Actor, out float lv);
                lv = Mathf.Lerp(lv, loud, 1f - Mathf.Exp(-(loud > lv ? 25f : 6f) * Time.unscaledDeltaTime));
                level[p.Actor] = lv;
                if (lv < 0.05f) continue;
                var sp = cam.WorldToScreenPoint(p.Head.position + Vector3.up * 0.38f * p.Scale);
                if (sp.z <= 0.1f || sp.z > 60f) continue;
                float size = Mathf.Clamp(140f / sp.z, 9f, 26f) * (1f + lv * 0.35f);
                var r = new Rect(sp.x - size / 2f, Screen.height - sp.y - size / 2f, size, size);
                Dev.Dot(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(0f, 0f, 0f, 0.45f * Mathf.Clamp01(lv * 3f)));
                Dev.Dot(r, new Color(0.45f, 1f, 0.6f, Mathf.Clamp01(lv * 3f)));
            }
            GUI.color = old;
        }

        private float Loudness(VRRig rig)
        {
            try
            {
                if (!speakers.TryGetValue(rig, out var s))
                {
                    s = rig.GetComponent<GorillaSpeakerLoudness>() ?? rig.GetComponentInChildren<GorillaSpeakerLoudness>(true);
                    speakers[rig] = s;
                }
                if (s == null) return 0f;
                return s.IsSpeaking ? Mathf.Clamp01(0.35f + s.Loudness * 4f) : 0f;
            }
            catch
            {
                return 0f;
            }
        }
    }

    /// <summary>Holds the world at a chosen time of day (local only: what your stream sees).</summary>
    internal static class WorldTime
    {
        public static bool Override;
        public static int Index;
        public static readonly string[] Names = { "Dawn", "Morning", "Day", "Noon", "Afternoon", "Evening", "Dusk", "Night", "Midnight", "Late night" };
        private static float next;

        public static int Count
        {
            get
            {
                try
                {
                    var m = BetterDayNightManager.instance;
                    return m != null && m.timeOfDayRange != null && m.timeOfDayRange.Length > 0 ? m.timeOfDayRange.Length : Names.Length;
                }
                catch { return Names.Length; }
            }
        }

        public static string Name(int i) => i >= 0 && i < Names.Length ? Names[i] : "Time " + (i + 1);

        /// <summary>Steps through the times of day on its own, one step every <see cref="CycleSeconds"/>.</summary>
        public static bool Cycle;
        public static float CycleSeconds = 20f;
        private static float nextStep;

        public static void Tick()
        {
            if (Override && Cycle && Time.unscaledTime >= nextStep)
            {
                if (nextStep > 0f) Index = (Index + 1) % Mathf.Max(1, Count);
                nextStep = Time.unscaledTime + Mathf.Max(2f, CycleSeconds);
            }
            if (!Cycle) nextStep = 0f;
            if (!Override || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try
            {
                var m = BetterDayNightManager.instance;
                if (m == null) return;
                int i = Mathf.Clamp(Index, 0, Count - 1);
                if (m.currentTimeIndex != i) m.SetTimeOfDay(i);
            }
            catch (Exception e)
            {
                Override = false;
                Mod.Log?.LogWarning("Time of day override stopped: " + e.Message);
            }
        }
    }

    /// <summary>Hides your own gorilla from the stream camera only (you still see it in VR or on your monitor view).</summary>
    internal static class OwnRig
    {
        public static bool Hide;
        private static Renderer[] renderers;
        private static bool[] was;
        private static VRRig cachedRig;
        private static float nextScan;
        private static bool hooked, hidden;
        private static Func<Camera> streamCam;

        public static void Init(Func<Camera> cam)
        {
            streamCam = cam;
            if (hooked) return;
            hooked = true;
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        public static void Shutdown()
        {
            if (!hooked) return;
            hooked = false;
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            Restore();
        }

        private static void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (!Hide || cam == null || streamCam == null || cam != streamCam()) return;
            var rig = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
            if (rig == null) return;
            if (rig != cachedRig || renderers == null || Time.unscaledTime > nextScan)
            {
                cachedRig = rig;
                nextScan = Time.unscaledTime + 3f;
                renderers = rig.GetComponentsInChildren<Renderer>(true);
                was = new bool[renderers.Length];
            }
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                was[i] = r.forceRenderingOff;
                r.forceRenderingOff = true;
            }
            hidden = true;
        }

        private static void End(ScriptableRenderContext ctx, Camera cam)
        {
            if (hidden) Restore();
        }

        private static void Restore()
        {
            hidden = false;
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].forceRenderingOff = was[i];
        }
    }
}
