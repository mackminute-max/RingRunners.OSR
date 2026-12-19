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
        // The id used in saved records.
        internal string Slug { get; private set; }

        private static GroundLayout[] layouts;
        private static GroundLayout[] Layouts => layouts ??= new[]
        {
            GrandPrix(), RingwardDome(), Dunehammer(), LigeiaStrand(), PungaRing(), XanaduHall(), HoteiFoundry(), SotraBore(),
            MenrvaDeep()
        };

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
            string course = Slug ?? Index switch
            {
                GroundCourse.RingwardDomeIndex => "ringward-dome", GroundCourse.DunehammerIndex => "dunehammer", _ => "kraken-grand-prix"
            };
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

        // The Grand Prix circuits traced from layout drawings (tools/track_layouts.py): flat, run in the drawn direction,
        // points every 25 m, starting on the line.
        private static GroundLayout Traced(int index, string name, string slug, string description, Vector2[] plan, Vector3 middle,
            System.Action<GroundLayout> venue)
        {
            var points = new Vector3[plan.Length];
            for (int i = 0; i < plan.Length; i++)
                points[i] = new Vector3(plan[i].x, 0f, plan[i].y);
            var layout = new GroundLayout
            {
                Index = index,
                Name = name,
                Slug = slug,
                Description = description,
                Closed = true,
                RoadHalf = 8f,
                Points = points,
                Bank = new float[points.Length],
                Middle = middle
            };
            venue(layout);
            return layout;
        }

        private static GroundLayout LigeiaStrand() => Traced(GroundCourse.LigeiaStrandIndex, "Ligeia Strand", "ligeia-strand",
            "A long, narrow street circuit along the Ligeia shore under a walled dome: fast sweepers and a hairpin at each end.", new Vector2[]
            {
                new(0, 0), new(-5, 25), new(-10, 49), new(-15, 74), new(-20, 98), new(-25, 123), new(-30, 147), new(-35, 172), new(-40, 196), new(-46, 221),
                new(-51, 245), new(-57, 270), new(-62, 294), new(-67, 319), new(-72, 343), new(-76, 368), new(-82, 392), new(-91, 415), new(-93, 440), new(-90, 465),
                new(-86, 490), new(-83, 515), new(-83, 540), new(-84, 565), new(-83, 590), new(-81, 615), new(-80, 640), new(-78, 665), new(-77, 690), new(-79, 714),
                new(-95, 731), new(-118, 741), new(-136, 757), new(-142, 781), new(-139, 806), new(-138, 831), new(-136, 856), new(-131, 880), new(-124, 905), new(-118, 929),
                new(-114, 953), new(-112, 978), new(-125, 998), new(-143, 1015), new(-145, 1039), new(-144, 1064), new(-143, 1089), new(-137, 1113), new(-119, 1130), new(-95, 1137),
                new(-73, 1149), new(-59, 1170), new(-48, 1192), new(-37, 1214), new(-26, 1237), new(-17, 1260), new(-8, 1284), new(-0, 1308), new(7, 1331), new(14, 1356),
                new(20, 1380), new(24, 1405), new(28, 1429), new(32, 1454), new(34, 1479), new(36, 1504), new(37, 1529), new(37, 1554), new(36, 1579), new(32, 1604),
                new(26, 1628), new(13, 1649), new(-8, 1661), new(-32, 1659), new(-54, 1646), new(-66, 1625), new(-71, 1600), new(-68, 1576), new(-58, 1552), new(-48, 1530),
                new(-40, 1506), new(-33, 1482), new(-30, 1457), new(-29, 1432), new(-33, 1407), new(-41, 1384), new(-53, 1362), new(-66, 1340), new(-78, 1318), new(-88, 1295),
                new(-94, 1271), new(-100, 1247), new(-112, 1225), new(-133, 1212), new(-156, 1201), new(-177, 1189), new(-196, 1173), new(-208, 1151), new(-212, 1126), new(-211, 1101),
                new(-207, 1077), new(-201, 1053), new(-193, 1029), new(-184, 1005), new(-174, 983), new(-163, 960), new(-160, 935), new(-162, 910), new(-165, 885), new(-172, 861),
                new(-179, 837), new(-185, 813), new(-187, 788), new(-182, 764), new(-175, 740), new(-169, 715), new(-160, 692), new(-151, 669), new(-142, 645), new(-135, 621),
                new(-129, 597), new(-126, 572), new(-125, 547), new(-126, 522), new(-128, 497), new(-132, 473), new(-140, 449), new(-149, 425), new(-147, 401), new(-131, 382),
                new(-116, 363), new(-107, 339), new(-101, 315), new(-96, 290), new(-93, 266), new(-96, 241), new(-104, 217), new(-118, 197), new(-134, 177), new(-151, 158),
                new(-166, 139), new(-181, 118), new(-194, 97), new(-203, 74), new(-208, 49), new(-211, 24), new(-212, -1), new(-213, -26), new(-210, -50), new(-204, -75),
                new(-198, -99), new(-191, -123), new(-184, -147), new(-174, -170), new(-163, -193), new(-150, -214), new(-135, -234), new(-120, -254), new(-105, -274), new(-89, -294),
                new(-74, -313), new(-58, -333), new(-42, -352), new(-25, -371), new(-9, -390), new(10, -406), new(33, -408), new(53, -394), new(61, -370), new(60, -345),
                new(57, -320), new(54, -296), new(50, -271), new(47, -246), new(43, -221), new(39, -197), new(34, -172), new(30, -147), new(25, -123), new(20, -98),
                new(15, -74), new(10, -49), new(5, -25)
            }, new Vector3(-76f, 0f, 627f), layout => { layout.Markers = new[] { 27f, 604f, 1382f, 2730f, 3897f }; layout.Dome = true; layout.DomeWall = true; });

        private static GroundLayout PungaRing() => Traced(GroundCourse.PungaRingIndex, "Punga Ring", "punga-ring",
            "A tight infield loop inside a fast outer ring, under a ribbed pressure dome.", new Vector2[]
            {
                new(0, 0), new(4, -25), new(7, -49), new(11, -74), new(15, -99), new(19, -123), new(24, -148), new(28, -172), new(35, -196), new(45, -219),
                new(61, -238), new(81, -252), new(105, -248), new(118, -228), new(121, -204), new(119, -179), new(115, -154), new(112, -129), new(110, -105), new(109, -80),
                new(108, -55), new(108, -30), new(109, -5), new(111, 20), new(114, 45), new(119, 69), new(123, 94), new(120, 118), new(110, 141), new(96, 161),
                new(83, 183), new(86, 206), new(100, 226), new(118, 244), new(138, 259), new(161, 267), new(186, 268), new(208, 259), new(221, 238), new(228, 214),
                new(234, 190), new(239, 166), new(244, 141), new(249, 117), new(254, 92), new(259, 68), new(261, 43), new(258, 19), new(250, -5), new(241, -28),
                new(230, -51), new(221, -74), new(221, -99), new(230, -122), new(240, -145), new(248, -168), new(249, -193), new(236, -214), new(220, -233), new(207, -255),
                new(196, -277), new(185, -299), new(170, -319), new(149, -332), new(129, -347), new(112, -365), new(95, -383), new(79, -402), new(67, -424), new(60, -448),
                new(56, -473), new(54, -498), new(53, -523), new(55, -548), new(61, -572), new(70, -595), new(86, -614), new(107, -627), new(130, -637), new(154, -643),
                new(179, -642), new(200, -630), new(218, -613), new(229, -590), new(237, -567), new(244, -543), new(252, -519), new(259, -495), new(265, -471), new(272, -447),
                new(278, -423), new(284, -399), new(291, -375), new(297, -351), new(303, -326), new(310, -302), new(316, -278), new(323, -254), new(331, -231), new(339, -207),
                new(348, -184), new(357, -160), new(366, -137), new(374, -114), new(383, -90), new(391, -67), new(398, -43), new(404, -19), new(409, 6), new(413, 31),
                new(415, 55), new(416, 80), new(415, 105), new(412, 130), new(408, 155), new(402, 179), new(394, 202), new(383, 225), new(372, 247), new(360, 269),
                new(348, 291), new(336, 313), new(323, 334), new(310, 356), new(297, 377), new(285, 399), new(273, 421), new(261, 442), new(246, 462), new(229, 481),
                new(210, 497), new(191, 512), new(169, 523), new(145, 517), new(123, 504), new(103, 490), new(84, 474), new(67, 455), new(53, 435), new(40, 414),
                new(27, 392), new(17, 369), new(8, 346), new(1, 322), new(-5, 298), new(-8, 273), new(-11, 248), new(-13, 224), new(-14, 199), new(-14, 174),
                new(-14, 149), new(-14, 124), new(-13, 99), new(-11, 74), new(-7, 49), new(-4, 25)
            }, new Vector3(201f, 0f, -60f), layout => { layout.Markers = new[] { 27f, 988f, 2091f, 2927f }; layout.Dome = true; });

        private static GroundLayout XanaduHall() => Traced(GroundCourse.XanaduHallIndex, "Xanadu Hall", "xanadu-hall",
            "A climbing first corner, a snaking esses section and a long back straight, all under one roof.", new Vector2[]
            {
                new(0, 0), new(-21, -13), new(-43, -25), new(-65, -37), new(-87, -49), new(-109, -61), new(-131, -72), new(-154, -84), new(-176, -95), new(-198, -107),
                new(-220, -118), new(-243, -129), new(-265, -140), new(-288, -151), new(-311, -161), new(-334, -171), new(-356, -181), new(-378, -194), new(-397, -209), new(-412, -230),
                new(-410, -253), new(-390, -267), new(-365, -270), new(-340, -271), new(-316, -273), new(-291, -275), new(-266, -277), new(-242, -285), new(-223, -301), new(-212, -323),
                new(-209, -348), new(-208, -373), new(-208, -398), new(-208, -423), new(-207, -448), new(-202, -472), new(-186, -491), new(-167, -507), new(-150, -525), new(-138, -547),
                new(-135, -572), new(-130, -596), new(-118, -618), new(-100, -635), new(-82, -652), new(-66, -672), new(-57, -694), new(-55, -719), new(-62, -743), new(-76, -764),
                new(-92, -783), new(-108, -802), new(-122, -823), new(-126, -847), new(-118, -870), new(-107, -893), new(-100, -917), new(-102, -941), new(-114, -963), new(-135, -975),
                new(-159, -983), new(-177, -999), new(-186, -1022), new(-190, -1047), new(-195, -1072), new(-200, -1096), new(-204, -1121), new(-202, -1146), new(-192, -1168), new(-181, -1191),
                new(-169, -1213), new(-156, -1234), new(-143, -1256), new(-130, -1277), new(-117, -1298), new(-105, -1320), new(-92, -1342), new(-79, -1363), new(-65, -1383), new(-45, -1398),
                new(-24, -1388), new(-17, -1364), new(-15, -1339), new(-13, -1314), new(-11, -1289), new(-8, -1265), new(-5, -1240), new(-3, -1215), new(0, -1190), new(4, -1165),
                new(7, -1140), new(11, -1116), new(15, -1091), new(19, -1066), new(24, -1042), new(28, -1017), new(33, -993), new(38, -968), new(43, -944), new(49, -919),
                new(55, -895), new(60, -871), new(66, -847), new(72, -822), new(78, -798), new(83, -773), new(89, -749), new(94, -725), new(99, -700), new(105, -676),
                new(111, -652), new(117, -627), new(124, -603), new(131, -579), new(139, -556), new(145, -532), new(143, -508), new(124, -496), new(100, -500), new(76, -506),
                new(51, -511), new(27, -516), new(2, -517), new(-12, -499), new(-2, -478), new(21, -471), new(46, -470), new(71, -466), new(94, -458), new(112, -442),
                new(119, -418), new(111, -396), new(89, -388), new(64, -393), new(40, -400), new(16, -406), new(-9, -409), new(-34, -409), new(-57, -400), new(-76, -384),
                new(-86, -362), new(-90, -337), new(-91, -312), new(-88, -287), new(-78, -265), new(-63, -245), new(-44, -229), new(-21, -219), new(3, -211), new(26, -202),
                new(50, -194), new(74, -188), new(98, -182), new(122, -175), new(140, -158), new(142, -134), new(140, -109), new(138, -84), new(138, -59), new(138, -34),
                new(138, -9), new(139, 16), new(136, 41), new(124, 62), new(102, 69), new(78, 62), new(57, 48), new(38, 32), new(20, 15)
            }, new Vector3(-133f, 0f, -664f), layout => { layout.Markers = new[] { 27f, 565f, 1573f, 2191f }; layout.Dome = true; layout.Hall = true; });

        private static GroundLayout HoteiFoundry() => Traced(GroundCourse.HoteiFoundryIndex, "Hotei Foundry", "hotei-foundry",
            "An old foundry hall: a flat-out back straight, a twisting infield and a tight loop to the line.", new Vector2[]
            {
                new(0, 0), new(-14, -21), new(-28, -41), new(-43, -62), new(-58, -82), new(-73, -102), new(-88, -121), new(-103, -141), new(-118, -162), new(-132, -182),
                new(-145, -203), new(-160, -224), new(-176, -242), new(-200, -244), new(-217, -226), new(-232, -206), new(-253, -193), new(-278, -192), new(-301, -182), new(-318, -164),
                new(-328, -141), new(-332, -117), new(-331, -92), new(-326, -67), new(-319, -44), new(-309, -21), new(-297, 1), new(-284, 23), new(-269, 43), new(-254, 63),
                new(-240, 83), new(-225, 104), new(-212, 125), new(-202, 148), new(-195, 172), new(-196, 196), new(-207, 219), new(-217, 242), new(-220, 266), new(-211, 289),
                new(-196, 309), new(-180, 329), new(-169, 351), new(-163, 375), new(-163, 400), new(-168, 424), new(-180, 446), new(-196, 464), new(-219, 473), new(-243, 466),
                new(-261, 450), new(-271, 427), new(-276, 403), new(-280, 378), new(-283, 353), new(-287, 328), new(-291, 304), new(-296, 279), new(-298, 254), new(-300, 230),
                new(-301, 205), new(-301, 180), new(-302, 155), new(-303, 130), new(-304, 105), new(-306, 80), new(-311, 55), new(-320, 32), new(-332, 10), new(-342, -13),
                new(-352, -36), new(-360, -59), new(-367, -83), new(-373, -108), new(-376, -133), new(-379, -157), new(-380, -182), new(-379, -207), new(-375, -232), new(-370, -257),
                new(-364, -281), new(-356, -305), new(-348, -328), new(-341, -352), new(-335, -376), new(-329, -401), new(-322, -425), new(-315, -449), new(-307, -472), new(-298, -495),
                new(-288, -518), new(-277, -541), new(-266, -564), new(-256, -586), new(-242, -606), new(-219, -608), new(-203, -589), new(-189, -569), new(-166, -561), new(-146, -573),
                new(-140, -597), new(-139, -622), new(-135, -647), new(-119, -665), new(-95, -664), new(-72, -658), new(-47, -664), new(-23, -668), new(-7, -652), new(-5, -627),
                new(-6, -602), new(-5, -577), new(-4, -552), new(-3, -527), new(-3, -502), new(-2, -477), new(-1, -452), new(-1, -427), new(0, -402), new(1, -377),
                new(3, -352), new(5, -327), new(7, -302), new(10, -277), new(13, -253), new(17, -228), new(20, -203), new(24, -178), new(27, -154), new(30, -129),
                new(34, -104), new(37, -79), new(41, -55), new(45, -30), new(48, -5), new(51, 20), new(56, 44), new(61, 69), new(66, 93), new(69, 118),
                new(66, 143), new(63, 167), new(64, 192), new(67, 217), new(72, 242), new(76, 266), new(79, 291), new(73, 314), new(51, 321), new(31, 308),
                new(16, 288), new(7, 265), new(3, 240), new(3, 215), new(8, 191), new(18, 168), new(27, 145), new(27, 120), new(26, 95), new(24, 70),
                new(20, 46), new(12, 22)
            }, new Vector3(-150f, 0f, -97f), layout => { layout.Markers = new[] { 27f, 1492f, 2081f, 2772f }; layout.Dome = true; layout.Hall = true; });

        private static GroundLayout SotraBore() => Traced(GroundCourse.SotraBoreIndex, "Sotra Bore", "sotra-bore",
            "Fast sweepers bored through the ice beneath Sotra, out of a cavern pit straight.", new Vector2[]
            {
                new(0, 0), new(11, 22), new(21, 45), new(32, 68), new(42, 90), new(54, 113), new(65, 135), new(77, 157), new(88, 179), new(100, 201),
                new(112, 223), new(128, 241), new(151, 251), new(176, 254), new(201, 255), new(225, 256), new(250, 258), new(274, 266), new(296, 277), new(315, 293),
                new(332, 311), new(349, 330), new(365, 349), new(381, 368), new(398, 387), new(419, 398), new(439, 389), new(452, 367), new(464, 345), new(481, 330),
                new(503, 338), new(511, 361), new(513, 386), new(513, 411), new(511, 436), new(507, 460), new(496, 482), new(477, 498), new(456, 511), new(434, 524),
                new(413, 536), new(391, 549), new(370, 562), new(348, 574), new(327, 587), new(305, 600), new(284, 613), new(262, 625), new(241, 638), new(219, 651),
                new(198, 663), new(177, 676), new(155, 689), new(134, 702), new(112, 714), new(90, 726), new(66, 732), new(42, 726), new(24, 710), new(19, 686),
                new(23, 661), new(23, 636), new(9, 617), new(-14, 612), new(-38, 619), new(-52, 637), new(-51, 662), new(-44, 686), new(-36, 709), new(-29, 733),
                new(-21, 757), new(-13, 781), new(-6, 804), new(5, 827), new(20, 847), new(41, 860), new(65, 865), new(90, 868), new(114, 871), new(139, 876),
                new(163, 882), new(187, 888), new(211, 895), new(235, 901), new(259, 908), new(283, 914), new(308, 921), new(332, 927), new(356, 934), new(380, 939),
                new(405, 938), new(427, 927), new(444, 910), new(457, 888), new(468, 866), new(478, 843), new(488, 820), new(497, 797), new(506, 773), new(514, 750),
                new(521, 726), new(527, 702), new(532, 677), new(537, 653), new(543, 629), new(548, 604), new(556, 580), new(566, 558), new(581, 538), new(595, 517),
                new(601, 494), new(599, 469), new(595, 445), new(592, 420), new(593, 395), new(602, 372), new(619, 354), new(636, 336), new(647, 314), new(651, 289),
                new(641, 267), new(625, 248), new(605, 232), new(587, 216), new(572, 196), new(562, 173), new(554, 149), new(546, 126), new(539, 102), new(531, 78),
                new(523, 54), new(516, 31), new(508, 7), new(501, -17), new(493, -41), new(486, -64), new(478, -88), new(470, -112), new(463, -136), new(455, -159),
                new(447, -183), new(439, -207), new(431, -230), new(422, -254), new(414, -277), new(405, -300), new(396, -324), new(385, -346), new(368, -364), new(347, -378),
                new(323, -383), new(299, -378), new(280, -363), new(263, -344), new(249, -324), new(233, -305), new(214, -288), new(195, -272), new(176, -257), new(156, -241),
                new(138, -224), new(123, -205), new(106, -186), new(83, -182), new(60, -193), new(38, -199), new(15, -189), new(-5, -175), new(-23, -157), new(-36, -136),
                new(-44, -113), new(-46, -88), new(-38, -64), new(-26, -42), new(-13, -21)
            }, new Vector3(299f, 0f, 278f), layout => { layout.Markers = new[] { 27f, 955f, 1969f, 3143f }; layout.Dome = true; layout.Tunnel = true; });

        private static GroundLayout MenrvaDeep() => Traced(GroundCourse.MenrvaDeepIndex, "Menrva Deep", "menrva-deep",
            "A long tunnel straight, a twisting ice-cave middle sector and a stadium hairpin back into the cavern.", new Vector2[]
            {
                new(0, 0), new(10, -23), new(19, -46), new(28, -69), new(38, -93), new(47, -116), new(57, -139), new(66, -162), new(76, -185), new(85, -208),
                new(95, -232), new(104, -255), new(114, -278), new(124, -301), new(133, -324), new(143, -347), new(152, -370), new(162, -393), new(171, -417), new(181, -440),
                new(190, -463), new(200, -486), new(209, -509), new(219, -532), new(229, -555), new(238, -578), new(248, -602), new(258, -625), new(267, -648), new(277, -671),
                new(287, -694), new(297, -717), new(307, -740), new(316, -763), new(325, -786), new(330, -811), new(318, -831), new(296, -842), new(274, -855), new(259, -874),
                new(249, -897), new(240, -920), new(223, -938), new(200, -947), new(175, -951), new(150, -954), new(125, -955), new(100, -956), new(75, -956), new(50, -956),
                new(25, -956), new(0, -956), new(-25, -955), new(-50, -954), new(-75, -954), new(-100, -953), new(-125, -953), new(-150, -952), new(-175, -952), new(-200, -951),
                new(-225, -950), new(-250, -950), new(-275, -950), new(-299, -957), new(-317, -973), new(-328, -996), new(-339, -1018), new(-354, -1038), new(-377, -1047), new(-401, -1041),
                new(-424, -1031), new(-446, -1020), new(-469, -1009), new(-489, -995), new(-503, -975), new(-502, -950), new(-487, -931), new(-464, -920), new(-441, -912), new(-417, -903),
                new(-394, -894), new(-371, -885), new(-347, -877), new(-324, -868), new(-300, -859), new(-277, -850), new(-253, -842), new(-230, -833), new(-207, -823), new(-191, -805),
                new(-185, -781), new(-190, -756), new(-196, -732), new(-192, -708), new(-181, -686), new(-168, -664), new(-158, -641), new(-155, -617), new(-160, -593), new(-172, -571),
                new(-188, -551), new(-203, -531), new(-216, -510), new(-223, -486), new(-222, -461), new(-214, -437), new(-206, -414), new(-198, -390), new(-192, -366), new(-188, -341),
                new(-187, -316), new(-188, -291), new(-189, -266), new(-191, -241), new(-195, -217), new(-202, -192), new(-210, -169), new(-218, -145), new(-227, -122), new(-237, -99),
                new(-247, -76), new(-257, -53), new(-267, -30), new(-276, -7), new(-277, 18), new(-266, 40), new(-249, 59), new(-231, 76), new(-212, 93), new(-194, 110),
                new(-183, 131), new(-194, 152), new(-214, 165), new(-226, 187), new(-236, 210), new(-245, 233), new(-254, 257), new(-251, 280), new(-229, 289), new(-204, 289),
                new(-179, 285), new(-156, 278), new(-133, 266), new(-115, 249), new(-101, 229), new(-89, 207), new(-78, 184), new(-68, 162), new(-58, 139), new(-48, 115),
                new(-39, 92), new(-29, 69), new(-19, 46), new(-10, 23)
            }, new Vector3(-86f, 0f, -379f), layout => { layout.Markers = new[] { 27f, 1158f, 1943f, 2952f }; layout.Dome = true; layout.Tunnel = true; });
    }
}
