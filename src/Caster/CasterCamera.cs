using System;
using GorillaLocomotion;
using GorillaNetworking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace DevicularCaster
{
    internal enum CamMode { Regular, FirstPerson, Freecam, Follow, Orbit }

    internal sealed class CasterCamera
    {
        public static readonly string[] ModeNames = { "Regular", "First Person", "Freecam", "Spectator", "Orbit" };

        public CamMode Mode { get; private set; } = CamMode.Regular;
        public bool Ready { get; private set; }
        public Camera Cam { get; private set; }

        public float Fov = 100f;
        public float NearClip = 0.03f;
        public float MoveSmooth = 0.55f;
        public float TurnSmooth = 0.6f;
        public float FreeSpeed = 4f;
        public float MouseSensitivity = 0.15f;
        private const float OrbitBack = 1f;
        private const float OrbitSide = 0.36f;
        private const float OrbitUp = 0.86f;
        private const float HeadLift = 0.39f;
        private Vector3 bodyHeading = Vector3.forward;
        public bool FollowFirstPerson;
        public bool TrackHead = true;
        public Vector3 FollowNudge;

        public void ResetNudge() => FollowNudge = Vector3.zero;
        public bool ListenFromCamera;
        public bool AutoDirector;
        public float DirectorSeconds = 6f;

        // Orbit: circles the player you follow.
        public float OrbitSpeed = 18f;
        public float OrbitRadius = 2.6f;
        public float OrbitHeight = 0.9f;
        private float orbitAngle;

        /// <summary>Degrees the field of view widens at full speed (the "speed kick"); 0 is off.</summary>
        public float SpeedFov;
        /// <summary>Cut straight to a new player instead of gliding over to them.</summary>
        public bool CutOnSwitch;
        /// <summary>How fast the player you follow is moving, in meters a second (smoothed).</summary>
        public float TargetSpeed { get; private set; }
        private Vector3 lastTargetPos;
        private int lastTargetActor = int.MinValue;
        /// <summary>Raised when the camera moves on to another player (for the cut flash and the target card).</summary>
        public static event Action<CastPlayer> TargetChanged;

        // Camera shots: four saved spots you can fly back to (Alt+1-4, Alt+Shift+1-4 saves).
        public readonly Vector3[] ShotPos = new Vector3[4];
        public readonly Vector2[] ShotRot = new Vector2[4];
        public readonly bool[] ShotSet = new bool[4];

        // Lens motion: a subtle handheld drift and a Dutch (rolled) angle, on top of every manual mode.
        /// <summary>Handheld camera drift, 0 (locked off) ... 1 (shoulder cam).</summary>
        public float Shake;
        /// <summary>Roll in degrees (a Dutch angle). 0 is level.</summary>
        public float Dutch;
        /// <summary>0-1: the follow camera aims ahead of where the player is going.</summary>
        public float LookAhead;
        /// <summary>0-1: smooths the head's shake in the first-person (POV) view.</summary>
        public float PovSmooth;
        /// <summary>Keeps the POV view's horizon level (no head roll).</summary>
        public bool PovLevel;
        /// <summary>How quickly the field of view follows changes (zoom, FOV slider, speed kick).</summary>
        public float FovSpeed = 8f;
        /// <summary>A short camera punch (shake and FOV kick) when the spectated player tags or is tagged.</summary>
        public bool TagPunch;
        /// <summary>When the spectated player is tagged: 0 stay on them, 1 follow the tagger, 2 jump to the nearest runner.</summary>
        public int AfterTag;
        public static readonly string[] AfterTagNames = { "Stay on them", "Follow the tagger", "Nearest runner" };
        public float PunchStrength = 0.6f;
        public Vector3 TargetVelocity { get; private set; }
        private float punch;
        private Vector3 lead;
        public static readonly (string name, float fov)[] FovPresets = { ("Fisheye", 150f), ("Wide", 120f), ("Normal", 100f), ("Classic", 80f), ("Tele", 55f), ("Zoom", 35f) };

        public void Punch(float strength = 1f) => punch = Mathf.Max(punch, Mathf.Clamp01(strength));

        /// <summary>Drone flight for Freecam: momentum, eased turns and banking into turns, like an FPV drone.</summary>
        public bool Drone;
        /// <summary>0 = snappy ... 1 = floaty.</summary>
        public float DroneInertia = 0.55f;
        /// <summary>How far it rolls into turns and strafes, 0 ... 2.</summary>
        public float DroneBank = 1f;
        private Vector3 droneVel;
        private Vector2 droneTurn;
        private float droneRoll;

        // Camera path: a smooth fly-through of the saved shots, in order (Alt+0 plays and stops).
        public float PathSeconds = 4f;
        public bool PathLoop = true;
        public bool PathPlaying { get; private set; }
        private float pathT;
        private readonly int[] pathIdx = new int[4];
        private int pathCount;
        private Vector3 finalPos;
        private Quaternion finalRot = Quaternion.identity;

        public int TargetActor { get; private set; } = int.MinValue;

        public CastPlayer TargetPlayer => TargetActor == int.MinValue ? null : Roster.ByActor(TargetActor);

        public bool IsTarget(CastPlayer p) => p != null && Following && p.Actor == TargetActor;

        /// <summary>The camera is on a player (Spectator or Orbit).</summary>
        public bool Following => Mode == CamMode.Follow || Mode == CamMode.Orbit;

        private Behaviour brain, virtualCamera;
        private float baseFov, baseNear;
        private bool lensSaved;
        private AudioListener playerListener, cameraListener;
        private Vector3 freePos, curPos, goalPos;
        private Vector2 freeRot;
        private Quaternion curRot, goalRot;
        private bool hasPose, hooked;
        private float nextDirector, nextInitTry;

        public string TargetName => TargetPlayer?.Name ?? "";

        public void TryInit()
        {
            if (Ready || Time.unscaledTime < nextInitTry) return;
            nextInitTry = Time.unscaledTime + 1f;
            try
            {
                var gt = GorillaTagger.Instance;
                if (gt == null || gt.thirdPersonCamera == null || GTPlayer.Instance == null) return;
                var cam = gt.thirdPersonCamera.GetComponentInChildren<Camera>(true);
                if (cam == null) return;
                Cam = cam;
                foreach (var b in gt.thirdPersonCamera.GetComponentsInChildren<Behaviour>(true))
                {
                    if (b == null) continue;
                    string n = b.GetType().Name;
                    if (virtualCamera == null && (n == "CinemachineVirtualCamera" || n == "CinemachineCamera")) virtualCamera = b;
                    if (brain == null && n == "CinemachineBrain") brain = b;
                }
                playerListener = GTPlayer.Instance.GetComponentInChildren<AudioListener>();
                cameraListener = cam.GetComponent<AudioListener>();
                if (cameraListener == null) cameraListener = cam.gameObject.AddComponent<AudioListener>();
                cameraListener.enabled = false;
                if (!hooked)
                {
                    RenderPipelineManager.beginCameraRendering += OnBeginCamera;
                    hooked = true;
                }
                Ready = true;
                Plugin.Log.LogInfo($"Caster camera ready (brain {(brain != null)}, virtual camera {(virtualCamera != null)}).");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Caster camera not ready yet: " + e.Message);
            }
        }

        public void Shutdown()
        {
            if (hooked) RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            hooked = false;
        }

        private bool Manual => Mode == CamMode.Freecam || Mode == CamMode.Follow || Mode == CamMode.Orbit;

        public void SetMode(CamMode mode)
        {
            if (!Ready) return;
            bool wasManual = Manual;
            if (mode != CamMode.Freecam) PathPlaying = false;
            Mode = mode;
            if (Manual && !wasManual)
            {
                baseFov = Cam.fieldOfView;
                baseNear = Cam.nearClipPlane;
                lensSaved = true;
            }
            if (brain != null) brain.enabled = !Manual;
            if (virtualCamera != null) virtualCamera.enabled = !Manual;
            Cam.gameObject.SetActive(mode != CamMode.FirstPerson);
            if (Manual)
            {
                curPos = Cam.transform.position;
                curRot = Cam.transform.rotation;
                finalPos = curPos;
                finalRot = curRot;
                hasPose = true;
                if (mode == CamMode.Freecam)
                {
                    freePos = curPos;
                    var eul = curRot.eulerAngles;
                    freeRot = new Vector2(eul.x > 180f ? eul.x - 360f : eul.x, eul.y);
                }
                if ((mode == CamMode.Follow || mode == CamMode.Orbit) && TargetPlayer == null) PickAnyTarget();
            }
            else
            {
                RestoreLens();
            }
            ApplyListeners();
        }

        private void RestoreLens()
        {
            if (lensSaved)
            {
                Cam.fieldOfView = baseFov;
                Cam.nearClipPlane = baseNear;
                lensSaved = false;
            }
        }

        public void CycleMode(int dir)
        {
            int n = ModeNames.Length;
            SetMode((CamMode)(((int)Mode + dir + n) % n));
        }

        public void Follow(CastPlayer p)
        {
            if (p == null) return;
            TargetActor = p.Actor;
            // With the auto director on it carries on as usual from the player you picked; nothing holds it back.
            Director.Picked();
            if (!Following) SetMode(CamMode.Follow);
        }

        /// <summary>The next (+1) or previous (-1) player in the list. Works with the menu closed.</summary>
        public CastPlayer CycleTarget(int dir)
        {
            var list = Roster.Ordered;
            if (list == null || list.Count == 0) return null;
            int at = -1;
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].Actor == TargetActor) { at = i; break; }
            int next = at < 0 ? (dir > 0 ? 0 : list.Count - 1) : ((at + dir) % list.Count + list.Count) % list.Count;
            var p = list[next];
            Follow(p);
            return p;
        }

        public void FollowIndex(int index)
        {
            var p = Roster.ByIndex(index);
            if (p != null) Follow(p);
        }

        private void PickAnyTarget()
        {
            TargetActor = Roster.Players.Count > 0 ? Roster.Players[0].Actor : int.MinValue;
        }

        private void ApplyListeners()
        {
            bool fromCamera = ListenFromCamera && Ready && Mode != CamMode.FirstPerson && Cam.gameObject.activeInHierarchy;
            if (cameraListener != null) cameraListener.enabled = fromCamera;
            if (playerListener != null) playerListener.enabled = !fromCamera;
        }

        public void Update(bool typing, bool pointerOverMenu)
        {
            // Players' new colors, in every camera mode (see PlayerColors).
            PlayerColors.UpdateColor();
            if (!Ready) return;
            if (Cam == null)
            {
                Ready = false;
                return;
            }
            ApplyListeners();

            if (Following)
            {
                if (TargetPlayer == null) PickAnyTarget();
                // The auto director looks a few times a second, so a chase is caught as it starts; it decides
                // itself when a switch is worth it (see Director).
                if (AutoDirector && Time.unscaledTime >= nextDirector)
                {
                    nextDirector = Time.unscaledTime + 0.25f;
                    var best = Director.Pick(TargetActor, DirectorSeconds);
                    if (best != null) TargetActor = best.Actor;
                }
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var kb = Keyboard.current;
            var gp = Gamepad.current;

            if (Following && !(Mode == CamMode.Follow && FollowFirstPerson) && kb != null && !typing)
            {
                var n = Vector3.zero;
                if (kb.wKey.isPressed) n.z += 1f;
                if (kb.sKey.isPressed) n.z -= 1f;
                if (kb.dKey.isPressed) n.x += 1f;
                if (kb.aKey.isPressed) n.x -= 1f;
                if (kb.qKey.isPressed) n.y += 1f;
                if (kb.eKey.isPressed) n.y -= 1f;
                if (kb.rKey.wasPressedThisFrame) ResetNudge();
                float fast = kb.shiftKey.isPressed ? 3f : 1f;
                var nudge = FollowNudge + n * 0.9f * fast * dt;
                nudge.x = Mathf.Clamp(nudge.x, -2.5f, 2.5f);
                nudge.y = Mathf.Clamp(nudge.y, -1.2f, 2.5f);
                nudge.z = Mathf.Clamp(nudge.z, -3f, 1.4f);
                FollowNudge = nudge;
            }

            ScrollInput(kb, typing, pointerOverMenu);

            if (Mode == CamMode.Freecam)
            {
                var move = Vector3.zero;
                var turn = Vector2.zero;
                if (kb != null && !typing)
                {
                    if (kb.wKey.isPressed) move.z += 1f;
                    if (kb.sKey.isPressed) move.z -= 1f;
                    if (kb.dKey.isPressed) move.x += 1f;
                    if (kb.aKey.isPressed) move.x -= 1f;
                    if (kb.qKey.isPressed) move.y += 1f;
                    if (kb.eKey.isPressed) move.y -= 1f;
                    if (kb.upArrowKey.isPressed) turn.x -= 1f;
                    if (kb.downArrowKey.isPressed) turn.x += 1f;
                    if (kb.rightArrowKey.isPressed) turn.y += 1f;
                    if (kb.leftArrowKey.isPressed) turn.y -= 1f;
                }
                if (gp != null)
                {
                    var ls = gp.leftStick.ReadValue();
                    var rs = gp.rightStick.ReadValue();
                    if (ls.sqrMagnitude > 0.01f) { move.x += ls.x; move.z += ls.y; }
                    if (rs.sqrMagnitude > 0.01f) { turn.y += rs.x; turn.x -= rs.y; }
                    if (gp.leftShoulder.isPressed) move.y -= 1f;
                    if (gp.rightShoulder.isPressed) move.y += 1f;
                }
                // Flying by hand takes over from a playing camera path, right where it is.
                if (PathPlaying && (move.sqrMagnitude > 0.01f || turn.sqrMagnitude > 0.01f)) StopPath();
                float boost = kb != null && !typing && kb.shiftKey.isPressed ? 3f : 1f;
                var rot = Quaternion.Euler(freeRot.x, freeRot.y, 0f);
                var wish = (rot * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y) * FreeSpeed * boost;
                if (Drone && !PathPlaying)
                {
                    float inertia = Mathf.Clamp01(DroneInertia);
                    droneVel = Vector3.Lerp(droneVel, wish, 1f - Mathf.Exp(-Mathf.Lerp(14f, 1.1f, inertia) * dt));
                    droneTurn = Vector2.Lerp(droneTurn, turn, 1f - Mathf.Exp(-Mathf.Lerp(16f, 2.5f, inertia) * dt));
                    freePos += droneVel * dt;
                    freeRot += droneTurn * 90f * dt;
                    // Bank into strafes and yaw, like a real drone tilting to fly sideways.
                    float lateral = Vector3.Dot(droneVel, rot * Vector3.right) / Mathf.Max(1f, FreeSpeed);
                    float bank = -(lateral * 9f + droneTurn.y * 12f) * Mathf.Clamp(DroneBank, 0f, 2f);
                    droneRoll = Mathf.Lerp(droneRoll, Mathf.Clamp(bank, -35f, 35f), 1f - Mathf.Exp(-5f * dt));
                }
                else
                {
                    droneVel = Vector3.zero;
                    droneTurn = Vector2.zero;
                    droneRoll = Mathf.Lerp(droneRoll, 0f, 1f - Mathf.Exp(-6f * dt));
                    freePos += wish * dt;
                    freeRot += turn * 90f * dt;
                }

                var mouse = Mouse.current;
                if (mouse != null && mouse.rightButton.isPressed && !pointerOverMenu)
                {
                    var d = mouse.delta.ReadValue();
                    if (PathPlaying && d.sqrMagnitude > 0.5f) StopPath();
                    freeRot += new Vector2(-d.y, d.x) * MouseSensitivity;
                }
                freeRot.x = Mathf.Clamp(freeRot.x, -89f, 89f);
            }
        }

        /// <summary>The scroll wheel zooms (whenever the mouse isn't over the menu). Shift + scroll in the follow cam moves it closer or further. Middle click resets.</summary>
        public bool ScrollZoom = true;
        /// <summary>The zoom the wheel set: 1 is the normal field of view, below 1 zooms in.</summary>
        public float Zoom => zoom;
        private float zoom = 1f, zoomGoal = 1f;

        public void ResetZoom() => zoomGoal = 1f;

        private void ScrollInput(Keyboard kb, bool typing, bool pointerOverMenu)
        {
            var mouse = Mouse.current;
            if (!ScrollZoom || mouse == null || typing || pointerOverMenu) return;
            if (mouse.middleButton.wasPressedThisFrame) zoomGoal = 1f;
            float s = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(s) < 0.01f) return;
            // Windows reports 120 per notch; some devices report 1. Either way: one notch = one step.
            float notches = Mathf.Abs(s) >= 20f ? s / 120f : s;
            bool shift = kb != null && kb.shiftKey.isPressed;
            if (shift && Following && !(Mode == CamMode.Follow && FollowFirstPerson))
            {
                var nudge = FollowNudge;
                nudge.z = Mathf.Clamp(nudge.z + notches * 0.25f, -3f, 1.4f);
                FollowNudge = nudge;
                return;
            }
            zoomGoal = Mathf.Clamp(zoomGoal * Mathf.Pow(0.88f, notches), 0.12f, 1.6f);
        }

        public void LateUpdate()
        {
            if (!Ready || !Manual || Cam == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            TrackTarget(dt);
            if (PathPlaying) AdvancePath(dt);
            if (!ComputeGoal(out float scale)) return;
            bool insideHead = Mode == CamMode.Follow && FollowFirstPerson;
            if (insideHead && PovLevel)
            {
                var fwd = goalRot * Vector3.forward;
                if (Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) < 0.98f) goalRot = Quaternion.LookRotation(fwd, Vector3.up);
            }
            // Look-ahead: aim (and drift) a little toward where the player is heading.
            lead = Vector3.Lerp(lead, Following && !insideHead ? TargetVelocity : Vector3.zero, 1f - Mathf.Exp(-2.5f * dt));
            if (LookAhead > 0.001f && !insideHead && lead.sqrMagnitude > 0.01f)
            {
                var flat = Vector3.ClampMagnitude(new Vector3(lead.x, lead.y * 0.3f, lead.z), 12f);
                var aim = goalPos + goalRot * Vector3.forward * (2.5f * scale) + flat * (0.22f * LookAhead);
                goalPos += flat * (0.06f * LookAhead);
                var dir = aim - goalPos;
                if (dir.sqrMagnitude > 1e-4f) goalRot = Quaternion.LookRotation(dir, Vector3.up);
            }
            float kp = insideHead ? 40f : Mathf.Lerp(30f, 2.5f, MoveSmooth);
            float kr = insideHead ? Mathf.Lerp(30f, 3f, Mathf.Clamp01(PovSmooth)) : Mathf.Lerp(30f, 2.5f, TurnSmooth);
            if (!hasPose)
            {
                curPos = goalPos;
                curRot = goalRot;
                hasPose = true;
            }
            if (PathPlaying)
            {
                // The path is already smooth: no extra lag on top of it.
                curPos = goalPos;
                curRot = goalRot;
            }
            else
            {
                curPos = Vector3.Lerp(curPos, goalPos, 1f - Mathf.Exp(-kp * dt));
                curRot = Quaternion.Slerp(curRot, goalRot, 1f - Mathf.Exp(-kr * dt));
            }
            float kick = Following && SpeedFov > 0f ? SpeedFov * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 11f, TargetSpeed)) : 0f;
            zoom = Mathf.Lerp(zoom, zoomGoal, 1f - Mathf.Exp(-12f * dt));
            punch = Mathf.MoveTowards(punch, 0f, dt * 2.2f);
            float punchFov = punch * punch * 14f * PunchStrength;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, Mathf.Clamp((Fov + kick) * zoom + punchFov, 8f, 170f), 1f - Mathf.Exp(-Mathf.Clamp(FovSpeed, 1f, 30f) * dt));
            Cam.nearClipPlane = Mathf.Max(0.005f, (insideHead ? Mathf.Max(NearClip, 0.08f) : NearClip) * scale);
            LensMotion(insideHead, scale);
            Cam.transform.SetPositionAndRotation(finalPos, finalRot);
        }

        /// <summary>The handheld drift and Dutch angle, layered on the smoothed pose (never inside a head).</summary>
        private void LensMotion(bool insideHead, float scale)
        {
            finalPos = curPos;
            finalRot = curRot;
            if (insideHead) return;
            float roll = Dutch + (Mode == CamMode.Freecam ? droneRoll : 0f);
            if (Shake > 0.001f)
            {
                // Layered Perlin noise: slow breathing plus a little faster wobble, like a camera on a shoulder.
                float t = Time.unscaledTime;
                float amp = Shake * 1.4f;
                float pitch = (N(t * 0.55f, 0.1f) * 0.75f + N(t * 1.9f, 3.3f) * 0.25f) * amp;
                float yaw = (N(1.7f, t * 0.45f) * 0.75f + N(5.1f, t * 1.6f) * 0.25f) * amp * 1.25f;
                roll += N(t * 0.35f, 9.4f) * amp * 0.6f;
                finalRot = curRot * Quaternion.Euler(pitch, yaw, 0f);
                finalPos = curPos + curRot * new Vector3(N(t * 0.4f, 12f), N(14f, t * 0.4f), 0f) * (0.025f * Shake * scale);
            }
            if (punch > 0.001f)
            {
                float t = Time.unscaledTime * 38f;
                float a = punch * punch * 3.2f * PunchStrength;
                finalRot *= Quaternion.Euler(N(t, 2.2f) * a, N(7.7f, t) * a, 0f);
                roll += N(t * 0.8f, 5.5f) * a * 0.8f;
            }
            if (Mathf.Abs(roll) > 0.01f) finalRot *= Quaternion.Euler(0f, 0f, roll);
        }

        private static float N(float x, float y) => (Mathf.PerlinNoise(x, y) - 0.5f) * 2f;

        /// <summary>Plays the camera path through the saved shots (needs two or more). False if there aren't enough.</summary>
        public bool PlayPath()
        {
            if (!Ready) return false;
            pathCount = 0;
            for (int i = 0; i < ShotSet.Length; i++) if (ShotSet[i]) pathIdx[pathCount++] = i;
            if (pathCount < 2) return false;
            if (Mode != CamMode.Freecam) SetMode(CamMode.Freecam);
            pathT = 0f;
            PathPlaying = true;
            return true;
        }

        /// <summary>Stops the path where it is; the free camera carries on from there.</summary>
        public void StopPath()
        {
            if (!PathPlaying) return;
            PathPlaying = false;
            freePos = curPos;
            var e = curRot.eulerAngles;
            freeRot = new Vector2(e.x > 180f ? e.x - 360f : e.x, e.y);
        }

        private void AdvancePath(float dt)
        {
            int legs = PathLoop ? pathCount : pathCount - 1;
            float total = legs * Mathf.Max(0.5f, PathSeconds);
            pathT += dt;
            if (!PathLoop && pathT >= total)
            {
                PathPose(legs - 1, 1f, out freePos, out var q);
                var e = q.eulerAngles;
                freeRot = new Vector2(e.x > 180f ? e.x - 360f : e.x, e.y);
                PathPlaying = false;
                return;
            }
            if (PathLoop) pathT %= total;
        }

        private int PathAt(int k)
        {
            if (PathLoop) return pathIdx[((k % pathCount) + pathCount) % pathCount];
            return pathIdx[Mathf.Clamp(k, 0, pathCount - 1)];
        }

        /// <summary>Where the path is: a Catmull-Rom spline through the shots.</summary>
        private void PathPose(int leg, float f, out Vector3 pos, out Quaternion rot)
        {
            int a = PathAt(leg - 1), b = PathAt(leg), c = PathAt(leg + 1), d = PathAt(leg + 2);
            pos = CatmullRom(ShotPos[a], ShotPos[b], ShotPos[c], ShotPos[d], f);
            // Angles are unwrapped around the leg's start so a turn always takes the short way round.
            float yb = ShotRot[b].y;
            float ya = yb + Mathf.DeltaAngle(yb, ShotRot[a].y);
            float yc = yb + Mathf.DeltaAngle(yb, ShotRot[c].y);
            float yd = yc + Mathf.DeltaAngle(yc, ShotRot[d].y);
            float yaw = CatmullRom(ya, yb, yc, yd, f);
            float pitch = Mathf.Clamp(CatmullRom(ShotRot[a].x, ShotRot[b].x, ShotRot[c].x, ShotRot[d].x, f), -89f, 89f);
            rot = Quaternion.Euler(pitch, yaw, 0f);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        private static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        /// <summary>The followed player's speed, and the cut (or glide) when the camera moves on to someone else.</summary>
        private void TrackTarget(float dt)
        {
            var t = Following ? TargetPlayer : null;
            if (t == null || t.Head == null)
            {
                TargetSpeed = Mathf.Lerp(TargetSpeed, 0f, 1f - Mathf.Exp(-4f * dt));
                lastTargetActor = int.MinValue;
                return;
            }
            var pos = t.Body != null ? t.Body.position : t.Head.position;
            if (t.Actor != lastTargetActor)
            {
                bool first = lastTargetActor == int.MinValue;
                lastTargetActor = t.Actor;
                lastTargetPos = pos;
                TargetSpeed = 0f;
                if (CutOnSwitch && !first) hasPose = false;
                try { TargetChanged?.Invoke(t); } catch { }
                return;
            }
            if (dt > 1e-4f)
            {
                float v = Vector3.Distance(pos, lastTargetPos) / dt;
                // A teleport (respawn, map change) isn't speed.
                if (v < 60f)
                {
                    TargetSpeed = Mathf.Lerp(TargetSpeed, v, 1f - Mathf.Exp(-6f * dt));
                    TargetVelocity = Vector3.Lerp(TargetVelocity, (pos - lastTargetPos) / dt, 1f - Mathf.Exp(-6f * dt));
                }
            }
            lastTargetPos = pos;
        }

        /// <summary>Saves where the camera is now as shot 1-4.</summary>
        public bool SaveShot(int i)
        {
            if (!Ready || Cam == null || i < 0 || i >= ShotPos.Length) return false;
            ShotPos[i] = Cam.transform.position;
            var e = Cam.transform.rotation.eulerAngles;
            ShotRot[i] = new Vector2(e.x > 180f ? e.x - 360f : e.x, e.y);
            ShotSet[i] = true;
            return true;
        }

        /// <summary>Flies the free camera to shot 1-4 (it glides there with the move smoothing).</summary>
        public bool GoShot(int i)
        {
            if (!Ready || i < 0 || i >= ShotPos.Length || !ShotSet[i]) return false;
            if (Mode != CamMode.Freecam) SetMode(CamMode.Freecam);
            PathPlaying = false;
            freePos = ShotPos[i];
            freeRot = ShotRot[i];
            return true;
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != Cam || !Ready || !Manual || !hasPose) return;
            Cam.transform.SetPositionAndRotation(finalPos, finalRot);
        }

        private bool ComputeGoal(out float scale)
        {
            scale = 1f;
            switch (Mode)
            {
                case CamMode.Freecam:
                    if (PathPlaying)
                    {
                        int legs = PathLoop ? pathCount : pathCount - 1;
                        float seg = Mathf.Max(0.5f, PathSeconds);
                        float u = pathT / seg;
                        // A one-shot path eases out of the first shot and into the last.
                        if (!PathLoop)
                        {
                            float g = Mathf.Clamp01(pathT / (legs * seg));
                            u = g * g * (3f - 2f * g) * legs;
                        }
                        int leg = Mathf.Clamp(Mathf.FloorToInt(u), 0, legs - 1);
                        PathPose(leg, Mathf.Clamp01(u - leg), out goalPos, out goalRot);
                        return true;
                    }
                    goalPos = freePos;
                    goalRot = Quaternion.Euler(freeRot.x, freeRot.y, 0f);
                    return true;
                case CamMode.Orbit:
                {
                    var target = TargetPlayer;
                    Transform body;
                    if (target == null || target.Head == null)
                    {
                        var own = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
                        if (own == null) return false;
                        scale = Mathf.Max(0.05f, own.transform.localScale.y);
                        body = own.bodyTransform != null ? own.bodyTransform : own.transform;
                    }
                    else
                    {
                        scale = target.Scale;
                        body = target.Body != null ? target.Body : target.Head;
                    }
                    orbitAngle = (orbitAngle + OrbitSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.1f)) % 360f;
                    float rad = orbitAngle * Mathf.Deg2Rad;
                    // W / S (the follow nudge) pull the orbit in and out, Q / E raise and lower it.
                    var around = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * Mathf.Max(0.6f, OrbitRadius - FollowNudge.z);
                    goalPos = body.position + (around + Vector3.up * (OrbitHeight + FollowNudge.y)) * scale;
                    var look = body.position + Vector3.up * (HeadLift * scale) - goalPos;
                    goalRot = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : Vector3.forward, Vector3.up);
                    return true;
                }
                case CamMode.Follow:
                {
                    var target = TargetPlayer;
                    if (target == null || target.Head == null)
                    {
                        var own = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
                        if (own == null) return false;
                        BodyPose(own, out scale);
                        return true;
                    }
                    var head = target.Head;
                    scale = target.Scale;
                    if (FollowFirstPerson)
                    {
                        goalPos = head.TransformPoint(0f, 0.12f, 0f);
                        goalRot = head.rotation;
                    }
                    else if (TrackHead)
                    {
                        goalPos = head.position + (head.forward * (FollowNudge.z - 1.75f) + head.right * (0.25f + FollowNudge.x) + head.up * (0.1f + FollowNudge.y)) * scale;
                        goalRot = Quaternion.LookRotation(head.forward * 1.75f + head.up * 0.275f, Vector3.up);
                    }
                    else BodyPose(head, target.Body, scale);
                    return true;
                }
            }
            return false;
        }

        private void BodyPose(VRRig rig, out float scale)
        {
            scale = Mathf.Max(0.05f, rig.transform.localScale.y);
            var head = rig.headMesh != null ? rig.headMesh.transform : rig.transform;
            var body = rig.bodyTransform != null ? rig.bodyTransform : head.parent != null ? head.parent : rig.transform;
            BodyPose(head, body, scale);
        }

        private void BodyPose(Transform head, Transform body, float scale)
        {
            if (body == null) body = head;
            var heading = Vector3.ProjectOnPlane(body.forward, Vector3.up);
            if (heading.sqrMagnitude < 0.01f) heading = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (heading.sqrMagnitude >= 0.01f) bodyHeading = heading.normalized;
            var side = Vector3.Cross(Vector3.up, bodyHeading);
            goalPos = body.position + (bodyHeading * (FollowNudge.z - OrbitBack) + side * (OrbitSide + FollowNudge.x) + Vector3.up * (OrbitUp + FollowNudge.y)) * scale;
            var look = body.position + Vector3.up * (HeadLift * scale) - goalPos;
            goalRot = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : bodyHeading, Vector3.up);
        }

        public Camera RenderingCamera
        {
            get
            {
                if (Ready && Cam != null && Cam.isActiveAndEnabled) return Cam;
                var gt = GorillaTagger.Instance;
                if (gt != null && gt.mainCamera != null)
                {
                    var main = gt.mainCamera.GetComponent<Camera>();
                    if (main != null) return main;
                }
                return Camera.main;
            }
        }
    }

    /// <summary>
    /// The auto director: follows the runner a tagger is closest to, so the camera is on the chase.
    ///
    /// Who's who: while an Auto Ref round runs, its own list (the taggers, and the runners still in). Otherwise,
    /// players in lava are taggers and everyone else runs. Each runner scores by how close the nearest tagger is,
    /// plus how fast that tagger is closing in. A real chase (a tagger within a few meters) cuts in quickly; between
    /// chases it only moves on every "Switch every" seconds, and only for something clearly better. When the player
    /// it's on is tagged, it goes straight to the runner a tagger is closest to.
    /// </summary>
    internal static class Director
    {
        private const float ChaseRange = 12f, HotRange = 5f, MinHold = 1.5f;

        private static float lastSwitch = -100f;
        private static readonly System.Collections.Generic.Dictionary<int, float> lastGap = new System.Collections.Generic.Dictionary<int, float>();
        private static float lastGapTime;
        private static readonly System.Collections.Generic.HashSet<int> taggers = new System.Collections.Generic.HashSet<int>();
        private static readonly System.Collections.Generic.HashSet<int> runners = new System.Collections.Generic.HashSet<int>();

        /// <summary>
        /// You picked a player yourself: it counts like one of the director's own switches, so it keeps its usual
        /// timing from there (a chase still cuts in, and a tagged player is still left straight away).
        /// </summary>
        public static void Picked() => lastSwitch = Time.unscaledTime;

        private static Vector3 Where(CastPlayer p) => p.Body != null ? p.Body.position : p.Head.position;

        /// <summary>Who's tagging and who's running right now.</summary>
        private static void Roles(System.Collections.Generic.List<CastPlayer> players)
        {
            taggers.Clear();
            runners.Clear();
            var roles = Link.Call("Referee.Roles");
            var t = Link.At<System.Collections.Generic.HashSet<int>>(roles, 0);
            var r = Link.At<System.Collections.Generic.HashSet<int>>(roles, 1);
            if (t != null && r != null && !Roster.Replaying)
            {
                foreach (var p in players)
                {
                    if (t.Contains(p.Actor)) taggers.Add(p.Actor);
                    else if (r.Contains(p.Actor)) runners.Add(p.Actor);
                }
                return;
            }
            foreach (var p in players)
            {
                if (p.Tagged) taggers.Add(p.Actor);
                else runners.Add(p.Actor);
            }
        }

        /// <summary>The player to follow now: the current one, or a better chase.</summary>
        public static CastPlayer Pick(int currentActor, float calmSeconds)
        {
            var players = Roster.Players;
            if (players.Count == 0) return null;
            Roles(players);
            float now = Time.unscaledTime;
            float dt = now - lastGapTime;
            lastGapTime = now;

            CastPlayer best = null, current = null, closest = null;
            float bestScore = 0f, currentScore = -1f, bestGap = float.MaxValue, currentGap = float.MaxValue, closestGap = float.MaxValue;
            foreach (var p in players)
            {
                if (p.Head == null) continue;
                if (p.Actor == currentActor) current = p;
                // You (the caster) are never one of the director's picks.
                if (p.IsLocal || !runners.Contains(p.Actor)) continue;
                var pos = Where(p);
                float gap = float.MaxValue;
                foreach (var o in players)
                {
                    if (o.Head == null || !taggers.Contains(o.Actor)) continue;
                    gap = Mathf.Min(gap, Vector3.Distance(pos, Where(o)));
                }
                // How fast the nearest tagger is closing in (meters a second), from the last look.
                float closing = 0f;
                if (lastGap.TryGetValue(p.Actor, out float before) && dt > 0.05f && dt < 1f && gap < float.MaxValue)
                    closing = Mathf.Clamp((before - gap) / dt, 0f, 8f);
                lastGap[p.Actor] = gap;
                // The runner a tagger is nearest to, however far: where the camera goes when its player is tagged.
                if (closest == null || gap < closestGap)
                {
                    closest = p;
                    closestGap = gap;
                }

                float score = 0f;
                if (gap < ChaseRange) score = (ChaseRange - gap) / ChaseRange * 10f + closing * 0.6f;
                if (p.Actor == currentActor)
                {
                    currentScore = score;
                    currentGap = gap;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                    bestGap = gap;
                }
            }

            // The current player isn't a runner still in (just tagged, gone, or a tagger): straight away to the runner
            // a tagger is closest to, without waiting and however far the chase is.
            bool currentDone = current == null || !runners.Contains(current.Actor);
            if (currentDone)
            {
                if (closest == null || closest.Actor == currentActor) return current;
                lastSwitch = now;
                return closest;
            }

            if (best == null || best.Actor == currentActor) return current;
            float held = now - lastSwitch;
            bool hot = bestGap < HotRange;
            bool currentHot = currentGap < HotRange;

            bool go;
            if (hot && !currentHot) go = held >= MinHold;
            else if (hot) go = held >= MinHold && bestScore > currentScore + 2.5f;
            else go = held >= Mathf.Max(2f, calmSeconds) && bestScore > currentScore + 2f;
            if (!go) return current;
            lastSwitch = now;
            return best;
        }
    }
}
