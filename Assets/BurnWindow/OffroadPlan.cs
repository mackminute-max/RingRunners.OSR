using UnityEngine;

namespace BurnWindow
{
    // What makes one offroad course: the size of its terrain tile, the road's height profile, where the authored
    // features sit along the route (crests, jumps, whoops, the ford, ice pans, canyon and gully walls, berms, gravel),
    // the timing zones, the landform around it and how the kit dresses it. OffroadGround carves the ground from it
    // and GroundCourse.BuildOffroad places the Blender offroad kit along it. Stations are metres along the route.
    internal sealed class OffroadPlan
    {
        internal readonly struct Span
        {
            internal readonly float Start, End, Fade, Amount;

            internal Span(float start, float end, float fade = 20f, float amount = 1f)
            {
                Start = start;
                End = end;
                Fade = fade;
                Amount = amount;
            }

            internal bool Contains(float s) => s > Start && s < End;
        }

        // A ramp jump. A tabletop raises the ground past the lip to the ramp's height, so a car short of the design
        // speed lands flat on the table and one at it clears the table onto the down slope; a kicker is the ramp alone.
        internal readonly struct Jump
        {
            internal readonly float Lip, RampLength, Rise, Speed, Angle;
            internal readonly bool Table;

            internal Jump(float lip, bool table, float speed)
            {
                Lip = lip;
                Table = table;
                Speed = speed;
                // The two kit ramps: JumpRamp_L (10 m run, 2.679 m rise, 15 degree lip), JumpRamp_S (6 m, 1.058 m, 10).
                RampLength = table ? 10f : 6f;
                Rise = table ? 2.679f : 1.058f;
                Angle = (table ? 15f : 10f) * Mathf.Deg2Rad;
            }

            internal string Ramp => Table ? "JumpRamp_L" : "JumpRamp_S";
        }

        internal readonly struct Run
        {
            internal readonly string Piece;
            internal readonly float From, To, Pitch, Offset;
            internal readonly bool OutsideOnly;

            internal Run(string piece, float from, float to, float pitch, float offset, bool outsideOnly)
            {
                Piece = piece;
                From = from;
                To = to;
                Pitch = pitch;
                Offset = offset;
                OutsideOnly = outsideOnly;
            }
        }

        internal readonly struct Shot
        {
            internal readonly string Name;
            internal readonly float Station, Offset, Height, Look, Pitch;

            internal Shot(string name, float station, float offset, float height, float look, float pitch)
            {
                Name = name;
                Station = station;
                Offset = offset;
                Height = height;
                Look = look;
                Pitch = pitch;
            }
        }

        internal string Key = "dunehammer";

        // The terrain tile: TileSize metres square, Resolution heightmap samples a side (2^n + 1).
        internal float TileSize = 1536f;
        internal int Resolution = 2049;
        internal int SplatResolution = 1024;
        internal int WearSize = 1024;
        internal float Bottom = -30f;
        internal float HeightRange = 190f;

        // Road centre height (m) by station; the course rolls between these.
        internal Vector2[] Elevation;
        internal float[] Crests = { };
        internal Jump[] Jumps = { };
        internal Span[] Whoops = { };
        internal float WhoopsPitch = 8.5f, WhoopsHeight = .36f;
        internal float Ford = float.NaN;
        // How far the methane stream runs either side of the ford.
        internal float StreamReach = 120f;
        internal Span[] IcePans = { };
        // Rock walls: the canyon's (17 m, cliff faces on them) and a gully's (9 m).
        internal Span[] Canyons = { };
        internal Span[] Gullies = { };
        // Bermed corners (bank hard into the turn with a lip outside).
        internal Span[] Berms = { };
        // Gravel road; Amount is the noise bias (higher, more complete), negative uses the second noise field.
        internal Span[] Gravel = { };
        // Where boulders and rubble crowd the road.
        internal Span[] Busy = { };
        // Extra stretches kept to their authored shape (no added roll), such as the start and finish straights.
        internal Span[] Calm = { };
        // Level road: no roll and no bank, such as where a figure-8 crosses itself.
        internal Span[] Flat = { };

