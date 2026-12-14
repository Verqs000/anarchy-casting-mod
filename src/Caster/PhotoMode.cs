using System;
using System.IO;
using BepInEx;
using UnityEngine;

namespace DevicularCaster
{
    /// <summary>
    /// Photo mode: F12 saves a picture of the stream (with your overlays, without the menu) to
    /// BepInEx\Devicular\Screenshots, optionally after a countdown and at up to 4x the screen's resolution.
    /// </summary>
    internal static class PhotoMode
    {
        public static bool On = true;
        /// <summary>Seconds of countdown before the picture (0: right away).</summary>
        public static int Countdown;
        /// <summary>1-4: the picture is this many times the screen's size.</summary>
        public static int Scale = 1;
        public static bool HideOverlays;

        public static string Folder => Path.Combine(Paths.BepInExRootPath, "Devicular", "Screenshots");
        public static string Last = "";

        private static float shootAt = -1f;
        private static int restoreFrame = -1;
        private static bool menuWas, overlaysWas;

        public static bool Busy => shootAt > 0f || restoreFrame > 0;

        /// <summary>Starts a picture (the countdown first, if one is set).</summary>
        public static void Take()
        {
            if (Busy) return;
            shootAt = Time.unscaledTime + Mathf.Max(0, Countdown);
        }

        /// <summary>Called every frame with ways to hide and show the menu and the overlays.</summary>
        public static void Tick(Func<bool> menuShown, Action<bool> showMenu, Func<bool> overlaysHidden, Action<bool> hideOverlays)
        {
            if (restoreFrame > 0 && Time.frameCount >= restoreFrame)
            {
                restoreFrame = -1;
                showMenu(menuWas);
                if (HideOverlays) hideOverlays(overlaysWas);
                Toasts.Show("Photo", "Saved " + Path.GetFileName(Last), Dev.Good);
            }
            if (shootAt <= 0f || Time.unscaledTime < shootAt) return;
            shootAt = -1f;
            try
            {
                Directory.CreateDirectory(Folder);
                Last = Path.Combine(Folder, "Anarchy " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".png");
                menuWas = menuShown();
                overlaysWas = overlaysHidden();
                showMenu(false);
                if (HideOverlays) hideOverlays(true);
                // The capture happens at the end of this frame, after the menu has stopped drawing.
                ScreenCapture.CaptureScreenshot(Last, Mathf.Clamp(Scale, 1, 4));
                restoreFrame = Time.frameCount + 2;
            }
            catch (Exception e)
            {
                Toasts.Show("Photo", "Couldn't save: " + e.Message, Dev.Bad);
            }
        }

        /// <summary>The big countdown number in the middle of the screen.</summary>
        public static void Draw()
        {
            if (shootAt <= 0f || Event.current.type != EventType.Repaint) return;
            float left = shootAt - Time.unscaledTime;
            if (left <= 0.05f) return;
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * 0.12f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), Mathf.CeilToInt(left).ToString(), style);
        }
    }
}
