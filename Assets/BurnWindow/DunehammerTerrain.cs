using System;
using System.Threading.Tasks;
using UnityEngine;

namespace BurnWindow
{
    // Builds Dunehammer's ground (plans/offroad-course.md, section 3): a 1.5 km Unity Terrain tile shaped from layered,
    // domain-warped noise (long east-west dunes, a basin, hills and a rim of high ground), softened by thermal
    // erosion, with the course carved into it so the road rolls with the land, banks into berms and carries the
    // crest, ford, ice pan, canyon, gully jump and whoops. Four painted layers (dirt, gravel, ice, slush) are both the
    // look and the per-wheel surface map. Generated at load from fixed seeds, so every run builds the same course.
    internal sealed class DunehammerTerrain
    {
        internal const float TileSize = 1536f;
        internal const int Resolution = 2049;
        internal const int SplatResolution = 1024;
        internal const float Bottom = -30f;
        internal const float HeightRange = 190f;
        private const float Cell = TileSize / (Resolution - 1);
        private const float Half = TileSize * .5f;
        private const float Corridor = 70f;

        // Course stations of the authored features.
        internal const float CrestStation = 598f;
        internal const float FordStation = 1172f;
        internal const float IcePanStart = 1215f, IcePanEnd = 1465f;
        internal const float CanyonStart = 1528f, CanyonEnd = 1735f;
        internal const float HairpinStart = 1860f, HairpinEnd = 1960f;
        internal const float GullyStart = 1985f, GullyEnd = 2175f;
        internal const float GullyLip = 2040f, GullyRampLength = 10f, GullyRampRise = 2.679f;
        internal const float WhoopsStart = 2205f, WhoopsEnd = 2425f, WhoopsPitch = 8.5f, WhoopsHeight = .36f;
        internal const float KickerLip = 2718f, KickerRampLength = 6f, KickerRampRise = 1.058f;
        internal const float SwitchbacksStart = 700f, SwitchbacksEnd = 1075f;
        internal const float GullyDesignSpeed = 29f;
        internal const float PaddockStart = 40f, PaddockEnd = 235f, PaddockDepth = 52f;
        // The jumps are shaped for Earth gravity, the Ground default.
        private const float Gravity = 9.81f;
        private const float GullyAngle = 15f * Mathf.Deg2Rad;

        // Road height (m) through the lap, by station; the course rolls between these.
        private static readonly Vector2[] Elevation =
        {
            new(0, 20), new(250, 20.5f), new(470, 22), new(560, 31), new(598, 34.5f), new(615, 33.2f), new(640, 29.5f),
            new(700, 24), new(760, 22), new(900, 15), new(1050, 7), new(1140, 5), new(1200, 4.6f), new(1460, 5),
            new(1540, 7), new(1720, 14), new(1800, 16), new(1960, 30), new(2030, 30.5f), new(2150, 25.5f),
            new(2300, 24), new(2420, 23), new(2600, 21), new(2700, 20.5f)
        };

        private readonly Vector3[] centers;
        private readonly Vector3[] rights;
        private readonly float[] stations;
        private readonly float[] tilts;
        private readonly float length, roadHalf;

        internal float[] Heights { get; }              // Resolution x Resolution, absolute metres
        internal float[] Splat { get; }                // SplatResolution^2 x 4 weights
        internal float[] RoadHeights { get; }          // the road centre height at each course sample
        internal float[] Tilts => tilts;
        internal Vector3 Origin => new(-Half, Bottom, -Half);

        // Per heightmap cell: nearest station and signed offset across the road, or NaN outside the corridor.
        private readonly float[] cellStation, cellOffset;

        internal DunehammerTerrain(Vector3[] centers, Vector3[] forwards, float[] stations, float roadHalf)
        {
            this.centers = centers;
            this.stations = stations;
            this.roadHalf = roadHalf;
            length = stations[^1];
            rights = new Vector3[centers.Length];
            for (int i = 0; i < centers.Length; i++)
                rights[i] = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(forwards[i], Vector3.up).normalized);
            tilts = new float[centers.Length];
            RoadHeights = new float[centers.Length];
            for (int i = 0; i < centers.Length; i++)
            {
                tilts[i] = BankAt(i);
                RoadHeights[i] = Road(stations[i], centers[i]);
            }

