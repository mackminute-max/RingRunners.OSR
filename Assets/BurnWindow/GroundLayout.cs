using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    // The shapes of the Ground courses. Circuits loop back from the last point to the first.
    internal sealed class GroundLayout
    {
        internal int Index { get; private set; }
        internal string Name { get; private set; }
        internal string Description { get; private set; }
        internal bool Closed { get; private set; }
        internal float RoadHalf { get; private set; }
        internal Vector3[] Points { get; private set; }
        internal float[] Bank { get; private set; }
        internal Vector3 Middle { get; private set; }
        // The domed Saturn venue dressed with the Blender trackside kit.
        internal bool Dome { get; private set; }
        // Domes that rise from a solid wall around the circuit instead of open pylons.
        internal bool DomeWall { get; private set; }

        private static GroundLayout[] layouts;
        private static GroundLayout[] Layouts => layouts ??= new[] { CopperRidge(), Oval(false), GrandPrix(), Oval(true) };

        internal static int Count => Layouts.Length;
        internal static GroundLayout Get(int index) => Layouts[index >= 0 && index < Layouts.Length ? index : 0];

        internal string RecordId(bool motorcycle, int laps)
        {
            if (!Closed)
                return motorcycle ? TrialCourses.CopperRidgeBikeRecord : TrialCourses.CopperRidgeRecord;
            string course = Index switch { 1 => "ringward-oval", 3 => "ringward-dome", _ => "kraken-grand-prix" };
            return $"{course}-{(motorcycle ? "mr12" : "stock")}-{laps}lap-v1";
        }

        private static GroundLayout CopperRidge() => new()
        {
            Index = 0,
            Name = GroundCourse.Name,
            Description = "Uphill sweepers, a blind crest and downhill braking.",
            RoadHalf = 5.8f,
            Points = new Vector3[]
            {
                new(0, 2, 0), new(0, 2, 165), new(7, 9, 320), new(74, 22, 431),
                new(194, 34, 451), new(300, 44, 497), new(317, 48, 589), new(249, 52, 688),
                new(257, 48, 801), new(343, 32, 890), new(448, 14, 918), new(534, 7, 978),
                new(534, 4, 1080), new(435, 4, 1149), new(386, 8, 1232), new(428, 14, 1352),
                new(520, 13, 1482), new(527, 12, 1642)
            },
            Bank = new float[] { 0, 0, -2, -6, 1, 8, 8, -5, -6, 1, 4, 7, 9, -2, -8, -2, 3, 0 },
            Middle = new Vector3(267f, 0f, 800f)
        };

        // Two 500 m straights joined by banked half circles of 130 m radius, run anticlockwise.
        private static GroundLayout Oval(bool dome)
        {
            const float straight = 500f, radius = 130f, bank = 10f;
            var points = new List<Vector3>();
            var tilts = new List<float>();
            void Add(float x, float z, float tilt)
            {
                // Lift the banked road so its low edge stays above the ground.
                points.Add(new Vector3(x, Mathf.Sin(tilt * Mathf.Deg2Rad) * 14f, z));
                tilts.Add(tilt);
            }
            for (int i = 0; i < 4; i++)
                Add(0f, straight * i / 4f, i == 0 ? bank * .3f : 0f);
            for (int i = 0; i <= 6; i++)
            {
                float angle = i * Mathf.PI / 6f;
                Add(-radius + radius * Mathf.Cos(angle), straight + radius * Mathf.Sin(angle), i == 0 || i == 6 ? bank * .5f : bank);
            }
            for (int i = 1; i < 4; i++)
                Add(-2f * radius, straight * (1f - i / 4f), 0f);
            for (int i = 0; i < 6; i++)
            {
                float angle = Mathf.PI + i * Mathf.PI / 6f;
                Add(-radius + radius * Mathf.Cos(angle), radius * Mathf.Sin(angle), i == 0 ? bank * .5f : bank);
            }
            return new GroundLayout
            {
                Index = dome ? 3 : 1,
                Name = dome ? "Ringward Dome" : "Ringward Oval",
                Description = dome ? "The oval under a pressure dome, floodlit beneath Saturn." :
                    "Flat-out straights and two banked turns.",
                Dome = dome,
                Closed = true,
                RoadHalf = 8f,
                Points = points.ToArray(),
                Bank = tilts.ToArray(),
                Middle = new Vector3(-radius, 0f, straight * .5f)
            };
        }

        private static GroundLayout GrandPrix()
        {
            Vector2[] plan =
            {
                new(0, 0), new(0, 150), new(0, 310), new(0, 470), new(0, 590), new(35, 650), new(105, 665),
                new(160, 625), new(165, 545), new(200, 480), new(270, 470), new(330, 520), new(400, 540),
                new(460, 500), new(470, 420), new(440, 340), new(455, 250), new(520, 200), new(590, 160),
                new(600, 80), new(550, 30), new(470, 45), new(400, 110), new(320, 170), new(230, 190),
                new(170, 150), new(180, 80), new(250, 30), new(330, -20), new(340, -100), new(280, -160),
                new(170, -175), new(70, -160), new(15, -105)
            };
            var points = new Vector3[plan.Length];
            for (int i = 0; i < plan.Length; i++)
                points[i] = new Vector3(plan[i].x, 0f, plan[i].y);
            return new GroundLayout
            {
                Index = 2,
                Name = "Kraken Grand Prix",
                Description = "Long straight, tight hairpins and a technical middle section, under a pressure dome.",
                Dome = true,
                DomeWall = true,
                Closed = true,
                RoadHalf = 8f,
                Points = points,
                Bank = new float[points.Length],
                Middle = new Vector3(300f, 0f, 245f)
            };
        }
    }
}
