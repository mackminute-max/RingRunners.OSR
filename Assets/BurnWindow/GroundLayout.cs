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
        // An offroad course on generated terrain (Dunehammer) instead of a paved road.
        internal bool Offroad { get; private set; }
        // Timing marker stations, when the course places its own (clear of jumps); otherwise spread evenly.
        internal float[] Markers { get; private set; }
        // Paved circuits: plan points (x, z) where a split gate ends each zone of the lap (plans/split-gates.md).
        // Gate 0 is always start/finish; each split slides to the nearest clear straight bit of road.
        internal Vector2[] SplitPoints { get; private set; }
        // Large lit billboards (Resources/Ground/Billboards) behind the barriers instead of the small kit signs.
        internal bool LargeBillboards { get; private set; }

        private static GroundLayout[] layouts;
        private static GroundLayout[] Layouts => layouts ??= new[] { GrandPrix(), RingwardDome(), Dunehammer() };

        internal static int Count => Layouts.Length;

        internal const int DefaultIndex = GroundCourse.RingwardDomeIndex;

        // The next course the menus offer, stepping by direction (1 or -1) from index.
        internal static int Step(int index, int direction) =>
            ((Valid(index) + direction) % Layouts.Length + Layouts.Length) % Layouts.Length;

        // A saved course index from before the old courses were removed falls back to the default.
        internal static int Valid(int index) => index >= 0 && index < Layouts.Length ? index : DefaultIndex;
        internal static GroundLayout Get(int index) => Layouts[Valid(index)];

        internal string RecordId(bool motorcycle, int laps)
        {
            string course = Index switch
            {
                GroundCourse.RingwardDomeIndex => "ringward-dome", GroundCourse.DunehammerIndex => "dunehammer", _ => "kraken-grand-prix"
            };
            // Records keep their id when the gates move: ghost splits are worked out from the replay at the current gates.
            return $"{course}-{(motorcycle ? "mr12" : "stock")}-{laps}lap-v1";
        }

        // Two 500 m straights joined by banked half circles of 130 m radius, run anticlockwise, under a dome.
        private static GroundLayout RingwardDome()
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
                Index = GroundCourse.RingwardDomeIndex,
                Name = "Ringward Dome",
                // One split, halfway down the back straight opposite start/finish.
                SplitPoints = new Vector2[] { new(-2f * radius, straight * .5f) },
                Description = "The oval under a pressure dome, floodlit beneath Saturn.",
                Dome = true,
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
                Index = GroundCourse.KrakenIndex,
                // Zones: the main straight and the north hairpin complex; the technical esses to the far east bend;
                // the back run and the inner hairpin; the southern sweepers home.
                SplitPoints = new Vector2[] { new(182, 512), new(555, 180), new(290, 5) },
                LargeBillboards = true,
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

        // Dunehammer: a rally-cross loop on the edge of the Shangri-La dune sea (plans/offroad-course.md).
        // Start/finish at the outpost on the south side, then the T1 berm, the Hammer crest, gravel switchbacks down
        // into the basin, the methane ford, the ice pan, the canyon chicane, the hairpin climb, the gully jump, the
        // dune whoops and the final berm. Heights and surfaces come from DunehammerTerrain.
        private static GroundLayout Dunehammer()
        {
            Vector2[] plan =
            {
                new(160, -420), new(40, -425), new(-90, -420), new(-200, -390), new(-248, -310), new(-252, -210),
                new(-248, -110), new(-290, -30), new(-360, 30), new(-300, 100), new(-370, 160), new(-330, 240),
                new(-250, 280), new(-140, 330), new(-20, 390), new(80, 380), new(130, 410), new(190, 370),
                new(290, 400), new(350, 340), new(305, 280), new(300, 190), new(310, 100), new(330, 0),
                new(330, -120), new(320, -240), new(290, -340), new(230, -410)
            };
            var points = new Vector3[plan.Length];
            for (int i = 0; i < plan.Length; i++)
                points[i] = new Vector3(plan[i].x, 0f, plan[i].y);
            return new GroundLayout
            {
                Index = GroundCourse.DunehammerIndex,
                Name = "Dunehammer",
                Description = "Rally-cross on Titan: dirt, gravel, ice and a methane ford, with jumps and whoops.",
                Offroad = true,
                Closed = true,
                RoadHalf = 6.5f,
                Points = points,
                Bank = new float[points.Length],
                Middle = Vector3.zero,
                Markers = new[] { 27f, 330f, 735f, 960f, 1250f, 1585f, 1870f, 2200f, 2480f }
            };
        }
    }
}
