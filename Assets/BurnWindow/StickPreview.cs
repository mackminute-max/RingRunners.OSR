using UnityEngine;
using UnityEngine.InputSystem;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    internal static class StickPreview
    {
        private static readonly Color Background = new(.10f, .13f, .16f);
        private static readonly Color PlotBackground = new(.064f, .079f, .10f);
        private static readonly Color Grid = new(.24f, .31f, .36f);
        private static readonly Color Text = new(.86f, .91f, .91f);
        private static readonly Color Muted = new(.65f, .72f, .75f);
        private static readonly Color RawColor = new(1f, .69f, .37f);
        private static readonly Color TunedColor = new(.45f, .96f, .83f);
        private static Texture2D ring;

        internal static void Draw(Rect rect, Gamepad pad, bool orbital)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            if (ring == null)
                ring = CreateRing();

            (StickReading left, StickReading right) = TrialInput.ReadFlightSticks(pad, orbital);
            StickTuning profile = orbital ? DevPanel.Settings.redMeridian : DevPanel.Settings.blackshore;

            Paint(rect, Background);
            float x = rect.x;
            float y = rect.y;
            Title(new Rect(x + 17f, y + 10f, rect.width - 34f, 26f), "LIVE STICK PREVIEW", 17, Text);
            DrawRing(new Vector2(x + 22f, y + 51f), 12f, RawColor);
            Label(new Rect(x + 34f, y + 40f, 114f, 22f), "Raw input", 14, RawColor);
            Paint(new Rect(x + 149f, y + 47f, 8f, 8f), TunedColor);
            Label(new Rect(x + 165f, y + 40f, 174f, 22f), "Flight input", 14, TunedColor);

            DrawStick(x + 18f, y + 73f, "Left stick", orbital ? "Strafe / Vertical" : "Bank / Pitch",
                left, profile.Deadzone(rightStick: false));
            DrawStick(x + 212f, y + 73f, "Right stick", orbital ? "Yaw / Pitch" : "Yaw / Climb",
                right, profile.Deadzone(rightStick: true));

            string note = pad == null ? "Connect a controller to see live input." :
                "The circle shows the deadzone around center.";
            Label(new Rect(x + 17f, rect.yMax - 38f, rect.width - 34f, 24f), note, 14, Muted);
        }

        private static void DrawStick(float x, float y, string title, string axes, StickReading reading, float deadzone)
        {
            Title(new Rect(x, y, 169f, 24f), title, 17, Text);
            Label(new Rect(x, y + 24f, 169f, 22f), axes, 14, Muted);

            Rect plot = new(x, y + 55f, 169f, 169f);
            Paint(plot, Grid);
            Paint(new Rect(plot.x + 1f, plot.y + 1f, plot.width - 2f, plot.height - 2f), PlotBackground);
            Vector2 center = plot.center;
            float radius = plot.width * .5f - 10f;
            Paint(new Rect(center.x - radius, center.y, radius * 2f, 1f), Grid);
            Paint(new Rect(center.x, center.y - radius, 1f, radius * 2f), Grid);
            if (deadzone > 0f)
                DrawRing(center, deadzone * radius * 2f, Grid);

            Vector2 raw = Point(center, radius, reading.Raw);
            Vector2 tuned = Point(center, radius, reading.Tuned);
            DrawRing(raw, 15f, RawColor);
            Paint(new Rect(tuned.x - 4f, tuned.y - 4f, 8f, 8f), TunedColor);

            Label(new Rect(x, y + 235f, 176f, 21f), Format("Raw", reading.Raw), 13, RawColor);
            Label(new Rect(x, y + 257f, 176f, 21f), Format("Flight", reading.Tuned), 13, TunedColor);
        }

        private static Vector2 Point(Vector2 center, float radius, Vector2 input) =>
            center + radius * new Vector2(Mathf.Clamp(input.x, -1f, 1f), -Mathf.Clamp(input.y, -1f, 1f));

        private static string Format(string label, Vector2 value) =>
            $"{label}  X {value.x:+0.00;-0.00;0.00}   Y {value.y:+0.00;-0.00;0.00}";

        private static void DrawRing(Vector2 center, float size, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - size * .5f, center.y - size * .5f, size, size), ring);
            GUI.color = previous;
        }

        private static Texture2D CreateRing()
        {
            const int size = 64;
            const float radius = 30f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Stick Preview Ring",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            Vector2 center = new(size * .5f - .5f, size * .5f - .5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    float coverage = Mathf.Clamp01(3.5f - Mathf.Abs(distance - radius));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(coverage * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void Paint(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
