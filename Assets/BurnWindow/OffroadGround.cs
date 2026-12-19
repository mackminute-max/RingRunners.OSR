using System;
using System.Threading.Tasks;
using UnityEngine;

namespace BurnWindow
{
    // Builds an offroad course's ground from its OffroadPlan: a Unity Terrain tile shaped from layered, domain-warped
    // noise (dunes, hills, knolls, a basin and a rim of high ground that closes the horizon), softened by thermal
    // erosion, with the course carved into it so the road rolls with the land, banks into berms and carries the
    // plan's crests, ford, ice pans, canyon and gully walls, jumps and whoops. Four painted layers (dirt, gravel, ice,
    // slush) are both the look and the per-wheel surface map. Generated at load from fixed seeds, so every run builds
    // the same course. Circuits wrap round the lap; point-to-point routes end in a rounded pad at each end.
    internal sealed class OffroadGround
    {
        private const float Corridor = 70f;
        // The jumps are shaped for Earth gravity, the Ground default.
        private const float Gravity = 9.81f;

        private readonly OffroadPlan plan;
        private readonly bool closed;
        private readonly Vector3[] centers;
        private readonly Vector3[] rights;
        private readonly float[] stations;
        private readonly float[] tilts;
        private readonly float length, roadHalf;
        private readonly float[] tableEnds;

        internal float TileSize => plan.TileSize;
        internal int Resolution => plan.Resolution;
        internal int SplatResolution => plan.SplatResolution;
        internal float Bottom => plan.Bottom;
        internal float HeightRange => plan.HeightRange;
        private float Cell => plan.TileSize / (plan.Resolution - 1);
        private float Half => plan.TileSize * .5f;

        internal float[] Heights { get; }              // Resolution x Resolution, absolute metres
        internal float[] Splat { get; }                // SplatResolution^2 x 4 weights
        internal float[] RoadHeights { get; }          // the road centre height at each course sample
        internal float[] Tilts => tilts;
        internal Vector3 Origin => new(-Half, Bottom, -Half);
        internal OffroadPlan Plan => plan;

        // Per heightmap cell: nearest station and signed offset across the road, or NaN outside the corridor.
        private readonly float[] cellStation, cellOffset;

