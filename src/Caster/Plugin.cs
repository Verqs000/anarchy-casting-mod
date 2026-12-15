using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GorillaNetworking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DevicularCaster
{
    /// <summary>
    /// Devicular Caster: the caster camera, the overlays (score bar, player list), name tags and the match clock.
    /// Menu: Tab. In the All-in-One DLL it's the only menu: it has the replay recorder and viewer in a Replay column,
    /// and its Match column opens the Auto Ref panel. The score bar and teams follow the referee, and while a replay
    /// plays in the game the camera can follow the replay's gorillas.
    /// </summary>
    internal static class Plugin
    {
        // The same id as the separate DLL, so the caster keeps its settings file.
        public const string Guid = "com.devicular.gorillatag.caster";
        public const string Name = "Anarchy Casting Mod";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<Key> MenuKey;
        internal static ConfigEntry<string> ScoreBarStyle;

        public static void Start(ConfigFile config, ManualLogSource log)
        {
            Log = log;
            bool fresh = !File.Exists(config.ConfigFilePath);
            MenuKey = config.Bind("Keys", "Open menu", Key.Tab, "Opens and closes the Anarchy Casting Mod menu.");
            ScoreBarStyle = config.Bind("Overlays", "Score bar style", Overlays.ScoreBarStyles[2],
                new ConfigDescription("Classic: score tiles and team names. Band: a dark band with a diamond in each team's color. Pro: a slanted navy bar with team washes and a gradient clock.",
                    new AcceptableValueList<string>(Overlays.ScoreBarStyles)));
            if (fresh) Legacy.Copy(MenuKey, "Keys", "Open menu");
            var go = new GameObject("DevicularCaster");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<CasterController>();
            Log.LogInfo($"{Name} {Version} loaded. Press {MenuKey.Value} for the menu.");
        }
    }

    internal sealed class CasterController : MonoBehaviour
    {
        public readonly CasterCamera Camera = new CasterCamera();
        public readonly MatchClock Clock = new MatchClock();
        public readonly Overlays Overlays = new Overlays();
        public readonly ClickGui Gui = new ClickGui("caster", "Casting Mod");
        public readonly RoomLink Room = new RoomLink();
        public readonly ReplayLink Replay = new ReplayLink();
        public readonly Nametags Nametags = new Nametags();
        public readonly CasterConfigs Configs = new CasterConfigs();
        public string RoomCode = "";
        public ScoreView View;

        /// <summary>The score bar shows the Devicular Auto Ref's score.</summary>
        private bool linked;
        public readonly Minimap Minimap = new Minimap();
        public readonly PcControls Pc = new PcControls();
        public readonly Streamproof Proof = new Streamproof();
        /// <summary>The shader engine: Post FX, the grade and image quality (works on this game's stripped URP build).</summary>
        public readonly Visuals Visuals = new Visuals();
        /// <summary>The native URP post-processing tier, used only when the build has URP's post shaders.</summary>
        public readonly ShaderEngine Shaders = new ShaderEngine();
        /// <summary>Letterbox, target card, tag feed, transitions and the LIVE bug.</summary>
        public readonly Cinematics Cine = new Cinematics();
        /// <summary>Picture-in-picture chase cam (F6).</summary>
        public readonly PipCam Pip = new PipCam();
        /// <summary>Tags, catches, speed and runs for the leaderboard (F9).</summary>
        public readonly SessionStats Stats = new SessionStats();
        /// <summary>Starting Soon / BRB / Intermission cards (F10).</summary>
        public readonly SceneCards Scenes = new SceneCards();
        /// <summary>Who joined and left, in a corner.</summary>
        public readonly JoinFeed Joins = new JoinFeed();
        /// <summary>Read-only Twitch chat on the stream.</summary>
        public readonly TwitchChat Chat = new TwitchChat();
        /// <summary>Distance to the nearest chaser / runner under the followed player.</summary>
        public readonly ChaseMeter Chase = new ChaseMeter();
        /// <summary>Speaker dots over players who are talking.</summary>
        public readonly TalkIcons Talk = new TalkIcons();
        /// <summary>OBS remote: scenes with the scene cards, replay buffer on tags, record / stream buttons.</summary>
        public readonly ObsBridge Obs = new ObsBridge();
        /// <summary>HTTP remote (Stream Deck, Companion, phone).</summary>
        public readonly RemoteControl Remote = new RemoteControl();
        /// <summary>Tag markers for editing (CSV + OBS chapters).</summary>
        public readonly Markers Marks = new Markers();
        private bool menuBuilt;
        private bool comparing, compareWasOn;
        private float fps = 60f;

        private static readonly Key[] Digits = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        private static readonly Key[] Numpad = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        private void Awake()
        {
            // The shader pack first: it puts URP's post shaders back before anything checks for them.
            ShaderPack.Load();
            OwnRig.Init(() => Camera.Ready ? Camera.Cam : null);
            WorldFx.StreamCam = () => Camera.Ready ? Camera.Cam : null;
            AntiCheat.StreamCam = WorldFx.StreamCam;
            Cinematics.Tagged += OnTagForCamera;
            AntiCheat.Target = () => Camera.TargetPlayer;
            AntiCheat.PlatformOf = (actor, rig) => Nametags.PlatformOf(actor, rig);
            AntiCheat.Mark = what => { if (Marks.On) Marks.Add(what); };
            try { AntiCheat.Install(); } catch (System.Exception e) { Devicular.Mod.Log?.LogWarning("Anti-Cheat: " + e.Message); }
            Remote.Handler = RemoteCommand;
            Marks.Init(Obs);
            // The caster's teams are the ones you pick in Players > Team Filter, never the referee's.
            Roster.PickTeams = true;
            Roster.TeamLinks = new string[0];
            // What the other Devicular mods can read from the caster, when they're installed.
            Link.Put("Caster.Teams", (Func<object[]>)Roster.PackTeams);
            Link.Put("Caster.ShowsRefereeScore", (Func<bool>)(() => linked && Overlays.ScoreBar && !Overlays.HideAll));
            Link.Put("Caster.NameTags", (Func<bool>)(() => Nametags.Enabled && !Overlays.HideAll));
            Link.Put("Caster.HideOverlays", (Func<bool>)(() => Overlays.HideAll));
            // The player list shows each player's platform logo, worked out by the name tags.
            Overlays.Platform = Nametags.PlatformOf;
            // Streamproof is shared with the Auto Ref panel, and its tip lives in this menu's tooltips.
            Streamproof.Current = Proof;
            Proof.Tips = Gui.Tips;
            // Saved configs carry every visual setting too.
            Suite.SettingsFiles["Visuals"] = Visuals.File;
            Gui.Status = StatusChips;
        }

        private void Start() => StartCoroutine(EndOfFrames());

        /// <summary>After every frame is drawn (all the menus included), Streamproof copies the hidden menus.</summary>
        private System.Collections.IEnumerator EndOfFrames()
        {
            var wait = new WaitForEndOfFrame();
            bool warned = false;
            while (true)
            {
                yield return wait;
                try
                {
                    Proof.EndFrame();
                }
                catch (Exception e)
                {
                    if (!warned) Plugin.Log?.LogWarning("Streamproof: " + e.Message);
                    warned = true;
                }
            }
        }

        private void Update()
        {
            Ui.Flush();
            ThemeStore.Poll();
            Replay.Sync();
            Roster.Refresh();
            Camera.TryInit();
            bool inRoom = NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom;
            Room.Tick(inRoom);
            if (PhotonNetworkController.Instance != null) PhotonNetworkController.Instance.disableAFKKick = true;

            if (!Gui.Visible && GUIUtility.keyboardControl != 0) GUIUtility.keyboardControl = 0;
            bool typing = Gui.Visible && Ui.Typing;
            Hotkeys(typing);
            Clock.Tick(Time.unscaledDeltaTime);
            Cine.Tick();
            Stats.Tick();
            Scenes.Tick();
            Joins.Tick();
            Chat.Tick();
            WorldTime.Tick();
            WorldFx.Tick();
            AntiCheat.Tick();
            PhotoMode.Tick(() => Gui.Visible, v => Gui.Visible = v, () => Overlays.HideAll, v => Overlays.HideAll = v);
            Obs.Tick(Scenes.Showing);
            Remote.Tick();
            Visuals.Tick(Camera.Ready ? Camera.Cam : null);
            float udt = Time.unscaledDeltaTime;
            if (udt > 1e-5f) fps = Mathf.Lerp(fps, 1f / udt, 1f - Mathf.Exp(-3f * udt));

            ScoreView refView = default;
            linked = Clock.UseReferee && ScoreView.Unpack(Link.Call("Referee.Score"), out refView);
            View = linked ? refView : Clock.Manual();
            if (Replay.Active)
            {
                View.Time = Replay.Time;
                View.Lap = double.NaN;
                View.Running = Replay.Playing;
                View.Paused = false;
                View.HeadStart = false;
                View.Finished = false;
                View.Note = "REPLAY  " + Replay.Speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x";
            }

            Vector2 pointer = Vector2.zero;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var mp = mouse.position.ReadValue();
                pointer = new Vector2(mp.x, Screen.height - mp.y);
            }
            bool overMenu = Gui.Contains(pointer);
            Camera.Update(typing, overMenu);
            Pc.Update(Camera, typing, overMenu);
            RigLerp.TargetRig = () => Camera.Following ? Camera.TargetPlayer?.Rig : null;
            RigLerp.Tick();

            if (Gui.Visible)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        private void LateUpdate()
        {
            Camera.LateUpdate();
            Pip.LateUpdate(Camera, Overlays.HideAll || Scenes.Showing);
            Shaders.Tick(Camera);
            Minimap.LateUpdate(Camera, Overlays.HideAll);
            Nametags.Update(Camera, Overlays.HideAll);
        }

        private void OnDestroy()
        {
            Camera.Shutdown();
            Pip.Release();
            Chat.Stop();
            Obs.Disconnect();
            Remote.Stop();
            OwnRig.Shutdown();
            WorldFx.Shutdown();
            Visuals.Restore();
            Shaders.Shutdown();
            Minimap.Shutdown();
            Pc.Shutdown();
            Proof.Shutdown();
            RigLerp.Restore();
            Nametags.Shutdown();
        }

        private void DrawMenuLayer()
        {
            if (Gui.Visible) Gui.Draw();
            Toasts.Draw();
        }

        private readonly List<string> chips = new List<string>();

        private static string Chip(string label, string value, Color c) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>\u25CF</color>  <b>{label}</b>  {value}";

        /// <summary>The menu's status bar: how the stream is running, at a glance.</summary>
        private List<string> StatusChips()
        {
            chips.Clear();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            chips.Add(Chip("FPS", Mathf.RoundToInt(fps).ToString(ci), fps >= 70f ? Dev.Good : fps >= 45f ? Dev.Warn : Dev.Bad));
            var ns = NetworkSystem.Instance;
            if (ns != null && ns.InRoom)
            {
                int ping = Photon.Pun.PhotonNetwork.GetPing();
                chips.Add(Chip("PING", ping + " ms", ping < 80 ? Dev.Good : ping < 150 ? Dev.Warn : Dev.Bad));
                chips.Add(Chip("ROOM", Str.Clean(ns.RoomName ?? "") + "  \u00B7  " + (Roster.Players.Count + 1) + "p", Dev.Info));
            }
            else chips.Add(Chip("ROOM", "not in a room", Dev.Muted));
            string cam = CasterCamera.ModeNames[(int)Camera.Mode];
            if (Camera.Following && Camera.TargetPlayer != null) cam += "  \u00B7  " + Str.Clean(Camera.TargetName);
            if (Camera.PathPlaying) cam += "  \u00B7  path";
            chips.Add(Chip("CAM", cam, Dev.Info));
            if (Scenes.Showing) chips.Add(Chip("SCENE", Scenes.Title, Dev.Warn));
            chips.Add(Chip("LOOK", Visuals.On.Value ? Visuals.Preset.Value + (Visuals.Post.Attached ? (Visuals.Post.FullEffects ? "  \u00B7  FX" : "  \u00B7  FX basic") : "") : "off",
                Visuals.On.Value ? Dev.Info : Dev.Muted));
            if (Suite.Replay != null && Suite.Replay.Recorder.Recording) chips.Add(Chip("REC", "recording", Dev.Bad));
            int flagged = 0;
            foreach (var i in PlayerChecks.All) if (i.Flagged) flagged++;
            if (flagged > 0) chips.Add(Chip("CHECKS", flagged + " flagged", new Color(1f, 0.71f, 0.28f)));
            return chips;
        }

        /// <summary>One remote command (see <see cref="RemoteControl.Commands"/>), on the main thread. Returns the reply.</summary>
        private string RemoteCommand(string path)
        {
            var p = path.Split('/');
            string a = p[0], b = p.Length > 1 ? p[1] : "", c = p.Length > 2 ? p[2] : "";
            int.TryParse(b, out int n);
            string Toast(string head, string body, Color color) { Toasts.Show(head, body, color); return head + ": " + body; }
            switch (a)
            {
                case "status":
                {
                    var sb = new System.Text.StringBuilder("{");
                    sb.Append("\"mode\":\"").Append(CasterCamera.ModeNames[(int)Camera.Mode]).Append('"');
                    sb.Append(",\"target\":\"").Append(Esc(Camera.Following ? Str.Clean(Camera.TargetName) : "")).Append('"');
                    sb.Append(",\"look\":\"").Append(Esc(Visuals.On.Value ? Visuals.Preset.Value : "Shaders off")).Append('"');
                    sb.Append(",\"scene\":").Append(Scenes.Showing ? "true" : "false");
                    sb.Append(",\"recording\":").Append(Obs.Recording ? "true" : "false");
                    sb.Append(",\"streaming\":").Append(Obs.Streaming ? "true" : "false");
                    sb.Append(",\"scoreA\":").Append(Clock.PointsA).Append(",\"scoreB\":").Append(Clock.PointsB);
                    sb.Append(",\"players\":[");
                    for (int i = 0; i < Roster.Ordered.Count; i++)
                    {
                        var pl = Roster.Ordered[i];
                        if (i > 0) sb.Append(',');
                        sb.Append("{\"name\":\"").Append(Esc(Str.Clean(pl.Name))).Append("\",\"tagged\":").Append(pl.Tagged ? "true" : "false").Append('}');
                    }
                    return sb.Append("]}").ToString();
                }
                case "cam":
                    if (b == "next" || b == "prev") { Camera.CycleMode(b == "next" ? 1 : -1); return Toast("Camera", CasterCamera.ModeNames[(int)Camera.Mode], Dev.Info); }
                    if (b == "mode" && int.TryParse(c, out int m) && m >= 0 && m < CasterCamera.ModeNames.Length) { Camera.SetMode((CamMode)m); return Toast("Camera", CasterCamera.ModeNames[m], Dev.Info); }
                    if (b == "fp") { Camera.FollowFirstPerson = !Camera.FollowFirstPerson; return "first person: " + Camera.FollowFirstPerson; }
                    if (b == "path") { if (Camera.PathPlaying) { Camera.StopPath(); return "path stopped"; } return Toast("Camera path", Camera.PlayPath() ? "Playing" : "Save 2+ shots first", Dev.Info); }
                    if (b == "drone") { Camera.Drone = !Camera.Drone; return Toast("Drone flight", Camera.Drone ? "On" : "Off", Dev.Info); }
                    break;
                case "follow":
                    if (b.Length > 0 && char.IsDigit(b[0])) { Camera.FollowIndex(n); return "following " + Str.Clean(Camera.TargetName); }
                    break;
                case "shot":
                    if (n >= 1 && n <= 4)
                        return c == "save"
                            ? Toast("Shot " + n, Camera.SaveShot(n - 1) ? "Saved" : "Camera not ready", Dev.Good)
                            : Toast("Shot " + n, Camera.GoShot(n - 1) ? "Flying there" : "Empty", Dev.Info);
                    break;
                case "toggle":
                    switch (b)
                    {
                        case "overlays": Overlays.HideAll = !Overlays.HideAll; return "overlays " + (Overlays.HideAll ? "hidden" : "shown");
                        case "nametags": Nametags.Enabled = !Nametags.Enabled; return "name tags " + Nametags.Enabled;
                        case "letterbox": Cine.Letterbox = !Cine.Letterbox; return Toast("Letterbox", Cine.Letterbox ? "On" : "Off", Dev.Info);
                        case "pip": Pip.On = !Pip.On; return Toast("Picture in picture", Pip.On ? "On" : "Off", Dev.Info);
                        case "board": Stats.Board = !Stats.Board; return Toast("Leaderboard", Stats.Board ? "On" : "Off", Dev.Info);
                        case "scene": Scenes.Toggle(); return Toast("Scene", Scenes.Showing ? Scenes.Title : "Back to the game", Dev.Info);
                        case "chat": Chat.On = !Chat.On; return Toast("Twitch chat", Chat.On ? "On" : "Off", Dev.Info);
                        case "shaders": Visuals.On.Value = !Visuals.On.Value; return Toast("Shaders", Visuals.On.Value ? "On" : "Off", Dev.Info);
                        case "grade":
                            if (Visuals.Pro == null) return "no Pro Grade";
                            Visuals.Pro.On.Value = !Visuals.Pro.On.Value;
                            return Toast("Pro Grade", Visuals.Pro.On.Value ? "On" : "Off", Dev.Info);
                    }
                    break;
                case "look":
                    if (b == "next" || b == "prev") return Toast("Look", Visuals.Cycle(b == "next" ? 1 : -1), Dev.Info);
                    break;
                case "clock":
                    if (linked) return "the clock comes from the referee";
                    if (b == "start") { Clock.Start(); return "clock started"; }
                    if (b == "toggle") { Clock.Toggle(); return "clock toggled"; }
                    if (b == "reset") { Clock.Reset(); return "clock reset"; }
                    break;
                case "score":
                    if (linked) return "the score comes from the referee";
                    int d = c == "up" ? 1 : c == "down" ? -1 : 0;
                    if (d != 0 && b == "a") { Clock.PointsA = Mathf.Max(0, Clock.PointsA + d); return "A " + Clock.PointsA; }
                    if (d != 0 && b == "b") { Clock.PointsB = Mathf.Max(0, Clock.PointsB + d); return "B " + Clock.PointsB; }
                    break;
                case "obs":
                    if (!Obs.Connected) return "OBS isn't connected";
                    if (b == "replay") { Obs.SaveReplay(); return "saving replay"; }
                    if (b == "record") { Obs.ToggleRecord(); return "record toggled"; }
                    if (b == "stream") { Obs.ToggleStream(); return "stream toggled"; }
                    break;
                case "marker":
                    Marks.Add("Marker");
                    return Toast("Marker", "Added", Dev.Good);
            }
            return "unknown command: " + path;
        }

        private static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

        private void OnTagForCamera(CastPlayer tagger, CastPlayer runner)
        {
            try
            {
                var t = Camera.Following ? Camera.TargetPlayer : null;
                if (t == null || runner == null) return;
                bool mine = t.Actor == runner.Actor || (tagger != null && t.Actor == tagger.Actor);
                if (mine && Camera.TagPunch) Camera.Punch();
                if (t.Actor != runner.Actor || Camera.AfterTag == 0) return;
                CastPlayer next = null;
                if (Camera.AfterTag == 1) next = tagger;
                else
                {
                    var at = runner.Body != null ? runner.Body.position : runner.Head != null ? runner.Head.position : Vector3.zero;
                    float best = float.MaxValue;
                    foreach (var p in Roster.Players)
                    {
                        if (p == null || p.Tagged || p.Actor == runner.Actor || p.Head == null) continue;
                        float d = (p.Head.position - at).sqrMagnitude;
                        if (d < best) { best = d; next = p; }
                    }
                }
                if (next != null) Camera.Follow(next);
            }
            catch { }
        }

        private void Hotkeys(bool typing)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            var menuKey = kb[Plugin.MenuKey.Value];
            if (menuKey != null && menuKey.wasPressedThisFrame && (!typing || Gui.Visible)) Gui.Toggle();
            if (typing) return;

            if (kb.leftCtrlKey.wasPressedThisFrame) { Camera.CycleMode(-1); Toasts.Show("Camera", CasterCamera.ModeNames[(int)Camera.Mode], Dev.Info); }
            if (kb.rightCtrlKey.wasPressedThisFrame) { Camera.CycleMode(1); Toasts.Show("Camera", CasterCamera.ModeNames[(int)Camera.Mode], Dev.Info); }
            if (kb.f2Key.wasPressedThisFrame) Camera.FollowFirstPerson = !Camera.FollowFirstPerson;
            if (kb.f3Key.wasPressedThisFrame) Nametags.Enabled = !Nametags.Enabled;
            // Next / previous player (menu open or not): ] / [, Page Down / Page Up, the mouse side buttons, the D-pad.
            int step = 0;
            if (kb.rightBracketKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame) step = 1;
            if (kb.leftBracketKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame) step = -1;
            var sideMouse = Mouse.current;
            if (sideMouse != null)
            {
                if (sideMouse.forwardButton.wasPressedThisFrame) step = 1;
                if (sideMouse.backButton.wasPressedThisFrame) step = -1;
            }
            var dpadPad = Gamepad.current;
            if (dpadPad != null)
            {
                if (dpadPad.dpad.right.wasPressedThisFrame) step = 1;
                if (dpadPad.dpad.left.wasPressedThisFrame) step = -1;
            }
            if (step != 0)
            {
                var who = Camera.CycleTarget(step);
                if (who != null) Toasts.Show("Spectating", Str.Clean(who.Name), who.Color);
            }
            if (kb.f12Key.wasPressedThisFrame && PhotoMode.On) PhotoMode.Take();
            if (kb.f4Key.wasPressedThisFrame) Overlays.HideAll = !Overlays.HideAll;
            bool shift = kb.shiftKey.isPressed, alt = kb.altKey.isPressed;

            // Shaders: F5 on/off, Shift+F5 held compares with the raw game, F7 / Shift+F7 steps through the looks.
            if (kb.f5Key.wasPressedThisFrame)
            {
                if (shift)
                {
                    comparing = true;
                    compareWasOn = Visuals.On.Value;
                    Visuals.On.Value = false;
                    Shaders.Bypass = true;
                }
                else
                {
                    Visuals.On.Value = !Visuals.On.Value;
                    Toasts.Show("Shaders", Visuals.On.Value ? "On  \u00B7  " + Visuals.Preset.Value : "Off", Visuals.On.Value ? Dev.Good : Dev.Bad);
                }
            }
            if (comparing && !kb.f5Key.isPressed)
            {
                comparing = false;
                Visuals.On.Value = compareWasOn;
                Shaders.Bypass = false;
            }
            if (kb.f7Key.wasPressedThisFrame) Toasts.Show("Look", Visuals.Cycle(shift ? -1 : 1), Dev.Info);
            if (kb.f6Key.wasPressedThisFrame)
            {
                Pip.On = !Pip.On;
                Toasts.Show("Picture in picture", Pip.On ? PipCam.Subjects[Pip.Subject] : "Off", Pip.On ? Dev.Good : Dev.Muted);
            }
            if (kb.f9Key.wasPressedThisFrame)
            {
                Stats.Board = !Stats.Board;
                Toasts.Show("Leaderboard", Stats.Board ? "On" : "Off", Dev.Info);
            }
            if (kb.f10Key.wasPressedThisFrame)
            {
                Scenes.Toggle();
                Toasts.Show("Scene", Scenes.Showing ? Scenes.Title : "Back to the game", Dev.Info);
            }
            if (alt && (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame))
            {
                if (Camera.PathPlaying)
                {
                    Camera.StopPath();
                    Toasts.Show("Camera path", "Stopped", Dev.Muted);
                }
                else Toasts.Show("Camera path", Camera.PlayPath() ? "Playing" : "Save 2+ shots first (Alt+Shift+1-4)", Dev.Info);
            }
            if (kb.f8Key.wasPressedThisFrame)
            {
                Cine.Letterbox = !Cine.Letterbox;
                Toasts.Show("Letterbox", Cine.Letterbox ? "On" : "Off", Dev.Info);
            }

            for (int i = 0; i < Digits.Length; i++)
            {
                if (!kb[Digits[i]].wasPressedThisFrame && !kb[Numpad[i]].wasPressedThisFrame) continue;
                // Alt+1-4: fly to a saved shot. Alt+Shift+1-4: save the camera's spot as that shot.
                if (alt && i >= 1 && i <= 4)
                {
                    if (shift) Toasts.Show("Shot " + i, Camera.SaveShot(i - 1) ? "Saved" : "Camera not ready", Dev.Good);
                    else Toasts.Show("Shot " + i, Camera.GoShot(i - 1) ? "Flying there" : "Empty (Alt+Shift+" + i + " saves)", Dev.Info);
                    continue;
                }
                if (!alt) Camera.FollowIndex(i);
            }

            // The clock and points keys only work while the score isn't coming from the referee.
            if (linked) return;
            if (kb.fKey.wasPressedThisFrame) Clock.PointsA++;
            if (kb.gKey.wasPressedThisFrame) Clock.PointsA = Mathf.Max(0, Clock.PointsA - 1);
            if (kb.hKey.wasPressedThisFrame) Clock.PointsB++;
            if (kb.jKey.wasPressedThisFrame) Clock.PointsB = Mathf.Max(0, Clock.PointsB - 1);
            if (kb.vKey.wasPressedThisFrame) Clock.Start();
            if (kb.bKey.wasPressedThisFrame) Clock.Toggle();
            if (kb.nKey.wasPressedThisFrame) Clock.Reset();
            if (kb.mKey.wasPressedThisFrame) Clock.SetLap();
        }

        private void OnGUI()
        {
            Ui.Init();
            if (!menuBuilt)
            {
                menuBuilt = true;
                Menu.Build(this);
            }
            var oldSkin = GUI.skin;
            GUI.skin = Dev.Skin;
            try
            {
                // The picture first (Post FX composite and the grade), then the broadcast layers, then the menu.
                Visuals.Draw();
                WorldFx.Draw();
                AntiCheat.Draw();
                PhotoMode.Draw();
                Cine.DrawUnder();
                Overlays.Draw(View, Camera);
                Cine.DrawOver(Camera, Overlays);
                Talk.Draw(Camera.Ready ? Camera.Cam : null, Overlays.HideAll);
                Chase.Draw(Camera, Overlays.HideAll || Scenes.Showing);
                Pip.Draw();
                Stats.Draw(Overlays.HideAll);
                Joins.Draw(Overlays.HideAll || Scenes.Showing);
                Minimap.Draw(Camera);
                // Scene cards cover the picture and every overlay; only the menu goes on top.
                Scenes.Draw(Cine.EventName);
                // Chat stays readable on scene cards (BRB with chat is a classic).
                Chat.Draw(Overlays.HideAll && !Scenes.Showing);
                // With Streamproof on, the open menu (and the hotkey toasts) are drawn into the hidden picture instead of the screen.
                Proof.Layer(DrawMenuLayer);
            }
            finally
            {
                GUI.skin = oldSkin;
            }
        }
    }

    /// <summary>
    /// A replay playing in the game through the Replay part, as the caster sees it: its time, speed and whether it's
    /// playing, for the score bar. Its gorillas are already in the shared Roster (the Replay part puts them there), so
    /// the camera, name tags and overlays work on them like on live players.
    /// </summary>
    internal sealed class ReplayLink
    {
        public bool Active { get; private set; }
        public float Time { get; private set; }
        public bool Playing { get; private set; }
        public float Speed { get; private set; } = 1f;

        public void Sync()
        {
            var state = Link.Call("Replay.State");
            Active = state != null;
            if (!Active) return;
            Time = Link.At(state, 0, 0f);
            Playing = Link.At(state, 1, false);
            Speed = Link.At(state, 2, 1f);
        }
    }
}
