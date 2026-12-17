using UnityEngine;

namespace BurnWindow
{
    internal sealed class OrbitalCourse
    {
        internal readonly string Name;
        internal readonly string Description;
        internal readonly RaceGate[] Gates;
        internal readonly int Seed;
        internal readonly int HazardSpacing;
        internal readonly Color Ice;
        internal readonly SaturnEnvironment Environment;
        internal readonly float Kilometers;
        internal readonly int Laps;
        private const float DenseFieldAllowance = 1.24f;
        internal float RacePropellantAllowance => Environment switch
        {
            SaturnEnvironment.Survey => .98f,
            SaturnEnvironment.Shadow => .97f,
            _ => HazardSpacing == 1 ? 1.19f : .90f
        };
        internal float PropellantAllowance => HazardSpacing == 1 ? DenseFieldAllowance : 1f;

        internal OrbitalCourse(string name, string description, RaceGate[] gates, int seed, int hazardSpacing, Color ice,
            SaturnEnvironment environment, int laps = 1)
        {
            Name = name;
            Description = description;
            Gates = gates;
            Seed = seed;
            HazardSpacing = hazardSpacing;
            Ice = ice;
            Environment = environment;
            Laps = laps;
            for (int i = 1; i < gates.Length; i++)
                Kilometers += Vector3.Distance(gates[i - 1].Center, gates[i].Center) / 1000f;
            if (laps > 1)
                Kilometers = (Kilometers + Vector3.Distance(gates[^1].Center, gates[0].Center) / 1000f) * laps;
        }
    }

    internal static class OrbitalSeasonCourses
    {
        internal const float TimeLimit = 320f;
        internal static readonly OrbitalCourse Standalone =
            new("Red Meridian Sprint", "An A-ring survey line weaving over bands of drifting ice", RedMeridianCourse.Gates,
                1138, 3, new Color(.92f, .96f, 1f), SaturnEnvironment.Survey);

        internal const int TrackCount = 5;
        internal static OrbitalCourse ForRoute(int route) => route < 0 ? Standalone : All[route];

        internal static readonly OrbitalCourse[] All = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(new OrbitalCourse[]
        {
            Course("Cassini Crossing", "Open vacuum lanes between narrow ringlets in the Cassini Division", SaturnEnvironment.Division, 418, 3, 465f,
                new(.87f, .91f, 1f), false,
                new(0, 0), new(75, 52), new(235, 92), new(325, 71), new(177, -8),
                new(-61, -67), new(-262, -22), new(-219, 61), new(-14, 110), new(185, 67), new(261, -4)),
            Course("Shepherd's Wake", "Climb past Daphnis-inspired edge waves along the Keeler Gap", SaturnEnvironment.EdgeWaves, 623, 2, 445f,
                new(.70f, .95f, 1f), false,
                new(0, 0), new(-96, -46), new(-231, -106), new(-166, -141), new(26, -64),
                new(193, 83), new(106, 166), new(-147, 112), new(-297, 28), new(-136, -65), new(72, -117)),
            Course("Encke Relay", "Long acceleration lanes across the A ring's granular ice wakes", SaturnEnvironment.IceWakes, 746, 2, 500f,
                new(1f, .86f, .68f), false,
                new(0, 0), new(111, 19), new(201, 55), new(107, 101), new(-154, 67),
                new(-317, -19), new(-231, -37), new(30, -4), new(257, 34), new(330, 46), new(181, -16)),
            Course("Frostline Traverse", "Cross the edge of Saturn's shadow over a dense B-ring ice band", SaturnEnvironment.Shadow, 857, 2, 430f,
                new(.76f, .90f, 1f), false,
                new(0, 0), new(-113, 63), new(-218, 111), new(-142, 9), new(55, -69),
                new(214, -47), new(160, 50), new(-59, 126), new(-274, 51), new(-209, -81), new(-16, -126), new(158, -66)),
            Course("Ringfall Final", "Tight alternating passes between broken F-ring streamers", SaturnEnvironment.Streamers, 991, 1, 415f,
                new(1f, .78f, .62f), true,
                new(0, 0), new(95, 53), new(239, 98), new(168, 17), new(-38, -96),
                new(-226, -80), new(-207, 34), new(-21, 133), new(179, 93), new(185, -16),
                new(3, -117), new(-178, -56), new(-104, 29))
        }, RaceCircuits.Orbital()));

        private static OrbitalCourse Course(string name, string description, SaturnEnvironment environment, int seed, int hazardSpacing, float spacing,
            Color ice, bool final, params Vector2[] anchors)
        {
            var centers = new Vector3[(anchors.Length - 1) * 2 + 1];
            for (int i = 0; i < anchors.Length; i++)
            {
                centers[2 * i] = new Vector3(anchors[i].x, anchors[i].y, i * spacing);
                if (i == anchors.Length - 1)
                    break;
                Vector2 previous = anchors[Mathf.Max(0, i - 1)];
                Vector2 next = anchors[Mathf.Min(i + 2, anchors.Length - 1)];
                Vector2 middle = (-previous + 9f * anchors[i] + 9f * anchors[i + 1] - next) / 16f;
                centers[2 * i + 1] = new Vector3(middle.x, middle.y, (i + .5f) * spacing);
            }

            var gates = new RaceGate[centers.Length];
            for (int i = 0; i < centers.Length; i++)
            {
                Vector3 entry = i > 0 ? (centers[i] - centers[i - 1]).normalized : Vector3.zero;
                Vector3 exit = i + 1 < centers.Length ? (centers[i + 1] - centers[i]).normalized : Vector3.zero;
                bool squeeze = i > 2 && i < centers.Length - 2 && (final ? i % 3 != 0 : i % 5 == 2);
                gates[i] = new RaceGate(centers[i], entry + exit, squeeze ? 52f : 80f, squeeze ? 37f : 54f);
            }
            return new OrbitalCourse(name, description, gates, seed, hazardSpacing, ice, environment);
        }
    }

    internal readonly struct OrbitalRaceBuild
    {
        internal readonly bool Tug;
        internal readonly bool Verniers;
        internal readonly int Wear;
        internal readonly bool Career;

        internal OrbitalRaceBuild(bool tug, bool verniers, int wear)
        {
            Tug = tug;
            Verniers = verniers;
            Wear = wear;
            Career = true;
        }

        internal string Chassis => Tug ? "R-61 RING TUG" : "R-47 INSPECTION SHUTTLE";
        internal float Budget => Career ? (Tug ? 2125f : 1850f) : ShuttleFlight.StartingBudget;
        internal float Forward => Tug ? .88f : 1f;
        internal float Brake => Tug ? 1.24f : 1f;
        internal float Steering => Tug ? .84f : 1f;
        internal float Translation => (Tug ? 1.17f : 1f) * (Verniers ? 1.24f : 1f);
    }
}
