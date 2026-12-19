using UnityEngine;

namespace BurnWindow
{
    // A top-down outline of a course, drawn once from its centre line, so every track (new ones too) gets a map
    // without hand-made art. Car dots are placed through the same fit.
    internal sealed class TrackMiniMap
    {
        private const int Resolution = 384;
        private const float Inset = .09f;
        private static Texture2D dot;
        private readonly Vector2 middle;
        private readonly float scale;
        internal Texture2D Texture { get; }

        internal TrackMiniMap(GroundCourse course, Color line, Color outline, Color start)
        {
            int count = Mathf.Clamp(Mathf.CeilToInt(course.Length / 6f), 64, 2048);
            var points = new Vector2[count + 1];
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int i = 0; i <= count; i++)
            {
                Vector3 p = course.Sample(course.Length * i / count).Center;
                points[i] = new Vector2(p.x, p.z);
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }
            middle = (min + max) * .5f;
            float extent = Mathf.Max(max.x - min.x, max.y - min.y, 1f);
            scale = (1f - 2f * Inset) / extent;

            // Distance field to the polyline, in texture pixels, then shaded as a dark rim around a bright road.
            var distance = new float[Resolution * Resolution];
            for (int i = 0; i < distance.Length; i++)
                distance[i] = float.PositiveInfinity;
            const float reach = 7f;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = ToTexture(points[i]), b = ToTexture(points[i + 1]);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - reach));
                int x1 = Mathf.Min(Resolution - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + reach));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - reach));
                int y1 = Mathf.Min(Resolution - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + reach));
                Vector2 ab = b - a;
                float length = Mathf.Max(ab.sqrMagnitude, 1e-6f);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / length);
                    float d = (p - (a + ab * t)).magnitude;
                    int k = y * Resolution + x;
                    if (d < distance[k])
                        distance[k] = d;
                }
            }

            var pixels = new Color32[distance.Length];
            Color clear = new(outline.r, outline.g, outline.b, 0f);
            for (int i = 0; i < pixels.Length; i++)
            {
                float d = distance[i];
                Color rim = Color.Lerp(outline, clear, Mathf.Clamp01(d - 5.5f));
                pixels[i] = Color.Lerp(line, rim, Mathf.Clamp01(d - 2.6f));
            }
            Texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false)
            {
                name = "Track mini-map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            Texture.SetPixels32(pixels);

            // Start/finish bar across the road (and a finish bar on point-to-point courses).
            Bar(course, 0f, start);
            if (!course.Closed)
                Bar(course, course.Length, start);
            Texture.Apply(false, true);
        }

        private void Bar(GroundCourse course, float station, Color color)
        {
            GroundCourse.Frame frame = course.Sample(station);
            Vector2 centre = ToTexture(new Vector2(frame.Center.x, frame.Center.z));
            Vector2 across = new Vector2(frame.Right.x, frame.Right.z).normalized;
            for (float s = -7f; s <= 7f; s += .5f)
            for (float w = -1.4f; w <= 1.4f; w += .5f)
            {
                Vector2 p = centre + across * s + new Vector2(-across.y, across.x) * w;
                int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
                if (x >= 0 && y >= 0 && x < Resolution && y < Resolution)
                    Texture.SetPixel(x, y, color);
            }
        }

        // Texture rows run bottom-up, which puts world +Z at the top of the map.
        private Vector2 ToTexture(Vector2 world) => (Normalized(world)) * Resolution;

        private Vector2 Normalized(Vector2 world) => (world - middle) * scale + new Vector2(.5f, .5f);

        // Where a world position falls on the map rect (GUI y runs downward).
        internal Vector2 OnMap(Rect rect, Vector3 world)
        {
            Vector2 n = Normalized(new Vector2(world.x, world.z));
            return new Vector2(rect.x + n.x * rect.width, rect.y + (1f - n.y) * rect.height);
        }

        internal void Dot(Rect rect, Vector3 world, float size, Color rim, Color fill)
        {
            dot ??= CreateDot();
            Vector2 p = OnMap(rect, world);
            Color previous = GUI.color;
            GUI.color = rim;
            GUI.DrawTexture(new Rect(p.x - size * .5f - 1.5f, p.y - size * .5f - 1.5f, size + 3f, size + 3f), dot);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(p.x - size * .5f, p.y - size * .5f, size, size), dot);
            GUI.color = previous;
        }

        private static Texture2D CreateDot()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Mini-map dot" };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size * .5f - d)));
            }
            texture.Apply(false, true);
            return texture;
        }

        internal void Destroy()
        {
            if (Texture != null)
                Object.Destroy(Texture);
        }
    }
}
