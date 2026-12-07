using System.Collections.Generic;
using UnityEngine;

namespace Devicular
{
    /// <summary>
    /// Little pop-ups at the top of the screen when you press a hotkey ("Shaders: Cinematic", "Shot 2 saved"), so
    /// you always know what a key just did. They're drawn with the menu, so Streamproof keeps them off the stream.
    /// </summary>
    internal static class Toasts
    {
        private sealed class Toast
        {
            public string Title, Text;
            public Color Color;
            public float Born;
        }

        public static bool Enabled = true;
        private const float Life = 2.4f, In = 0.18f, Out = 0.35f;
        private static readonly List<Toast> items = new List<Toast>();
        private static GUIStyle title, text;
        private static GUIStyle pill;
        private static int built = -1;

        public static void Show(string head, string body, Color color)
        {
            if (!Enabled) return;
            // The same toast again just refreshes it, instead of stacking copies.
            for (int i = items.Count - 1; i >= 0; i--)
                if (items[i].Title == head)
                    items.RemoveAt(i);
            items.Add(new Toast { Title = head ?? "", Text = body ?? "", Color = color, Born = Time.unscaledTime });
            if (items.Count > 4) items.RemoveAt(0);
        }

        private static void Init()
        {
            if (built == Dev.Version && title != null) return;
            built = Dev.Version;
            title = new GUIStyle(Dev.Skin.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, richText = false, wordWrap = false };
            Dev.Strong(title);
            text = new GUIStyle(Dev.Skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft, richText = false, wordWrap = false };
            Dev.Strong(text);
            text.normal.textColor = Color.white;
            pill = new GUIStyle(GUIStyle.none) { border = new RectOffset(14, 14, 14, 14) };
            pill.normal.background = Dev.RoundTex(14, new Color(0.06f, 0.07f, 0.09f, 0.88f), new Color(1f, 1f, 1f, 0.08f));
        }

        public static void Draw()
        {
            if (items.Count == 0 || Event.current.type != EventType.Repaint) return;
            Init();
            float now = Time.unscaledTime;
            float y = 70f;
            var old = GUI.color;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var t = items[i];
                float age = now - t.Born;
                if (age > Life)
                {
                    items.RemoveAt(i);
                    continue;
                }
                float a = Mathf.Clamp01(age / In) * Mathf.Clamp01((Life - age) / Out);
                float slide = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / In))) * -10f;
                var tc = new GUIContent(t.Title.ToUpperInvariant());
                var bc = new GUIContent(t.Text);
                float w = title.CalcSize(tc).x + text.CalcSize(bc).x + 54f;
                var r = new Rect((Screen.width - w) / 2f, y + slide, w, 32f);
                GUI.color = new Color(1f, 1f, 1f, a * old.a);
                pill.Draw(r, false, false, false, false);
                Dev.Dot(new Rect(r.x + 13f, r.y + 12f, 8f, 8f), new Color(t.Color.r, t.Color.g, t.Color.b, 1f));
                title.normal.textColor = new Color(t.Color.r, t.Color.g, t.Color.b, 1f);
                float tw = title.CalcSize(tc).x;
                GUI.Label(new Rect(r.x + 28f, r.y, tw, r.height), tc, title);
                GUI.Label(new Rect(r.x + 36f + tw, r.y, r.width - tw - 40f, r.height), bc, text);
                y += 38f;
            }
            GUI.color = old;
        }
    }
}
