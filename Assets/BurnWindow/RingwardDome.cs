using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    // Domed Ground venues (Ringward Dome, Kraken Grand Prix): the circuit dressed with the Blender trackside kit
    // under a pressure dome, with Saturn overhead. The dome is a stadium shape fitted around the circuit.
    internal sealed partial class GroundCourse
    {
        private const float BarrierPitch = 3f;
        private float DomeSpring = 41.14f;         // where the ribs start: pylon arm tips, or the wall top
        private float DomeRise;
        private float DomeFoot;                    // pylon distance from the dome's centre line
        private Vector3 DomeSouth, DomeNorth;      // ends of the dome's centre line, which runs along world Z
        private int infield;                       // the side of the road the infield is on: -1 left, 1 right
        private static readonly Vector3 SunDirection = new Vector3(.62f, .36f, .44f).normalized;

        internal int MissingKitAssets { get; private set; }
        internal int Infield => infield;
        private Texture2D[] banners = new Texture2D[0];
        private int bannerIndex;
        private readonly Dictionary<Texture2D, Material> screens = new();
        private readonly Dictionary<Texture2D, Material> prints = new();

        private void BuildDome(Transform root)
        {
            var venue = new GameObject(Title + " venue").transform;
            FitDome();
            venue.SetParent(root, false);
            var materials = KitMaterials();
            var kit = new TracksideKit(materials);
            MissingKitAssets = kit.Missing;
            if (kit.Missing > 0)
                Debug.LogError($"{Title}: {kit.Missing} trackside kit models are missing from Resources/Ground/Track.");
            TracksideKit enclosed = null;
            if (Layout.Enclosed)
            {
                enclosed = new TracksideKit(materials, TracksideKit.EnclosedFolder, TracksideKit.EnclosedNames);
                MissingKitAssets += enclosed.Missing;
                if (enclosed.Missing > 0)
                    Debug.LogError($"{Title}: {enclosed.Missing} enclosed kit models are missing from Resources/Ground/Track.");
                if (Layout.Tunnel)
                    FitCavern();
            }

            foreach (int side in new[] { -1, 1 })
            {
                // Lit road edges; no centre line.
                float edge = side * (RoadHalf - .25f);
                Line(venue, "Lit edge line", edge - .1f, edge + .1f, .021f, .021f, new Color(1f, .98f, .92f));
                // An amber light strip runs along the foot of each barrier.
                float foot = side * (Shoulder - .03f);
                Line(venue, "Barrier light strip", foot, foot, .07f, .16f, new Color(1f, .68f, .26f), facingIn: side == -1);
            }

            for (float s = 0f; s + BarrierPitch <= Length + .01f; s += BarrierPitch)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    GameObject barrier = Run(kit, venue, "Barrier_Straight", s, side, Shoulder + .225f, -.06f, false);
                    if (barrier == null)
                        continue;
                    GameObject fence = Run(kit, venue, "CatchFence", s, side, Shoulder + .225f, 1.04f, false);
                    if (fence != null)
                        SoftenNet(fence);
                }
            }

            // Kerbs line both edges through the banked turns.
            for (float s = 0f; s + BarrierPitch <= Length; s += BarrierPitch)
            {
                if (!Turning(s - 24f, s + 24f))
                    continue;
                foreach (int side in new[] { -1, 1 })
                    Run(kit, venue, "Kerb_Straight", s, side, RoadHalf + .33f, -.055f, true);
            }

            // The start/finish arch is one of the split gates (SplitGates.cs); impact stacks guard its legs.
            foreach (int side in new[] { -1, 1 })
            {
                Frame before = Sample(GateStations[0] - 2.2f);
                kit.Place(venue, "ImpactStack", before.At(side * 11.3f), Quaternion.LookRotation(-before.Forward, before.Up), solid: true);
            }

            // Start straight: grandstands outside, pit garages in the infield; more stands along the longest other straight.
            int outside = -infield;
            var taken = new List<(Vector3 Point, float Radius)>(gateClearance);
            float startEnd = StraightEnd(GateStations[0]);
            float standsTo = Mathf.Min(430f, startEnd - 40f);
            Stands(kit, venue, 70f, standsTo, outside, taken);
            (float from, float to) = LongestStraight(startEnd + 40f, Length - 60f);
            // Tunnels have no room beside the road outside the cavern.
            if (to - from > 140f && !Layout.Tunnel)
                Stands(kit, venue, from + 30f, to - 30f, outside, taken);

            Material apron = Textured("VesperConcrete", new Color(.50f, .47f, .44f), 5f);
            float pitFrom = 110f, pitTo = Mathf.Min(385f, startEnd - 50f);
            for (float s = pitFrom; s <= pitTo; s += 5f)
            {
                Frame frame = Sample(s + (infield == 1 ? 5f : 0f));
                Vector3 corner = Ground(frame.At(infield * (Shoulder + 10f)));
                Vector3 middle = Ground(Sample(s + 2.5f).At(infield * (Shoulder + 14f)));
                if (!Clear(middle, Shoulder + 12f, taken))
                    continue;
                kit.Place(venue, "PitGarage", corner, Quaternion.LookRotation(infield * Flat(frame.Right), Vector3.up));
                taken.Add((middle, 6f));
            }
            Frame pit = Sample((pitFrom + pitTo) * .5f);
            Box(venue, "Pit apron", Ground(pit.At(infield * (Shoulder + 5f))) - Vector3.up * .45f,
                new Vector3(9.6f, 1f, pitTo - pitFrom + 15f), Quaternion.LookRotation(Flat(pit.Forward)), apron);
            foreach (float s in new[] { pitFrom - 6f, pitTo + 11f })
            {
                Frame frame = Sample(s);
                for (int i = 0; i < 3; i++)
                    kit.Place(venue, "ImpactStack", Ground(frame.At(infield * (Shoulder + 2f + 2.2f * i))),
                        Quaternion.LookRotation(Flat(frame.Forward) * (s < pitFrom ? 1f : -1f), Vector3.up));
            }

            // Billboards behind the barriers, light towers around the circuit, wherever no other road is near.
            // The small kit signs are glowing screens showing the sponsor banners; circuits with large billboards
            // (Kraken Grand Prix) put the big printed boards there instead (PlaceBillboards).
            banners = Resources.LoadAll<Texture2D>("Ground/Banners");
            System.Array.Sort(banners, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (Layout.LargeBillboards)
                PlaceBillboards(kit, venue, taken);
            else
                for (float s = 40f; s < Length - 20f; s += 115f)
                {
                    Frame frame = Sample(s);
                    int side = (int)Mathf.Repeat(s / 115f, 2f) * 2 - 1;
                    Vector3 at = Ground(frame.At(side * (Shoulder + 1.6f)));
                    if (!Clear(at, Shoulder + 1f, taken) || (Layout.Tunnel && !InCavern(s)))
                        continue;
                    GameObject sign = kit.Place(venue, "Signage", at, Quaternion.LookRotation(-side * Flat(frame.Right), Vector3.up));
                    Transform face = sign != null ? TracksideKit.Find(sign, "Sign_Face") : null;
                    if (face != null && banners.Length > 0)
                        face.GetComponent<Renderer>().sharedMaterial = BannerScreen(banners[bannerIndex++ % banners.Length]);
                    taken.Add((at, 3f));
                }
            // Enclosed venues are lit from the roof or the tunnel crown instead of by light towers.
            for (float s = 20f; s < Length && !Layout.Enclosed; s += 68f)
            {
                Frame frame = Sample(s);
                foreach (int side in new[] { -1, 1 })
                {
                    float offset = side * (Shoulder + 12.5f);
                    if (side == infield && s > pitFrom - 10f && s < pitTo + 10f)
                        offset = side * (Shoulder + 21f);
                    Vector3 at = Ground(frame.At(offset));
                    if (!Clear(at, Shoulder + 4f, taken))
                        continue;
                    GameObject tower = kit.Place(venue, "LightTower", at, Quaternion.LookRotation(-side * Flat(frame.Right), Vector3.up));
                    taken.Add((at, 3f));
                    if (Night && tower != null)
                        LampGlow(venue, tower, s, side);
                }
            }

            // Saw-cut patches, sealed cracks and drains from the kit, laid on the road's heightmap.
            surface?.LayPieces(venue, kit);
            if (Night || Layout.Tunnel)
                LightTheRoad(venue);
            if (Layout.Hall)
                BuildHall(enclosed, venue, materials);
            else if (Layout.Tunnel)
                BuildTunnel(enclosed, venue, materials);
            else if (Layout.DomeWall)
                BuildWalledShell(venue, materials);
            else
                BuildDomeShell(kit, venue, materials);
            if (!Layout.Enclosed)
                BuildSkyline(venue);
            StaticBatchingUtility.Combine(venue.gameObject);
            if (TrialVerification.Has("-dome-shots"))
                venue.gameObject.AddComponent<RingwardDomeShots>().Course = this;
        }

        private Material netMaterial;
        private Mesh netLeansRight, netLeansLeft;

        // Swaps the fence's wire geometry for a flat panel with the same outline and fold.
        private void SoftenNet(GameObject fence)
        {
            Transform wires = TracksideKit.Find(fence, "Diamond_Mesh_LOD0");
            Renderer drawn = wires != null ? wires.GetComponent<Renderer>() : null;
            if (drawn == null)
                return;
            Bounds bounds = drawn.bounds;
            Vector3 centre = fence.transform.InverseTransformPoint(bounds.center);
            bool right = centre.x > 0f;
            ref Mesh mesh = ref (right ? ref netLeansRight : ref netLeansLeft);
            if (mesh == null)
            {
                // Half the run is 1.5 m; the panel stops at the posts.
                float near = centre.z - 1.415f, far = centre.z + 1.415f, lean = right ? .325f : -.325f;
                var rows = new (float X, float Y, float V)[] { (0f, .15f, .15f), (0f, 1.96f, 1.96f), (lean, 2.46f, 2.556f) };
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                foreach ((float x, float y, float v) in rows)
                {
                    vertices.Add(new Vector3(x, y, near));
                    vertices.Add(new Vector3(x, y, far));
                    uvs.Add(new Vector2(0f, v));
                    uvs.Add(new Vector2(2.83f, v));
                }
                mesh = new Mesh { name = "Fence net", vertices = vertices.ToArray(), uv = uvs.ToArray(),
                    triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 } };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
            netMaterial ??= new Material(Resources.Load<Shader>("FenceNet")) { name = "Fence net" };
            drawn.enabled = false;
            var panel = new GameObject("Fence net", typeof(MeshFilter), typeof(MeshRenderer));
            panel.transform.SetParent(fence.transform, false);
            panel.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = panel.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = netMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Grandstand bays (8 m each) with roofs along one side of the road between two stations.
        private void Stands(TracksideKit kit, Transform venue, float from, float to, int side, List<(Vector3 Point, float Radius)> taken)
        {
            for (float s = from; s <= to; s += 8f)
            {
                // The stand's origin is its front-left corner and its +X runs along the front.
                Frame corner = Sample(side == 1 ? s + 8f : s);
                Quaternion facing = Quaternion.LookRotation(side * Flat(corner.Right), Vector3.up);
                Vector3 middle = Ground(Sample(s + 4f).At(side * (Shoulder + 6.3f)));
                if (!Clear(middle, Shoulder + 5f, taken))
                    continue;
                GameObject stand = kit.Place(venue, "Grandstand", Ground(corner.At(side * (Shoulder + 3.4f))), facing);
                if (stand != null)
                    kit.Place(venue, "Grandstand_Roof", stand.transform.position + Vector3.up * 3.28f, facing);
                taken.Add((middle, 6f));
            }
        }

        // True when a prop at p stays this far from every part of the road and clear of props already placed.
        private bool Clear(Vector3 p, float fromRoad, List<(Vector3 Point, float Radius)> taken)
        {
            for (int i = 0; i < frames.Length; i += 2)
            {
                Vector3 d = frames[i].Center - p;
                if (d.x * d.x + d.z * d.z < fromRoad * fromRoad)
                    return false;
            }
            foreach ((Vector3 point, float radius) in taken)
                if ((point - p).sqrMagnitude < radius * radius)
                    return false;
            return true;
        }

        private float StraightEnd(float from)
        {
            float s = from;
            while (s < Length - 30f && !Turning(s, s + 40f))
                s += 10f;
            return s;
        }

        private (float, float) LongestStraight(float from, float to)
        {
            (float, float) best = (0f, 0f);
            for (float s = from; s < to; s += 10f)
            {
                if (Turning(s, s + 40f))
                    continue;
                float end = Mathf.Min(StraightEnd(s), to);
                if (end - s > best.Item2 - best.Item1)
                    best = (s, end);
                s = end;
            }
            return best;
        }

        // Fits a stadium-shaped dome around the circuit: a centre line along Z and a radius that clears the barriers.
        private void FitDome()
        {
            float area = 0f, minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < frames.Length - 1; i++)
            {
                Vector3 a = frames[i].Center, b = frames[i + 1].Center;
                area += a.x * b.z - b.x * a.z;
                minX = Mathf.Min(minX, a.x); maxX = Mathf.Max(maxX, a.x);
                minZ = Mathf.Min(minZ, a.z); maxZ = Mathf.Max(maxZ, a.z);
            }
            // Anticlockwise seen from above (positive area with X east and Z north) keeps the infield on the left.
            infield = area > 0f ? -1 : 1;
            float half = Mathf.Max(0f, (maxZ - minZ) - (maxX - minX)) * .5f;
            float middleZ = (minZ + maxZ) * .5f, middleX = (minX + maxX) * .5f;
            DomeSouth = new Vector3(middleX, 0f, middleZ - half);
            DomeNorth = new Vector3(middleX, 0f, middleZ + half);
            float reach = 0f;
            foreach (Frame frame in frames)
            {
                Vector3 p = frame.Center;
                float dz = p.z - Mathf.Clamp(p.z, DomeSouth.z, DomeNorth.z);
                reach = Mathf.Max(reach, Mathf.Sqrt((p.x - middleX) * (p.x - middleX) + dz * dz));
            }
            DomeFoot = reach + Shoulder + 34.8f;
            DomeRise = DomeFoot * .52f;
        }

        // Night racing: the chosen sky, or -night on the command line for review shots.
        private static bool Night => TrialVerification.Has("-night") || (!TrialVerification.Active && TitanHub.GroundNight);

        // Light washing in from both barriers, so the lit track stands out in the dark.
        private void LightTheRoad(Transform venue)
        {
            var amber = new Material(Resources.Load<Shader>("NightGlow")) { color = new Color(.55f, .30f, .10f) };
            foreach (int side in new[] { -1, 1 })
            {
                // The glow is centred on the foot of the barrier and reaches five metres towards the middle.
                Strip(venue, "Night edge wash", side * (Shoulder - 5.5f), side * (Shoulder - .05f), .03f, .03f, amber, false,
                    facingIn: side == -1);
                Mesh mesh = venue.GetChild(venue.childCount - 1).GetComponent<MeshFilter>().sharedMesh;
                var uvs = new Vector2[mesh.vertexCount];
                for (int i = 0; i < uvs.Length; i += 2)
                {
                    uvs[i] = new Vector2(1f, 0f);
                    uvs[i + 1] = Vector2.zero;
                }
                mesh.uv = uvs;
            }
        }

        // A halo at the lamp head and a pool of white light on the road below it.
        private void LampGlow(Transform venue, GameObject tower, float station, int side)
        {
            float top = 0f;
            Vector3 head = tower.transform.position;
            foreach (Renderer part in tower.GetComponentsInChildren<Renderer>())
                if (part.enabled && part.bounds.max.y > top)
                {
                    top = part.bounds.max.y;
                    head = new Vector3(part.bounds.center.x, top - .8f, part.bounds.center.z);
                }
            haloMaterial ??= Spill(new Color(.55f, .66f, .85f), billboard: true);
            poolMaterial ??= Spill(new Color(.30f, .36f, .46f), billboard: false);
            Card(venue, "Lamp halo", head, Quaternion.identity, 11f, haloMaterial);
            Frame frame = Sample(station);
            Card(venue, "Lamp pool", frame.At(side * (RoadHalf - 4f), .05f),
                Quaternion.LookRotation(frame.Up, frame.Forward), 30f, poolMaterial);
        }

        private Material haloMaterial, poolMaterial;
        private Mesh card;

        private static Material Spill(Color color, bool billboard)
        {
            var material = new Material(Resources.Load<Shader>("NightGlow")) { color = color };
            material.SetFloat("_Billboard", billboard ? 1f : 0f);
            return material;
        }

        private void Card(Transform parent, string name, Vector3 position, Quaternion rotation, float size, Material material)
        {
            if (card == null)
            {
                card = new Mesh
                {
                    name = "Glow card",
                    vertices = new Vector3[] { new(-.5f, -.5f, 0f), new(.5f, -.5f, 0f), new(-.5f, .5f, 0f), new(.5f, .5f, 0f) },
                    uv = new Vector2[] { new(-1f, -1f), new(1f, -1f), new(-1f, 1f), new(1f, 1f) },
                    triangles = new[] { 0, 2, 1, 1, 2, 3 }
                };
                card.RecalculateNormals();
                // A halo turns to the camera, so keep it from being culled edge-on.
                card.bounds = new Bounds(Vector3.zero, Vector3.one);
            }
            var glow = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            glow.transform.SetParent(parent, false);
            glow.transform.SetPositionAndRotation(position, rotation);
            glow.transform.localScale = Vector3.one * size;
            glow.GetComponent<MeshFilter>().sharedMesh = card;
            MeshRenderer renderer = glow.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Places one modular run piece from station s to s + 3 m. Road-facing is the model's +X.
        private GameObject Run(TracksideKit kit, Transform parent, string name, float s, int side, float offset, float lift, bool banked)
        {
            Frame a = Sample(s), b = Sample(s + BarrierPitch);
            Vector3 from = a.At(side * offset) + a.Up * Lift(s, side * offset),
                to = b.At(side * offset) + b.Up * Lift(s + BarrierPitch, side * offset);
            Vector3 up = banked ? Vector3.Slerp(a.Up, b.Up, .5f) : Vector3.up;
            // The outside runs backwards so that its +X still faces the road.
            if (side == 1)
                (from, to) = (to, from);
            Vector3 forward = to - from;
            if (!banked)
                forward = Flat(forward);
            return kit.Place(parent, name, from + up * lift, Quaternion.LookRotation(forward, up));
        }

        private bool Turning(float from, float to) =>
            Vector3.Angle(Sample(from).Forward, Sample(to).Forward) > 4f;

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.normalized;
        }

        private static Vector3 Ground(Vector3 p) => new(p.x, Mathf.Max(0f, p.y), p.z);

        private static Dictionary<string, Material> KitMaterials()
        {
            Material Plain(Color color, float smooth, float metal)
            {
                Material material = Material(color);
                material.SetFloat("_Glossiness", smooth);
                material.SetFloat("_Metallic", metal);
                material.enableInstancing = true;
                return material;
            }
            Material display = Glow(new Color(.05f, .11f, .13f), 1f);
            display.color = new Color(.03f, .035f, .04f);
            return new Dictionary<string, Material>
            {
                ["MAT_RR_Track_Ivory"] = Textured("VesperConcrete", new Color(.86f, .82f, .73f), 3f),
                ["MAT_RR_Track_Charcoal"] = Plain(new Color(.16f, .17f, .19f), .35f, .45f),
                ["MAT_RR_Track_Orange"] = Plain(new Color(.93f, .40f, .10f), .4f, .05f),
                ["MAT_RR_Rubber"] = Plain(new Color(.055f, .055f, .06f), .12f, 0f),
                ["MAT_RR_Mesh"] = Plain(new Color(.24f, .25f, .27f), .5f, .7f),
                ["MAT_RR_Emissive_Amber"] = Glow(new Color(1f, .62f, .24f), 2.4f),
                ["MAT_RR_Emissive_Cyan"] = Glow(new Color(.35f, .88f, 1f), 2.2f),
                ["MAT_RR_Kerb_Burgundy"] = Plain(new Color(.55f, .125f, .17f), .3f, 0f),
                ["MAT_RR_Display_Blank"] = display,
                ["MAT_RR_Glass"] = Plain(new Color(.09f, .11f, .13f), .9f, .2f),
                ["MAT_RR_Road_Patch"] = Textured("VesperAsphalt", new Color(.072f, .074f, .08f), 5f),
                ["MAT_RR_Road_Sealant"] = Plain(new Color(.03f, .031f, .034f), .62f, 0f),
            };
        }

        // Pylons ring a stadium-shaped footprint; each arm tip springs a rib that arches up to the dome's ridge.
        private void BuildDomeShell(TracksideKit kit, Transform venue, Dictionary<string, Material> materials)
        {
            Material rib = Material(new Color(.80f, .76f, .68f));
            Material trim = materials["MAT_RR_Track_Charcoal"];
            float straight = DomeNorth.z - DomeSouth.z;
            var stations = new List<float>();
            float arc = Mathf.PI * DomeFoot;
            int bays = Mathf.RoundToInt(straight / 83f), arcs = Mathf.Max(4, Mathf.RoundToInt(arc / 92f));
            for (int i = 0; i < bays; i++) stations.Add(straight * (i + .5f) / bays);
            for (int i = 0; i <= arcs; i++) stations.Add(straight + arc * i / arcs);
            for (int i = 0; i < bays; i++) stations.Add(straight + arc + straight * (i + .5f) / bays);
            for (int i = 0; i <= arcs; i++)
                if (bays > 0 || (i > 0 && i < arcs))
                    stations.Add(2f * straight + arc + arc * i / arcs);

            var tips = new List<Vector3>();
            foreach (float t in stations)
            {
                Vector3 foot = Perimeter(t, DomeFoot, out Vector3 inward);
                GameObject pylon = kit.Place(venue, "DomePylon", foot, Quaternion.LookRotation(inward, Vector3.up));
                Transform left = pylon != null ? TracksideKit.Find(pylon, "Socket_Dome_L") : null;
                Transform right = pylon != null ? TracksideKit.Find(pylon, "Socket_Dome_R") : null;
                Vector3 side = Vector3.Cross(Vector3.up, inward);
                tips.Add(left != null ? left.position : foot + side * -8.06f + inward * 4.13f + Vector3.up * DomeSpring);
                tips.Add(right != null ? right.position : foot + side * 8.06f + inward * 4.13f + Vector3.up * DomeSpring);
            }

            const int segments = 14;
            foreach (Vector3 tip in tips)
            {
                Vector3 previous = tip;
                for (int k = 1; k <= segments; k++)
                {
                    Vector3 next = DomeSurface(tip, k * Mathf.PI * .5f / segments);
                    Beam(venue, previous, next, 1.3f, 2.1f, rib);
                    previous = next;
                }
            }
            for (int i = 0; i < tips.Count; i++)
                Beam(venue, tips[i], tips[(i + 1) % tips.Count], 1.6f, 1.6f, trim);
            Beam(venue, DomeSouth + Vector3.up * (DomeSpring + DomeRise), DomeNorth + Vector3.up * (DomeSpring + DomeRise), 2.4f, 2.4f, trim);

            // Faint glazing between the ribs.
            float perimeter = 2f * straight + 2f * arc;
            var rim = new List<Vector3>();
            for (int i = 0; i <= 240; i++)
                rim.Add(Perimeter(perimeter * i / 240, DomeFoot, out Vector3 inward) + inward * 4.13f + Vector3.up * DomeSpring);
            Glaze(venue, rim);
        }

        private void Glaze(Transform venue, List<Vector3> rim)
        {
            const int rings = 12;
            int around = rim.Count - 1;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Vector3 foot in rim)
                for (int j = 0; j <= rings; j++)
                    vertices.Add(DomeSurface(foot, j * Mathf.PI * .5f / rings));
            for (int i = 0; i < around; i++)
                for (int j = 0; j < rings; j++)
                {
                    int a = i * (rings + 1) + j, b = a + rings + 1;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var mesh = new Mesh { name = "Dome glazing", vertices = vertices.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var glazing = new GameObject("Dome glazing", typeof(MeshFilter), typeof(MeshRenderer));
            glazing.transform.SetParent(venue, false);
            glazing.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = glazing.GetComponent<MeshRenderer>();
            var glass = new Material(Resources.Load<Shader>("RingwardGlass")) { name = "Dome glazing" };
            if (Night)
                glass.SetColor("_Tint", new Color(.22f, .15f, .13f));
            renderer.sharedMaterial = glass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // A billboard face that glows like an in-world screen.
        private Material BannerScreen(Texture2D banner)
        {
            if (screens.TryGetValue(banner, out Material screen))
                return screen;
            screen = Material(new Color(.35f, .35f, .35f));
            screen.mainTexture = banner;
            screen.SetFloat("_Glossiness", .85f);
            screen.EnableKeyword("_EMISSION");
            screen.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            screen.SetTexture("_EmissionMap", banner);
            screen.SetColor("_EmissionColor", Color.white * 1.35f);
            return screens[banner] = screen;
        }

        // A printed banner hung on the wall.
        private Material BannerPrint(Texture2D banner)
        {
            if (prints.TryGetValue(banner, out Material print))
                return print;
            print = Material(Color.white);
            print.mainTexture = banner;
            print.SetFloat("_Glossiness", .2f);
            return prints[banner] = print;
        }

        // The walled dome: a solid wall that follows the circuit's outline, with posts, panels, support beams and banners,
        // and the glass dome springing from its top.
        private void BuildWalledShell(Transform venue, Dictionary<string, Material> materials, float height = 15f, bool glazed = true)
        {
            const float pitch = 12f, margin = 44f;
            DomeSpring = height;
            List<(Vector3 Point, Vector3 Outward)> outline = Outline(margin, pitch);
            hallOutline = outline;
            Material panel = Textured("VesperConcrete", new Color(.84f, .80f, .71f), 4f);
            Material charcoal = materials["MAT_RR_Track_Charcoal"];
            Material orange = materials["MAT_RR_Track_Orange"];
            Material glow = Glow(new Color(1f, .6f, .22f), 2.4f);
            Material rib = Material(new Color(.80f, .76f, .68f));
            int count = outline.Count;
            for (int i = 0; i < count; i++)
            {
                (Vector3 a, Vector3 outward) = outline[i];
                Vector3 b = outline[(i + 1) % count].Point;
                Vector3 span = b - a;
                float length = span.magnitude;
                Quaternion along = Quaternion.LookRotation(span / length, Vector3.up);
                Vector3 middle = (a + b) * .5f;
                Vector3 inward = -Flat(Vector3.Cross(Vector3.up, span));
                if (Vector3.Dot(inward, outward) > 0f) inward = -inward;

                // Panel: charcoal plinth, ivory face, orange band, lit top edge.
                Box(venue, "Wall plinth", middle + Vector3.up * 1.1f, new Vector3(.9f, 2.2f, length + .05f), along, charcoal);
                Box(venue, "Wall panel", middle + Vector3.up * (2.2f + (height - 2.2f) * .5f),
                    new Vector3(.6f, height - 2.2f, length + .05f), along, panel);
                Box(venue, "Wall band", middle + inward * .32f + Vector3.up * 2.6f, new Vector3(.05f, .45f, length), along, orange);
                Box(venue, "Wall light", middle + inward * .33f + Vector3.up * (height - .6f), new Vector3(.05f, .14f, length), along, glow);
                // Horizontal support beams on the inner face.
                foreach (float y in new[] { 6.8f, height - .2f })
                    Box(venue, "Wall beam", middle + inward * .45f + Vector3.up * y, new Vector3(.4f, .7f, length + .2f), along, charcoal);

                // Post at the panel joint, with a raking buttress on the outside.
                Box(venue, "Wall post", a + Vector3.up * (height * .5f + .4f), new Vector3(1.3f, height + .8f, 1.3f), along, charcoal);
                Box(venue, "Wall post cap", a + Vector3.up * (height + .9f), new Vector3(1.6f, .3f, 1.6f), along, orange);
                if (i % 2 == 0)
                {
                    Vector3 top = a + Vector3.up * (height - 1.5f) + outward * .7f, foot = a + outward * 6.5f;
                    Beam(venue, foot, top, .7f, .9f, charcoal);
                }

                // Banners on every third panel, facing the track.
                if (banners.Length > 0 && i % 3 == 1 && length > 9f)
                {
                    Texture2D banner = banners[bannerIndex++ % banners.Length];
                    float wide = Mathf.Min(length - 2f, 9.5f);
                    GameObject print = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    print.name = "Wall banner";
                    print.transform.SetParent(venue, false);
                    print.transform.SetPositionAndRotation(middle + inward * .33f + Vector3.up * 4.9f, Quaternion.LookRotation(-inward, Vector3.up));
                    print.transform.localScale = new Vector3(wide, wide * banner.height / banner.width, 1f);
                    print.GetComponent<Renderer>().sharedMaterial = BannerPrint(banner);
                    Object.Destroy(print.GetComponent<Collider>());
                }

                // Every fourth post carries a rib up to the ridge.
                if (glazed && i % 4 == 0)
                {
                    Vector3 spring = a + Vector3.up * height, previous = spring;
                    for (int k = 1; k <= 14; k++)
                    {
                        Vector3 next = DomeSurface(spring, k * Mathf.PI * .5f / 14);
                        Beam(venue, previous, next, 1.1f, 1.8f, rib);
                        previous = next;
                    }
                }
            }
            if (!glazed)
                return;
            Beam(venue, DomeSouth + Vector3.up * (DomeSpring + DomeRise), DomeNorth + Vector3.up * (DomeSpring + DomeRise), 2.4f, 2.4f, charcoal);
            var rim = new List<Vector3>();
            for (int i = 0; i <= count; i++)
                rim.Add(outline[i % count].Point + Vector3.up * height);
            Glaze(venue, rim);
        }

        // The circuit's convex outline pushed out by a margin, with rounded corners, sampled every pitch metres.
        private List<(Vector3, Vector3)> Outline(float margin, float pitch)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < frames.Length; i += 4)
                points.Add(new Vector2(frames[i].Center.x, frames[i].Center.z));
            points.Sort((p, q) => p.x != q.x ? p.x.CompareTo(q.x) : p.y.CompareTo(q.y));
            float Cross(Vector2 o, Vector2 p, Vector2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);
            var hull = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int floor = hull.Count;
                for (int k = 0; k < points.Count; k++)
                {
                    Vector2 p = points[pass == 0 ? k : points.Count - 1 - k];
                    while (hull.Count >= floor + 2 && Cross(hull[^2], hull[^1], p) <= 0f)
                        hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
            }
            // The hull runs anticlockwise (X east, Z north); its outward normal is to the right of each edge.
            var dense = new List<(Vector2, Vector2)>();
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 p = hull[i], q = hull[(i + 1) % hull.Count], r = hull[(i + 2) % hull.Count];
                Vector2 edge = (q - p).normalized, next = (r - q).normalized;
                Vector2 normal = new(edge.y, -edge.x), nextNormal = new(next.y, -next.x);
                float length = Vector2.Distance(p, q);
                for (float d = 0f; d < length; d += 1f)
                    dense.Add((p + edge * d + normal * margin, normal));
                float from = Mathf.Atan2(normal.y, normal.x), to = Mathf.Atan2(nextNormal.y, nextNormal.x);
                float turn = Mathf.DeltaAngle(from * Mathf.Rad2Deg, to * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                int steps = Mathf.CeilToInt(Mathf.Abs(turn) * margin);
                for (int k = 0; k < steps; k++)
                {
                    float angle = from + turn * k / steps;
                    var n = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    dense.Add((q + n * margin, n));
                }
            }
            float total = 0f;
            for (int i = 0; i < dense.Count; i++)
                total += Vector2.Distance(dense[i].Item1, dense[(i + 1) % dense.Count].Item1);
            int panels = Mathf.Max(8, Mathf.RoundToInt(total / pitch));
            float step = total / panels, walked = 0f, target = 0f;
            var outline = new List<(Vector3, Vector3)>();
            for (int i = 0; i < dense.Count && outline.Count < panels; i++)
            {
                (Vector2 p, Vector2 n) = dense[i];
                Vector2 q = dense[(i + 1) % dense.Count].Item1;
                float segment = Vector2.Distance(p, q);
                while (target <= walked + segment && outline.Count < panels)
                {
                    Vector2 at = Vector2.Lerp(p, q, segment > 0f ? (target - walked) / segment : 0f);
                    outline.Add((new Vector3(at.x, 0f, at.y), new Vector3(n.x, 0f, n.y)));
                    target += step;
                }
                walked += segment;
            }
            return outline;
        }

        // A point on the dome: the rib from a footing point, at angle theta (0 at the springing, pi/2 at the ridge).
        private Vector3 DomeSurface(Vector3 spring, float theta)
        {
            Vector3 ridge = new(DomeSouth.x, 0f, Mathf.Clamp(spring.z, DomeSouth.z, DomeNorth.z));
            Vector3 out_ = new(spring.x - ridge.x, 0f, spring.z - ridge.z);
            return ridge + out_ * Mathf.Cos(theta) + Vector3.up * (DomeSpring + DomeRise * Mathf.Sin(theta));
        }

        // A point on a stadium outline around the oval's centre line, measured anticlockwise from the south-east.
        private Vector3 Perimeter(float t, float radius, out Vector3 inward)
        {
            float straight = DomeNorth.z - DomeSouth.z, arc = Mathf.PI * radius;
            t = Mathf.Repeat(t, 2f * straight + 2f * arc);
            if (t < straight)
            {
                inward = Vector3.left;
                return DomeSouth + new Vector3(radius, 0f, t);
            }
            t -= straight;
            if (t < arc)
            {
                float a = t / radius;
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                inward = -out_;
                return DomeNorth + out_ * radius;
            }
            t -= arc;
            if (t < straight)
            {
                inward = Vector3.right;
                return DomeNorth + new Vector3(-radius, 0f, -t);
            }
            t -= straight;
            float b = Mathf.PI + t / radius;
            var outward = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
            inward = -outward;
            return DomeSouth + outward * radius;
        }

        private static void Beam(Transform parent, Vector3 a, Vector3 b, float width, float depth, Material material)
        {
            Vector3 span = b - a;
            if (span.sqrMagnitude < .01f)
                return;
            GameObject beam = Box(parent, "Dome rib", (a + b) * .5f, new Vector3(width, depth, span.magnitude + .3f),
                Quaternion.LookRotation(span, Mathf.Abs(span.normalized.y) > .95f ? Vector3.forward : Vector3.up), material);
            beam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // Titan settlement silhouettes beyond the dome.
        private void BuildSkyline(Transform venue)
        {
            var random = new System.Random(2222);
            Material shell = Textured("VesperConcrete", new Color(.52f, .44f, .38f), 9f);
            Material dark = Material(new Color(.30f, .25f, .23f));
            Vector3 centre = (DomeSouth + DomeNorth) * .5f;
            for (int i = 0; i < 70; i++)
            {
                float bearing = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = DomeFoot + 340f + (float)random.NextDouble() * 900f;
                Vector3 p = centre + new Vector3(Mathf.Cos(bearing) * distance, 0f, Mathf.Sin(bearing) * (distance + DomeNorth.z - centre.z));
                if (i % 3 == 0)
                {
                    float r = random.Next(25, 85);
                    GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    dome.name = "Settlement dome";
                    dome.transform.SetParent(venue, false);
                    dome.transform.SetLocalPositionAndRotation(p - Vector3.up * r * .25f, Quaternion.identity);
                    dome.transform.localScale = new Vector3(r * 2f, r * 1.3f, r * 2f);
                    dome.GetComponent<Renderer>().sharedMaterial = shell;
                    Object.Destroy(dome.GetComponent<Collider>());
                }
                else
                {
                    float h = random.Next(18, i % 7 == 0 ? 190 : 80);
                    Box(venue, "Settlement tower", p + Vector3.up * (h * .5f - 1f),
                        new Vector3(random.Next(12, 40), h, random.Next(12, 40)), Quaternion.Euler(0f, random.Next(0, 90), 0f),
                        i % 2 == 0 ? shell : dark);
                }
            }
        }

        private Camera LightDome(Transform root)
        {
            var sun = new GameObject("Dome sun", typeof(Light));
            sun.transform.SetParent(root, false);
            sun.transform.rotation = Quaternion.LookRotation(-SunDirection);
            Light light = sun.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, .74f, .52f);
            light.intensity = 1.08f;
            light.shadows = LightShadows.Soft;

            var sky = new Material(Resources.Load<Shader>("RingwardSky")) { name = "Ringward sky" };
            sky.SetVector("_SunDir", SunDirection);
            // Saturn sits low over the first turn, its rings opened about 20 degrees toward the viewer.
            Vector3 saturn = new Vector3(-.30f, .25f, 1f).normalized;
            Vector3 tilt = new Vector3(-.42f, 1f, 0f).normalized;
            tilt = (tilt - saturn * Vector3.Dot(tilt, saturn)).normalized;
            sky.SetVector("_SaturnDir", saturn);
            sky.SetVector("_RingNormal", tilt * Mathf.Cos(.24f) - saturn * Mathf.Sin(.24f));
            sky.SetFloat("_SaturnSize", .36f);
            RenderSettings.skybox = sky;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.66f, .47f, .37f);
            RenderSettings.ambientEquatorColor = new Color(.58f, .40f, .29f);
            RenderSettings.ambientGroundColor = new Color(.27f, .20f, .17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .00105f;
            RenderSettings.fogColor = new Color(.80f, .53f, .35f);

            sky.SetFloat("_Night", Night ? 1f : 0f);
            if (Night)
            {
                // Low light from Saturn's side; the track's own lamps and lines do the rest.
                light.color = new Color(1f, .76f, .55f);
                light.intensity = .34f;
                RenderSettings.ambientSkyColor = new Color(.18f, .18f, .27f);
                RenderSettings.ambientEquatorColor = new Color(.17f, .12f, .10f);
                RenderSettings.ambientGroundColor = new Color(.08f, .06f, .05f);
                RenderSettings.fogDensity = .0009f;
                RenderSettings.fogColor = new Color(.20f, .11f, .055f);
            }

            var chase = new GameObject("Ground chase camera", typeof(Camera));
            chase.transform.SetParent(root, false);
            Camera camera = chase.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .18f;
            camera.farClipPlane = 3200f;
            return camera;
        }
    }

    // Review captures of the venue from fixed viewpoints: -dome-shots writes bitmaps to the verification folder.
    internal sealed class RingwardDomeShots : MonoBehaviour
    {
        internal GroundCourse Course;
        private int frame;

        private void LateUpdate()
        {
            if (++frame != 4)
                return;
            var views = new (string Name, float Station, float Offset, float Height, float Look, float Pitch)[]
            {
                ("grid", 0f, 3f, 2.2f, 0f, 4f),
                // The player's car on pole, from behind and from ahead.
                ("car", GroundTimeTrial.GridStation - 7f, GroundTimeTrial.GridLane, 2.4f, 0f, 12f),
                ("car-front", GroundTimeTrial.GridStation + 6.5f, GroundTimeTrial.GridLane + 2.5f, 1.4f, 160f, 6f),
                ("gantry", -60f, -6f, 6f, 0f, 2f),
                ("stands", 260f, 11f * Course.Infield, 3f, -32f * Course.Infield, 4f),
                ("turn", Course.Length * .31f, 5f, 1.8f, -20f, 2f),
                ("back", Course.Length * .6f, -10f, 8f, 35f, -6f),
                Course.Layout.Enclosed
                    ? ("high", 250f, 9f * Course.Infield, Course.Layout.Hall ? 20f : 7.5f, -12f * Course.Infield, -12f)
                    : ("high", 250f, 150f * Course.Infield, 55f, -75f * Course.Infield, -22f),
                ("far", Course.Length * .8f, 0f, 3.5f, 0f, 3f),
            };
            // Each split arch from the approach, and the first large billboards from the road.
            var extra = new System.Collections.Generic.List<(string, float, float, float, float, float)>(views);
            for (int i = 1; i < Course.GateStations.Length; i++)
                extra.Add(($"split-{i}", Course.GateStations[i] - 45f, -2f, 2f, 0f, 3f));
            for (int i = 0; i < Course.BillboardStations.Count && i < 3; i++)
                extra.Add(($"billboard-{i + 1}", Course.BillboardStations[i] - 45f, 0f, 2f, 0f, 1f));
            if (Course.Surface != null)
            {
                // The road from above where it is worked hardest: the heaviest braking zone, and the turn-in after it.
                float hardest = 0f, best = -1f;
                for (float s = 0f; s < Course.Length; s += 5f)
                    if (Course.Surface.BrakeAt(s) > best) { best = Course.Surface.BrakeAt(s); hardest = s; }
                extra.Add(("surface-brake", hardest, 0f, 7f, 0f, -50f));
                extra.Add(("surface-corner", hardest + 70f, 0f, 9f, 0f, -45f));
                extra.Add(("surface-low", hardest - 30f, 3f, 1.1f, 0f, -4f));
            }
            views = extra.ToArray();
            var target = new RenderTexture(1600, 900, 24);
            var host = new GameObject("Review camera", typeof(Camera));
            Camera camera = host.GetComponent<Camera>();
            camera.CopyFrom(Course.Camera);
            camera.targetTexture = target;
            camera.fieldOfView = 62f;
            var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            foreach (var view in views)
            {
                GroundCourse.Frame at = Course.Sample(view.Station);
                Vector3 forward = Quaternion.AngleAxis(view.Look, Vector3.up) * at.Forward;
                host.transform.SetPositionAndRotation(at.At(view.Offset, view.Height),
                    Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(-view.Pitch, 0f, 0f));
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                pixels.Apply();
                string path = System.IO.Path.Combine(TrialVerification.Folder, $"{Course.Title.ToLowerInvariant().Replace(' ', '-')}-{view.Name}.bmp");
                System.IO.File.WriteAllBytes(path, Bitmap(pixels));
                Debug.Log("Dome review shot " + path);
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            Destroy(host);
            target.Release();
        }

        // A 24-bit BMP; the project leaves out Unity's image encoders.
        internal static byte[] Bitmap(Texture2D texture)
        {
            Color32[] colors = texture.GetPixels32();
            int width = texture.width, height = texture.height, row = (width * 3 + 3) & ~3;
            var bytes = new byte[54 + row * height];
            void Int(int at, int value) { for (int i = 0; i < 4; i++) bytes[at + i] = (byte)(value >> (8 * i)); }
            bytes[0] = (byte)'B'; bytes[1] = (byte)'M';
            Int(2, bytes.Length); Int(10, 54); Int(14, 40); Int(18, width); Int(22, height);
            bytes[26] = 1; bytes[28] = 24; Int(34, row * height);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    Color32 c = colors[y * width + x];
                    int at = 54 + y * row + x * 3;
                    bytes[at] = c.b; bytes[at + 1] = c.g; bytes[at + 2] = c.r;
                }
            return bytes;
        }
    }
}