        // Timing: the gate stations (the first is the start line) and the zone each one opens.
        internal float[] Markers;
        internal string[] Zones;

        // The outpost paddock beside the start: a levelled pad on the left of the road.
        internal float PaddockStart = 40f, PaddockEnd = 235f, PaddockDepth = 52f;

        // The land around the course.
        internal Vector2 NoiseShift = Vector2.zero;
        internal Vector2 Basin = new(-300f, 180f);
        internal float BasinRadius = 260f, BasinDepth = 6f;
        // Dunes: negative DuneCover keeps Dunehammer's own east-north spread; otherwise a uniform cover 0..1.
        internal float DuneCover = -1f, DuneHeight = 8.5f, DuneLength = 260f, DuneSpacing = 46f;
        internal float Hills = 11f, Knolls = 22f;
        // The ring of high ground that closes the horizon (its inner radius in metres).
        internal float Rim = 520f, RimHeight = 55f;

        // Dressing.
        internal Run[] Runs = { };
        internal (float From, float To, int Side)[] Tapes = { };
        internal (float Station, int Side, string Piece)[] Platforms = { };
        internal float[] NightLamps = { };
        internal Vector3[] Beacons = { };
        internal Rect? WearArea;

        // Light: where the sun hangs in the haze.
        internal Vector3 Sun = new(-.55f, .30f, .62f);
        internal float Haze = 1f;
        internal Shot[] Shots = { };

        internal float LowestRoad
        {
            get
            {
                float low = float.MaxValue;
                foreach (Vector2 key in Elevation)
                    low = Mathf.Min(low, key.y);
                return low;
            }
        }

        internal Jump? FirstTable
        {
            get
            {
                foreach (Jump jump in Jumps)
                    if (jump.Table)
                        return jump;
                return null;
            }
        }

        internal bool InBusy(float s)
        {
            foreach (Span span in Busy)
                if (span.Contains(s))
                    return true;
            return false;
        }

        // ---------- the courses ----------