        internal OffroadGround(OffroadPlan plan, bool closed, Vector3[] centers, Vector3[] forwards, float[] stations, float roadHalf)
        {
            this.plan = plan;
            this.closed = closed;
            this.centers = centers;
            this.stations = stations;
            this.roadHalf = roadHalf;
            length = stations[^1];
            tableEnds = new float[plan.Jumps.Length];
            for (int j = 0; j < plan.Jumps.Length; j++)
                tableEnds[j] = FlightBack(plan.Jumps[j]) - 6f;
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

            int cells = Resolution * Resolution;
            Heights = new float[cells];
            cellStation = new float[cells];
            cellOffset = new float[cells];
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
        private static float Window(float s, OffroadPlan.Span span) => Window(s, span.Start, span.End, span.Fade);

        // A station on the route: round the lap on a circuit, held to the ends on a point-to-point.
        private float Wrap(float s) => closed ? Mathf.Repeat(s, length) : Mathf.Clamp(s, 0f, length);

        private float BaseElevation(float s)
        {
            s = Wrap(s);
            Vector2[] elevation = plan.Elevation;
            int n = elevation.Length;
            // A circuit's profile wraps round the lap: two keys from each end are repeated past the other.
            // A point-to-point route is held level past its ends.
            var keys = new Vector2[n + 4];
            if (closed)
            {
                keys[0] = elevation[n - 2] - new Vector2(length, 0f);
                keys[1] = elevation[n - 1] - new Vector2(length, 0f);
                keys[n + 2] = elevation[0] + new Vector2(length, 0f);
                keys[n + 3] = elevation[1] + new Vector2(length, 0f);
            }
            else
            {
                keys[0] = elevation[0] - new Vector2(400f, 0f);
                keys[1] = elevation[0] - new Vector2(200f, 0f);
                keys[n + 2] = elevation[n - 1] + new Vector2(200f, 0f);
                keys[n + 3] = elevation[n - 1] + new Vector2(400f, 0f);
            }
            for (int k = 0; k < n; k++)
                keys[k + 2] = elevation[k];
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

        // Where the course should keep its own shape (no added roll): jumps, the ford, ice pans, crests, whoops,
        // level crossings and the plan's own calm stretches.
        private float Calm(float s)
        {
            float calm = 0f;
            foreach (OffroadPlan.Span span in plan.Calm)
                calm = Mathf.Max(calm, Window(s, span));
            foreach (float crest in plan.Crests)
                calm = Mathf.Max(calm, Window(s, crest - 38f, crest + 62f, 25f));
            if (HasFord)
                calm = Mathf.Max(calm, Window(s, plan.Ford - 40f, plan.Ford + 40f, 15f));
            foreach (OffroadPlan.Span pan in plan.IcePans)
                calm = Mathf.Max(calm, Window(s, pan.Start, pan.End, 25f));
            foreach (OffroadPlan.Jump jump in plan.Jumps)
                calm = Mathf.Max(calm, jump.Table ? Window(s, jump.Lip - 70f, jump.Lip + 100f, 20f) :
                    Window(s, jump.Lip - 60f, jump.Lip + 60f, 15f));
            foreach (OffroadPlan.Span whoops in plan.Whoops)
                calm = Mathf.Max(calm, Window(s, whoops.Start, whoops.End, 15f));
            calm = Mathf.Max(calm, Flat(s));
            return calm;
        }

        private float Flat(float s)
        {
            float flat = 0f;
            foreach (OffroadPlan.Span span in plan.Flat)
                flat = Mathf.Max(flat, Window(s, span));
            return flat;
        }

        internal bool HasFord => !float.IsNaN(plan.Ford);

        // The road centre height at a station: the authored profile, some of the land's own roll, and the features.
        internal float Road(float s, Vector3 at)
        {
            s = Wrap(s);
            float h = BaseElevation(s);
            // Keep about 40% of the dunes' roll, so the course rises and falls with the land.
            h += (1f - Calm(s)) * 1.3f * Noise.Fbm(s / 70f, 3.7f, 3);

            // Dune whoops: rollers about 8.5 m apart.
            foreach (OffroadPlan.Span span in plan.Whoops)
            {
                float whoops = Window(s, span);
                if (whoops > 0f)
                    h += whoops * plan.WhoopsHeight * (.5f - .5f * Mathf.Cos(2f * Mathf.PI * (s - span.Start) / plan.WhoopsPitch));
            }
            // Methane ford: the road dips through the stream bed.
            if (HasFord)
                h -= .8f * Window(s, plan.Ford - 14f, plan.Ford + 14f, 9f);
            for (int j = 0; j < plan.Jumps.Length; j++)
                if (plan.Jumps[j].Table)
                    h += Table(plan.Jumps[j], tableEnds[j], s - plan.Jumps[j].Lip);
            return h;
        }

        // A tabletop, by distance past the ramp lip. Past the lip the ground stays at lip height, so a car short of the
        // design speed lands flat on the table, and at the design speed it clears the table and lands on the down slope.
        private static float Table(OffroadPlan.Jump jump, float tableEnd, float x)
        {
            if (x <= 0f || x >= tableEnd + 16f)
                return 0f;
            if (x < tableEnd)
                return jump.Rise;
            return Hermite(jump.Rise, 0f, 0f, 0f, (x - tableEnd) / 16f, 16f);
        }

        // Where the design-speed flight comes back down to lip height.
        private static float FlightBack(OffroadPlan.Jump jump)
        {
            float x = 1f;
            while (x < 120f && LandingArc(jump, x) > jump.Rise)
                x += .5f;
            return x;
        }

        private static float LandingArc(OffroadPlan.Jump jump, float x)
        {
            float v = jump.Speed, c = Mathf.Cos(jump.Angle);
            return jump.Rise + x * Mathf.Tan(jump.Angle) - Gravity * x * x / (2f * v * v * c * c);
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
            int a, b;
            float span;
            if (closed)
            {
                a = (i - 6 + n) % n;
                b = (i + 6) % n;
                span = Mathf.Max(1f, Mathf.Repeat(stations[b] - stations[a], length));
            }
            else
            {
                a = Mathf.Clamp(i - 6, 0, n - 1);
                b = Mathf.Clamp(i + 6, 0, n - 1);
                span = Mathf.Max(1f, stations[b] - stations[a]);
            }
            Vector3 fa = Vector3.ProjectOnPlane(centers[closed ? (a + 1) % n : a + 1] - centers[a], Vector3.up);
            Vector3 fb = Vector3.ProjectOnPlane(centers[closed ? (b + 1) % n : b + 1] - centers[b], Vector3.up);
            return Vector3.SignedAngle(fa, fb, Vector3.up) * Mathf.Deg2Rad / span;
        }

        // Berm sections bank hard into the turn; elsewhere the road leans a little with the corners.
        private float Berm(float s)
        {
            float berm = 0f;
            foreach (OffroadPlan.Span span in plan.Berms)
                berm = Mathf.Max(berm, Window(s, span) * span.Amount);
            foreach (OffroadPlan.Span canyon in plan.Canyons)
                berm = Mathf.Max(berm, .45f * Window(s, canyon.Start, canyon.End, 20f));
            return berm;
        }

        private float BankAt(int i)
        {
            float s = stations[i];
            float curvature = Curvature(i);
            float calm = 0f;
            foreach (OffroadPlan.Jump jump in plan.Jumps)
                calm = Mathf.Max(calm, jump.Table ? Window(s, jump.Lip - 30f, jump.Lip + 90f, 10f) :
                    Window(s, jump.Lip - 25f, jump.Lip + 20f, 8f));
            float gain = Mathf.Lerp(250f, 1100f, Berm(s)) * (1f - calm);
            float limit = Mathf.Lerp(5f, 15f, Berm(s));
            // A right turn (positive curvature) raises the left side: negative tilt.
            return Mathf.Clamp(-curvature * Mathf.Rad2Deg * gain / 57.3f, -limit, limit) * (1f - Flat(s));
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

        private int CellIndex(float world) => Mathf.Clamp(Mathf.RoundToInt((world + Half) / Cell), 0, Resolution - 1);

        // Interpolated course sample data at a station.
        private void AtStation(float s, out float road, out float tilt)
        {
            s = Wrap(s);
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
            float half = Half;
            Parallel.For(0, coarse, z =>
            {
                for (int x = 0; x < coarse; x++)
                {
                    float px = x * coarseCell - half, pz = z * coarseCell - half;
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

            int resolution = Resolution;
            float cell = Cell;
            Parallel.For(0, resolution, z =>
            {
                for (int x = 0; x < resolution; x++)
                {
                    float px = x * cell - half, pz = z * cell - half;
                    float fx = (px + half) / coarseCell, fz = (pz + half) / coarseCell;
                    float course = Bilinear(field, coarse, fx, fz);
                    float away = Bilinear(distance, coarse, fx, fz);
                    Heights[z * resolution + x] = course + Land(px, pz, away);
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
        private float Land(float x, float z, float away)
        {
            float wild = Smooth((away - 30f) / 150f);
            float nx = x + plan.NoiseShift.x, nz = z + plan.NoiseShift.y;
            // Domain warp so nothing lines up.
            float wx = nx + 38f * Noise.Fbm(nx / 260f, nz / 260f + 11.3f, 3);
            float wz = nz + 38f * Noise.Fbm(nx / 260f + 7.1f, nz / 260f, 3);
            // Long dunes with east-west crests; Dunehammer's are strongest in the east and north.
            float duneZone = plan.DuneCover < 0f ? Smooth((wx + 120f) / 380f) * .7f + .3f * Smooth((wz - 100f) / 300f) : plan.DuneCover;
            float dunes = Noise.Ridged(wx / plan.DuneLength, wz / plan.DuneSpacing, 4) * plan.DuneHeight * duneZone;
            // Rolling hills and a basin.
            float hills = Noise.Fbm(wx / 210f, wz / 210f, 5) * plan.Hills;
            float basin = -plan.BasinDepth * Smooth(1f - Vector2.Distance(new Vector2(x, z), plan.Basin) / plan.BasinRadius);
            // Bedrock knolls.
            float knolls = Mathf.Max(0f, Noise.Fbm(wx / 120f + 3.3f, wz / 120f, 4) - .25f) * plan.Knolls;
            float local = (dunes + hills + knolls) * Mathf.Lerp(.25f, 1f, wild) + basin * Smooth((away - 20f) / 60f);
            // The ring of high ground that closes the horizon.
            float r = Mathf.Max(new Vector2(x * .92f, z).magnitude, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) * .97f);
            float rim = Smooth((r - plan.Rim) / 230f) * (plan.RimHeight + 45f * Noise.Fbm(wx / 160f, wz / 160f + 5f, 4)) +
                Smooth((r - plan.Rim - 120f) / 120f) * 30f * Mathf.Abs(Noise.Fbm(wx / 90f, wz / 90f, 3));
            return local + rim;
        }

        // ---------- carving the course into the land ----------

        // How much of an ice pan's widening applies at a station (its margin either side, faded in).
        private float IcePan(float s, float margin, float fade)
        {
            float pan = 0f;
            foreach (OffroadPlan.Span span in plan.IcePans)
                if (s > span.Start - margin && s < span.End + margin)
                    pan = Mathf.Max(pan, Window(s, span.Start - margin, span.End + margin, fade));
            return pan;
        }

        private bool OnIcePan(float s)
        {
            foreach (OffroadPlan.Span span in plan.IcePans)
                if (span.Contains(s))
                    return true;
            return false;
        }

        private void Carve()
        {
            int resolution = Resolution;
            float cell = Cell, half = Half;
            Parallel.For(0, resolution, z =>
            {
                for (int x = 0; x < resolution; x++)
                {
                    int k = z * resolution + x;
                    float s = cellStation[k];
                    float px = x * cell - half, pz = z * cell - half;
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
                    if (OnIcePan(s))
                        micro *= .3f;
                    surface += micro * (1f - Smooth((ad - roadHalf) / 3f) * .4f);
                    // Shoulders blend to the land over 16-34 m, wider where the noise says so; ice pans spread wide.
                    float shoulder = 16f + 18f * (.5f + .5f * Noise.Fbm(px / 90f, pz / 90f + 3f, 2));
                    float pan = IcePan(s, 30f, 30f);
                    shoulder += 22f * pan;
                    float blend = Smooth((ad - roadHalf - 1.5f) / shoulder);
                    // Run-off at road level near the edge; an ice pan stays flat wide of the line.
                    blend *= 1f - .9f * pan * (1f - Smooth((ad - 20f) / 25f));
                    float carved = Mathf.Lerp(surface, land, blend);
                    // The outpost paddock: a levelled pad on the left of the start straight.
                    float pad = Window(s, plan.PaddockStart, plan.PaddockEnd, 18f) * Window(-d, roadHalf + 6f, plan.PaddockDepth, 8f);
                    Heights[k] = Mathf.Lerp(carved, road + .1f, pad);
                }
            });
        }

        // Rock walls rising beside canyons and gullies, for the cliff faces to stand on.
        private float Walls(float s, float d)
        {
            if (float.IsNaN(s))
                return 0f;
            float ad = Mathf.Abs(d);
            float wall = 0f;
            foreach (OffroadPlan.Span span in plan.Canyons)
            {
                float canyon = Window(s, span.Start, span.End, 30f);
                if (canyon > 0f)
                    wall += canyon * 17f * Smooth((ad - roadHalf - 5f) / 7f) * (1f - Smooth((ad - 38f) / 30f));
            }
            foreach (OffroadPlan.Span span in plan.Gullies)
            {
                float gully = Window(s, span.Start, span.End, 25f);
                if (gully > 0f)
                    wall += gully * 9f * Smooth((ad - roadHalf - 6f) / 8f) * (1f - Smooth((ad - 40f) / 25f));
            }
            return wall;
        }

        // The methane stream that the ford crosses: a meandering channel.
        private Vector3 fordCenter, fordAcross;
        private bool fordReady;

        private void PrepareFord()
        {
            int i = Array.BinarySearch(stations, plan.Ford);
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

        private float StreamReach(float along) => 1f - Smooth((Mathf.Abs(along) - plan.StreamReach) / 60f);

        private float Stream(float x, float z)
        {
            if (!HasFord)
                return 0f;
            float across = StreamDistance(x, z, out float along);
            float reach = StreamReach(along);
            if (reach <= 0f)
                return 0f;
            return -1.7f * reach * (1f - Smooth((Mathf.Abs(across) - 4f) / 9f));
        }

        // ---------- thermal erosion ----------

        // Material slides off slopes steeper than about 37 degrees, so ridges and walls settle naturally.
        // The road corridor is left as carved.
        private void Erode(int passes)
        {
            int resolution = Resolution;
            float talus = Cell * .75f;
            var next = new float[Heights.Length];
            for (int pass = 0; pass < passes; pass++)
            {
                float[] h = Heights;
                Parallel.For(1, resolution - 1, z =>
                {
                    for (int x = 1; x < resolution - 1; x++)
                    {
                        int k = z * resolution + x;
                        float here = h[k];
                        float change = 0f;
                        change += Transfer(h[k - 1], here, talus);
                        change += Transfer(h[k + 1], here, talus);
                        change += Transfer(h[k - resolution], here, talus);
                        change += Transfer(h[k + resolution], here, talus);
                        float keep = float.IsNaN(cellStation[k]) ? 0f : 1f - Smooth((Mathf.Abs(cellOffset[k]) - roadHalf - 3f) / 6f);
                        next[k] = here + change * (1f - keep);
                    }
                });
                for (int x = 0; x < resolution; x++)
                {
                    next[x] = h[x];
                    next[(resolution - 1) * resolution + x] = h[(resolution - 1) * resolution + x];
                    next[x * resolution] = h[x * resolution];
                    next[x * resolution + resolution - 1] = h[x * resolution + resolution - 1];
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
            int splat = SplatResolution, resolution = Resolution;
            float texel = TileSize / splat, cell = Cell, half = Half;
            // Gravel collects on the low ground: below about 10 m on Dunehammer, relative to the lowest road elsewhere.
            float low = plan.LowestRoad - 4.6f;
            Parallel.For(0, splat, row =>
            {
                for (int col = 0; col < splat; col++)
                {
                    float px = (col + .5f) * texel - half, pz = (row + .5f) * texel - half;
                    int cx = CellIndex(px), cz = CellIndex(pz);
                    int k = cz * resolution + cx;
                    float s = cellStation[k];
                    float d = float.IsNaN(s) ? float.PositiveInfinity : Mathf.Abs(cellOffset[k]);
                    // Slope from the heightmap.
                    int xa = Mathf.Max(0, cx - 1), xb = Mathf.Min(resolution - 1, cx + 1);
                    int za = Mathf.Max(0, cz - 1), zb = Mathf.Min(resolution - 1, cz + 1);
                    float gx = (Heights[cz * resolution + xb] - Heights[cz * resolution + xa]) / ((xb - xa) * cell);
                    float gz = (Heights[zb * resolution + cx] - Heights[za * resolution + cx]) / ((zb - za) * cell);
                    float slope = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
                    float height = Heights[k];
                    float n1 = Noise.Fbm(px / 7f, pz / 7f, 3), n2 = Noise.Fbm(px / 23f + 4f, pz / 23f, 3);

                    // Off the course: dirt on the flats, gravel lower down and on rougher slopes, bare ice bedrock on
                    // steep ground and knoll tops, methane-soaked slush in the stream.
                    float dirt = 1f, gravel = 0f, ice = 0f, slush = 0f;
                    gravel = Smooth((slope - 14f + 8f * n1) / 10f) * .8f + Smooth((10f + low - height + 6f * n2) / 6f) * .7f;
                    ice = Smooth((slope - 31f + 6f * n1) / 7f);
                    if (HasFord)
                    {
                        float across = StreamDistance(px, pz, out float along);
                        slush = StreamReach(along) * (1f - Smooth((Mathf.Abs(across) - 6f - 3f * n1) / 4f));
                    }

                    if (!float.IsNaN(s))
                    {
                        // The course surface, blended into the land over a couple of metres with a noisy edge.
                        CourseSurface(Wrap(s), n1, n2, out float cd, out float cg, out float ci, out float cs);
                        float edge = roadHalf + 2.5f + 2.5f * n1;
                        foreach (OffroadPlan.Span pan in plan.IcePans)
                            if (s > pan.Start - 40f && s < pan.End + 40f)
                                edge += 26f * Window(s, pan.Start - 10f, pan.End + 10f, 25f) * (.75f + .25f * n2);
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
                    int o = (row * splat + col) * 4;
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
            gravel = 0f;
            foreach (OffroadPlan.Span span in plan.Gravel)
                gravel = Mathf.Max(gravel, Window(s, span) * (span.Amount >= 0f ? Smooth(span.Amount + n1 * .6f) : Smooth(-span.Amount + n2)));
            ice = 0f;
            foreach (OffroadPlan.Span pan in plan.IcePans)
                ice = Mathf.Max(ice, Window(s, pan.Start, pan.End, 22f) * Smooth(1.2f + n1 * .8f));
            slush = HasFord ? Window(s, plan.Ford - 15f, plan.Ford + 15f, 5f) : 0f;
            dirt = Mathf.Max(0f, 1f - gravel - ice - slush);
        }

        // Layer weights at a world point (bilinear), for the wheels.
        internal void Weights(float x, float z, out float dirt, out float gravel, out float ice, out float slush)
        {
            int splat = SplatResolution;
            float texel = TileSize / splat;
            float fx = (x + Half) / texel - .5f, fz = (z + Half) / texel - .5f;
            int x0 = Mathf.Clamp((int)Mathf.Floor(fx), 0, splat - 2), z0 = Mathf.Clamp((int)Mathf.Floor(fz), 0, splat - 2);
            float tx = Mathf.Clamp01(fx - x0), tz = Mathf.Clamp01(fz - z0);
            int a = (z0 * splat + x0) * 4, b = a + 4, c = a + splat * 4, e = c + 4;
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
            int resolution = Resolution;
            var result = new float[resolution, resolution];
            float bottom = Bottom, range = HeightRange;
            Parallel.For(0, resolution, z =>
            {
                for (int x = 0; x < resolution; x++)
                    result[z, x] = Mathf.Clamp01((Heights[z * resolution + x] - bottom) / range);
            });
            return result;
        }

        internal float[,,] AlphamapsForUnity()
        {
            int splat = SplatResolution;
            var result = new float[splat, splat, 4];
            for (int z = 0; z < splat; z++)
                for (int x = 0; x < splat; x++)
                {
                    int o = (z * splat + x) * 4;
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
