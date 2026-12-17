using UnityEngine;

namespace BurnWindow
{
    internal static class RedMeridianCourse
    {
        internal const float ArcadeTimeLimit = 240f;
        internal static readonly RaceGate[] Gates = CreateGates();

        private static RaceGate[] CreateGates()
        {
            Vector2 standard = new(72f, 49f);
            Vector2 wide = new(86f, 62f);
            Vector2 approach = new(60f, 43f);
            Vector2 narrow = new(46f, 33f);
            (Vector3 Center, Vector2 Opening)[] route =
            {
                // Outer ring approach.
                (new(0, 0, 0), standard),
                (new(0, 8, 163), standard),
                (new(78, 41, 336), standard),
                (new(196, 77, 493), wide),
                (new(240, 94, 665), standard),
                // Drop, then change sides as the course comes up through the ice.
                (new(183, 27, 798), approach),
                (new(104, -30, 867), narrow),
                (new(43, 7, 949), narrow),
                (new(72, 63, 1034), narrow),
                (new(185, 99, 1179), wide),
                (new(330, 59, 1359), wide),
                (new(360, -15, 1516), standard),
                // Sweep deep into the ring plane, then turn back across it.
                (new(295, -81, 1640), narrow),
                (new(199, -65, 1722), narrow),
                (new(157, -1, 1800), narrow),
                (new(205, 58, 1922), approach),
                (new(345, 66, 2135), wide),
                (new(400, 18, 2395), wide),
            };

            var gates = new RaceGate[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                (Vector3 center, Vector2 opening) = route[i];
                Vector3 entry = i == 0 ? Vector3.zero : (center - route[i - 1].Center).normalized;
                Vector3 exit = i == route.Length - 1 ? Vector3.zero : (route[i + 1].Center - center).normalized;
                gates[i] = new RaceGate(center, entry + exit, opening.x, opening.y);
            }
            return gates;
        }
    }
}