        // Dunehammer: a rally-cross loop on the edge of the Shangri-La dune sea. Start/finish at the outpost on the
        // south side, then the T1 berm, the Hammer crest, gravel switchbacks down into the basin, the methane ford,
        // the ice pan, the canyon chicane, the hairpin climb, the gully jump, the dune whoops and the final berm.
        internal static OffroadPlan Dunehammer() => new()
        {
            Key = "dunehammer",
            Elevation = new Vector2[]
            {
                new(0, 20), new(250, 20.5f), new(470, 22), new(560, 31), new(598, 34.5f), new(615, 33.2f), new(640, 29.5f),
                new(700, 24), new(760, 22), new(900, 15), new(1050, 7), new(1140, 5), new(1200, 4.6f), new(1460, 5),
                new(1540, 7), new(1720, 14), new(1800, 16), new(1960, 30), new(2030, 30.5f), new(2150, 25.5f),
                new(2300, 24), new(2420, 23), new(2600, 21), new(2700, 20.5f)
            },
            Crests = new[] { 598f },
            Jumps = new[] { new Jump(2040f, true, 29f), new Jump(2718f, false, 31f) },
            Whoops = new[] { new Span(2205f, 2425f, 18f) },
            Ford = 1172f,
            IcePans = new[] { new Span(1215f, 1465f) },
            Canyons = new[] { new Span(1528f, 1735f) },
            Gullies = new[] { new Span(1985f, 2175f) },
            Berms = new[] { new Span(260f, 470f, 30f), new Span(1860f, 1960f, 20f), new Span(2545f, 2705f, 25f) },
            Gravel = new[] { new Span(700f, 1075f, 25f, .9f), new Span(1900f, 2000f, 20f, -.55f) },
            Busy = new[] { new Span(700f, 1075f), new Span(1528f, 1735f) },
            Calm = new[] { new Span(0f, 240f, 20f), new Span(2700f, 1e5f, 20f) },
            Markers = new[] { 27f, 330f, 735f, 960f, 1250f, 1585f, 1870f, 2200f, 2480f },
            Zones = new[] { "Outpost", "T1 berm", "Switchbacks", "Basin", "Ice pan", "Canyon", "Hairpin", "Whoops", "Final berm" },
            Runs = new[]
            {
                new Run("Berm_Plank_Straight", 300f, 455f, 3f, 11.7f, true),
                new Run("Berm_Ice_Straight", 1870f, 1960f, 3f, 11.7f, true),
                new Run("Bale_Straight", 2570f, 2690f, 3.6f, 12.5f, true),
                new Run("Bale_Stack", 1190f, 1212f, 3.6f, 11f, false)
            },
            Tapes = new[] { (60f, 225f, 1), (1880f, 1950f, 1), (2060f, 2130f, -1) },
            Platforms = new[] { (1905f, 1, "Platform_S"), (2095f, -1, "Platform_S"), (1600f, 1, "Platform_S") },
            NightLamps = new[] { 400f, 760f, 1172f, 1340f, 1640f, 1905f, 2040f, 2300f, 2640f },
            Beacons = new[] { new Vector3(-420f, 0f, 420f), new Vector3(430f, 0f, -150f) },
            WearArea = new Rect(-450f, -480f, 900f, 940f),
            Shots = new[]
            {
                new Shot("start", 0f, 3f, 2.6f, 0f, 4f), new Shot("paddock", 120f, 22f, 7f, -110f, 8f),
                new Shot("t1-berm", 300f, -3f, 3f, 10f, 4f), new Shot("crest", 520f, 2f, 3f, 0f, 2f),
                new Shot("switchbacks", 780f, 20f, 18f, -40f, 18f), new Shot("ford", 1127f, 2f, 2.4f, 0f, 3f),
                new Shot("ice-pan", 1260f, -6f, 4f, 10f, 5f), new Shot("canyon", 1560f, 0f, 3f, 0f, 2f),
                new Shot("hairpin", 1850f, 4f, 4f, 15f, 6f), new Shot("gully", 2000f, 0f, 3.5f, 0f, 3f),
                new Shot("gully-side", 2070f, 30f, 10f, -90f, 8f), new Shot("whoops", 2210f, 1f, 2.5f, 0f, 3f),
                new Shot("final-berm", 2560f, 2f, 3f, 10f, 3f)
            }
        };

