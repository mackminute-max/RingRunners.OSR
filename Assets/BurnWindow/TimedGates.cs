using System;
using UnityEngine;

namespace BurnWindow
{
    internal readonly struct RaceGate
    {
        internal readonly Vector3 Center;
        internal readonly Quaternion Orientation;
        internal readonly float Width;
        internal readonly float Height;

        internal const float TimingInset = .55f;
        internal float InnerHalfWidth => Width * .5f - TimingInset;
        internal float InnerHalfHeight => Height * .5f - TimingInset;

        internal Vector3 Normal => Orientation * Vector3.forward;

        internal RaceGate(Vector3 center, Vector3 normal, float width, float height)
            : this(center, normal, width, height, Vector3.up) { }

        internal RaceGate(Vector3 center, Vector3 normal, float width, float height, Vector3 up)
        {
            Center = center;
            Orientation = Quaternion.LookRotation(normal, up);
            Width = width;
            Height = height;
        }

        internal static RaceGate[] Layout(Vector3[] centers, float width, float height, bool levelGates)
        {
            var gates = new RaceGate[centers.Length];
            for (int i = 0; i < centers.Length; i++)
            {
                Vector3 direction = centers[Math.Min(i + 1, centers.Length - 1)] - centers[Math.Max(i - 1, 0)];
                if (levelGates)
                    direction.y = 0f;
                gates[i] = new RaceGate(centers[i], direction, width, height);
            }
            return gates;
        }

        internal bool Crosses(Vector3 from, Vector3 to) =>
            TryCross(from, to, out bool legal) && legal;

        internal bool TryCross(Vector3 from, Vector3 to, out bool legal)
        {
            legal = false;
            Quaternion local = Quaternion.Inverse(Orientation);
            Vector3 before = local * (from - Center);
            Vector3 after = local * (to - Center);
            if (before.z >= 0f || after.z < 0f)
                return false;

            Vector3 hit = Vector3.LerpUnclamped(before, after, -before.z / (after.z - before.z));
            legal = Mathf.Abs(hit.x) <= InnerHalfWidth &&
                Mathf.Abs(hit.y) <= InnerHalfHeight;
            return true;
        }

        internal bool IsPast(Vector3 position) => Vector3.Dot(position - Center, Normal) >= 0f;
    }

    internal sealed class TimedGates
    {
        internal const float MissSeconds = 3f;
        internal const float CollisionSeconds = 2f;

        internal RaceGate[] Gates { get; }
        internal RaceGate[] Layout { get; }
        internal int LapCount { get; }
        internal int NextPhysicalGate => LapCount == 1 ? Next : Next % Layout.Length;
        internal int ActiveGateIndex => Finished ? -1 : NextPhysicalGate;
        internal int CompletedLaps => LapCount > 1 ? Mathf.Max(0, Next - 1) / Layout.Length : 0;
        internal float LastLapAt => Splits[CompletedLaps * Layout.Length];
        internal int CurrentLap => Mathf.Clamp((Next - 1) / Layout.Length + 1, 1, LapCount);
        internal float[] Splits { get; }
        internal int Next { get; private set; }
        internal float Elapsed { get; private set; }
        internal bool Finished => Next == Gates.Length;
        internal int MissedGates { get; private set; }
        internal int SkippedGates { get; private set; }
        internal int Collisions { get; private set; }
        internal int CompletedSectors { get; private set; }
        internal float Penalty => MissedGates * MissSeconds + Collisions * CollisionSeconds;
        internal float AdjustedTime => Elapsed + Penalty;
        internal float LastPenaltyAt { get; private set; }
        internal string LastPenalty { get; private set; }

        internal bool AllowLapSkip { get; }
        // Circuits double back across a marker's line far from the marker, which is not a miss.
        internal float MissRadius { get; }
        internal RaceGate?[] AlternateGates { get; }

        private readonly int[] sectorEnds = new int[3];
        private bool timed;
        private bool chargedForCurrentGate;
        private bool onTerrain;

        internal string Status => Finished ? "FINISHED" : Next == 0 ? "START GATE" :
            Next == Gates.Length - 1 ? "FINISH GATE" : $"GATE {Next} / {Gates.Length - 2}";

        internal TimedGates(RaceGate[] gates, int laps = 1, bool allowLapSkip = true, RaceGate?[] alternateGates = null,
            float missRadius = float.PositiveInfinity)
        {
            MissRadius = missRadius;
            AllowLapSkip = allowLapSkip;
            AlternateGates = alternateGates;
            Layout = gates;
            LapCount = laps;
            Gates = gates;
            if (laps > 1)
            {
                // Use one physical start/finish gate for every lap, including the final crossing.
                Gates = new RaceGate[gates.Length * laps + 1];
                for (int i = 0; i < Gates.Length; i++)
                    Gates[i] = gates[i % gates.Length];
            }

            Splits = new float[Gates.Length];
            int finish = Gates.Length - 1;
            for (int i = 0; i < sectorEnds.Length; i++)
                sectorEnds[i] = Mathf.RoundToInt(finish * (i + 1) / 3f);
        }

