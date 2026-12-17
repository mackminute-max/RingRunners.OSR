using UnityEngine;
using UnityEngine.Rendering;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class SaturnRingScenery
    {
        private const int TileLength = 320;
        private static readonly int SceneryTime = Shader.PropertyToID("_SceneryTime");
        private static readonly Color[] IceColors =
        {
            new(.58f, .63f, .74f), new(.81f, .85f, .91f), new(.97f, .93f, .84f)
        };
        private static readonly float[] StreamOffsets = { -485f, -247f, 9f, 269f, 526f };
        private readonly Material dust;
        private readonly Material[] ice;
        private readonly OrbitalCourse course;
        private readonly float plane;
        private float time = -1f;

        internal SaturnRingScenery(Transform parent, OrbitalCourse course, SaturnLighting lighting)
        {
            this.course = course;
            plane = lighting.Plane;
            dust = lighting.Configure(ShaderMaterial("SaturnGrains", "Unresolved ring grains"));
            dust.SetColor("_IceTint", Color.Lerp(Color.white, course.Ice, .40f));
            dust.SetFloat("_Streamers", course.Environment == SaturnEnvironment.Streamers ? 1f : 0f);
            ice = new Material[IceColors.Length];
            for (int i = 0; i < ice.Length; i++)
                ice[i] = lighting.MakeIce("Particulate ring ice", IceColors[i] * Color.Lerp(Color.white, course.Ice, .45f), drifting: true);

            Transform ring = Group("Natural ring particles", parent);
            float farZ = 0f;
            foreach (RaceGate gate in course.Gates)
                farZ = Mathf.Max(farZ, gate.Center.z);
            int last = Mathf.CeilToInt((farZ + 2480f) / TileLength);
            for (int tile = -3; tile <= last; tile++)
                CreateTile(ring, tile);
        }

        internal void SetTime(float value)
        {
            if (time == value)
                return;
            time = value;
            dust.SetFloat(SceneryTime, time);
            foreach (Material shade in ice)
                shade.SetFloat(SceneryTime, time);
        }

        private void CreateTile(Transform parent, int tile)
        {
            var random = new System.Random(course.Seed + tile * 7933);
            var rocks = new[] { new TitanMesh(), new TitanMesh(), new TitanMesh() };
            int[] rockCounts = new int[rocks.Length];
            int count = course.Environment switch
            {
                SaturnEnvironment.Division => 1420,
                SaturnEnvironment.Shadow => 3200,
                SaturnEnvironment.IceWakes => 2800,
                SaturnEnvironment.EdgeWaves => 2540,
                SaturnEnvironment.Streamers => 4650,
                _ => 2240
            };
            var positions = new Vector3[count * 4];
            var corners = new Vector2[positions.Length];
            var properties = new Vector2[positions.Length];
            var tangents = new Vector3[positions.Length];
            var indices = new int[count * 6];
            int grains = 0;
            float start = tile * TileLength;
            for (int i = 0; i < count; i++)
            {
                float z = start + Between(random, 0f, TileLength);
                Vector3 position = SamplePosition(z, random, out float density, out Vector3 tangent);
                if (Between(random, 0f, 1f) > density)
                    continue;

                float variety = Between(random, 0f, 1f);
                float size = Mathf.Lerp(.30f, 1.22f, variety * variety);
                if (i % 12 == 0)
                {
                    float rockSize = i % 72 == 0 ? Between(random, 5.5f, 13.8f) : Between(random, .9f, 5.1f);
                    if (OutsideFlightCorridor(course.Gates, position, rockSize + 43f))
                    {
                        int color = random.Next(rocks.Length);
                        AddFragment(rocks[color], position, rockSize, random);
                        rockCounts[color]++;
                        continue;
                    }

                    size *= .45f;
                }

                int v = grains * 4;
                positions[v] = positions[v + 1] = positions[v + 2] = positions[v + 3] = position;
                corners[v] = Vector2.zero;
                corners[v + 1] = Vector2.right;
                corners[v + 2] = Vector2.one;
                corners[v + 3] = Vector2.up;
                var detail = new Vector2(size, variety);
                properties[v] = properties[v + 1] = properties[v + 2] = properties[v + 3] = detail;
                tangents[v] = tangents[v + 1] = tangents[v + 2] = tangents[v + 3] = tangent;
                int face = grains++ * 6;
                indices[face] = indices[face + 3] = v;
                indices[face + 1] = v + 1;
                indices[face + 2] = indices[face + 4] = v + 2;
                indices[face + 5] = v + 3;
            }

            Transform section = Group($"Ring particles {tile:+0;-0;0}", parent);
            if (grains > 0)
            {
                var mesh = new Mesh { name = "Fine orbital ice grains" };
                mesh.SetVertices(positions, 0, grains * 4);
                mesh.SetUVs(0, corners, 0, grains * 4);
                mesh.SetUVs(1, properties, 0, grains * 4);
                mesh.SetUVs(2, tangents, 0, grains * 4);
                mesh.SetTriangles(indices, 0, grains * 6, 0);
                mesh.bounds = Expanded(mesh.bounds);
                mesh.UploadMeshData(true);
                Model(mesh.name, section, mesh, dust).shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 0; i < rocks.Length; i++)
            {
                if (rockCounts[i] == 0)
                    continue;
                Mesh mesh = rocks[i].Build("Faceted ring aggregates");
                mesh.bounds = Expanded(mesh.bounds);
                mesh.UploadMeshData(true);
                Model(mesh.name, section, mesh, ice[i]).shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private Vector3 SamplePosition(float z, System.Random random, out float density, out Vector3 tangent)
        {
            tangent = Vector3.forward;
            float roll = Between(random, 0f, 1f);
            float shear = Mathf.Sin(z * .0013f) * 32f;
            float x;
            float y = plane;
            float thickness;
            switch (course.Environment)
            {
                case SaturnEnvironment.Division:
                    if (roll < .20f)
                        x = Between(random, -277f, 297f);
                    else if (roll < .51f)
                        x = (roll < .34f ? -209f : 367f) + shear * .2f + Spread(random, 12f);
                    else
                        x = roll < .78f ? Between(random, -1060f, -482f) : Between(random, 628f, 1070f);
                    density = roll < .20f ? .3f : .91f;
                    thickness = roll < .20f ? 19f : 6f;
                    break;
                case SaturnEnvironment.EdgeWaves:
                    float side = roll < .53f ? -1f : 1f;
                    float wave = Mathf.Sin(z * .023f + side * .84f + 1.1f * Mathf.Sin(z * .005f));
                    float envelope = .20f + .80f * Mathf.SmoothStep(0f, 1f, Mathf.PerlinNoise(z * .0014f, 9.71f));
                    float edge = 153f + envelope * wave * 46f;
                    x = side * (edge + (roll > .90f ? Between(random, 90f, 580f) : Mathf.Abs(Spread(random, 56f)))) + shear;
                    y += envelope * Mathf.Pow(Mathf.Max(0f, wave), 2f) * 62f * Mathf.Exp(-Mathf.Abs(Mathf.Abs(x - shear) - edge) * .018f);
                    density = .93f;
                    thickness = 9f;
                    break;
                case SaturnEnvironment.Streamers:
                    int strand = random.Next(StreamOffsets.Length);
                    bool filament = roll < .27f;
                    Vector2 axis = StreamCenter(z, strand, filament);
                    Vector2 gradient = (StreamCenter(z + 2f, strand, filament) - StreamCenter(z - 2f, strand, filament)) * .25f;
                    tangent = new Vector3(gradient.x, gradient.y, 1f).normalized;
                    x = axis.x + Spread(random, filament ? 10f : 17f);
                    y += axis.y;
                    float patch = Mathf.PerlinNoise(z * .0038f, strand * 2.76f + 10f + (filament ? 5.8f : 0f));
                    density = Mathf.SmoothStep(.045f, 1f, Mathf.InverseLerp(.24f, .59f, patch));
                    thickness = filament ? 3.7f : 6.4f;
                    break;
                default:
                    int lane = random.Next(-7, 9);
                    float slope = course.Environment == SaturnEnvironment.Shadow ? .023f : .074f;
                    x = lane * 105f + shear + Mathf.Sin(z * .005f + lane * .44f) * 16f + Spread(random, 36f);
                    float wake = Mathf.Sin(x * .16f - z * slope + Mathf.Sin(z * .006f) * 1.5f);
                    density = course.Environment switch
                    {
                        SaturnEnvironment.Shadow => .67f + .23f * wake,
                        SaturnEnvironment.IceWakes => .54f + .43f * wake,
                        _ => .48f + .35f * wake
                    };
                    thickness = course.Environment == SaturnEnvironment.Shadow ? 8f : 11f;
                    break;
            }
            return new Vector3(x, y + Spread(random, thickness), z);
        }

        private static Vector2 StreamCenter(float z, int strand, bool filament)
        {
            float phase = z * .00255f + strand * .83f;
            float x = StreamOffsets[strand] + 118f * Mathf.Sin(phase) + 34f * Mathf.Sin(phase * 1.8f + strand);
            float y = 22f * Mathf.Sin(phase * .84f + strand * .71f) + (strand - 2) * 9f;
            if (filament)
            {
                // A short branch peels away from its core and rejoins farther along the orbit.
                float separation = .5f - .5f * Mathf.Cos(z * .0061f + strand * 1.67f);
                x += (strand % 2 == 0 ? 1f : -1f) * separation * 69f;
                y += separation * 18f;
            }
            return new Vector2(x, y);
        }

        private static Bounds Expanded(Bounds bounds)
        {
            bounds.Expand(new Vector3(18f, 18f, 220f));
            return bounds;
        }

        private static bool OutsideFlightCorridor(RaceGate[] course, Vector3 center, float clearance)
        {
            for (int i = 1; i < course.Length; i++)
            {
                if (center.z > course[i].Center.z + clearance)
                    continue;
                Vector3 start = course[i - 1].Center;
                if (center.z < start.z - clearance)
                    break;
                Vector3 leg = course[i].Center - start;
                float fraction = Mathf.Clamp01(Vector3.Dot(center - start, leg) / leg.sqrMagnitude);
                if ((center - (start + leg * fraction)).sqrMagnitude < clearance * clearance)
                    return false;
            }
            return true;
        }

        internal static void AddFragment(TitanMesh mesh, Vector3 center, float size, System.Random random)
        {
            Quaternion rotation = Quaternion.Euler(Between(random, 0f, 180f),
                Between(random, 0f, 360f), Between(random, 0f, 180f));
            int sides = random.Next(5, 8);
            var equator = new Vector3[sides];
            Vector3 crown = center + rotation * new Vector3(size * .19f, size * .68f, -size * .16f);
            Vector3 basePoint = center + rotation * new Vector3(-size * .23f, -size * .51f, size * .19f);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (2f * Mathf.PI / sides);
                float radius = size * Between(random, .73f, 1.26f);
                equator[i] = center + rotation *
                    new Vector3(Mathf.Cos(angle) * radius, size * Between(random, -.19f, .19f), Mathf.Sin(angle) * radius * .82f);
            }

            for (int i = 0; i < sides; i++)
            {
                Vector3 a = equator[i];
                Vector3 b = equator[(i + 1) % sides];
                Vector3 radial = (a + b) * .5f - center;
                Vector3 topA = FractureEdge(a, crown, center, i, .42f);
                Vector3 topB = FractureEdge(b, crown, center, (i + 1) % sides, .42f);
                Vector3 baseA = FractureEdge(a, basePoint, center, i, .52f);
                Vector3 baseB = FractureEdge(b, basePoint, center, (i + 1) % sides, .52f);
                mesh.Face(a, b, topB, topA, radial + crown - center);
                mesh.Triangle(topA, topB, crown, radial * .36f + crown - center);
                mesh.Face(a, b, baseB, baseA, radial + basePoint - center);
                mesh.Triangle(baseA, baseB, basePoint, radial * .36f + basePoint - center);
            }
        }

        private static Vector3 FractureEdge(Vector3 equator, Vector3 pole, Vector3 center, int index, float depth)
        {
            float chip = Mathf.Sin(index * 3.62f + depth * 3f);
            float blend = depth + chip * .135f;
            return Vector3.Lerp(equator, pole, blend) + (equator - center) * (.067f + .037f * chip);
        }

        private static float Spread(System.Random random, float extent) =>
            ((float)(random.NextDouble() + random.NextDouble()) - 1f) * extent;

        private static float Between(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