        // Selk Drop: a short point-to-point sprint off the rim of Selk crater. A fast rim run over the Lip crest, four
        // gravel switchbacks down the crater wall, whoops on the run-out, the methane ford, a tabletop on the crater
        // floor, the floor's ice pan and a kicker into the finish beside the survey camp.
        internal static OffroadPlan SelkDrop() => new()
        {
            Key = "selk-drop",
            Elevation = new Vector2[]
            {
                new(0, 62), new(200, 63), new(330, 65.5f), new(395, 69), new(440, 66), new(484, 62), new(688, 52),
                new(998, 38), new(1254, 27), new(1400, 19), new(1540, 13), new(1600, 10.5f), new(1700, 9.5f),
                new(1830, 10), new(2000, 10.5f), new(2250, 11), new(2557, 12)
            },
            Crests = new[] { 395f },
            Jumps = new[] { new Jump(1790f, true, 27f), new Jump(2380f, false, 31f) },
            Whoops = new[] { new Span(1380f, 1520f, 15f) },
            WhoopsHeight = .32f,
            Ford = 1605f,
            StreamReach = 110f,
            IcePans = new[] { new Span(1930f, 2240f) },
            Berms = new[]
            {
                new Span(445f, 525f, 20f), new Span(625f, 740f, 20f), new Span(940f, 1050f, 20f), new Span(1210f, 1320f, 20f)
            },
            Gravel = new[] { new Span(440f, 1330f, 25f, .9f) },
            Busy = new[] { new Span(440f, 1330f) },
            Calm = new[] { new Span(0f, 240f, 20f), new Span(2420f, 1e5f, 20f) },
            Markers = new[] { 27f, 435f, 1345f, 2502f },
            Zones = new[] { "Rim", "Crater wall", "Crater floor", "Finish" },
            Runs = new[]
            {
                new Run("Berm_Plank_Straight", 455f, 520f, 3f, 11.7f, true),
                new Run("Berm_Ice_Straight", 640f, 735f, 3f, 11.7f, true),
                new Run("Berm_Plank_Straight", 950f, 1045f, 3f, 11.7f, true),
                new Run("Berm_Ice_Straight", 1220f, 1315f, 3f, 11.7f, true),
                new Run("Bale_Stack", 1623f, 1645f, 3.6f, 11f, false),
                new Run("Bale_Straight", 2440f, 2540f, 3.6f, 12.5f, false)
            },
            Tapes = new[] { (60f, 225f, 1), (2420f, 2530f, 1), (1240f, 1310f, -1) },
            Platforms = new[] { (2470f, 1, "Platform_L"), (1800f, -1, "Platform_S"), (700f, -1, "Platform_S") },
            NightLamps = new[] { 395f, 600f, 900f, 1250f, 1605f, 1790f, 2100f, 2380f, 2500f },
            Beacons = new[] { new Vector3(-440f, 0f, 140f), new Vector3(150f, 0f, -520f) },
            Basin = new Vector2(-60f, -120f),
            BasinRadius = 420f,
            BasinDepth = 9f,
            NoiseShift = new Vector2(1310f, -770f),
            DuneCover = .25f,
            Knolls = 26f,
            Rim = 470f,
            RimHeight = 70f,
            Sun = new Vector3(.60f, .26f, -.55f),
            Shots = new[]
            {
                new Shot("start", 0f, 3f, 2.6f, 0f, 4f), new Shot("paddock", 120f, 22f, 7f, -110f, 8f),
                new Shot("crest", 330f, 2f, 3f, 0f, 2f), new Shot("switchbacks", 700f, 30f, 30f, -40f, 25f),
                new Shot("hairpin", 960f, 4f, 4f, 15f, 6f), new Shot("whoops", 1385f, 1f, 2.5f, 0f, 3f),
                new Shot("ford", 1560f, 2f, 2.4f, 0f, 3f), new Shot("jump", 1750f, 0f, 3.5f, 0f, 3f),
                new Shot("jump-side", 1820f, 30f, 10f, -90f, 8f), new Shot("ice-pan", 1990f, -6f, 4f, 10f, 5f),
                new Shot("finish", 2440f, 2f, 3f, 0f, 3f)
            }
        };

