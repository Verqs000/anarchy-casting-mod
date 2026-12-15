using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>One setting from a part's settings file (Caster, Auto Ref or Replay), as it's written in that file.</summary>
    [Serializable]
    internal sealed class SavedSetting
    {
        public string part = "";
        public string section = "";
        public string key = "";
        public string value = "";
    }

    /// <summary>
    /// Everything in a saved config (Tab > Client > Configs): the camera, the overlays, name tags and minimap, the
    /// match clock and team names, the client toggles, the theme, the replay options, whether the Auto Ref is on, and
    /// every setting in the Caster, Auto Ref and Replay settings files (keys, announcer, rounds, recording sound...).
    ///
    /// The camera fields keep their old names, so configs saved before (camera only) still load; whatever a config
    /// doesn't have stays as it is.
    /// </summary>
    [Serializable]
    internal sealed class CasterConfig
    {
        public int version = 3;

        // Camera
        public string mode = "";
        public float fieldOfView;
        public float nearClip;
        public float moveSmoothing;
        public float turnSmoothing;
        public float freecamSpeed;
        public float mouseSensitivity;
        public bool trackHead;
        public bool firstPerson;
        public Vector3 followOffset;
        public bool autoDirector;
        public float directorSeconds;
        public bool cameraAudio;
        public float rigLerp;

        // Players
        public bool teamFilter;

        // Overlays
        public bool scoreBar;
        public bool scoreBarBottom;
        public float scoreBarSize;
        public bool playerList;
        public bool playerListRight;
        public float playerListSize;
        public bool showPing;
        public bool nameTags;
        public bool nameTagUsername;
        public bool nameTagFps;
        public bool nameTagPlatform;
        public float nameTagSize;
        public bool nameTagThroughWalls;
        public bool minimap;
        public int minimapCorner;
        public float minimapSize;
        public float minimapZoom;
        public bool minimapTurnWithView;
        public bool hideOverlays;

        // Match
        public float timerHeadStart;
        public float timerCap;
        public float timerCloseCall;
        public string teamNameA = "";
        public string teamNameB = "";
        public bool refereeOn;

        // Replay
        public float replaySamplesPerSecond;
        public bool replayHideLivePlayers;
        public bool replayPlayInBrowser;

        // Client
        public bool wasdMove;
        public float wasdSpeed;
        public bool pcClicker;
        public bool streamproof;
        public string themePalette = "";
        public string themeAccent = "";
        public string themeFont = "";
        public bool themeParticles;
        public bool themeGlow;

        // Camera (Pro)
        public float orbitSpeed = 18f;
        public float orbitRadius = 2.6f;
        public float orbitHeight = 0.9f;
        public float speedFov;
        public bool cutOnSwitch;
        public Vector3[] shotPos = new Vector3[4];
        public Vector2[] shotRot = new Vector2[4];
        public bool[] shotSet = new bool[4];
        public float shake;
        public float dutch;
        public float pathSeconds = 4f;
        public bool pathLoop = true;

        // Pro broadcast
        public bool pipOn;
        public bool drone;
        public float droneInertia = 0.55f, droneBank = 1f;
        public bool timeOverride, hideOwnRig;
        public bool timeCycle;
        public bool scrollZoom = true, photoOn = true, photoHideOverlays;
        public bool acOn = true, acSelf, acToasts = true, acMarkers = true, acLog = true, acReach, acHeads, acWatch = true, acAutoWatch = true;
        public float acTolerance = 1f;
        public float rigFingers, rigSnap, lookAhead, povSmooth, fovSpeed = 8f, punchStrength = 0.6f;
        public bool rigOnlyTarget, povLevel, tagPunch;
        public int afterTag;
        public int photoCountdown, photoScale = 1;
        public float timeCycleSeconds = 20f;
        public bool leavesOn, skyOn, cloudsOn, tintOn, fogOn, gameRain, snowOn, rainOn, thunderOn;
        public string leavesLook = "Ruby", skyLook = "Galaxy", cloudsLook = "Pink Clouds";
        public float leavesDetail = 0.5f, leavesScale = 1f, tintHue = 280f, tintSat = 0.45f, tintAmount = 0.5f, tintBright = 1f;
        public float fogHue = 280f, fogSat = 0.3f, fogValue = 0.55f, fogDensity = 0.02f, weatherAmount = 0.6f, thunderEvery = 25f, thunderVolume = 0.7f;
        public int timeIndex;
        public bool chatOn, joinFeed = true, chaseMeter = true, talkIcons = true;
        public string chatChannel = "";
        public int chatRows = 8, chatCorner = 2;
        public float chatSeconds = 30f;
        public bool obsOn, obsSceneWithCards = true, obsReplayOnTag;
        public string obsHost = "127.0.0.1", obsPassword = "", obsGameScene = "", obsCardScene = "";
        public int obsPort = 4455;
        public float obsReplayDelay = 2f;
        public bool remoteOn, remoteLan, markersOn = true, markerChapters = true;
        public int remotePort = 7272;
        public string remoteKey = "";
        public int pipSubject;
        public int pipCorner = 1;
        public float pipSize = 0.26f;
        public bool pipHalfRate = true;
        public int boardRows = 8;
        public int sceneKind;
        public string sceneTitle = "";
        public string sceneSubtitle = "";
        public bool sceneCountdown = true;
        public float sceneMinutes = 5f;
        public float sceneDim = 0.82f;

        // Broadcast
        public bool letterbox;
        public float letterboxSize = 0.1f;
        public bool targetCard = true;
        public bool cardSpeed = true;
        public float cardSize = 1f;
        public bool tagFeed = true;
        public bool feedLeft;
        public float feedSeconds = 5f;
        public int transition = 1;
        public bool liveBug;
        public string eventName = "";

        // Native URP shader tier
        public bool nativeOn = true;
        public ShaderSettings native;

        // Menu
        public float menuScale = 1f;
        public bool menuBackdrop = true;
        public bool toasts = true;

        // The Caster, Auto Ref and Replay settings files.
        public List<SavedSetting> settings = new List<SavedSetting>();

        public static CasterConfig From(CasterController c)
        {
            var cam = c.Camera;
            var o = c.Overlays;
            var tags = c.Nametags;
            var map = c.Minimap;
            var clock = c.Clock;
            var replay = Suite.Replay;
            var cfg = new CasterConfig
            {
                mode = cam.Mode.ToString(),
                fieldOfView = cam.Fov,
                nearClip = cam.NearClip,
                moveSmoothing = cam.MoveSmooth,
                turnSmoothing = cam.TurnSmooth,
                freecamSpeed = cam.FreeSpeed,
                mouseSensitivity = cam.MouseSensitivity,
                trackHead = cam.TrackHead,
                firstPerson = cam.FollowFirstPerson,
                followOffset = cam.FollowNudge,
                autoDirector = cam.AutoDirector,
                directorSeconds = cam.DirectorSeconds,
                cameraAudio = cam.ListenFromCamera,
                rigLerp = RigLerp.Custom ? RigLerp.Value : 0f,

                teamFilter = Roster.TeamFilter,

                scoreBar = o.ScoreBar,
                scoreBarBottom = o.ScoreBarBottom,
                scoreBarSize = o.ScoreBarSize,
                playerList = o.PlayerList,
                playerListRight = o.PlayerListRight,
                playerListSize = o.PlayerListSize,
                showPing = o.ShowPing,
                nameTags = tags.Enabled,
                nameTagUsername = tags.ShowName,
                nameTagFps = tags.ShowFps,
                nameTagPlatform = tags.ShowPlatform,
                nameTagSize = tags.Size,
                nameTagThroughWalls = tags.ThroughWalls,
                minimap = map.Enabled,
                minimapCorner = map.Corner,
                minimapSize = map.Size,
                minimapZoom = map.Zoom,
                minimapTurnWithView = map.TurnWithView,
                hideOverlays = o.HideAll,

                timerHeadStart = clock.HeadStart,
                timerCap = clock.Cap,
                timerCloseCall = clock.Margin,
                teamNameA = clock.NameA,
                teamNameB = clock.NameB,
                refereeOn = AutoRef.Settings.AutoReferee != null && AutoRef.Settings.RefereeOn,

                replaySamplesPerSecond = replay != null ? replay.Recorder.Rate : 30f,
                replayHideLivePlayers = replay == null || replay.Player.HideLive,
                replayPlayInBrowser = DevicularReplay.Menu.PlayInBrowser,

                wasdMove = c.Pc.Move,
                wasdSpeed = c.Pc.Speed,
                pcClicker = c.Pc.Clicker,
                streamproof = c.Proof.Enabled,
                themePalette = Dev.Theme.Name,
                themeAccent = Dev.AccentChoice.Name,
                themeFont = Dev.Fonts[Mathf.Clamp(Dev.FontChoice, 0, Dev.Fonts.Length - 1)],
                themeParticles = Dev.ParticlesOn,
                themeGlow = Dev.GlowOn
            };
            cfg.orbitSpeed = cam.OrbitSpeed;
            cfg.orbitRadius = cam.OrbitRadius;
            cfg.orbitHeight = cam.OrbitHeight;
            cfg.speedFov = cam.SpeedFov;
            cfg.cutOnSwitch = cam.CutOnSwitch;
            cfg.shotPos = (Vector3[])cam.ShotPos.Clone();
            cfg.shotRot = (Vector2[])cam.ShotRot.Clone();
            cfg.shotSet = (bool[])cam.ShotSet.Clone();
            cfg.shake = cam.Shake;
            cfg.dutch = cam.Dutch;
            cfg.pathSeconds = cam.PathSeconds;
            cfg.pathLoop = cam.PathLoop;
            cfg.pipOn = c.Pip.On;
            cfg.drone = c.Camera.Drone;
            cfg.droneInertia = c.Camera.DroneInertia;
            cfg.droneBank = c.Camera.DroneBank;
            cfg.timeOverride = WorldTime.Override;
            cfg.timeIndex = WorldTime.Index;
            cfg.hideOwnRig = OwnRig.Hide;
            cfg.timeCycle = WorldTime.Cycle;
            cfg.scrollZoom = c.Camera.ScrollZoom;
            cfg.rigFingers = RigLerp.Fingers; cfg.rigSnap = RigLerp.Snap; cfg.rigOnlyTarget = RigLerp.OnlyTarget;
            cfg.lookAhead = c.Camera.LookAhead; cfg.povSmooth = c.Camera.PovSmooth; cfg.povLevel = c.Camera.PovLevel; cfg.fovSpeed = c.Camera.FovSpeed;
            cfg.tagPunch = c.Camera.TagPunch; cfg.punchStrength = c.Camera.PunchStrength; cfg.afterTag = c.Camera.AfterTag;
            cfg.acOn = AntiCheat.On; cfg.acSelf = AntiCheat.CheckSelf; cfg.acToasts = AntiCheat.Toasts; cfg.acMarkers = AntiCheat.Markers; cfg.acLog = AntiCheat.LogFile;
            cfg.acReach = AntiCheat.ReachLines; cfg.acHeads = AntiCheat.WarnAboveHeads; cfg.acWatch = AntiCheat.WatchlistOn; cfg.acAutoWatch = AntiCheat.AutoWatchlist; cfg.acTolerance = AntiCheat.Tolerance;
            cfg.photoOn = PhotoMode.On; cfg.photoCountdown = PhotoMode.Countdown; cfg.photoScale = PhotoMode.Scale; cfg.photoHideOverlays = PhotoMode.HideOverlays;
            cfg.timeCycleSeconds = WorldTime.CycleSeconds;
            cfg.leavesOn = WorldFx.LeavesOn; cfg.leavesLook = WorldFx.LeavesLook; cfg.leavesDetail = WorldFx.LeavesDetail; cfg.leavesScale = WorldFx.LeavesScale;
            cfg.skyOn = WorldFx.SkyOn; cfg.skyLook = WorldFx.SkyLook; cfg.cloudsOn = WorldFx.CloudsOn; cfg.cloudsLook = WorldFx.CloudsLook;
            cfg.tintOn = WorldFx.TintOn; cfg.tintHue = WorldFx.TintHue; cfg.tintSat = WorldFx.TintSat; cfg.tintAmount = WorldFx.TintAmount; cfg.tintBright = WorldFx.TintBright;
            cfg.fogOn = WorldFx.FogOn; cfg.fogHue = WorldFx.FogHue; cfg.fogSat = WorldFx.FogSat; cfg.fogValue = WorldFx.FogValue; cfg.fogDensity = WorldFx.FogDensity;
            cfg.gameRain = WorldFx.GameRain; cfg.snowOn = WorldFx.Snow; cfg.rainOn = WorldFx.Rain; cfg.thunderOn = WorldFx.Thunder;
            cfg.weatherAmount = WorldFx.WeatherAmount; cfg.thunderEvery = WorldFx.ThunderEvery; cfg.thunderVolume = WorldFx.ThunderVolume;
            cfg.chatOn = c.Chat.On;
            cfg.chatChannel = c.Chat.Channel;
            cfg.chatRows = c.Chat.Rows;
            cfg.chatCorner = c.Chat.Corner;
            cfg.chatSeconds = c.Chat.Seconds;
            cfg.joinFeed = c.Joins.On;
            cfg.chaseMeter = c.Chase.On;
            cfg.talkIcons = c.Talk.On;
            cfg.obsOn = c.Obs.On;
            cfg.obsHost = c.Obs.Host;
            cfg.obsPort = c.Obs.Port;
            cfg.obsPassword = c.Obs.Password;
            cfg.obsGameScene = c.Obs.GameScene;
            cfg.obsCardScene = c.Obs.CardScene;
            cfg.obsSceneWithCards = c.Obs.SceneWithCards;
            cfg.obsReplayOnTag = c.Obs.ReplayOnTag;
            cfg.obsReplayDelay = c.Obs.ReplayDelay;
            cfg.remoteOn = c.Remote.On;
            cfg.remoteLan = c.Remote.Lan;
            cfg.remotePort = c.Remote.Port;
            cfg.remoteKey = c.Remote.Key;
            cfg.markersOn = c.Marks.On;
            cfg.markerChapters = c.Marks.ObsChapters;
            cfg.pipSubject = c.Pip.Subject;
            cfg.pipCorner = c.Pip.Corner;
            cfg.pipSize = c.Pip.Size;
            cfg.pipHalfRate = c.Pip.HalfRate;
            cfg.boardRows = c.Stats.Rows;
            cfg.sceneKind = c.Scenes.Kind;
            cfg.sceneTitle = c.Scenes.CustomTitle ?? "";
            cfg.sceneSubtitle = c.Scenes.Subtitle ?? "";
            cfg.sceneCountdown = c.Scenes.Countdown;
            cfg.sceneMinutes = c.Scenes.Minutes;
            cfg.sceneDim = c.Scenes.Dim;
            var k = c.Cine;
            cfg.letterbox = k.Letterbox;
            cfg.letterboxSize = k.LetterboxSize;
            cfg.targetCard = k.TargetCard;
            cfg.cardSpeed = k.CardSpeed;
            cfg.cardSize = k.CardSize;
            cfg.tagFeed = k.TagFeed;
            cfg.feedLeft = k.FeedLeft;
            cfg.feedSeconds = k.FeedSeconds;
            cfg.transition = k.Transition;
            cfg.liveBug = k.LiveBug;
            cfg.eventName = k.EventName ?? "";
            cfg.nativeOn = c.Shaders.Enabled;
            cfg.native = c.Shaders.S.Clone();
            cfg.menuScale = c.Gui.Scale;
            cfg.menuBackdrop = ClickGui.Backdrop;
            cfg.toasts = Toasts.Enabled;
            foreach (var part in Suite.SettingsFiles)
                foreach (var kv in part.Value)
                    cfg.settings.Add(new SavedSetting
                    {
                        part = part.Key,
                        section = kv.Key.Section,
                        key = kv.Key.Key,
                        value = kv.Value.GetSerializedValue()
                    });
            return cfg;
        }

        /// <summary>Puts everything in this config back. Returns how many settings-file values couldn't be applied.</summary>
        public int ApplyTo(CasterController c)
        {
            // The settings files first, so the menu key, score bar style, Auto Ref rules and recording sound are in
            // place before anything below reads them.
            int failed = 0;
            foreach (var s in settings ?? new List<SavedSetting>())
            {
                if (s == null || !Suite.SettingsFiles.TryGetValue(s.part ?? "", out var file)) continue;
                var def = new ConfigDefinition(s.section ?? "", s.key ?? "");
                if (!file.ContainsKey(def)) continue;
                var entry = file[def];
                try
                {
                    if (entry.GetSerializedValue() != s.value) entry.SetSerializedValue(s.value ?? "");
                }
                catch (Exception e)
                {
                    failed++;
                    Plugin.Log?.LogWarning($"Configs: couldn't set {s.part} [{s.section}] {s.key}: {e.Message}");
                }
            }

            var cam = c.Camera;
            cam.Fov = Mathf.Clamp(fieldOfView, 30f, 160f);
            cam.NearClip = Mathf.Clamp(nearClip, 0.01f, 0.5f);
            cam.MoveSmooth = Mathf.Clamp01(moveSmoothing);
            cam.TurnSmooth = Mathf.Clamp01(turnSmoothing);
            cam.FreeSpeed = Mathf.Clamp(freecamSpeed, 1f, 20f);
            cam.MouseSensitivity = Mathf.Clamp(mouseSensitivity, 0.03f, 0.6f);
            cam.TrackHead = trackHead;
            cam.FollowFirstPerson = firstPerson;
            cam.FollowNudge = new Vector3(
                Mathf.Clamp(followOffset.x, -2.5f, 2.5f),
                Mathf.Clamp(followOffset.y, -1.2f, 2.5f),
                Mathf.Clamp(followOffset.z, -3f, 1.4f));
            cam.AutoDirector = autoDirector;
            cam.DirectorSeconds = Mathf.Clamp(directorSeconds, 3f, 20f);
            cam.ListenFromCamera = cameraAudio;
            if (rigLerp > 0f) RigLerp.Set(rigLerp);
            else if (RigLerp.Custom) RigLerp.ResetToGame();
            if (!string.IsNullOrEmpty(mode) && Enum.TryParse(mode, true, out CamMode m) && m != cam.Mode) cam.SetMode(m);

            Roster.TeamFilter = teamFilter;

            var o = c.Overlays;
            o.ScoreBar = scoreBar;
            o.ScoreBarBottom = scoreBarBottom;
            o.ScoreBarSize = Mathf.Clamp(scoreBarSize, Overlays.ScoreBarMin, Overlays.ScoreBarMax);
            o.PlayerList = playerList;
            o.PlayerListRight = playerListRight;
            o.PlayerListSize = Mathf.Clamp(playerListSize, 0.7f, 1.4f);
            o.ShowPing = showPing;
            o.HideAll = hideOverlays;
            var tags = c.Nametags;
            tags.Enabled = nameTags;
            tags.ShowName = nameTagUsername;
            tags.ShowFps = nameTagFps;
            tags.ShowPlatform = nameTagPlatform;
            tags.Size = Mathf.Clamp(nameTagSize, 0.5f, 2.5f);
            tags.ThroughWalls = nameTagThroughWalls;
            var map = c.Minimap;
            map.Enabled = minimap;
            map.Corner = Mathf.Clamp(minimapCorner, 0, 3);
            map.Size = Mathf.Clamp(minimapSize, 0.6f, 2f);
            map.Zoom = Mathf.Clamp(minimapZoom, 5f, 80f);
            map.TurnWithView = minimapTurnWithView;

            var clock = c.Clock;
            clock.HeadStart = Mathf.Clamp(timerHeadStart, 0f, 30f);
            clock.Cap = Mathf.Clamp(timerCap, 30f, 600f);
            clock.Margin = Mathf.Clamp(timerCloseCall, 0f, 5f);
            if (!string.IsNullOrEmpty(teamNameA)) clock.NameA = teamNameA;
            if (!string.IsNullOrEmpty(teamNameB)) clock.NameB = teamNameB;
            // Through the referee's own switch, so turning it off ends a round properly and unhooks it.
            var referee = Suite.Referee;
            if (referee != null && AutoRef.Settings.AutoReferee != null && refereeOn != AutoRef.Settings.RefereeOn)
                referee.SetAutoReferee(refereeOn);

            var replay = Suite.Replay;
            if (replay != null)
            {
                if (replaySamplesPerSecond > 0f) replay.Recorder.Rate = Mathf.Clamp(Mathf.Round(replaySamplesPerSecond), 10f, 60f);
                replay.Player.HideLive = replayHideLivePlayers;
            }
            DevicularReplay.Menu.PlayInBrowser = replayPlayInBrowser;

            // After the camera mode, so turning WASD move on can take the camera out of Freecam or Spectator itself.
            c.Pc.SetMove(wasdMove, cam);
            if (wasdSpeed > 0f) c.Pc.Speed = Mathf.Clamp(wasdSpeed, 1f, 20f);
            c.Pc.Clicker = pcClicker;
            if (streamproof != c.Proof.Enabled) c.Proof.Toggle();
            if (!string.IsNullOrEmpty(themePalette))
                ThemeStore.SetByName(themePalette, themeAccent, themeFont, themeParticles, themeGlow);

            cam.OrbitSpeed = Mathf.Clamp(orbitSpeed, -60f, 60f);
            cam.OrbitRadius = Mathf.Clamp(orbitRadius, 1f, 8f);
            cam.OrbitHeight = Mathf.Clamp(orbitHeight, -0.5f, 4f);
            cam.SpeedFov = Mathf.Clamp(speedFov, 0f, 30f);
            cam.CutOnSwitch = cutOnSwitch;
            for (int i = 0; i < 4; i++)
            {
                cam.ShotSet[i] = shotSet != null && i < shotSet.Length && shotSet[i];
                if (shotPos != null && i < shotPos.Length) cam.ShotPos[i] = shotPos[i];
                if (shotRot != null && i < shotRot.Length) cam.ShotRot[i] = shotRot[i];
            }
            cam.Shake = Mathf.Clamp01(shake);
            cam.Dutch = Mathf.Clamp(dutch, -20f, 20f);
            cam.PathSeconds = Mathf.Clamp(pathSeconds <= 0f ? 4f : pathSeconds, 1f, 15f);
            cam.PathLoop = pathLoop;
            c.Pip.On = pipOn;
            c.Camera.Drone = drone;
            c.Camera.DroneInertia = Mathf.Clamp01(droneInertia);
            c.Camera.DroneBank = Mathf.Clamp(droneBank, 0f, 2f);
            WorldTime.Override = timeOverride;
            WorldTime.Index = Mathf.Max(0, timeIndex);
            OwnRig.Hide = hideOwnRig;
            WorldTime.Cycle = timeCycle;
            c.Camera.ScrollZoom = scrollZoom;
            RigLerp.Fingers = Mathf.Clamp01(rigFingers); RigLerp.Snap = Mathf.Clamp(rigSnap, 0f, 10f); RigLerp.OnlyTarget = rigOnlyTarget;
            c.Camera.LookAhead = Mathf.Clamp01(lookAhead); c.Camera.PovSmooth = Mathf.Clamp01(povSmooth); c.Camera.PovLevel = povLevel; c.Camera.FovSpeed = Mathf.Clamp(fovSpeed, 1f, 30f);
            c.Camera.TagPunch = tagPunch; c.Camera.PunchStrength = Mathf.Clamp(punchStrength, 0.1f, 1.5f); c.Camera.AfterTag = Mathf.Clamp(afterTag, 0, 2);
            AntiCheat.On = acOn; AntiCheat.CheckSelf = acSelf; AntiCheat.Toasts = acToasts; AntiCheat.Markers = acMarkers; AntiCheat.LogFile = acLog;
            AntiCheat.ReachLines = acReach; AntiCheat.WarnAboveHeads = acHeads; AntiCheat.WatchlistOn = acWatch; AntiCheat.AutoWatchlist = acAutoWatch; AntiCheat.Tolerance = Mathf.Clamp(acTolerance, 0.6f, 2f);
            PhotoMode.On = photoOn; PhotoMode.Countdown = Mathf.Clamp(photoCountdown, 0, 10); PhotoMode.Scale = Mathf.Clamp(photoScale, 1, 4); PhotoMode.HideOverlays = photoHideOverlays;
            WorldTime.CycleSeconds = Mathf.Clamp(timeCycleSeconds, 2f, 120f);
            WorldFx.LeavesOn = leavesOn; WorldFx.LeavesLook = string.IsNullOrEmpty(leavesLook) ? "Ruby" : leavesLook;
            WorldFx.LeavesDetail = Mathf.Clamp01(leavesDetail); WorldFx.LeavesScale = Mathf.Clamp(leavesScale, 0.25f, 4f);
            WorldFx.SkyOn = skyOn; WorldFx.SkyLook = string.IsNullOrEmpty(skyLook) ? "Galaxy" : skyLook;
            WorldFx.CloudsOn = cloudsOn; WorldFx.CloudsLook = string.IsNullOrEmpty(cloudsLook) ? "Pink Clouds" : cloudsLook;
            WorldFx.TintOn = tintOn; WorldFx.TintHue = tintHue; WorldFx.TintSat = Mathf.Clamp01(tintSat); WorldFx.TintAmount = Mathf.Clamp01(tintAmount); WorldFx.TintBright = Mathf.Clamp(tintBright, 0.3f, 1.6f);
            WorldFx.FogOn = fogOn; WorldFx.FogHue = fogHue; WorldFx.FogSat = Mathf.Clamp01(fogSat); WorldFx.FogValue = Mathf.Clamp01(fogValue); WorldFx.FogDensity = Mathf.Clamp(fogDensity, 0f, 0.15f);
            WorldFx.GameRain = gameRain; WorldFx.Snow = snowOn; WorldFx.Rain = rainOn; WorldFx.Thunder = thunderOn;
            WorldFx.WeatherAmount = Mathf.Clamp(weatherAmount, 0.05f, 1f); WorldFx.ThunderEvery = Mathf.Clamp(thunderEvery, 5f, 90f); WorldFx.ThunderVolume = Mathf.Clamp01(thunderVolume);
            c.Chat.On = chatOn;
            c.Chat.Channel = chatChannel ?? "";
            c.Chat.Rows = Mathf.Clamp(chatRows, 3, 14);
            c.Chat.Corner = Mathf.Clamp(chatCorner, 0, 3);
            c.Chat.Seconds = Mathf.Clamp(chatSeconds, 0f, 120f);
            c.Joins.On = joinFeed;
            c.Chase.On = chaseMeter;
            c.Talk.On = talkIcons;
            c.Obs.On = obsOn;
            c.Obs.Host = string.IsNullOrEmpty(obsHost) ? "127.0.0.1" : obsHost;
            c.Obs.Port = obsPort > 0 && obsPort < 65536 ? obsPort : 4455;
            c.Obs.Password = obsPassword ?? "";
            c.Obs.GameScene = obsGameScene ?? "";
            c.Obs.CardScene = obsCardScene ?? "";
            c.Obs.SceneWithCards = obsSceneWithCards;
            c.Obs.ReplayOnTag = obsReplayOnTag;
            c.Obs.ReplayDelay = Mathf.Clamp(obsReplayDelay, 0f, 8f);
            c.Remote.On = remoteOn;
            c.Remote.Lan = remoteLan;
            c.Remote.Port = remotePort >= 1024 && remotePort < 65536 ? remotePort : 7272;
            if (!string.IsNullOrEmpty(remoteKey)) c.Remote.Key = remoteKey;
            c.Marks.On = markersOn;
            c.Marks.ObsChapters = markerChapters;
            c.Pip.Subject = Mathf.Clamp(pipSubject, 0, PipCam.Subjects.Length - 1);
            c.Pip.Corner = Mathf.Clamp(pipCorner, 0, 3);
            c.Pip.Size = Mathf.Clamp(pipSize <= 0f ? 0.26f : pipSize, 0.15f, 0.42f);
            c.Pip.HalfRate = pipHalfRate;
            c.Stats.Rows = Mathf.Clamp(boardRows <= 0 ? 8 : boardRows, 3, 12);
            c.Scenes.Kind = Mathf.Clamp(sceneKind, 0, SceneCards.Kinds.Length - 1);
            c.Scenes.CustomTitle = sceneTitle ?? "";
            c.Scenes.Subtitle = sceneSubtitle ?? "";
            c.Scenes.Countdown = sceneCountdown;
            c.Scenes.Minutes = Mathf.Clamp(sceneMinutes <= 0f ? 5f : sceneMinutes, 1f, 30f);
            c.Scenes.Dim = Mathf.Clamp(sceneDim <= 0f ? 0.82f : sceneDim, 0.3f, 1f);
            var k = c.Cine;
            k.Letterbox = letterbox;
            k.LetterboxSize = Mathf.Clamp(letterboxSize, 0.04f, 0.18f);
            k.TargetCard = targetCard;
            k.CardSpeed = cardSpeed;
            k.CardSize = Mathf.Clamp(cardSize, 0.6f, 1.6f);
            k.TagFeed = tagFeed;
            k.FeedLeft = feedLeft;
            k.FeedSeconds = Mathf.Clamp(feedSeconds, 2f, 12f);
            k.Transition = Mathf.Clamp(transition, 0, Cinematics.Transitions.Length - 1);
            k.LiveBug = liveBug;
            k.EventName = eventName ?? "";
            c.Shaders.Enabled = nativeOn;
            if (native != null) c.Shaders.Load(native);
            c.Gui.Scale = Mathf.Clamp(menuScale <= 0f ? 1f : menuScale, 0.7f, 1.4f);
            c.Gui.Layout();
            ClickGui.Backdrop = menuBackdrop;
            Toasts.Enabled = toasts;
            return failed;
        }
    }

    /// <summary>The saved configs (BepInEx\Devicular\configs\*.json): saving, listing and loading them.</summary>
    internal sealed class CasterConfigs
    {
        public const int MaxName = 32;
        public static string Folder => Path.Combine(Paths.BepInExRootPath, "Devicular", "configs");

        public string Name = "";
        public string Status = "";

        private readonly List<string> files = new List<string>();
        private float nextScan;

        public IReadOnlyList<string> Files
        {
            get
            {
                if (Time.unscaledTime >= nextScan) Scan();
                return files;
            }
        }

        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            foreach (char ch in text)
                if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '_') sb.Append(ch);
            string s = sb.ToString().TrimStart();
            return s.Length > MaxName ? s.Substring(0, MaxName) : s;
        }

        private static string PathOf(string name) => Path.Combine(Folder, name + ".json");

        public bool Exists(string name)
        {
            name = Clean(name).Trim();
            return name.Length > 0 && files.Any(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase));
        }

        private void Scan()
        {
            nextScan = Time.unscaledTime + 1.5f;
            files.Clear();
            try
            {
                if (!Directory.Exists(Folder)) return;
                foreach (var f in new DirectoryInfo(Folder).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc))
                    files.Add(Path.GetFileNameWithoutExtension(f.Name));
            }
            catch
            {
            }
        }

        public void Save(CasterController c)
        {
            string name = Clean(Name).Trim();
            if (name.Length == 0)
            {
                Status = "Type a name for the config first.";
                return;
            }
            try
            {
                Directory.CreateDirectory(Folder);
                var cfg = CasterConfig.From(c);
                File.WriteAllText(PathOf(name), JsonUtility.ToJson(cfg, true));
                Name = name;
                Status = $"Saved \"{name}\": every menu setting, the theme, and {cfg.settings.Count} Caster, Auto Ref and Replay settings.";
            }
            catch (Exception e)
            {
                Status = "Couldn't save: " + e.Message;
            }
            Scan();
        }

        public void Load(CasterController c, string name)
        {
            try
            {
                // Start from what's set now, so anything the file doesn't have (like everything but the camera in an
                // older config) stays as it is.
                var cfg = CasterConfig.From(c);
                cfg.settings.Clear();
                JsonUtility.FromJsonOverwrite(File.ReadAllText(PathOf(name)), cfg);
                int failed = cfg.ApplyTo(c);
                Name = name;
                Status = failed == 0 ? $"Loaded \"{name}\"." : $"Loaded \"{name}\", but {failed} setting(s) couldn't be set (see BepInEx's log).";
            }
            catch (Exception e)
            {
                Status = $"Couldn't load \"{name}\": {e.Message}";
            }
        }

        public void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                Application.OpenURL("file:///" + Folder.Replace('\\', '/'));
            }
            catch (Exception e)
            {
                Status = "Couldn't open the folder: " + e.Message;
            }
        }
    }
}
