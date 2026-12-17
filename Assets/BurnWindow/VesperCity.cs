using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace BurnWindow
{
    internal sealed partial class VesperCity : IGroundSurface
    {
        internal const string Name = "Vesper Dome";
        internal const float Block = 220f;
        internal const int GridRadius = 7;
        internal const float Edge = GridRadius * Block;
        private readonly Transform root;
        private readonly HashSet<Collider> surfaces = new();
        private readonly Dictionary<Material, Geometry> decor = new();
        private readonly List<Frame[]> roads = new();
        private readonly List<Frame[]> ramps = new();
        private readonly List<Frame[]> diagonals = new();
        private readonly Random random = new(27137);
        private readonly Material road, paving, steel, paint, pale, cyan, rose, amber, violet, jade;
        private readonly Material[] facades;
        private readonly Font signFont;
        internal Camera Camera { get; }
        internal Vector3 Spawn => new(-25f, .27f, -69f);
        internal const float CityLimit = Edge + 26f;
        internal int DeckCount => roads.Count + ramps.Count;
        internal int RampCount => ramps.Count;

        private static readonly string[] Names = { "Prism Core", "Lantern Ward", "Helix Works", "Glass Harbor", "Aster Gardens" };

        internal VesperCity(Transform root)
        {
            this.root = root;
            signFont = Resources.Load<Font>("Fonts/Xirod");
            road = new Material(Resources.Load<Shader>("VesperAsphalt")) { name = "Vesper asphalt" };
            paving = GroundCourse.Material(new Color(.145f, .175f, .22f));
            steel = GroundCourse.Material(new Color(.071f, .094f, .133f));
            soffit = Concrete("Textured deck undersides", new Color(.107f, .147f, .193f), 8.5f);
            walkway = Concrete("Sidewalk slabs", new Color(.21f, .24f, .28f), 2.1f);
            curb = Concrete("Curb edging", new Color(.33f, .36f, .39f), 1.1f);
            paint = Glow("Road markings", new Color(.45f, .53f, .59f), .25f);
            pale = Glow("Street lighting", new Color(.65f, .88f, 1f), 1.15f);
            cyan = Glow("Prism cyan", new Color(.12f, .83f, 1f), 1.25f);
            rose = Glow("Lantern rose", new Color(1f, .17f, .50f), 1.2f);
            amber = Glow("Helix amber", new Color(1f, .59f, .18f), 1.05f);
            violet = Glow("Harbor violet", new Color(.46f, .49f, 1f), 1.14f);
            jade = Glow("Aster jade", new Color(.23f, .93f, .66f), 1.08f);
            facades = new[]
            {
                Facade(new Color(.079f, .111f, .15f), new Color(.20f, .67f, .92f)),
                Facade(new Color(.139f, .071f, .12f), new Color(1f, .38f, .55f)),
                Facade(new Color(.14f, .107f, .105f), new Color(.96f, .53f, .24f)),
                Facade(new Color(.078f, .095f, .152f), new Color(.57f, .60f, 1f)),
                Facade(new Color(.059f, .125f, .128f), new Color(.31f, .89f, .65f))
            };

            var deck = GroundCourse.Box(root, "City foundation", new Vector3(0f, -2f, 0f),
                new Vector3(2f * CityLimit, 4f, 2f * CityLimit), Quaternion.identity, road, true);
            surfaces.Add(deck.GetComponent<Collider>());
            BuildRoads();
            BuildBlocks();
            BuildStreetDetails();
            BuildHorizon();
            foreach (var item in decor)
                item.Value.Create(root, item.Key.name, item.Key);
            decor.Clear();

            var cameraHost = new GameObject("Vesper chase camera", typeof(Camera));
            cameraHost.transform.SetParent(root, false);
            Camera = cameraHost.GetComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.nearClipPlane = .15f;
            Camera.farClipPlane = 5700f;
        }

        private static Material Concrete(string name, Color color, float spacing)
        {
            var material = new Material(Resources.Load<Shader>("VesperConcrete")) { name = name };
            material.SetColor("_Base", color);
            material.SetFloat("_Spacing", spacing);
            return material;
        }

        public bool IsSurface(Collider collider) => surfaces.Contains(collider);
        public float Grip(Collider collider) => collider == sidewalkSurface ? 1.16f : 1.37f;

        internal static int District(Vector3 position)
        {
            if (Mathf.Abs(position.x) <= Block * 1.15f && Mathf.Abs(position.z) <= Block * 1.15f)
                return 0;
            if (position.x < 0f)
                return position.z >= 0f ? 1 : 2;
            return position.z >= 0f ? 3 : 4;
        }

        internal static string DistrictName(Vector3 position) => Names[District(position)];
        private Material Accent(int district) => district switch
        {
            1 => rose, 2 => amber, 3 => violet, 4 => jade, _ => cyan
        };

        private static Material Facade(Color wall, Color light)
        {
            var material = new Material(Resources.Load<Shader>("VesperFacade")) { name = "City facades" };
            material.SetColor("_Wall", wall);
            material.SetColor("_Window", light);
            return material;
        }

        private static Material Glow(string name, Color tint, float level)
        {
            Material material = GroundCourse.Material(tint * .63f);
            material.name = name;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", tint * level);
            return material;
        }

        private Geometry Batch(Material material)
        {
            if (!decor.TryGetValue(material, out Geometry batch))
                decor.Add(material, batch = new Geometry());
            return batch;
        }

        private void Box(Vector3 center, Vector3 size, Material material, float yaw = 0f) =>
            Batch(material).Box(center, size, Quaternion.Euler(0f, yaw, 0f));

        private void Beam(Vector3 a, Vector3 b, float width, float height, Material material)
        {
            Vector3 delta = b - a;
            if (delta.sqrMagnitude > .0001f)
                Batch(material).Box((a + b) * .5f, new Vector3(width, height, delta.magnitude),
                    Quaternion.LookRotation(delta));
        }

        private BoxCollider Solid(string name, Vector3 position, Vector3 size, Quaternion orientation)
        {
            var host = new GameObject(name, typeof(BoxCollider));
            host.transform.SetParent(root, false);
            host.transform.SetLocalPositionAndRotation(position, orientation);
            BoxCollider collider = host.GetComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }

        private void Sign(string label, Vector3 position, int district, float size, float yaw = 0f)
        {
            var host = new GameObject(label, typeof(TextMesh));
            host.transform.SetParent(root, false);
            host.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var text = host.GetComponent<TextMesh>();
            text.text = label;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 80;
            text.characterSize = size / 20f;
            Color accent = Accent(district).GetColor("_EmissionColor");
            text.color = Color.Lerp(accent, Color.white, .24f);
            var renderer = host.GetComponent<MeshRenderer>();
            if (signFont != null)
            {
                text.font = signFont;
                renderer.sharedMaterial = signFont.material;
            }
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal bool ProbeSurface(Vector3 above, float depth, out RaycastHit hit)
        {
            if (Physics.Raycast(above, Vector3.down, out hit, depth, ~0, QueryTriggerInteraction.Ignore) &&
                IsSurface(hit.collider))
                return true;
            return false;
        }

        private sealed class Geometry
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<int> triangles = new();
            internal Bounds Bounds { get; private set; }

            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                triangles.Add(i);
                triangles.Add(i + 1);
                triangles.Add(i + 2);
                triangles.Add(i);
                triangles.Add(i + 2);
                triangles.Add(i + 3);
            }

            internal void Box(Vector3 center, Vector3 size, Quaternion orientation)
            {
                Vector3 x = orientation * Vector3.right * (size.x * .5f);
                Vector3 y = orientation * Vector3.up * (size.y * .5f);
                Vector3 z = orientation * Vector3.forward * (size.z * .5f);
                Vector3 a = center - x - y - z;
                Vector3 b = center + x - y - z;
                Vector3 c = center + x + y - z;
                Vector3 d = center - x + y - z;
                Vector3 e = center - x - y + z;
                Vector3 f = center + x - y + z;
                Vector3 g = center + x + y + z;
                Vector3 h = center - x + y + z;
                Quad(a, d, c, b);
                Quad(e, f, g, h);
                Quad(a, e, h, d);
                Quad(b, c, g, f);
                Quad(d, h, g, c);
                Quad(a, b, f, e);
            }

            internal Mesh CreateMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65535)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                Bounds = mesh.bounds;
                return mesh;
            }

            internal MeshCollider Create(Transform parent, string name, Material material, bool solid = false)
            {
                if (vertices.Count == 0)
                    return null;

                var host = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                host.transform.SetParent(parent, false);
                Mesh mesh = CreateMesh(name);
                host.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = host.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (!solid)
                    return null;
                var collider = host.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                return collider;
            }
        }
    }
}
