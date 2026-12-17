using UnityEngine;

namespace BurnWindow
{
    internal readonly struct BlackshoreCliffMount
    {
        internal readonly int GateIndex;
        internal readonly int Side;
        internal readonly float Edge;
        internal readonly float HalfSpan;

        internal BlackshoreCliffMount(int gateIndex, int side, float edge, float halfSpan)
        {
            GateIndex = gateIndex;
            Side = side;
            Edge = edge;
            HalfSpan = halfSpan;
        }
    }

    internal static class BlackshoreCourse
    {
        internal const float GateWidth = 58f;
        internal const float GateHeight = 30f;

        internal static readonly Vector3[] Centers =
        {
            new(0, 19, 0),
            new(11, 20, 170),
            new(45, 35, 345),
            new(123, 49, 525),
            new(183, 61, 700),
            new(167, 51, 880),
            new(70, 35, 1060),
            new(-46, 20, 1230),
            new(-111, 18, 1420),
            new(-63, 18, 1630),
            new(62, 35, 1810),
            new(166, 66, 2005),
            new(199, 63, 2200),
            new(121, 37, 2390),
            new(-8, 21, 2570),
            new(-152, 23, 2800),
            new(-185, 43, 3025),
            new(-101, 62, 3245),
            new(26, 76, 3450),
            new(150, 74, 3655),
            new(197, 53, 3870),
            new(101, 29, 4080),
            new(-53, 22, 4310)
        };

        internal static readonly RaceGate[] Gates = RaceGate.Layout(Centers, GateWidth, GateHeight, true);

        private static readonly BlackshoreCliffMount[] CliffMounts =
        {
            new(4, 1, 83f, 125f),
            new(5, 1, 76f, 123f),
            new(11, 1, 78f, 125f),
            new(12, 1, 83f, 113f),
            new(17, -1, 77f, 130f),
            new(18, 1, 87f, 132f),
            new(19, 1, 81f, 140f),
            new(20, 1, 76f, 126f)
        };

        internal static Vector3 Normal(int index) => Gates[index].Normal;

        internal static bool IsPostRaised(int index) => index is 2 or 3 or 6 or 10 or 13 or 16;

        internal static bool TryGetCliffMount(int index, out BlackshoreCliffMount mount)
        {
            foreach (BlackshoreCliffMount candidate in CliffMounts)
            {
                if (candidate.GateIndex == index)
                {
                    mount = candidate;
                    return true;
                }
            }

            mount = default;
            return false;
        }

        internal static float ShoreX(float z) => 43f + 29f * Mathf.Sin(z * .011f);

        internal static float Surface(float x, float z)
        {
            float shore = ShoreX(z);
            float land = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shore - 32f, shore + 70f, x));
            float ridgeZ = (z - 450f) / 110f;
            float ridgeX = (x - 114f) / 84f;
            float ridge = 27f * Mathf.Exp(-ridgeZ * ridgeZ - ridgeX * ridgeX);
            float islandX = (x - 56f) / 22f;
            float islandZ = (z - 378f) / 37f;
            float island = 15f * Mathf.Exp(-islandX * islandX - islandZ * islandZ);
            float shoalX = (x + 142f) / 38f;
            float shoalZ = (z - 1430f) / 125f;
            float shoal = 11f * Mathf.Exp(-shoalX * shoalX - shoalZ * shoalZ);
            float headlandX = (x - 196f) / 118f;
            float headlandZ = (z - 2080f) / 230f;
            float headland = 36f * Mathf.Exp(-headlandX * headlandX - headlandZ * headlandZ);
            float capeX = (x - 174f) / 155f;
            float capeZ = (z - 3610f) / 290f;
            float cape = 43f * Mathf.Exp(-capeX * capeX - capeZ * capeZ);
            float banks = land * (6f + 3f * Mathf.Sin(x * .037f + z * .021f)) + ridge + island + shoal + headland + cape;

            // The wall and cantilever anchors share the same terrain heightfield as flight clearance.
            foreach (BlackshoreCliffMount mount in CliffMounts)
            {
                RaceGate gate = Gates[mount.GateIndex];
                float dx = x - gate.Center.x;
                float dz = z - gate.Center.z;
                if (Mathf.Abs(dz) > mount.HalfSpan + 130f || Mathf.Abs(dx) > mount.Edge + 205f)
                    continue;

                Vector3 normal = gate.Normal;
                float along = dx * normal.x + dz * normal.z;
                float lateral = (dx * normal.z - dz * normal.x) * mount.Side;
                if (Mathf.Abs(along) >= mount.HalfSpan || lateral < mount.Edge - 10f ||
                    lateral >= mount.Edge + 116f)
                    continue;

                float face = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mount.Edge - 10f, mount.Edge + 10f, lateral));
                float shoulders = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mount.HalfSpan - 33f, mount.HalfSpan, Mathf.Abs(along)));
                float back = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mount.Edge + 59f, mount.Edge + 116f, lateral));
                float shelf = (gate.Center.y + 25f) * face * shoulders * back;
                banks = Mathf.Max(banks, shelf);
            }

            return banks;
        }
    }
}
