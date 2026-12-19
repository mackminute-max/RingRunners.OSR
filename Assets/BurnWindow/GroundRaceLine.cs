using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BurnWindow
{
    // The racing line around a course: the smoothest path that fits on the road, found by straightening the
    // centre line out to the edges (outside on the way in, the apex, and out wide again). Corners are taken on
    // the widest radius the road allows, which is what a good driver does. Built once per course and margin.
    internal sealed class GroundRaceLine
    {
        internal const float Step = 4f;

        private static readonly ConditionalWeakTable<GroundCourse, Dictionary<int, GroundRaceLine>> Cache = new();

        private readonly GroundCourse course;
        private readonly int count;
        private readonly bool closed;
        private readonly float[] offsets;
        private readonly float[] curvature;
        private readonly float[] bank;

        internal float Limit { get; }

        // margin: how far the line stays from the road edge (the vehicle's half width plus room).
        internal static GroundRaceLine For(GroundCourse course, float margin)
        {
            Dictionary<int, GroundRaceLine> lines = Cache.GetOrCreateValue(course);
            int key = Mathf.RoundToInt(margin * 10f);
            if (!lines.TryGetValue(key, out GroundRaceLine line))
                lines[key] = line = new GroundRaceLine(course, margin);
            return line;
        }

        private GroundRaceLine(GroundCourse course, float margin)
        {
            this.course = course;
            closed = course.Closed;
            count = Mathf.Max(8, Mathf.RoundToInt(course.Length / Step));
            float step = course.Length / count;
            // Loose ground is grippiest and smoothest on the driven line in the middle, and the jumps are built there.
            Limit = Mathf.Max(0f, course.IsOffroad ? Mathf.Min(2.5f, course.RoadHalf - margin) : course.RoadHalf - margin);
            int points = closed ? count : count + 1;
            var centres = new Vector2[points];
            var rights = new Vector2[points];
            bank = new float[points];
            for (int i = 0; i < points; i++)
            {
                GroundCourse.Frame frame = course.Sample(i * step);
                centres[i] = new Vector2(frame.Center.x, frame.Center.z);
                Vector3 right = Vector3.ProjectOnPlane(frame.Right, Vector3.up);
                rights[i] = new Vector2(right.x, right.z).normalized;
                // How far the road's up leans to the right (positive banks a right-hander).
                bank[i] = Vector3.Dot(frame.Up, right.normalized);
            }

            offsets = new float[points];
            var at = new Vector2[points];
            // Straighten at coarse scales first, then finer ones, so long sweepers and short kinks both settle.
            int[] scales = { 48, 24, 12, 6, 3, 1 };
            foreach (int k in scales)
            {
                if (k * 2 >= points)
                    continue;
                for (int pass = 0; pass < 80; pass++)
                {
                    for (int i = 0; i < points; i++)
                        at[i] = centres[i] + rights[i] * offsets[i];
                    for (int i = 0; i < points; i++)
                    {
                        if (!closed && (i < k || i > points - 1 - k))
                            continue;
                        Vector2 mid = (at[Index(i - k, points)] + at[Index(i + k, points)]) * .5f;
                        float wanted = offsets[i] + Vector2.Dot(mid - at[i], rights[i]);
                        offsets[i] = Mathf.Clamp(Mathf.Lerp(offsets[i], wanted, .6f), -Limit, Limit);
                        at[i] = centres[i] + rights[i] * offsets[i];
                    }
                }
            }
            // An open course starts and ends on the centre line, at its start and finish gates.
            if (!closed)
                for (int i = 0; i < points; i++)
                {
                    float ends = Mathf.Min(i, points - 1 - i) * step;
                    offsets[i] *= Mathf.InverseLerp(20f, 80f, ends);
                }

            for (int i = 0; i < points; i++)
                at[i] = centres[i] + rights[i] * offsets[i];
            var raw = new float[points];
            for (int i = 0; i < points; i++)
            {
                Vector2 a = at[Index(i - 2, points)], b = at[i], c = at[Index(i + 2, points)];
                if (!closed && (i < 2 || i > points - 3))
                    continue;
                Vector2 ab = b - a, bc = c - b, ac = c - a;
                float cross = ab.x * bc.y - ab.y * bc.x;
                float denominator = ab.magnitude * bc.magnitude * ac.magnitude;
                // Unity's x-z plane: a clockwise turn seen from above is a right-hander, positive here.
                raw[i] = denominator > 1e-4f ? -2f * cross / denominator : 0f;
            }
            // Plan each point with the tightest bend close to it.
            curvature = new float[points];
            for (int i = 0; i < points; i++)
            {
                float tightest = raw[i];
                for (int j = -2; j <= 2; j++)
                {
                    float other = raw[Index(i + j, points)];
                    if (Mathf.Abs(other) > Mathf.Abs(tightest))
                        tightest = other;
                }
                curvature[i] = tightest;
            }
        }

        private int Index(int i, int points) => closed ? (i % points + points) % points : Mathf.Clamp(i, 0, points - 1);

        internal int Count => offsets.Length;
        internal float Spacing => course.Length / count;
        internal float CurvatureAt(int i) => curvature[i];
        internal float BankAt(int i) => bank[i];
        internal bool Closed => closed;

        private float Sample(float[] values, float station)
        {
            float step = Spacing;
            station = closed ? Mathf.Repeat(station, course.Length) : Mathf.Clamp(station, 0f, course.Length);
            float f = station / step;
            int i = Mathf.FloorToInt(f);
            return Mathf.Lerp(values[Index(i, values.Length)], values[Index(i + 1, values.Length)], f - i);
        }

        // Where across the road the line runs (metres right of the centre).
        internal float Offset(float station) => Sample(offsets, station);
        internal float Curvature(float station) => Sample(curvature, station);
    }
}
