using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>
    /// Remote control over HTTP, for a Stream Deck (Website / API Ninja actions), Touch Portal, Bitfocus Companion, or
    /// a phone browser (the root page is a touch remote). Off by default and bound to this PC only; "Allow other
    /// devices" opens it to the local network and then every request must carry the access key.
    /// Requests are handed to the game's main thread; nothing runs on the listener thread but parsing.
    /// </summary>
    internal sealed class RemoteControl
    {
        public bool On;
        public int Port = 7272;
        public bool Lan;
        public string Key = NewKey();
        public string State = "Off";

        /// <summary>Runs a command on the main thread and returns the reply text.</summary>
        public Func<string, string> Handler;

        private HttpListener listener;
        private Thread thread;
        private string running = "";
        private readonly ConcurrentQueue<Job> jobs = new ConcurrentQueue<Job>();

        private sealed class Job
        {
            public string Command;
            public string Reply;
            public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
        }

        public static string NewKey()
        {
            var r = new System.Random();
            const string chars = "abcdefghjkmnpqrstuvwxyz23456789";
            var sb = new StringBuilder();
            for (int i = 0; i < 8; i++) sb.Append(chars[r.Next(chars.Length)]);
            return sb.ToString();
        }

        public string Url => $"http://{(Lan ? LocalIp() : "127.0.0.1")}:{Port}/" + (Lan ? "?key=" + Key : "");

        public void Tick()
        {
            string want = On ? $"{Port}:{Lan}" : "";
            if (want != running)
            {
                Stop();
                running = want;
                if (On) Start();
                else State = "Off";
            }
            int n = 0;
            while (n++ < 20 && jobs.TryDequeue(out var j))
            {
                try { j.Reply = Handler != null ? Handler(j.Command) : "no handler"; }
                catch (Exception e) { j.Reply = "error: " + e.Message; }
                j.Done.Set();
            }
        }

        private void Start()
        {
            try
            {
                listener = new HttpListener();
                listener.Prefixes.Add(Lan ? $"http://*:{Port}/" : $"http://127.0.0.1:{Port}/");
                listener.Start();
                var l = listener;
                thread = new Thread(() => Serve(l)) { IsBackground = true, Name = "CasterPro Remote" };
                thread.Start();
                State = "Listening on " + Url;
            }
            catch (Exception e)
            {
                State = "Couldn't open port " + Port + ": " + e.Message;
                listener = null;
            }
        }

        public void Stop()
        {
            try { listener?.Stop(); listener?.Close(); } catch { }
            listener = null;
            thread = null;
        }

        private void Serve(HttpListener l)
        {
            while (l.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = l.GetContext(); }
                catch { break; }
                ThreadPool.QueueUserWorkItem(_ => Answer(ctx));
            }
        }

        private void Answer(HttpListenerContext ctx)
        {
            try
            {
                var req = ctx.Request;
                bool local = IPAddress.IsLoopback(req.RemoteEndPoint.Address);
                if (!local && (!Lan || req.QueryString["key"] != Key))
                {
                    Reply(ctx, 403, "text/plain", "Wrong or missing key.");
                    return;
                }
                string path = req.Url.AbsolutePath.Trim('/').ToLowerInvariant();
                if (path.Length == 0)
                {
                    Reply(ctx, 200, "text/html; charset=utf-8", Page(req.QueryString["key"] ?? ""));
                    return;
                }
                var job = new Job { Command = path };
                jobs.Enqueue(job);
                if (!job.Done.Wait(3000))
                {
                    Reply(ctx, 503, "text/plain", "The game didn't answer (is it paused or loading?).");
                    return;
                }
                string reply = job.Reply ?? "";
                Reply(ctx, reply.StartsWith("unknown") ? 404 : 200, reply.StartsWith("{") ? "application/json" : "text/plain; charset=utf-8", reply);
            }
            catch
            {
                try { ctx.Response.Abort(); } catch { }
            }
        }

        private static void Reply(HttpListenerContext ctx, int code, string type, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            ctx.Response.StatusCode = code;
            ctx.Response.ContentType = type;
            ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.OutputStream.Close();
        }

        public static string LocalIp()
        {
            try
            {
                foreach (var a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) return a.ToString();
            }
            catch { }
            return "127.0.0.1";
        }

        /// <summary>Every command, for the help list and the touch remote: (group, label, path).</summary>
        public static readonly (string group, string label, string path)[] Commands =
        {
            ("Camera", "Prev mode", "cam/prev"), ("Camera", "Next mode", "cam/next"), ("Camera", "Regular", "cam/mode/0"), ("Camera", "First person", "cam/mode/1"),
            ("Camera", "Freecam", "cam/mode/2"), ("Camera", "Spectator", "cam/mode/3"), ("Camera", "Orbit", "cam/mode/4"), ("Camera", "Swap 1st/3rd", "cam/fp"),
            ("Camera", "Camera path", "cam/path"), ("Camera", "Drone on/off", "cam/drone"),
            ("Players", "Player 1", "follow/1"), ("Players", "Player 2", "follow/2"), ("Players", "Player 3", "follow/3"), ("Players", "Player 4", "follow/4"),
            ("Players", "Player 5", "follow/5"), ("Players", "Player 6", "follow/6"), ("Players", "Player 7", "follow/7"), ("Players", "Player 8", "follow/8"),
            ("Players", "Player 9", "follow/9"), ("Players", "Player 10", "follow/0"),
            ("Shots", "Shot 1", "shot/1"), ("Shots", "Shot 2", "shot/2"), ("Shots", "Shot 3", "shot/3"), ("Shots", "Shot 4", "shot/4"),
            ("Shots", "Save 1", "shot/1/save"), ("Shots", "Save 2", "shot/2/save"), ("Shots", "Save 3", "shot/3/save"), ("Shots", "Save 4", "shot/4/save"),
            ("Show", "Overlays", "toggle/overlays"), ("Show", "Name tags", "toggle/nametags"), ("Show", "Letterbox", "toggle/letterbox"),
            ("Show", "PiP", "toggle/pip"), ("Show", "Leaderboard", "toggle/board"), ("Show", "Scene card", "toggle/scene"), ("Show", "Twitch chat", "toggle/chat"),
            ("Look", "Shaders", "toggle/shaders"), ("Look", "Prev look", "look/prev"), ("Look", "Next look", "look/next"), ("Look", "Pro Grade", "toggle/grade"),
            ("Match", "Start clock", "clock/start"), ("Match", "Pause clock", "clock/toggle"), ("Match", "Reset clock", "clock/reset"),
            ("Match", "A +1", "score/a/up"), ("Match", "A -1", "score/a/down"), ("Match", "B +1", "score/b/up"), ("Match", "B -1", "score/b/down"),
            ("OBS", "Save replay", "obs/replay"), ("OBS", "Record", "obs/record"), ("OBS", "Stream", "obs/stream"), ("OBS", "Add marker", "marker"),
        };

        private static string Page(string key)
        {
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>")
              .Append("<title>Anarchy Remote</title><style>")
              .Append("body{margin:0;background:#0f0f0f;color:#e5e7eb;font:14px 'Segoe UI',system-ui,sans-serif;padding:16px}")
              .Append("h1{font-size:18px;margin:0 0 4px}h1 b{color:#3b82f6}#st{color:#a0a0a0;font-size:12px;margin-bottom:12px;min-height:16px}")
              .Append("h2{font-size:11px;letter-spacing:.12em;text-transform:uppercase;color:#a0a0a0;margin:18px 0 8px}")
              .Append(".g{display:grid;grid-template-columns:repeat(auto-fill,minmax(104px,1fr));gap:8px}")
              .Append("button{background:#1a1a1d;color:#e5e7eb;border:1px solid #2a2a2a;border-radius:10px;padding:14px 8px;font:inherit;cursor:pointer;transition:.12s}")
              .Append("button:hover{border-color:#3b82f6}button:active{transform:scale(.96);background:#3b82f6}")
              .Append("</style></head><body><h1>caster<b>pro</b> remote</h1><div id='st'>…</div>");
            string group = null;
            foreach (var c in Commands)
            {
                if (c.group != group)
                {
                    if (group != null) sb.Append("</div>");
                    group = c.group;
                    sb.Append("<h2>").Append(group).Append("</h2><div class='g'>");
                }
                sb.Append("<button onclick=\"go('").Append(c.path).Append("')\">").Append(WebUtility.HtmlEncode(c.label)).Append("</button>");
            }
            sb.Append("</div><script>const K=").Append(Js(key)).Append(";")
              .Append("const q=p=>fetch('/'+p+(K?'?key='+encodeURIComponent(K):'')).then(r=>r.text());")
              .Append("function go(p){q(p).then(t=>{document.getElementById('st').textContent=t;setTimeout(poll,150)})}")
              .Append("function poll(){q('status').then(t=>{try{const s=JSON.parse(t);document.getElementById('st').textContent=")
              .Append("s.mode+(s.target?' \\u00b7 '+s.target:'')+' \\u00b7 '+s.look+(s.scene?' \\u00b7 SCENE':'')+(s.recording?' \\u00b7 REC':'')}catch(e){}})}")
              .Append("poll();setInterval(poll,2000);</script></body></html>");
            return sb.ToString();
        }

        private static string Js(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("<", "\\u003c") + "\"";
    }

    /// <summary>
    /// Tag markers for editing: every tag (and every marker you add) goes into a CSV per session, with the OBS
    /// recording time when OBS is recording, and as a chapter marker in the recording itself (OBS 30.2+, MP4).
    /// </summary>
    internal sealed class Markers
    {
        public bool On = true;
        public bool ObsChapters = true;
        public static string Folder => Path.Combine(BepInEx.Paths.BepInExRootPath, "Devicular", "Markers");
        private string file;
        private readonly float started = UnityEngine.Time.realtimeSinceStartup;
        private ObsBridge obs;
        private bool hooked;
        public int Count { get; private set; }

        public void Init(ObsBridge o)
        {
            obs = o;
            if (hooked) return;
            hooked = true;
            Cinematics.Tagged += (tagger, runner) =>
            {
                if (On) Add($"{Str.Clean(tagger?.Name ?? "?")} tagged {Str.Clean(runner?.Name ?? "?")}");
            };
        }

        public void Add(string what)
        {
            try
            {
                if (file == null)
                {
                    Directory.CreateDirectory(Folder);
                    file = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".csv");
                    File.WriteAllText(file, "clock,session,recording,event\n");
                }
                string rec = obs != null && obs.Recording ? Clock(obs.RecordingSeconds) : "";
                File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss},{Clock(UnityEngine.Time.realtimeSinceStartup - started)},{rec},\"{what.Replace("\"", "'")}\"\n");
                Count++;
                if (ObsChapters && obs != null && obs.Recording) obs.Chapter(what);
            }
            catch (Exception e)
            {
                Mod.Log?.LogWarning("Marker: " + e.Message);
            }
        }

        private static string Clock(float s)
        {
            var t = TimeSpan.FromSeconds(Mathf.Max(0f, s));
            return t.ToString(t.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss", CultureInfo.InvariantCulture);
        }
    }
}