        // Ligeia Knot: a small figure-8 on the shore of Ligeia Mare. The two legs cross at the middle on the level;
        // a plank-bermed west loop, an ice-bermed east loop with an ice apex, whoops into the crossing, the methane
        // ford after it and a kicker on the way back.
        internal static OffroadPlan LigeiaKnot() => new()
        {
            Key = "ligeia-knot",
            Elevation = new Vector2[]
            {
                new(0, 6.5f), new(150, 8.5f), new(300, 11.5f), new(450, 8f), new(624, 6f), new(800, 5.2f), new(950, 8f),
                new(1100, 11f), new(1230, 8f), new(1378, 6f)
            },
            Jumps = new[] { new Jump(1225f, true, 26f) },
            Whoops = new[] { new Span(470f, 575f, 15f) },
            Ford = 715f,
            StreamReach = 55f,
            IcePans = new[] { new Span(905f, 1090f) },
            Berms = new[] { new Span(70f, 425f, 30f), new Span(825f, 1180f, 30f) },
            Gravel = new[] { new Span(60f, 440f, 25f, .9f) },
            Busy = new[] { new Span(150f, 350f) },
            Calm = new[] { new Span(0f, 60f, 15f), new Span(1450f, 1e5f, 15f) },
            Flat = new[] { new Span(584f, 664f, 18f), new Span(1338f, 1418f, 18f) },
            Markers = new[] { 27f, 790f },
            Zones = new[] { "West loop", "East loop" },
            Runs = new[]
            {
                new Run("Berm_Plank_Straight", 100f, 400f, 3f, 11.7f, true),
                new Run("Berm_Ice_Straight", 850f, 1160f, 3f, 11.7f, true),
                new Run("Bale_Stack", 735f, 755f, 3.6f, 11f, false)
            },
            Tapes = new[] { (60f, 225f, 1) },
            Platforms = new[] { (500f, 1, "Platform_L"), (1000f, -1, "Platform_S") },
            NightLamps = new[] { 250f, 520f, 715f, 1000f, 1225f },
            Beacons = new[] { new Vector3(0f, 0f, 260f), new Vector3(0f, 0f, -270f) },
            Basin = new Vector2(0f, 0f),
            BasinRadius = 380f,
            BasinDepth = 4f,
            NoiseShift = new Vector2(-2290f, 1450f),
            DuneCover = .3f,
            DuneHeight = 6.5f,
            Hills = 12f,
            Knolls = 20f,
            Rim = 470f,
            RimHeight = 40f,
            Sun = new Vector3(-.2f, .34f, -.9f),
            Shots = new[]
            {
                new Shot("start", 0f, 3f, 2.6f, 0f, 4f), new Shot("west-loop", 240f, 4f, 4f, 15f, 6f),
                new Shot("whoops", 475f, 1f, 2.5f, 0f, 3f), new Shot("crossing", 560f, 2f, 3f, 0f, 3f),
                new Shot("ford", 680f, 2f, 2.4f, 0f, 3f), new Shot("ice-loop", 940f, -6f, 4f, 10f, 5f),
                new Shot("table", 1185f, 1f, 2.6f, 0f, 3f), new Shot("crossing-high", 600f, 40f, 30f, -90f, 30f)
            }
        };

