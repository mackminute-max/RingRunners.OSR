using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    // Timing on paved circuits (plans/split-gates.md): gate 0 is start/finish and each split ends a zone of the lap.
    // Every gate is a large Gate Checkpoint Arch from the offroad kit (start/finish uses the Gate_Start arch with its
    // signal bar), stretched so its legs stand behind the barriers. The arch's display lights up for the next gate.
    internal sealed partial class GroundCourse
    {
        // Leg centre beyond the barrier line, and the arch's height and depth scale.
        private const float ArchLegOutset = 1.5f;
        private const float ArchRise = 1.35f;
        // The kit arch's legs stand 9 m either side of its centre.
        private const float ArchHalfSpan = 9f;
        // How far a split may move from its planned spot to find a place where no other road passes under the legs.
        private const float SplitSlide = 70f;

        private readonly List<(Vector3 Point, float Radius)> gateClearance = new();

        private float ArchLegs => Shoulder + ArchLegOutset;

        private void PlaceTiming()
        {
            GateStations[0] = 27f;
            if (Layout.SplitPoints != null)
            {
                for (int i = 1; i < Markers; i++)
                    GateStations[i] = ClearSplit(NearestStation(Layout.SplitPoints[i - 1]));
                System.Array.Sort(GateStations);
            }
            else
            {
                for (int i = 1; i < Markers; i++)
                    GateStations[i] = Closed ? 27f + Length * i / Markers : Mathf.Lerp(27f, Length - 53f, i / (float)(Markers - 1));
            }

            for (int i = 0; i < Markers; i++)
            {
                Frame frame = Sample(GateStations[i]);
                // The timing plane spans barrier to barrier, so a car on the shoulder still takes the split.
                Gates[i] = new RaceGate(frame.At(0f, 1.25f), frame.Forward, Shoulder * 2f, 5.5f, frame.Up);
                foreach (int side in new[] { -1, 1 })
                    gateClearance.Add((Ground(frame.At(side * ArchLegs)), 7f));
                gateClearance.Add((frame.Center, 6f));
            }
        }

        // The station on the road nearest a planned point (x, z), searched over the whole lap.
        private float NearestStation(Vector2 plan)
        {
            float best = float.PositiveInfinity, station = 0f;
            for (int i = 0; i < frames.Length; i++)
            {
                float dx = frames[i].Center.x - plan.x, dz = frames[i].Center.z - plan.y;
                float d = dx * dx + dz * dz;
                if (d < best)
                {
                    best = d;
                    station = distances[i];
                }
            }
            return station;
        }

        // Slides a split along the road, nearest first, until the arch sits on a straight bit with no other part of
        // the circuit passing within reach of its legs.
        private float ClearSplit(float planned)
        {
            for (float slide = 0f; slide <= SplitSlide; slide += 5f)
                foreach (float s in slide == 0f ? new[] { planned } : new[] { planned + slide, planned - slide })
                    if (ArchFits(s))
                        return Mathf.Repeat(s, Length);
            Debug.LogWarning($"{Title}: no clear spot for the split gate near station {planned:0}; placing it anyway.");
            return planned;
        }

        private bool ArchFits(float station)
        {
            if (Turning(station - 15f, station + 15f))
                return false;
            Frame frame = Sample(station);
            float reach = ArchLegs + 4f;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 leg = frame.At(side * ArchLegs);
                for (int i = 0; i < frames.Length; i += 2)
                {
                    float gap = Mathf.Abs(Mathf.DeltaAngle(0f, (distances[i] - station) / Length * 360f)) / 360f * Length;
                    if (Closed ? gap < reach * 2f : Mathf.Abs(distances[i] - station) < reach * 2f)
                        continue;
                    Vector3 d = frames[i].Center - leg;
                    if (d.x * d.x + d.z * d.z < (Shoulder + 4f) * (Shoulder + 4f))
                        return false;
                }
            }
            return true;
        }

        private MeshRenderer[][] BuildSplitGates(Transform root, Material steel)
        {
            // Not under the venue: the venue is static-batched, and the arch displays change material as gates light.
            var holder = new GameObject("Split gates").transform;
            holder.SetParent(root, false);
            var kit = new OffroadKit(KitMaterials());
            var result = new MeshRenderer[Markers][];
            for (int i = 0; i < Markers; i++)
            {
                Frame frame = Sample(GateStations[i]);
                Vector3 forward = Flat(frame.Forward);
                Vector3 left = OnPlane(frame.At(-ArchLegs)), right = OnPlane(frame.At(ArchLegs));
                float floor = Mathf.Max(0f, Mathf.Min(frame.At(-ArchLegs).y, frame.At(ArchLegs).y, frame.Center.y));
                Vector3 at = (left + right) * .5f + Vector3.up * floor;
                float spread = ArchLegs / ArchHalfSpan;
                GameObject arch = kit.Place(holder, i == 0 ? "Gate_Start" : "Gate_Checkpoint", at,
                    Quaternion.LookRotation(forward, Vector3.up), OffroadKit.Collision.Solid, new Vector3(spread, ArchRise, ArchRise));
                var lamps = new List<MeshRenderer>();
                if (arch != null)
                {
                    foreach (MeshRenderer renderer in arch.GetComponentsInChildren<MeshRenderer>())
                        if (renderer.name.StartsWith("Display_Face"))
                        {
                            renderer.sharedMaterial = signalOff;
                            lamps.Add(renderer);
                        }
                }
                else
                {
                    // The kit is missing: plain posts with signal boxes keep timing visible.
                    foreach (int side in new[] { -1, 1 })
                    {
                        Box(holder, "Timing pylon", frame.At(side * (RoadHalf + 1.3f), 1.05f), new Vector3(.53f, 2.1f, .53f), frame.Rotation, steel, true);
                        lamps.Add(Box(holder, "Timing signal", frame.At(side * (RoadHalf + 1.3f), 2.27f), new Vector3(.72f, .32f, .58f),
                            frame.Rotation, signalOff).GetComponent<MeshRenderer>());
                    }
                }
                result[i] = lamps.ToArray();
                Debug.Log($"{Title}: {(i == 0 ? "start/finish" : "split " + i)} arch at station {GateStations[i]:0} m of {Length:0} m.");
                // A painted line across the road at start/finish and a thinner one at each split.
                surface?.Decal(holder, i == 0 ? "Start finish line" : "Split line", GateStations[i], i == 0 ? .54f : .22f,
                    i == 0 ? linePaint : splitPaint);
            }
            return result;
        }

        private static Vector3 OnPlane(Vector3 p) => new(p.x, 0f, p.z);

        private Material linePaint => lineMaterial ??= Glow(new Color(.96f, .93f, .86f), 1.6f);
        private Material splitPaint => splitMaterial ??= Glow(new Color(.36f, .9f, .6f), 1.2f);
        private Material lineMaterial, splitMaterial;
    }
}
