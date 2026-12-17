using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    internal sealed class ProvingGroundCourse : IGroundSurface
    {
        private const float AsphaltGrip = 1.37f;
        private static readonly (string Name, float RelativeGrip, Color Color)[] LooseSurfaces =
        {
            ("GRAVEL", .75f, new Color(.42f, .39f, .35f)),
            ("DIRT", .85f, new Color(.46f, .27f, .14f))
        };

        private readonly Transform root;
        private readonly Dictionary<Collider, float> grip = new();
        private readonly Material asphalt = GroundCourse.Material(new Color(.19f, .20f, .21f));
        private readonly Material paint = GroundCourse.Material(new Color(.90f, .88f, .76f));
        private readonly Material orange = GroundCourse.Material(new Color(.93f, .28f, .08f));
        private readonly Font signFont = Resources.Load<Font>("Fonts/Xirod");

        internal ProvingGroundCourse(Transform root)
        {
            this.root = root;
            SurfaceBox("Asphalt apron", new Vector3(0f, -.5f, 0f), new Vector3(640f, 1f, 640f), asphalt);

            BuildSkidpad(new Vector3(-104f, .02f, 86f));
            BuildSlalom(100f);
            BuildBrakingStrip();

            CourseLabel("BUMPS", -100f, -170f);
            for (int i = 0; i < 3; i++)
            {
                float z = -155f + 12f * i;
                Vector3 crest = new(-100f, .10f + .07f * i, z + 1.5f);
                Ramp("Bump approach", new Vector3(-100f, 0f, z), crest, 8f, orange);
                Ramp("Bump departure", crest, new Vector3(-100f, 0f, z + 3f), 8f, orange);
            }

            CourseLabel("JUMP", 0f, -150f);
            Ramp("Jump", new Vector3(0f, 0f, -130f), new Vector3(0f, 1f, -122f), 8f, orange);

            CourseLabel("CURBS", 59f, -117f);
            foreach (float x in new[] { 55f, 63f })
            {
                SurfaceBox("Curb strip", new Vector3(x, 0f, -90f), new Vector3(.65f, .16f, 40f), orange);
                for (int i = 0; i < 10; i++)
                    Mark("Curb paint", new Vector3(x, .083f, -108f + 4f * i), new Vector3(.65f, .004f, 2f));
            }

            for (int i = 0; i < LooseSurfaces.Length; i++)
            {
                var surface = LooseSurfaces[i];
                float x = 113f + 58f * i;
                SurfaceBox(surface.Name, new Vector3(x, -.045f, -88f), new Vector3(44f, .14f, 72f),
                    GroundCourse.Material(surface.Color), surface.RelativeGrip);
                CourseLabel(surface.Name, x, -132f);
            }

            var sun = new GameObject("Proving ground sun", typeof(Light));
            sun.transform.SetParent(root, false);
            sun.transform.localRotation = Quaternion.Euler(48f, -32f, 0f);
            Light light = sun.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.54f, .53f, .52f);
        }

        public bool IsSurface(Collider collider) => grip.ContainsKey(collider);
        public float Grip(Collider collider) => grip[collider];

        private void BuildSkidpad(Vector3 center)
        {
            const int segments = 120;
            const float radius = 30f;
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                Vector3 radial = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                int inner = i * 2;
                int next = ((i + 1) % segments) * 2;
                vertices[inner] = radial * (radius - .18f);
                vertices[inner + 1] = radial * (radius + .18f);
                int t = i * 6;
                triangles[t] = inner;
                triangles[t + 1] = next;
                triangles[t + 2] = inner + 1;
                triangles[t + 3] = inner + 1;
                triangles[t + 4] = next;
                triangles[t + 5] = next + 1;
            }
            MeshMark("30 m skidpad ring", center, CreateMesh(vertices, triangles), paint);
            CourseLabel("30 M SKIDPAD", center.x, center.z - radius - 8f);
        }

        private void BuildSlalom(float x)
        {
            CourseLabel("SLALOM", x, 32f);
            Mesh cone = CreateMesh(new Vector3[]
            {
                new(-.27f, .015f, -.27f), new(-.27f, .015f, .27f), new(.27f, .015f, .27f),
                new(.27f, .015f, -.27f), new(0f, .82f, 0f)
            }, new[] { 0, 1, 4, 1, 2, 4, 2, 3, 4, 3, 0, 4 });
            for (int i = 0; i < 9; i++)
                MeshMark("Slalom cone", new Vector3(x, 0f, 44f + 18f * i), cone, orange);
        }

        private void BuildBrakingStrip()
        {
            const int start = 25;
            const int length = 250;
            CourseLabel("BRAKING STRIP", 0f, 14f);
            foreach (float x in new[] { -6f, 6f })
                Mark("Braking lane edge", new Vector3(x, .009f, start + length * .5f), new Vector3(.16f, .006f, length));
            for (int distance = 0; distance <= length; distance += 25)
            {
                float z = start + distance;
                Mark("Braking distance tick", new Vector3(5f, .018f, z), new Vector3(2f, .006f, .22f));
                CourseLabel($"{distance} M", 9f, z, .26f);
            }
            Mark("Braking start line", new Vector3(0f, .018f, start), new Vector3(12f, .006f, .35f));
        }

        private void SurfaceBox(string name, Vector3 center, Vector3 size, Material material, float relativeGrip = 1f)
        {
            GameObject box = GroundCourse.Box(root, name, center, size, Quaternion.identity, material, solid: true);
            grip.Add(box.GetComponent<Collider>(), AsphaltGrip * relativeGrip);
        }

        private void Ramp(string name, Vector3 from, Vector3 to, float width, Material material)
        {
            Vector3 rise = to - from;
            Quaternion rotation = Quaternion.LookRotation(rise);
            float depth = Mathf.Max(from.y, to.y) + .15f;
            Vector3 center = (from + to) * .5f - rotation * Vector3.up * (depth * .5f);
            GameObject slab = GroundCourse.Box(root, name, center, new Vector3(width, depth, rise.magnitude),
                rotation, material, solid: true);
            grip.Add(slab.GetComponent<Collider>(), AsphaltGrip);
        }

        private void Mark(string name, Vector3 center, Vector3 size) =>
            GroundCourse.Box(root, name, center, size, Quaternion.identity, paint);

        private static Mesh CreateMesh(Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void MeshMark(string name, Vector3 center, Mesh mesh, Material material)
        {
            var host = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(root, false);
            host.transform.localPosition = center;
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            host.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void CourseLabel(string label, float x, float z, float characterSize = .4f)
        {
            var host = new GameObject(label, typeof(TextMesh));
            host.transform.SetParent(root, false);
            host.transform.SetLocalPositionAndRotation(new Vector3(x, .03f, z), Quaternion.Euler(90f, 0f, 0f));
            var text = host.GetComponent<TextMesh>();
            text.text = label;
            text.anchor = TextAnchor.MiddleCenter;
            text.fontSize = 80;
            text.characterSize = characterSize;
            text.color = new Color(.95f, .90f, .75f);
            var renderer = host.GetComponent<MeshRenderer>();
            if (signFont != null)
            {
                text.font = signFont;
                renderer.sharedMaterial = signFont.material;
            }
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