        // Hotei Ring: a long circuit across the Hotei Arcus flow field. The start straight, the Flow hairpin, the
        // climb to the Vent crest, an ice pan across a frozen flow, the ford, the gully tabletop and whoops on the
        // north straight, gravel down into the Fissure canyon chicane and a kicker on the run home.
        internal static OffroadPlan HoteiRing() => new()
        {
            Key = "hotei-ring",
            TileSize = 2048f,
            Resolution = 2049,
            SplatResolution = 2048,
            WearSize = 2048,
            Elevation = new Vector2[]
            {
                new(0, 14), new(400, 15), new(700, 18), new(900, 22), new(1100, 33), new(1170, 39), new(1190, 40),
                new(1240, 37), new(1400, 32), new(1500, 30), new(1800, 30), new(2050, 26), new(2200, 27),
                new(2380, 28), new(2550, 25), new(2800, 24), new(3000, 26), new(3200, 24), new(3400, 21),
                new(3700, 16), new(3950, 14)
            },
            Crests = new[] { 1190f },
            Jumps = new[] { new Jump(2380f, true, 29f), new Jump(3590f, true, 28f) },
            Whoops = new[] { new Span(2560f, 2760f, 18f) },
            Ford = 2045f,
            IcePans = new[] { new Span(250f, 470f) },
            Canyons = new[] { new Span(3000f, 3360f) },
            Gullies = new[] { new Span(2320f, 2510f) },
            Berms = new[] { new Span(700f, 870f, 25f), new Span(1290f, 1420f, 25f) },
            Gravel = new[] { new Span(560f, 1000f, 25f, .9f), new Span(2800f, 3020f, 20f, -.55f) },
            Busy = new[] { new Span(560f, 1000f), new Span(3000f, 3360f) },
            Calm = new[] { new Span(0f, 240f, 20f), new Span(3900f, 1e5f, 20f) },
            Markers = new[] { 27f, 1010f, 2110f, 2990f },
            Zones = new[] { "Flow hairpin", "Vent crest", "North straight", "Fissure canyon" },
            Runs = new[]
            {
                new Run("Berm_Ice_Straight", 730f, 860f, 3f, 11.7f, true),
                new Run("Berm_Plank_Straight", 1300f, 1410f, 3f, 11.7f, true),
                new Run("Bale_Stack", 2063f, 2085f, 3.6f, 11f, false),
                new Run("Bale_Straight", 3620f, 3720f, 3.6f, 12.5f, true)
            },
            Tapes = new[] { (60f, 225f, 1), (740f, 860f, -1), (2400f, 2470f, 1) },
            Platforms = new[] { (780f, -1, "Platform_L"), (2420f, -1, "Platform_S"), (3150f, 1, "Platform_S") },
            NightLamps = new[] { 400f, 780f, 1190f, 350f, 2045f, 2380f, 2700f, 3100f, 3590f },
            Beacons = new[] { new Vector3(-150f, 0f, -150f), new Vector3(700f, 0f, 600f), new Vector3(-650f, 0f, 550f) },
            Basin = new Vector2(150f, -150f),
            BasinRadius = 300f,
            BasinDepth = 5f,
            NoiseShift = new Vector2(3170f, 2410f),
            DuneCover = .2f,
            Hills = 14f,
            Knolls = 30f,
            Rim = 640f,
            RimHeight = 60f,
            Sun = new Vector3(.45f, .32f, .65f),
            Shots = new[]
            {
                new Shot("start", 0f, 3f, 2.6f, 0f, 4f), new Shot("paddock", 120f, 22f, 7f, -110f, 8f),
                new Shot("hairpin", 720f, 4f, 4f, 15f, 6f), new Shot("crest", 1120f, 2f, 3f, 0f, 2f),
                new Shot("ice-pan", 270f, -6f, 4f, 10f, 5f), new Shot("ford", 2000f, 2f, 2.4f, 0f, 3f),
                new Shot("gully", 2340f, 0f, 3.5f, 0f, 3f), new Shot("gully-side", 2410f, 30f, 10f, -90f, 8f),
                new Shot("whoops", 2565f, 1f, 2.5f, 0f, 3f), new Shot("canyon", 3030f, 0f, 3f, 0f, 2f),
                new Shot("table", 3550f, 1f, 2.6f, 0f, 3f)
            }
        };

