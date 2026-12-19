using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    // The paved road of a Ground circuit, built the way Dunehammer builds its ground: a baked heightmap plus a baked
    // surface map, then Blender pieces laid on top (plans/road-surface.md). Any paved GroundLayout gets it for free:
    // everything is worked out from the track's own path, so new circuits need no extra data.
    //
    // Heightmap (road space, 1 m rows by RoadColumns across): a crown, long low undulations, braking ripples in the
    // wheel paths before corners, rutting where the rubber is laid and dips at the construction joints. It never rises
    // above the track's frame, so cars and gates placed on the frame never start inside the road. Off the road it
    // eases back to the frame by the barrier line, and the shoulders, lines and rails follow it through Lift.
    //
    // Surface map (same grid): R laid rubber along the racing line (two tyre lanes, heavier in braking zones, corners,
    // exits and on the grid), G resurfaced blocks of newer asphalt, B skid marks, A crack density. TrackSurface.shader
    // draws it over procedural asphalt grain.
    internal sealed class RoadSurface
    {
        private const int Columns = 33;              // grid columns across the road (25 cm apart on a 16 m road)
        private const int MeshColumns = 17;          // mesh vertices across the road
        private const float RowSpacing = 1f;         // target metres per grid row and mesh row
        private const float Crown = .03f;            // edges this much below the centre on a flat road
        private const float WheelOffset = .85f;      // tyre lanes either side of the racing line

        private readonly GroundCourse course;
        private readonly float length, half, shoulder;
        private readonly bool closed;
        private readonly int rows;
        private readonly float spacing;
        private readonly float[] height;            // rows x Columns
        private readonly Color32[] map;
        private readonly float[] line, brake, load, bank;
        private readonly List<float> joints = new();
        private readonly System.Random random;

        internal Texture2D Map { get; }
        private static readonly bool Flat = TrialVerification.Has("-flat-road");
        // The racing line's offset from the centre at a station (for tools and tests).
        internal float LineAt(float station) => line[Row(station)];
        internal float BrakeAt(float station) => brake[Row(station)];
        internal IReadOnlyList<float> Joints => joints;

        internal RoadSurface(GroundCourse course)
        {
            this.course = course;
            length = course.Length;
            half = course.RoadHalf;
            shoulder = course.ShoulderEdge;
            closed = course.Closed;
            rows = Mathf.Max(8, Mathf.RoundToInt(length / RowSpacing));
            spacing = length / rows;
            if (!closed)
                rows++;
            random = new System.Random(7919 + course.Layout.Index * 104729);
            line = new float[rows];
            brake = new float[rows];
            load = new float[rows];
            bank = new float[rows];
            height = new float[rows * Columns];
            map = new Color32[rows * Columns];
            AnalyseLine();
            BakeHeights();
            BakeMap();
            Map = new Texture2D(Columns, rows, TextureFormat.RGBA32, true, true)
            {
                name = course.Title + " surface map",
                wrapModeU = TextureWrapMode.Clamp,
                wrapModeV = closed ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            Map.SetPixels32(map);
            Map.Apply(true, true);
            if (TrialVerification.Has("-dome-shots"))
            {
                float rubber = 0f, skid = 0f, lineMin = 0f, lineMax = 0f, brakeMax = 0f;
                foreach (Color32 c in map) { rubber += c.r; skid += c.b; }
                foreach (float l in line) { lineMin = Mathf.Min(lineMin, l); lineMax = Mathf.Max(lineMax, l); }
                foreach (float b in brake) brakeMax = Mathf.Max(brakeMax, b);
                Debug.Log($"{course.Title} road surface: {rows} rows, mean rubber {rubber / map.Length / 255f:0.00}, mean skids " +
                          $"{skid / map.Length / 255f:0.00}, line {lineMin:0.0}..{lineMax:0.0} m, braking zones up to {brakeMax:0.00}, " +
                          $"{joints.Count} joints.");
            }
        }

        private int Row(float station)
        {
            float x = (closed ? Mathf.Repeat(station, length) : Mathf.Clamp(station, 0f, length)) / spacing;
            return closed ? Mathf.RoundToInt(x) % rows : Mathf.Clamp(Mathf.RoundToInt(x), 0, rows - 1);
        }

        private int Wrap(int row) => closed ? (row % rows + rows) % rows : Mathf.Clamp(row, 0, rows - 1);

        // Turn rate in degrees per metre, positive to the right.
        private float Turn(float station) =>
            Vector3.SignedAngle(course.Sample(station - 6f).Forward, course.Sample(station + 6f).Forward, Vector3.up) / 12f;

        // A rough racing line (outside, apex, outside), the braking zones before corners and how hard each part of the
        // road is worked, all from the track's curvature.
        private void AnalyseLine()
        {
            var turn = new float[rows];
            for (int r = 0; r < rows; r++)
            {
                turn[r] = Turn(r * spacing);
                GroundCourse.Frame frame = course.Sample(r * spacing);
                bank[r] = Vector3.Angle(frame.Up, Vector3.up);
            }
            float Smooth(float[] values, int r, int reach)
            {
                float sum = 0f;
                for (int k = -reach; k <= reach; k++)
                    sum += values[Wrap(r + k)];
                return sum / (2 * reach + 1);
            }
            var near = new float[rows];
            var wide = new float[rows];
            int nearReach = Mathf.Max(1, Mathf.RoundToInt(12f / spacing)), wideReach = Mathf.Max(1, Mathf.RoundToInt(45f / spacing));
            for (int r = 0; r < rows; r++)
            {
                near[r] = Smooth(turn, r, nearReach);
                wide[r] = Smooth(turn, r, wideReach);
            }
            float limit = half - 1.6f;
            var raw = new float[rows];
            for (int r = 0; r < rows; r++)
            {
                // Toward the inside at the apex (where this bend is tighter than its surroundings), outside on the way in
                // and out. Constant-radius bends (the oval) hold a steady line just inside the middle.
                float apex = near[r] - wide[r] * .55f;
                raw[r] = Mathf.Clamp(apex * 5.5f + wide[r] * 2.2f, -limit, limit);
            }
            for (int r = 0; r < rows; r++)
                line[r] = Smooth(raw, r, nearReach);

            // Braking: a sharper bend coming up within 25-120 m than the road here.
            int from = Mathf.RoundToInt(25f / spacing), to = Mathf.RoundToInt(120f / spacing);
            for (int r = 0; r < rows; r++)
            {
                float here = Mathf.Abs(near[r]), ahead = 0f;
                for (int k = from; k <= to; k += 2)
                    ahead = Mathf.Max(ahead, Mathf.Abs(near[Wrap(r + k)]) * (1f - (k - from) / (float)(to - from + 1) * .4f));
                brake[r] = Mathf.Clamp01((ahead - here * 1.4f - .12f) * 1.6f);
            }
            var rawBrake = (float[])brake.Clone();
            for (int r = 0; r < rows; r++)
                brake[r] = Smooth(rawBrake, r, Mathf.Max(1, Mathf.RoundToInt(6f / spacing)));
            // Work on the road: cornering load, braking, and the drive out of a bend.
            for (int r = 0; r < rows; r++)
            {
                float corner = Mathf.Clamp01(Mathf.Abs(near[r]) * 1.3f);
                float exit = Mathf.Clamp01(Mathf.Abs(near[Wrap(r - Mathf.RoundToInt(25f / spacing))]) * 1.1f) * (1f - corner);
                load[r] = Mathf.Clamp01(.5f + corner * .5f + brake[r] * .6f + exit * .4f);
            }
            // The grid: launches lay rubber over the first 120 m after the line and in the grid boxes behind it.
            for (int r = 0; r < rows; r++)
            {
                float s = r * spacing;
                float fromLine = closed ? Mathf.DeltaAngle(0f, (s - 27f) / length * 360f) / 360f * length : s - 27f;
                if (fromLine > -60f && fromLine < 120f)
                    load[r] = Mathf.Max(load[r], fromLine < 0f ? .7f : Mathf.Lerp(.95f, .4f, fromLine / 120f));
            }

            // Construction joints across the road every 150-320 m.
            for (float s = 40f + (float)random.NextDouble() * 90f; s < length - 20f; s += 150f + (float)random.NextDouble() * 170f)
                joints.Add(s);
        }

        private float Gauss(float x, float sigma) => Mathf.Exp(-x * x / (2f * sigma * sigma));

        // Rubber laid at an offset across the road: two tyre lanes around the line on a wider haze.
        private float Rubber(int r, float offset)
        {
            float d = offset - line[r];
            float lanes = Gauss(d - WheelOffset, .5f) + Gauss(d + WheelOffset, .5f);
            return Mathf.Clamp01(load[r] * (lanes * .75f + Gauss(d, 2.1f) * .45f));
        }

        private float Offset(int column) => Mathf.Lerp(-half, half, column / (float)(Columns - 1));

        private void BakeHeights()
        {
            float phaseA = (float)random.NextDouble() * 6.28f, phaseB = (float)random.NextDouble() * 6.28f;
            float phaseC = (float)random.NextDouble() * 6.28f;
            for (int r = 0; r < rows; r++)
            {
                float s = r * spacing;
                // Banked turns carry less crown: the bank does the draining.
                float crown = Crown * Mathf.Clamp01(1f - bank[r] / 12f);
                float swell = .0045f * (1f + .6f * Mathf.Sin(s * 6.283f / 41f + phaseA) + .4f * Mathf.Sin(s * 6.283f / 97f + phaseB));
                float joint = 0f;
                foreach (float j in joints)
                {
                    float d = closed ? Mathf.DeltaAngle(0f, (s - j) / length * 360f) / 360f * length : s - j;
                    joint = Mathf.Max(joint, Gauss(d, 1.1f));
                }
                for (int c = 0; c < Columns; c++)
                {
                    float o = Offset(c);
                    float across = o / half;
                    float tilt = .0012f * Mathf.Sin(s * 6.283f / 63f + phaseC) * across;
                    float d = o - line[r];
                    float lanes = Gauss(d - WheelOffset, .45f) + Gauss(d + WheelOffset, .45f);
                    // Braking ripples: short waves pushed up in the wheel paths by heavy braking.
                    float ripple = brake[r] * lanes * .002f * (1f + Mathf.Sin(s * 6.283f / 5.5f + phaseC * 3f));
                    float rut = Rubber(r, o) * .002f;
                    float h = -crown * across * across - swell - ripple - rut - joint * .0025f + tilt - .0012f;
                    height[r * Columns + c] = Mathf.Min(0f, h);
                }
            }
        }

        private void BakeMap()
        {
            // Resurfaced blocks: newer (darker) or older (greyer) asphalt laid in lengths, some only over one lane.
            var blocks = new List<(float From, float To, float Left, float Right, float Age)>();
            for (float s = (float)random.NextDouble() * 200f; s < length; s += 120f + (float)random.NextDouble() * 260f)
            {
                float span = 40f + (float)random.NextDouble() * 150f;
                bool lane = random.NextDouble() < .35;
                float split = (float)(random.NextDouble() - .5) * half * .6f;
                blocks.Add((s, s + span, lane && random.NextDouble() < .5 ? split : -half - 1f, lane ? (random.NextDouble() < .5 ? split : half + 1f) : half + 1f,
                    random.NextDouble() < .6 ? 1f : .2f));
            }
            for (int r = 0; r < rows; r++)
            {
                float s = r * spacing;
                float age = .55f;
                foreach (var b in blocks)
                    if (s >= b.From && s <= b.To)
                    {
                        float edge = Mathf.Min(s - b.From, b.To - s);
                        age = Mathf.Lerp(age, b.Age, Mathf.Clamp01(edge / 1.5f));
                    }
                for (int c = 0; c < Columns; c++)
                {
                    float o = Offset(c);
                    float blockAge = age;
                    foreach (var b in blocks)
                        if (s >= b.From && s <= b.To && (o < b.Left || o > b.Right))
                            blockAge = .55f;
                    float rubber = Rubber(r, o);
                    float d = o - line[r];
                    float skids = Mathf.Clamp01(brake[r] * 1.3f) * (Gauss(d - WheelOffset, .55f) + Gauss(d + WheelOffset, .55f)) * .9f;
                    // Cracks gather off the line, near the edges and on old asphalt.
                    float cracks = Mathf.Clamp01((1f - rubber) * .5f + Mathf.Abs(o / half) * .35f + (blockAge < .4f ? .25f : 0f) - (blockAge > .9f ? .4f : 0f));
                    map[r * Columns + c] = new Color32((byte)(rubber * 255f), (byte)(blockAge * 255f), (byte)(Mathf.Clamp01(skids) * 255f),
                        (byte)(cracks * 255f));
                }
            }
        }

        // Height of the road surface off its frame (negative is down). Off the paved road it eases back to the frame by
        // the barrier line.
        internal float Lift(float station, float offset)
        {
            // Diagnostic: -flat-road lays the road flat on its frame, to compare handling with and without the heightmap.
            if (Flat)
                return 0f;
            float edge = Mathf.Clamp(offset, -half, half);
            float x = (closed ? Mathf.Repeat(station, length) : Mathf.Clamp(station, 0f, length)) / spacing;
            int r0 = Mathf.FloorToInt(x);
            float tr = x - r0;
            float y = (edge + half) / (2f * half) * (Columns - 1);
            int c0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, Columns - 2);
            float tc = Mathf.Clamp01(y - c0);
            int a = Wrap(r0), b = Wrap(r0 + 1);
            float h = Mathf.Lerp(Mathf.Lerp(height[a * Columns + c0], height[a * Columns + c0 + 1], tc),
                Mathf.Lerp(height[b * Columns + c0], height[b * Columns + c0 + 1], tc), tr);
            if (Mathf.Abs(offset) <= half)
                return h;
            return h * Mathf.Clamp01(1f - (Mathf.Abs(offset) - half) / Mathf.Max(.1f, shoulder - half - .3f));
        }

        internal Material CreateMaterial(Color baseColor)
        {
            var material = new Material(Resources.Load<Shader>("TrackSurface")) { name = "Track surface" };
            material.SetColor("_Base", baseColor);
            material.SetTexture("_Map", Map);
            material.SetFloat("_Width", half * 2f);
            material.SetFloat("_Along", rows * spacing);
            return material;
        }

        // The road mesh and its collider, following the heightmap.
        internal MeshCollider Build(Transform root, Color baseColor)
        {
            int meshRows = closed ? rows + 1 : rows;
            var vertices = new Vector3[meshRows * MeshColumns];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[(meshRows - 1) * (MeshColumns - 1) * 6];
            for (int r = 0; r < meshRows; r++)
            {
                float s = Mathf.Min(r * spacing, length);
                GroundCourse.Frame frame = course.Sample(s);
                for (int c = 0; c < MeshColumns; c++)
                {
                    float o = Mathf.Lerp(-half, half, c / (float)(MeshColumns - 1));
                    vertices[r * MeshColumns + c] = frame.At(o) + frame.Up * Lift(s, o);
                    // U runs across texel centres; V counts grid rows, so a circuit's last row wraps to the first.
                    uvs[r * MeshColumns + c] = new Vector2((c / (float)(MeshColumns - 1) * (Columns - 1) + .5f) / Columns,
                        (r + .5f) / rows);
                }
            }
            int t = 0;
            for (int r = 0; r < meshRows - 1; r++)
                for (int c = 0; c < MeshColumns - 1; c++)
                {
                    int v = r * MeshColumns + c;
                    triangles[t++] = v;
                    triangles[t++] = v + MeshColumns;
                    triangles[t++] = v + 1;
                    triangles[t++] = v + 1;
                    triangles[t++] = v + MeshColumns;
                    triangles[t++] = v + MeshColumns + 1;
                }
            var mesh = new Mesh { name = "Track surface", indexFormat = IndexFormat.UInt32, vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var host = new GameObject("Track surface", typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(root, false);
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            host.GetComponent<MeshRenderer>().sharedMaterial = CreateMaterial(baseColor);
            var collider = host.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            return collider;
        }

        // A painted band across the road at a station, following the surface (start/finish and split lines).
        internal void Decal(Transform parent, string name, float station, float depth, Material material, float raise = .012f)
        {
            const int across = 17;
            var vertices = new Vector3[across * 2];
            var triangles = new int[(across - 1) * 6];
            for (int k = 0; k < 2; k++)
            {
                float s = station + (k == 0 ? -.5f : .5f) * depth;
                GroundCourse.Frame frame = course.Sample(s);
                for (int c = 0; c < across; c++)
                {
                    float o = Mathf.Lerp(-half, half, c / (float)(across - 1));
                    vertices[k * across + c] = frame.At(o) + frame.Up * (Lift(s, o) + raise);
                }
            }
            int t = 0;
            for (int c = 0; c < across - 1; c++)
            {
                triangles[t++] = c;
                triangles[t++] = c + across;
                triangles[t++] = c + 1;
                triangles[t++] = c + 1;
                triangles[t++] = c + across;
                triangles[t++] = c + across + 1;
            }
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            var host = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(parent, false);
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // The Blender road pieces: saw-cut patches, crack sealant, joints and drains, laid on the heightmap.
        internal int LayPieces(Transform parent, TracksideKit kit)
        {
            int laid = 0;
            var pieces = new System.Random(31 + course.Layout.Index * 7);
            float Next() => (float)pieces.NextDouble();
            GameObject Lay(string name, float s, float o, float yaw, Vector3 scale, float raise)
            {
                GroundCourse.Frame frame = course.Sample(s);
                // Sit the piece on the local surface: average height and the surface's tilt over its footprint.
                float dx = Mathf.Max(.5f, scale.x), dz = Mathf.Max(.5f, scale.z);
                Vector3 p0 = frame.At(o - dx) + frame.Up * Lift(s, o - dx), p1 = frame.At(o + dx) + frame.Up * Lift(s, o + dx);
                GroundCourse.Frame back = course.Sample(s - dz), ahead = course.Sample(s + dz);
                Vector3 q0 = back.At(o) + back.Up * Lift(s - dz, o), q1 = ahead.At(o) + ahead.Up * Lift(s + dz, o);
                Vector3 up = Vector3.Cross(q1 - q0, p1 - p0).normalized;
                if (Vector3.Dot(up, frame.Up) < 0f) up = -up;
                Vector3 at = (p0 + p1 + q0 + q1) * .25f + up * raise;
                Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(q1 - q0, up), up) * Quaternion.Euler(0f, yaw, 0f);
                GameObject placed = kit.Place(parent, name, at, rotation);
                if (placed != null)
                {
                    placed.transform.localScale = scale;
                    foreach (Renderer renderer in placed.GetComponentsInChildren<Renderer>())
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    laid++;
                }
                return placed;
            }

            // Joints run right across the road, so they follow the crown as a sealed band rather than a rigid piece.
            var sealant = new Material(Shader.Find("Standard")) { name = "Joint sealant", color = new Color(.035f, .036f, .04f) };
            sealant.SetFloat("_Glossiness", .62f);
            foreach (float j in joints)
                Decal(parent, "Construction joint", j, .09f, sealant, .004f);
            // Patches mostly off the braking-zone wheel paths, sealed cracks off the line, drains at the edges.
            for (float s = 30f + Next() * 60f; s < length - 30f; s += 55f + Next() * 110f)
            {
                int r = Row(s);
                bool b = Next() < .45f;
                float o = Mathf.Clamp(line[r] + (Next() < .5f ? -1f : 1f) * (2.2f + Next() * 3f), -half + 2.4f, half - 2.4f);
                if (brake[r] < .25f)
                    Lay(b ? "Road_Patch_B" : "Road_Patch_A", s, o, (Next() - .5f) * 8f, Vector3.one * (.85f + Next() * .4f), .001f);
                float c = Mathf.Clamp(line[r] + (Next() < .5f ? -1f : 1f) * (2.5f + Next() * 3.5f), -half + .6f, half - .6f);
                Lay("Road_Sealant", s + 20f + Next() * 20f, c, (Next() - .5f) * 50f, new Vector3(1f, 1f, .8f + Next() * .6f), .0005f);
            }
            for (float s = 60f; s < length - 20f; s += 140f)
                if (bank[Row(s)] < 2f)
                    foreach (int side in new[] { -1, 1 })
                        Lay("Drain_Grate", s + side * 20f, side * (half - .45f), 0f, Vector3.one, -.008f);
            return laid;
        }
    }
}
