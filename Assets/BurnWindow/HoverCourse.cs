using System;
using UnityEngine;

namespace BurnWindow
{
    internal sealed class HoverCourse
    {
        internal const string BreakwaterName = "Breakwater Circuit";
        internal const string KestrelName = "Kestrel Transfer Loop";
        internal const string SwitchyardName = "Switchyard Cut";
        internal const string Chassis = "VAN RIJN VR-80 SKIMMER";
        internal const int ChampionshipRounds = 5;
        internal static readonly (string Scene, string Record, string Description)[] Tracks =
        {
            (TrialCourses.Breakwater, TrialCourses.BreakwaterRecord, "Banked causeway, rising crest and tight pier hairpin."),
            (TrialCourses.Kestrel, TrialCourses.KestrelRecord, "Banked S, transfer jump and downhill compression."),
            (TrialCourses.Switchyard, TrialCourses.SwitchyardRecord, "Tight service cut or wide bypass. Merge before the finish.")
        };
        internal const int Laps = 3;
        internal const float HalfWidth = 17f;
        internal const float HoverHeight = 1.9f;
        private const int StepsPerSpan = 20;

        private static readonly Vector3[] BreakwaterAnchors =
        {
            new(0, 13, 0), new(0, 13, 210), new(-38, 21, 395), new(-185, 29, 527),
            new(-343, 35, 575), new(-452, 26, 682), new(-525, 19, 632), new(-493, 16, 535),
            new(-284, 15, 367), new(-247, 17, 212), new(-340, 24, 62), new(-336, 16, -110),
            new(-174, 13, -205), new(-34, 13, -120)
        };

        private static readonly Vector3[] KestrelAnchors =
        {
            new(70, 22, 0), new(70, 24, 210), new(15, 29, 369), new(-107, 43, 499),
            new(-61, 58, 630), new(58, 69, 772), new(72, 88, 901), new(72, 78, 962),
            new(72, 75, 1087), new(36, 29, 1197), new(-83, 25, 1246), new(-288, 32, 1125),
            new(-399, 53, 934), new(-411, 69, 715), new(-388, 50, 506), new(-459, 32, 288),
            new(-390, 24, 63), new(-226, 22, -99), new(-39, 22, -119)
        };

        private const int LipAnchor = 6;
        private const int LandingAnchor = 7;
        private const int ApronEndAnchor = 8;
        internal const float KestrelLaunchGrade = .15f;
        private readonly Vector3[] anchors;
        private readonly Vector3[] centers;
        private readonly float[] stations;
        private readonly float[] gateStations;
        private readonly SwitchyardTrack switchyard;
        internal RaceGate[] Gates { get; }
        internal bool HasJump { get; }
        internal bool IsSprint => switchyard != null;
        internal int LapCount => IsSprint ? 1 : Laps;
        internal RaceGate?[] AlternateGates { get; }
        internal string Name => IsSprint ? SwitchyardName : HasJump ? KestrelName : BreakwaterName;
        internal string Record => IsSprint ? TrialCourses.SwitchyardRecord : HasJump ? TrialCourses.KestrelRecord : TrialCourses.BreakwaterRecord;
        internal float Lip => stations[LipAnchor * StepsPerSpan];
        internal float Landing => stations[LandingAnchor * StepsPerSpan];
        internal float ApronEnd => stations[ApronEndAnchor * StepsPerSpan];
        internal float CompressionStart => stations[9 * StepsPerSpan] - 37f;
        internal float CompressionEnd => stations[10 * StepsPerSpan] + 19f;
        internal float Length => IsSprint ? SwitchyardTrack.Finish : stations[^1];
        internal int SectionCount => IsSprint ? switchyard.SectionCount : centers.Length - 1;
        internal float Station(int index) => IsSprint ? switchyard.Station(index) : stations[index];
        internal float WidthAt(float station, int route) => IsSprint ? SwitchyardTrack.HalfWidth(station, route) : HalfWidth;

        internal readonly struct Frame
        {
            internal readonly Vector3 Center;
            internal readonly Vector3 Forward;
            internal readonly Vector3 Right;
            internal readonly Vector3 Up;

            internal Frame(Vector3 center, Vector3 forward, float bank)
            {
                Center = center;
                Forward = forward;
                Right = Quaternion.AngleAxis(bank, forward) * Vector3.Cross(Vector3.up, forward).normalized;
                Up = Vector3.Cross(forward, Right);
            }

            internal Vector3 Surface(float lateral, float height = 0f) => Center + Right * lateral + Up * height;
        }