        // Xanadu Traverse: a medium point-to-point over the Xanadu highlands. Out of the lowland basin, up the Kettle
        // canyon in gravel esses, over the Plateau crest, whoops and an ice pan along the top, the gully tabletop on
        // the way down, the Riverbed ford and a gravel climb with a kicker to the ridge-top finish.
        internal static OffroadPlan XanaduTraverse() => new()
        {
            Key = "xanadu-traverse",
            TileSize = 2048f,
            Resolution = 2049,
            SplatResolution = 2048,
            WearSize = 2048,
            Elevation = new Vector2[]
            {
                new(0, 8), new(250, 9), new(450, 14), new(700, 26), new(900, 38), new(970, 44), new(1000, 46),
                new(1060, 42.5f), new(1300, 44), new(1500, 46), new(1800, 45), new(1950, 40), new(2100, 34),
                new(2250, 30), new(2420, 18), new(2470, 16), new(2550, 18), new(2800, 24), new(3000, 28),
                new(3300, 30), new(3621, 31)
            },
            Crests = new[] { 1000f },
            Jumps = new[] { new Jump(2160f, true, 29f), new Jump(2930f, false, 31f) },
            Whoops = new[] { new Span(1150f, 1350f, 18f) },
            Ford = 2470f,
            IcePans = new[] { new Span(3000f, 3200f) },
            Canyons = new[] { new Span(300f, 560f) },
            Gullies = new[] { new Span(2100f, 2290f) },
            Berms = new[] { new Span(540f, 720f, 25f, .8f), new Span(2000f, 2080f, 20f), new Span(2590f, 2660f, 20f) },
            Gravel = new[] { new Span(420f, 900f, 25f, .9f), new Span(2600f, 2980f, 25f, -.55f) },
            Busy = new[] { new Span(300f, 900f), new Span(2600f, 3000f) },
            Calm = new[] { new Span(0f, 240f, 20f), new Span(3480f, 1e5f, 20f) },
            Markers = new[] { 27f, 910f, 1860f, 2720f, 3566f },
            Zones = new[] { "Kettle canyon", "Plateau", "Descent", "Ridge climb", "Finish" },
            Runs = new[]
            {
                new Run("Berm_Plank_Straight", 550f, 715f, 3f, 11.7f, true),
                new Run("Berm_Ice_Straight", 2005f, 2075f, 3f, 11.7f, true),
                new Run("Bale_Stack", 2488f, 2510f, 3.6f, 11f, false),
                new Run("Bale_Straight", 3500f, 3610f, 3.6f, 12.5f, false)
            },
            Tapes = new[] { (60f, 225f, 1), (3480f, 3600f, 1), (2190f, 2260f, -1) },
            Platforms = new[] { (3540f, 1, "Platform_L"), (2200f, 1, "Platform_S"), (1010f, -1, "Platform_S") },
            NightLamps = new[] { 300f, 600f, 1000f, 1400f, 3100f, 2160f, 2470f, 2930f, 3300f, 3560f },
            Beacons = new[] { new Vector3(-600f, 0f, 300f), new Vector3(300f, 0f, -650f) },
            Basin = new Vector2(-500f, -420f),
            BasinRadius = 380f,
            BasinDepth = 8f,
            NoiseShift = new Vector2(-1730f, -2880f),
            DuneCover = .1f,
            Hills = 15f,
            Knolls = 34f,
            Rim = 700f,
            RimHeight = 70f,
            Sun = new Vector3(-.65f, .28f, -.45f),
            Shots = new[]
            {
                new Shot("start", 0f, 3f, 2.6f, 0f, 4f), new Shot("canyon", 330f, 0f, 3f, 0f, 2f),
                new Shot("esses", 600f, 4f, 4f, 15f, 6f), new Shot("crest", 930f, 2f, 3f, 0f, 2f),
                new Shot("whoops", 1155f, 1f, 2.5f, 0f, 3f), new Shot("ice-pan", 3020f, -6f, 4f, 10f, 5f),
                new Shot("gully", 2120f, 0f, 3.5f, 0f, 3f), new Shot("gully-side", 2190f, 30f, 10f, -90f, 8f),
                new Shot("ford", 2425f, 2f, 2.4f, 0f, 3f), new Shot("climb", 2700f, 2f, 3f, 0f, 3f),
                new Shot("finish", 3480f, 2f, 3f, 0f, 3f)
            }
        };

