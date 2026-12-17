using UnityEngine;

namespace BurnWindow
{
    internal sealed class SwitchyardTrack
    {
        internal const int Service = 0;
        internal const int Bypass = 1;
        internal const float DecisionStart = 329f;
        internal const float Commit = 422f;
        internal const float Merge = 1180f;
        internal const float Finish = 1520f;
        internal const int Step = 5;
        internal const int FirstStation = -60;
        internal const int LastStation = 1620;
        internal static readonly float[] Gates = { 0, 253, 521, 704, 908, 1058, 1220, Finish };

        private readonly Vector3[][] samples =
        {
            new Vector3[(LastStation - FirstStation) / Step + 1],
            new Vector3[(LastStation - FirstStation) / Step + 1]
        };

        private static readonly float[] Keys = { -60, 0, 160, 285, 350, 420, 525, 625, 710, 805, 910, 1030, 1120, 1180, 1320, 1520, 1620 };
        private static readonly float[][] X =
        {
            new float[] { 0, 0, -7, 0, 0, -22, -70, -30, -72, -83, -47, -19, -9, 0, 67, 117, 125 },
            new float[] { 0, 0, -7, 0, 0, 34, 113, 180, 217, 220, 177, 91, 29, 0, 67, 117, 125 }
        };
        private static readonly float[][] Y =
        {
            new float[] { 14, 14, 14, 14, 14, 13, 11, 10, 12, 12, 14, 17, 20, 22, 25, 22, 22 },
            new float[] { 14, 14, 14, 14, 14, 16, 25, 32, 37, 38, 34, 28, 23, 22, 25, 22, 22 }
        };

        internal SwitchyardTrack()
        {
            for (int route = 0; route < samples.Length; route++)
            {
                for (int i = 0; i < samples[route].Length; i++)
                {
                    float station = FirstStation + i * Step;
                    samples[route][i] = new Vector3(Interpolate(X[route], station, .25f), Interpolate(Y[route], station, .03f), station);
                }
            }
        }

        internal int SectionCount => samples[0].Length - 1;
        internal float Station(int index) => FirstStation + index * Step;
        internal static bool IsSplit(float station) => station >= 350f && station < Merge;
        internal static bool HasDivider(float station) => station >= Commit && station < 1110f;

        internal static float HalfWidth(float station, int route)
        {
            float opening = Mathf.InverseLerp(DecisionStart, 462f, station);
            float closing = 1f - Mathf.InverseLerp(1050f, Merge, station);
            float branchWidth = route == Service ? 10.2f : 18.5f;
            return Mathf.Lerp(23f, branchWidth, Mathf.Min(opening, closing));
        }

        private static float Interpolate(float[] values, float station, float mergeSlope)
        {
            int i = 0;
            while (i < Keys.Length - 2 && station > Keys[i + 1])
                i++;
            int prior = Mathf.Max(0, i - 1);
            int next = Mathf.Min(Keys.Length - 1, i + 2);
            float length = Keys[i + 1] - Keys[i];
            float t = Mathf.InverseLerp(Keys[i], Keys[i + 1], station);
            float t2 = t * t;
            float t3 = t2 * t;
            float m0 = (values[i + 1] - values[prior]) / (Keys[i + 1] - Keys[prior]) * length;
            float m1 = (values[next] - values[i]) / (Keys[next] - Keys[i]) * length;
            if (i == 4)
                m0 = 0f;
            if (i == 3)
                m1 = 0f;
            if (i == 12)
                m1 = mergeSlope * length;
            if (i == 13)
                m0 = mergeSlope * length;
            return (2f * t3 - 3f * t2 + 1f) * values[i] + (t3 - 2f * t2 + t) * m0 +
                (-2f * t3 + 3f * t2) * values[i + 1] + (t3 - t2) * m1;
        }

        internal HoverCourse.Frame Sample(float station, int route)
        {
            Vector3[] line = samples[route];
            float sample = Mathf.Clamp((station - FirstStation) / Step, 0f, SectionCount);
            int index = Mathf.Min((int)sample, SectionCount - 1);
            Vector3 a = line[index];
            Vector3 b = line[index + 1];
            float blend = sample - index;
            Vector3 forward = Vector3.Lerp(Direction(line, index), Direction(line, index + 1), blend).normalized;
            float bank = Mathf.Lerp(Bank(line, index), Bank(line, index + 1), blend);
            return new HoverCourse.Frame(Vector3.Lerp(a, b, blend), forward, bank);
        }

        private Vector3 Direction(Vector3[] line, int index) =>
            (line[Mathf.Min(SectionCount, index + 1)] - line[Mathf.Max(0, index - 1)]).normalized;

        private float Bank(Vector3[] line, int index)
        {
            Vector3 prior = Direction(line, Mathf.Max(0, index - 3));
            Vector3 ahead = Direction(line, Mathf.Min(SectionCount, index + 3));
            return Mathf.Clamp(-Vector3.SignedAngle(prior, ahead, Vector3.up) * 1.45f, -24f, 24f);
        }

        internal float Project(Vector3 point, float previous, int route)
        {
            Vector3[] line = samples[route];
            int index = Mathf.Clamp(Mathf.RoundToInt((previous - FirstStation) / Step), 0, SectionCount - 1);
            float bestError = float.PositiveInfinity;
            float bestStation = previous;
            for (int i = Mathf.Max(0, index - 8); i <= Mathf.Min(SectionCount - 1, index + 8); i++)
            {
                Vector2 offset = new(point.x - line[i].x, point.z - line[i].z);
                Vector2 tangent = new(line[i + 1].x - line[i].x, Step);
                float t = Mathf.Clamp01(Vector2.Dot(offset, tangent) / tangent.sqrMagnitude);
                float error = (offset - t * tangent).sqrMagnitude;
                if (error >= bestError)
                    continue;
                bestError = error;
                bestStation = Station(i) + t * Step;
            }
            return bestStation;
        }

        internal RaceGate Gate(float station, int route)
        {
            HoverCourse.Frame road = Sample(station, route);
            // A shared down-course plane gives the two routes the same checkpoint ordinal.
            return new RaceGate(road.Center + Vector3.up * 2.8f, Vector3.forward, HalfWidth(station, route) * 2f + 2f, 13f);
        }
    }
}
