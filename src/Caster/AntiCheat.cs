using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>
    /// Anti-Cheat: watches what every player's game sends to the room (head, hands, body, tags and stats) and
    /// collects evidence when it breaks what the game allows. It runs only on this PC, so it can't see inside anyone
    /// else's game; every check is about the result a cheat has to produce in the room:
    ///
    ///  - Long arms: hands further from the head than a gorilla's arms reach (scaled by the player's size).
    ///  - Tag reach / aura: how close the tagger's hands really were to the player they tagged, allowing for both
    ///    players' ping and speed, whether a wall was in between, and several tags at once.
    ///  - Speed, super jump, teleports, flying / hovering and being inside walls (noclip).
    ///  - FPS spoofing: FPS above the target or the headset's limit, a value that never moves, refresh rates
    ///    that don't exist, impossible jumps; plus Quest system-property (ADB) flags from Player Checks.
    ///
    /// Evidence is weighted and adds up to a score (last 20 minutes). Nothing is proof on its own: lag, wind and
    /// water zones and mods in private lobbies cause one-off flags, which is why single events count for little.
    /// </summary>
    internal static class AntiCheat
    {
        // ---------- Settings ----------
        public static bool On = true;
        /// <summary>Multiplies every limit: above 1 is more forgiving, below 1 is stricter.</summary>
        public static float Tolerance = 1f;
        public static bool CheckSelf, Toasts = true, Markers = true, LogFile = true, ReachLines, WarnAboveHeads;
        public static bool WatchlistOn = true, AutoWatchlist = true;

        public static Func<Camera> StreamCam;
        public static Func<CastPlayer> Target;
        public static Func<int, VRRig, string> PlatformOf;
        public static Action<string> Mark;

        public static string Folder => Path.Combine(Paths.BepInExRootPath, "Devicular", "AntiCheat");
        public static bool Hooked { get; private set; }
        public static float GameTagLimit { get; private set; }
        public static float ArmBase { get; private set; } = 1.25f;

        public const float ScoreWindow = 20f * 60f;
        public static readonly string[] LevelNames = { "Clean", "Watch", "Suspicious", "Likely cheating" };
        public static readonly Color[] LevelColors = { new Color(0.55f, 0.8f, 0.55f), new Color(1f, 0.85f, 0.35f), new Color(1f, 0.55f, 0.2f), new Color(1f, 0.25f, 0.25f) };

        // ---------- Data ----------
        public sealed class Evidence
        {
            public float At;
            public DateTime When;
            public string Category, Detail;
            public float Weight;
        }

        internal struct Sample
        {
            public float T;
            public Vector3 Head, Body, L, R;
            public float Scale;
        }

        public sealed class Suspect
        {
            public int Actor;
            public string Name = "", UserId = "", Platform = "";
            public bool IsLocal, Present = true;
            public float FirstSeen;
            public readonly List<Evidence> Evidence = new List<Evidence>();
            public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
            internal readonly Dictionary<string, float> NextAllowed = new Dictionary<string, float>();
            public int AlertedLevel;

            // Stats shown in the tab.
            public float MaxReach, MaxSpeed, MaxTagGap, TagGapSum, LongestAir;
            public int Tags, FarTags, Teleports;
            public int Fps, TargetFps, Ping, MaxFps;

            internal readonly Sample[] Buf = new Sample[64];
            internal int BufHead, BufCount;
            internal float NextSample, NextPhysics;
            internal float ReachOver, SpeedOver, RiseOver, AirTime, ClipTime, AirStartY, IgnoreMoveUntil;
            internal readonly List<int> FpsHist = new List<int>();
            internal float FpsSameSince = -1f, FpsOverSince = -1f;
            internal readonly List<float> FpsJumps = new List<float>();
            internal readonly List<float> TeleportTimes = new List<float>();
            internal bool AdbLogged;

            public float Score
            {
                get
                {
                    float now = Time.unscaledTime, s = 0f;
                    foreach (var e in Evidence) if (now - e.At <= ScoreWindow) s += e.Weight;
                    return s;
                }
            }

            public int Level => LevelOf(Score);

            internal void Add(Sample s)
            {
                Buf[BufHead] = s;
                BufHead = (BufHead + 1) % Buf.Length;
                if (BufCount < Buf.Length) BufCount++;
            }

            /// <summary>The i-th newest sample (0 = newest).</summary>
            internal Sample Back(int i) => Buf[(BufHead - 1 - i + Buf.Length * 2) % Buf.Length];

            /// <summary>The newest sample at least <paramref name="age"/> seconds old (or the oldest kept).</summary>
            internal bool Ago(float age, out Sample s)
            {
                s = default;
                if (BufCount < 2) return false;
                float now = Back(0).T;
                for (int i = 1; i < BufCount; i++)
                {
                    s = Back(i);
                    if (now - s.T >= age) return true;
                }
                return true;
            }

            public string Top(int n = 3) => string.Join(", ", Counts.OrderByDescending(k => k.Value).Take(n).Select(k => k.Key + " ×" + k.Value));
        }

        public sealed class HistoryEntry
        {
            public string Name, UserId, Platform, Room, Summary;
            public float Score;
            public DateTime When;
        }

        public sealed class WatchEntry
        {
            public string UserId, Name, Reason, Date;
        }

        public static int LevelOf(float score) => score >= 10f ? 3 : score >= 6f ? 2 : score >= 3f ? 1 : 0;

        private static readonly Dictionary<int, Suspect> suspects = new Dictionary<int, Suspect>();
        public static IEnumerable<Suspect> All => suspects.Values;
        public static Suspect Get(int actor) => suspects.TryGetValue(actor, out var s) ? s : null;
        public static readonly List<HistoryEntry> History = new List<HistoryEntry>();
        public static readonly Dictionary<string, WatchEntry> Watchlist = new Dictionary<string, WatchEntry>();
        public static readonly HashSet<string> Trusted = new HashSet<string>();
        public static string Room { get; private set; } = "";

        private static readonly List<(int victim, int tagger, float at)> pendingTags = new List<(int, int, float)>();
        private static readonly Dictionary<long, float> recentTags = new Dictionary<long, float>();
        private static readonly Dictionary<int, bool> wasTagged = new Dictionary<int, bool>();
        private static readonly Dictionary<int, List<float>> tagBursts = new Dictionary<int, List<float>>();
        private static readonly Dictionary<int, bool> volumeCache = new Dictionary<int, bool>();
        private static readonly Collider[] overlap = new Collider[24];
        private static float globalGrace, nextArmRead, nextGliderScan;
        private static Vector3 lastLocalBody;
        private static bool hadLocal;
        private static int mask = Physics.DefaultRaycastLayers;
        private static readonly List<Transform> gliders = new List<Transform>();
        private static Type gliderType;
        private static readonly HashSet<int> seenWatch = new HashSet<int>();
        private static readonly FieldInfo taggedBy = AccessTools.Field(typeof(VRRig), "taggedById");
        private static readonly FieldInfo ropeSwing = AccessTools.Field(typeof(VRRig), "currentRopeSwing");

        // ---------- Setup ----------
        public static void Install()
        {
            Devicular.PlayerChecks.StatsArrived += OnStats;
            LoadWatchlist();
            try
            {
                var h = new Harmony(Devicular.Mod.Id + ".anticheat");
                var baseType = typeof(GorillaGameManager);
                int n = 0;
                foreach (var t in AccessTools.GetTypesFromAssembly(baseType.Assembly))
                {
                    if (t == null || (t != baseType && !t.IsSubclassOf(baseType))) continue;
                    foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (m.Name != "HandleTagBroadcast" || m.IsAbstract) continue;
                        var ps = m.GetParameters();
                        if (ps.Length < 2 || ps[0].ParameterType != typeof(NetPlayer) || ps[1].ParameterType != typeof(NetPlayer)) continue;
                        try { h.Patch(m, prefix: new HarmonyMethod(typeof(AntiCheat), nameof(TagPrefix))); n++; }
                        catch (Exception e) { Devicular.Mod.Log?.LogWarning("Anti-Cheat: couldn't hook " + t.Name + ": " + e.Message); }
                    }
                }
                Hooked = n > 0;
            }
            catch (Exception e)
            {
                Devicular.Mod.Log?.LogWarning("Anti-Cheat couldn't hook tags (it still reads them from the rigs): " + e.Message);
            }
            gliderType = AccessTools.TypeByName("GliderHoldable");
        }

        // Runs on every client when the game hands out a tag. Never throws into the game.
        private static void TagPrefix(object[] __args)
        {
            try
            {
                if (!On || __args == null || __args.Length < 2) return;
                if (__args[0] is NetPlayer victim && __args[1] is NetPlayer tagger && victim != null && tagger != null)
                    pendingTags.Add((victim.ActorNumber, tagger.ActorNumber, Time.unscaledTime));
            }
            catch { }
        }

        // ---------- Every frame ----------
        public static void Tick()
        {
            if (!On) { pendingTags.Clear(); return; }
            CheckRoom();
            if (Roster.Replaying) return;
            float now = Time.unscaledTime;

            if (now >= nextArmRead)
            {
                nextArmRead = now + 10f;
                try
                {
                    var gp = GorillaLocomotion.GTPlayer.Instance;
                    if (gp != null)
                    {
                        if (gp.maxArmLength > 0.3f) ArmBase = Mathf.Clamp(gp.maxArmLength, 0.8f, 2.5f);
                        int lm = gp.locomotionEnabledLayers.value;
                        if (lm != 0) mask = lm;
                    }
                }
                catch { }
                try
                {
                    var gm = GorillaGameManager.instance;
                    GameTagLimit = gm != null ? gm.tagDistanceThreshold : 0f;
                }
                catch { }
            }
            if (now >= nextGliderScan && gliderType != null)
            {
                nextGliderScan = now + 8f;
                gliders.Clear();
                try { foreach (var o in UnityEngine.Object.FindObjectsOfType(gliderType)) if (o is Component c) gliders.Add(c.transform); }
                catch { }
            }

            // When this PC's own gorilla jumps a long way (a new map, a respawn), every rig re-syncs: no teleport flags for a bit.
            var local = Roster.Local;
            if (local != null && local.Body != null)
            {
                var b = local.Body.position;
                if (hadLocal && (b - lastLocalBody).sqrMagnitude > 25f) globalGrace = now + 4f;
                lastLocalBody = b;
                hadLocal = true;
            }

            foreach (var s in suspects.Values) s.Present = false;
            foreach (var p in Roster.Players)
            {
                if (p == null || p.Ghost || p.Head == null) continue;
                var s = Ensure(p);
                s.Present = true;
                if (p.IsLocal && !CheckSelf) continue;
                if (now < s.NextSample) continue;
                s.NextSample = now + 1f / 30f;
                var sample = new Sample
                {
                    T = now,
                    Head = p.Head.position,
                    Body = p.Body != null ? p.Body.position : p.Head.position,
                    L = p.LeftHand != null ? p.LeftHand.position : p.Head.position,
                    R = p.RightHand != null ? p.RightHand.position : p.Head.position,
                    Scale = Mathf.Max(0.05f, p.Scale)
                };
                bool had = s.BufCount > 0;
                var prev = had ? s.Back(0) : sample;
                s.Add(sample);
                if (!had || Trusted.Contains(s.UserId)) continue;
                try { Analyze(p, s, prev, sample, now); } catch { }
            }

            // Tags flipping on in the roster: the victim's rig says who tagged them.
            foreach (var p in Roster.Players)
            {
                if (p == null) continue;
                bool before = wasTagged.TryGetValue(p.Actor, out bool b) && b;
                if (!Hooked && p.Tagged && !before && wasTagged.ContainsKey(p.Actor) && p.Rig != null)
                {
                    int by = 0;
                    try { if (taggedBy != null) by = (int)taggedBy.GetValue(p.Rig); } catch { }
                    if (by > 0 && by != p.Actor) pendingTags.Add((p.Actor, by, now));
                }
                wasTagged[p.Actor] = p.Tagged;
            }

            if (pendingTags.Count > 0)
            {
                foreach (var t in pendingTags) OnTag(t.victim, t.tagger, now);
                pendingTags.Clear();
            }
            if (recentTags.Count > 64)
            {
                var old = recentTags.Where(k => now - k.Value > 5f).Select(k => k.Key).ToList();
                foreach (var k in old) recentTags.Remove(k);
            }

            if (WatchlistOn)
            {
                foreach (var s in suspects.Values)
                {
                    if (!s.Present || s.IsLocal || seenWatch.Contains(s.Actor) || s.UserId.Length == 0) continue;
                    seenWatch.Add(s.Actor);
                    if (Watchlist.TryGetValue(s.UserId, out var w))
                    {
                        string msg = Clean(s.Name) + " is on your watchlist" + (w.Reason.Length > 0 ? " (" + w.Reason + ")" : "") + (w.Name != s.Name ? ", seen as " + w.Name : "");
                        if (Toasts) global::Devicular.Toasts.Show("Anti-Cheat", msg, Dev.Bad);
                        Write(s, "Watchlist", "Joined the room; " + (w.Reason.Length > 0 ? w.Reason : "on the watchlist") + " (added " + w.Date + ")", 0f);
                    }
                }
            }
        }

        private static Suspect Ensure(CastPlayer p)
        {
            if (!suspects.TryGetValue(p.Actor, out var s))
            {
                s = new Suspect { Actor = p.Actor, FirstSeen = Time.unscaledTime, IsLocal = p.IsLocal };
                suspects[p.Actor] = s;
            }
            s.Name = p.Name ?? "";
            if (s.UserId.Length == 0)
            {
                try { s.UserId = p.Rig != null && p.Rig.Creator != null ? p.Rig.Creator.UserId ?? "" : ""; } catch { }
            }
            if (s.Platform.Length == 0 && PlatformOf != null && p.Rig != null)
            {
                try { s.Platform = PlatformOf(p.Actor, p.Rig) ?? ""; } catch { }
            }
            return s;
        }

        private static bool OnRopeOrBoard(VRRig rig)
        {
            if (rig == null) return false;
            try
            {
                if (ropeSwing != null && ropeSwing.GetValue(rig) as UnityEngine.Object != null) return true;
                if (rig.hoverboardVisual != null && rig.hoverboardVisual.gameObject.activeInHierarchy) return true;
            }
            catch { }
            return false;
        }

        private static bool HoldingGlider(Sample s)
        {
            float r = 0.8f * s.Scale;
            foreach (var g in gliders)
            {
                if (g == null) continue;
                var at = g.position;
                if ((at - s.L).sqrMagnitude < r * r || (at - s.R).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        /// <summary>Water, wind, updrafts and other force zones near a point (they make floating legit).</summary>
        private static bool InForceZone(Vector3 at, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(at, radius, overlap, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var c = overlap[i];
                if (c == null || !c.isTrigger) continue;
                int id = c.GetInstanceID();
                if (!volumeCache.TryGetValue(id, out bool zone))
                {
                    zone = false;
                    foreach (var mb in c.GetComponentsInParent<MonoBehaviour>(true))
                    {
                        if (mb == null) continue;
                        string n2 = mb.GetType().Name;
                        if (n2.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 || n2.IndexOf("Force", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n2.IndexOf("Wind", StringComparison.OrdinalIgnoreCase) >= 0 || n2.IndexOf("Updraft", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n2.IndexOf("Swim", StringComparison.OrdinalIgnoreCase) >= 0 || n2.IndexOf("Gravity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n2.IndexOf("Zipline", StringComparison.OrdinalIgnoreCase) >= 0 || n2.IndexOf("Launch", StringComparison.OrdinalIgnoreCase) >= 0)
                        { zone = true; break; }
                    }
                    volumeCache[id] = zone;
                }
                if (zone) return true;
            }
            return false;
        }

        // ---------- Movement checks (30 times a second per player) ----------
        private static void Analyze(CastPlayer p, Suspect s, Sample prev, Sample cur, float now)
        {
            float dt = Mathf.Max(0.001f, cur.T - prev.T);
            float tol = Mathf.Clamp(Tolerance, 0.5f, 3f);
            float scale = cur.Scale;
            bool fresh = now - s.FirstSeen < 4f || now < globalGrace;

            // Long arms.
            float reach = Mathf.Max((cur.L - cur.Head).magnitude, (cur.R - cur.Head).magnitude) / scale;
            if (!fresh && reach > s.MaxReach) s.MaxReach = reach;
            float armLimit = ArmBase * 1.15f * tol + 0.1f;
            if (!fresh && reach > armLimit) s.ReachOver += dt; else s.ReachOver = Mathf.Max(0f, s.ReachOver - dt * 2f);
            if (s.ReachOver > 0.4f)
            {
                s.ReachOver = 0f;
                float ratio = reach / (ArmBase * 1.15f);
                Add(s, "Long arms", $"hand {reach:0.00} m from the head (a gorilla reaches about {ArmBase * 1.15f:0.00} m, {ratio:0.0}×)", ratio > 1.6f ? 3f : 2f, 10f);
            }

            // Teleports: a long jump between two samples.
            float step = (cur.Body - prev.Body).magnitude;
            bool rope = OnRopeOrBoard(p.Rig);
            if (step > Mathf.Max(5f * Mathf.Max(1f, scale), 45f * dt) && step < 150f)
            {
                s.IgnoreMoveUntil = now + 0.7f;
                if (!fresh)
                {
                    s.Teleports++;
                    s.TeleportTimes.Add(now);
                    s.TeleportTimes.RemoveAll(t => now - t > 60f);
                    Add(s, "Teleport", $"moved {step:0.0} m in {dt * 1000f:0} ms", 1f, 2f);
                    if (s.TeleportTimes.Count >= 3) Add(s, "Repeated teleports", s.TeleportTimes.Count + " teleports in the last minute", 2f, 60f);
                }
            }

            // Speed and super jumps, measured over half a second.
            if (now >= s.IgnoreMoveUntil && !fresh && s.Ago(0.5f, out var old))
            {
                float span = Mathf.Max(0.05f, cur.T - old.T);
                var d = cur.Body - old.Body;
                float hs = new Vector2(d.x, d.z).magnitude / span;
                float vs = d.y / span;
                if (!rope) s.MaxSpeed = Mathf.Max(s.MaxSpeed, hs);
                float speedLimit = 13f * Mathf.Max(1f, scale) * tol;
                if (!rope && hs > speedLimit) s.SpeedOver += dt; else s.SpeedOver = Mathf.Max(0f, s.SpeedOver - dt);
                if (s.SpeedOver > 0.75f)
                {
                    s.SpeedOver = 0f;
                    Add(s, "Speed", $"{hs:0.0} m/s (normal top speed is about {13f * Mathf.Max(1f, scale):0} m/s)", hs > speedLimit * 2f ? 3f : 2f, 12f);
                }
                float riseLimit = 15f * Mathf.Max(1f, scale) * tol;
                if (!rope && vs > riseLimit && !HoldingGlider(cur)) s.RiseOver += dt; else s.RiseOver = Mathf.Max(0f, s.RiseOver - dt);
                if (s.RiseOver > 0.5f)
                {
                    s.RiseOver = 0f;
                    if (!InForceZone(cur.Body, 1.5f * scale)) Add(s, "Super jump / fly up", $"rising at {vs:0.0} m/s", 2f, 12f);
                }
            }

            // Physics checks five times a second: floating in the air, and sitting inside walls.
            if (now < s.NextPhysics) return;
            float pdt = now - (s.NextPhysics > 0f ? s.NextPhysics - 0.2f : now - 0.2f);
            s.NextPhysics = now + 0.2f;
            pdt = Mathf.Clamp(pdt, 0.05f, 0.5f);
            if (fresh || rope) { s.AirTime = 0f; s.ClipTime = 0f; return; }

            bool near = Physics.CheckSphere(cur.Body, 1.3f * scale, mask, QueryTriggerInteraction.Ignore) ||
                        Physics.CheckSphere(cur.L, 0.45f * scale, mask, QueryTriggerInteraction.Ignore) ||
                        Physics.CheckSphere(cur.R, 0.45f * scale, mask, QueryTriggerInteraction.Ignore);
            if (near || HoldingGlider(cur))
            {
                s.AirTime = 0f;
            }
            else
            {
                if (s.AirTime <= 0f) s.AirStartY = cur.Body.y;
                s.AirTime += pdt;
                s.LongestAir = Mathf.Max(s.LongestAir, s.AirTime);
                // Real gorillas fall: after two seconds in the air with nothing to hold, they must be speeding downward.
                if (s.AirTime > 2f && s.Ago(1f, out var a1) && s.Ago(0.5f, out var a2))
                {
                    float vNow = (cur.Body.y - a2.Body.y) / Mathf.Max(0.05f, cur.T - a2.T);
                    float vThen = (a2.Body.y - a1.Body.y) / Mathf.Max(0.05f, a2.T - a1.T);
                    float accel = (vNow - vThen) / Mathf.Max(0.1f, (cur.T - a1.T) * 0.5f);
                    if (accel > -4f / tol && vNow > -3f && !InForceZone(cur.Body, 2f * scale))
                    {
                        Add(s, "Flying / hovering", $"{s.AirTime:0.0} s in the air with nothing near and not falling (height change {cur.Body.y - s.AirStartY:+0.0;-0.0} m)", 2f, 15f);
                        s.AirTime = 0.01f;
                    }
                }
            }

            bool inside = Physics.CheckSphere(cur.Body, 0.1f * scale, mask, QueryTriggerInteraction.Ignore);
            if (inside) s.ClipTime += pdt; else s.ClipTime = 0f;
            if (s.ClipTime > 2f * tol)
            {
                s.ClipTime = 0f;
                Add(s, "Inside walls (noclip)", "the body stayed inside the map's solid geometry", 1.5f, 20f);
            }
        }

        // ---------- Tags ----------
        private static void OnTag(int victimActor, int taggerActor, float now)
        {
            if (victimActor == taggerActor) return;
            long key = ((long)victimActor << 32) ^ (uint)taggerActor;
            if (recentTags.TryGetValue(key, out float at) && now - at < 1.5f) return;
            recentTags[key] = now;

            var tagger = Roster.ByActor(taggerActor);
            var victim = Roster.ByActor(victimActor);
            if (tagger == null || victim == null || tagger.Head == null) return;
            var ts = Ensure(tagger);
            var vs = Ensure(victim);
            if (tagger.IsLocal && !CheckSelf) return;
            if (Trusted.Contains(ts.UserId) || ts.BufCount < 2 || vs.BufCount < 2) return;

            // The closest the tagger's hands (or body) came to the other player over the last second:
            // the tagger's game decided the tag a moment before ours heard about it.
            float best = float.MaxValue, relSpeed = 0f;
            Sample tBest = ts.Back(0), vBest = vs.Back(0);
            for (int i = 0; i < ts.BufCount; i++)
            {
                var a = ts.Back(i);
                if (now - a.T > 1.2f) break;
                var b = Nearest(vs, a.T);
                float scale = Mathf.Max(0.3f, (a.Scale + b.Scale) * 0.5f);
                float d = Mathf.Min(
                    Mathf.Min(SegDist(a.L, b), SegDist(a.R, b)),
                    (a.Body - b.Body).magnitude - 0.25f * scale) / scale;
                if (d < best) { best = d; tBest = a; vBest = b; }
            }
            if (ts.Ago(0.4f, out var t0) && vs.Ago(0.4f, out var v0))
            {
                var tv = (ts.Back(0).Body - t0.Body) / Mathf.Max(0.05f, ts.Back(0).T - t0.T);
                var vv = (vs.Back(0).Body - v0.Body) / Mathf.Max(0.05f, vs.Back(0).T - v0.T);
                relSpeed = (tv - vv).magnitude;
            }
            best = Mathf.Max(0f, best - 0.35f); // the gorilla body and hand radius
            ts.Tags++;
            ts.TagGapSum += best;
            ts.MaxTagGap = Mathf.Max(ts.MaxTagGap, best);

            int pingT = Mathf.Max(ts.Ping, 30), pingV = Mathf.Max(vs.Ping, 30);
            float lagComp = relSpeed * (pingT + pingV) / 1000f * 0.6f + 0.3f;
            float limit = (0.5f + lagComp) * Mathf.Clamp(Tolerance, 0.5f, 3f);
            bool far = best > limit;

            // A wall between the tagger's nearest hand and the player they tagged.
            bool wall = false;
            if (best > 0.3f)
            {
                var hand = (tBest.L - vBest.Body).sqrMagnitude < (tBest.R - vBest.Body).sqrMagnitude ? tBest.L : tBest.R;
                wall = Physics.Linecast(hand, vBest.Body, mask, QueryTriggerInteraction.Ignore) &&
                       Physics.Linecast(tBest.Head, vBest.Head, mask, QueryTriggerInteraction.Ignore);
            }

            if (far)
            {
                ts.FarTags++;
                float over = best / limit;
                Add(ts, "Tag reach", $"tagged {Clean(victim.Name)} from {best:0.00} m away (allowed {limit:0.00} m with ping {pingT}/{pingV} ms and speed {relSpeed:0.0} m/s)",
                    over > 4f ? 3f : over > 2f ? 2f : 1f, 0f);
            }
            if (wall) Add(ts, "Tag through wall", $"tagged {Clean(victim.Name)} with the map in between", far ? 2f : 1f, 0f);

            // Tag aura tags everyone in range at once.
            if (!tagBursts.TryGetValue(taggerActor, out var burst)) tagBursts[taggerActor] = burst = new List<float>();
            burst.Add(now);
            burst.RemoveAll(t => now - t > 0.6f);
            if (burst.Count >= 2) Add(ts, "Multi-tag", burst.Count + " players tagged within 0.6 s", burst.Count >= 3 ? 3f : 1.5f, 3f);
        }

        /// <summary>Distance from a hand to a player's body (a capsule from the body up to the head).</summary>
        private static float SegDist(Vector3 hand, Sample b)
        {
            var a = b.Body;
            var ab = b.Head - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(hand - a, ab) / ab.sqrMagnitude) : 0f;
            return (hand - (a + ab * t)).magnitude;
        }

        private static Sample Nearest(Suspect s, float t)
        {
            var best = s.Back(0);
            float bd = Mathf.Abs(best.T - t);
            for (int i = 1; i < s.BufCount; i++)
            {
                var x = s.Back(i);
                float d = Mathf.Abs(x.T - t);
                if (d < bd) { bd = d; best = x; }
                else if (x.T < t) break;
            }
            return best;
        }

        // ---------- FPS spoofing ----------
        private static readonly int[] QuestRates = { 60, 72, 80, 90, 120 };

        private static void OnStats(int actor, int fps, int target, int ping, bool adb)
        {
            if (!On) return;
            CheckRoom();
            var p = Roster.ByActor(actor);
            if (p == null) return;
            var s = Ensure(p);
            if (p.IsLocal && !CheckSelf) return;
            float now = Time.unscaledTime;
            int last = s.FpsHist.Count > 0 ? s.FpsHist[s.FpsHist.Count - 1] : -1;
            s.Fps = fps;
            s.TargetFps = target;
            s.Ping = ping;
            s.MaxFps = Mathf.Max(s.MaxFps, fps);
            s.FpsHist.Add(fps);
            if (s.FpsHist.Count > 120) s.FpsHist.RemoveAt(0);
            if (Trusted.Contains(s.UserId) || now - s.FirstSeen < 10f) return;
            bool quest = s.Platform.IndexOf("QUEST", StringComparison.OrdinalIgnoreCase) >= 0;

            if (adb && !s.AdbLogged)
            {
                s.AdbLogged = true;
                Add(s, "Quest ADB tweaks", "the headset's system properties (CPU/GPU level, refresh, swap interval...) were changed from the defaults", 2f, 0f);
            }

            // Over the target (the refresh rate the game set): not possible without changing it from outside.
            if (target > 0 && fps > target + Math.Max(8, target / 10))
            {
                if (s.FpsOverSince < 0f) s.FpsOverSince = now;
                if (now - s.FpsOverSince > 5f) Add(s, "FPS over target", $"{fps} FPS with the game set to {target}", 1.5f, 60f);
            }
            else s.FpsOverSince = -1f;

            if (fps > 1000 || fps < 0 || target > 1000 || target < 0)
                Add(s, "Impossible FPS", $"reports {fps} FPS / target {target}", 3f, 120f);
            else if (quest && fps > 130)
                Add(s, "FPS above the headset", $"{fps} FPS on a Quest (they top out at 120)", 2.5f, 120f);
            if (quest && target > 0 && Array.IndexOf(QuestRates, target) < 0)
                Add(s, "Fake refresh rate", $"target {target} Hz isn't a Quest refresh rate", 2f, 300f);

            // A number that never moves at all: real frame rates wobble.
            if (fps == last && fps > 0)
            {
                if (s.FpsSameSince < 0f) s.FpsSameSince = now;
                float held = now - s.FpsSameSince;
                if (held > 90f) { Add(s, "Frozen FPS", $"exactly {fps} FPS for {held:0} s without a single change", fps == target ? 1f : 2f, 180f); }
            }
            else s.FpsSameSince = -1f;

            // Big jumps back and forth (a spoofer toggling on and off).
            if (last > 0 && Mathf.Abs(fps - last) > Mathf.Max(100, last))
            {
                s.FpsJumps.Add(now);
                s.FpsJumps.RemoveAll(t => now - t > 60f);
                if (s.FpsJumps.Count >= 3) Add(s, "FPS jumping", $"{s.FpsJumps.Count} jumps like {last} → {fps} in a minute", 1.5f, 120f);
            }
        }

        // ---------- Evidence ----------
        private static void Add(Suspect s, string category, string detail, float weight, float cooldown)
        {
            float now = Time.unscaledTime;
            if (s.NextAllowed.TryGetValue(category, out float next) && now < next) return;
            s.NextAllowed[category] = now + cooldown;
            s.Evidence.Add(new Evidence { At = now, When = DateTime.Now, Category = category, Detail = detail, Weight = weight });
            if (s.Evidence.Count > 300) s.Evidence.RemoveAt(0);
            s.Counts[category] = (s.Counts.TryGetValue(category, out int c) ? c : 0) + 1;
            Write(s, category, detail, weight);

            int level = s.Level;
            if (level >= 2 && level > s.AlertedLevel)
            {
                s.AlertedLevel = level;
                string msg = Clean(s.Name) + ": " + LevelNames[level].ToLowerInvariant() + " (" + s.Top(2) + ")";
                if (Toasts) global::Devicular.Toasts.Show("Anti-Cheat", msg, level >= 3 ? Dev.Bad : Dev.Warn);
                if (Markers) { try { Mark?.Invoke("Anti-cheat: " + msg); } catch { } }
                if (level >= 3 && AutoWatchlist && s.UserId.Length > 0 && !Watchlist.ContainsKey(s.UserId))
                    AddWatch(s, "auto: " + s.Top(2));
            }
        }

        private static void Write(Suspect s, string category, string detail, float weight)
        {
            if (!LogFile) return;
            try
            {
                Directory.CreateDirectory(Folder);
                string line = $"[{DateTime.Now:HH:mm:ss}] {Room} | {Clean(s.Name)} ({s.UserId}{(s.Platform.Length > 0 ? ", " + s.Platform : "")}) | {category} | {detail}" +
                              (weight > 0f ? $" | +{weight:0.#} (score {s.Score:0.#})" : "");
                File.AppendAllText(Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd") + ".log"), line + Environment.NewLine);
            }
            catch { }
        }

        /// <summary>Forget one player's evidence (a false alarm).</summary>
        public static void Clear(int actor)
        {
            if (!suspects.TryGetValue(actor, out var s)) return;
            s.Evidence.Clear();
            s.Counts.Clear();
            s.AlertedLevel = 0;
            s.Tags = s.FarTags = s.Teleports = 0;
            s.TagGapSum = s.MaxTagGap = s.MaxReach = s.MaxSpeed = s.LongestAir = 0f;
        }

        public static void ToggleTrust(Suspect s)
        {
            if (s.UserId.Length == 0) return;
            if (!Trusted.Remove(s.UserId)) { Trusted.Add(s.UserId); Clear(s.Actor); }
        }

        private static void CheckRoom()
        {
            string now = "";
            try
            {
                var ns = NetworkSystem.Instance;
                now = ns != null && ns.InRoom ? ns.RoomName ?? "" : "";
            }
            catch { }
            if (now == Room) return;
            foreach (var s in suspects.Values)
            {
                if (s.IsLocal || s.Score < 3f) continue;
                History.Insert(0, new HistoryEntry { Name = s.Name, UserId = s.UserId, Platform = s.Platform, Room = Room, Score = s.Score, Summary = s.Top(3), When = DateTime.Now });
            }
            if (History.Count > 50) History.RemoveRange(50, History.Count - 50);
            Room = now;
            suspects.Clear();
            wasTagged.Clear();
            tagBursts.Clear();
            recentTags.Clear();
            seenWatch.Clear();
            globalGrace = Time.unscaledTime + 4f;
        }

        // ---------- Watchlist ----------
        private static string WatchPath => Path.Combine(Folder, "watchlist.txt");

        private static void LoadWatchlist()
        {
            try
            {
                if (!File.Exists(WatchPath)) return;
                foreach (var line in File.ReadAllLines(WatchPath))
                {
                    var parts = line.Split('|');
                    if (parts.Length < 1 || parts[0].Trim().Length == 0 || parts[0].StartsWith("#")) continue;
                    var w = new WatchEntry { UserId = parts[0].Trim(), Name = parts.Length > 1 ? parts[1] : "", Reason = parts.Length > 2 ? parts[2] : "", Date = parts.Length > 3 ? parts[3] : "" };
                    Watchlist[w.UserId] = w;
                }
            }
            catch { }
        }

        private static void SaveWatchlist()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var sb = new StringBuilder("# userId|name|reason|date  (one player per line; delete a line to remove them)\n");
                foreach (var w in Watchlist.Values) sb.Append(w.UserId).Append('|').Append(w.Name.Replace("|", "")).Append('|').Append(w.Reason.Replace("|", "")).Append('|').Append(w.Date).Append('\n');
                File.WriteAllText(WatchPath, sb.ToString());
            }
            catch { }
        }

        public static void AddWatch(Suspect s, string reason)
        {
            if (s.UserId.Length == 0) return;
            Watchlist[s.UserId] = new WatchEntry { UserId = s.UserId, Name = Clean(s.Name), Reason = reason, Date = DateTime.Now.ToString("yyyy-MM-dd") };
            SaveWatchlist();
        }

        public static void RemoveWatch(string userId)
        {
            if (Watchlist.Remove(userId)) SaveWatchlist();
        }

        // ---------- Report ----------
        public static string Describe(Suspect s)
        {
            var parts = new List<string>();
            if (s.MaxReach > 0f) parts.Add($"reach {s.MaxReach:0.00} m");
            if (s.Tags > 0) parts.Add($"{s.Tags} tags, avg gap {s.TagGapSum / s.Tags:0.00} m, max {s.MaxTagGap:0.00} m" + (s.FarTags > 0 ? $", {s.FarTags} too far" : ""));
            if (s.MaxSpeed > 0f) parts.Add($"top speed {s.MaxSpeed:0.0} m/s");
            if (s.LongestAir > 1f) parts.Add($"longest air {s.LongestAir:0.0} s");
            if (s.Fps > 0) parts.Add($"{s.Fps} fps" + (s.TargetFps > 0 ? $" / {s.TargetFps}" : "") + $", {s.Ping} ms");
            return string.Join("  ·  ", parts);
        }

        public static string ExportReport()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var sb = new StringBuilder();
                sb.AppendLine("Anarchy Anti-Cheat report  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  room " + (Room.Length > 0 ? Room : "(none)"));
                sb.AppendLine("Evidence, not proof: check the clip before acting.");
                sb.AppendLine();
                foreach (var s in suspects.Values.OrderByDescending(x => x.Score))
                {
                    sb.AppendLine($"{Clean(s.Name)}  ({s.UserId}{(s.Platform.Length > 0 ? ", " + s.Platform : "")})  {LevelNames[s.Level]}  score {s.Score:0.#}");
                    sb.AppendLine("  " + Describe(s));
                    foreach (var e in s.Evidence) sb.AppendLine($"  [{e.When:HH:mm:ss}] {e.Category}: {e.Detail}  (+{e.Weight:0.#})");
                    sb.AppendLine();
                }
                string path = Path.Combine(Folder, "Report " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".txt");
                File.WriteAllText(path, sb.ToString());
                return path;
            }
            catch (Exception e) { return "Couldn't save: " + e.Message; }
        }

        public static string Clean(string s) => Str.Clean(s ?? "");

        // ---------- On screen ----------
        private static GUIStyle label;

        public static void Draw()
        {
            if (!On || (!ReachLines && !WarnAboveHeads) || Event.current.type != EventType.Repaint) return;
            var cam = StreamCam != null ? StreamCam() : null;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var old = GUI.color;

            if (ReachLines)
            {
                var t = Target != null ? Target() : null;
                if (t != null && t.Head != null)
                {
                    float scale = Mathf.Max(0.05f, t.Scale);
                    float limit = ArmBase * 1.15f * Mathf.Clamp(Tolerance, 0.5f, 3f) + 0.1f;
                    foreach (var hand in new[] { t.LeftHand, t.RightHand })
                    {
                        if (hand == null) continue;
                        float r = (hand.position - t.Head.position).magnitude / scale;
                        var c = r > limit ? LevelColors[3] : r > limit * 0.85f ? LevelColors[1] : LevelColors[0];
                        if (!ToScreen(cam, t.Head.position, out var a) || !ToScreen(cam, hand.position, out var b)) continue;
                        Line(a, b, c, 3f);
                        GUI.color = c;
                        GUI.Label(new Rect(b.x - 40f, b.y - 22f, 80f, 20f), r.ToString("0.00") + " m", label);
                    }
                }
            }

            if (WarnAboveHeads)
            {
                foreach (var p in Roster.Players)
                {
                    if (p == null || p.Head == null || p.IsLocal) continue;
                    var s = Get(p.Actor);
                    if (s == null || s.Level < 2) continue;
                    if (!ToScreen(cam, p.Head.position + Vector3.up * 0.55f * Mathf.Max(0.3f, p.Scale), out var at)) continue;
                    GUI.color = LevelColors[s.Level];
                    GUI.Label(new Rect(at.x - 90f, at.y - 12f, 180f, 24f), "⚠ " + LevelNames[s.Level].ToUpperInvariant(), label);
                }
            }
            GUI.color = old;
        }

        private static bool ToScreen(Camera cam, Vector3 world, out Vector2 gui)
        {
            var sp = cam.WorldToScreenPoint(world);
            gui = new Vector2(sp.x, Screen.height - sp.y);
            return sp.z > 0.05f;
        }

        private static void Line(Vector2 a, Vector2 b, Color c, float width)
        {
            var m = GUI.matrix;
            float len = (b - a).magnitude;
            if (len < 1f) return;
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            GUI.color = c;
            GUIUtility.RotateAroundPivot(ang, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), Texture2D.whiteTexture);
            GUI.matrix = m;
        }
    }
}
