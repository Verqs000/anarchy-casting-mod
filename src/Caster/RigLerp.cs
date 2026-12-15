using System;
using System.Collections.Generic;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>
    /// Rig smoothing: how other players' gorillas move on this PC. The game moves every remote rig part of the way to
    /// where its network update says each frame (the "lerp"): lower is smoother and floatier, higher is snappier and
    /// more exact. Body, fingers and the snap distance (how far a rig may be off before it jumps instead of gliding)
    /// can each be set, for everyone or only the player you spectate. Only your game sees it.
    /// </summary>
    internal static class RigLerp
    {
        public const float Min = 0.01f;
        public const float Max = 1f;
        public const float Normal = 0.16f;

        public static float Value = Normal;
        public static bool Custom { get; private set; }
        public static float GameDefault { get; private set; } = -1f;

        /// <summary>Finger smoothing (0 = the game's own).</summary>
        public static float Fingers;
        public static float FingersDefault { get; private set; } = -1f;
        /// <summary>Snap distance in metres (0 = the game's own).</summary>
        public static float Snap;
        public static float SnapDefault { get; private set; } = -1f;
        /// <summary>Apply only to the spectated player; everyone else moves as the game normally does.</summary>
        public static bool OnlyTarget;
        public static Func<VRRig> TargetRig;

        public static readonly (string name, float body, float fingers)[] Presets =
        {
            ("Snappy", 0.6f, 0.9f),
            ("Game", 0f, 0f),
            ("Smooth", 0.09f, 0.25f),
            ("Silky", 0.05f, 0.15f),
            ("Cinematic", 0.025f, 0.08f),
        };

        private struct Orig { public float Body, Fingers, Snap; }
        private static readonly Dictionary<VRRig, Orig> originals = new Dictionary<VRRig, Orig>();
        private static float nextScan;

        private static float Middle => Mathf.Clamp(GameDefault > 0f ? GameDefault : Normal, Min + 0.01f, Max - 0.01f);

        public static float Shown => Value <= Middle
            ? 50f * Mathf.InverseLerp(Min, Middle, Value)
            : 50f + 50f * Mathf.InverseLerp(Middle, Max, Value);

        public static void SetShown(float s)
        {
            if (Mathf.Approximately(s, 50f)) ResetToGame();
            else Set(s < 50f ? Mathf.Lerp(Min, Middle, s / 50f) : Mathf.Lerp(Middle, Max, (s - 50f) / 50f));
        }

        public static void Set(float v)
        {
            Value = Mathf.Clamp(v, Min, Max);
            Custom = true;
        }

        public static void ResetToGame()
        {
            Custom = false;
            Value = GameDefault > 0f ? GameDefault : Normal;
            Restore();
        }

        public static void ApplyPreset(int i)
        {
            var p = Presets[Mathf.Clamp(i, 0, Presets.Length - 1)];
            if (p.body <= 0f) { ResetToGame(); Fingers = 0f; Snap = 0f; return; }
            Set(p.body);
            Fingers = p.fingers;
        }

        /// <summary>The preset matching the current settings, or -1.</summary>
        public static int CurrentPreset()
        {
            for (int i = 0; i < Presets.Length; i++)
            {
                var p = Presets[i];
                if (p.body <= 0f) { if (!Custom && Fingers <= 0f) return i; continue; }
                if (Custom && Mathf.Abs(Value - p.body) < 0.002f && Mathf.Abs(Fingers - p.fingers) < 0.002f) return i;
            }
            return -1;
        }

        private static bool Active => Custom || Fingers > 0f || Snap > 0f;

        private static void Learn(VRRig rig)
        {
            if (GameDefault < 0f && rig.lerpValueBody > 0f)
            {
                GameDefault = rig.lerpValueBody;
                if (!Custom) Value = Mathf.Clamp(GameDefault, Min, Max);
            }
            if (FingersDefault < 0f && rig.lerpValueFingers > 0f) FingersDefault = rig.lerpValueFingers;
            if (SnapDefault < 0f && rig.doNotLerpConstant > 0f) SnapDefault = rig.doNotLerpConstant;
        }

        public static void Tick()
        {
            var local = VRRig.LocalRig;
            if ((GameDefault < 0f || FingersDefault < 0f) && Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 2f;
                try
                {
                    var all = VRRigCache.AllRigs;
                    if (all != null)
                        foreach (var rig in all)
                            if (rig != null && rig != local && !rig.isOfflineVRRig && !originals.ContainsKey(rig))
                            {
                                Learn(rig);
                                break;
                            }
                }
                catch { }
            }
            if (!Active) { if (originals.Count > 0) Restore(); return; }
            IReadOnlyList<VRRig> rigs = null;
            try { rigs = VRRigCache.ActiveRigs; }
            catch { }
            if (rigs == null) return;
            VRRig only = null;
            if (OnlyTarget && TargetRig != null) { try { only = TargetRig(); } catch { } }
            for (int i = 0; i < rigs.Count; i++)
            {
                var rig = rigs[i];
                if (rig == null || rig == local || rig.isOfflineVRRig) continue;
                bool known = originals.TryGetValue(rig, out var o);
                if (OnlyTarget && rig != only)
                {
                    // Not the one being watched: back to how the game had it.
                    if (known)
                    {
                        rig.lerpValueBody = o.Body;
                        rig.lerpValueFingers = o.Fingers;
                        rig.doNotLerpConstant = o.Snap;
                        originals.Remove(rig);
                    }
                    continue;
                }
                if (!known)
                {
                    Learn(rig);
                    o = new Orig { Body = rig.lerpValueBody, Fingers = rig.lerpValueFingers, Snap = rig.doNotLerpConstant };
                    originals[rig] = o;
                }
                rig.lerpValueBody = Custom ? Value : o.Body;
                rig.lerpValueFingers = Fingers > 0f ? Fingers : o.Fingers;
                rig.doNotLerpConstant = Snap > 0f ? Snap : o.Snap;
            }
        }

        public static void Restore()
        {
            foreach (var kv in originals)
            {
                if (kv.Key == null) continue;
                kv.Key.lerpValueBody = kv.Value.Body;
                kv.Key.lerpValueFingers = kv.Value.Fingers;
                kv.Key.doNotLerpConstant = kv.Value.Snap;
            }
            originals.Clear();
        }
    }
}
