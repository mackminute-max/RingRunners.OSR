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
        // Timing marker stations, when the course places its own (clear of jumps); otherwise spread evenly. The traced
        // circuits list their split-gate zones here: the start line, then the end of each zone (plans/split-gates.md).
        internal float[] Markers { get; private set; }
        // Enclosed venues: a roofed hall over the whole circuit, or bored tunnels out of a cavern pit straight.
        internal bool Hall { get; private set; }
        internal bool Tunnel { get; private set; }
        internal bool Enclosed => Hall || Tunnel;
        // Spline samples between two layout points.
        internal int Samples { get; private set; } = 40;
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
                }),
            LigeiaStrand(), PungaRing(), XanaduHall(), HoteiFoundry(), SotraBore(), MenrvaDeep()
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

        // The Grand Prix circuits traced from layout drawings (tools/track_layouts.py): flat, run in the drawn direction,
        // points every 10 m (16 samples each) starting on the line, hairpins eased to about 18 m radius.
        private static GroundLayout Traced(int index, string name, string slug, string description, Vector3 middle, float[] zones,
            System.Action<GroundLayout> venue, Vector2[] plan)
        {
            var points = new Vector3[plan.Length];
            for (int i = 0; i < plan.Length; i++)
                points[i] = new Vector3(plan[i].x, 0f, plan[i].y);
            var layout = new GroundLayout
            {
                Index = index,
                Name = name,
                Key = slug,
                Description = description,
                Closed = true,
                RoadHalf = 8f,
                Points = points,
                Bank = new float[points.Length],
                Middle = middle,
                // Each zone ends at a split arch (plans/split-gates.md); zones lists the stations where they start.
                SplitPoints = Along(plan, zones),
                LargeBillboards = true,
                Samples = 16
            };
            venue(layout);
            return layout;
        }

        // The plan points at the given distances along a closed plan line, after the first (start/finish).
        private static Vector2[] Along(Vector2[] plan, float[] stations)
        {
            var result = new Vector2[stations.Length - 1];
            float walked = 0f;
            int k = 1;
            for (int i = 0; i < plan.Length && k < stations.Length; i++)
            {
                Vector2 a = plan[i], b = plan[(i + 1) % plan.Length];
                float step = Vector2.Distance(a, b);
                while (k < stations.Length && stations[k] <= walked + step)
                {
                    result[k - 1] = Vector2.Lerp(a, b, (stations[k] - walked) / Mathf.Max(.01f, step));
                    k++;
                }
                walked += step;
            }
            return result;
        }

        private static GroundLayout LigeiaStrand() => Traced(GroundCourse.LigeiaStrandIndex, "Ligeia Strand", "ligeia-strand",
            "A long, narrow street circuit along the Ligeia shore under a walled dome: fast sweepers and a hairpin at each end.",
            new Vector3(-76f, 0f, 626f), new[] { 27f, 540f, 1301f, 2904f, 3892f }, layout => { layout.Dome = true; layout.DomeWall = true; }, new Vector2[]
            {
                new(0.0f, 0.0f), new(-2.0f, 9.8f), new(-3.9f, 19.6f), new(-5.9f, 29.4f), new(-7.8f, 39.3f), new(-9.8f, 49.1f), new(-11.8f, 58.9f), new(-13.7f, 68.7f), new(-15.6f, 78.5f), new(-17.6f, 88.3f),
                new(-19.5f, 98.2f), new(-21.5f, 108.0f), new(-23.5f, 117.8f), new(-25.5f, 127.6f), new(-27.5f, 137.4f), new(-29.5f, 147.2f), new(-31.6f, 157.0f), new(-33.7f, 166.8f), new(-35.7f, 176.6f), new(-37.9f, 186.4f),
                new(-40.1f, 196.1f), new(-42.2f, 205.9f), new(-44.4f, 215.7f), new(-46.6f, 225.4f), new(-48.8f, 235.2f), new(-51.1f, 244.9f), new(-53.3f, 254.7f), new(-55.6f, 264.4f), new(-57.8f, 274.2f), new(-59.9f, 284.0f),
                new(-61.9f, 293.8f), new(-63.8f, 303.6f), new(-65.9f, 313.4f), new(-68.0f, 323.2f), new(-70.2f, 332.9f), new(-72.4f, 342.7f), new(-74.2f, 352.6f), new(-75.6f, 362.5f), new(-76.9f, 372.4f), new(-78.9f, 382.2f),
                new(-81.8f, 391.8f), new(-85.7f, 401.0f), new(-89.4f, 410.3f), new(-92.4f, 419.8f), new(-93.8f, 429.7f), new(-93.5f, 439.7f), new(-92.3f, 449.6f), new(-90.7f, 459.5f), new(-88.9f, 469.4f), new(-87.1f, 479.2f),
                new(-85.4f, 489.1f), new(-84.0f, 499.0f), new(-83.1f, 508.9f), new(-82.7f, 518.9f), new(-82.6f, 529.0f), new(-83.0f, 539.0f), new(-83.5f, 549.0f), new(-83.7f, 559.0f), new(-83.7f, 569.0f), new(-83.4f, 579.0f),
                new(-82.9f, 589.0f), new(-82.3f, 599.0f), new(-81.6f, 608.9f), new(-80.9f, 618.9f), new(-80.2f, 628.9f), new(-79.6f, 638.9f), new(-79.0f, 648.9f), new(-78.5f, 658.9f), new(-78.0f, 668.9f), new(-77.2f, 678.9f),
                new(-76.2f, 688.8f), new(-75.4f, 698.8f), new(-75.7f, 708.8f), new(-78.4f, 718.3f), new(-84.4f, 726.2f), new(-92.7f, 731.7f), new(-102.0f, 735.4f), new(-111.4f, 738.7f), new(-120.6f, 742.7f), new(-129.1f, 747.9f),
                new(-136.2f, 754.9f), new(-140.8f, 763.7f), new(-142.4f, 773.5f), new(-142.1f, 783.5f), new(-140.9f, 793.5f), new(-139.7f, 803.4f), new(-138.8f, 813.4f), new(-138.1f, 823.3f), new(-137.5f, 833.3f), new(-136.9f, 843.3f),
                new(-136.0f, 853.3f), new(-134.8f, 863.2f), new(-133.1f, 873.1f), new(-130.8f, 882.8f), new(-128.0f, 892.4f), new(-125.0f, 902.0f), new(-122.2f, 911.6f), new(-119.7f, 921.3f), new(-117.5f, 931.0f), new(-115.5f, 940.8f),
                new(-113.5f, 950.7f), new(-111.7f, 960.5f), new(-110.5f, 970.4f), new(-110.9f, 980.4f), new(-114.8f, 989.5f), new(-122.0f, 996.4f), new(-130.3f, 1002.0f), new(-138.0f, 1008.3f), new(-143.5f, 1016.6f), new(-145.6f, 1026.4f),
                new(-145.9f, 1036.3f), new(-145.4f, 1046.3f), new(-144.7f, 1056.3f), new(-144.1f, 1066.3f), new(-143.6f, 1076.3f), new(-143.2f, 1086.3f), new(-142.5f, 1096.3f), new(-140.6f, 1106.1f), new(-136.9f, 1115.3f), new(-130.8f, 1123.2f),
                new(-122.6f, 1128.9f), new(-113.4f, 1132.6f), new(-103.7f, 1135.1f), new(-93.9f, 1137.4f), new(-84.5f, 1140.7f), new(-76.1f, 1146.0f), new(-69.1f, 1153.2f), new(-63.4f, 1161.4f), new(-58.6f, 1170.1f), new(-54.0f, 1179.0f),
                new(-49.5f, 1188.0f), new(-45.0f, 1196.9f), new(-40.5f, 1205.9f), new(-36.2f, 1214.9f), new(-31.9f, 1223.9f), new(-27.9f, 1233.1f), new(-23.9f, 1242.3f), new(-20.1f, 1251.6f), new(-16.5f, 1260.9f), new(-13.0f, 1270.3f),
                new(-9.6f, 1279.7f), new(-6.4f, 1289.2f), new(-3.2f, 1298.6f), new(-0.0f, 1308.1f), new(3.0f, 1317.7f), new(6.0f, 1327.2f), new(8.8f, 1336.8f), new(11.5f, 1346.5f), new(14.2f, 1356.1f), new(16.6f, 1365.8f),
                new(18.8f, 1375.6f), new(20.9f, 1385.4f), new(22.9f, 1395.2f), new(24.7f, 1405.0f), new(26.4f, 1414.9f), new(27.9f, 1424.8f), new(29.4f, 1434.7f), new(30.7f, 1444.6f), new(32.0f, 1454.5f), new(33.1f, 1464.5f),
                new(34.1f, 1474.4f), new(35.0f, 1484.4f), new(35.7f, 1494.4f), new(36.3f, 1504.4f), new(36.8f, 1514.4f), new(37.2f, 1524.4f), new(37.3f, 1534.4f), new(37.4f, 1544.4f), new(37.2f, 1554.4f), new(36.8f, 1564.4f),
                new(36.2f, 1574.4f), new(35.5f, 1584.4f), new(34.3f, 1594.3f), new(32.7f, 1604.2f), new(30.8f, 1614.0f), new(28.2f, 1623.7f), new(24.9f, 1633.1f), new(20.5f, 1642.1f), new(14.6f, 1650.1f), new(7.0f, 1656.6f),
                new(-2.0f, 1660.8f), new(-11.8f, 1662.6f), new(-21.8f, 1662.3f), new(-31.6f, 1660.3f), new(-40.8f, 1656.6f), new(-49.1f, 1651.0f), new(-56.1f, 1643.9f), new(-61.7f, 1635.6f), new(-66.0f, 1626.6f), new(-69.0f, 1617.0f),
                new(-70.9f, 1607.2f), new(-71.6f, 1597.2f), new(-70.6f, 1587.3f), new(-68.4f, 1577.6f), new(-65.1f, 1568.1f), new(-61.1f, 1558.9f), new(-56.9f, 1549.9f), new(-52.6f, 1540.8f), new(-48.4f, 1531.7f), new(-44.7f, 1522.4f),
                new(-41.3f, 1513.0f), new(-38.4f, 1503.4f), new(-35.8f, 1493.8f), new(-33.4f, 1484.0f), new(-31.6f, 1474.2f), new(-30.2f, 1464.3f), new(-29.2f, 1454.3f), new(-28.6f, 1444.4f), new(-28.5f, 1434.3f), new(-29.1f, 1424.4f),
                new(-30.6f, 1414.5f), new(-32.9f, 1404.7f), new(-36.1f, 1395.3f), new(-40.1f, 1386.1f), new(-44.5f, 1377.1f), new(-49.3f, 1368.3f), new(-54.2f, 1359.6f), new(-59.3f, 1351.0f), new(-64.3f, 1342.3f), new(-69.3f, 1333.6f),
                new(-74.2f, 1324.9f), new(-78.8f, 1316.0f), new(-83.0f, 1307.0f), new(-86.7f, 1297.7f), new(-89.7f, 1288.1f), new(-92.1f, 1278.4f), new(-94.1f, 1268.6f), new(-96.0f, 1258.8f), new(-98.3f, 1249.0f), new(-101.5f, 1239.5f),
                new(-106.2f, 1230.8f), new(-112.8f, 1223.2f), new(-120.9f, 1217.4f), new(-129.7f, 1212.7f), new(-138.8f, 1208.6f), new(-148.0f, 1204.7f), new(-157.2f, 1200.6f), new(-166.2f, 1196.2f), new(-174.9f, 1191.4f), new(-183.3f, 1185.9f),
                new(-191.0f, 1179.6f), new(-197.8f, 1172.2f), new(-203.4f, 1163.9f), new(-207.5f, 1154.8f), new(-210.1f, 1145.2f), new(-211.6f, 1135.3f), new(-212.2f, 1125.3f), new(-212.4f, 1115.3f), new(-211.9f, 1105.3f), new(-211.0f, 1095.3f),
                new(-209.4f, 1085.4f), new(-207.4f, 1075.6f), new(-204.9f, 1066.0f), new(-202.1f, 1056.3f), new(-199.0f, 1046.8f), new(-195.9f, 1037.3f), new(-192.7f, 1027.8f), new(-189.4f, 1018.4f), new(-186.0f, 1008.9f), new(-182.3f, 999.6f),
                new(-178.1f, 990.6f), new(-173.4f, 981.7f), new(-168.8f, 972.9f), new(-164.5f, 963.8f), new(-161.6f, 954.3f), new(-159.9f, 944.4f), new(-159.5f, 934.4f), new(-159.9f, 924.4f), new(-160.8f, 914.4f), new(-162.0f, 904.5f),
                new(-163.4f, 894.6f), new(-165.3f, 884.8f), new(-167.6f, 875.0f), new(-170.3f, 865.4f), new(-173.2f, 855.8f), new(-176.2f, 846.3f), new(-179.2f, 836.7f), new(-182.1f, 827.2f), new(-184.7f, 817.5f), new(-186.8f, 807.7f),
                new(-187.9f, 797.8f), new(-187.6f, 787.8f), new(-185.9f, 777.9f), new(-183.2f, 768.3f), new(-180.2f, 758.8f), new(-177.6f, 749.1f), new(-175.5f, 739.3f), new(-173.3f, 729.5f), new(-170.7f, 719.9f), new(-167.6f, 710.4f),
                new(-164.1f, 701.0f), new(-160.4f, 691.7f), new(-156.7f, 682.4f), new(-153.0f, 673.1f), new(-149.3f, 663.8f), new(-145.7f, 654.4f), new(-142.3f, 645.1f), new(-138.9f, 635.6f), new(-135.7f, 626.1f), new(-132.9f, 616.5f),
                new(-130.5f, 606.8f), new(-128.4f, 597.0f), new(-126.9f, 587.1f), new(-125.8f, 577.2f), new(-125.1f, 567.2f), new(-124.8f, 557.2f), new(-124.8f, 547.2f), new(-125.0f, 537.2f), new(-125.6f, 527.2f), new(-126.3f, 517.2f),
                new(-127.1f, 507.2f), new(-128.1f, 497.3f), new(-129.2f, 487.3f), new(-130.9f, 477.5f), new(-133.2f, 467.7f), new(-136.3f, 458.2f), new(-140.2f, 449.0f), new(-144.2f, 439.9f), new(-148.0f, 430.6f), new(-150.7f, 420.9f),
                new(-150.7f, 411.0f), new(-147.6f, 401.6f), new(-141.9f, 393.4f), new(-134.9f, 386.3f), new(-127.5f, 379.5f), new(-120.8f, 372.1f), new(-115.3f, 363.8f), new(-111.0f, 354.7f), new(-107.9f, 345.2f), new(-105.4f, 335.5f),
                new(-103.2f, 325.8f), new(-101.0f, 316.0f), new(-98.9f, 306.2f), new(-96.9f, 296.4f), new(-95.1f, 286.6f), new(-93.7f, 276.7f), new(-92.9f, 266.7f), new(-92.8f, 256.7f), new(-93.7f, 246.7f), new(-95.7f, 236.9f),
                new(-98.9f, 227.5f), new(-103.1f, 218.4f), new(-108.2f, 209.8f), new(-113.9f, 201.6f), new(-120.2f, 193.8f), new(-126.7f, 186.2f), new(-133.3f, 178.7f), new(-139.9f, 171.1f), new(-146.4f, 163.5f), new(-152.7f, 155.7f),
                new(-158.9f, 147.9f), new(-165.0f, 139.9f), new(-170.9f, 131.9f), new(-176.9f, 123.9f), new(-182.7f, 115.7f), new(-188.3f, 107.4f), new(-193.3f, 98.8f), new(-197.6f, 89.7f), new(-201.2f, 80.4f), new(-204.1f, 70.8f),
                new(-206.2f, 61.0f), new(-207.9f, 51.2f), new(-209.1f, 41.2f), new(-210.2f, 31.3f), new(-210.9f, 21.3f), new(-211.6f, 11.3f), new(-212.3f, 1.3f), new(-212.8f, -8.7f), new(-213.1f, -18.7f), new(-212.8f, -28.7f),
                new(-211.8f, -38.6f), new(-210.3f, -48.5f), new(-208.3f, -58.3f), new(-206.1f, -68.1f), new(-203.8f, -77.8f), new(-201.3f, -87.5f), new(-198.8f, -97.2f), new(-196.3f, -106.9f), new(-193.5f, -116.5f), new(-190.6f, -126.1f),
                new(-187.7f, -135.7f), new(-184.5f, -145.2f), new(-181.0f, -154.6f), new(-177.4f, -163.9f), new(-173.4f, -173.0f), new(-169.0f, -182.1f), new(-164.3f, -190.9f), new(-159.2f, -199.5f), new(-153.8f, -207.9f), new(-148.3f, -216.2f),
                new(-142.4f, -224.4f), new(-136.5f, -232.5f), new(-130.5f, -240.4f), new(-124.3f, -248.3f), new(-118.2f, -256.3f), new(-112.1f, -264.2f), new(-106.0f, -272.1f), new(-99.9f, -280.1f), new(-93.8f, -288.0f), new(-87.7f, -295.9f),
                new(-81.5f, -303.8f), new(-75.2f, -311.6f), new(-68.9f, -319.3f), new(-62.5f, -327.0f), new(-56.1f, -334.7f), new(-49.7f, -342.4f), new(-43.1f, -350.0f), new(-36.6f, -357.6f), new(-30.0f, -365.1f), new(-23.7f, -372.8f),
                new(-17.4f, -380.6f), new(-11.2f, -388.5f), new(-4.8f, -396.2f), new(2.5f, -403.0f), new(10.9f, -408.4f), new(20.4f, -411.1f), new(30.4f, -410.2f), new(39.6f, -406.6f), new(47.8f, -401.0f), new(54.5f, -393.5f),
                new(58.9f, -384.6f), new(61.2f, -374.9f), new(61.8f, -364.9f), new(61.3f, -354.9f), new(60.1f, -345.0f), new(58.8f, -335.0f), new(57.5f, -325.1f), new(56.3f, -315.2f), new(55.1f, -305.2f), new(53.8f, -295.3f),
                new(52.5f, -285.4f), new(51.2f, -275.5f), new(49.7f, -265.6f), new(48.2f, -255.7f), new(46.7f, -245.8f), new(45.1f, -235.9f), new(43.5f, -226.0f), new(41.9f, -216.1f), new(40.2f, -206.3f), new(38.6f, -196.4f),
                new(36.8f, -186.6f), new(35.1f, -176.7f), new(33.4f, -166.8f), new(31.6f, -157.0f), new(29.8f, -147.1f), new(27.9f, -137.3f), new(26.0f, -127.5f), new(24.0f, -117.7f), new(22.1f, -107.9f), new(20.0f, -98.1f),
                new(18.1f, -88.2f), new(16.1f, -78.4f), new(14.0f, -68.6f), new(12.0f, -58.8f), new(10.1f, -49.0f), new(8.0f, -39.2f), new(6.0f, -29.4f), new(4.0f, -19.6f), new(2.0f, -9.8f),
            });

        private static GroundLayout PungaRing() => Traced(GroundCourse.PungaRingIndex, "Punga Ring", "punga-ring",
            "A tight infield loop inside a fast outer ring, under a ribbed pressure dome.",
            new Vector3(201f, 0f, -60f), new[] { 27f, 984f, 2097f, 2914f }, layout => { layout.Dome = true; }, new Vector2[]
            {
                new(0.0f, 0.0f), new(1.5f, -9.9f), new(2.9f, -19.8f), new(4.4f, -29.7f), new(5.9f, -39.6f), new(7.5f, -49.4f), new(8.9f, -59.3f), new(10.5f, -69.2f), new(12.0f, -79.1f), new(13.6f, -89.0f),
                new(15.2f, -98.8f), new(16.8f, -108.7f), new(18.4f, -118.6f), new(20.1f, -128.4f), new(21.8f, -138.3f), new(23.5f, -148.1f), new(25.2f, -158.0f), new(27.1f, -167.8f), new(29.3f, -177.5f), new(31.8f, -187.2f),
                new(34.8f, -196.8f), new(38.5f, -206.0f), new(42.8f, -215.1f), new(47.8f, -223.7f), new(53.5f, -231.9f), new(60.1f, -239.4f), new(67.5f, -246.1f), new(76.0f, -251.4f), new(85.5f, -254.3f), new(95.4f, -253.4f),
                new(104.4f, -249.4f), new(111.9f, -242.8f), new(117.4f, -234.5f), new(120.4f, -225.0f), new(121.6f, -215.1f), new(121.5f, -205.1f), new(120.7f, -195.1f), new(119.6f, -185.2f), new(118.3f, -175.3f), new(117.0f, -165.4f),
                new(115.6f, -155.5f), new(114.2f, -145.6f), new(112.9f, -135.7f), new(111.7f, -125.7f), new(110.7f, -115.8f), new(109.8f, -105.8f), new(109.2f, -95.8f), new(108.8f, -85.9f), new(108.4f, -75.9f), new(108.2f, -65.9f),
                new(108.0f, -55.9f), new(107.9f, -45.9f), new(107.9f, -35.9f), new(107.9f, -25.9f), new(108.1f, -15.9f), new(108.5f, -5.9f), new(109.1f, 4.1f), new(109.9f, 14.1f), new(111.0f, 24.0f), new(112.3f, 33.9f),
                new(113.9f, 43.8f), new(115.9f, 53.6f), new(118.3f, 63.3f), new(120.6f, 73.0f), new(122.7f, 82.8f), new(123.8f, 92.7f), new(123.6f, 102.7f), new(122.0f, 112.5f), new(119.2f, 122.1f), new(115.4f, 131.4f),
                new(110.7f, 140.2f), new(105.3f, 148.6f), new(99.1f, 156.5f), new(92.7f, 164.1f), new(86.7f, 172.1f), new(82.3f, 181.0f), new(80.6f, 190.8f), new(82.6f, 200.6f), new(87.0f, 209.5f), new(92.8f, 217.7f),
                new(99.2f, 225.3f), new(105.8f, 232.8f), new(112.7f, 240.1f), new(119.8f, 247.1f), new(127.5f, 253.5f), new(135.8f, 259.0f), new(144.8f, 263.4f), new(154.2f, 266.5f), new(164.0f, 268.6f), new(174.0f, 269.4f),
                new(184.0f, 269.2f), new(193.8f, 267.6f), new(203.0f, 263.9f), new(210.8f, 257.7f), new(216.8f, 249.7f), new(221.1f, 240.7f), new(224.0f, 231.2f), new(226.5f, 221.5f), new(228.8f, 211.8f), new(231.0f, 202.0f),
                new(233.1f, 192.2f), new(235.1f, 182.4f), new(237.2f, 172.7f), new(239.2f, 162.9f), new(241.1f, 153.1f), new(243.2f, 143.3f), new(245.3f, 133.5f), new(247.4f, 123.7f), new(249.6f, 114.0f), new(251.8f, 104.2f),
                new(253.9f, 94.4f), new(256.0f, 84.6f), new(258.0f, 74.9f), new(259.8f, 65.0f), new(261.2f, 55.1f), new(262.0f, 45.2f), new(261.6f, 35.2f), new(260.1f, 25.3f), new(257.7f, 15.6f), new(254.6f, 6.1f),
                new(251.1f, -3.3f), new(247.4f, -12.6f), new(243.6f, -21.8f), new(239.6f, -31.0f), new(235.2f, -39.9f), new(230.7f, -48.9f), new(226.3f, -57.8f), new(222.4f, -67.1f), new(220.1f, -76.8f), new(219.5f, -86.7f),
                new(220.6f, -96.6f), new(223.1f, -106.3f), new(226.6f, -115.7f), new(230.6f, -124.8f), new(234.8f, -133.9f), new(239.1f, -142.9f), new(243.2f, -152.1f), new(246.8f, -161.4f), new(249.6f, -171.0f), new(250.7f, -180.9f),
                new(249.6f, -190.8f), new(246.2f, -200.1f), new(241.0f, -208.7f), new(234.9f, -216.5f), new(228.1f, -223.9f), new(221.5f, -231.4f), new(215.5f, -239.4f), new(210.1f, -247.8f), new(205.5f, -256.7f), new(201.1f, -265.7f),
                new(197.0f, -274.8f), new(192.9f, -283.9f), new(188.8f, -293.0f), new(184.4f, -302.0f), new(178.9f, -310.3f), new(172.1f, -317.6f), new(164.0f, -323.5f), new(155.4f, -328.6f), new(146.7f, -333.6f), new(138.4f, -339.1f),
                new(130.6f, -345.4f), new(123.3f, -352.2f), new(116.4f, -359.4f), new(109.6f, -366.7f), new(102.8f, -374.1f), new(96.0f, -381.4f), new(89.3f, -388.8f), new(82.8f, -396.4f), new(77.0f, -404.6f), new(72.0f, -413.2f),
                new(67.8f, -422.3f), new(64.4f, -431.7f), new(61.8f, -441.3f), new(59.7f, -451.1f), new(57.9f, -460.9f), new(56.4f, -470.8f), new(55.3f, -480.8f), new(54.3f, -490.7f), new(53.5f, -500.7f), new(53.1f, -510.7f),
                new(53.0f, -520.7f), new(53.3f, -530.6f), new(54.1f, -540.6f), new(55.3f, -550.5f), new(57.2f, -560.4f), new(59.5f, -570.1f), new(62.5f, -579.6f), new(66.2f, -588.9f), new(71.1f, -597.6f), new(77.1f, -605.6f),
                new(84.1f, -612.7f), new(92.0f, -618.8f), new(100.5f, -624.1f), new(109.3f, -628.8f), new(118.4f, -633.0f), new(127.6f, -636.8f), new(137.1f, -640.0f), new(146.8f, -642.5f), new(156.6f, -644.1f), new(166.6f, -644.4f),
                new(176.5f, -642.9f), new(185.9f, -639.8f), new(194.9f, -635.3f), new(203.1f, -629.6f), new(210.4f, -622.8f), new(216.8f, -615.2f), new(222.2f, -606.7f), new(226.4f, -597.7f), new(229.8f, -588.3f), new(232.9f, -578.8f),
                new(235.9f, -569.3f), new(239.0f, -559.8f), new(242.1f, -550.2f), new(245.1f, -540.7f), new(248.1f, -531.2f), new(250.9f, -521.6f), new(253.8f, -512.0f), new(256.6f, -502.4f), new(259.4f, -492.8f), new(262.2f, -483.2f),
                new(264.9f, -473.6f), new(267.5f, -463.9f), new(270.1f, -454.3f), new(272.7f, -444.6f), new(275.3f, -435.0f), new(277.7f, -425.3f), new(280.2f, -415.6f), new(282.7f, -405.9f), new(285.2f, -396.2f), new(287.8f, -386.6f),
                new(290.3f, -376.9f), new(292.9f, -367.2f), new(295.5f, -357.6f), new(298.0f, -347.9f), new(300.5f, -338.2f), new(303.0f, -328.5f), new(305.5f, -318.8f), new(308.0f, -309.2f), new(310.5f, -299.5f), new(313.1f, -289.8f),
                new(315.7f, -280.2f), new(318.5f, -270.6f), new(321.3f, -261.0f), new(324.3f, -251.4f), new(327.3f, -241.9f), new(330.5f, -232.4f), new(333.8f, -223.0f), new(337.1f, -213.6f), new(340.6f, -204.2f), new(344.1f, -194.8f),
                new(347.6f, -185.5f), new(351.1f, -176.1f), new(354.7f, -166.7f), new(358.2f, -157.4f), new(361.7f, -148.0f), new(365.2f, -138.7f), new(368.6f, -129.3f), new(372.0f, -119.9f), new(375.4f, -110.5f), new(378.9f, -101.1f),
                new(382.3f, -91.7f), new(385.7f, -82.3f), new(388.9f, -72.8f), new(392.0f, -63.3f), new(394.9f, -53.7f), new(397.7f, -44.1f), new(400.3f, -34.5f), new(402.8f, -24.8f), new(405.1f, -15.1f), new(407.3f, -5.3f),
                new(409.3f, 4.5f), new(411.0f, 14.3f), new(412.5f, 24.2f), new(413.7f, 34.1f), new(414.7f, 44.1f), new(415.2f, 54.1f), new(415.6f, 64.1f), new(415.7f, 74.1f), new(415.5f, 84.1f), new(415.2f, 94.0f),
                new(414.6f, 104.0f), new(413.9f, 114.0f), new(412.9f, 123.9f), new(411.7f, 133.9f), new(410.3f, 143.8f), new(408.5f, 153.6f), new(406.5f, 163.4f), new(404.2f, 173.1f), new(401.3f, 182.7f), new(398.0f, 192.1f),
                new(394.2f, 201.4f), new(390.1f, 210.5f), new(385.8f, 219.5f), new(381.4f, 228.5f), new(376.9f, 237.4f), new(372.3f, 246.3f), new(367.7f, 255.2f), new(362.9f, 264.0f), new(358.1f, 272.7f), new(353.2f, 281.4f),
                new(348.3f, 290.2f), new(343.4f, 298.9f), new(338.5f, 307.6f), new(333.4f, 316.2f), new(328.4f, 324.8f), new(323.3f, 333.4f), new(318.2f, 342.1f), new(313.1f, 350.6f), new(307.9f, 359.2f), new(302.8f, 367.8f),
                new(297.8f, 376.4f), new(292.8f, 385.1f), new(288.0f, 393.9f), new(283.3f, 402.7f), new(278.6f, 411.5f), new(273.7f, 420.3f), new(268.9f, 429.0f), new(263.8f, 437.6f), new(258.5f, 446.1f), new(252.8f, 454.3f),
                new(246.7f, 462.2f), new(240.2f, 469.8f), new(233.2f, 477.0f), new(225.9f, 483.8f), new(218.3f, 490.2f), new(210.5f, 496.6f), new(202.8f, 503.0f), new(195.1f, 509.3f), new(187.1f, 515.3f), new(178.5f, 520.4f),
                new(169.0f, 523.4f), new(159.1f, 523.3f), new(149.5f, 520.5f), new(140.6f, 516.0f), new(132.2f, 510.7f), new(124.0f, 504.9f), new(115.8f, 499.2f), new(107.7f, 493.4f), new(99.7f, 487.4f), new(91.9f, 481.1f),
                new(84.5f, 474.4f), new(77.5f, 467.3f), new(70.9f, 459.8f), new(64.7f, 451.9f), new(58.8f, 443.8f), new(53.2f, 435.5f), new(47.8f, 427.1f), new(42.4f, 418.7f), new(37.2f, 410.1f), new(32.1f, 401.5f),
                new(27.3f, 392.8f), new(22.8f, 383.9f), new(18.6f, 374.8f), new(14.7f, 365.6f), new(11.1f, 356.3f), new(7.7f, 346.8f), new(4.7f, 337.3f), new(1.9f, 327.7f), new(-0.6f, 318.0f), new(-2.8f, 308.3f),
                new(-4.7f, 298.5f), new(-6.4f, 288.6f), new(-7.9f, 278.7f), new(-9.2f, 268.8f), new(-10.3f, 258.9f), new(-11.3f, 248.9f), new(-12.2f, 239.0f), new(-12.9f, 229.0f), new(-13.5f, 219.0f), new(-13.9f, 209.0f),
                new(-14.0f, 199.0f), new(-14.2f, 189.0f), new(-14.2f, 179.0f), new(-14.2f, 169.0f), new(-14.2f, 159.0f), new(-14.2f, 149.0f), new(-14.3f, 139.0f), new(-14.2f, 129.0f), new(-14.0f, 119.1f), new(-13.8f, 109.1f),
                new(-13.2f, 99.1f), new(-12.4f, 89.1f), new(-11.5f, 79.2f), new(-10.2f, 69.2f), new(-9.0f, 59.3f), new(-7.6f, 49.4f), new(-6.1f, 39.5f), new(-4.5f, 29.7f), new(-3.0f, 19.8f), new(-1.5f, 9.9f),
            });

        private static GroundLayout XanaduHall() => Traced(GroundCourse.XanaduHallIndex, "Xanadu Hall", "xanadu-hall",
            "A climbing first corner, a snaking esses section and a long back straight, all under one roof.",
            new Vector3(-133f, 0f, -664f), new[] { 27f, 564f, 2053f, 3710f }, layout => { layout.Dome = true; layout.Hall = true; }, new Vector2[]
            {
                new(0.0f, 0.0f), new(-8.5f, -5.2f), new(-17.1f, -10.3f), new(-25.8f, -15.2f), new(-34.5f, -20.1f), new(-43.3f, -25.0f), new(-52.0f, -29.8f), new(-60.8f, -34.6f), new(-69.6f, -39.3f), new(-78.4f, -44.0f),
                new(-87.2f, -48.7f), new(-96.0f, -53.4f), new(-104.9f, -58.1f), new(-113.7f, -62.8f), new(-122.5f, -67.5f), new(-131.3f, -72.2f), new(-140.2f, -76.8f), new(-149.0f, -81.5f), new(-157.9f, -86.1f), new(-166.7f, -90.7f),
                new(-175.6f, -95.3f), new(-184.5f, -100.0f), new(-193.4f, -104.5f), new(-202.3f, -109.0f), new(-211.2f, -113.6f), new(-220.1f, -118.1f), new(-229.0f, -122.6f), new(-238.0f, -127.0f), new(-246.9f, -131.5f), new(-255.9f, -135.8f),
                new(-264.9f, -140.2f), new(-274.0f, -144.4f), new(-283.1f, -148.4f), new(-292.2f, -152.6f), new(-301.4f, -156.6f), new(-310.5f, -160.6f), new(-319.6f, -164.7f), new(-328.8f, -168.7f), new(-337.9f, -172.8f), new(-347.0f, -177.0f),
                new(-356.0f, -181.3f), new(-364.9f, -185.8f), new(-373.6f, -190.7f), new(-382.1f, -196.0f), new(-390.1f, -201.9f), new(-397.6f, -208.6f), new(-404.3f, -215.9f), new(-410.0f, -224.1f), new(-413.9f, -233.3f), new(-414.4f, -243.2f),
                new(-411.3f, -252.6f), new(-405.2f, -260.4f), new(-397.0f, -266.0f), new(-387.6f, -269.1f), new(-377.7f, -270.4f), new(-367.7f, -270.7f), new(-357.7f, -270.7f), new(-347.7f, -270.7f), new(-337.7f, -271.1f), new(-327.7f, -271.8f),
                new(-317.8f, -272.7f), new(-307.8f, -273.5f), new(-297.9f, -274.1f), new(-287.9f, -274.6f), new(-277.9f, -275.0f), new(-268.0f, -276.0f), new(-258.2f, -278.0f), new(-248.7f, -281.2f), new(-239.8f, -285.6f), new(-231.7f, -291.4f),
                new(-224.5f, -298.3f), new(-218.5f, -306.3f), new(-214.0f, -315.2f), new(-211.2f, -324.8f), new(-209.5f, -334.6f), new(-208.4f, -344.6f), new(-207.9f, -354.6f), new(-207.7f, -364.5f), new(-207.7f, -374.5f), new(-207.8f, -384.5f),
                new(-207.9f, -394.5f), new(-207.9f, -404.5f), new(-207.9f, -414.5f), new(-207.9f, -424.5f), new(-207.9f, -434.5f), new(-207.8f, -444.5f), new(-207.1f, -454.5f), new(-205.2f, -464.2f), new(-201.5f, -473.5f), new(-195.7f, -481.6f),
                new(-188.6f, -488.6f), new(-180.8f, -494.9f), new(-172.9f, -501.0f), new(-165.3f, -507.5f), new(-158.0f, -514.3f), new(-151.2f, -521.6f), new(-145.3f, -529.6f), new(-140.6f, -538.5f), new(-137.6f, -548.0f), new(-136.0f, -557.8f),
                new(-135.1f, -567.8f), new(-134.3f, -577.7f), new(-132.7f, -587.6f), new(-129.9f, -597.2f), new(-126.0f, -606.3f), new(-120.7f, -614.8f), new(-114.3f, -622.5f), new(-107.2f, -629.5f), new(-99.7f, -636.1f), new(-92.1f, -642.5f),
                new(-84.6f, -649.2f), new(-77.4f, -656.1f), new(-70.8f, -663.6f), new(-65.0f, -671.7f), new(-60.2f, -680.5f), new(-56.9f, -689.9f), new(-54.8f, -699.7f), new(-54.1f, -709.6f), new(-54.6f, -719.6f), new(-56.2f, -729.4f),
                new(-59.2f, -738.9f), new(-63.6f, -747.9f), new(-69.0f, -756.3f), new(-75.1f, -764.2f), new(-81.6f, -771.8f), new(-88.3f, -779.2f), new(-94.9f, -786.7f), new(-101.6f, -794.2f), new(-108.0f, -801.8f), new(-114.2f, -809.7f),
                new(-119.8f, -817.9f), new(-124.2f, -826.9f), new(-126.7f, -836.5f), new(-126.5f, -846.5f), new(-124.1f, -856.1f), new(-120.3f, -865.4f), new(-115.6f, -874.2f), new(-110.8f, -883.0f), new(-106.4f, -891.9f), new(-102.7f, -901.2f),
                new(-100.1f, -910.8f), new(-98.8f, -920.7f), new(-98.9f, -930.7f), new(-100.4f, -940.6f), new(-103.6f, -950.0f), new(-108.7f, -958.5f), new(-115.7f, -965.6f), new(-124.1f, -970.9f), new(-133.5f, -974.4f), new(-143.2f, -976.9f),
                new(-152.7f, -979.8f), new(-161.9f, -983.7f), new(-170.1f, -989.4f), new(-176.5f, -997.0f), new(-181.3f, -1005.7f), new(-184.5f, -1015.2f), new(-186.7f, -1024.9f), new(-188.3f, -1034.8f), new(-189.8f, -1044.7f), new(-191.3f, -1054.5f),
                new(-193.2f, -1064.4f), new(-195.1f, -1074.2f), new(-197.2f, -1084.0f), new(-199.2f, -1093.7f), new(-201.2f, -1103.5f), new(-202.9f, -1113.4f), new(-203.9f, -1123.3f), new(-203.9f, -1133.3f), new(-202.2f, -1143.1f), new(-199.2f, -1152.6f),
                new(-195.1f, -1161.7f), new(-190.6f, -1170.7f), new(-186.0f, -1179.5f), new(-181.4f, -1188.4f), new(-176.7f, -1197.2f), new(-172.0f, -1206.0f), new(-167.0f, -1214.7f), new(-162.0f, -1223.4f), new(-156.9f, -1232.0f), new(-151.8f, -1240.5f),
                new(-146.6f, -1249.1f), new(-141.4f, -1257.6f), new(-136.1f, -1266.1f), new(-130.9f, -1274.6f), new(-125.7f, -1283.1f), new(-120.6f, -1291.7f), new(-115.5f, -1300.3f), new(-110.6f, -1309.0f), new(-105.7f, -1317.7f), new(-100.7f, -1326.4f),
                new(-95.8f, -1335.1f), new(-90.7f, -1343.7f), new(-85.6f, -1352.3f), new(-80.3f, -1360.8f), new(-75.1f, -1369.3f), new(-69.6f, -1377.6f), new(-63.5f, -1385.5f), new(-56.2f, -1392.3f), new(-47.5f, -1397.1f), new(-37.7f, -1398.5f),
                new(-28.4f, -1395.3f), new(-21.6f, -1388.1f), new(-17.7f, -1379.0f), new(-15.9f, -1369.2f), new(-15.5f, -1359.2f), new(-15.4f, -1349.2f), new(-15.0f, -1339.2f), new(-14.2f, -1329.3f), new(-13.3f, -1319.3f), new(-12.2f, -1309.4f),
                new(-11.2f, -1299.5f), new(-10.1f, -1289.5f), new(-9.1f, -1279.6f), new(-8.1f, -1269.6f), new(-7.0f, -1259.7f), new(-6.0f, -1249.8f), new(-4.9f, -1239.8f), new(-3.9f, -1229.9f), new(-2.8f, -1220.0f), new(-1.6f, -1210.0f),
                new(-0.5f, -1200.1f), new(0.7f, -1190.2f), new(2.0f, -1180.3f), new(3.2f, -1170.4f), new(4.5f, -1160.4f), new(5.9f, -1150.6f), new(7.4f, -1140.7f), new(8.8f, -1130.8f), new(10.3f, -1120.9f), new(11.9f, -1111.0f),
                new(13.5f, -1101.2f), new(15.2f, -1091.3f), new(16.8f, -1081.5f), new(18.5f, -1071.6f), new(20.3f, -1061.8f), new(22.1f, -1051.9f), new(23.8f, -1042.1f), new(25.6f, -1032.3f), new(27.5f, -1022.5f), new(29.4f, -1012.7f),
                new(31.3f, -1002.8f), new(33.3f, -993.0f), new(35.2f, -983.2f), new(37.2f, -973.4f), new(39.3f, -963.7f), new(41.4f, -953.9f), new(43.4f, -944.1f), new(45.6f, -934.4f), new(47.9f, -924.6f), new(50.1f, -914.9f),
                new(52.4f, -905.2f), new(54.7f, -895.4f), new(57.0f, -885.7f), new(59.3f, -876.0f), new(61.7f, -866.3f), new(64.0f, -856.6f), new(66.4f, -846.9f), new(68.7f, -837.1f), new(71.0f, -827.4f), new(73.3f, -817.7f),
                new(75.6f, -808.0f), new(77.8f, -798.2f), new(80.1f, -788.5f), new(82.3f, -778.7f), new(84.4f, -769.0f), new(86.6f, -759.2f), new(88.7f, -749.5f), new(90.9f, -739.7f), new(93.1f, -730.0f), new(95.2f, -720.2f),
                new(97.4f, -710.5f), new(99.6f, -700.7f), new(101.8f, -691.0f), new(104.0f, -681.2f), new(106.3f, -671.5f), new(108.5f, -661.7f), new(110.8f, -652.0f), new(113.2f, -642.3f), new(115.6f, -632.6f), new(118.1f, -622.9f),
                new(120.8f, -613.3f), new(123.6f, -603.7f), new(126.5f, -594.2f), new(129.5f, -584.6f), new(132.5f, -575.1f), new(135.5f, -565.6f), new(138.6f, -556.1f), new(141.7f, -546.6f), new(144.8f, -537.1f), new(147.5f, -527.5f),
                new(149.2f, -517.6f), new(148.8f, -507.7f), new(144.3f, -498.9f), new(136.0f, -493.8f), new(126.2f, -492.7f), new(116.4f, -494.4f), new(106.8f, -497.4f), new(97.4f, -500.5f), new(87.8f, -503.4f), new(78.1f, -505.7f),
                new(68.3f, -507.8f), new(58.5f, -509.8f), new(48.7f, -511.7f), new(38.9f, -513.8f), new(29.2f, -516.0f), new(19.4f, -518.3f), new(9.6f, -520.0f), new(-0.4f, -520.0f), new(-9.4f, -516.2f), new(-15.3f, -508.4f),
                new(-16.8f, -498.6f), new(-14.3f, -489.1f), new(-8.7f, -480.9f), new(-0.8f, -474.9f), new(8.5f, -471.4f), new(18.4f, -470.3f), new(28.4f, -470.2f), new(38.4f, -470.3f), new(48.4f, -470.1f), new(58.3f, -469.1f),
                new(68.2f, -467.4f), new(77.9f, -465.1f), new(87.5f, -462.2f), new(96.6f, -458.1f), new(104.8f, -452.5f), new(111.5f, -445.1f), new(116.3f, -436.4f), new(119.2f, -426.9f), new(120.2f, -417.0f), new(119.1f, -407.1f),
                new(115.1f, -398.0f), new(108.0f, -391.1f), new(98.9f, -387.3f), new(89.0f, -386.3f), new(79.1f, -387.7f), new(69.5f, -390.4f), new(60.1f, -393.7f), new(50.6f, -397.0f), new(41.1f, -399.9f), new(31.4f, -402.5f),
                new(21.7f, -404.8f), new(11.9f, -406.8f), new(2.1f, -408.5f), new(-7.9f, -409.6f), new(-17.8f, -410.1f), new(-27.8f, -409.6f), new(-37.7f, -408.1f), new(-47.2f, -405.1f), new(-56.3f, -401.0f), new(-64.8f, -395.7f),
                new(-72.3f, -389.2f), new(-78.5f, -381.3f), new(-83.1f, -372.5f), new(-86.5f, -363.1f), new(-88.6f, -353.4f), new(-89.9f, -343.5f), new(-90.7f, -333.5f), new(-91.2f, -323.5f), new(-91.3f, -313.5f), new(-90.9f, -303.5f),
                new(-89.9f, -293.6f), new(-87.7f, -283.9f), new(-84.2f, -274.5f), new(-79.3f, -265.9f), new(-73.6f, -257.6f), new(-67.5f, -249.7f), new(-61.0f, -242.1f), new(-53.8f, -235.2f), new(-45.8f, -229.3f), new(-36.9f, -224.7f),
                new(-27.6f, -221.2f), new(-18.0f, -218.2f), new(-8.5f, -215.2f), new(0.9f, -211.8f), new(10.2f, -208.1f), new(19.4f, -204.2f), new(28.7f, -200.6f), new(38.1f, -197.3f), new(47.7f, -194.3f), new(57.3f, -191.7f),
                new(67.0f, -189.2f), new(76.7f, -186.7f), new(86.4f, -184.4f), new(96.1f, -182.2f), new(105.9f, -179.9f), new(115.5f, -177.4f), new(125.0f, -174.1f), new(133.2f, -168.6f), new(139.2f, -160.7f), new(142.1f, -151.3f),
                new(142.7f, -141.3f), new(142.2f, -131.3f), new(141.3f, -121.4f), new(140.3f, -111.4f), new(139.4f, -101.5f), new(138.7f, -91.5f), new(138.2f, -81.5f), new(138.0f, -71.5f), new(137.9f, -61.5f), new(138.0f, -51.6f),
                new(138.1f, -41.6f), new(138.2f, -31.6f), new(138.2f, -21.6f), new(138.3f, -11.6f), new(138.4f, -1.6f), new(138.6f, 8.4f), new(138.6f, 18.4f), new(138.3f, 28.4f), new(137.2f, 38.3f), new(135.0f, 48.0f),
                new(131.0f, 57.2f), new(124.4f, 64.6f), new(115.8f, 69.3f), new(106.0f, 71.0f), new(96.1f, 70.0f), new(86.6f, 66.8f), new(77.6f, 62.5f), new(69.0f, 57.4f), new(60.8f, 51.7f), new(52.8f, 45.7f),
                new(45.1f, 39.3f), new(37.7f, 32.6f), new(30.6f, 25.6f), new(23.5f, 18.6f), new(16.1f, 11.9f), new(8.2f, 5.7f),
            });

        private static GroundLayout HoteiFoundry() => Traced(GroundCourse.HoteiFoundryIndex, "Hotei Foundry", "hotei-foundry",
            "An old foundry hall: a flat-out back straight, a twisting infield and a tight loop to the line.",
            new Vector3(-150f, 0f, -98f), new[] { 27f, 1315f, 1977f, 2756f }, layout => { layout.Dome = true; layout.Hall = true; }, new Vector2[]
            {
                new(0.0f, 0.0f), new(-5.4f, -8.4f), new(-11.1f, -16.7f), new(-16.8f, -24.9f), new(-22.5f, -33.0f), new(-28.3f, -41.2f), new(-34.1f, -49.4f), new(-39.9f, -57.5f), new(-45.8f, -65.6f), new(-51.7f, -73.7f),
                new(-57.6f, -81.8f), new(-63.6f, -89.8f), new(-69.6f, -97.8f), new(-75.6f, -105.7f), new(-81.7f, -113.6f), new(-87.8f, -121.6f), new(-93.8f, -129.6f), new(-100.0f, -137.5f), new(-105.9f, -145.5f), new(-111.8f, -153.6f),
                new(-117.6f, -161.7f), new(-123.3f, -170.0f), new(-128.7f, -178.3f), new(-134.2f, -186.7f), new(-139.6f, -195.1f), new(-145.0f, -203.6f), new(-150.5f, -211.9f), new(-156.0f, -220.2f), new(-161.8f, -228.4f), new(-168.2f, -236.1f),
                new(-175.8f, -242.6f), new(-184.7f, -246.8f), new(-194.6f, -247.4f), new(-203.6f, -243.2f), new(-210.9f, -236.4f), new(-216.7f, -228.3f), new(-221.7f, -219.7f), new(-227.2f, -211.3f), new(-233.8f, -203.8f), new(-241.8f, -198.0f),
                new(-251.1f, -194.4f), new(-261.1f, -193.4f), new(-271.0f, -193.0f), new(-281.0f, -192.0f), new(-290.6f, -189.5f), new(-299.4f, -184.8f), new(-307.3f, -178.6f), new(-314.1f, -171.3f), new(-319.7f, -163.0f), new(-324.1f, -154.1f),
                new(-327.4f, -144.6f), new(-329.9f, -134.9f), new(-331.5f, -125.1f), new(-332.2f, -115.1f), new(-332.2f, -105.1f), new(-331.6f, -95.1f), new(-330.3f, -85.2f), new(-328.5f, -75.4f), new(-326.1f, -65.7f), new(-323.1f, -56.1f),
                new(-319.7f, -46.7f), new(-316.1f, -37.4f), new(-312.2f, -28.2f), new(-308.0f, -19.1f), new(-303.6f, -10.1f), new(-298.7f, -1.4f), new(-293.7f, 7.2f), new(-288.4f, 15.7f), new(-282.9f, 24.1f), new(-277.1f, 32.2f),
                new(-271.2f, 40.3f), new(-265.2f, 48.3f), new(-259.2f, 56.3f), new(-253.2f, 64.3f), new(-247.4f, 72.4f), new(-241.5f, 80.5f), new(-235.6f, 88.6f), new(-229.8f, 96.8f), new(-224.1f, 105.0f), new(-218.7f, 113.4f),
                new(-213.7f, 122.1f), new(-209.2f, 131.0f), new(-205.2f, 140.1f), new(-201.5f, 149.4f), new(-198.1f, 158.8f), new(-195.5f, 168.5f), new(-194.1f, 178.4f), new(-194.4f, 188.3f), new(-196.7f, 198.0f), new(-200.7f, 207.2f),
                new(-205.4f, 216.0f), new(-210.3f, 224.7f), new(-214.9f, 233.6f), new(-218.7f, 242.8f), new(-221.3f, 252.5f), new(-221.9f, 262.4f), new(-220.4f, 272.2f), new(-216.6f, 281.5f), new(-211.5f, 290.1f), new(-205.6f, 298.2f),
                new(-199.3f, 305.9f), new(-192.6f, 313.3f), new(-186.1f, 320.9f), new(-180.0f, 328.8f), new(-174.5f, 337.2f), new(-170.0f, 346.1f), new(-166.6f, 355.5f), new(-164.2f, 365.2f), new(-162.8f, 375.1f), new(-162.3f, 385.1f),
                new(-162.5f, 395.1f), new(-163.7f, 405.0f), new(-165.7f, 414.8f), new(-168.7f, 424.3f), new(-172.6f, 433.5f), new(-177.3f, 442.4f), new(-182.8f, 450.7f), new(-189.2f, 458.3f), new(-196.7f, 464.9f), new(-205.3f, 470.0f),
                new(-214.8f, 473.1f), new(-224.7f, 473.5f), new(-234.5f, 471.7f), new(-243.8f, 467.9f), new(-252.1f, 462.4f), new(-259.1f, 455.3f), new(-264.5f, 446.9f), new(-268.7f, 437.9f), new(-272.0f, 428.4f), new(-274.3f, 418.7f),
                new(-276.2f, 408.9f), new(-277.8f, 399.0f), new(-279.1f, 389.1f), new(-280.4f, 379.2f), new(-281.6f, 369.2f), new(-282.9f, 359.3f), new(-284.1f, 349.4f), new(-285.5f, 339.5f), new(-287.1f, 329.6f), new(-288.9f, 319.8f),
                new(-290.7f, 309.9f), new(-292.7f, 300.1f), new(-294.4f, 290.3f), new(-296.1f, 280.4f), new(-297.4f, 270.5f), new(-298.5f, 260.6f), new(-299.4f, 250.6f), new(-300.0f, 240.6f), new(-300.4f, 230.6f), new(-300.8f, 220.6f),
                new(-301.0f, 210.6f), new(-301.1f, 200.7f), new(-301.4f, 190.7f), new(-301.5f, 180.7f), new(-301.8f, 170.7f), new(-302.1f, 160.7f), new(-302.4f, 150.7f), new(-302.6f, 140.7f), new(-302.9f, 130.7f), new(-303.2f, 120.7f),
                new(-303.5f, 110.7f), new(-303.9f, 100.7f), new(-304.5f, 90.7f), new(-305.5f, 80.7f), new(-307.0f, 70.9f), new(-309.2f, 61.1f), new(-312.1f, 51.6f), new(-315.6f, 42.2f), new(-319.7f, 33.0f), new(-324.1f, 24.1f),
                new(-328.7f, 15.2f), new(-333.3f, 6.3f), new(-337.8f, -2.6f), new(-342.0f, -11.7f), new(-346.0f, -20.8f), new(-349.7f, -30.2f), new(-353.2f, -39.5f), new(-356.6f, -48.9f), new(-359.7f, -58.4f), new(-362.8f, -67.9f),
                new(-365.7f, -77.5f), new(-368.3f, -87.2f), new(-370.5f, -96.9f), new(-372.4f, -106.7f), new(-374.0f, -116.6f), new(-375.4f, -126.5f), new(-376.5f, -136.5f), new(-377.5f, -146.4f), new(-378.4f, -156.4f), new(-379.1f, -166.3f),
                new(-379.5f, -176.3f), new(-379.6f, -186.3f), new(-379.4f, -196.3f), new(-378.7f, -206.3f), new(-377.7f, -216.3f), new(-376.3f, -226.2f), new(-374.7f, -236.0f), new(-372.8f, -245.8f), new(-370.6f, -255.6f), new(-368.2f, -265.3f),
                new(-365.6f, -275.0f), new(-362.7f, -284.5f), new(-359.6f, -294.1f), new(-356.4f, -303.5f), new(-353.1f, -313.0f), new(-349.9f, -322.5f), new(-346.8f, -331.9f), new(-343.7f, -341.5f), new(-340.8f, -351.0f), new(-338.1f, -360.7f),
                new(-335.6f, -370.3f), new(-333.2f, -380.1f), new(-330.9f, -389.8f), new(-328.5f, -399.5f), new(-326.2f, -409.2f), new(-323.7f, -418.9f), new(-321.1f, -428.6f), new(-318.3f, -438.2f), new(-315.3f, -447.7f), new(-312.1f, -457.2f),
                new(-308.7f, -466.6f), new(-305.0f, -475.9f), new(-301.3f, -485.2f), new(-297.5f, -494.4f), new(-293.6f, -503.6f), new(-289.6f, -512.8f), new(-285.5f, -521.9f), new(-281.4f, -531.0f), new(-277.0f, -540.0f), new(-272.7f, -549.0f),
                new(-268.2f, -558.0f), new(-263.9f, -567.0f), new(-260.0f, -576.2f), new(-256.5f, -585.6f), new(-252.9f, -594.9f), new(-248.4f, -603.8f), new(-241.8f, -611.3f), new(-232.6f, -614.9f), new(-222.9f, -613.4f), new(-214.5f, -608.1f),
                new(-208.1f, -600.5f), new(-203.5f, -591.6f), new(-199.5f, -582.5f), new(-194.6f, -573.8f), new(-188.0f, -566.4f), new(-179.4f, -561.4f), new(-169.7f, -559.3f), new(-159.8f, -560.3f), new(-151.0f, -564.8f), new(-144.8f, -572.5f),
                new(-141.1f, -581.8f), new(-139.4f, -591.6f), new(-138.7f, -601.6f), new(-138.5f, -611.6f), new(-138.4f, -621.6f), new(-137.9f, -631.6f), new(-136.6f, -641.5f), new(-133.5f, -651.0f), new(-128.2f, -659.3f), new(-120.4f, -665.5f),
                new(-110.9f, -668.3f), new(-101.1f, -666.8f), new(-91.8f, -663.2f), new(-82.5f, -659.4f), new(-72.8f, -657.0f), new(-62.9f, -657.9f), new(-53.4f, -661.0f), new(-44.2f, -665.0f), new(-34.9f, -668.6f), new(-25.1f, -670.4f),
                new(-15.4f, -668.8f), new(-7.6f, -662.9f), new(-3.6f, -653.9f), new(-2.7f, -644.0f), new(-3.2f, -634.0f), new(-4.2f, -624.0f), new(-4.8f, -614.0f), new(-4.9f, -604.0f), new(-4.7f, -594.0f), new(-4.4f, -584.0f),
                new(-4.1f, -574.0f), new(-3.8f, -564.1f), new(-3.5f, -554.1f), new(-3.2f, -544.1f), new(-2.8f, -534.1f), new(-2.6f, -524.1f), new(-2.2f, -514.1f), new(-1.9f, -504.1f), new(-1.6f, -494.1f), new(-1.3f, -484.1f),
                new(-1.0f, -474.1f), new(-0.8f, -464.1f), new(-0.6f, -454.1f), new(-0.4f, -444.1f), new(-0.2f, -434.1f), new(0.0f, -424.1f), new(0.3f, -414.1f), new(0.5f, -404.1f), new(0.9f, -394.1f), new(1.2f, -384.1f),
                new(1.7f, -374.1f), new(2.2f, -364.1f), new(2.9f, -354.2f), new(3.6f, -344.2f), new(4.4f, -334.2f), new(5.3f, -324.2f), new(6.3f, -314.3f), new(7.4f, -304.4f), new(8.5f, -294.4f), new(9.6f, -284.5f),
                new(10.8f, -274.5f), new(12.1f, -264.6f), new(13.3f, -254.7f), new(14.7f, -244.8f), new(16.0f, -234.9f), new(17.3f, -225.0f), new(18.6f, -215.1f), new(20.0f, -205.1f), new(21.4f, -195.2f), new(22.8f, -185.3f),
                new(24.1f, -175.4f), new(25.5f, -165.5f), new(26.8f, -155.6f), new(28.2f, -145.7f), new(29.5f, -135.8f), new(30.8f, -125.9f), new(32.2f, -116.0f), new(33.5f, -106.0f), new(35.0f, -96.2f), new(36.3f, -86.3f),
                new(37.8f, -76.4f), new(39.2f, -66.5f), new(40.7f, -56.6f), new(42.1f, -46.7f), new(43.5f, -36.8f), new(44.9f, -26.9f), new(46.4f, -17.0f), new(47.7f, -7.1f), new(49.0f, 2.9f), new(50.3f, 12.8f),
                new(51.6f, 22.7f), new(53.2f, 32.6f), new(55.0f, 42.4f), new(57.2f, 52.2f), new(59.6f, 61.9f), new(61.8f, 71.6f), new(63.9f, 81.4f), new(65.7f, 91.2f), new(67.3f, 101.1f), new(68.4f, 111.0f),
                new(68.6f, 121.0f), new(67.8f, 131.0f), new(66.1f, 140.8f), new(64.0f, 150.6f), new(62.3f, 160.5f), new(61.6f, 170.4f), new(61.8f, 180.4f), new(62.8f, 190.4f), new(64.0f, 200.3f), new(65.4f, 210.2f),
                new(67.0f, 220.1f), new(68.7f, 229.9f), new(70.7f, 239.7f), new(72.7f, 249.5f), new(74.6f, 259.4f), new(76.4f, 269.2f), new(77.9f, 279.1f), new(79.0f, 289.0f), new(79.4f, 299.0f), new(77.9f, 308.9f),
                new(74.1f, 318.1f), new(67.2f, 325.0f), new(57.7f, 327.3f), new(48.1f, 324.5f), new(39.7f, 319.2f), new(32.4f, 312.4f), new(26.0f, 304.7f), new(20.4f, 296.4f), new(15.5f, 287.7f), new(11.3f, 278.6f),
                new(7.7f, 269.3f), new(5.1f, 259.6f), new(3.1f, 249.9f), new(1.8f, 239.9f), new(1.2f, 230.0f), new(1.4f, 220.0f), new(2.4f, 210.0f), new(4.2f, 200.2f), new(7.1f, 190.6f), new(11.1f, 181.5f),
                new(15.8f, 172.6f), new(20.5f, 163.8f), new(24.7f, 154.7f), new(27.0f, 145.0f), new(27.7f, 135.1f), new(27.2f, 125.1f), new(26.5f, 115.1f), new(25.9f, 105.1f), new(25.6f, 95.1f), new(25.2f, 85.1f),
                new(24.7f, 75.1f), new(23.9f, 65.2f), new(22.5f, 55.3f), new(20.3f, 45.5f), new(17.4f, 36.0f), new(13.7f, 26.7f), new(9.5f, 17.6f), new(5.0f, 8.7f),
            });

        private static GroundLayout SotraBore() => Traced(GroundCourse.SotraBoreIndex, "Sotra Bore", "sotra-bore",
            "Fast sweepers bored through the ice beneath Sotra, out of a cavern pit straight.",
            new Vector3(299f, 0f, 278f), new[] { 27f, 960f, 1688f, 2358f, 3156f }, layout => { layout.Dome = true; layout.Tunnel = true; layout.LargeBillboards = false; }, new Vector2[]
            {
                new(0.0f, 0.0f), new(4.5f, 8.9f), new(8.8f, 18.0f), new(13.0f, 27.1f), new(17.1f, 36.2f), new(21.3f, 45.3f), new(25.4f, 54.4f), new(29.6f, 63.5f), new(33.8f, 72.6f), new(38.1f, 81.6f),
                new(42.4f, 90.6f), new(46.9f, 99.6f), new(51.4f, 108.5f), new(56.0f, 117.4f), new(60.6f, 126.3f), new(65.3f, 135.2f), new(70.0f, 144.0f), new(74.7f, 152.8f), new(79.4f, 161.7f), new(84.1f, 170.5f),
                new(88.9f, 179.3f), new(93.4f, 188.2f), new(97.8f, 197.2f), new(102.1f, 206.3f), new(106.4f, 215.3f), new(111.4f, 224.0f), new(117.3f, 232.0f), new(124.3f, 239.1f), new(132.5f, 244.9f), new(141.7f, 248.7f),
                new(151.4f, 251.2f), new(161.3f, 252.7f), new(171.3f, 253.6f), new(181.3f, 254.3f), new(191.2f, 254.8f), new(201.2f, 255.3f), new(211.2f, 255.6f), new(221.3f, 255.9f), new(231.3f, 256.1f), new(241.2f, 256.9f),
                new(251.2f, 258.2f), new(260.9f, 260.5f), new(270.4f, 263.6f), new(279.7f, 267.3f), new(288.7f, 271.7f), new(297.2f, 276.9f), new(305.3f, 282.8f), new(312.8f, 289.4f), new(319.9f, 296.5f), new(326.5f, 304.0f),
                new(333.0f, 311.6f), new(339.6f, 319.2f), new(346.1f, 326.8f), new(352.6f, 334.4f), new(359.1f, 342.0f), new(365.6f, 349.6f), new(372.1f, 357.2f), new(378.6f, 364.8f), new(385.0f, 372.5f), new(391.5f, 380.2f),
                new(398.1f, 387.7f), new(405.7f, 394.2f), new(414.3f, 399.1f), new(424.1f, 400.7f), new(433.3f, 397.4f), new(440.1f, 390.1f), new(445.2f, 381.5f), new(449.5f, 372.5f), new(453.7f, 363.4f), new(457.9f, 354.3f),
                new(462.4f, 345.4f), new(467.3f, 336.6f), new(473.5f, 328.8f), new(481.7f, 323.3f), new(491.3f, 322.4f), new(500.1f, 326.9f), new(506.1f, 334.7f), new(509.6f, 344.1f), new(511.5f, 353.9f), new(512.5f, 363.9f),
                new(513.3f, 373.8f), new(513.8f, 383.8f), new(514.1f, 393.8f), new(514.0f, 403.9f), new(513.8f, 413.9f), new(513.1f, 423.8f), new(512.1f, 433.8f), new(510.9f, 443.7f), new(509.2f, 453.6f), new(506.7f, 463.3f),
                new(503.0f, 472.6f), new(497.9f, 481.1f), new(491.1f, 488.5f), new(483.3f, 494.7f), new(474.9f, 500.2f), new(466.2f, 505.2f), new(457.5f, 510.1f), new(448.8f, 515.0f), new(440.1f, 520.0f), new(431.4f, 525.0f),
                new(422.9f, 530.1f), new(414.2f, 535.2f), new(405.6f, 540.3f), new(397.0f, 545.4f), new(388.4f, 550.6f), new(379.8f, 555.6f), new(371.2f, 560.7f), new(362.6f, 565.8f), new(353.9f, 570.9f), new(345.4f, 576.1f),
                new(336.8f, 581.2f), new(328.2f, 586.4f), new(319.5f, 591.4f), new(311.0f, 596.6f), new(302.4f, 601.7f), new(293.8f, 606.8f), new(285.2f, 612.0f), new(276.6f, 617.0f), new(267.9f, 622.1f), new(259.3f, 627.2f),
                new(250.7f, 632.3f), new(242.1f, 637.4f), new(233.5f, 642.5f), new(224.9f, 647.6f), new(216.2f, 652.7f), new(207.6f, 657.8f), new(199.0f, 662.9f), new(190.4f, 667.9f), new(181.8f, 673.0f), new(173.2f, 678.2f),
                new(164.6f, 683.4f), new(156.1f, 688.6f), new(147.6f, 693.8f), new(139.0f, 699.0f), new(130.4f, 704.2f), new(121.8f, 709.3f), new(113.2f, 714.4f), new(104.5f, 719.4f), new(95.7f, 724.1f), new(86.6f, 728.3f),
                new(77.1f, 731.2f), new(67.1f, 732.3f), new(57.2f, 731.6f), new(47.4f, 729.4f), new(38.3f, 725.4f), new(30.2f, 719.6f), new(23.9f, 711.9f), new(20.2f, 702.7f), new(18.9f, 692.8f), new(19.5f, 682.8f),
                new(21.1f, 672.9f), new(23.1f, 663.1f), new(24.7f, 653.2f), new(25.5f, 643.3f), new(24.4f, 633.4f), new(20.8f, 624.1f), new(14.0f, 616.9f), new(4.9f, 612.8f), new(-4.9f, 611.1f), new(-14.9f, 611.2f),
                new(-24.8f, 612.6f), new(-34.3f, 615.6f), new(-43.1f, 620.3f), new(-50.2f, 627.2f), new(-54.1f, 636.4f), new(-54.4f, 646.3f), new(-52.7f, 656.2f), new(-50.0f, 665.8f), new(-46.9f, 675.4f), new(-43.8f, 684.9f),
                new(-40.7f, 694.4f), new(-37.5f, 703.9f), new(-34.4f, 713.4f), new(-31.3f, 722.9f), new(-28.3f, 732.4f), new(-25.2f, 741.9f), new(-22.1f, 751.5f), new(-18.9f, 761.0f), new(-15.8f, 770.5f), new(-12.8f, 780.0f),
                new(-10.0f, 789.6f), new(-7.0f, 799.2f), new(-3.9f, 808.7f), new(-0.2f, 818.0f), new(4.3f, 826.9f), new(9.7f, 835.4f), new(15.9f, 843.2f), new(23.0f, 850.2f), new(31.2f, 855.9f), new(40.3f, 860.1f),
                new(49.8f, 863.1f), new(59.7f, 864.9f), new(69.6f, 866.0f), new(79.6f, 866.8f), new(89.6f, 867.5f), new(99.5f, 868.5f), new(109.5f, 869.7f), new(119.3f, 871.3f), new(129.2f, 873.2f), new(138.9f, 875.4f),
                new(148.7f, 877.8f), new(158.4f, 880.2f), new(168.0f, 882.8f), new(177.7f, 885.3f), new(187.4f, 888.0f), new(197.0f, 890.5f), new(206.7f, 893.1f), new(216.4f, 895.7f), new(226.1f, 898.3f), new(235.7f, 900.9f),
                new(245.4f, 903.4f), new(255.1f, 906.0f), new(264.7f, 908.7f), new(274.4f, 911.3f), new(284.0f, 913.9f), new(293.7f, 916.5f), new(303.4f, 919.2f), new(313.0f, 921.7f), new(322.7f, 924.5f), new(332.3f, 927.2f),
                new(341.9f, 930.0f), new(351.5f, 933.0f), new(361.1f, 935.8f), new(370.8f, 938.2f), new(380.6f, 940.0f), new(390.6f, 940.4f), new(400.5f, 939.4f), new(410.2f, 936.9f), new(419.4f, 932.9f), new(427.8f, 927.5f),
                new(435.5f, 921.1f), new(442.3f, 913.9f), new(448.4f, 905.9f), new(453.7f, 897.4f), new(458.4f, 888.6f), new(462.7f, 879.5f), new(466.8f, 870.4f), new(470.9f, 861.3f), new(474.9f, 852.1f), new(478.9f, 842.9f),
                new(482.8f, 833.7f), new(486.7f, 824.5f), new(490.4f, 815.2f), new(494.1f, 805.9f), new(497.6f, 796.5f), new(501.1f, 787.1f), new(504.6f, 777.7f), new(507.9f, 768.3f), new(511.2f, 758.9f), new(514.4f, 749.4f),
                new(517.4f, 739.8f), new(520.3f, 730.2f), new(523.0f, 720.6f), new(525.4f, 710.9f), new(527.7f, 701.1f), new(529.8f, 691.4f), new(531.9f, 681.6f), new(533.9f, 671.8f), new(536.0f, 662.0f), new(538.0f, 652.2f),
                new(540.2f, 642.4f), new(542.3f, 632.6f), new(544.4f, 622.8f), new(546.5f, 613.1f), new(548.7f, 603.3f), new(551.3f, 593.6f), new(554.1f, 584.0f), new(557.5f, 574.6f), new(561.6f, 565.5f), new(566.5f, 556.8f),
                new(572.2f, 548.5f), new(578.4f, 540.6f), new(584.9f, 533.1f), new(591.3f, 525.3f), new(596.8f, 517.0f), new(600.9f, 507.9f), new(602.7f, 498.1f), new(602.4f, 488.1f), new(601.0f, 478.2f), new(599.1f, 468.4f),
                new(597.3f, 458.5f), new(595.5f, 448.7f), new(593.9f, 438.8f), new(592.5f, 428.9f), new(591.4f, 419.0f), new(590.9f, 409.0f), new(591.4f, 399.0f), new(593.2f, 389.1f), new(596.7f, 379.8f), new(601.9f, 371.3f),
                new(608.5f, 363.7f), new(615.8f, 356.9f), new(623.3f, 350.4f), new(630.5f, 343.4f), new(636.9f, 335.7f), new(642.5f, 327.4f), new(646.9f, 318.5f), new(650.1f, 309.0f), new(651.7f, 299.1f), new(651.5f, 289.1f),
                new(649.1f, 279.4f), new(645.1f, 270.3f), new(639.7f, 261.8f), new(633.3f, 254.2f), new(626.0f, 247.4f), new(618.1f, 241.2f), new(609.9f, 235.4f), new(601.9f, 229.4f), new(594.2f, 223.0f), new(587.0f, 216.1f),
                new(580.4f, 208.5f), new(574.5f, 200.5f), new(569.6f, 191.8f), new(565.4f, 182.7f), new(561.8f, 173.3f), new(558.6f, 163.9f), new(555.6f, 154.3f), new(552.7f, 144.8f), new(549.6f, 135.2f), new(546.6f, 125.7f),
                new(543.5f, 116.2f), new(540.4f, 106.7f), new(537.3f, 97.1f), new(534.2f, 87.6f), new(531.1f, 78.1f), new(528.1f, 68.5f), new(525.0f, 59.0f), new(522.0f, 49.5f), new(519.0f, 39.9f), new(516.0f, 30.4f),
                new(512.9f, 20.9f), new(509.8f, 11.3f), new(506.8f, 1.8f), new(503.7f, -7.7f), new(500.7f, -17.3f), new(497.6f, -26.8f), new(494.5f, -36.3f), new(491.5f, -45.9f), new(488.5f, -55.4f), new(485.4f, -64.9f),
                new(482.3f, -74.4f), new(479.2f, -84.0f), new(476.1f, -93.5f), new(473.1f, -103.0f), new(470.0f, -112.6f), new(467.0f, -122.1f), new(463.9f, -131.6f), new(460.9f, -141.2f), new(457.8f, -150.7f), new(454.7f, -160.2f),
                new(451.5f, -169.7f), new(448.3f, -179.2f), new(445.1f, -188.7f), new(441.9f, -198.1f), new(438.6f, -207.6f), new(435.3f, -217.0f), new(431.9f, -226.4f), new(428.6f, -235.9f), new(425.2f, -245.3f), new(421.8f, -254.7f),
                new(418.3f, -264.1f), new(414.8f, -273.5f), new(411.3f, -282.8f), new(407.7f, -292.2f), new(404.2f, -301.6f), new(400.8f, -311.0f), new(397.2f, -320.3f), new(393.5f, -329.6f), new(389.0f, -338.6f), new(383.9f, -347.1f),
                new(377.9f, -355.1f), new(371.2f, -362.6f), new(363.7f, -369.2f), new(355.5f, -375.0f), new(346.7f, -379.6f), new(337.3f, -383.0f), new(327.4f, -384.5f), new(317.4f, -384.4f), new(307.6f, -382.5f), new(298.3f, -378.8f),
                new(290.0f, -373.4f), new(282.4f, -366.9f), new(275.4f, -359.7f), new(268.8f, -352.1f), new(262.8f, -344.1f), new(257.1f, -335.9f), new(251.4f, -327.7f), new(245.5f, -319.6f), new(239.0f, -312.0f), new(232.2f, -304.7f),
                new(225.0f, -297.7f), new(217.5f, -291.0f), new(210.0f, -284.4f), new(202.4f, -278.0f), new(194.7f, -271.6f), new(186.8f, -265.4f), new(178.9f, -259.3f), new(170.8f, -253.3f), new(162.8f, -247.4f), new(154.9f, -241.2f),
                new(147.4f, -234.6f), new(140.3f, -227.5f), new(133.7f, -220.0f), new(127.8f, -211.9f), new(122.2f, -203.6f), new(116.4f, -195.5f), new(109.7f, -188.0f), new(101.6f, -182.3f), new(91.9f, -180.1f), new(82.1f, -181.6f),
                new(73.0f, -185.7f), new(64.7f, -191.2f), new(56.3f, -196.7f), new(47.1f, -200.3f), new(37.2f, -200.4f), new(27.7f, -197.4f), new(18.9f, -192.6f), new(10.5f, -187.1f), new(2.4f, -181.3f), new(-5.5f, -175.2f),
                new(-13.1f, -168.6f), new(-20.1f, -161.5f), new(-26.4f, -153.7f), new(-32.0f, -145.4f), new(-36.6f, -136.5f), new(-40.4f, -127.3f), new(-43.4f, -117.7f), new(-45.5f, -108.0f), new(-46.3f, -98.0f), new(-45.9f, -88.0f),
                new(-44.1f, -78.2f), new(-41.0f, -68.7f), new(-36.7f, -59.6f), new(-31.9f, -50.9f), new(-26.7f, -42.3f), new(-21.3f, -33.9f), new(-15.7f, -25.6f), new(-10.2f, -17.2f), new(-4.9f, -8.7f),
            });

        private static GroundLayout MenrvaDeep() => Traced(GroundCourse.MenrvaDeepIndex, "Menrva Deep", "menrva-deep",
            "A long tunnel straight, a twisting ice-cave middle sector and a stadium hairpin back into the cavern.",
            new Vector3(-88f, 0f, -378f), new[] { 27f, 1110f, 1948f, 2886f }, layout => { layout.Dome = true; layout.Tunnel = true; layout.LargeBillboards = false; }, new Vector2[]
            {
                new(0.0f, 0.0f), new(3.8f, -9.2f), new(7.6f, -18.5f), new(11.4f, -27.8f), new(15.2f, -37.0f), new(18.9f, -46.3f), new(22.7f, -55.6f), new(26.5f, -64.8f), new(30.2f, -74.1f), new(34.0f, -83.4f),
                new(37.7f, -92.7f), new(41.5f, -101.9f), new(45.3f, -111.2f), new(49.0f, -120.5f), new(52.8f, -129.7f), new(56.6f, -139.0f), new(60.4f, -148.2f), new(64.1f, -157.5f), new(67.9f, -166.8f), new(71.8f, -176.0f),
                new(75.5f, -185.3f), new(79.3f, -194.6f), new(83.1f, -203.8f), new(86.9f, -213.0f), new(90.8f, -222.3f), new(94.6f, -231.5f), new(98.4f, -240.8f), new(102.3f, -250.0f), new(106.1f, -259.2f), new(110.0f, -268.5f),
                new(113.8f, -277.7f), new(117.6f, -287.0f), new(121.4f, -296.2f), new(125.2f, -305.5f), new(129.1f, -314.7f), new(132.9f, -324.0f), new(136.7f, -333.2f), new(140.5f, -342.5f), new(144.3f, -351.7f), new(148.1f, -361.0f),
                new(151.9f, -370.2f), new(155.7f, -379.5f), new(159.5f, -388.7f), new(163.3f, -398.0f), new(167.1f, -407.3f), new(170.9f, -416.5f), new(174.6f, -425.8f), new(178.4f, -435.0f), new(182.3f, -444.3f), new(186.0f, -453.6f),
                new(189.8f, -462.8f), new(193.6f, -472.1f), new(197.4f, -481.3f), new(201.2f, -490.6f), new(205.0f, -499.8f), new(208.8f, -509.1f), new(212.6f, -518.3f), new(216.5f, -527.6f), new(220.4f, -536.8f), new(224.2f, -546.0f),
                new(228.0f, -555.3f), new(231.9f, -564.5f), new(235.8f, -573.7f), new(239.6f, -583.0f), new(243.5f, -592.2f), new(247.3f, -601.4f), new(251.1f, -610.7f), new(255.0f, -619.9f), new(258.9f, -629.1f), new(262.7f, -638.4f),
                new(266.5f, -647.6f), new(270.4f, -656.8f), new(274.2f, -666.1f), new(278.2f, -675.3f), new(282.1f, -684.5f), new(286.0f, -693.7f), new(290.1f, -702.8f), new(294.0f, -712.0f), new(298.0f, -721.2f), new(302.0f, -730.4f),
                new(305.9f, -739.6f), new(309.8f, -748.8f), new(313.6f, -758.0f), new(317.5f, -767.3f), new(321.2f, -776.6f), new(324.8f, -785.9f), new(328.1f, -795.3f), new(330.2f, -805.1f), new(330.0f, -815.0f), new(325.9f, -824.0f),
                new(318.9f, -831.1f), new(310.3f, -836.2f), new(301.1f, -840.1f), new(291.7f, -843.6f), new(282.6f, -847.7f), new(274.2f, -853.0f), new(266.9f, -859.9f), new(261.1f, -868.0f), new(256.4f, -876.8f), new(252.6f, -886.1f),
                new(249.3f, -895.5f), new(246.2f, -905.0f), new(242.6f, -914.4f), new(238.1f, -923.3f), new(232.1f, -931.2f), new(224.5f, -937.7f), new(215.8f, -942.5f), new(206.3f, -945.9f), new(196.6f, -948.1f), new(186.7f, -949.7f),
                new(176.8f, -951.0f), new(166.9f, -952.2f), new(156.9f, -953.2f), new(146.9f, -954.0f), new(136.9f, -954.6f), new(127.0f, -955.0f), new(117.0f, -955.3f), new(107.0f, -955.5f), new(96.9f, -955.8f), new(86.9f, -956.0f),
                new(76.9f, -956.2f), new(66.9f, -956.2f), new(56.9f, -956.3f), new(46.9f, -956.4f), new(36.9f, -956.4f), new(26.9f, -956.3f), new(16.9f, -956.2f), new(6.9f, -956.0f), new(-3.1f, -955.8f), new(-13.1f, -955.5f),
                new(-23.1f, -955.2f), new(-33.1f, -954.9f), new(-43.1f, -954.6f), new(-53.1f, -954.4f), new(-63.1f, -954.1f), new(-73.1f, -953.9f), new(-83.1f, -953.6f), new(-93.1f, -953.4f), new(-103.1f, -953.2f), new(-113.1f, -953.0f),
                new(-123.1f, -952.8f), new(-133.1f, -952.5f), new(-143.1f, -952.3f), new(-153.1f, -952.0f), new(-163.1f, -951.8f), new(-173.1f, -951.5f), new(-183.1f, -951.2f), new(-193.1f, -950.9f), new(-203.1f, -950.7f), new(-213.1f, -950.5f),
                new(-223.1f, -950.2f), new(-233.1f, -949.9f), new(-243.1f, -949.4f), new(-253.1f, -948.9f), new(-263.1f, -948.6f), new(-273.1f, -948.8f), new(-283.0f, -950.0f), new(-292.6f, -952.7f), new(-301.6f, -957.1f), new(-309.7f, -963.0f),
                new(-316.5f, -970.3f), new(-321.9f, -978.7f), new(-326.1f, -987.7f), new(-329.7f, -997.1f), new(-333.4f, -1006.4f), new(-337.5f, -1015.5f), new(-342.4f, -1024.2f), new(-348.2f, -1032.4f), new(-355.1f, -1039.6f), new(-363.7f, -1044.6f),
                new(-373.3f, -1047.0f), new(-383.3f, -1046.6f), new(-393.0f, -1044.3f), new(-402.4f, -1041.0f), new(-411.6f, -1037.1f), new(-420.8f, -1033.1f), new(-429.8f, -1028.7f), new(-438.6f, -1024.1f), new(-447.5f, -1019.5f), new(-456.5f, -1015.0f),
                new(-465.5f, -1010.7f), new(-474.5f, -1006.2f), new(-483.1f, -1001.3f), new(-491.2f, -995.4f), new(-498.0f, -988.1f), new(-503.0f, -979.4f), new(-505.8f, -969.9f), new(-506.3f, -959.9f), new(-504.2f, -950.2f), new(-499.5f, -941.4f),
                new(-492.8f, -934.1f), new(-484.7f, -928.3f), new(-475.7f, -923.8f), new(-466.4f, -920.1f), new(-457.0f, -916.7f), new(-447.6f, -913.4f), new(-438.2f, -910.0f), new(-428.8f, -906.5f), new(-419.4f, -903.0f), new(-410.1f, -899.4f),
                new(-400.7f, -895.9f), new(-391.3f, -892.5f), new(-381.9f, -889.0f), new(-372.6f, -885.5f), new(-363.2f, -882.0f), new(-353.8f, -878.5f), new(-344.4f, -875.0f), new(-335.1f, -871.5f), new(-325.7f, -868.1f), new(-316.3f, -864.6f),
                new(-306.9f, -861.2f), new(-297.5f, -857.8f), new(-288.1f, -854.3f), new(-278.7f, -850.8f), new(-269.4f, -847.2f), new(-260.1f, -843.6f), new(-250.7f, -840.1f), new(-241.2f, -836.8f), new(-231.7f, -833.7f), new(-222.3f, -830.4f),
                new(-213.0f, -826.6f), new(-204.5f, -821.5f), new(-197.0f, -814.9f), new(-191.1f, -806.9f), new(-187.1f, -797.8f), new(-185.1f, -788.0f), new(-185.0f, -778.0f), new(-186.8f, -768.2f), new(-189.8f, -758.6f), new(-193.0f, -749.2f),
                new(-195.7f, -739.5f), new(-197.1f, -729.6f), new(-196.9f, -719.6f), new(-194.8f, -709.9f), new(-191.1f, -700.6f), new(-186.3f, -691.9f), new(-180.8f, -683.5f), new(-175.2f, -675.2f), new(-170.0f, -666.7f), new(-165.2f, -657.9f),
                new(-160.8f, -648.9f), new(-157.4f, -639.5f), new(-154.9f, -629.8f), new(-153.9f, -619.9f), new(-154.5f, -609.9f), new(-156.9f, -600.2f), new(-160.5f, -590.9f), new(-165.1f, -582.0f), new(-170.6f, -573.6f), new(-176.6f, -565.6f),
                new(-182.9f, -557.8f), new(-189.2f, -550.1f), new(-195.4f, -542.2f), new(-201.5f, -534.4f), new(-207.5f, -526.3f), new(-212.9f, -517.9f), new(-217.6f, -509.1f), new(-221.1f, -499.7f), new(-223.4f, -490.0f), new(-224.3f, -480.0f),
                new(-223.9f, -470.1f), new(-222.2f, -460.2f), new(-219.6f, -450.5f), new(-216.3f, -441.1f), new(-212.9f, -431.7f), new(-209.5f, -422.3f), new(-206.2f, -412.9f), new(-203.0f, -403.4f), new(-199.9f, -393.8f), new(-197.0f, -384.3f),
                new(-194.4f, -374.6f), new(-192.0f, -364.9f), new(-190.0f, -355.1f), new(-188.5f, -345.2f), new(-187.5f, -335.3f), new(-187.0f, -325.3f), new(-186.9f, -315.3f), new(-187.2f, -305.3f), new(-187.7f, -295.3f), new(-188.3f, -285.3f),
                new(-188.9f, -275.3f), new(-189.6f, -265.3f), new(-190.2f, -255.3f), new(-191.0f, -245.4f), new(-192.0f, -235.4f), new(-193.5f, -225.5f), new(-195.5f, -215.7f), new(-197.8f, -206.0f), new(-200.5f, -196.4f), new(-203.4f, -186.8f),
                new(-206.5f, -177.3f), new(-209.8f, -167.8f), new(-213.1f, -158.4f), new(-216.5f, -149.0f), new(-220.1f, -139.6f), new(-223.9f, -130.4f), new(-227.7f, -121.1f), new(-231.6f, -111.9f), new(-235.6f, -102.7f), new(-239.5f, -93.5f),
                new(-243.5f, -84.4f), new(-247.5f, -75.2f), new(-251.5f, -66.0f), new(-255.5f, -56.9f), new(-259.6f, -47.7f), new(-263.8f, -38.6f), new(-267.9f, -29.5f), new(-271.8f, -20.3f), new(-275.4f, -11.0f), new(-277.9f, -1.3f),
                new(-278.9f, 8.6f), new(-277.9f, 18.5f), new(-274.5f, 27.9f), new(-269.4f, 36.5f), new(-263.2f, 44.3f), new(-256.5f, 51.8f), new(-249.4f, 58.9f), new(-242.2f, 65.8f), new(-234.9f, 72.6f), new(-227.5f, 79.4f),
                new(-220.0f, 86.0f), new(-212.5f, 92.6f), new(-204.9f, 99.1f), new(-197.4f, 105.7f), new(-190.2f, 112.6f), new(-183.8f, 120.3f), new(-179.4f, 129.2f), new(-178.7f, 139.1f), new(-184.0f, 147.3f), new(-192.7f, 152.2f),
                new(-202.0f, 155.9f), new(-210.9f, 160.4f), new(-217.8f, 167.6f), new(-222.5f, 176.3f), new(-226.3f, 185.6f), new(-229.8f, 195.0f), new(-233.5f, 204.3f), new(-237.1f, 213.6f), new(-240.8f, 222.9f), new(-244.7f, 232.1f),
                new(-248.8f, 241.2f), new(-252.9f, 250.4f), new(-256.2f, 259.8f), new(-257.7f, 269.7f), new(-255.0f, 279.1f), new(-247.7f, 285.7f), new(-238.3f, 289.0f), new(-228.4f, 290.2f), new(-218.4f, 290.1f), new(-208.4f, 289.5f),
                new(-198.5f, 288.6f), new(-188.5f, 287.4f), new(-178.7f, 285.6f), new(-169.0f, 283.0f), new(-159.6f, 279.8f), new(-150.3f, 276.0f), new(-141.4f, 271.5f), new(-132.8f, 266.3f), new(-124.8f, 260.3f), new(-117.5f, 253.5f),
                new(-111.1f, 245.8f), new(-105.4f, 237.6f), new(-100.2f, 229.0f), new(-95.4f, 220.2f), new(-90.9f, 211.3f), new(-86.5f, 202.4f), new(-82.2f, 193.3f), new(-78.0f, 184.2f), new(-73.7f, 175.2f), new(-69.5f, 166.1f),
                new(-65.4f, 157.0f), new(-61.4f, 147.8f), new(-57.6f, 138.6f), new(-53.8f, 129.3f), new(-50.1f, 120.0f), new(-46.5f, 110.7f), new(-42.8f, 101.4f), new(-39.0f, 92.1f), new(-35.2f, 82.9f), new(-31.3f, 73.7f),
                new(-27.4f, 64.5f), new(-23.4f, 55.3f), new(-19.5f, 46.1f), new(-15.5f, 36.9f), new(-11.6f, 27.7f), new(-7.7f, 18.5f), new(-3.8f, 9.2f),
            });
    }
}