            Heights = new float[Resolution * Resolution];
            cellStation = new float[Resolution * Resolution];
            cellOffset = new float[Resolution * Resolution];
            Splat = new float[SplatResolution * SplatResolution * 4];
            BuildCorridor();
            BuildLand();
            Carve();
            Erode(10);
            Paint();
        }

        // ---------- the road ----------

        private static float Smooth(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);
        private static float Window(float s, float a, float b, float fade) =>
            Smooth((s - a) / fade) * Smooth((b - s) / fade);

        // Distance along the lap from a to b, forwards, on the closed loop.
        private float Ahead(float from, float to) => Mathf.Repeat(to - from, length);

        private float BaseElevation(float s)
        {
            s = Mathf.Repeat(s, length);
            int n = Elevation.Length;
            // The profile wraps round the lap: two keys from each end are repeated past the other.
            var keys = new Vector2[n + 4];
            keys[0] = Elevation[n - 2] - new Vector2(length, 0f);
            keys[1] = Elevation[n - 1] - new Vector2(length, 0f);
            for (int k = 0; k < n; k++)
                keys[k + 2] = Elevation[k];
            keys[n + 2] = Elevation[0] + new Vector2(length, 0f);
            keys[n + 3] = Elevation[1] + new Vector2(length, 0f);
            int i = 1;
            while (i < keys.Length - 3 && keys[i + 1].x <= s)
                i++;
            Vector2 p0 = keys[i - 1], p1 = keys[i], p2 = keys[i + 1], p3 = keys[i + 2];
            float span = Mathf.Max(.01f, p2.x - p1.x);
            float t = Mathf.Clamp01((s - p1.x) / span);
            // Hermite with slopes from the neighbours, flattened at peaks and dips so they stay where they are put.
            float m1 = (p2.y - p0.y) / Mathf.Max(.01f, p2.x - p0.x) * span;
            float m2 = (p3.y - p1.y) / Mathf.Max(.01f, p3.x - p1.x) * span;
            if ((p1.y - p0.y) * (p2.y - p1.y) <= 0f) m1 = 0f;
            if ((p2.y - p1.y) * (p3.y - p2.y) <= 0f) m2 = 0f;
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * p1.y + (t3 - 2f * t2 + t) * m1 + (-2f * t3 + 3f * t2) * p2.y + (t3 - t2) * m2;
        }

        // Where the course should keep its own shape (no added roll): jumps, the ford, the ice pan, the start.
        private float Calm(float s)
        {
            float calm = Mathf.Max(Window(s, 0f, 240f, 20f), Window(s, 2700f, length + 1f, 20f));
            calm = Mathf.Max(calm, Window(s, 560f, 660f, 25f));
            calm = Mathf.Max(calm, Window(s, FordStation - 40f, FordStation + 40f, 15f));
            calm = Mathf.Max(calm, Window(s, IcePanStart, IcePanEnd, 25f));
            calm = Mathf.Max(calm, Window(s, GullyLip - 70f, GullyLip + 100f, 20f));
            calm = Mathf.Max(calm, Window(s, WhoopsStart, WhoopsEnd, 15f));
            calm = Mathf.Max(calm, Window(s, KickerLip - 60f, KickerLip + 60f, 15f));
            return calm;
        }

        // The road centre height at a station: the authored profile, some of the land's own roll, and the features.
        internal float Road(float s, Vector3 at)
        {
            s = Mathf.Repeat(s, length);
            float h = BaseElevation(s);
            // Keep about 40% of the dunes' roll, so the course rises and falls with the land.
            h += (1f - Calm(s)) * 1.3f * Noise.Fbm(s / 70f, 3.7f, 3);

            // Dune whoops: rollers about 8.5 m apart.
            float whoops = Window(s, WhoopsStart, WhoopsEnd, 18f);
            if (whoops > 0f)
                h += whoops * WhoopsHeight * (.5f - .5f * Mathf.Cos(2f * Mathf.PI * (s - WhoopsStart) / WhoopsPitch));
            // Methane ford: the road dips through the stream bed.
            h -= .8f * Window(s, FordStation - 14f, FordStation + 14f, 9f);
            h += Gully(s - GullyLip);
            return h;
        }

        // Gully jump, by distance past the ramp lip (design speed 29 m/s, 15 degree lip, Earth gravity). It is a
        // tabletop: past the lip the ground stays at lip height, so a car short of the design speed lands flat on
        // the table, and at the design speed it clears the table and lands on the down slope.
        private static float Gully(float x)
        {
            if (x <= 0f || x >= TableEnd + 16f)
                return 0f;
            if (x < TableEnd)
                return GullyRampRise;
            return Hermite(GullyRampRise, 0f, 0f, 0f, (x - TableEnd) / 16f, 16f);
        }

