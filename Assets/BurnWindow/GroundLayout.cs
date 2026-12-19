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
        // An offroad course's features, terrain and dressing.
        internal OffroadPlan Plan { get; private set; }
        // Names the course in saved records.
        internal string Key { get; private set; }

        private static GroundLayout[] layouts;
        private static GroundLayout[] Layouts => layouts ??= new[]
        {
            GrandPrix(), RingwardDome(), Dunehammer(),
            OffroadCourse(GroundCourse.SelkDropIndex, "Selk Drop", "Point to point: off Selk crater's rim, down gravel switchbacks to the ice floor.",
                false, OffroadPlan.SelkDrop(), new Vector2[]
                {
                    new(430, 390), new(330, 405), new(220, 400), new(120, 370), new(40, 320), new(0, 260), new(60, 225),
                    new(140, 210), new(175, 175), new(130, 140), new(30, 130), new(-70, 120), new(-105, 85), new(-60, 50),
                    new(40, 35), new(110, 0), new(90, -45), new(0, -60), new(-110, -60), new(-210, -90), new(-290, -160),
                    new(-320, -250), new(-290, -330), new(-200, -380), new(-80, -400), new(40, -400), new(160, -380),
                    new(260, -340), new(330, -290)
                }),
            OffroadCourse(GroundCourse.LigeiaKnotIndex, "Ligeia Knot", "A small figure-8 on the Ligeia shore: two bermed loops and a level crossing.",
                true, OffroadPlan.LigeiaKnot(), new Vector2[]
                {
                    new(-98, -85), new(-180, -120), new(-236, -85), new(-255, 0), new(-236, 85), new(-180, 120), new(-98, 85),
                    new(0, 0), new(98, -85), new(180, -120), new(236, -85), new(255, 0), new(236, 85), new(180, 120),
                    new(98, 85), new(0, 0)
                }),
            OffroadCourse(GroundCourse.HoteiRingIndex, "Hotei Ring", "A long circuit across the Hotei flow field: ice, a canyon chicane and two jumps.",
                true, OffroadPlan.HoteiRing(), new Vector2[]
                {
                    new(-330, -490), new(-120, -505), new(100, -495), new(270, -470), new(365, -430), new(395, -375),
                    new(360, -330), new(280, -330), new(170, -320), new(60, -280), new(-10, -200), new(-30, -110),
                    new(20, -30), new(120, 10), new(250, 15), new(380, 40), new(480, 95), new(535, 200), new(515, 320),
                    new(430, 395), new(310, 425), new(190, 410), new(70, 430), new(-60, 470), new(-200, 460),
                    new(-290, 400), new(-270, 320), new(-330, 240), new(-300, 150), new(-370, 50), new(-440, -60),
                    new(-480, -200), new(-470, -340), new(-420, -450)
                }),
            OffroadCourse(GroundCourse.XanaduTraverseIndex, "Xanadu Traverse", "Point to point over the Xanadu highlands: canyon climb, plateau, jump and ford.",
                false, OffroadPlan.XanaduTraverse(), new Vector2[]
                {
                    new(-660, -560), new(-500, -565), new(-350, -530), new(-245, -445), new(-205, -335), new(-255, -230),
                    new(-205, -125), new(-90, -85), new(30, -125), new(150, -200), new(290, -280), new(440, -290),
                    new(545, -210), new(560, -90), new(480, 5), new(350, 30), new(290, 110), new(205, 180), new(85, 205),
                    new(-35, 255), new(-95, 355), new(-40, 450), new(80, 485), new(220, 465), new(360, 405), new(480, 345),
                    new(580, 385), new(630, 480), new(610, 590)
                }),
            OffroadCourse(GroundCourse.BeletCrossingIndex, "Belet Crossing", "The long point to point across the Belet dune sea: crests, jumps, ice and a canyon pass.",
                false, OffroadPlan.BeletCrossing(), new Vector2[]
                {
                    new(-950, -900), new(-750, -930), new(-550, -930), new(-350, -900), new(-180, -840), new(-60, -740),
                    new(40, -620), new(180, -560), new(350, -560), new(520, -600), new(700, -640), new(860, -600),
                    new(960, -480), new(960, -330), new(870, -220), new(720, -170), new(540, -150), new(360, -140),
                    new(180, -100), new(20, -40), new(-140, -20), new(-300, -60), new(-470, -110), new(-640, -110),
                    new(-800, -40), new(-900, 80), new(-920, 230), new(-850, 370), new(-720, 450), new(-560, 470),
                    new(-390, 450), new(-220, 470), new(-80, 540), new(40, 640), new(190, 700), new(370, 720),
                    new(550, 700), new(720, 640), new(860, 580), new(960, 660), new(1000, 800)
                })
        };

        internal static int Count => Layouts.Length;

        internal const int DefaultIndex = GroundCourse.RingwardDomeIndex;

        // The next course the menus offer, stepping by direction (1 or -1) from index.
        internal static int Step(int index, int direction) =>
            ((Valid(index) + direction) % Layouts.Length + Layouts.Length) % Layouts.Length;

        // A saved course index from before the old courses were removed falls back to the default.
        internal static int Valid(int index) => index >= 0 && index < Layouts.Length ? index : DefaultIndex;
        internal static GroundLayout Get(int index) => Layouts[Valid(index)];

        // Records keep their id when the gates move: ghost splits are worked out from the replay at the current gates.
        internal string RecordId(bool motorcycle, int laps) => $"{Key}-{(motorcycle ? "mr12" : "stock")}-{laps}lap-v1";

        // An offroad course built from its plan: the route through the plan points, timing at the plan's zone gates.
        private static GroundLayout OffroadCourse(int index, string name, string description, bool closed, OffroadPlan plan, Vector2[] plan2D)
        {
            var points = new Vector3[plan2D.Length];
            for (int i = 0; i < plan2D.Length; i++)
                points[i] = new Vector3(plan2D[i].x, 0f, plan2D[i].y);
            return new GroundLayout
            {
                Index = index,
                Key = plan.Key,
                Name = name,
                Description = description,
                Offroad = true,
                Closed = closed,
                RoadHalf = 6.5f,
                Points = points,
                Bank = new float[points.Length],
                Middle = Vector3.zero,
                Markers = plan.Markers,
                Plan = plan
            };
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
                Key = "ringward-dome",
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
                Key = "kraken-grand-prix",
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

        // Dunehammer: a rally-cross loop on the edge of the Shangri-La dune sea (plans/offroad-course.md); its
        // features are in OffroadPlan.Dunehammer.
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
                Key = "dunehammer",
                Name = "Dunehammer",
                Description = "Rally-cross on Titan: dirt, gravel, ice and a methane ford, with jumps and whoops.",
                Offroad = true,
                Closed = true,
                RoadHalf = 6.5f,
                Points = points,
                Bank = new float[points.Length],
                Middle = Vector3.zero,
                Markers = OffroadPlan.Dunehammer().Markers,
                Plan = OffroadPlan.Dunehammer()
            };
        }
    }
}