        // Belet Crossing: the long point-to-point across the Belet dune sea. Fast running between the dune ridges,
        // five crests, two tabletops, two kickers, three sets of whoops, two ice pans between the dunes, the Spill
        // ford, gravel flats and the Gate canyon pass out of the dunes to the finish.
        internal static OffroadPlan BeletCrossing() => new()
        {
            Key = "belet-crossing",
            TileSize = 3072f,
            Resolution = 4097,
            SplatResolution = 2048,
            WearSize = 2048,
            HeightRange = 220f,
            Elevation = new Vector2[]
            {
                new(0, 12), new(500, 14), new(850, 22), new(900, 26), new(950, 23), new(1400, 16), new(1650, 24),
                new(1700, 27), new(1760, 23), new(2000, 18), new(2200, 18), new(2450, 20), new(2700, 22),
                new(2880, 29), new(2900, 30), new(2950, 27), new(3300, 20), new(3700, 14), new(3900, 10),
                new(4100, 15), new(4180, 22), new(4200, 24), new(4260, 21), new(4700, 16), new(5000, 18),
                new(5250, 24), new(5300, 27), new(5360, 24), new(5600, 17), new(5900, 17), new(6100, 22),
                new(6400, 28), new(6714, 32)
            },
            Crests = new[] { 900f, 1700f, 2900f, 4200f, 5300f },
            Jumps = new[]
            {
                new Jump(2470f, true, 29f), new Jump(3600f, false, 31f), new Jump(5000f, true, 29f), new Jump(6080f, false, 31f)
            },
            Whoops = new[] { new Span(1100f, 1300f, 18f), new Span(3100f, 3350f, 18f), new Span(4500f, 4700f, 18f) },
            Ford = 3900f,
            IcePans = new[] { new Span(1400f, 1640f), new Span(5560f, 5880f) },
            Canyons = new[] { new Span(6280f, 6600f) },
            Gullies = new[] { new Span(2410f, 2600f), new Span(4940f, 5130f) },
            Berms = new[] { new Span(2150f, 2300f, 25f, .8f), new Span(4280f, 4420f, 25f, .8f), new Span(6420f, 6520f, 20f) },
            Gravel = new[] { new Span(2700f, 3500f, 25f, .9f), new Span(4750f, 5200f, 25f, -.55f) },
            Busy = new[] { new Span(2700f, 3100f), new Span(6280f, 6600f) },
            Calm = new[] { new Span(0f, 240f, 20f), new Span(6560f, 1e5f, 20f) },
            Markers = new[] { 27f, 1370f, 2800f, 4000f, 5420f, 6659f },
            Zones = new[] { "Dune run", "Interdune ice", "Gravel flats", "Spill ford", "Southern dunes", "Finish" },
            Runs = new[]
            {
                new Run("Berm_Plank_Straight", 2160f, 2290f, 3f, 11.7f, true),
                new Run("Berm_Ice_Straight", 4290f, 4410f, 3f, 11.7f, true),
                new Run("Bale_Stack", 3918f, 3940f, 3.6f, 11f, false),
                new Run("Bale_Straight", 6600f, 6700f, 3.6f, 12.5f, false)
            },
            Tapes = new[] { (60f, 225f, 1), (6600f, 6700f, 1), (2490f, 2560f, -1), (5020f, 5090f, 1) },
            Platforms = new[] { (6640f, 1, "Platform_L"), (2510f, 1, "Platform_S"), (5040f, -1, "Platform_S"), (3920f, 1, "Platform_S") },
            NightLamps = new[] { 450f, 900f, 1700f, 2050f, 2470f, 2900f, 3600f, 3900f, 4200f, 5000f, 5300f, 5700f, 6080f, 6450f, 6650f },
            Beacons = new[] { new Vector3(-300f, 0f, -500f), new Vector3(400f, 0f, 250f), new Vector3(-500f, 0f, 750f) },
            Basin = new Vector2(500f, -300f),
            BasinRadius = 400f,
            BasinDepth = 6f,
            NoiseShift = new Vector2(4410f, -3330f),
            DuneCover = 1f,
            DuneHeight = 13f,
            DuneLength = 320f,
            DuneSpacing = 70f,
            Hills = 8f,
            Knolls = 10f,
            Rim = 1250f,
            RimHeight = 60f,
            Sun = new Vector3(-.75f, .22f, .35f),
            Haze = 1.1f,
            Shots = new[]
            {
                new Shot("start", 0f, 3f, 2.6f, 0f, 4f), new Shot("crest", 840f, 2f, 3f, 0f, 2f),
                new Shot("whoops", 1105f, 1f, 2.5f, 0f, 3f), new Shot("ice-pan", 1430f, -6f, 4f, 10f, 5f),
                new Shot("gully", 2430f, 0f, 3.5f, 0f, 3f), new Shot("gravel", 2750f, 2f, 3f, 0f, 3f),
                new Shot("ford", 3855f, 2f, 2.4f, 0f, 3f), new Shot("dunes-high", 4600f, 60f, 40f, -90f, 20f),
                new Shot("tabletop", 4960f, 0f, 3.5f, 0f, 3f), new Shot("canyon", 6300f, 0f, 3f, 0f, 2f),
                new Shot("finish", 6600f, 2f, 3f, 0f, 3f)
            }
        };
    }
}
