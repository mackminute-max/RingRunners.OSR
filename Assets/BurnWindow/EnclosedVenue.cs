using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BurnWindow
{
    // Enclosed Grand Prix venues (Xanadu Hall, Hotei Foundry, Sotra Bore, Menrva Deep). A hall puts one roof on trusses and
    // columns over the whole circuit; a tunnel circuit runs through a bore lined with ribs and lights, out of a vaulted
    // cavern around the start straight that holds the pits and grandstands. Pieces come from tools/blender/rr_enclosed_kit.py.
    internal sealed partial class GroundCourse
    {
        private const float HallRoof = 29f, TrussTop = 28.2f, TrussDepth = 3.2f, TrussModule = 24f;
        private const float TrussSpacing = 60f, ColumnPitch = 48f;
        private const float BoreHalf = 15.4f, BoreWall = 6.6f, BoreCrown = 10.4f, RibPitch = 18f;
        private const float CavernOut = 32f, CavernIn = 46f, CavernWall = 12f, CavernCrown = 27f;
        private const int ProfilePoints = 15;

        private List<(Vector3 Point, Vector3 Outward)> hallOutline;
        private float cavernFrom, cavernTo;

        // ---- Tunnels ----

        // The cavern spans the straight through the start line, at least 60 m before it and 200 m after.
        private void FitCavern()
        {
            float line = GateStations[0];
            float back = line;
            while (back > line - 300f && !Turning(back - 40f, back))
                back -= 10f;
            cavernFrom = Mathf.Min(back + 10f, line - 60f);
            cavernTo = Mathf.Clamp(StraightEnd(line) - 10f, line + 200f, line + 520f);
        }

        private bool InCavern(float s) => Mathf.Repeat(s - cavernFrom, Length) <= cavernTo - cavernFrom;

        private void BuildTunnel(TracksideKit kit, Transform venue, Dictionary<string, Material> materials)
        {
            Material lining = Textured("VesperConcrete", new Color(.62f, .63f, .64f), 5f);
            Material vault = Textured("VesperConcrete", new Color(.44f, .45f, .48f), 9f);
            Material charcoal = materials["MAT_RR_Track_Charcoal"];
            Material cyan = Glow(new Color(.35f, .88f, 1f), 2.2f);
            Material amber = Glow(new Color(1f, .62f, .24f), 2f);
            float boreFrom = cavernTo, boreTo = cavernFrom + Length;

            // Lining: the bore, the cavern vault, and bulkheads where the two meet.
            Lining(venue, "Tunnel lining", boreFrom, boreTo, false, lining);
            Lining(venue, "Cavern vault", cavernFrom, cavernTo, true, vault);
            Bulkhead(venue, cavernFrom, true, vault);
            Bulkhead(venue, cavernTo, false, vault);

            // Wall light lines along both sides of the bore, at bumper height and under the springing.
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (BoreHalf - .06f);
                Ribbon(venue, "Tunnel wall light", boreFrom, boreTo, f => (Point(f, x, 1.05f), Point(f, x, 1.3f)), cyan, side == 1);
                Ribbon(venue, "Tunnel wall band", boreFrom, boreTo, f => (Point(f, x, BoreWall - .5f), Point(f, x, BoreWall - .35f)), amber,
                    side == 1);
            }

            // Ribs and fixtures, clear of the portals.
            var halo = Spill(new Color(.34f, .50f, .62f), billboard: true);
            var pool = Spill(new Color(.20f, .27f, .33f), billboard: false);
            int rib = 0;
            for (float s = boreFrom + 9f; s < boreTo - 9f; s += RibPitch, rib++)
            {
                Frame frame = Sample(s);
                Quaternion along = Quaternion.LookRotation(Flat(frame.Forward), Vector3.up);
                kit.Place(venue, "TunnelRib", Floor(frame.Center), along, solid: true);
                Frame mid = Sample(s + RibPitch * .5f);
                Quaternion midAlong = Quaternion.LookRotation(Flat(mid.Forward), Vector3.up);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 top = Point(mid, side * 4.5f, BoreCrownAt(side * 4.5f) - .15f);
                    kit.Place(venue, "TunnelLight", top - Flat(mid.Forward) * 3f, midAlong);
                    Card(venue, "Tunnel light halo", top - Vector3.up * 1f, Quaternion.identity, 5f, halo);
                    Card(venue, "Tunnel light pool", mid.At(side * 4.5f, .05f), Quaternion.LookRotation(mid.Up, mid.Forward), 17f, pool);
                }
                if (rib % 8 == 4)
                    kit.Place(venue, "TunnelFan", Point(mid, 0f, BoreCrown - .1f), midAlong);
            }

            // Portals where the bore opens into the cavern, faced from inside the cavern.
            Frame exit = Sample(cavernFrom + 1.5f), entry = Sample(cavernTo - 1.5f);
            GameObject[] portals =
            {
                kit.Place(venue, "TunnelPortal", Floor(exit.Center), Quaternion.LookRotation(-Flat(exit.Forward), Vector3.up), solid: true),
                kit.Place(venue, "TunnelPortal", Floor(entry.Center), Quaternion.LookRotation(Flat(entry.Forward), Vector3.up), solid: true)
            };
            foreach (GameObject portal in portals)
            {
                Transform face = portal != null ? TracksideKit.Find(portal, "Sign_Face") : null;
                if (face != null && banners.Length > 0)
                    face.GetComponent<Renderer>().sharedMaterial = BannerScreen(banners[bannerIndex++ % banners.Length]);
            }

            // The cavern: arched ribs over the pit straight, hanging light rigs and their pools on the road.
            for (float s = cavernFrom + 12f; s < cavernTo - 6f; s += 24f)
            {
                Frame frame = Sample(s);
                (float left, float right) = CavernSides();
                Vector3 previous = Point(frame, -left + .8f, 0f);
                for (int k = 1; k < ProfilePoints; k++)
                {
                    Vector2 p = Profile(k, left, right, CavernWall, CavernCrown);
                    // Just inside the vault.
                    Vector3 next = Point(frame, p.x - Mathf.Sign(p.x) * .8f, Mathf.Max(0f, p.y - .6f));
                    Beam(venue, previous, next, 1.4f, 1.1f, charcoal);
                    previous = next;
                }
                Frame mid = Sample(s + 12f);
                Quaternion along = Quaternion.LookRotation(Flat(mid.Forward), Vector3.up);
                foreach (float x in new[] { -6f, 6f })
                {
                    kit.Place(venue, "HallLight", Point(mid, x, CavernCrown - 2.5f) - Flat(mid.Forward) * 6f, along);
                    Card(venue, "Cavern light pool", mid.At(x, .05f), Quaternion.LookRotation(mid.Up, mid.Forward), 26f, pool);
                }
            }
        }

        private (float Left, float Right) CavernSides() => infield == -1 ? (CavernIn, CavernOut) : (CavernOut, CavernIn);

        // The underside of the bore's arch at a distance across the road.
        private static float BoreCrownAt(float x) =>
            BoreWall + (BoreCrown - BoreWall) * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (BoreHalf * BoreHalf)));

        // One point of a tunnel cross-section: foot, wall top, an arch, wall top, foot, from the road's left to its right.
        private static Vector2 Profile(int k, float left, float right, float wall, float crown)
        {
            if (k == 0)
                return new Vector2(-left, 0f);
            if (k == ProfilePoints - 1)
                return new Vector2(right, 0f);
            float angle = Mathf.PI * (1f - (k - 1f) / (ProfilePoints - 3f));
            float middle = (right - left) * .5f, half = (left + right) * .5f;
            return new Vector2(middle + half * Mathf.Cos(angle), wall + (crown - wall) * Mathf.Sin(angle));
        }

        private Vector2 SectionPoint(int k, bool cavern)
        {
            if (!cavern)
                return Profile(k, BoreHalf, BoreHalf, BoreWall, BoreCrown);
            (float left, float right) = CavernSides();
            return Profile(k, left, right, CavernWall, CavernCrown);
        }

        // A point across the level road: offset to the right, height above the road's level centre.
        private static Vector3 Point(Frame frame, float offset, float height) =>
            Floor(frame.Center) + Flat(frame.Right) * offset + Vector3.up * height;

        private static Vector3 Floor(Vector3 p) => new(p.x, 0f, p.z);

        // A lining surface swept along the road between two stations, facing inwards.
        private void Lining(Transform venue, string name, float from, float to, bool cavern, Material material)
        {
            const float step = 2.5f;
            int rings = Mathf.Max(2, Mathf.CeilToInt((to - from) / step) + 1);
            var vertices = new Vector3[rings * ProfilePoints];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>((rings - 1) * (ProfilePoints - 1) * 6);
            for (int r = 0; r < rings; r++)
            {
                float s = Mathf.Lerp(from, to, r / (rings - 1f));
                Frame frame = Sample(s);
                float around = 0f;
                for (int k = 0; k < ProfilePoints; k++)
                {
                    Vector2 p = SectionPoint(k, cavern);
                    if (k > 0)
                        around += Vector2.Distance(p, SectionPoint(k - 1, cavern));
                    vertices[r * ProfilePoints + k] = Point(frame, p.x, p.y);
                    uvs[r * ProfilePoints + k] = new Vector2(s - from, around);
                }
                if (r == 0)
                    continue;
                for (int k = 0; k < ProfilePoints - 1; k++)
                {
                    int a = (r - 1) * ProfilePoints + k, b = a + ProfilePoints;
                    triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            }
            MeshPiece(venue, name, vertices, uvs, triangles, material);
        }

        // The wall between the bore's mouth and the cavern's section, facing into the cavern.
        private void Bulkhead(Transform venue, float station, bool cavernAhead, Material material)
        {
            Frame frame = Sample(station);
            var vertices = new Vector3[ProfilePoints * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>();
            for (int k = 0; k < ProfilePoints; k++)
            {
                Vector2 inner = SectionPoint(k, false), outer = SectionPoint(k, true);
                vertices[k] = Point(frame, inner.x, inner.y);
                vertices[ProfilePoints + k] = Point(frame, outer.x, outer.y);
                uvs[k] = inner;
                uvs[ProfilePoints + k] = outer;
                if (k == ProfilePoints - 1)
                    continue;
                int i = k, o = ProfilePoints + k;
                triangles.AddRange(cavernAhead ? new[] { i, i + 1, o, i + 1, o + 1, o } : new[] { i, o, i + 1, i + 1, o, o + 1 });
            }
            MeshPiece(venue, "Cavern bulkhead", vertices, uvs, triangles, material);
        }

        // A thin band between two edges swept along the road.
        private void Ribbon(Transform venue, string name, float from, float to, Func<Frame, (Vector3, Vector3)> edges, Material material,
            bool flip)
        {
            const float step = 3f;
            int rings = Mathf.Max(2, Mathf.CeilToInt((to - from) / step) + 1);
            var vertices = new Vector3[rings * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>();
            for (int r = 0; r < rings; r++)
            {
                (Vector3 a, Vector3 b) = edges(Sample(Mathf.Lerp(from, to, r / (rings - 1f))));
                vertices[r * 2] = a;
                vertices[r * 2 + 1] = b;
                uvs[r * 2] = new Vector2(r, 0f);
                uvs[r * 2 + 1] = new Vector2(r, 1f);
                if (r == 0)
                    continue;
                int v = (r - 1) * 2;
                triangles.AddRange(flip ? new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 } : new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
            }
            MeshPiece(venue, name, vertices, uvs, triangles, material).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static GameObject MeshPiece(Transform venue, string name, Vector3[] vertices, Vector2[] uvs, List<int> triangles,
            Material material)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var host = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(venue, false);
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            host.GetComponent<MeshRenderer>().sharedMaterial = material;
            return host;
        }

        // ---- Halls ----

        // The walled outline of the dome venues, a flat roof over it on long-span trusses, columns wherever the road leaves
        // room, light rigs under the trusses and screens hung over the straights.
        private void BuildHall(TracksideKit kit, Transform venue, Dictionary<string, Material> materials)
        {
            BuildWalledShell(venue, materials, HallRoof, glazed: false);
            List<(Vector3 Point, Vector3 Outward)> outline = hallOutline;
            bool foundry = Layout.Index == HoteiFoundryIndex;
            Material roof = Textured("VesperConcrete", foundry ? new Color(.30f, .27f, .25f) : new Color(.26f, .28f, .31f), 10f);
            Material skylight = Glow(foundry ? new Color(.85f, .62f, .38f) : new Color(.55f, .68f, .82f), .55f);

            // Roof: a fan over the convex outline, facing down.
            Vector3 centre = Vector3.zero;
            foreach ((Vector3 point, _) in outline)
                centre += point;
            centre /= outline.Count;
            var vertices = new Vector3[outline.Count + 1];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>();
            vertices[0] = centre + Vector3.up * (HallRoof + .3f);
            for (int i = 0; i < outline.Count; i++)
            {
                vertices[i + 1] = outline[i].Point + Vector3.up * (HallRoof + .3f);
                triangles.AddRange(new[] { 0, (i + 1) % outline.Count + 1, i + 1 });
            }
            for (int i = 0; i < vertices.Length; i++)
                uvs[i] = new Vector2(vertices[i].x, vertices[i].z) * .1f;
            MeshPiece(venue, "Hall roof", vertices, uvs, triangles, roof).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach ((Vector3 point, _) in outline)
            {
                minZ = Mathf.Min(minZ, point.z);
                maxZ = Mathf.Max(maxZ, point.z);
            }
            int lines = Mathf.Max(1, Mathf.FloorToInt((maxZ - minZ) / TrussSpacing));
            float spacing = (maxZ - minZ) / (lines + 1);
            for (int line = 1; line <= lines; line++)
            {
                float z = minZ + spacing * line;
                if (!Span(outline, z, out float x0, out float x1))
                    continue;
                x0 += .8f;
                x1 -= .8f;
                int modules = Mathf.CeilToInt((x1 - x0) / TrussModule);
                float stretch = (x1 - x0) / (modules * TrussModule), length = TrussModule * stretch;
                Quaternion across = Quaternion.LookRotation(Vector3.right, Vector3.up);
                for (int m = 0; m < modules; m++)
                {
                    GameObject truss = kit.Place(venue, "HallTruss", new Vector3(x0 + m * length, TrussTop, z), across);
                    if (truss != null)
                        truss.transform.localScale = new Vector3(1f, 1f, stretch);
                    if (m % 2 == 0)
                        kit.Place(venue, "HallLight", new Vector3(x0 + (m + .5f) * length - 6f, TrussTop - TrussDepth, z), across);
                }
                // Skylight strip in the roof between this truss line and the next.
                Box(venue, "Hall skylight", new Vector3((x0 + x1) * .5f, HallRoof + .2f, z + spacing * .5f),
                    new Vector3(x1 - x0 - 30f, .1f, 3f), Quaternion.identity, skylight);
                for (float x = x0 + ColumnPitch * .5f; x < x1 - 8f; x += ColumnPitch)
                {
                    var node = new Vector3(x, 0f, z);
                    if (Clear(node, Shoulder + 7f, new List<(Vector3, float)>()))
                        kit.Place(venue, "HallColumn", node, across, solid: true);
                }
            }

            // Screens over the straights, facing the oncoming cars.
            for (float s = 150f; s < Length - 100f; s += 280f)
            {
                if (Turning(s - 70f, s + 70f))
                    continue;
                Frame frame = Sample(s);
                GameObject screen = kit.Place(venue, "HallBillboard", Floor(frame.Center) + Vector3.up * 24.5f,
                    Quaternion.LookRotation(Flat(frame.Forward), Vector3.up));
                Transform face = screen != null ? TracksideKit.Find(screen, "Sign_Face") : null;
                if (face != null && banners.Length > 0)
                    face.GetComponent<Renderer>().sharedMaterial = BannerScreen(banners[bannerIndex++ % banners.Length]);
            }
        }

        // Where a line of constant z crosses the closed outline.
        private static bool Span(List<(Vector3 Point, Vector3 Outward)> outline, float z, out float x0, out float x1)
        {
            x0 = float.MaxValue;
            x1 = float.MinValue;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector3 a = outline[i].Point, b = outline[(i + 1) % outline.Count].Point;
                if ((a.z - z) * (b.z - z) > 0f || Mathf.Approximately(a.z, b.z))
                    continue;
                float x = Mathf.Lerp(a.x, b.x, (z - a.z) / (b.z - a.z));
                x0 = Mathf.Min(x0, x);
                x1 = Mathf.Max(x1, x);
            }
            return x1 > x0;
        }

        // ---- Lighting ----

        // No sky: an even light from the roof or the tunnel crown, dark ambient, and haze for depth.
        private Camera LightEnclosed(Transform root)
        {
            bool tunnel = Layout.Tunnel;
            var lamp = new GameObject("Roof light", typeof(Light));
            lamp.transform.SetParent(root, false);
            lamp.transform.rotation = Quaternion.Euler(74f, -30f, 0f);
            Light light = lamp.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = tunnel ? new Color(.86f, .93f, 1f) : new Color(1f, .95f, .88f);
            light.intensity = tunnel ? .55f : .9f;
            light.shadows = LightShadows.None;
            RenderSettings.skybox = null;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = tunnel ? new Color(.30f, .34f, .40f) : new Color(.48f, .48f, .50f);
            RenderSettings.ambientEquatorColor = tunnel ? new Color(.24f, .25f, .27f) : new Color(.38f, .36f, .34f);
            RenderSettings.ambientGroundColor = tunnel ? new Color(.10f, .10f, .11f) : new Color(.20f, .18f, .17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = tunnel ? .0032f : .0011f;
            RenderSettings.fogColor = tunnel ? new Color(.06f, .07f, .09f) : new Color(.20f, .20f, .22f);

            var chase = new GameObject("Ground chase camera", typeof(Camera));
            chase.transform.SetParent(root, false);
            Camera camera = chase.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.nearClipPlane = .18f;
            camera.farClipPlane = 2400f;
            return camera;
        }
    }
}
