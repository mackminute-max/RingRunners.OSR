using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BurnWindow
{
    internal sealed partial class GroundCourse : IGroundSurface
    {
        internal const string Car = "Vanden V-240 Club";
        internal const int KrakenIndex = 0;
        internal const int RingwardDomeIndex = 1;
        internal const int DunehammerIndex = 2;
        // The offroad courses from OffroadPlan, after Dunehammer.
        internal const int SelkDropIndex = 3;
        internal const int LigeiaKnotIndex = 4;
        internal const int HoteiRingIndex = 5;
        internal const int XanaduTraverseIndex = 6;
        internal const int BeletCrossingIndex = 7;
        // The traced Grand Prix circuits: two domed, two roofed halls, two tunnels.
        internal const int LigeiaStrandIndex = 8;
        internal const int PungaRingIndex = 9;
        internal const int XanaduHallIndex = 10;
        internal const int HoteiFoundryIndex = 11;
        internal const int SotraBoreIndex = 12;
        internal const int MenrvaDeepIndex = 13;
        internal static readonly int[] TracedIndices =
            { LigeiaStrandIndex, PungaRingIndex, XanaduHallIndex, HoteiFoundryIndex, SotraBoreIndex, MenrvaDeepIndex };
        private const float Runoff = 27f;
        // Paved circuits without split points and open roads keep the old evenly spread timing markers.
        private const int EvenMarkers = 9;
        private int Markers => GateStations.Length;
        private readonly Frame[] frames;
        private readonly float[] distances;
        private readonly Collider asphalt;
        private readonly Collider leftShoulder, rightShoulder, runoffLeft, runoffRight;
        private readonly Collider ground;
        private readonly MeshRenderer[][] signals;
        private readonly Material signalOff, signalOn;
        private int lit = -1;
        internal readonly float[] GateStations;
        internal readonly RaceGate[] Gates;
        internal float Length => distances[^1];
        private RoadSurface surface;
        internal RoadSurface Surface => surface;
        // The road's height off its frame at a station and offset (0 off the paved road, and on offroad courses).
        internal float Lift(float station, float offset) => surface?.Lift(station, offset) ?? 0f;
        internal Camera Camera { get; }
        internal GroundLayout Layout { get; }
        internal bool Closed => Layout.Closed;
        internal string Title => Layout.Name;
        internal float RoadHalf => Layout.RoadHalf;
        // Only a crossing near the gate counts as a miss: winding courses pass the far reaches of a gate's plane elsewhere.
        internal float MissRadius => Closed || Layout.Offroad ? 40f : float.PositiveInfinity;
        private float Shoulder => Layout.RoadHalf + 5.2f;
        internal float ShoulderEdge => Shoulder;

        internal readonly struct Frame
        {
            internal readonly Vector3 Center;
            internal readonly Quaternion Rotation;
            internal Vector3 Forward => Rotation * Vector3.forward;
            internal Vector3 Up => Rotation * Vector3.up;
            internal Vector3 Right => Rotation * Vector3.right;

            internal Frame(Vector3 center, Quaternion rotation)
            {
                Center = center;
                Rotation = rotation;
            }

            internal Vector3 At(float offset, float height = 0f) => Center + Right * offset + Up * height;
        }

        internal GroundCourse(Transform root, int index = RingwardDomeIndex)
        {
            Layout = GroundLayout.Get(index);
            int markers = Layout.Offroad ? Layout.Markers.Length :
                Layout.SplitPoints != null ? Layout.SplitPoints.Length + 1 : EvenMarkers;
            GateStations = new float[markers];
            Gates = new RaceGate[markers];
            Vector3[] points = Layout.Points;
            float[] bank = Layout.Bank;
            int sections = Closed ? points.Length : points.Length - 1;
            int samplesPerSection = Layout.Samples;
            int count = sections * samplesPerSection + 1;
            var positions = new Vector3[count];
            var tilts = new float[count];
            frames = new Frame[count];
            distances = new float[count];
            for (int i = 0; i < count; i++)
            {
                int section = Mathf.Min(sections - 1, i / samplesPerSection);
                float t = (float)(i - section * samplesPerSection) / samplesPerSection;
                Vector3 p = points[section];
                Vector3 q = points[(section + 1) % points.Length];
                Vector3 a = section > 0 ? points[section - 1] : Closed ? points[^1] : 2f * p - q;
                Vector3 b = Closed || section < points.Length - 2 ? points[(section + 2) % points.Length] : 2f * q - p;
                positions[i] = .5f * (2f * p + (q - a) * t + (2f * a - 5f * p + 4f * q - b) * t * t +
                    (3f * p - a - 3f * q + b) * t * t * t);
                tilts[i] = Mathf.Lerp(bank[section], bank[(section + 1) % bank.Length], Mathf.SmoothStep(0f, 1f, t));
                if (i > 0)
                    distances[i] = distances[i - 1] + Vector3.Distance(positions[i], positions[i - 1]);
            }
            for (int i = 0; i < count; i++)
            {
                // The last sample of a circuit repeats the first, so its neighbours wrap past it.
                Vector3 tangent = Closed ? positions[(i + 1) % (count - 1)] - positions[(i + count - 2) % (count - 1)] :
                    positions[Mathf.Min(i + 1, count - 1)] - positions[Mathf.Max(i - 1, 0)];
                frames[i] = new Frame(positions[i], Quaternion.LookRotation(tangent) * Quaternion.Euler(0, 0, tilts[i]));
            }

            signalOff = Material(new Color(.16f, .22f, .19f));
            signalOn = Material(new Color(.36f, 1f, .61f));
            signalOn.EnableKeyword("_EMISSION");
            signalOn.SetColor("_EmissionColor", new Color(.38f, 1f, .61f) * .85f);
            if (Layout.Offroad)
            {
                // Offroad: generated terrain and the offroad kit instead of a paved road (OffroadCourse.cs).
                for (int i = 0; i < Markers; i++)
                    GateStations[i] = Layout.Markers[i];
                signals = BuildOffroad(root);
                for (int i = 0; i < Markers; i++)
                {
                    Frame frame = Sample(GateStations[i]);
                    // Tall timing planes, so a car bouncing over the rough ground still crosses them.
                    Gates[i] = new RaceGate(frame.At(0f, 3.2f), Vector3.ProjectOnPlane(frame.Forward, Vector3.up).normalized,
                        RoadHalf * 2f + 3f, 9f);
                }
                Camera = offroadCamera;
                return;
            }

            bool dome = Layout.Dome;
            var gravel = dome ? Textured("VesperConcrete", new Color(.47f, .43f, .40f), 4f) : Material(new Color(.46f, .276f, .19f));
            var soil = dome ? Textured("VesperConcrete", new Color(.40f, .34f, .30f), 11f) : Material(new Color(.48f, .294f, .203f));
            var paint = dome ? Glow(new Color(.96f, .93f, .86f), 1.6f) : Material(new Color(.87f, .83f, .64f));
            var amber = Material(new Color(.90f, .50f, .19f));
            var steel = Material(new Color(.18f, .245f, .233f));
            var concrete = Material(new Color(.57f, .47f, .37f));

            // The road is a heightmapped ribbon with laid rubber and repairs (RoadSurface.cs); everything laid along the
            // road (shoulders, lines, rails) follows its height through Lift.
            surface = new RoadSurface(this);
            asphalt = surface.Build(root, dome ? new Color(.15f, .152f, .16f) : new Color(.15f, .17f, .17f));
            leftShoulder = Strip(root, "Left gravel shoulder", -Shoulder, -RoadHalf, 0f, 0f, gravel, true);
            rightShoulder = Strip(root, "Right gravel shoulder", RoadHalf, Shoulder, 0f, 0f, gravel, true);
            // Circuits sit on flat ground; only the mountain road needs embankments.
            if (!Closed)
            {
                runoffLeft = Strip(root, "Left embankment", -Runoff, -Shoulder, 0f, 0f, soil, true, dropLeft: true);
                runoffRight = Strip(root, "Right embankment", Shoulder, Runoff, 0f, 0f, soil, true, dropRight: true);
            }
            ground = Box(root, "Basin", new Vector3(Layout.Middle.x, Closed ? -4.2f : -5f, Layout.Middle.z),
                new Vector3(3000f, 8f, 3600f), Quaternion.identity, soil, true).GetComponent<Collider>();
            var railContact = new PhysicsMaterial("Guardrail contact")
            {
                dynamicFriction = .08f, staticFriction = .11f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            foreach (int side in new[] { -1, 1 })
            {
                float edge = side * (RoadHalf - .23f);
                // Under the dome the venue lays its own lit edge lines; a second set here would flicker against them.
                if (!dome)
                    Line(root, "Road edge line", edge - .075f, edge + .075f, .018f, .018f, new Color(.87f, .83f, .64f));
                float rail = side * Shoulder;
                Collider wall = Strip(root, "Guardrail", rail, rail, .04f, .98f, steel, true, facingIn: side == -1);
                wall.sharedMaterial = railContact;
                // Under the dome the kit barriers stand on this line and the rail is only their collider.
                if (dome)
                    wall.GetComponent<MeshRenderer>().enabled = false;
                else
                    Strip(root, "Guardrail reflective cap", rail - .09f, rail + .09f, 1f, 1f, amber, false);
            }

            // Timing: start/finish plus the split gates (plans/split-gates.md), placed before the venue so that the
            // venue keeps its props clear of the arches.
            PlaceTiming();
            if (dome)
                BuildDome(root);
            else
                AddMarkings(root, paint, amber, steel, concrete);
            signals = BuildSplitGates(root, steel);

            if (dome)
            {
                Camera = Layout.Enclosed ? LightEnclosed(root) : LightDome(root);
                return;
            }

            var sun = new GameObject("Course sun", typeof(Light));
            sun.transform.SetParent(root, false);
            sun.transform.rotation = Quaternion.Euler(37f, -38f, 0f);
            Light light = sun.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, .83f, .63f);
            light.intensity = 1.05f;
            light.shadows = LightShadows.Soft;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.68f, .66f, .61f);
            RenderSettings.ambientEquatorColor = new Color(.56f, .46f, .36f);
            RenderSettings.ambientGroundColor = new Color(.31f, .25f, .22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0016f;
            RenderSettings.fogColor = new Color(.77f, .55f, .39f);

            var chase = new GameObject("Ground chase camera", typeof(Camera));
            chase.transform.SetParent(root, false);
            Camera = chase.GetComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = RenderSettings.fogColor;
            Camera.nearClipPlane = .18f;
            Camera.farClipPlane = 2200f;
        }

        internal Frame Sample(float station)
        {
            station = Closed ? Mathf.Repeat(station, Length) : Mathf.Clamp(station, 0f, Length);
            int index = Array.BinarySearch(distances, station);
            if (index >= 0)
                return frames[index];
            int next = ~index;
            float t = Mathf.InverseLerp(distances[next - 1], distances[next], station);
            return new Frame(Vector3.Lerp(frames[next - 1].Center, frames[next].Center, t),
                Quaternion.Slerp(frames[next - 1].Rotation, frames[next].Rotation, t));
        }

        // Race order between two markers. On a circuit the station restarts each lap, so count from the last marker.
        internal float LegProgress(float station, int gate) => !Closed ? station :
            Mathf.Repeat(station - GateStations[(gate + Markers - 1) % Markers], Length);

        internal float StationNear(Vector3 position, float previous)
        {
            int index = Array.BinarySearch(distances, previous);
            if (index < 0) index = ~index;
            int segments = frames.Length - 1;
            int start = Closed ? index - 24 : Mathf.Max(0, index - 24);
            int end = Closed ? index + 24 : Mathf.Min(frames.Length - 2, index + 24);
            float station = previous;
            float best = float.PositiveInfinity;
            for (int k = start; k <= end; k++)
            {
                int i = (k % segments + segments) % segments;
                Vector3 offset = position - frames[i].Center;
                Vector3 segment = frames[i + 1].Center - frames[i].Center;
                float t = Mathf.Clamp01(Vector3.Dot(offset, segment) / segment.sqrMagnitude);
                float error = (offset - segment * t).sqrMagnitude;
                if (error >= best)
                    continue;
                best = error;
                station = Mathf.Lerp(distances[i], distances[i + 1], t);
            }
            return station;
        }

        public bool IsSurface(Collider collider) => IsOffroad ? IsOffroadSurface(collider) :
            collider == asphalt || collider == leftShoulder || collider == rightShoulder ||
            collider == runoffLeft || collider == runoffRight || collider == ground;
        public float Grip(Collider collider) => collider == asphalt ? 1.37f :
            collider == leftShoulder || collider == rightShoulder ? .81f : .62f;

        // The gates a race of this many laps runs through. A single lap of a paved circuit ends back at the line
        // (with laps > 1 TimedGates adds the line itself); offroad and open courses end at their last marker.
        internal RaceGate[] TimingGates(int laps)
        {
            if (laps != 1 || !Closed || Layout.Offroad)
                return Gates;
            var lap = new RaceGate[Gates.Length + 1];
            Gates.CopyTo(lap, 0);
            lap[^1] = Gates[0];
            return lap;
        }

        internal void SetGate(int gate)
        {
            if (gate >= 0)
                gate %= Markers;
            if (lit == gate)
                return;
            if (lit >= 0)
                foreach (MeshRenderer renderer in signals[lit]) renderer.sharedMaterial = signalOff;
            lit = gate;
            if (lit >= 0)
                foreach (MeshRenderer renderer in signals[lit]) renderer.sharedMaterial = signalOn;
        }

        private Vector3 TerrainEdge(Frame frame, float offset)
        {
            Vector3 point = frame.At(offset);
            point.y = -1.15f;
            return point;
        }

        private Collider Strip(Transform root, string name, float left, float right, float low, float high, Material material,
            bool solid, bool dropLeft = false, bool dropRight = false, bool facingIn = false)
        {
            var vertices = new Vector3[frames.Length * 2];
            var triangles = new int[(frames.Length - 1) * 6];
            for (int i = 0; i < frames.Length; i++)
            {
                Frame frame = frames[i];
                bool wall = left == right;
                Vector3 heightAxis = wall ? Vector3.up : frame.Up;
                vertices[i * 2] = dropLeft ? TerrainEdge(frame, left) :
                    frame.At(left) + heightAxis * low + frame.Up * Lift(distances[i], left);
                vertices[i * 2 + 1] = dropRight ? TerrainEdge(frame, right) :
                    frame.At(right) + heightAxis * high + frame.Up * Lift(distances[i], right);
                if (i == frames.Length - 1)
                    continue;
                int v = i * 2;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = facingIn ? v + 1 : v + 2;
                triangles[t + 2] = facingIn ? v + 2 : v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = facingIn ? v + 3 : v + 2;
                triangles[t + 5] = facingIn ? v + 2 : v + 3;
            }
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var host = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(root, false);
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            host.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!solid)
                return null;
            var collider = host.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            return collider;
        }

        // A road line drawn with LitLine, which keeps it at least two pixels wide far away.
        private void Line(Transform root, string name, float left, float right, float low, float high, Color color,
            bool facingIn = false)
        {
            var material = new Material(Resources.Load<Shader>("LitLine")) { color = color };
            Strip(root, name, left, right, low, high, material, false, facingIn: facingIn);
            Mesh mesh = root.GetChild(root.childCount - 1).GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            var across = new List<Vector3>(vertices.Length);
            for (int i = 0; i < vertices.Length; i += 2)
            {
                Vector3 half = (vertices[i + 1] - vertices[i]) * .5f;
                across.Add(-half);
                across.Add(half);
            }
            mesh.SetUVs(0, across);
        }

        private void AddMarkings(Transform root, Material paint, Material amber, Material steel, Material concrete)
        {
            for (float s = 11f; s < Length - 10f; s += 18f)
            {
                Frame frame = Sample(s);
                Box(root, "Center line", frame.At(0f, .024f), new Vector3(.12f, .023f, 5.2f), frame.Rotation, paint);
            }

            // Chevron boards face traffic before the major changes in direction.
            for (float s = 52; s < Length - 80f; s += 24f)
            {
                Frame frame = Sample(s);
                float turn = Vector3.SignedAngle(frame.Forward, Sample(s + 55f).Forward, Vector3.up);
                if (Mathf.Abs(turn) < 20f)
                    continue;
                float side = -Mathf.Sign(turn);
                Vector3 board = frame.At(side * (Shoulder + .35f), 1.82f);
                Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(frame.Forward, Vector3.up));
                Box(root, "Bend marker post", board - Vector3.up * .9f, new Vector3(.12f, 1.8f, .13f), rotation, steel);
                Box(root, "Bend marker", board, new Vector3(1.18f, .71f, .14f), rotation, steel);
                for (int arm = -1; arm <= 1; arm += 2)
                    Box(root, "Bend chevron", board + rotation * new Vector3(-.06f, .13f * arm, -.09f),
                        new Vector3(.47f, .09f, .025f), rotation * Quaternion.Euler(0f, 0f, side * arm * 36f), amber);
            }

            for (float s = 28; !Closed && s < Length - 12f; s += 73f)
            {
                Frame frame = Sample(s);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 abutment = frame.At(side * (Shoulder - .1f), -.15f);
                    float height = Mathf.Max(1f, abutment.y + 1.3f);
                    Vector3 basePoint = new(abutment.x, -1f + height * .5f, abutment.z);
                    Quaternion alignment = Quaternion.LookRotation(Vector3.ProjectOnPlane(frame.Forward, Vector3.up));
                    Box(root, "Road viaduct pier", basePoint, new Vector3(3.2f, height, 4.4f), alignment, concrete);
                }
            }

            var random = new System.Random(471);
            var rock = Material(new Color(.42f, .251f, .171f));
            var pale = Material(new Color(.64f, .407f, .272f));
            for (int i = 0; i < 75; i++)
            {
                float s = (float)random.NextDouble() * Length;
                float offset = random.Next(50, 285) * (i % 2 == 0 ? -1f : 1f);
                Vector3 p = Sample(s).At(offset);
                bool clear = true;
                for (int k = 0; k < frames.Length; k += 5)
                {
                    Vector3 d = frames[k].Center - p;
                    if (d.x * d.x + d.z * d.z < 65f * 65f) { clear = false; break; }
                }
                if (!clear)
                    continue;
                float h = random.Next(8, 65);
                Box(root, "Basin escarpment", new Vector3(p.x, -4f + h * .32f, p.z),
                    new Vector3(random.Next(17, 69), h, random.Next(15, 54)),
                    Quaternion.Euler(random.Next(-13, 13), random.Next(0, 180), random.Next(-17, 17)), i % 3 == 0 ? pale : rock);
            }
        }

        internal static Material Material(Color color) => new(Shader.Find("Standard")) { color = color };

        private static Material Textured(string shader, Color color, float spacing = 7f)
        {
            var material = new Material(Resources.Load<Shader>(shader)) { name = shader };
            material.SetColor("_Base", color);
            material.SetFloat("_Spacing", spacing);
            return material;
        }

        private static Material Glow(Color color, float intensity)
        {
            Material material = Material(color * .5f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor("_EmissionColor", color * intensity);
            return material;
        }

        internal static GameObject Box(Transform parent, string name, Vector3 position, Vector3 dimensions,
            Quaternion rotation, Material material, bool solid = false)
        {
            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.SetLocalPositionAndRotation(position, rotation);
            shape.transform.localScale = dimensions;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid)
            {
                Collider collider = shape.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
            }
            return shape;
        }
    }

}