        // Where the table ends: just short of where the design-speed flight comes back down to lip height.
        private static readonly float TableEnd = FlightBack() - 6f;

        private static float FlightBack()
        {
            float x = 1f;
            while (x < 120f && LandingArc(x) > GullyRampRise)
                x += .5f;
            return x;
        }

        private static float LandingArc(float x)
        {
            float v = GullyDesignSpeed, c = Mathf.Cos(GullyAngle);
            return GullyRampRise + x * Mathf.Tan(GullyAngle) - Gravity * x * x / (2f * v * v * c * c);
        }

        private static float Hermite(float a, float slopeA, float b, float slopeB, float t, float span)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * slopeA * span + (-2f * t3 + 3f * t2) * b +
                (t3 - t2) * slopeB * span;
        }

        private float Curvature(int i)
        {
            int n = centers.Length - 1;
            int a = (i - 6 + n) % n, b = (i + 6) % n;
            Vector3 fa = Vector3.ProjectOnPlane(centers[(a + 1) % n] - centers[a], Vector3.up);
            Vector3 fb = Vector3.ProjectOnPlane(centers[(b + 1) % n] - centers[b], Vector3.up);
            float span = Mathf.Max(1f, Ahead(stations[a], stations[b]));
            return Vector3.SignedAngle(fa, fb, Vector3.up) * Mathf.Deg2Rad / span;
        }

        // Berm sections bank hard into the turn; elsewhere the road leans a little with the corners.
        private float Berm(float s) => Mathf.Max(Mathf.Max(Window(s, 260f, 470f, 30f), Window(s, HairpinStart, HairpinEnd, 20f)),
            Mathf.Max(Window(s, 2545f, 2705f, 25f), .45f * Window(s, CanyonStart, CanyonEnd, 20f)));

        private float BankAt(int i)
        {
            float s = stations[i];
            float curvature = Curvature(i);
            float calm = Mathf.Max(Window(s, GullyLip - 30f, GullyLip + 90f, 10f), Window(s, KickerLip - 25f, KickerLip + 20f, 8f));
            float gain = Mathf.Lerp(250f, 1100f, Berm(s)) * (1f - calm);
            float limit = Mathf.Lerp(5f, 15f, Berm(s));
            // A right turn (positive curvature) raises the left side: negative tilt.
            return Mathf.Clamp(-curvature * Mathf.Rad2Deg * gain / 57.3f, -limit, limit);
        }

        // ---------- the corridor around the course ----------

        private void BuildCorridor()
        {
            for (int i = 0; i < cellStation.Length; i++)
            {
                cellStation[i] = float.NaN;
                cellOffset[i] = float.PositiveInfinity;
            }
            int n = centers.Length - 1;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = centers[i], b = centers[i + 1];
                Vector2 pa = new(a.x, a.z), pb = new(b.x, b.z);
                Vector2 seg = pb - pa;
                float segLength = seg.magnitude;
                if (segLength < .001f)
                    continue;
                Vector2 dir = seg / segLength;
                Vector2 rightDir = new(dir.y, -dir.x);
                int x0 = CellIndex(Mathf.Min(pa.x, pb.x) - Corridor), x1 = CellIndex(Mathf.Max(pa.x, pb.x) + Corridor);
                int z0 = CellIndex(Mathf.Min(pa.y, pb.y) - Corridor), z1 = CellIndex(Mathf.Max(pa.y, pb.y) + Corridor);
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new(x * Cell - Half, z * Cell - Half);
                        Vector2 rel = p - pa;
                        float t = Mathf.Clamp(Vector2.Dot(rel, dir), 0f, segLength);
                        Vector2 closest = pa + dir * t;
                        float distance = Vector2.Distance(p, closest);
                        int k = z * Resolution + x;
                        if (distance >= Corridor || distance >= Mathf.Abs(cellOffset[k]))
                            continue;
                        float side = Mathf.Sign(Vector2.Dot(rel, rightDir));
                        cellOffset[k] = side * distance;
                        cellStation[k] = stations[i] + t;
                    }
            }
        }

        private static int CellIndex(float world) => Mathf.Clamp(Mathf.RoundToInt((world + Half) / Cell), 0, Resolution - 1);

        // Interpolated course sample data at a station.
        private void AtStation(float s, out float road, out float tilt)
        {
            s = Mathf.Repeat(s, length);
            int index = Array.BinarySearch(stations, s);
            if (index >= 0)
            {
                road = RoadHeights[index];
                tilt = tilts[index];
                return;
            }
            int next = Mathf.Min(~index, stations.Length - 1);
            int prev = Mathf.Max(0, next - 1);
            float t = Mathf.InverseLerp(stations[prev], stations[next], s);
            road = Mathf.Lerp(RoadHeights[prev], RoadHeights[next], t);
            tilt = Mathf.Lerp(tilts[prev], tilts[next], t);
        }

        internal float RoadHeightAt(float station)
        {
            AtStation(station, out float road, out _);
            return road;
        }

        // ---------- the land ----------

        private void BuildLand()
        {
            // A coarse field of the course's own heights, so the land rises and falls with it.
            const int coarse = 97;
            float coarseCell = TileSize / (coarse - 1);
            var field = new float[coarse * coarse];
            var distance = new float[coarse * coarse];
            int samples = 0;
            var points = new Vector3[centers.Length / 3 + 1];
            for (int i = 0; i < centers.Length - 1; i += 3)
                points[samples++] = new Vector3(centers[i].x, RoadHeights[i], centers[i].z);
            Parallel.For(0, coarse, z =>
            {
                for (int x = 0; x < coarse; x++)
                {
                    float px = x * coarseCell - Half, pz = z * coarseCell - Half;
                    float weights = 0f, sum = 0f, nearest = float.MaxValue;
                    for (int i = 0; i < samples; i++)
                    {
                        float dx = points[i].x - px, dz = points[i].z - pz;
                        float d2 = dx * dx + dz * dz;
                        nearest = Mathf.Min(nearest, d2);
                        float w = 1f / ((d2 + 900f) * (d2 + 900f));
                        weights += w;
                        sum += w * points[i].y;
                    }
                    field[z * coarse + x] = sum / weights;
                    distance[z * coarse + x] = Mathf.Sqrt(nearest);
                }
            });

            Parallel.For(0, Resolution, z =>
            {
                for (int x = 0; x < Resolution; x++)
                {
                    float px = x * Cell - Half, pz = z * Cell - Half;
                    float fx = (px + Half) / coarseCell, fz = (pz + Half) / coarseCell;
                    float course = Bilinear(field, coarse, fx, fz);
                    float away = Bilinear(distance, coarse, fx, fz);
                    Heights[z * Resolution + x] = course + Land(px, pz, away);
                }
            });
        }

        private static float Bilinear(float[] grid, int size, float fx, float fz)
        {
            int x0 = Mathf.Clamp((int)fx, 0, size - 2), z0 = Mathf.Clamp((int)fz, 0, size - 2);
            float tx = Mathf.Clamp01(fx - x0), tz = Mathf.Clamp01(fz - z0);
            float a = Mathf.Lerp(grid[z0 * size + x0], grid[z0 * size + x0 + 1], tx);
            float b = Mathf.Lerp(grid[(z0 + 1) * size + x0], grid[(z0 + 1) * size + x0 + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        // The landform around the course: quiet near the road, wilder further out, with a ring of high ground.
        private static float Land(float x, float z, float away)
        {
            float wild = Smooth((away - 30f) / 150f);
            // Domain warp so nothing lines up.
            float wx = x + 38f * Noise.Fbm(x / 260f, z / 260f + 11.3f, 3);
            float wz = z + 38f * Noise.Fbm(x / 260f + 7.1f, z / 260f, 3);
            // Long east-west dunes (crests run east-west), strongest in the east and north.
            float duneZone = Smooth((wx + 120f) / 380f) * .7f + .3f * Smooth((wz - 100f) / 300f);
            float dunes = Noise.Ridged(wx / 260f, wz / 46f, 4) * 8.5f * duneZone;
            // Rolling hills and a basin to the west.
            float hills = Noise.Fbm(wx / 210f, wz / 210f, 5) * 11f;
            float basin = -6f * Smooth(1f - Vector2.Distance(new Vector2(x, z), new Vector2(-300f, 180f)) / 260f);
            // Bedrock knolls.
            float knolls = Mathf.Max(0f, Noise.Fbm(wx / 120f + 3.3f, wz / 120f, 4) - .25f) * 22f;
            float local = (dunes + hills + knolls) * Mathf.Lerp(.25f, 1f, wild) + basin * Smooth((away - 20f) / 60f);
            // The ring of high ground that closes the horizon.
            float r = Mathf.Max(new Vector2(x * .92f, z).magnitude, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) * .97f);
            float rim = Smooth((r - 520f) / 230f) * (55f + 45f * Noise.Fbm(wx / 160f, wz / 160f + 5f, 4)) +
                Smooth((r - 640f) / 120f) * 30f * Mathf.Abs(Noise.Fbm(wx / 90f, wz / 90f, 3));
            return local + rim;
        }

        // ---------- carving the course into the land ----------

        private void Carve()
        {
            Parallel.For(0, Resolution, z =>
            {
                for (int x = 0; x < Resolution; x++)
                {
                    int k = z * Resolution + x;
                    float s = cellStation[k];
                    float px = x * Cell - Half, pz = z * Cell - Half;
                    float land = Heights[k] + Walls(s, cellOffset[k]) + Stream(px, pz);
                    if (float.IsNaN(s))
                    {
                        Heights[k] = land;
                        continue;
                    }
                    float d = cellOffset[k];
                    float ad = Mathf.Abs(d);
                    AtStation(s, out float road, out float tilt);
                    // The road plane tilted by its bank; beyond the edge the bank keeps rising on berms (a lip).
                    float across = Mathf.Clamp(d, -roadHalf - 4f, roadHalf + 4f);
                    float surface = road + across * Mathf.Sin(tilt * Mathf.Deg2Rad);
                    float berm = Berm(s);
                    float outside = tilt * d > 0f ? 1f : 0f;
                    surface += berm * outside * 1.3f * Window(ad, roadHalf + .4f, roadHalf + 6f, 2f);
                    // Micro-relief the suspension can feel: a few centimetres over a few metres.
                    float micro = .07f * Noise.Fbm(px / 3.1f, pz / 3.1f, 2) + .05f * Noise.Fbm(px / 6.3f + 9f, pz / 6.3f, 2);
                    if (s > IcePanStart && s < IcePanEnd)
                        micro *= .3f;
                    surface += micro * (1f - Smooth((ad - roadHalf) / 3f) * .4f);
                    // Shoulders blend to the land over 16-34 m, wider where the noise says so.
                    float shoulder = 16f + 18f * (.5f + .5f * Noise.Fbm(px / 90f, pz / 90f + 3f, 2));
                    if (s > IcePanStart - 30f && s < IcePanEnd + 30f)
                        shoulder += 22f * Window(s, IcePanStart - 30f, IcePanEnd + 30f, 30f);
                    float blend = Smooth((ad - roadHalf - 1.5f) / shoulder);
                    // Run-off at road level near the edge; the ice pan stays flat wide of the line.
                    if (s > IcePanStart - 30f && s < IcePanEnd + 30f)
                        blend *= 1f - .9f * Window(s, IcePanStart - 30f, IcePanEnd + 30f, 30f) * (1f - Smooth((ad - 20f) / 25f));
                    float carved = Mathf.Lerp(surface, land, blend);
                    // The outpost paddock: a levelled pad south of the start straight.
                    float pad = Window(s, PaddockStart, PaddockEnd, 18f) * Window(-d, roadHalf + 6f, PaddockDepth, 8f);
                    Heights[k] = Mathf.Lerp(carved, road + .1f, pad);
                }
            });
        }

        // Rock walls rising beside the canyon chicane and the gully, for the cliff faces to stand on.
        private float Walls(float s, float d)
        {
            if (float.IsNaN(s))
                return 0f;
            float ad = Mathf.Abs(d);
            float canyon = Window(s, CanyonStart, CanyonEnd, 30f);
            float gully = Window(s, GullyStart, GullyEnd, 25f);
            float wall = 0f;
            if (canyon > 0f)
                wall += canyon * 17f * Smooth((ad - roadHalf - 5f) / 7f) * (1f - Smooth((ad - 38f) / 30f));
            if (gully > 0f)
                wall += gully * 9f * Smooth((ad - roadHalf - 6f) / 8f) * (1f - Smooth((ad - 40f) / 25f));
            return wall;
        }

        // The methane stream that the ford crosses: a meandering channel across the basin.
        private Vector3 fordCenter, fordAcross;
        private bool fordReady;

        private void PrepareFord()
        {
            int i = Array.BinarySearch(stations, FordStation);
            i = i < 0 ? ~i : i;
            fordCenter = centers[Mathf.Clamp(i, 0, centers.Length - 1)];
            fordAcross = rights[Mathf.Clamp(i, 0, centers.Length - 1)];
            fordReady = true;
        }

        internal Vector3 FordCenter
        {
            get
            {
                if (!fordReady) PrepareFord();
                return fordCenter;
            }
        }

        internal Vector3 FordAcross
        {
            get
            {
                if (!fordReady) PrepareFord();
                return fordAcross;
            }
        }

        // Signed distance from the stream's centre line, and how far along it.
        internal float StreamDistance(float x, float z, out float along)
        {
            Vector3 rel = new Vector3(x, 0f, z) - FordCenter;
            along = Vector3.Dot(rel, FordAcross);
            Vector3 flow = Vector3.Cross(FordAcross, Vector3.up);
            float meander = 9f * Noise.Fbm(along / 70f, 2.2f, 2);
            return Vector3.Dot(rel, flow) - meander;
        }

        private float Stream(float x, float z)
        {
            float across = StreamDistance(x, z, out float along);
            float reach = 1f - Smooth((Mathf.Abs(along) - 120f) / 60f);
            if (reach <= 0f)
                return 0f;
            return -1.7f * reach * (1f - Smooth((Mathf.Abs(across) - 4f) / 9f));
        }

        // ---------- thermal erosion ----------

        // Material slides off slopes steeper than about 37 degrees, so ridges and walls settle naturally.
        // The road corridor is left as carved.
        private void Erode(int passes)
        {
            float talus = Cell * .75f;
            var next = new float[Heights.Length];
            for (int pass = 0; pass < passes; pass++)
            {
                float[] h = Heights;
                Parallel.For(1, Resolution - 1, z =>
                {
                    for (int x = 1; x < Resolution - 1; x++)
                    {
                        int k = z * Resolution + x;
                        float here = h[k];
                        float change = 0f;
                        change += Transfer(h[k - 1], here, talus);
                        change += Transfer(h[k + 1], here, talus);
                        change += Transfer(h[k - Resolution], here, talus);
                        change += Transfer(h[k + Resolution], here, talus);
                        float keep = float.IsNaN(cellStation[k]) ? 0f : 1f - Smooth((Mathf.Abs(cellOffset[k]) - roadHalf - 3f) / 6f);
                        next[k] = here + change * (1f - keep);
                    }
                });
                for (int x = 0; x < Resolution; x++)
                {
                    next[x] = h[x];
                    next[(Resolution - 1) * Resolution + x] = h[(Resolution - 1) * Resolution + x];
                    next[x * Resolution] = h[x * Resolution];
                    next[x * Resolution + Resolution - 1] = h[x * Resolution + Resolution - 1];
                }
                Array.Copy(next, Heights, Heights.Length);
            }
        }

        private static float Transfer(float neighbour, float here, float talus)
        {
            float diff = neighbour - here;
            if (diff > talus) return .2f * (diff - talus);
            if (diff < -talus) return .2f * (diff + talus);
            return 0f;
        }

        // ---------- painting ----------

        internal float HeightAt(float x, float z)
        {
            float fx = (x + Half) / Cell, fz = (z + Half) / Cell;
            return Bilinear(Heights, Resolution, fx, fz);
        }

        private void Paint()
        {
            float texel = TileSize / SplatResolution;
            Parallel.For(0, SplatResolution, row =>
            {
                for (int col = 0; col < SplatResolution; col++)
                {
                    float px = (col + .5f) * texel - Half, pz = (row + .5f) * texel - Half;
                    int cx = CellIndex(px), cz = CellIndex(pz);
                    int k = cz * Resolution + cx;
                    float s = cellStation[k];
                    float d = float.IsNaN(s) ? float.PositiveInfinity : Mathf.Abs(cellOffset[k]);
                    // Slope from the heightmap.
                    int xa = Mathf.Max(0, cx - 1), xb = Mathf.Min(Resolution - 1, cx + 1);
                    int za = Mathf.Max(0, cz - 1), zb = Mathf.Min(Resolution - 1, cz + 1);
                    float gx = (Heights[cz * Resolution + xb] - Heights[cz * Resolution + xa]) / ((xb - xa) * Cell);
                    float gz = (Heights[zb * Resolution + cx] - Heights[za * Resolution + cx]) / ((zb - za) * Cell);
                    float slope = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
                    float height = Heights[k];
                    float n1 = Noise.Fbm(px / 7f, pz / 7f, 3), n2 = Noise.Fbm(px / 23f + 4f, pz / 23f, 3);

                    // Off the course: dirt on the flats, gravel lower down and on rougher slopes, bare ice bedrock on
                    // steep ground and knoll tops, methane-soaked slush in the stream.
                    float dirt = 1f, gravel = 0f, ice = 0f, slush = 0f;
                    gravel = Smooth((slope - 14f + 8f * n1) / 10f) * .8f + Smooth((10f - height + 6f * n2) / 6f) * .7f;
                    ice = Smooth((slope - 31f + 6f * n1) / 7f);
                    float across = StreamDistance(px, pz, out float along);
                    float reach = 1f - Smooth((Mathf.Abs(along) - 120f) / 60f);
                    slush = reach * (1f - Smooth((Mathf.Abs(across) - 6f - 3f * n1) / 4f));

                    if (!float.IsNaN(s))
                    {
                        // The course surface, blended into the land over a couple of metres with a noisy edge.
                        CourseSurface(Mathf.Repeat(s, length), n1, n2, out float cd, out float cg, out float ci, out float cs);
                        float edge = roadHalf + 2.5f + 2.5f * n1;
                        if (s > IcePanStart - 40f && s < IcePanEnd + 40f)
                            edge += 26f * Window(s, IcePanStart - 10f, IcePanEnd + 10f, 25f) * (.75f + .25f * n2);
                        float w = 1f - Smooth((d - edge) / 3.5f);
                        dirt = Mathf.Lerp(dirt, cd, w);
                        gravel = Mathf.Lerp(gravel, cg, w);
                        ice = Mathf.Lerp(ice, ci, w);
                        slush = Mathf.Lerp(slush, cs, w);
                        // Loose gravel collects on the outside of the road edge.
                        float verge = Window(d, roadHalf - .5f, roadHalf + 3f, 1.5f) * Smooth(.3f + n1);
                        gravel = Mathf.Max(gravel, verge * .7f * (1f - ice));
                    }

                    float sum = dirt + gravel + ice + slush;
                    int o = (row * SplatResolution + col) * 4;
                    Splat[o] = dirt / sum;
                    Splat[o + 1] = gravel / sum;
                    Splat[o + 2] = ice / sum;
                    Splat[o + 3] = slush / sum;
                }
            });
        }

        // The driving surface by sector.
        private void CourseSurface(float s, float n1, float n2, out float dirt, out float gravel, out float ice, out float slush)
        {
            gravel = Window(s, SwitchbacksStart, SwitchbacksEnd, 25f) * Smooth(.9f + n1 * .6f);
            gravel = Mathf.Max(gravel, Window(s, HairpinStart + 40f, HairpinEnd + 40f, 20f) * Smooth(.55f + n2));
            ice = Window(s, IcePanStart, IcePanEnd, 22f) * Smooth(1.2f + n1 * .8f);
            slush = Window(s, FordStation - 15f, FordStation + 15f, 5f);
            dirt = Mathf.Max(0f, 1f - gravel - ice - slush);
        }

        // Layer weights at a world point (bilinear), for the wheels.
        internal void Weights(float x, float z, out float dirt, out float gravel, out float ice, out float slush)
        {
            float texel = TileSize / SplatResolution;
            float fx = (x + Half) / texel - .5f, fz = (z + Half) / texel - .5f;
            int x0 = Mathf.Clamp((int)Mathf.Floor(fx), 0, SplatResolution - 2), z0 = Mathf.Clamp((int)Mathf.Floor(fz), 0, SplatResolution - 2);
            float tx = Mathf.Clamp01(fx - x0), tz = Mathf.Clamp01(fz - z0);
            int a = (z0 * SplatResolution + x0) * 4, b = a + 4, c = a + SplatResolution * 4, e = c + 4;
            float W(int layer) => Mathf.Lerp(Mathf.Lerp(Splat[a + layer], Splat[b + layer], tx),
                Mathf.Lerp(Splat[c + layer], Splat[e + layer], tx), tz);
            dirt = W(0);
            gravel = W(1);
            ice = W(2);
            slush = W(3);
        }

        // Unity's float[,] layouts for TerrainData.
        internal float[,] HeightmapForUnity()
        {
            var result = new float[Resolution, Resolution];
            Parallel.For(0, Resolution, z =>
            {
                for (int x = 0; x < Resolution; x++)
                    result[z, x] = Mathf.Clamp01((Heights[z * Resolution + x] - Bottom) / HeightRange);
            });
            return result;
        }

        internal float[,,] AlphamapsForUnity()
        {
            var result = new float[SplatResolution, SplatResolution, 4];
            for (int z = 0; z < SplatResolution; z++)
                for (int x = 0; x < SplatResolution; x++)
                {
                    int o = (z * SplatResolution + x) * 4;
                    for (int l = 0; l < 4; l++)
                        result[z, x, l] = Splat[o + l];
                }
            return result;
        }

        internal bool OnCourse(float x, float z, out float station, out float offset)
        {
            int k = CellIndex(z) * Resolution + CellIndex(x);
            station = cellStation[k];
            offset = cellOffset[k];
            return !float.IsNaN(station);
        }
    }

    // Deterministic, thread-safe gradient noise for the terrain and its textures.
    internal static class Noise
    {
        private static readonly int[] Perm = BuildPermutation(9173);

        private static int[] BuildPermutation(int seed)
        {
            var p = new int[512];
            var random = new System.Random(seed);
            var source = new int[256];
            for (int i = 0; i < 256; i++) source[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (source[i], source[j]) = (source[j], source[i]);
            }
            for (int i = 0; i < 512; i++) p[i] = source[i & 255];
            return p;
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static float Grad(int hash, float x, float y)
        {
            switch (hash & 7)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        // Gradient noise in about -1..1.
        internal static float Perlin(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            xi &= 255;
            yi &= 255;
            float u = Fade(xf), v = Fade(yf);
            int aa = Perm[Perm[xi] + yi], ab = Perm[Perm[xi] + yi + 1];
            int ba = Perm[Perm[xi + 1] + yi], bb = Perm[Perm[xi + 1] + yi + 1];
            float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            return Lerp(x1, x2, v) * .7f;
        }

        // Periodic version for seamless textures: period in lattice cells.
        internal static float Perlin(float x, float y, int period)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            int x0 = Mod(xi, period), y0 = Mod(yi, period), x1 = Mod(xi + 1, period), y1 = Mod(yi + 1, period);
            float u = Fade(xf), v = Fade(yf);
            int aa = Perm[Perm[x0] + y0], ab = Perm[Perm[x0] + y1];
            int ba = Perm[Perm[x1] + y0], bb = Perm[Perm[x1] + y1];
            float a = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float b = Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            return Lerp(a, b, v) * .7f;
        }

        private static int Mod(int a, int m) => ((a % m) + m) % m;
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        internal static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amplitude = .5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin(x, y) * amplitude;
                total += amplitude;
                x = x * 2.03f + 17.1f;
                y = y * 2.03f + 3.7f;
                amplitude *= .5f;
            }
            return sum / total;
        }

        internal static float FbmTiled(float x, float y, int period, int octaves)
        {
            float sum = 0f, amplitude = .5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin(x, y, period) * amplitude;
                total += amplitude;
                x *= 2f;
                y *= 2f;
                period *= 2;
                amplitude *= .5f;
            }
            return sum / total;
        }

        // Sharp crests, rounded troughs: 0..1.
        internal static float Ridged(float x, float y, int octaves)
        {
            float sum = 0f, amplitude = .5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = 1f - Math.Abs(Perlin(x, y) * 1.4f);
                sum += n * n * amplitude;
                total += amplitude;
                x = x * 2.1f + 5.3f;
                y = y * 2.1f + 1.9f;
                amplitude *= .5f;
            }
            return sum / total;
        }

        // Distance to the nearest and second nearest feature point in a tiling cell grid (Worley), for pebbles and cracks.
        internal static void Cells(float x, float y, int period, out float nearest, out float second, out int id)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            nearest = second = 9f;
            id = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = Mod(xi + dx, period), cy = Mod(yi + dy, period);
                    int h = Perm[Perm[cx & 255] + (cy & 255)];
                    float fx = xi + dx + (Perm[h] / 255f) * .9f + .05f;
                    float fy = yi + dy + (Perm[(h + 77) & 511] / 255f) * .9f + .05f;
                    float d = (fx - x) * (fx - x) + (fy - y) * (fy - y);
                    if (d < nearest)
                    {
                        second = nearest;
                        nearest = d;
                        id = h;
                    }
                    else if (d < second)
                        second = d;
                }
            nearest = (float)Math.Sqrt(nearest);
            second = (float)Math.Sqrt(second);
        }
    }
}
