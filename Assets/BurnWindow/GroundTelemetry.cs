using System;
using UnityEngine;
using static BurnWindow.RetroConsole;

namespace BurnWindow
{
    internal sealed class GroundTelemetry
    {
        private const float StandardGravity = 9.80665f;
        private const float SampleInterval = .1f;
        private static readonly string[] TireNames = { "FL", "FR", "RL", "RR" };

        private readonly (float Angle, float Ratio, float Load)[] tires = new (float, float, float)[4];
        private readonly float[] speedTrace = new float[51];
        private Vector3 previousVelocity;
        private Vector2 accelerationG;
        private float sampleClock, speedKph;
        private int nextSample, sampleCount;
        internal float LongitudinalG => accelerationG.y;

        internal void Reset(Vector3 velocity)
        {
            previousVelocity = velocity;
            speedKph = velocity.magnitude * 3.6f;
            accelerationG = Vector2.zero;
            sampleClock = 0f;
            nextSample = sampleCount = 0;
            Array.Clear(tires, 0, tires.Length);
        }

        internal void Sample(Rigidbody body, float dt)
        {
            Vector3 velocity = body.linearVelocity;
            Vector3 localAcceleration = Quaternion.Inverse(body.rotation) * ((velocity - previousVelocity) / dt);
            var measuredG = new Vector2(localAcceleration.x, localAcceleration.z) / StandardGravity;
            accelerationG = Vector2.Lerp(accelerationG, measuredG, 1f - Mathf.Exp(-dt * 12f));
            previousVelocity = velocity;
            speedKph = velocity.magnitude * 3.6f;

            sampleClock += dt;
            if (sampleClock < SampleInterval)
                return;

            sampleClock -= SampleInterval;
            speedTrace[nextSample] = speedKph;
            nextSample = (nextSample + 1) % speedTrace.Length;
            sampleCount = Mathf.Min(sampleCount + 1, speedTrace.Length);
        }

        internal void SetTire(int wheel, float angle, float ratio, float load) => tires[wheel] = (angle, ratio, load);

        internal void Draw(float width)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            Rect panel = new(width - 344f, 92f, 324f, 236f);
            Panel(panel, strong: true);
            float x = panel.x + 12f;
            float y = panel.y + 9f;
            DrawText(new Rect(x, y, 168f, 22f), "GROUND TELEMETRY", 13, Amber, title: true);
            DrawText(new Rect(x + 178f, y, 120f, 22f), $"{speedKph:F0} km/h", 17, Ivory, TextAnchor.MiddleRight);
            DrawText(new Rect(x + 28f, y + 25f, 81f, 17f), "SLIP DEG", 13, Muted);
            DrawText(new Rect(x + 119f, y + 25f, 81f, 17f), "SLIP RATIO", 13, Muted);
            DrawText(new Rect(x + 210f, y + 25f, 81f, 17f), "LOAD kN", 13, Muted);

            for (int i = 0; i < tires.Length; i++)
            {
                float row = y + 44f + i * 23f;
                var tire = tires[i];
                DrawText(new Rect(x, row, 25f, 18f), TireNames[i], 13, Ivory);
                DrawBar(x + 28f, row, tire.Angle, 25f, $"{tire.Angle:+0.0;-0.0;0.0}");
                DrawBar(x + 119f, row, tire.Ratio, 1f, $"{tire.Ratio:+0%;-0%;0%}");
                DrawBar(x + 210f, row, tire.Load, 7500f, $"{tire.Load / 1000f:F1}");
            }

            DrawGMeter(x, y + 140f);
            DrawTrace(new Rect(x + 102f, y + 160f, 195f, 56f));
            DrawScanlines(panel);
        }

        private static void DrawBar(float x, float y, float value, float limit, string label)
        {
            DrawText(new Rect(x, y, 81f, 14f), label, 12, Ivory);
            Fill(new Rect(x, y + 15f, 81f, 3f), new Color(.26f, .17f, .08f));
            Fill(new Rect(x, y + 15f, 81f * Mathf.Clamp01(Mathf.Abs(value) / limit), 3f), Amber);
        }

        private void DrawGMeter(float x, float y)
        {
            const float size = 55f;
            Rect box = new(x + 12f, y + 22f, size, size);
            Fill(box, new Color(.13f, .085f, .045f));
            Fill(new Rect(box.center.x, box.y, 1f, size), Muted);
            Fill(new Rect(box.x, box.center.y, size, 1f), Muted);
            Vector2 dot = box.center + Vector2.ClampMagnitude(new Vector2(accelerationG.x, -accelerationG.y) / 1.5f, 1f)
                * (size * .5f - 3f);
            Fill(new Rect(dot.x - 2f, dot.y - 2f, 5f, 5f), Amber);
            DrawText(new Rect(x, y, 98f, 18f), $"{accelerationG.x:+0.0;-0.0;0.0} LAT  {accelerationG.y:+0.0;-0.0;0.0} LONG g", 12, Ivory);
        }

        private void DrawTrace(Rect rect)
        {
            float ceiling = 40f;
            for (int i = 0; i < sampleCount; i++)
                ceiling = Mathf.Max(ceiling, speedTrace[i]);
            ceiling = Mathf.Ceil(ceiling / 20f) * 20f;
            DrawText(new Rect(rect.x, rect.y - 20f, rect.width, 18f), $"5 SEC   /   0-{ceiling:F0} km/h", 13, Muted);
            Fill(rect, new Color(.13f, .085f, .045f));
            int oldest = (nextSample - sampleCount + speedTrace.Length) % speedTrace.Length;
            float dx = (rect.width - 2f) / (speedTrace.Length - 1);
            for (int i = 0; i < sampleCount; i++)
            {
                float fraction = speedTrace[(oldest + i) % speedTrace.Length] / ceiling;
                float barHeight = Mathf.Max(1f, fraction * rect.height);
                float x = rect.x + (speedTrace.Length - sampleCount + i) * dx;
                Fill(new Rect(x, rect.yMax - barHeight, 2f, barHeight), Amber);
            }
        }
    }
}
