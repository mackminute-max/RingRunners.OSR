using UnityEngine;

namespace BurnWindow
{
    internal static class RaceCircuits
    {
        internal const int Laps = 3;

        internal static TitanRoute[] Titan() => new[]
        {
            Surface("Saffron Oval", "Broad dune turns and two long boost straights", TitanBiome.Dunes, 33f,
                new(0, 150), new(283, 174), new(485, 423), new(497, 795), new(223, 998), new(-235, 956), new(-477, 690), new(-401, 315)),
            Surface("Blackglass Loop", "Low lakeside sweepers around the Mirror Basin islets", TitanBiome.Basin, 33f,
                new(-175, 140), new(133, 176), new(367, 391), new(289, 627), new(429, 882), new(190, 1070), new(-199, 967), new(-430, 673), new(-421, 375)),
            Surface("Obsidian Ring", "A climbing terrace lap with a downhill return over the flats", TitanBiome.Basalt, 35f,
                new(0, 164), new(350, 252), new(524, 570), new(434, 910), new(140, 1160), new(-224, 1074), new(-486, 820), new(-504, 463), new(-305, 224)),
            Surface("Rimehook", "A long pale ridge followed by a hooked pair of bends", TitanBiome.Frost, 32f,
                new(-122, 154), new(216, 158), new(476, 413), new(410, 700), new(398, 1004), new(119, 1210), new(-261, 1082), new(-476, 784), new(-333, 519), new(-451, 302)),
            Surface("Sable Tide", "Fast low passes along the shore and a tight inlet turn", TitanBiome.Shore, 33f,
                new(-115, 152), new(128, 224), new(280, 445), new(265, 719), new(73, 1000), new(-245, 946), new(-332, 691), new(-236, 499), new(-343, 306))
        };

        internal static OrbitalCourse[] Orbital() => new[]
        {
            Vacuum("Cassini Halo", "A fast, banked loop along the Cassini Division", SaturnEnvironment.Division, 1711, 4, new(.83f,.91f,1f),
                new(0, 12, 150), new(271, 70, 178), new(474, 117, 391), new(453, 93, 671), new(252, 24, 885), new(-38,-50,914), new(-316,-90,789), new(-442,-52,527), new(-340,-14,259)),
            Vacuum("Keeler Gyre", "Alternating climbs and dives above the edge waves", SaturnEnvironment.EdgeWaves, 1801, 4, new(.70f,.95f,1f),
                new(-62,-31,151), new(223,12,182), new(450,113,413), new(418,160,701), new(136,89,922), new(-165,-40,909), new(-408,-139,701), new(-432,-123,416), new(-300,-68,218)),
            Vacuum("Encke Slipstream", "A stretched loop with two long thrust lanes and wide turns", SaturnEnvironment.IceWakes, 1913, 4, new(1f,.86f,.68f),
                new(-123,5,140), new(168,18,187), new(381,37,414), new(464,26,767), new(278,11,1017), new(-25,-9,990), new(-304,-20,780), new(-435,-27,489), new(-386,-17,239)),
            Vacuum("Umbra Coil", "Cross Saturn's shadow twice as the loop dips through an ice band", SaturnEnvironment.Shadow, 2017, 3, new(.76f,.90f,1f),
                new(0,30,147), new(294,83,210), new(434,123,482), new(314,55,718), new(122,-30,916), new(-153,-112,927), new(-430,-74,725), new(-415,47,437), new(-282,63,223)),
            Vacuum("F-Ring Carousel", "Offset gates weave across the streamer edges before the return burn", SaturnEnvironment.Streamers, 2203, 3, new(1f,.78f,.62f),
                new(-73,8,159), new(231,-42,175), new(426,33,397), new(323,111,636), new(236,66,886), new(-44,-38,961), new(-315,-99,829), new(-414,-54,570), new(-312,45,332))
        };

        private static TitanRoute Surface(string name, string description, TitanBiome biome, float clearance, params Vector2[] anchors)
        {
            float relief = biome == TitanBiome.Basalt ? .47f : biome == TitanBiome.Frost ? .78f : 1f;
            var terrain = new TitanTerrain(biome, new Vector2[2], 1400f, relief);
            var spine = System.Array.ConvertAll(anchors, p => new Vector3(p.x, 0f, p.y));
            Vector3[] points = SmoothLoop(spine);
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                Vector3 tangent = points[(i + 1) % points.Length] - points[(i + points.Length - 1) % points.Length];
                Vector3 lateral = Vector3.Cross(Vector3.up, tangent).normalized * 33f;
                float surface = Mathf.Max(terrain.Surface(p.x, p.z),
                    Mathf.Max(terrain.Surface(p.x + lateral.x, p.z + lateral.z), terrain.Surface(p.x - lateral.x, p.z - lateral.z)));
                points[i].y = Mathf.Min(104f, surface + clearance + 4f * Mathf.Sin(i * .83f));
            }

            return new TitanRoute(name, description, Gates(points, true), terrain, laps: Laps);
        }

        private static OrbitalCourse Vacuum(string name, string description, SaturnEnvironment environment,
            int seed, int debris, Color ice, params Vector3[] anchors) =>
            new(name, description, Gates(SmoothLoop(anchors), false), seed, debris, ice, environment, laps: Laps);

        private static Vector3[] SmoothLoop(Vector3[] anchors)
        {
            var points = new Vector3[anchors.Length * 2];
            for (int i = 0; i < anchors.Length; i++)
            {
                Vector3 previous = anchors[(i + anchors.Length - 1) % anchors.Length];
                Vector3 next = anchors[(i + 1) % anchors.Length];
                Vector3 after = anchors[(i + 2) % anchors.Length];
                points[i * 2] = anchors[i];
                points[i * 2 + 1] = (-previous + 9f * anchors[i] + 9f * next - after) / 16f;
            }

            return points;
        }

        private static RaceGate[] Gates(Vector3[] points, bool titan)
        {
            var gates = new RaceGate[points.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                Vector3 entry = (points[i] - points[(i + points.Length - 1) % points.Length]).normalized;
                Vector3 exit = (points[(i + 1) % points.Length] - points[i]).normalized;
                Vector3 tangent = entry + exit;
                if (titan)
                    tangent.y = 0f;
                bool squeeze = !titan && i % 5 == 3;
                gates[i] = new RaceGate(points[i], tangent, titan ? 72f : squeeze ? 64f : 82f,
                    titan ? BlackshoreCourse.GateHeight : squeeze ? 43f : 56f);
            }

            return gates;
        }
    }
}
