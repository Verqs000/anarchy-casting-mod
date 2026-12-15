using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DevicularCaster
{
    internal static class Menu
    {

        private static void AddTips()
        {
            Ui.Tips.Clear();
            Ui.Tips["Regular"] = "The game's own camera, the same view as normal play.";
            Ui.Tips["First Person"] = "Shows exactly what your headset sees.";
            Ui.Tips["Freecam"] = "Fly the camera anywhere. W A S D to move, Q / E up and down, Shift is faster, hold the right mouse button or use the arrow keys to look.";
            Ui.Tips["Spectator"] = "Follows the player you pick with 0-9 or in the Players panel. W / S, A / D and Q / E move the camera around them, R puts it back.";
            Ui.Tips["Settings"] = "Lens, smoothing and sound for the caster camera.";
            Ui.Tips["Team Filter"] = "Only show the two teams in the player list and the Players panel, numbered in team order.";
            Ui.Tips["Score Bar"] = "The scoreboard on screen: points, team names, the clock and the time to beat.";
            Ui.Tips["Player List"] = "The numbered list of players in the corner of the screen.";
            Ui.Tips["Name Tags"] = "Names above players' heads, in their color or lava orange when tagged. F3 turns them on or off.";
            Ui.Tips["Hide Overlays"] = "Hides every overlay for a clean feed. F4 does the same.";
            Ui.Tips["Minimap"] = "A map seen from above in a corner of the screen, centered on the player you follow (or on the camera).";
            Ui.Tips["Minimap/Corner"] = "Which corner of the screen the minimap sits in.";
            Ui.Tips["Minimap/Size"] = "Makes the minimap bigger or smaller.";
            Ui.Tips["Minimap/Zoom (m)"] = "How many meters the map shows from its center to its edge. Lower is closer in.";
            Ui.Tips["Minimap/Turn with view"] = "On: the map turns so the way you're looking is always up. Off: north is always up.";
            Ui.Tips["WASD Move"] = "Fly your own gorilla with the keyboard: W A S D to move, Q / E down and up, Shift is faster, hold the right mouse button to look. Only works in private rooms.";
            Ui.Tips["WASD Move/Speed"] = "How fast your gorilla flies, in meters per second. Shift doubles it.";
            Ui.Tips["PC Clicker"] = "Hold left click on a button in the world (the computer, color buttons, room buttons) to press it with your right hand. It has to be within 6 m of your gorilla. Only works in private rooms.";
            Ui.Tips["Streamproof"] = Streamproof.Tip;
            Ui.Tips["Timer"] = "The clock on the score bar. Open it to start, pause or reset it. It follows the Auto Ref while that's on.";
            Ui.Tips["Score"] = "Team names and points on the score bar. They follow the Anarchy Auto Ref when that's installed and on.";
            Ui.Tips["Room"] = "Join a room by its code, or leave the one you're in.";
            Ui.Tips["Configs"] = "Save every setting to a file and load them back: camera, overlays, match, replay, client, theme, keys, and the Auto Ref's settings.";
            Ui.Tips["Themes"] = "Palettes, accents, font, particles and glow for the menus, overlays and referee panel.";
            Ui.Tips["Themes/Font"] = "Classic: the game's own font. Modern: Segoe UI. Sport: Bahnschrift, a sporty DIN-style font.";
            Ui.Tips["Themes/Particles"] = "Each palette has its own particles drifting behind the menus: snow, stars, sparks, bubbles, petals or fireflies.";
            Ui.Tips["Themes/Glow & shine"] = "A soft glow in the accent color around the panels, the score bar and whatever is on.";
            Ui.Tips["Themes/Surprise me"] = "Picks a random palette and accent.";
            Ui.Tips["Themes/Default"] = "Back to Snow and Grey, with the Modern font, particles and glow.";
            Ui.Tips["Keybinds"] = "Every keyboard shortcut in one list.";
            Ui.Tips["Auto Ref"] = "Opens the Auto Ref panel: teams, countdowns, tags, scoring and the announcer (this menu closes). Its key does the same.";
            Ui.Tips["Auto Ref/Open referee panel"] = "Opens the Auto Ref panel (this menu closes).";
            Ui.Tips["Auto Ref/Referee on"] = "On: the auto referee runs rounds, controls tags and who's lava, stuns and talks. Off: it's fully off and unhooked from the game; the lobby plays exactly as normal.";
            // The replay column (Recorder, Replay Viewer).
            DevicularReplay.Menu.AddTips();
            ShaderMenu.AddTips();
            ProGradeMenu.AddTips();
            WorldMenu.AddTips();
            AntiCheatMenu.AddTips();
            Ui.Tips["Orbit"] = "Circles the player you follow, like a broadcast drone shot. W / S pull it in and out, Q / E raise and lower it.";
            Ui.Tips["Orbit/Speed (deg/s)"] = "How fast the camera circles. Negative goes the other way.";
            Ui.Tips["Orbit/Distance (m)"] = "How far from the player the orbit is.";
            Ui.Tips["Orbit/Height (m)"] = "How high above the player the orbit is.";
            Ui.Tips["Settings/Speed FOV kick"] = "Widens the field of view as the player you follow speeds up, for a rush of speed. 0 is off.";
            Ui.Tips["Camera Path"] = "A smooth fly-through of your saved shots, in order, like a dolly or drone move. Alt+0 plays and stops it.";
            Ui.Tips["Drone Flight"] = "Freecam with momentum and banking, like flying an FPV drone. Floatiness sets how long it glides.";
            Ui.Tips["World"] = "Hold the map at one time of day (dawn, noon, night...) and hide your own gorilla from the stream camera only.";
            Ui.Tips["Lens Motion"] = "Handheld: a gentle, natural camera drift, like a camera operator holding it. Dutch angle: rolls the picture for a dramatic tilt. Never applied inside a player's head.";
            Ui.Tips["Picture in Picture"] = "A second camera in a corner window. Chase cam shows the chase from the other player's side; it can also hold saved shot 1 or follow the next player. F6.";
            Ui.Tips["Leaderboard"] = "Session leaders: tags, times caught, top speed and the longest run without being tagged, for everyone seen this session. F9.";
            Ui.Tips["Scene Cards"] = "Full-screen cards over the stream: Starting Soon, Be Right Back, Intermission, Thanks for Watching or your own title, with a countdown. F10.";
            Ui.Tips["Shots"] = "Four saved camera spots. Alt+Shift+1-4 saves where the camera is, Alt+1-4 flies the free camera back there.";
            Ui.Tips["Player Checks"] = "Reads the stats every player's game sends (ping, FPS, and Quest system-property flags such as CPU / GPU level, refresh rate, swap interval, phase sync, prediction and headlock). A flag means it was changed from the default, usually with ADB. A signal to look closer, not proof.";
            Ui.Tips["Menu"] = "How the menu itself looks and behaves.";
            Ui.Tips["Freecam/Speed"] = "How fast the free camera flies.";
            Ui.Tips["Freecam/Mouse sensitivity"] = "How fast the camera turns while you hold the right mouse button.";
            Ui.Tips["Spectator/First person  [F2]"] = "Look through the player's eyes instead of from behind them.";
            Ui.Tips["Spectator/Tracking"] = "Head: the camera sits behind their head and turns with it. Body: steadier, it stays behind their body and only turns left and right with it, never up or down.";
            Ui.Tips["Spectator/Auto director"] = "Switches by itself to whoever is in the closest chase.";
            Ui.Tips["Spectator/Switch every (s)"] = "How often the auto director is allowed to switch players.";
            Ui.Tips["Spectator/Reset camera position"] = "Puts the follow camera back in its normal spot, the same as pressing R.";
            Ui.Tips["Settings/Field of view"] = "How wide the camera sees. Higher shows more of the map.";
            Ui.Tips["Settings/Near clipping"] = "How close to the camera things still get drawn. Raise it if you can see inside heads.";
            Ui.Tips["Settings/Move smoothing"] = "Higher makes the camera glide more smoothly but follow a little later.";
            Ui.Tips["Settings/Turn smoothing"] = "Higher makes the camera turn more smoothly but follow a little later.";
            Ui.Tips["Settings/Camera audio"] = "On: you hear the game from where the camera is. Off: from your own gorilla.";
            Ui.Tips["Rig Smoothing"] = "How smoothly other players' gorillas move on your screen: presets from Snappy to Cinematic, body and finger smoothing, and the snap distance. Can apply only to the player you spectate. Only your game sees it.";
            Ui.Tips["Camera FX"] = "FOV presets (fisheye to zoom), how fast the FOV changes, look-ahead aiming, what happens when your player is tagged, a camera punch on tags, and a stabilizer for the first-person view.";
            Ui.Tips["Settings/Scroll wheel zoom"] = "Scroll to zoom in and out whenever the mouse isn't over the menu. Shift + scroll moves the follow camera closer or further; middle click resets the zoom.";
            Ui.Tips["Photo Mode"] = "F12 saves a picture of the stream (overlays included, menu hidden) to BepInEx\\Devicular\\Screenshots. Up to 4x the screen's resolution, with an optional countdown.";
            Ui.Tips["Settings/Rig lerp"] = "How smoothly other players move on your screen. 50 is the game's own value. Lower: they glide more but trail a little behind. Higher: snappier but jittery. 100 is no smoothing. Only your view changes.";
            Ui.Tips["Team Filter/Only show the two teams"] = "Only list the two teams, Team A first and Team B second.";
            Ui.Tips["Team Filter/Clear picks"] = "Takes everyone off the teams you picked.";
            Ui.Tips["Score Bar/Position"] = "Put the score bar at the top or the bottom of the screen.";
            Ui.Tips["Score Bar/Size"] = "Makes the score bar bigger or smaller.";
            Ui.Tips["Score Bar/Style"] = "Pro: a slanted navy bar with team-color washes, score tiles and a gradient clock. Classic: score tiles with the team names. Band: a dark band with a diamond in each team's color, the team names (or the diamond's color when a team has no name), the points in the team color, and the clock with the time to beat under it.";
            Ui.Tips["Player List/Team filter (teams only, grouped)"] = "Only list the two teams, Team A first and Team B second.";
            Ui.Tips["Player List/Side"] = "Which side of the screen the list sits on.";
            Ui.Tips["Player List/Size"] = "Makes the player list bigger or smaller.";
            Ui.Tips["Player List/Show ping"] = "Shows your ping above the list.";
            Ui.Tips["Name Tags/Username"] = "Show each player's name.";
            Ui.Tips["Name Tags/FPS"] = "Show the frame rate each player's game reports.";
            Ui.Tips["Name Tags/Platform"] = "Show each player's platform, like STEAM or QUEST. It's a guess when their game doesn't report one.";
            Ui.Tips["Name Tags/Size"] = "Makes the name tags bigger or smaller.";
            Ui.Tips["Name Tags/Show through walls"] = "Keep name tags visible behind walls and trees.";
            Ui.Tips["Timer/Start"] = "Starts the clock (V).";
            Ui.Tips["Timer/Pause"] = "Pauses the clock (B).";
            Ui.Tips["Timer/Reset"] = "Puts the clock back to the head start (N) and keeps the time as the last round's time.";
            Ui.Tips["Timer/Set time to beat"] = "Saves the current time as the time to beat (M).";
            Ui.Tips["Timer/Clear"] = "Removes the time to beat.";
            Ui.Tips["Timer/Head start (s)"] = "How long the clock counts down before it starts timing the runners.";
            Ui.Tips["Timer/Time cap (s)"] = "The clock stops when it reaches this time.";
            Ui.Tips["Timer/Close call (s)"] = "When the clock is within this many seconds of the time to beat, the time to beat turns yellow.";
            Ui.Tips["caster-team-a"] = "The left team's name on the score bar.";
            Ui.Tips["caster-team-b"] = "The right team's name on the score bar.";
            Ui.Tips["Score/+1"] = "Adds a point to this team (F or H).";
            Ui.Tips["Score/-1"] = "Takes a point away from this team (G or J).";
            Ui.Tips["Score/Reset points"] = "Sets both teams back to 0.";
            Ui.Tips["caster-room-code"] = "The room code: capital letters and numbers, up to 10.";
            Ui.Tips["Room/Join"] = "Joins the room with this code.";
            Ui.Tips["Room/Joining..."] = "Joining the room...";
            Ui.Tips["Room/Paste"] = "Pastes a room code from your clipboard.";
            Ui.Tips["Room/Disconnect"] = "Leaves the room you're in.";
            Ui.Tips["caster-config-name"] = "The name to save the camera settings under.";
            Ui.Tips["Configs/Save"] = "Saves all your current settings under this name.";
            Ui.Tips["Configs/Overwrite"] = "Replaces the saved config that has this name.";
            Ui.Tips["Configs/Open folder"] = "Opens the folder your configs are saved in.";
            Ui.Tips["Configs/*"] = "Loads this config.";
        }

        public static void Build(CasterController c)
        {
            var gui = c.Gui;
            gui.WithTips(AddTips);
            gui.Columns.Clear();
            gui.Tabs.Clear();
            gui.Tabs.AddRange(new[] { "Cast", "Look", "Match", "Client" });
            gui.Columns.Add(Tab(CameraColumn(c), "Cast"));
            gui.Columns.Add(Tab(PlayersColumn(c), "Cast"));
            gui.Columns.Add(Tab(OverlaysColumn(c), "Cast"));
            gui.Columns.Add(ShaderMenu.BroadcastColumn(c));
            gui.Columns.Add(ShaderMenu.VisualsColumn(c));
            gui.Columns.Add(ProGradeMenu.Column(c));
            gui.Columns.Add(ShaderMenu.PostFxColumn(c));
            gui.Columns.Add(ShaderMenu.NativeColumn(c));
            gui.Columns.Add(WorldMenu.Column(c));
            gui.Columns.Add(AntiCheatMenu.Column(c));
            gui.Columns.Add(Tab(MatchColumn(c), "Match"));
            // All-in-One: the replay recorder and viewer live in this menu.
            if (Suite.Replay != null) gui.Columns.Add(Tab(DevicularReplay.Menu.ReplayColumn(Suite.Replay), "Match"));
            gui.Columns.Add(Tab(ClientColumn(c), "Client"));
            gui.Layout();
        }

        private static Column Tab(Column col, string tab)
        {
            col.Tab = tab;
            return col;
        }

        private static Module ModeModule(CasterController c, CamMode mode, string keywords, System.Action settings = null) => new Module
        {
            Name = CasterCamera.ModeNames[(int)mode],
            Keywords = "camera mode " + keywords,
            IsOn = () => c.Camera.Mode == mode,
            OnClick = () => c.Camera.SetMode(mode),
            DrawSettings = settings
        };

        private static Column CameraColumn(CasterController c)
        {
            var cam = c.Camera;
            var col = new Column { Title = "Camera" };
            col.Modules.Add(ModeModule(c, CamMode.Regular, "default game"));
            col.Modules.Add(ModeModule(c, CamMode.FirstPerson, "vr headset"));
            col.Modules.Add(ModeModule(c, CamMode.Freecam, "fly spectator free", () =>
            {
                Ui.Slider("Speed", cam.FreeSpeed, 1f, 20f, v => cam.FreeSpeed = v);
                Ui.Slider("Mouse sensitivity", cam.MouseSensitivity, 0.03f, 0.6f, v => cam.MouseSensitivity = v, 100f);
            }));
            col.Modules.Add(ModeModule(c, CamMode.Follow, "spectate player focus director", () =>
            {
                Ui.Check("First person  [F2]", cam.FollowFirstPerson, v => cam.FollowFirstPerson = v);
                Ui.Options("Tracking", cam.TrackHead ? 0 : 1, new[] { "Head", "Body" }, i => cam.TrackHead = i == 0);
                Ui.Check("Auto director", cam.AutoDirector, v => cam.AutoDirector = v);
                if (cam.AutoDirector)
                    Ui.Slider("Switch every (s)", cam.DirectorSeconds, 3f, 20f, v => cam.DirectorSeconds = v);
                Ui.Button("Reset camera position", cam.ResetNudge);
            }));
            col.Modules.Add(ModeModule(c, CamMode.Orbit, "orbit circle drone rotate around player cinematic", () =>
            {
                Ui.Slider("Speed (deg/s)", cam.OrbitSpeed, -60f, 60f, v => cam.OrbitSpeed = v);
                Ui.Slider("Distance (m)", cam.OrbitRadius, 1f, 8f, v => cam.OrbitRadius = v, 10f);
                Ui.Slider("Height (m)", cam.OrbitHeight, -0.5f, 4f, v => cam.OrbitHeight = v, 10f);
                Ui.Check("Auto director", cam.AutoDirector, v => cam.AutoDirector = v);
            }));
            col.Modules.Add(new Module
            {
                Name = "Shots",
                Keywords = "camera shots bookmarks saved positions alt",
                Badge = () =>
                {
                    int n = 0;
                    foreach (var b in cam.ShotSet) if (b) n++;
                    return n > 0 ? n + " SAVED" : "";
                },
                BadgeColor = () => Dev.Info,
                DrawSettings = () =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        int n = i;
                        Ui.ButtonRow(((cam.ShotSet[n] ? "Go to " : "(empty) ") + (n + 1), () => cam.GoShot(n)), ("Save " + (n + 1), () => cam.SaveShot(n)));
                    }
                    Ui.Info("Alt+1-4 flies there, Alt+Shift+1-4 saves. Shots are kept in saved configs.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Camera Path",
                Keywords = "dolly path flythrough fly through spline shots cinematic track alt 0",
                IsOn = () => cam.PathPlaying,
                OnClick = () => { if (cam.PathPlaying) cam.StopPath(); else cam.PlayPath(); },
                Badge = () => cam.PathPlaying ? "PLAYING" : "",
                BadgeColor = () => Dev.Good,
                DrawSettings = () =>
                {
                    Ui.Slider("Seconds per shot", cam.PathSeconds, 1f, 15f, v => cam.PathSeconds = v);
                    Ui.Check("Loop", cam.PathLoop, v => cam.PathLoop = v);
                    Ui.Button(cam.PathPlaying ? "Stop" : "Play through saved shots", () => { if (cam.PathPlaying) cam.StopPath(); else cam.PlayPath(); });
                    Ui.Info("Save two to four shots (Alt+Shift+1-4), then Alt+0. The camera glides through them on a smooth curve. Touching the controls takes over right where it is.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Drone Flight",
                Keywords = "drone fpv inertia momentum bank roll freecam smooth fly",
                IsOn = () => cam.Drone,
                OnClick = () => cam.Drone = !cam.Drone,
                DrawSettings = () =>
                {
                    Ui.Slider("Floatiness", cam.DroneInertia, 0f, 1f, v => cam.DroneInertia = v, 100f, "%");
                    Ui.Slider("Banking", cam.DroneBank, 0f, 2f, v => cam.DroneBank = v, 100f, "%");
                    Ui.Info("Freecam flies like a drone: it builds up speed, glides to a stop, eases into turns and banks as it strafes.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "World",
                Keywords = "time of day night day sunset hide own gorilla rig self body",
                IsOn = () => WorldTime.Override || OwnRig.Hide,
                DrawSettings = () =>
                {
                    Ui.Check("Hold the time of day", WorldTime.Override, v => WorldTime.Override = v);
                    if (WorldTime.Override)
                    {
                        int n = WorldTime.Count;
                        Ui.Slider("Time", WorldTime.Index, 0f, n - 1, v => WorldTime.Index = Mathf.RoundToInt(v));
                        Ui.Info("Now: " + WorldTime.Name(Mathf.Clamp(WorldTime.Index, 0, n - 1)) + ". Only your game (and stream) sees it.");
                    }
                    Ui.Check("Hide my gorilla from the stream", OwnRig.Hide, v => OwnRig.Hide = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Photo Mode",
                Keywords = "photo screenshot picture capture f12 countdown",
                IsOn = () => PhotoMode.On,
                OnClick = () => PhotoMode.On = !PhotoMode.On,
                DrawSettings = () =>
                {
                    Ui.Slider("Countdown (s)", PhotoMode.Countdown, 0f, 10f, v => PhotoMode.Countdown = Mathf.RoundToInt(v));
                    Ui.Slider("Resolution", PhotoMode.Scale, 1f, 4f, v => PhotoMode.Scale = Mathf.RoundToInt(v), 1f, "x");
                    Ui.Check("Hide overlays in the picture", PhotoMode.HideOverlays, v => PhotoMode.HideOverlays = v);
                    Ui.ButtonRow(("Take photo  [F12]", PhotoMode.Take), ("Open folder", () =>
                    {
                        try { System.IO.Directory.CreateDirectory(PhotoMode.Folder); Application.OpenURL("file:///" + PhotoMode.Folder.Replace('\\', '/')); }
                        catch { }
                    }));
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Rig Smoothing",
                Keywords = "rig lerp smooth smoothing interpolation jitter fingers snap players floaty snappy",
                IsOn = () => RigLerp.Custom || RigLerp.Fingers > 0f || RigLerp.Snap > 0f,
                OnClick = () =>
                {
                    if (RigLerp.Custom || RigLerp.Fingers > 0f || RigLerp.Snap > 0f) RigLerp.ApplyPreset(1);
                    else RigLerp.ApplyPreset(2);
                },
                Badge = () => { int i = RigLerp.CurrentPreset(); return i >= 0 ? RigLerp.Presets[i].name.ToUpperInvariant() : "CUSTOM"; },
                DrawSettings = () =>
                {
                    var names = RigLerp.Presets.Select(p => p.name).ToArray();
                    for (int row = 0; row < names.Length; row += 3)
                    {
                        var buttons = new List<(string, System.Action)>();
                        for (int k = row; k < Mathf.Min(row + 3, names.Length); k++) { int idx = k; buttons.Add(((RigLerp.CurrentPreset() == idx ? "\u25CF " : "") + names[idx], () => RigLerp.ApplyPreset(idx))); }
                        Ui.ButtonRow(buttons.ToArray());
                    }
                    Ui.Slider("Body (rig lerp)", RigLerp.Shown, 0f, 100f, RigLerp.SetShown);
                    Ui.Info("Left is smoother and floatier, right is snappier and more exact. 50 is the game's own.");
                    Ui.Slider("Fingers", RigLerp.Fingers, 0f, 1f, v => RigLerp.Fingers = v < 0.01f ? 0f : v, 100f, "%");
                    Ui.Slider("Snap distance", RigLerp.Snap, 0f, 10f, v => RigLerp.Snap = v < 0.05f ? 0f : v, 1f, " m");
                    Ui.Info("Snap distance: how far a gorilla may lag behind before it jumps instead of gliding. 0 = the game's own" +
                            (RigLerp.SnapDefault > 0f ? " (" + RigLerp.SnapDefault.ToString("0.0") + " m)" : "") + ".");
                    Ui.Check("Only the player you spectate", RigLerp.OnlyTarget, v => RigLerp.OnlyTarget = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Camera FX",
                Keywords = "fov presets fisheye wide tele zoom look ahead lead pov stabilize horizon punch tag shake after tag follow tagger",
                IsOn = () => cam.LookAhead > 0.001f || cam.PovSmooth > 0.001f || cam.PovLevel || cam.TagPunch || cam.AfterTag != 0,
                OnClick = () =>
                {
                    if (cam.LookAhead > 0.001f || cam.PovSmooth > 0.001f || cam.PovLevel || cam.TagPunch || cam.AfterTag != 0)
                    { cam.LookAhead = 0f; cam.PovSmooth = 0f; cam.PovLevel = false; cam.TagPunch = false; cam.AfterTag = 0; }
                    else { cam.LookAhead = 0.5f; cam.PovSmooth = 0.4f; cam.PovLevel = true; cam.TagPunch = true; }
                },
                DrawSettings = () =>
                {
                    Ui.Section("Lens");
                    var fovs = CasterCamera.FovPresets;
                    for (int row = 0; row < fovs.Length; row += 3)
                    {
                        var buttons = new List<(string, System.Action)>();
                        for (int k = row; k < Mathf.Min(row + 3, fovs.Length); k++) { float f = fovs[k].fov; buttons.Add((fovs[k].name + " " + f.ToString("0"), () => { cam.Fov = f; cam.ResetZoom(); })); }
                        Ui.ButtonRow(buttons.ToArray());
                    }
                    Ui.Slider("FOV transition speed", cam.FovSpeed, 1f, 30f, v => cam.FovSpeed = v);
                    Ui.Section("Follow");
                    Ui.Slider("Look-ahead", cam.LookAhead, 0f, 1f, v => cam.LookAhead = v, 100f, "%");
                    Ui.Info("Aims a little ahead of where the player is going, like a sports broadcast.");
                    Ui.Info("When the player you follow is tagged: " + CasterCamera.AfterTagNames[cam.AfterTag]);
                    Ui.ButtonRow(("\u2039 Previous", () => cam.AfterTag = (cam.AfterTag + 2) % 3), ("Next \u203A", () => cam.AfterTag = (cam.AfterTag + 1) % 3));
                    Ui.Check("Tag punch (shake and FOV kick on tags)", cam.TagPunch, v => cam.TagPunch = v);
                    if (cam.TagPunch)
                    {
                        Ui.Slider("Punch strength", cam.PunchStrength, 0.1f, 1.5f, v => cam.PunchStrength = v, 100f, "%");
                        Ui.Button("Test punch", () => cam.Punch());
                    }
                    Ui.Section("First person (POV)");
                    Ui.Slider("POV stabilizer", cam.PovSmooth, 0f, 1f, v => cam.PovSmooth = v, 100f, "%");
                    Ui.Check("Level horizon", cam.PovLevel, v => cam.PovLevel = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Lens Motion",
                Keywords = "handheld shake wobble breathing dutch angle roll tilt cinematic",
                IsOn = () => cam.Shake > 0.001f || System.Math.Abs(cam.Dutch) > 0.01f,
                OnClick = () =>
                {
                    if (cam.Shake > 0.001f || System.Math.Abs(cam.Dutch) > 0.01f) { cam.Shake = 0f; cam.Dutch = 0f; }
                    else cam.Shake = 0.3f;
                },
                DrawSettings = () =>
                {
                    Ui.Slider("Handheld", cam.Shake, 0f, 1f, v => cam.Shake = v, 100f, "%");
                    Ui.Slider("Dutch angle", cam.Dutch, -20f, 20f, v => cam.Dutch = v, 1f, "\u00B0");
                    Ui.Button("Level", () => { cam.Shake = 0f; cam.Dutch = 0f; });
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Settings",
                Keywords = "lens fov clipping smoothing camera audio listener sound hear rig lerp players smooth jitter",
                DrawSettings = () =>
                {
                    Ui.Slider("Field of view", cam.Fov, 30f, 160f, v => cam.Fov = v);
                    Ui.Slider("Near clipping", cam.NearClip, 0.01f, 0.5f, v => cam.NearClip = v, 100f);
                    Ui.Slider("Move smoothing", cam.MoveSmooth, 0f, 1f, v => cam.MoveSmooth = v, 100f);
                    Ui.Slider("Turn smoothing", cam.TurnSmooth, 0f, 1f, v => cam.TurnSmooth = v, 100f);
                    Ui.Slider("Rig lerp", RigLerp.Shown, 0f, 100f, RigLerp.SetShown);
                    Ui.Check("Scroll wheel zoom", cam.ScrollZoom, v => cam.ScrollZoom = v);
                    if (cam.ScrollZoom)
                    {
                        Ui.Info("Zoom " + Mathf.RoundToInt(100f / Mathf.Max(0.01f, cam.Zoom)) + "%. Scroll to zoom, Shift + scroll moves the follow cam closer, middle click resets.");
                        Ui.Button("Reset zoom", cam.ResetZoom);
                    }
                    Ui.Slider("Speed FOV kick", cam.SpeedFov, 0f, 30f, v => cam.SpeedFov = v);
                    Ui.Check("Camera audio", cam.ListenFromCamera, v => cam.ListenFromCamera = v);
                }
            });
            return col;
        }

        private static Column PlayersColumn(CasterController c)
        {
            var col = new Column { Title = "Players", Empty = "Join a room to see players." };
            var cache = new Dictionary<int, Module>();
            var filter = new Module
            {
                Name = "Team Filter",
                Keywords = "teams only grouped organize",
                IsOn = () => Roster.TeamFilter,
                OnClick = () => Roster.TeamFilter = !Roster.TeamFilter,
                DrawSettings = () =>
                {
                    Ui.Check("Only show the two teams", Roster.TeamFilter, v => Roster.TeamFilter = v);
                    if (Roster.Replaying)
                    {
                        // A replay's teams are the ones it recorded.
                        Ui.Info(Roster.TeamSource);
                        return;
                    }
                    Ui.Section("Teams");
                    if (Roster.Players.Count == 0) Ui.Info("Join a room to pick players.");
                    foreach (var p in Roster.Players.OrderBy(x => x.Name, System.StringComparer.OrdinalIgnoreCase).ToList())
                    {
                        int actor = p.Actor;
                        Ui.TeamPick(Str.Clean(p.Name), p.Color, Roster.PickOf(actor), t => Roster.SetPick(actor, t));
                    }
                    if (Roster.Picks.Count > 0) Ui.Button("Clear picks", Roster.Picks.Clear);
                    else if (Roster.Players.Count > 0) Ui.Info(Roster.TeamSource);
                }
            };
            var checks = new Module
            {
                Name = "Player Checks",
                Keywords = "adb cheat quest fps ping flags checks system properties cpu gpu refresh swap interval phase sync prediction headlock",
                IsOn = () => PlayerChecks.Enabled != null && PlayerChecks.Enabled.Value,
                OnClick = () => { if (PlayerChecks.Enabled != null) PlayerChecks.Enabled.Value = !PlayerChecks.Enabled.Value; },
                Badge = () =>
                {
                    int n = PlayerChecks.All.Count(i => i.Flagged);
                    return n > 0 ? n + " FLAGGED" : "";
                },
                BadgeColor = () => new Color(1f, 0.71f, 0.28f),
                DrawSettings = () =>
                {
                    if (PlayerChecks.Enabled == null) { Ui.Info("Player Checks didn't start (see BepInEx's log)."); return; }
                    if (!PlayerChecks.Hooked) Ui.Info("Couldn't hook this game version; nothing can be read.");
                    Ui.Check("On name tags", PlayerChecks.OnNameTags.Value, v => PlayerChecks.OnNameTags.Value = v);
                    Ui.Check("In the player list", PlayerChecks.InPlayerList.Value, v => PlayerChecks.InPlayerList.Value = v);
                    Ui.Check("Log to file", PlayerChecks.LogToFile.Value, v => PlayerChecks.LogToFile.Value = v);
                    Ui.Section("This room");
                    var all = PlayerChecks.All.OrderByDescending(i => i.Flagged).ThenBy(i => i.Name, System.StringComparer.OrdinalIgnoreCase).ToList();
                    if (all.Count == 0) Ui.Info("No stats yet. Join a room with other players.");
                    foreach (var i in all) Ui.Info((i.Flagged ? "<color=#FFB547>!</color>  " : "") + Str.Clean(i.Name) + "  \u00B7  " + PlayerChecks.Describe(i));
                    Ui.Info("ADB = a Quest's system properties were changed from the defaults (CPU / GPU level, refresh rate, swap interval, phase sync, prediction, headlock). A signal to look closer, not proof.");
                }
            };
            col.Dynamic = () =>
            {
                var list = new List<Module> { filter, checks };
                foreach (var p in Roster.Ordered)
                {
                    int actor = p.Actor;
                    if (!cache.TryGetValue(actor, out var m))
                    {
                        m = new Module
                        {
                            IsOn = () => c.Camera.IsTarget(Roster.ByActor(actor)),
                            OnClick = () =>
                            {
                                var target = Roster.ByActor(actor);
                                if (target != null) c.Camera.Follow(target);
                            },
                            Swatch = () =>
                            {
                                var who = Roster.ByActor(actor);
                                if (who == null) return null;
                                return who.Team > 0 ? who.TeamColor : who.Color;
                            },
                            Badge = () =>
                            {
                                string check = PlayerChecks.Badge(actor);
                                string role = Roster.ByActor(actor)?.Tagged == true ? "TAGGER" : "";
                                return check.Length > 0 && role.Length > 0 ? check + "  " + role : check + role;
                            },
                            BadgeColor = () => PlayerChecks.Badge(actor).Length > 0 ? new Color(1f, 0.71f, 0.28f) : Dev.Bad,
                            DrawSettings = () =>
                            {
                                var info = PlayerChecks.Get(actor);
                                Ui.Info(info == null ? "No stats from this player yet." : PlayerChecks.Describe(info));
                            }
                        };
                        cache[actor] = m;
                    }
                    m.Name = (p.Index >= 0 ? p.Index.ToString() : "-") + "  " + Str.Clean(p.Name) + (p.IsLocal ? "  (you)" : "");
                    m.Tip = (p.IsLocal ? "Follow your own gorilla" : "Spectate " + Str.Clean(p.Name)) +
                            (p.Index >= 0 ? $". Press {p.Index} on the keyboard to do the same." : ".") +
                            (p.Team > 0 ? $" Team: {Str.Clean(p.TeamName)}." : "") + (p.Tagged ? " Tagged." : "");
                    m.Keywords = "player follow " + p.Name;
                    list.Add(m);
                }
                return list;
            };
            return col;
        }

        private static Column OverlaysColumn(CasterController c)
        {
            var o = c.Overlays;
            var col = new Column { Title = "Overlays" };
            col.Modules.Add(new Module
            {
                Name = "Score Bar",
                Keywords = "scoreboard timer points",
                IsOn = () => o.ScoreBar,
                OnClick = () => o.ScoreBar = !o.ScoreBar,
                DrawSettings = () =>
                {
                    Ui.Options("Style", o.ScoreBarStyle, Overlays.ScoreBarStyles, i => o.ScoreBarStyle = i);
                    Ui.Options("Position", o.ScoreBarBottom ? 1 : 0, new[] { "Top", "Bottom" }, i => o.ScoreBarBottom = i == 1);
                    Ui.Slider("Size", o.ScoreBarSize, Overlays.ScoreBarMin, Overlays.ScoreBarMax, v => o.ScoreBarSize = v, 100f, "%");
                    if (o.ScoreBarStyle == 1)
                        Ui.Info("Team names come from Match > Score, or the Auto Ref. A team with no name shows its diamond's color, like BLUE.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Player List",
                Keywords = "scoreboard players ping",
                IsOn = () => o.PlayerList,
                OnClick = () => o.PlayerList = !o.PlayerList,
                DrawSettings = () =>
                {
                    Ui.Check("Team filter (teams only, grouped)", Roster.TeamFilter, v => Roster.TeamFilter = v);
                    Ui.Options("Side", o.PlayerListRight ? 1 : 0, new[] { "Left", "Right" }, i => o.PlayerListRight = i == 1);
                    Ui.Slider("Size", o.PlayerListSize, 0.7f, 1.4f, v => o.PlayerListSize = v, 100f, "%");
                    Ui.Check("Show ping", o.ShowPing, v => o.ShowPing = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Name Tags",
                Keywords = "nametags labels f3",
                IsOn = () => c.Nametags.Enabled,
                OnClick = () => c.Nametags.Enabled = !c.Nametags.Enabled,
                DrawSettings = () =>
                {
                    Ui.Check("Username", c.Nametags.ShowName, v => c.Nametags.ShowName = v);
                    Ui.Check("FPS", c.Nametags.ShowFps, v => c.Nametags.ShowFps = v);
                    Ui.Check("Platform", c.Nametags.ShowPlatform, v => c.Nametags.ShowPlatform = v);
                    Ui.Slider("Size", c.Nametags.Size, 0.5f, 2.5f, v => c.Nametags.Size = v, 100f, "%");
                    Ui.Check("Show through walls", c.Nametags.ThroughWalls, v => c.Nametags.ThroughWalls = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Minimap",
                Keywords = "map radar top down overview",
                IsOn = () => c.Minimap.Enabled,
                OnClick = () => c.Minimap.Enabled = !c.Minimap.Enabled,
                DrawSettings = () =>
                {
                    var m = c.Minimap;
                    Ui.Options("Corner", m.Corner >= 2 ? 1 : 0, new[] { "Top", "Bottom" }, i => m.Corner = i * 2 + m.Corner % 2);
                    Ui.Options("", m.Corner % 2, new[] { "Left", "Right" }, i => m.Corner = (m.Corner >= 2 ? 2 : 0) + i);
                    Ui.Slider("Size", m.Size, 0.6f, 2f, v => m.Size = v, 100f, "%");
                    Ui.Slider("Zoom (m)", m.Zoom, 5f, 80f, v => m.Zoom = v);
                    Ui.Check("Turn with view", m.TurnWithView, v => m.TurnWithView = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Hide Overlays",
                Keywords = "clean feed f4",
                IsOn = () => o.HideAll,
                OnClick = () => o.HideAll = !o.HideAll
            });
            return col;
        }

        private static Column MatchColumn(CasterController c)
        {
            var clock = c.Clock;
            var col = new Column { Title = "Match" };
            col.Modules.Add(new Module
            {
                Name = "Timer",
                Keywords = "clock time lap start reset",
                IsOn = () => c.View.Running,
                // No click-to-start on the row: clicking it opens the buttons below, so a stray click can't start or
                // stop the clock.
                DrawSettings = () =>
                {
                    if (c.View.Linked)
                    {
                        Ui.Info("Following the auto referee.");
                        return;
                    }
                    Ui.Info("Time " + TimeFmt.Clock(clock.Time) + (double.IsNaN(clock.Lap) ? "" : "   to beat " + TimeFmt.Clock(clock.Lap)));
                    Ui.ButtonRow(("Start", clock.Start), ("Pause", () => clock.Running = false), ("Reset", clock.Reset));
                    Ui.ButtonRow(("Set time to beat", clock.SetLap), ("Clear", clock.ClearLap));
                    Ui.Slider("Head start (s)", clock.HeadStart, 0f, 30f, v => clock.HeadStart = v);
                    Ui.Slider("Time cap (s)", clock.Cap, 30f, 600f, v => clock.Cap = Mathf.Round(v / 5f) * 5f);
                    Ui.Slider("Close call (s)", clock.Margin, 0f, 5f, v => clock.Margin = v);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Score",
                Keywords = "points teams names",
                DrawSettings = () =>
                {
                    if (c.View.Linked)
                    {
                        Ui.Info($"Following the referee: {Str.Clean(c.View.NameA)} {c.View.PointsA} - {c.View.PointsB} {Str.Clean(c.View.NameB)}.");
                        return;
                    }
                    Ui.Section("Left team");
                    clock.NameA = Ui.Field("caster-team-a", clock.NameA, 12).ToUpperInvariant();
                    Ui.ButtonRow(("+1", () => clock.PointsA++), ("-1", () => clock.PointsA = Mathf.Max(0, clock.PointsA - 1)));
                    Ui.Section("Right team");
                    clock.NameB = Ui.Field("caster-team-b", clock.NameB, 12).ToUpperInvariant();
                    Ui.ButtonRow(("+1", () => clock.PointsB++), ("-1", () => clock.PointsB = Mathf.Max(0, clock.PointsB - 1)));
                    GUILayout.Space(4);
                    Ui.Button("Reset points", clock.ResetPoints);
                }
            });
            // All-in-One: the Auto Ref panel opens from here.
            col.Modules.Add(new Module
            {
                Name = "Auto Ref",
                Keywords = "auto ref referee rounds teams score countdown announcer panel",
                OnClick = () =>
                {
                    c.Gui.Visible = false;
                    Suite.OpenReferee();
                },
                Badge = () => Suite.Referee == null ? "UNAVAILABLE" : AutoRef.Settings.RefereeOn ? "ON" : "OFF",
                // Green while it's on; red (like every other badge) while off or when it couldn't start.
                BadgeColor = () => Suite.Referee != null && AutoRef.Settings.RefereeOn ? Dev.Good : Dev.Bad,
                DrawSettings = () =>
                {
                    if (Suite.Referee == null)
                    {
                        Ui.Info("The Auto Ref didn't start. BepInEx's log says why.");
                        return;
                    }
                    var referee = Suite.Referee;
                    Ui.Check("Referee on", AutoRef.Settings.RefereeOn, v => referee.SetAutoReferee(v));
                    Ui.Info(AutoRef.Settings.RefereeOn
                        ? "On: it runs rounds, controls tags and who's lava, stuns and talks, and the score bar follows it."
                        : "Off: fully off. It doesn't touch the lobby at all; tags, lava and voice are all the game's own.");
                    Ui.Button("Open referee panel", () =>
                    {
                        c.Gui.Visible = false;
                        Suite.OpenReferee();
                    });
                }
            });
            return col;
        }

        private static Column ClientColumn(CasterController c)
        {
            var cam = c.Camera;
            var col = new Column { Title = "Client" };
            col.Modules.Add(new Module
            {
                Name = "Room",
                Keywords = "join code disconnect lobby",
                IsOn = () => NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom,
                DrawSettings = () =>
                {
                    bool inRoom = NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom;
                    if (inRoom)
                    {
                        Ui.Button("Disconnect", () => c.Room.Disconnect(), danger: true);
                        return;
                    }
                    c.RoomCode = RoomLink.Sanitize(Ui.Field("caster-room-code", c.RoomCode, RoomLink.MaxLength));
                    Ui.ButtonRow(
                        (c.Room.Busy ? "Joining..." : "Join", () => c.Room.Join(c.RoomCode)),
                        ("Paste", () => c.RoomCode = RoomLink.Sanitize(GUIUtility.systemCopyBuffer)));
                    if (!string.IsNullOrEmpty(c.Room.Status)) Ui.Info(c.Room.Status);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "WASD Move",
                Keywords = "wasd move fly walk keyboard pc movement",
                IsOn = () => c.Pc.Move,
                OnClick = () => c.Pc.SetMove(!c.Pc.Move, cam),
                DrawSettings = () =>
                {
                    Ui.Slider("Speed", c.Pc.Speed, 1f, 20f, v => c.Pc.Speed = v);
                    if (!PcControls.Allowed) Ui.Info("Only works in private rooms.");
                    else if (c.Pc.Move && cam.Mode != CamMode.Regular && cam.Mode != CamMode.FirstPerson) Ui.Info("Paused while the camera is in Freecam, Spectator or Orbit.");
                }
            });
            col.Modules.Add(new Module
            {
                Name = "PC Clicker",
                Keywords = "click mouse buttons press computer pc",
                IsOn = () => c.Pc.Clicker,
                OnClick = () => c.Pc.Clicker = !c.Pc.Clicker,
                DrawSettings = () =>
                {
                    if (!PcControls.Allowed) Ui.Info("Only works in private rooms.");
                    else if (!string.IsNullOrEmpty(c.Pc.ClickStatus)) Ui.Info(c.Pc.ClickStatus);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Streamproof",
                Keywords = "stream proof obs discord record capture screenshare hide menu",
                IsOn = () => c.Proof.Enabled,
                OnClick = c.Proof.Toggle,
                Badge = () => c.Proof.Error.Length > 0 ? "UNAVAILABLE" : ""
            });
            col.Modules.Add(new Module
            {
                Name = "Configs",
                Keywords = "config configs save load json camera overlays theme settings preset everything",
                DrawSettings = () =>
                {
                    var cf = c.Configs;
                    cf.Name = CasterConfigs.Clean(Ui.Field("caster-config-name", cf.Name, CasterConfigs.MaxName));
                    Ui.ButtonRow((cf.Exists(cf.Name) ? "Overwrite" : "Save", () => cf.Save(c)), ("Open folder", cf.OpenFolder));
                    var files = cf.Files;
                    if (files.Count == 0) Ui.Info("No saved configs yet.");
                    else
                    {
                        Ui.Section("Load");
                        foreach (var f in files.Take(12).ToList())
                        {
                            string n = f;
                            Ui.Button(n, () => cf.Load(c, n));
                        }
                    }
                    if (!string.IsNullOrEmpty(cf.Status)) Ui.Info(cf.Status);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Menu",
                Keywords = "menu scale size backdrop toasts layout reset ui",
                DrawSettings = () =>
                {
                    Ui.Slider("Menu size", c.Gui.Scale, 0.7f, 1.4f, v => { c.Gui.Scale = Mathf.Round(v * 20f) / 20f; c.Gui.Layout(); }, 100f, "%");
                    Ui.Check("Dim the game behind the menu", ClickGui.Backdrop, v => ClickGui.Backdrop = v);
                    Ui.Check("Hotkey pop-ups", Toasts.Enabled, v => Toasts.Enabled = v);
                    Ui.Button("Reset panel layout", c.Gui.ResetLayout);
                }
            });
            col.Modules.Add(new Module
            {
                Name = "Themes",
                Keywords = "theme palette color accent dark light",
                DrawSettings = Ui.ThemePicker
            });
            col.Modules.Add(new Module
            {
                Name = "Keybinds",
                Keywords = "hotkeys keys controls",
                DrawSettings = () =>
                {
                    Ui.Key("Menu", Plugin.MenuKey.Value.ToString());
                    Ui.Key("Camera mode", "L / R Ctrl");
                    Ui.Key("Shaders on / off", "F5");
                    Ui.Key("Compare with raw game", "Shift+F5 (hold)");
                    Ui.Key("Next / previous look", "F7 / Shift+F7");
                    Ui.Key("Letterbox", "F8");
                    Ui.Key("Go to shot", "Alt+1-4");
                    Ui.Key("Save shot", "Alt+Shift+1-4");
                    Ui.Key("Camera path play / stop", "Alt+0");
                    Ui.Key("Picture in picture", "F6");
                    Ui.Key("Leaderboard", "F9");
                    Ui.Key("Scene card", "F10");
                    Ui.Key("First person", "F2");
                    Ui.Key("Name tags", "F3");
                    Ui.Key("Hide overlays", "F4");
                    Ui.Key("Spectate player", "0 - 9");
                    Ui.Key("Next / previous player", "] / [   PgDn / PgUp   Mouse side buttons   D-pad");
                    Ui.Key("Zoom", "Scroll (Shift: follow distance, middle click resets)");
                    Ui.Key("Photo", "F12");
                    Ui.Key("Points left", "F / G");
                    Ui.Key("Points right", "H / J");
                    Ui.Key("Freecam move", "W A S D Q E");
                    Ui.Key("Freecam look", "RMB / Arrows");
                    Ui.Key("Spectator camera move", "W A S D Q E");
                    Ui.Key("Spectator camera reset", "R");
                    Ui.Key("Timer", "V B N M");
                    Ui.Key("WASD move", "W A S D Q E");
                    Ui.Key("WASD move look", "RMB");
                    Ui.Key("PC clicker", "Left mouse");
                    if (AutoRef.Settings.ToggleKey != null) Ui.Key("Auto Ref panel", AutoRef.Settings.ToggleKey.Value.ToString());
                    if (Suite.Replay != null)
                    {
                        Ui.Key("Replay play / pause", "P");
                        Ui.Key("Replay seek / speed", "[  ]  -  =");
                    }
                }
            });
            return col;
        }
    }
}