        internal void Reset()
        {
            Next = 0;
            Elapsed = 0f;
            SkippedGates = MissedGates = Collisions = CompletedSectors = 0;
            LastPenaltyAt = 0f;
            LastPenalty = null;
            timed = chargedForCurrentGate = onTerrain = false;
            Array.Clear(Splits, 0, Splits.Length);
        }

        internal bool Step(Vector3 before, Vector3 after, float dt)
        {
            if (Finished)
                return false;

            if (timed)
                Elapsed += dt;
            bool lapLine = LapCount > 1 && NextPhysicalGate == 0;
            bool crossed = TryCrossGate(Next, before, after, out bool legal, out _);
            if (AllowLapSkip && !legal && LapCount > 1 && !lapLine)
            {
                // Accept a legal lap-line crossing after a missed approach gate, with the usual penalties.
                int remaining = Layout.Length - NextPhysicalGate;
                if (remaining <= 2 && Layout[0].TryCross(before, after, out bool throughLine) && throughLine)
                {
                    int missed = remaining - (chargedForCurrentGate ? 1 : 0);
                    if (missed > 0)
                        ChargeMissedGates(missed);
                    SkippedGates += remaining;
                    Next += remaining;
                    legal = true;
                }
            }

            if (!legal)
            {
                if (crossed && !chargedForCurrentGate && (after - Gates[Next].Center).sqrMagnitude < MissRadius * MissRadius)
                {
                    chargedForCurrentGate = true;
                    ChargeMissedGates(1);
                }
                return false;
            }

            timed = true;
            Splits[Next] = Elapsed;
            if (CompletedSectors < sectorEnds.Length && Next == sectorEnds[CompletedSectors])
                CompletedSectors++;
            Next++;
            chargedForCurrentGate = false;
            return true;
        }
        internal bool TryCrossGate(int index, Vector3 from, Vector3 to, out bool legal, out RaceGate gate)
        {
            gate = Gates[index];
            bool crossed = gate.TryCross(from, to, out legal);
            if (!legal && AlternateGates != null && AlternateGates[index % Layout.Length] is RaceGate alternate &&
                alternate.TryCross(from, to, out bool throughAlternate))
            {
                crossed = true;
                if (throughAlternate)
                {
                    legal = true;
                    gate = alternate;
                }
            }
            return crossed;
        }

        internal void StartClock() => timed = true;

        internal float SectorTime(int sector) =>
            Splits[sectorEnds[sector]] - (sector == 0 ? 0f : Splits[sectorEnds[sector - 1]]);

        internal float LapTime(int lap) => Splits[(lap + 1) * Layout.Length] - Splits[lap * Layout.Length];

        internal int BestLapIndex
        {
            get
            {
                int best = -1;
                for (int lap = 0; lap < CompletedLaps; lap++)
                {
                    if (best < 0 || LapTime(lap) < LapTime(best))
                        best = lap;
                }
                return best;
            }
        }

        internal void ObserveTerrain(bool contact)
        {
            if (contact && !onTerrain)
                AddCollision();
            onTerrain = contact;
        }

        internal void AddCollision(bool debris = false)
        {
            if (Finished)
                return;

            Collisions++;
            NotePenalty(debris ? "DEBRIS HIT  +2s" : "COLLISION  +2s");
        }

        private void ChargeMissedGates(int count)
        {
            MissedGates += count;
            NotePenalty(count == 1 ? "MISSED GATE  +3s" : $"MISSED GATES  +{count * MissSeconds:0}s");
        }

        private void NotePenalty(string message)
        {
            LastPenalty = message;
            LastPenaltyAt = Elapsed;
        }
    }

    internal static class TrialHud
    {
        internal static string TimeText(float seconds)
        {
            int hundredths = Mathf.RoundToInt(seconds * 100f);
            return $"{hundredths / 6000:00}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
        }

        internal static void Panel(Rect rect)
        {
            RetroConsole.Panel(rect);
        }

        internal static void Label(Rect rect, string message, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft) =>
            RetroConsole.DrawText(rect, message, size, color, anchor);

        internal static void Title(Rect rect, string message, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft) =>
            RetroConsole.DrawText(rect, message, size, color, anchor, title: true);
    }
}
