using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>The Anti-Cheat tab: settings, every player's score and evidence, the watchlist and past rooms.</summary>
    internal static class AntiCheatMenu
    {
        public static void AddTips()
        {
            Ui.Tips["Anti-Cheat"] = "Watches what every player's game sends to the room (head, hands, tags, FPS) and collects evidence when it breaks what the game allows: long arms, tag reach / aura, speed, teleports, flying, noclip and FPS spoofing. Works on PC (Steam / Oculus PC) and Quest players. Evidence, not proof.";
            Ui.Tips["Reach Lines"] = "Draws lines from the spectated player's head to their hands with the distance, red when it's longer than a gorilla's arms. Good for showing long arms on stream.";
            Ui.Tips["Warn Above Heads"] = "Shows SUSPICIOUS / LIKELY CHEATING above flagged players. Viewers see this too if you capture the game window.";
            Ui.Tips["Watchlist"] = "Players you (or the auto-watchlist) marked. You're warned whenever one joins a room you're in, even under a new name. Saved in BepInEx\\Devicular\\AntiCheat\\watchlist.txt.";
            Ui.Tips["Past Rooms"] = "Players who scored Watch or higher in rooms you've left this session.";
            Ui.Tips["How It Works"] = "What each check looks at and why it can be wrong.";
        }

        private static readonly Dictionary<int, Module> cache = new Dictionary<int, Module>();

        public static Column Column(CasterController c)
        {
            var col = new Column { Title = "Anti-Cheat", Tab = "Anti-Cheat" };
            var main = new Module
            {
                Name = "Anti-Cheat",
                Keywords = "anti cheat cheater long arms tag aura reach speed fly teleport noclip fps spoof steam pc quest",
                IsOn = () => AntiCheat.On,
                OnClick = () => AntiCheat.On = !AntiCheat.On,
                Badge = () =>
                {
                    int n = AntiCheat.All.Count(s => s.Present && s.Level >= 2);
                    return n > 0 ? n + " FLAGGED" : "";
                },
                BadgeColor = () => AntiCheat.LevelColors[3],
                DrawSettings = () =>
                {
                    Ui.Slider("Tolerance", AntiCheat.Tolerance, 0.6f, 2f, v => AntiCheat.Tolerance = v, 100f, "%");
                    Ui.Info("Above 100% forgives more (laggy lobbies); below is stricter.");
                    Ui.Check("Pop-up alerts", AntiCheat.Toasts, v => AntiCheat.Toasts = v);
                    Ui.Check("OBS marker on alerts", AntiCheat.Markers, v => AntiCheat.Markers = v);
                    Ui.Check("Log evidence to file", AntiCheat.LogFile, v => AntiCheat.LogFile = v);
                    Ui.Check("Watchlist warnings", AntiCheat.WatchlistOn, v => AntiCheat.WatchlistOn = v);
                    Ui.Check("Auto-add likely cheaters to the watchlist", AntiCheat.AutoWatchlist, v => AntiCheat.AutoWatchlist = v);
                    Ui.Check("Check yourself too (test the limits)", AntiCheat.CheckSelf, v => AntiCheat.CheckSelf = v);
                    Ui.ButtonRow(("Save report", () =>
                    {
                        string path = AntiCheat.ExportReport();
                        global::Devicular.Toasts.Show("Anti-Cheat", "Saved " + System.IO.Path.GetFileName(path), Dev.Good);
                    }), ("Open folder", () =>
                    {
                        try { System.IO.Directory.CreateDirectory(AntiCheat.Folder); Application.OpenURL("file:///" + AntiCheat.Folder.Replace('\\', '/')); }
                        catch { }
                    }));
                    Ui.Info($"Arm reach limit {AntiCheat.ArmBase * 1.15f * AntiCheat.Tolerance + 0.1f:0.00} m" +
                            (AntiCheat.GameTagLimit > 0f ? $"  ·  the game itself allows tags up to {AntiCheat.GameTagLimit:0.0} m" : "") +
                            (AntiCheat.Hooked ? "" : "  ·  tag hook unavailable, reading tags from rigs"));
                }
            };
            var lines = new Module
            {
                Name = "Reach Lines",
                Keywords = "reach lines arms long arms visual",
                IsOn = () => AntiCheat.ReachLines,
                OnClick = () => AntiCheat.ReachLines = !AntiCheat.ReachLines,
            };
            var heads = new Module
            {
                Name = "Warn Above Heads",
                Keywords = "warning label suspicious head",
                IsOn = () => AntiCheat.WarnAboveHeads,
                OnClick = () => AntiCheat.WarnAboveHeads = !AntiCheat.WarnAboveHeads,
            };
            var watch = new Module
            {
                Name = "Watchlist",
                Keywords = "watchlist banned known cheaters",
                IsOn = () => AntiCheat.WatchlistOn,
                OnClick = () => AntiCheat.WatchlistOn = !AntiCheat.WatchlistOn,
                Badge = () => AntiCheat.Watchlist.Count > 0 ? AntiCheat.Watchlist.Count.ToString() : "",
                DrawSettings = () =>
                {
                    if (AntiCheat.Watchlist.Count == 0) Ui.Info("Empty. Add players from their entry below.");
                    foreach (var w in AntiCheat.Watchlist.Values.ToList())
                    {
                        Ui.Info(w.Name + "  ·  " + w.Reason + "  ·  " + w.Date);
                        string id = w.UserId;
                        Ui.Button("Remove " + w.Name, () => AntiCheat.RemoveWatch(id));
                    }
                }
            };
            var past = new Module
            {
                Name = "Past Rooms",
                Keywords = "history past rooms",
                IsOn = () => AntiCheat.History.Count > 0,
                OnClick = () => { },
                DrawSettings = () =>
                {
                    if (AntiCheat.History.Count == 0) Ui.Info("Nobody flagged in earlier rooms this session.");
                    foreach (var h in AntiCheat.History.Take(20))
                        Ui.Info($"{h.When:HH:mm}  {AntiCheat.Clean(h.Name)}  ·  {AntiCheat.LevelNames[AntiCheat.LevelOf(h.Score)]} ({h.Score:0.#})  ·  {h.Summary}  ·  room {h.Room}");
                }
            };
            var how = new Module
            {
                Name = "How It Works",
                Keywords = "help explain",
                IsOn = () => false,
                OnClick = () => { },
                DrawSettings = () =>
                {
                    Ui.Info("This runs on your PC only. It can't see inside anyone's game, so it checks what a cheat has to do in the room:");
                    Ui.Info("• Long arms: hands further from the head than gorilla arms reach (scaled by size), for more than a moment.");
                    Ui.Info("• Tag reach: how close the tagger's hands really came to the player they tagged over the last second, allowing for both players' ping and speed. Also tags through walls and several players tagged at once (aura).");
                    Ui.Info("• Speed, super jump and teleports, measured from where their body actually went.");
                    Ui.Info("• Flying: in the air with nothing nearby for 2+ seconds and not falling. Water, wind, gliders, ropes and hoverboards are excluded.");
                    Ui.Info("• Noclip: the body staying inside the map's solid parts.");
                    Ui.Info("• FPS spoofing: over the target, above what a Quest can do, refresh rates that don't exist, a number that never changes, or jumping back and forth. A careful spoofer sending believable numbers can't be caught from outside.");
                    Ui.Info("Each event adds to a score over 20 minutes: 3 = Watch, 6 = Suspicious, 10 = Likely cheating. Lag spikes and odd map areas can cause single flags, so look at the pattern and check the clip.");
                }
            };

            col.Dynamic = () =>
            {
                var list = new List<Module> { main, lines, heads, watch, past, how };
                foreach (var s in AntiCheat.All.Where(x => x.Present && (!x.IsLocal || AntiCheat.CheckSelf)).OrderByDescending(x => x.Score).ThenBy(x => x.Name, System.StringComparer.OrdinalIgnoreCase))
                {
                    int actor = s.Actor;
                    if (!cache.TryGetValue(actor, out var m))
                    {
                        m = new Module
                        {
                            IsOn = () => c.Camera.IsTarget(Roster.ByActor(actor)),
                            OnClick = () =>
                            {
                                var p = Roster.ByActor(actor);
                                if (p != null) c.Camera.Follow(p);
                            },
                            Badge = () =>
                            {
                                var x = AntiCheat.Get(actor);
                                if (x == null) return "";
                                if (AntiCheat.Trusted.Contains(x.UserId)) return "TRUSTED";
                                return x.Level > 0 ? AntiCheat.LevelNames[x.Level].ToUpperInvariant() + "  " + x.Score.ToString("0.#") : "";
                            },
                            BadgeColor = () =>
                            {
                                var x = AntiCheat.Get(actor);
                                return x == null ? Color.white : AntiCheat.LevelColors[x.Level];
                            },
                            DrawSettings = () =>
                            {
                                var x = AntiCheat.Get(actor);
                                if (x == null) { Ui.Info("Left the room."); return; }
                                Ui.Info((x.Platform.Length > 0 ? x.Platform + "  ·  " : "") + AntiCheat.Describe(x));
                                if (x.Evidence.Count == 0) Ui.Info("No evidence.");
                                foreach (var e in Enumerable.Reverse(x.Evidence).Take(10))
                                    Ui.Info($"{e.When:HH:mm:ss}  <b>{e.Category}</b>  +{e.Weight:0.#}\n{e.Detail}");
                                bool trusted = AntiCheat.Trusted.Contains(x.UserId);
                                bool watched = AntiCheat.Watchlist.ContainsKey(x.UserId);
                                Ui.ButtonRow(("Spectate", () => { var p = Roster.ByActor(actor); if (p != null) c.Camera.Follow(p); }),
                                             ("Clear (false alarm)", () => AntiCheat.Clear(actor)));
                                Ui.ButtonRow((trusted ? "Untrust" : "Trust (skip checks)", () => AntiCheat.ToggleTrust(x)),
                                             (watched ? "Remove from watchlist" : "Add to watchlist", () =>
                                             {
                                                 if (watched) AntiCheat.RemoveWatch(x.UserId);
                                                 else AntiCheat.AddWatch(x, x.Counts.Count > 0 ? x.Top(2) : "added by hand");
                                             }));
                            }
                        };
                        cache[actor] = m;
                    }
                    m.Name = AntiCheat.Clean(s.Name) + (s.IsLocal ? "  (you)" : "");
                    m.Keywords = "player cheat " + s.Name;
                    m.Tip = "Click to spectate. Open for the evidence.";
                    list.Add(m);
                }
                return list;
            };
            return col;
        }
    }
}
