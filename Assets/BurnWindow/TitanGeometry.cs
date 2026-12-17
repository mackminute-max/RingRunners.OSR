using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal sealed class TitanMesh
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<int> triangles = new();
        private readonly List<Vector2> uv = new();

        internal void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Face(a, b, c, d, outward, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }

        internal void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward,
            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            uv.Add(uvA);
            uv.Add(uvB);
            uv.Add(uvC);
            uv.Add(uvD);
            bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f;
            triangles.Add(first);
            triangles.Add(first + (front ? 1 : 2));
            triangles.Add(first + (front ? 2 : 1));
            triangles.Add(first);
            triangles.Add(first + (front ? 2 : 3));
            triangles.Add(first + (front ? 3 : 2));
        }

        internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            uv.Add(Vector2.zero);
            uv.Add(Vector2.right);
            uv.Add(Vector2.up);
            bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f;
            triangles.Add(first);
            triangles.Add(first + (front ? 1 : 2));
            triangles.Add(first + (front ? 2 : 1));
        }

        internal Mesh Build(string name, bool smooth = false)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            if (smooth)
                WeldNormals(mesh);
            return mesh;
        }

        private void WeldNormals(Mesh mesh)
        {
            Vector3[] normals = mesh.normals;
            var summed = new Dictionary<Vector3Int, Vector3>();
            var verticesByPosition = new Vector3Int[vertices.Count];
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3Int position = Vector3Int.RoundToInt(vertices[i] * 10000f);
                verticesByPosition[i] = position;
                summed.TryGetValue(position, out Vector3 normal);
                summed[position] = normal + normals[i];
            }
            for (int i = 0; i < normals.Length; i++)
                normals[i] = summed[verticesByPosition[i]].normalized;
            mesh.normals = normals;
        }
    }

    internal static class TitanGeometry
    {
        private static Mesh cube;

        internal static void AddLapLineMarkings(Transform gate, Material light, Material dark, float y, float depth)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int face = -1; face <= 1; face += 2)
                {
                    for (int row = 0; row < 2; row++)
                    {
                        for (int column = 0; column < 4; column++)
                        {
                            var center = new Vector3(side * (16.8f + column * 1.12f), y + (.5f - row) * 1.12f, face * depth);
                            Block("Start/finish check", gate, center, new Vector3(1.12f, 1.12f, .20f),
                                (row + column) % 2 == 0 ? light : dark);
                        }
                    }
                }
            }
        }

        internal static Transform Group(string name, Transform parent)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            return item;
        }

        internal static MeshRenderer Model(string name, Transform parent, Mesh mesh, Material material)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        internal static Transform Block(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            if (cube == null)
                cube = UnitBox();
            Transform transform = Model(name, parent, cube, material).transform;
            transform.localPosition = position;
            transform.localScale = scale;
            return transform;
        }

        internal static Transform Beam(string name, Transform parent, Vector3 from, Vector3 to,
            float breadth, float depth, Material material)
        {
            Vector3 delta = to - from;
            Transform beam = Block(name, parent, (from + to) * .5f, new Vector3(breadth, delta.magnitude + .08f, depth), material);
            beam.localRotation = Quaternion.LookRotation(Vector3.forward, delta);
            return beam;
        }

        internal static Material Surface(string name, Color color, float glossiness = .12f)
        {
            Material material = ShaderMaterial("TitanCel", name);
            material.color = color;
            material.SetFloat("_Glossiness", glossiness);
            return material;
        }

        internal static Material ShaderMaterial(string resource, string name)
        {
            return new Material(Resources.Load<Shader>(resource)) { name = name };
        }

        private static Mesh UnitBox()
        {
            var builder = new TitanMesh();
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 up = axis == 1 ? Vector3.forward : Vector3.up;
                Vector3 normal = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
                Vector3 across = Vector3.Cross(up, normal) * .5f;
                up *= .5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 center = normal * (side * .5f);
                    builder.Face(center - across - up, center + across - up,
                        center + across + up, center - across + up, normal * side);
                }
            }
            return builder.Build("Faceted Unit Box");
        }
    }
}
