using UnityEngine;

namespace BurnWindow
{
    internal static class RetroConsole
    {
        internal static readonly Color Amber = new(1f, .753f, .282f);
        internal static readonly Color Ivory = new(.96f, .88f, .72f);
        internal static readonly Color Muted = new(.74f, .59f, .40f);
        internal static readonly Color ScreenInk = new(.073f, .049f, .031f, .96f);
        private static readonly Color Bezel = new(.25f, .17f, .105f);
        private static readonly Color ButtonInk = new(.15f, .105f, .064f);
        private static readonly Color Selected = new(.40f, .252f, .087f);

        private static Font bodyFont;
        private static Font titleFont;
        private static GUIStyle textStyle;
        private static readonly GUIContent textContent = new();
        private static Texture2D scanlines;
        private static GUIStyle instrumentBezel;
        private static GUIStyle instrumentGlass;
        private static GUIStyle knob;

        private static Font BodyFont => bodyFont != null ? bodyFont : bodyFont = Resources.Load<Font>("Fonts/DS-DIGIB");
        private static Font TitleFont => titleFont != null ? titleFont : titleFont = Resources.Load<Font>("Fonts/Xirod");

        internal static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        internal static void Panel(Rect rect, bool strong = false)
        {
            Fill(rect, Bezel);
            const float edge = 2f;
            var inner = new Rect(rect.x + edge, rect.y + edge, rect.width - edge * 2f, rect.height - edge * 2f);
            Fill(inner, ScreenInk);
            Fill(new Rect(rect.x + 8f, rect.y, Mathf.Min(rect.width - 16f, strong ? rect.width * .42f : 28f), edge),
                strong ? Amber : new Color(.60f, .385f, .17f));

        }

        internal static void Instrument(Rect rect)
        {
            if (!GUIEventIsRepaint())
                return;

            instrumentBezel ??= RoundedSurface(new Color(.32f, .30f, .27f), new Color(.13f, .125f, .115f), 12f);
            instrumentGlass ??= RoundedSurface(new Color(.097f, .061f, .031f, .98f), new Color(.046f, .030f, .018f, .98f), 9f);
            instrumentBezel.Draw(rect, GUIContent.none, false, false, false, false);
            var glass = new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, rect.height - 10f);
            instrumentGlass.Draw(glass, GUIContent.none, false, false, false, false);

        }

        private static GUIStyle RoundedSurface(Color top, Color bottom, float radius)
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 corner = new(Mathf.Max(0f, radius - Mathf.Min(x, size - 1 - x)),
                    Mathf.Max(0f, radius - Mathf.Min(y, size - 1 - y)));
                Color color = Color.Lerp(bottom, top, y / (size - 1f));
                color.a *= Mathf.Clamp01(radius - corner.magnitude + .4f);
                pixels[y * size + x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return new GUIStyle(GUIStyle.none)
            {
                border = new RectOffset(13, 13, 13, 13),
                normal = { background = texture }
            };
        }

        internal static void InstrumentScanlines(Rect rect) =>
            DrawScanlines(new Rect(rect.x + 11f, rect.y + 10f, rect.width - 22f, rect.height - 20f));

        internal static void DrawScanlines(Rect rect)
        {
            if (DevPanel.Settings.ReducedEffects || !GUIEventIsRepaint() || rect.width <= 0f || rect.height <= 0f)
                return;

            if (scanlines == null)
            {
                scanlines = new Texture2D(1, 4, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Point
                };
                scanlines.SetPixels(new[] { new Color(0f, 0f, 0f, .18f), new Color(0f, 0f, 0f, .025f),
                    Color.clear, Color.clear });
                scanlines.Apply();
            }

            // Keep the scanline pitch in pixels when a panel or window changes scale.
            Vector3 top = GUI.matrix.MultiplyPoint3x4(new Vector3(rect.x, rect.y));
            Vector3 bottom = GUI.matrix.MultiplyPoint3x4(new Vector3(rect.x, rect.yMax));
            float repeats = (bottom.y - top.y) / 4f;
            float phase = Mathf.Repeat(top.y, 4f) / 4f;
            GUI.DrawTextureWithTexCoords(rect, scanlines, new Rect(0f, -phase - repeats, 1f, repeats));
        }

        private static bool GUIEventIsRepaint() => Event.current?.type == EventType.Repaint;