        internal HoverCourse(bool kestrel = false, bool sprint = false)
        {
            if (sprint)
            {
                switchyard = new SwitchyardTrack();
                gateStations = SwitchyardTrack.Gates;
                Gates = new RaceGate[gateStations.Length];
                AlternateGates = new RaceGate?[Gates.Length];
                for (int i = 0; i < Gates.Length; i++)
                {
                    Gates[i] = switchyard.Gate(gateStations[i], SwitchyardTrack.Service);
                    if (SwitchyardTrack.IsSplit(gateStations[i]))
                        AlternateGates[i] = switchyard.Gate(gateStations[i], SwitchyardTrack.Bypass);
                }
                return;
            }
            HasJump = kestrel;
            anchors = kestrel ? KestrelAnchors : BreakwaterAnchors;
            centers = new Vector3[anchors.Length * StepsPerSpan + 1];
            stations = new float[centers.Length];
            Gates = new RaceGate[anchors.Length - (kestrel ? 2 : 0)];
            gateStations = new float[Gates.Length];
            for (int index = 0; index <= SectionCount; index++)
            {
                int span = index / StepsPerSpan;
                float t = (index % StepsPerSpan) / (float)StepsPerSpan;
                Vector3 a = Anchor(span - 1);
                Vector3 b = Anchor(span);
                Vector3 c = Anchor(span + 1);
                Vector3 d = Anchor(span + 2);
                centers[index] = .5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t +
                    (-a + 3f * b - 3f * c + d) * t * t * t);
                if (kestrel && span == LipAnchor - 1)
                {
                    float t2 = t * t;
                    float t3 = t2 * t;
                    float entry = (c.y - a.y) * .5f;
                    float exit = Vector2.Distance(new Vector2(b.x, b.z), new Vector2(c.x, c.z)) * KestrelLaunchGrade;
                    centers[index].y = (2f * t3 - 3f * t2 + 1f) * b.y + (t3 - 2f * t2 + t) * entry +
                        (-2f * t3 + 3f * t2) * c.y + (t3 - t2) * exit;
                }
                if (index > 0)
                    stations[index] = stations[index - 1] + Vector3.Distance(centers[index], centers[index - 1]);
            }

            for (int i = 0; i < Gates.Length; i++)
            {
                int anchor = kestrel && i >= LipAnchor ? i + 2 : i;
                gateStations[i] = stations[anchor * StepsPerSpan] + (kestrel && anchor == ApronEndAnchor ? 10f : 0f);
                Frame frame = Sample(gateStations[i]);
                Gates[i] = new RaceGate(frame.Surface(0f, 2.8f), frame.Forward, HalfWidth * 2f + 1.4f, 8f, frame.Up);
            }
        }

        private Vector3 Anchor(int index) => anchors[(index + anchors.Length) % anchors.Length];

        private int Segment(float wrapped)
        {
            int index = Array.BinarySearch(stations, wrapped);
            return index >= 0 ? Mathf.Min(index, SectionCount - 1) : ~index - 1;
        }

        private Vector3 DirectionAt(int index)
        {
            int before = (index + SectionCount - 1) % SectionCount;
            int after = (index + 1) % SectionCount;
            return (centers[after] - centers[before]).normalized;
        }

        internal Frame Sample(float position, int route = SwitchyardTrack.Service)
        {
            if (IsSprint)
                return switchyard.Sample(position, route);

            float wrapped = Mathf.Repeat(position, Length);
            int index = Segment(wrapped);
            float blend = Mathf.InverseLerp(stations[index], stations[index + 1], wrapped);
            Vector3 direction = Vector3.Lerp(DirectionAt(index), DirectionAt((index + 1) % SectionCount), blend).normalized;
            float turnA = BankAt(index);
            float turnB = BankAt((index + 1) % SectionCount);
            return new Frame(Vector3.Lerp(centers[index], centers[index + 1], blend), direction, Mathf.Lerp(turnA, turnB, blend));
        }

        private float BankAt(int index)
        {
            Vector3 prior = DirectionAt((index + SectionCount - 2) % SectionCount);
            Vector3 ahead = DirectionAt((index + 2) % SectionCount);
            float bank = -Vector3.SignedAngle(prior, ahead, Vector3.up) * (HasJump ? 2.35f : 1.9f);
            return Mathf.Clamp(bank, -29f, 29f);
        }

        internal float LapStation(float station) => Mathf.Repeat(station, Length);

        internal bool InGap(float station) => HasJump && LapStation(station) >= Lip && LapStation(station) < Landing;

        internal float ExpectedStation(int gate) => gate / Gates.Length * Length + gateStations[gate % Gates.Length];

        internal float Project(Vector3 point, float previous, int route = SwitchyardTrack.Service)
        {
            if (IsSprint)
                return switchyard.Project(point, previous, route);

            int index = Segment(Mathf.Repeat(previous, Length));
            float bestError = float.PositiveInfinity;
            float bestStation = previous;
            Vector2 query = new(point.x, point.z);
            // Stay on the connected road around the last sample, including where it doubles back.
            for (int offset = -5; offset <= 5; offset++)
            {
                int segment = (index + offset + SectionCount) % SectionCount;
                Vector3 a = centers[segment];
                Vector3 b = centers[segment + 1];
                Vector2 start = new(a.x, a.z);
                Vector2 along = new(b.x - a.x, b.z - a.z);
                float blend = Mathf.Clamp01(Vector2.Dot(query - start, along) / along.sqrMagnitude);
                float error = (query - start - along * blend).sqrMagnitude;
                if (error >= bestError)
                    continue;

                bestError = error;
                bestStation = Mathf.Lerp(stations[segment], stations[segment + 1], blend);
            }
            return previous + Mathf.Repeat(bestStation - previous + Length * .5f, Length) - Length * .5f;
        }
    }
}
