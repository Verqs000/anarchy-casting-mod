using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Devicular
{
    /// <summary>
    /// Player Checks: what Gorilla Tag itself reports about every player, for league staff.
    ///
    /// Each player's game sends <see cref="PlayerStatsReadonly"/> with their rig updates (VRRig.SerializeReadShared
    /// stores it in RigContainer.PlayerStats): ping, FPS, target FPS and <see cref="SystemProperties"/> flags. On Quest
    /// those flags are set when the headset's system properties were changed from their defaults, which is what ADB
    /// tweaks do (CPU/GPU level, refresh rate, swap interval, phase sync, prediction time, headlock).
    ///
    /// A Harmony postfix on the RigContainer.PlayerStats setter sees every update, so a flag that is only on for a
    /// moment is still caught and kept ("ever seen") for the whole room. Nothing here is proof of cheating: it's a
    /// signal for staff to look closer.
    /// </summary>
    internal static class PlayerChecks
    {
        public sealed class Info
        {
            public int Actor;
            public string Name = "";
            public string UserId = "";
            public int Ping, Fps, TargetFps, MaxFps;
            public SystemProperties Now;
            /// <summary>Every flag seen for this player since they joined (flags are sticky).</summary>
            public SystemProperties Ever;
            /// <summary>FPS above what their headset or monitor is set to (with some slack).</summary>
            public bool FpsOverTarget;
            public float LastUpdate;

            public bool Flagged => Ever != 0 || FpsOverTarget;
        }

        public static ConfigEntry<bool> Enabled, OnNameTags, InPlayerList, LogToFile;

        private static readonly Dictionary<int, Info> players = new Dictionary<int, Info>();
        private static string room = "";
        private static bool patched;
        private static string logPath;

        public static void Install()
        {
            var cfg = new ConfigFile(Path.Combine(Paths.ConfigPath, "devicular-player-checks.cfg"), true);
            Enabled = cfg.Bind("Player Checks", "Enabled", true, "Read the stats every player's game reports (ping, FPS, Quest system flags).");
            OnNameTags = cfg.Bind("Player Checks", "OnNameTags", true, "Show flags (ADB, FPS) on name tags.");
            InPlayerList = cfg.Bind("Player Checks", "InPlayerList", true, "Show a flag badge next to names in the player list.");
            LogToFile = cfg.Bind("Player Checks", "LogToFile", true, "Write every new flag to BepInEx\\devicular-player-checks.log with the time and room.");
            logPath = Path.Combine(Paths.BepInExRootPath, "devicular-player-checks.log");

            try
            {
                var setter = AccessTools.PropertySetter(typeof(RigContainer), nameof(RigContainer.PlayerStats));
                if (setter == null)
                {
                    Mod.Log?.LogWarning("Player Checks: RigContainer.PlayerStats wasn't found in this game version.");
                    return;
                }
                new Harmony(Mod.Id + ".playerchecks").Patch(setter, postfix: new HarmonyMethod(typeof(PlayerChecks), nameof(StatsPostfix)));
                patched = true;
            }
            catch (Exception e)
            {
                Mod.Log?.LogWarning("Player Checks couldn't hook the game: " + e.Message);
            }
        }

        // Runs every time a remote player's stats arrive.
        private static void StatsPostfix(RigContainer __instance, PlayerStatsReadonly value)
        {
            try
            {
                if (Enabled == null || !Enabled.Value || __instance == null) return;
                var p = __instance.Creator;
                if (p == null || p.IsNull) return;
                Record(p, value);
            }
            catch
            {
                // Never break the game's networking.
            }
        }

        private static void Record(NetPlayer p, PlayerStatsReadonly s)
        {
            CheckRoom();
            if (!players.TryGetValue(p.ActorNumber, out var info))
            {
                info = new Info { Actor = p.ActorNumber };
                players[p.ActorNumber] = info;
            }
            info.Name = p.NickName ?? "";
            info.UserId = p.UserId ?? "";
            info.Ping = s.Ping;
            info.Fps = s.FPS;
            info.TargetFps = s.TargetFPS;
            if (s.FPS > info.MaxFps) info.MaxFps = s.FPS;
            info.Now = s.SystemPropertiesFlags;
            info.LastUpdate = Time.unscaledTime;

            var before = info.Ever;
            bool fpsBefore = info.FpsOverTarget;
            info.Ever |= s.SystemPropertiesFlags;
            // A steady FPS well over the target (a refresh rate the game didn't set). Only once the target is known.
            if (s.TargetFPS > 0 && s.FPS > s.TargetFPS + Math.Max(8, s.TargetFPS / 10)) info.FpsOverTarget = true;

            if (info.Ever != before || info.FpsOverTarget != fpsBefore) Log(info);
            try { StatsArrived?.Invoke(p.ActorNumber, s.FPS, s.TargetFPS, s.Ping, info.Ever != 0); } catch { }
        }

        /// <summary>Every stats update: actor, FPS, target FPS, ping, and whether Quest system flags were ever seen.</summary>
        public static event Action<int, int, int, int, bool> StatsArrived;

        /// <summary>A new room starts a new list.</summary>
        private static void CheckRoom()
        {
            var ns = NetworkSystem.Instance;
            string now = ns != null && ns.InRoom ? ns.RoomName ?? "" : "";
            if (now == room) return;
            room = now;
            players.Clear();
        }

        public static Info Get(int actor)
        {
            if (Enabled == null || !Enabled.Value) return null;
            CheckRoom();
            return players.TryGetValue(actor, out var i) ? i : null;
        }

        public static IEnumerable<Info> All
        {
            get
            {
                CheckRoom();
                return players.Values;
            }
        }

        public static bool Hooked => patched;

        /// <summary>Short names for the flags, for name tags: "CPU GPU HZ".</summary>
        public static string Short(SystemProperties f)
        {
            var sb = new StringBuilder();
            void Add(bool on, string s)
            {
                if (!on) return;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(s);
            }
            Add((f & SystemProperties.CPULevel) != 0, "CPU");
            Add((f & SystemProperties.GPULevel) != 0, "GPU");
            Add((f & (SystemProperties.RefreshRate | SystemProperties.HalfRefreshRate)) != 0, "HZ");
            Add((f & SystemProperties.SwapInterval) != 0, "SWAP");
            Add((f & (SystemProperties.PhaseSync | SystemProperties.PhaseSyncAdditionalPadding | SystemProperties.PhaseSyncDelayOverride | SystemProperties.PhaseSyncPredictionTime)) != 0, "SYNC");
            Add((f & SystemProperties.PredictionTime) != 0, "PRED");
            Add((f & (SystemProperties.Headlock | SystemProperties.HeadlockTranslationX | SystemProperties.HeadlockTranslationY | SystemProperties.HeadlockTranslationZ)) != 0, "LOCK");
            return sb.ToString();
        }

        /// <summary>Full names for the flags, for the menu and the log.</summary>
        public static string Long(SystemProperties f)
        {
            var list = new List<string>();
            if ((f & SystemProperties.CPULevel) != 0) list.Add("CPU level");
            if ((f & SystemProperties.GPULevel) != 0) list.Add("GPU level");
            if ((f & SystemProperties.RefreshRate) != 0) list.Add("refresh rate");
            if ((f & SystemProperties.HalfRefreshRate) != 0) list.Add("half refresh rate");
            if ((f & SystemProperties.SwapInterval) != 0) list.Add("swap interval");
            if ((f & SystemProperties.PhaseSync) != 0) list.Add("phase sync");
            if ((f & SystemProperties.PhaseSyncAdditionalPadding) != 0) list.Add("phase sync padding");
            if ((f & SystemProperties.PhaseSyncDelayOverride) != 0) list.Add("phase sync delay");
            if ((f & SystemProperties.PhaseSyncPredictionTime) != 0) list.Add("phase sync prediction");
            if ((f & SystemProperties.PredictionTime) != 0) list.Add("prediction time");
            if ((f & SystemProperties.Headlock) != 0) list.Add("headlock");
            if ((f & (SystemProperties.HeadlockTranslationX | SystemProperties.HeadlockTranslationY | SystemProperties.HeadlockTranslationZ)) != 0) list.Add("headlock offset");
            return string.Join(", ", list);
        }

        /// <summary>The badge for the player list ("ADB", "FPS"), or "".</summary>
        public static string Badge(int actor)
        {
            if (InPlayerList == null || !InPlayerList.Value) return "";
            var i = Get(actor);
            if (i == null) return "";
            return i.Ever != 0 ? "ADB" : i.FpsOverTarget ? "FPS" : "";
        }

        /// <summary>The name tag line, in orange, or "".</summary>
        public static string NameTagLine(int actor)
        {
            if (OnNameTags == null || !OnNameTags.Value) return "";
            var i = Get(actor);
            if (i == null || !i.Flagged) return "";
            string text = i.Ever != 0 ? "ADB  " + Short(i.Ever) : "";
            if (i.FpsOverTarget) text += (text.Length > 0 ? "  ·  " : "") + $"{i.MaxFps} FPS / {i.TargetFps}";
            return "<color=#FFB547>" + text + "</color>";
        }

        public static string Describe(Info i)
        {
            var parts = new List<string> { $"{i.Ping} ms", $"{i.Fps} fps" + (i.TargetFps > 0 ? $" / {i.TargetFps}" : "") };
            if (i.Ever != 0) parts.Add("ADB: " + Long(i.Ever));
            if (i.FpsOverTarget) parts.Add($"FPS over target (max {i.MaxFps})");
            return string.Join("  ·  ", parts);
        }

        private static void Log(Info i)
        {
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  room {room}  {i.Name}  flags: {(i.Ever != 0 ? Long(i.Ever) : "none")}" +
                          (i.FpsOverTarget ? $"  fps {i.MaxFps} over target {i.TargetFps}" : "");
            Mod.Log?.LogWarning("Player Checks: " + line);
            if (LogToFile == null || !LogToFile.Value) return;
            try
            {
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
            catch
            {
                // The log is a convenience.
            }
        }
    }
}
