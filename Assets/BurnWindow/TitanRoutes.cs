using UnityEngine;

namespace BurnWindow
{
    internal sealed class TitanRoute
    {
        internal readonly string Name;
        internal readonly string Description;
        internal readonly RaceGate[] Gates;
        internal readonly RaceGate[] BranchGates;
        internal readonly string BranchName;
        internal readonly TitanTerrain Terrain;
        internal readonly float Kilometers;
        internal readonly int Laps;

        internal TitanRoute(string name, string description, RaceGate[] gates, TitanTerrain terrain,
            RaceGate[] branchGates = null, string branchName = null, int laps = 1)
        {
            Name = name;
            Description = description;
            Gates = gates;
            Terrain = terrain;
            BranchGates = branchGates;
            BranchName = branchName;
            Laps = laps;
            for (int i = 1; i < gates.Length; i++)
                Kilometers += Vector3.Distance(gates[i - 1].Center, gates[i].Center) / 1000f;
            if (laps > 1)
                Kilometers = (Kilometers + Vector3.Distance(gates[^1].Center, gates[0].Center) / 1000f) * laps;
        }

        internal RaceGate[] Layout(bool branch) => branch ? BranchGates ?? Gates : Gates;
    }

    internal static class TitanRoutes
    {
        internal const int TrackCount = 6;
        internal static readonly TitanRoute[] All = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(new TitanRoute[]
        {
            new("Blackshore Run", "Original shoreline course", BlackshoreCourse.Gates, TitanTerrain.Shore),
            Course("Amber Dunes", "Follow open interdunes, bank around exposed bedrock, then cross the high crests",
                TitanBiome.Dunes, 380f, new(0, 0), new(142, 1), new(277, 3), new(330, 4), new(278, 3),
                new(96, 1), new(-177, 0), new(-300, 1), new(-191, 3), new(43, 6), new(281, 8),
                new(312, 7), new(215, 4)),
            Course("Mirror Basin", "Skim dark water, thread headland inlets, then sweep around the islets", TitanBiome.Basin, 390f,
                new(0, 12), new(-158, 6), new(-142, 0), new(44, 5), new(209, 14), new(204, 10), new(35, 0),
                new(-163, 0), new(-232, 7), new(-64, 12), new(137, 15), new(87, 5), new(-110, 0), new(-208, 4)),
            Course("Basalt Stair", "Climb rain-dark terraces above branching runoff, then dive off the plateau", TitanBiome.Basalt, 360f,
                new(0, 8), new(82, 13), new(185, 24), new(261, 40), new(117, 54), new(-102, 58), new(-170, 64),
                new(-42, 59), new(147, 52), new(298, 42), new(295, 25), new(114, 18), new(-109, 12), new(-228, 8), new(-129, 7)),
            Course("Whitefrost Expanse", "Cross dust-swept flats, bank past pale bedrock ribs, then sprint through the lee", TitanBiome.Frost, 410f,
                new(0, 7), new(-147, 5), new(-282, 14), new(-247, 21), new(-28, 12), new(211, 8), new(289, 13),
                new(114, 23), new(-113, 13), new(-199, 6), new(-131, 9), new(99, 12), new(328, 3), new(354, 4)),
            Course("Razorback Canyons", "Follow a flooded slot canyon between fractured walls and blind bends", TitanBiome.Canyon, 330f,
                new(0, 3), new(64, 5), new(186, 13), new(255, 22), new(185, 27), new(34, 20), new(-113, 12),
                new(-222, 11), new(-153, 17), new(4, 20), new(163, 13), new(219, 7), new(124, 4), new(-23, 8),
                new(-140, 13), new(-115, 6))
        }, RaceCircuits.Titan()));

        internal static int ChampionshipRoute(int round) => round + 1;

        private static TitanRoute Course(string name, string description, TitanBiome biome, float spacing,
            params Vector2[] spine)
        {
            var terrain = new TitanTerrain(biome, spine, spacing);
            var centers = new Vector3[(spine.Length - 1) * 2 + 1];
            for (int i = 0; i < centers.Length; i++)
            {
                float z = i * spacing * .5f;
                float x = terrain.SampleSpine(z).x;
                float clearance = biome == TitanBiome.Canyon ? 22f + 6f * Mathf.Sin(i * .64f) :
                    27f + 7f * Mathf.Sin(i * .69f + (int)biome);
                if (biome == TitanBiome.Dunes)
                {
                    float crestRun = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 20f, i));
                    clearance = 31f + 4f * Mathf.Sin(i * .63f) + crestRun * 7f;
                }
                centers[i] = new Vector3(x, terrain.Surface(x, z) + clearance, z);
            }

            float width = terrain.IsCanyon ? 48f : BlackshoreCourse.GateWidth;
            float height = terrain.IsCanyon ? 29f : BlackshoreCourse.GateHeight;
            ClearGateOpenings(centers, terrain, width, height, terrain.IsDuneSea ? 8f : 5f);
            RaceGate[] gates = RaceGate.Layout(centers, width, height, true);
            if (biome is not (TitanBiome.Basin or TitanBiome.Basalt))
                return new TitanRoute(name, description, gates, terrain);

            bool basin = biome == TitanBiome.Basin;
            float[] offsets = basin ? new[] { -22f, -47f, -72f, -59f, -29f } :
                new[] { 21f, 43f, 62f, 51f, 24f };
            int first = basin ? 8 : 11;
            for (int i = 0; i < offsets.Length; i++)
            {
                int gate = first + i;
                Vector3 original = centers[gate];
                float x = original.x + offsets[i];
                float altitude = original.y - terrain.Surface(original.x, original.z) + (basin ? 2f : 6f);
                centers[gate] = new Vector3(x, terrain.Surface(x, original.z) + altitude, original.z);
            }
            ClearGateOpenings(centers, terrain, width, height, 5f);
            RaceGate[] branch = RaceGate.Layout(centers, width, height, true);
            return new TitanRoute(name, description, gates, terrain, branch, basin ? "Island Cut" : "Outer Ledges");
        }

        private static void ClearGateOpenings(Vector3[] centers, TitanTerrain terrain, float width, float height, float margin)
        {
            for (int i = 0; i < centers.Length; i++)
            {
                Vector3 span = centers[Mathf.Min(i + 1, centers.Length - 1)] - centers[Mathf.Max(i - 1, 0)];
                Vector3 across = Vector3.Cross(Vector3.up, span).normalized;
                for (int side = -2; side <= 2; side++)
                {
                    Vector3 sample = centers[i] + across * (side * width * .25f);
                    centers[i].y = Mathf.Max(centers[i].y, terrain.Surface(sample.x, sample.z) + height * .5f + margin);
                }
            }
        }
    }

    internal readonly struct TitanBuild
    {
        internal readonly bool Wing;
        internal readonly bool Controller;
        internal readonly int Wear;

        internal TitanBuild(bool wing, bool controller, int wear = 0)
        {
            Wing = wing;
            Controller = controller;
            Wear = wear;
        }

        internal string Chassis => Wing ? "WC-9 WING COURIER" : "TR-7 SURVEY ROTORCRAFT";
        internal float SpeedScale => (Wing ? 1.12f : 1f) * (1f - Wear * .0022f);
        internal float TurnScale => Wing ? .79f : 1f;
        internal float ClimbScale => Wing ? .82f : 1f;
        internal float BurstScale => Controller ? 1.14f : 1f;
        internal float HeatScale => Controller ? 1.52f : 1f;
    }
}
