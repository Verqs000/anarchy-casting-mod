using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>
    /// Talks to OBS on this PC through obs-websocket (built into OBS 28+: Tools › WebSocket Server Settings).
    /// Switches OBS scenes with the scene cards, saves the replay buffer on tags, and starts / stops recording and
    /// streaming from the menu. Everything it sends is plain obs-websocket v5 requests.
    /// </summary>
    internal sealed class ObsBridge
    {
        public bool On;
        public string Host = "127.0.0.1";
        public int Port = 4455;
        public string Password = "";

        /// <summary>The OBS scene for the game, and the one to show with a scene card (empty: don't switch).</summary>
        public string GameScene = "", CardScene = "";
        public bool SceneWithCards = true;
        /// <summary>Saves OBS's replay buffer a moment after every tag (needs the replay buffer running in OBS).</summary>
        public bool ReplayOnTag;
        public float ReplayDelay = 2f, ReplayCooldown = 8f;

        public string State = "Off";
        public bool Connected { get; private set; }
        public bool Recording
        {
            get => recording;
            private set
            {
                if (value && !recording) recordStart = Time.realtimeSinceStartup;
                recording = value;
            }
        }
        private bool recording;
        private float recordStart;
        /// <summary>How long OBS has been recording (for markers).</summary>
        public float RecordingSeconds => recording ? Time.realtimeSinceStartup - recordStart : 0f;
        public bool Streaming { get; private set; }
        public bool ReplayBuffer { get; private set; }
        public string CurrentScene { get; private set; } = "";
        public readonly List<string> Scenes = new List<string>();

        private ClientWebSocket ws;
        private CancellationTokenSource cts;
        private readonly ConcurrentQueue<Action> main = new ConcurrentQueue<Action>();
        private readonly ConcurrentQueue<string> outbox = new ConcurrentQueue<string>();
        private string running = "";
        private int reqId;
        private bool lastCard;
        private float replayAt = -1f, lastReplay = -100f;
        private bool subscribed;

        public void Tick(bool cardShowing)
        {
            if (!subscribed)
            {
                subscribed = true;
                Cinematics.Tagged += (a, b) => { if (ReplayOnTag && Connected) replayAt = Time.unscaledTime + Mathf.Max(0f, ReplayDelay); };
            }
            string want = On ? $"{Host}:{Port}:{Password}" : "";
            if (want != running)
            {
                Disconnect();
                running = want;
                if (On) Connect();
                else State = "Off";
            }
            while (main.TryDequeue(out var a))
                try { a(); } catch (Exception e) { Mod.Log?.LogWarning("OBS: " + e.Message); }

            if (!Connected) return;
            if (SceneWithCards && cardShowing != lastCard)
            {
                string scene = cardShowing ? CardScene : GameScene;
                if (!string.IsNullOrEmpty(scene)) SetScene(scene);
            }
            lastCard = cardShowing;
            if (replayAt > 0f && Time.unscaledTime >= replayAt)
            {
                replayAt = -1f;
                if (Time.unscaledTime - lastReplay >= ReplayCooldown)
                {
                    lastReplay = Time.unscaledTime;
                    SaveReplay();
                }
            }
        }

        // ---------- requests ----------

        public void SetScene(string name) => Request("SetCurrentProgramScene", "{\"sceneName\":" + Q(name) + "}");
        public void ToggleRecord() => Request("ToggleRecord");
        public void ToggleStream() => Request("ToggleStream");
        public void ToggleReplayBuffer() => Request("ToggleReplayBuffer");
        public void SaveReplay() => Request("SaveReplayBuffer");
        public void RefreshScenes() => Request("GetSceneList");
        /// <summary>A chapter marker in the recording (OBS 30.2+, Hybrid MP4; older OBS ignores it).</summary>
        public void Chapter(string name) => Request("CreateRecordChapter", "{\"chapterName\":" + Q(name) + "}");

        private void Request(string type, string data = null)
        {
            if (!Connected) return;
            int id = Interlocked.Increment(ref reqId);
            string msg = "{\"op\":6,\"d\":{\"requestType\":" + Q(type) + ",\"requestId\":\"" + type + ":" + id + "\"" +
                         (data != null ? ",\"requestData\":" + data : "") + "}}";
            outbox.Enqueue(msg);
        }

        private static string Q(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        // ---------- connection ----------

        private void Connect()
        {
            State = $"Connecting to {Host}:{Port}...";
            cts = new CancellationTokenSource();
            var token = cts.Token;
            string host = Host, password = Password;
            int port = Port;
            Task.Run(() => Loop(host, port, password, token));
        }

        public void Disconnect()
        {
            try { cts?.Cancel(); } catch { }
            cts = null;
            Connected = false;
            while (outbox.TryDequeue(out _)) { }
        }

        private async Task Loop(string host, int port, string password, CancellationToken token)
        {
            int backoff = 2;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using (var sock = new ClientWebSocket())
                    {
                        ws = sock;
                        await sock.ConnectAsync(new Uri($"ws://{host}:{port}"), token);
                        string hello = await Receive(sock, token);
                        string auth = null;
                        var ch = Regex.Match(hello ?? "", "\"challenge\"\\s*:\\s*\"([^\"]+)\"");
                        var salt = Regex.Match(hello ?? "", "\"salt\"\\s*:\\s*\"([^\"]+)\"");
                        if (ch.Success && salt.Success)
                        {
                            using (var sha = SHA256.Create())
                            {
                                string secret = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt.Groups[1].Value)));
                                auth = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secret + ch.Groups[1].Value)));
                            }
                        }
                        // Event subscriptions: General (1) | Scenes (4) | Outputs (64).
                        await Send(sock, "{\"op\":1,\"d\":{\"rpcVersion\":1,\"eventSubscriptions\":69" + (auth != null ? ",\"authentication\":\"" + auth + "\"" : "") + "}}", token);
                        string identified = await Receive(sock, token);
                        if (identified == null || !identified.Contains("\"op\":2"))
                            throw new Exception(auth != null ? "wrong password" : "OBS refused the connection");
                        backoff = 2;
                        main.Enqueue(() =>
                        {
                            Connected = true;
                            State = "Connected to OBS";
                            RefreshScenes();
                            Request("GetRecordStatus");
                            Request("GetStreamStatus");
                            Request("GetReplayBufferStatus");
                        });

                        var reader = Task.Run(async () =>
                        {
                            while (!token.IsCancellationRequested && sock.State == WebSocketState.Open)
                            {
                                string msg = await Receive(sock, token);
                                if (msg == null) break;
                                Handle(msg);
                            }
                        });
                        while (!token.IsCancellationRequested && sock.State == WebSocketState.Open && !reader.IsCompleted)
                        {
                            while (outbox.TryDequeue(out var m)) await Send(sock, m, token);
                            await Task.Delay(30, token);
                        }
                        if (sock.State == WebSocketState.Open)
                            try { await sock.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None); } catch { }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception e)
                {
                    string why = e.InnerException?.Message ?? e.Message;
                    main.Enqueue(() => State = "Not connected: " + why + ". Retrying...");
                }
                main.Enqueue(() => Connected = false);
                ws = null;
                if (token.IsCancellationRequested) break;
                try { await Task.Delay(backoff * 1000, token); } catch { break; }
                backoff = Math.Min(backoff * 2, 30);
            }
        }

        private void Handle(string msg)
        {
            string Str(string key)
            {
                var m = Regex.Match(msg, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
            }
            bool? Bool(string key)
            {
                var m = Regex.Match(msg, "\"" + key + "\"\\s*:\\s*(true|false)");
                return m.Success ? m.Groups[1].Value == "true" : (bool?)null;
            }

            string type = Str("requestType") ?? Str("eventType") ?? "";
            switch (type)
            {
                case "GetSceneList":
                {
                    var list = new List<string>();
                    foreach (Match m in Regex.Matches(msg, "\"sceneName\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
                        list.Add(Regex.Unescape(m.Groups[1].Value));
                    list.Reverse(); // OBS lists scenes bottom-up.
                    string cur = Str("currentProgramSceneName") ?? "";
                    main.Enqueue(() => { Scenes.Clear(); Scenes.AddRange(list); CurrentScene = cur; });
                    break;
                }
                case "CurrentProgramSceneChanged":
                {
                    string cur = Str("sceneName") ?? "";
                    main.Enqueue(() => CurrentScene = cur);
                    break;
                }
                case "SceneCreated":
                case "SceneRemoved":
                case "SceneNameChanged":
                    main.Enqueue(RefreshScenes);
                    break;
                case "GetRecordStatus":
                case "RecordStateChanged":
                {
                    var b = Bool("outputActive");
                    var dur = Regex.Match(msg, "\"outputDuration\"\\s*:\\s*([0-9.]+)");
                    if (b.HasValue)
                        main.Enqueue(() =>
                        {
                            Recording = b.Value;
                            // Joined mid-recording: line the clock up with OBS's.
                            if (b.Value && dur.Success && float.TryParse(dur.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float ms))
                                recordStart = Time.realtimeSinceStartup - ms / 1000f;
                        });
                    break;
                }
                case "GetStreamStatus":
                case "StreamStateChanged":
                {
                    var b = Bool("outputActive");
                    if (b.HasValue) main.Enqueue(() => Streaming = b.Value);
                    break;
                }
                case "GetReplayBufferStatus":
                case "ReplayBufferStateChanged":
                {
                    var b = Bool("outputActive");
                    if (b.HasValue) main.Enqueue(() => ReplayBuffer = b.Value);
                    break;
                }
                case "ReplayBufferSaved":
                    main.Enqueue(() => Toasts.Show("OBS", "Replay saved", Dev.Good));
                    break;
            }
            if (msg.Contains("\"op\":7") && Bool("result") == false && type != "CreateRecordChapter")
            {
                string comment = Str("comment") ?? "request failed";
                main.Enqueue(() => Toasts.Show("OBS", type + ": " + comment, Dev.Warn));
            }
        }

        private static async Task Send(ClientWebSocket s, string text, CancellationToken token)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            await s.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
        }

        private static async Task<string> Receive(ClientWebSocket s, CancellationToken token)
        {
            var buf = new byte[8192];
            using (var ms = new System.IO.MemoryStream())
            {
                while (true)
                {
                    var r = await s.ReceiveAsync(new ArraySegment<byte>(buf), token);
                    if (r.MessageType == WebSocketMessageType.Close) return null;
                    ms.Write(buf, 0, r.Count);
                    if (r.EndOfMessage) break;
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