        internal static bool Button(Rect rect, string label, bool selected = false)
        {
            bool active = GUI.enabled;
            Fill(rect, selected && active ? Amber : Bezel);
            Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2), selected ? Selected : ButtonInk);
            if (selected && active)
                Fill(new Rect(rect.x + 2, rect.y + 2, 3f, rect.height - 4f), Amber);

            bool hovered = active && rect.Contains(Event.current.mousePosition);
            Color color = !active ? new Color(.67f, .54f, .37f) : selected || hovered ? Ivory : Amber;
            DrawText(new Rect(rect.x + 8f, rect.y + 2f, rect.width - 16f, rect.height - 4f), label, 18, color,
                TextAnchor.MiddleCenter);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        internal static void DrawText(Rect rect, string message, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool title = false, Color? outline = null, bool scanlined = false)
        {
            if (!GUIEventIsRepaint() || string.IsNullOrEmpty(message) || rect.width < 2f || rect.height < 2f)
                return;

            textStyle ??= new GUIStyle(GUIStyle.none) { clipping = TextClipping.Clip };
            textStyle.font = title ? TitleFont : BodyFont;
            textStyle.alignment = anchor;
            textContent.text = title ? message : BodyCharacters(message);
            // The digital face has a smaller visible cap height at the same point size.
            int requestedSize = title ? size : Mathf.CeilToInt(size * 1.25f);
            textStyle.fontSize = FitSize(rect, requestedSize);
            if (outline.HasValue)
            {
                textStyle.normal.textColor = outline.Value;
                GUI.Label(new Rect(rect.x - 1, rect.y, rect.width, rect.height), textContent, textStyle);
                GUI.Label(new Rect(rect.x + 1, rect.y, rect.width, rect.height), textContent, textStyle);
                GUI.Label(new Rect(rect.x, rect.y - 1, rect.width, rect.height), textContent, textStyle);
                GUI.Label(new Rect(rect.x, rect.y + 1, rect.width, rect.height), textContent, textStyle);
            }
            textStyle.normal.textColor = color;
            GUI.Label(rect, textContent, textStyle);

            if (scanlined && !DevPanel.Settings.ReducedEffects)
            {
                Vector2 sizeOnHud = Vector2.Min(textStyle.CalcSize(textContent), rect.size);
                float x = anchor switch
                {
                    TextAnchor.MiddleRight => rect.xMax - sizeOnHud.x,
                    TextAnchor.MiddleCenter => rect.center.x - sizeOnHud.x * .5f,
                    _ => rect.x
                };
                DrawScanlines(new Rect(x, rect.center.y - sizeOnHud.y * .5f, sizeOnHud.x, sizeOnHud.y));
            }
        }

        private static string BodyCharacters(string message) => message
            .Replace("Δv", "DELTA-V").Replace("×", "x").Replace("›", ">")
            .Replace("△", "!").Replace("↑", "Up").Replace("↓", "Down");

        private static int FitSize(Rect rect, int requestedSize)
        {
            textStyle.fontSize = requestedSize;
            if (Fits(rect))
                return requestedSize;

            int low = 1;
            int high = requestedSize - 1;
            while (low < high)
            {
                int size = (low + high + 1) / 2;
                textStyle.fontSize = size;
                if (Fits(rect))
                    low = size;
                else
                    high = size - 1;
            }
            return low;
        }

        private static bool Fits(Rect rect)
        {
            Vector2 measured = textStyle.CalcSize(textContent);
            return measured.x <= rect.width - 2f && measured.y <= rect.height - 1f;
        }

        internal static float Slider(Rect rect, float value, float min, float max)
        {
            if (knob == null)
            {
                var pixel = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                pixel.SetPixel(0, 0, Amber);
                pixel.Apply();
                knob = new GUIStyle(GUIStyle.none) { fixedWidth = 10, fixedHeight = 15 };
                knob.normal.background = pixel;
                knob.hover.background = pixel;
                knob.active.background = pixel;
            }

            var rail = new Rect(rect.x, rect.center.y - 2, rect.width, 4);
            Fill(rail, Bezel);
            rail.width *= Mathf.InverseLerp(min, max, value);
            Fill(rail, new Color(.67f, .43f, .17f));
            return GUI.HorizontalSlider(rect, value, min, max, GUIStyle.none, knob);
        }
    }
}
