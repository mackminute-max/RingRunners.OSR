using UnityEngine;
using UnityEngine.Rendering;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class BlackshoreScenery
    {
        private const float RailY = 20.2f;
        private static readonly Color TargetSignal = new(.40f, .93f, 1f);
        private static readonly Color UnlitSignal = new(.050f, .063f, .076f);
        private static readonly int[] DigitSegments = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
        internal GateObstacles Obstacles { get; } = new();

        private readonly Transform root;
        private readonly System.Random random = new(233307);
        private readonly Material rock;
        private readonly Material shade;
        private readonly Material orange = Surface("Portal safety orange", new Color(.89f, .37f, .052f), .20f);
        private readonly Material bone = Surface("Sandstone enamel", new Color(.88f, .74f, .52f), .18f);
        private readonly Material iron = Surface("Dark manganese steel", new Color(.16f, .13f, .14f), .19f);
        private readonly Material[] signals;
        private readonly Material unlitLens = ShaderMaterial("TitanSignal", "Inactive secondary lamp");
        private readonly Transform[] halos;
        private readonly RaceGate[] gates;
        private readonly float farZ;
        private readonly TitanRoute route;
        private TitanTerrain Terrain => route.Terrain;
        private readonly Material halo = ShaderMaterial("TitanGateGlow", "Target gate blue light spill");
        private readonly Mesh haloMesh = CreateHaloMesh();
        private int targetGate = -1;

        internal BlackshoreScenery(Transform root, TitanRoute route, RaceGate[] gates)
        {
            this.root = root;
            this.route = route;
            this.gates = gates;
            foreach (RaceGate gate in gates)
                farZ = Mathf.Max(farZ, gate.Center.z);
            signals = new Material[gates.Length];
            unlitLens.color = UnlitSignal;
            halos = new Transform[gates.Length];
            rock = LandscapeMaterial("Stratified terrain");
            shade = new Material(rock) { name = "Dark shoreline outcrops", color = new Color(.73f, .69f, .69f) };
            if (Terrain.IsShore)
                CreateShoreTerrain();
            else
                CreateChampionshipTerrain();
            if (Terrain.HasLake)
                CreateLiquidSurface();
            if (Terrain.Biome == TitanBiome.Shore)
                CreateMesas();
            else if (Terrain.IsDuneSea)
                ScatterDuneTalus();
            else
                CreateLandmarks();
            CreateGates();
        }

        internal void SetTargetGate(int index)
        {
            int next = index >= 0 && index < signals.Length ? index : -1;
            if (next == targetGate)
                return;

            if (targetGate >= 0)
                SetGateSignal(targetGate, false);
            targetGate = next;
            if (targetGate >= 0)
                SetGateSignal(targetGate, true);
        }

        private void SetGateSignal(int index, bool lit)
        {
            signals[index].color = lit ? TargetSignal : UnlitSignal;
            halos[index].gameObject.SetActive(lit);
        }

        internal bool TargetLightsMatch(int index)
        {
            for (int i = 0; i < signals.Length; i++)
            {
                bool lit = i == index;
                if (halos[i].gameObject.activeSelf != lit || signals[i].color != (lit ? TargetSignal : UnlitSignal))
                    return false;
            }
            return true;
        }

        private Material LandscapeMaterial(string name)
        {
            Material material = ShaderMaterial("TitanLandscape", name);
            if (Terrain.Biome != TitanBiome.Shore)
            {
                material.SetFloat("_BiomePalette", 1f);
                material.SetColor("_Sand", Terrain.Sand);
                material.SetColor("_Stone", Terrain.Rock);
                material.SetColor("_Liquid", Terrain.Liquid);
                material.SetColor("_Airlight", Terrain.Haze);
                material.SetFloat("_Extinction", Terrain.Fog);
                material.SetVector("_TerrainSun", Terrain.Sun);
            }
            return material;
        }

        private void CreateChampionshipTerrain()
        {
            Transform landscape = Group("Amber Dunes landscape", root);
            Material sediment = LandscapeMaterial("Terrain sediment and exposed bedrock");
            sediment.SetFloat("_TerrainProfile", (int)Terrain.Biome);
            new TitanTerrainMesh(Terrain, farZ).CreateTiles(landscape, sediment);
        }

        private void ScatterDuneTalus()
        {
            Transform formations = Group("Wind-exposed ice fragments", root);
            foreach (var outcrop in TitanTerrain.DuneOutcrops)
            {
                if (Mathf.Abs(outcrop.Center.x) > 850f)
                    continue;
                for (int i = 0; i < 31; i++)
                {
                    float angle = Between(0f, Mathf.PI * 2f);
                    float distance = Between(.56f, 1.19f);
                    float x = outcrop.Center.x + Mathf.Cos(angle) * outcrop.Extent.x * distance;
                    float z = outcrop.Center.y + Mathf.Sin(angle) * outcrop.Extent.y * distance;
                    float size = i % 7 == 0 ? Between(6f, 10f) : Between(1.1f, 4.8f);
                    if (NearCourse(x, z, BlackshoreCourse.GateWidth * .5f + size + 15f))
                        continue;
                    CreateMesa(formations, new Vector3(x, Terrain.Ground(x, z) - size * .34f, z),
                        new Vector2(size, size * Between(.7f, 1.65f)), size * Between(.47f, .80f),
                        i % 3 == 0 ? shade : rock, 7);
                }
            }
        }

        private void CreateShoreTerrain()
        {
            const int columns = 122;
            const float crossStep = 8f;
            const float routeStep = 6f;
            int leadRows = 37;
            float finishZ = farZ;
            int rows = leadRows + Mathf.CeilToInt((finishZ + 650f) / routeStep);
            var vertices = new Vector3[columns * rows];
            var indices = new int[(columns - 1) * (rows - 1) * 6];
            int face = 0;
            for (int z = 0; z < rows; z++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int index = z * columns + x;
                    float worldX = (x - 54) * crossStep;
                    float worldZ = (z - leadRows) * routeStep;
                    float elevation = Terrain.Ground(worldX, worldZ);
                    vertices[index] = new Vector3(worldX, elevation <= .11f ? -.30f : elevation, worldZ);
                    if (z == rows - 1 || x == columns - 1)
                        continue;

                    bool slash = (x + z) % 2 == 0;
                    if (slash)
                    {
                        indices[face++] = index;
                        indices[face++] = index + columns;
                        indices[face++] = index + 1;
                        indices[face++] = index + 1;
                        indices[face++] = index + columns;
                        indices[face++] = index + columns + 1;
                    }
                    else
                    {
                        indices[face++] = index;
                        indices[face++] = index + columns;
                        indices[face++] = index + columns + 1;
                        indices[face++] = index;
                        indices[face++] = index + columns + 1;
                        indices[face++] = index + 1;
                    }
                }
            }

            var mesh = new Mesh
            {
                name = route.Name + " terrain",
                indexFormat = IndexFormat.UInt32,
                vertices = vertices,
                triangles = indices
            };
            mesh.RecalculateNormals();
            Model(route.Name + " landscape", root, mesh, rock);
        }

        private void CreateLiquidSurface()
        {
            float finishZ = farZ;
            Material water = LandscapeMaterial(Terrain.IsCanyon ? "Flooded canyon channel" : "Hydrocarbon lake");
            water.SetFloat("_Water", 1f);
            water.SetFloat("_TerrainProfile", (int)Terrain.Biome);
            // The terrain itself masks the plane and defines shorelines, islands and the riverbanks.
            Block("Hydrocarbon surface", root, new Vector3(0f, Terrain.LakeLevel - .54f, finishZ * .5f),
                new Vector3(4800f, 1f, finishZ + 4700f), water);
        }

        private void CreateMesas()
        {
            Transform horizon = Group("Layered mesa silhouettes", root);
            float finishZ = BlackshoreCourse.Centers[^1].z;
            for (int i = 0; i * 207f < finishZ + 420f; i++)
            {
                float z = 85f + 207f * i + Between(-88f, 88f);
                float x = Between(386f, 492f);
                float height = Between(43f, 131f);
                CreateMesa(horizon, new Vector3(x, 2f, z), new Vector2(Between(66f, 122f), Between(80f, 167f)),
                    height, i % 3 == 0 ? shade : rock, 12);
                float backdropX = Between(518f, 826f);
                CreateMesa(horizon, new Vector3(backdropX, 0f, z + Between(-95f, 85f)),
                    new Vector2(Between(135f, 260f), Between(113f, 230f)), height + Between(50f, 135f), rock, 13);
            }

            for (int i = 0; i * 359f < finishZ + 230f; i++)
            {
                float z = 175f + i * 359f;
                CreateMesa(horizon, new Vector3(Between(-580f, -418f), -1f, z),
                    new Vector2(Between(57f, 151f), Between(100f, 210f)), Between(27f, 81f), shade, 11);
            }

            Transform outcrops = Group("Shoreline rock fragments", root);
            for (int i = 0; i < Mathf.CeilToInt(finishZ * .067f); i++)
            {
                float z = Between(-95f, finishZ + 180f);
                float x = BlackshoreCourse.ShoreX(z) + Between(6f, 130f);
                float radius = Between(1.1f, 7.3f);
                if (NearCourse(x, z, 31f + radius))
                    continue;
                float y = BlackshoreCourse.Surface(x, z);
                CreateMesa(outcrops, new Vector3(x, y - .8f, z), new Vector2(radius, radius * Between(.60f, 1.15f)),
                    radius * Between(.27f, .88f), i % 3 == 0 ? shade : rock, 8);
            }
        }

        private bool NearCourse(float x, float z, float radius)
        {
            Vector2 location = new(x, z);
            int legs = route.Laps > 1 ? gates.Length : gates.Length - 1;
            for (int i = 0; i < legs; i++)
            {
                RaceGate from = gates[i];
                RaceGate to = gates[(i + 1) % gates.Length];
                Vector2 a = new(from.Center.x, from.Center.z);
                Vector2 b = new(to.Center.x, to.Center.z);
                Vector2 segment = b - a;
                Vector2 near = a + segment * Mathf.Clamp01(Vector2.Dot(location - a, segment) / segment.sqrMagnitude);
                if ((location - near).sqrMagnitude < radius * radius)
                    return true;
            }
            return false;
        }

        private void CreateLandmarks()
        {
            Transform formations = Group(route.Name + " formations", root);
            float finish = farZ;
            int count = Mathf.CeilToInt(finish / (Terrain.IsCanyon ? 58f : 38f));
            for (int i = 0; i < count; i++)
            {
                float z = Between(-65f, finish + 150f);
                float axis = Terrain.SampleSpine(z).x;
                float side = i % 2 == 0 ? -1f : 1f;
                float x = axis + side * Between(55f, 560f);
                float height = Terrain.SampleGround(x, z, out float exposure, out _);
                if (exposure < .30f || (Terrain.HasLake && height <= Terrain.LakeLevel - .5f))
                    continue;

                for (int stone = 0; stone < 5; stone++)
                {
                    float px = x + Between(-16f, 16f);
                    float pz = z + Between(-25f, 25f);
                    float size = stone == 0 ? Between(3.5f, 9f) : Between(.9f, 4f);
                    if (NearCourse(px, pz, 37f + size))
                        continue;

                    float ground = Terrain.Ground(px, pz);
                    if (Terrain.HasLake && ground < Terrain.LakeLevel)
                        continue;
                    CreateMesa(formations, new Vector3(px, ground - size * .32f, pz),
                        new Vector2(size, size * Between(.65f, 1.55f)), size * Between(.40f, .82f),
                        stone % 3 == 0 ? shade : rock, 8);
                }
            }
        }

        private void CreateMesa(Transform parent, Vector3 position, Vector2 size, float height, Material material, int sides)
        {
            var mesh = new TitanMesh();
            var baseRing = new Vector3[sides];
            var shoulder = new Vector3[sides];
            var crown = new Vector3[sides];
            var lip = new Vector3[sides];
            float phase = Between(0f, Mathf.PI);
            Vector3 lean = new(Between(-.17f, .17f) * size.x, 0f, Between(-.18f, .18f) * size.y);
            Vector3 peak = lean + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float angle = phase + i * Mathf.PI * 2f / sides;
                Vector3 radial = new(Mathf.Cos(angle) * size.x, 0f, Mathf.Sin(angle) * size.y);
                baseRing[i] = radial * Between(.84f, 1.08f);
                shoulder[i] = radial * Between(.70f, .92f) + Vector3.up * height * Between(.10f, .31f);
                float crownWidth = Between(.50f, .70f);
                float crownHeight = height * Between(.89f, 1.02f);
                crown[i] = radial * crownWidth + lean + Vector3.up * crownHeight;
                lip[i] = radial * (crownWidth * .72f) + lean + Vector3.up * (crownHeight + height * .055f);
            }

            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Vector3 outward = baseRing[i] + baseRing[j];
                mesh.Face(baseRing[i], baseRing[j], shoulder[j], shoulder[i], outward);
                mesh.Triangle(shoulder[i], shoulder[j], crown[i], outward);
                mesh.Triangle(crown[i], shoulder[j], crown[j], outward);
                mesh.Face(crown[i], crown[j], lip[j], lip[i], outward + Vector3.up);
                mesh.Triangle(lip[i], lip[j], peak + Vector3.up * height * .045f, Vector3.up);
            }

            Transform mesa = Model("Basalt face", parent, mesh.Build("Soft basalt terraces", smooth: true), material).transform;
            mesa.localPosition = position;
        }

        private void CreateGates()
        {
            Transform gantries = Group("Blackshore timing gantries", root);
            for (int i = 0; i < signals.Length; i++)
            {
                RaceGate timing = gates[i];
                Transform gate = Group($"Timing portal {i + 1:00}", gantries);
                gate.SetPositionAndRotation(timing.Center, timing.Orientation);
                Obstacles.BeginFrame(timing.Center);
                gate.localScale = new Vector3(timing.Width / BlackshoreCourse.GateWidth, 1f, 1f);

                Material signal = ShaderMaterial("TitanSignal", $"Timing portal lamp {i + 1:00}");
                signals[i] = signal;
                Transform glow = Group("Target gate halos", gate);
                halos[i] = glow;
                SetGateSignal(i, false);
                BlackshoreCliffMount mount = default;
                bool stockRoute = gates == BlackshoreCourse.Gates;
                bool cliffMounted = stockRoute ? BlackshoreCourse.TryGetCliffMount(i, out mount) :
                    Terrain.IsCanyon && TryCanyonMount(gate, i, out mount);
                bool raised = cliffMounted || (stockRoute ? BlackshoreCourse.IsPostRaised(i) :
                    timing.Center.y - Terrain.Surface(timing.Center.x, timing.Center.z) >= 29f);
                CreatePortalShell(gate, raised);
                AddTimingRail(gate, glow, 1, signal);
                if (route.Laps > 1)
                {
                    Block("Rear timing lamp", gate, new Vector3(0f, RailY, 2.71f), new Vector3(24f, .73f, .20f), signal);
                    if (i == 0)
                        AddLapLineMarkings(gate, bone, iron, RailY, 2.84f);
                }
                if (raised)
                {
                    AddTimingRail(gate, null, -1, unlitLens);
                    int firstSupport = gate.childCount;
                    if (cliffMounted)
                        CreateCliffSupport(gate, mount);
                    else
                        CreateRaisedPost(gate);
                    for (int child = firstSupport; child < gate.childCount; child++)
                        Obstacles.AddBox(gate.GetChild(child));
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 elbow = new(33.7f * side, 14.2f, 0f);
                    Vector3 lower = new(37f * side, -14f, 0f);
                    if (!raised)
                    {
                        int firstFooting = gate.childCount;
                        CreateFooting(gate, lower);
                        for (int child = firstFooting; child < gate.childCount; child++)
                            Obstacles.AddBox(gate.GetChild(child));
                    }

                    Vector3 bandA = raised ? new Vector3(37.2f * side, 2.1f, -2.50f) :
                        Vector3.Lerp(elbow, lower, .44f) + Vector3.back * 2.50f;
                    Vector3 bandB = raised ? new Vector3(37.2f * side, -2.3f, -2.50f) :
                        Vector3.Lerp(elbow, lower, .60f) + Vector3.back * 2.50f;
                    Beam("Ivory safety band", gate, bandA, bandB, 4.02f, .26f, bone);
                    Beam("Upright lamp lens", gate, bandA + Vector3.back * .18f, bandB + Vector3.back * .18f, 1.03f, .17f, unlitLens);
                    Vector3 housing = raised ? new Vector3(37.2f * side, 6.4f, 0f) : Vector3.Lerp(elbow, lower, .25f);
                    Block("Timing access box", gate, housing + Vector3.back * 2.50f, new Vector3(2.25f, 2.3f, .52f), iron);
                    Block("Timing access plate", gate, housing + Vector3.back * 2.81f + Vector3.up * .26f,
                        new Vector3(1.48f, .30f, .18f), bone);

                    float cueX = timing.InnerHalfWidth / gate.localScale.x;
                    Vector3 corner = new(side * cueX, timing.InnerHalfHeight, -.08f);
                    Beam("Aperture cue", gate, corner, corner + Vector3.down * 3.2f, .16f, .13f, bone);
                    Beam("Aperture cue", gate, corner, corner + Vector3.left * side * 6f, .16f, .13f, bone);
                    Vector3 lowCorner = new(side * cueX, -timing.InnerHalfHeight, -.08f);
                    Beam("Aperture floor cue", gate, lowCorner, lowCorner + Vector3.up * 2.3f, .14f, .13f, bone);
                    Beam("Aperture floor cue", gate, lowCorner, lowCorner + Vector3.left * side * 4f, .14f, .13f, bone);
                }

                if (i != 0 || route.Laps == 1)
                {
                    int number = route.Laps > 1 ? i : i + 1;
                    AddDigit(gate, number / 10, new Vector3(-20f, RailY - .04f, -2.70f));
                    AddDigit(gate, number % 10, new Vector3(-17.85f, RailY - .04f, -2.70f));
                }
            }
        }

        private void AddTimingRail(Transform gate, Transform glow, int sign, Material signal)
        {
            float y = RailY * sign;
            Block("Inset timing face", gate, new Vector3(0f, y, -2.57f), new Vector3(31f, 2.38f, .20f), iron);
            Block("Timing lamp lens", gate, new Vector3(0f, y, -2.71f), new Vector3(24f, .73f, .20f), signal);
            Block("Ivory rail edge", gate, new Vector3(0f, (RailY + 2.28f) * sign, 0f), new Vector3(24f, .35f, 4.6f), bone);

            if (glow == null)
                return;

            MeshRenderer light = Model("Blue timing bar halo", glow, haloMesh, halo);
            light.transform.localPosition = new Vector3(0f, y, -2.87f);
            light.shadowCastingMode = ShadowCastingMode.Off;
            light.receiveShadows = false;
        }

        private static Mesh CreateHaloMesh()
        {
            var mesh = new TitanMesh();
            mesh.Face(new Vector3(-17.5f, -2.75f), new Vector3(17.5f, -2.75f), new Vector3(17.5f, 2.75f),
                new Vector3(-17.5f, 2.75f), Vector3.back);
            return mesh.Build("Timing bar halo");
        }

        private void CreateRaisedPost(Transform gate)
        {
            float baseY = Terrain.Surface(gate.position.x, gate.position.z) - gate.position.y - .15f;
            float topY = -RailY - 2.14f;
            Block("Raised gate post foundation", gate, new Vector3(0f, baseY + 1.15f, 0f),
                new Vector3(10.4f, 2.6f, 8.9f), iron);
            Block("Raised gate post foot collar", gate, new Vector3(0f, baseY + 2.55f, 0f),
                new Vector3(7.2f, .61f, 6.9f), bone);
            if (baseY + 2.6f < topY)
                Beam("Single pedestal post", gate, new Vector3(0f, baseY + 2.6f, 0f),
                    new Vector3(0f, topY, 0f), 4.1f, 4.8f, iron);
            Block("Pedestal rail saddle", gate, new Vector3(0f, topY - .72f, 0f),
                new Vector3(8.0f, 1.52f, 5.85f), orange);
        }

        private void CreateFooting(Transform gate, Vector3 lower)
        {
            Vector3 footing = gate.TransformPoint(lower);
            float ground = Terrain.Surface(footing.x, footing.z) - .17f;
            float footY = Mathf.Min(-15.4f, ground - gate.position.y);
            Block("Anchored basalt footing", gate, new Vector3(lower.x, footY + 1.51f, 0f), new Vector3(7.4f, 3.35f, 6.3f), iron);
            Block("Footing enamel band", gate, new Vector3(lower.x, footY + 3.18f, 0f), new Vector3(6.3f, .46f, 5.4f), bone);
            Block("Foundation inspection inset", gate, new Vector3(lower.x, footY + 1.63f, -3.18f),
                new Vector3(3.7f, 1.20f, .15f), orange);
            if (footY + 3.1f < lower.y)
                Beam("Foundation column", gate, new Vector3(lower.x, footY + 3.1f, 0), lower, 2.7f, 3.6f, iron);
        }

        private bool TryCanyonMount(Transform gate, int index, out BlackshoreCliffMount mount)
        {
            mount = default;
            if (index < 3 || (index & 1) == 0)
                return false;
            int side = (index & 2) == 0 ? -1 : 1;
            for (float distance = 49f; distance <= 135f; distance += 5f)
            {
                Vector3 point = gate.TransformPoint(new Vector3(distance * side, 9f, 0f));
                if (Terrain.Surface(point.x, point.z) >= point.y)
                {
                    mount = new BlackshoreCliffMount(index, side, distance, 0f);
                    return true;
                }
            }
            return false;
        }

        private void CreateCliffSupport(Transform gate, BlackshoreCliffMount mount)
        {
            Vector3 upperJoint = new(mount.Side * 38.1f, 7.8f, 0f);
            Vector3 lowerJoint = new(mount.Side * 35.7f, -13.8f, 0f);
            Block("Lower gantry coupling", gate, lowerJoint, new Vector3(5.1f, 4.2f, 5.65f), iron);
            Vector3 upperSocket = FindCliffSocket(gate, mount, upperJoint.y);
            Vector3 lowerSocket = FindCliffSocket(gate, mount, -27.5f);
            Beam("Cliff cantilever upper girder", gate, upperJoint, upperSocket, 3.4f, 7.5f, iron);
            Beam("Cliff cantilever lower girder", gate, lowerJoint, lowerSocket, 4.0f, 8.5f, iron);

            Vector3 webTop = Vector3.Lerp(upperJoint, upperSocket, .53f);
            Vector3 webBottom = Vector3.Lerp(lowerJoint, lowerSocket, .48f);
            Beam("Cliff cantilever front diagonal", gate, lowerJoint + Vector3.back * 2.9f, webTop + Vector3.back * 2.9f,
                2.1f, 2.25f, orange);
            Beam("Cliff cantilever outer diagonal", gate, webTop + Vector3.back * 2.9f, lowerSocket + Vector3.back * 2.9f,
                2.2f, 2.25f, orange);
            Beam("Cliff cantilever web", gate, webTop, webBottom, 1.8f, 5.25f, iron);

            AddCliffSocketPlate(gate, mount.Side, upperSocket);
            AddCliffSocketPlate(gate, mount.Side, lowerSocket);
        }

        private Vector3 FindCliffSocket(Transform gate, BlackshoreCliffMount mount, float localY)
        {
            float near = mount.Edge - 16f;
            float far = mount.Edge + 17f;
            for (int i = 0; i < 11; i++)
            {
                float distance = (near + far) * .5f;
                Vector3 point = gate.TransformPoint(new Vector3(distance * mount.Side, localY, 0f));
                if (Terrain.Surface(point.x, point.z) >= point.y)
                    far = distance;
                else
                    near = distance;
            }

            return new Vector3((far + 2.5f) * mount.Side, localY, 0f);
        }

        private void AddCliffSocketPlate(Transform gate, int side, Vector3 socket)
        {
            Vector3 face = socket - Vector3.right * side * 3.3f;
            Block("Cliff socket load spreader", gate, face, new Vector3(2.1f, 9.6f, 10.2f), iron);
            Block("Cliff socket access cap", gate, face + Vector3.back * 5.2f, new Vector3(1.75f, 6.15f, .52f), bone);
        }

        private void CreatePortalShell(Transform gate, bool closed)
        {
            Vector3[] corners = closed
                ? new Vector3[]
                {
                    new(-37.2f, -8f, 0f), new(-37.2f, 8f, 0f), new(-34.8f, 14.5f, 0f),
                    new(-28.4f, RailY, 0f), new(28.4f, RailY, 0f), new(34.8f, 14.5f, 0f),
                    new(37.2f, 8f, 0f), new(37.2f, -8f, 0f), new(34.8f, -14.5f, 0f),
                    new(28.4f, -RailY, 0f), new(-28.4f, -RailY, 0f), new(-34.8f, -14.5f, 0f)
                }
                : new Vector3[]
                {
                    new(-37f, -14f, 0f), new(-33.7f, 14.2f, 0f), new(-27.8f, RailY, 0f),
                    new(27.8f, RailY, 0f), new(33.7f, 14.2f, 0f), new(37f, -14f, 0f)
                };

            var center = new Vector3[corners.Length * 2 - (closed ? 0 : 2)];
            int current = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 corner = corners[i];
                if (!closed && (i == 0 || i == corners.Length - 1))
                {
                    center[current++] = corner;
                    continue;
                }

                Vector3 before = corners[(i + corners.Length - 1) % corners.Length];
                Vector3 after = corners[(i + 1) % corners.Length];
                center[current++] = Vector3.MoveTowards(corner, before, 2.5f);
                center[current++] = Vector3.MoveTowards(corner, after, 2.5f);
            }
            Vector3[] inside = new Vector3[center.Length];
            Vector3[] outside = new Vector3[center.Length];
            for (int i = 0; i < center.Length; i++)
            {
                Vector3 incoming = (center[i] - center[(i + center.Length - 1) % center.Length]).normalized;
                Vector3 outgoing = (center[(i + 1) % center.Length] - center[i]).normalized;
                if (!closed && i == 0)
                    incoming = outgoing;
                if (!closed && i == center.Length - 1)
                    outgoing = incoming;
                Vector3 normal = Vector3.Cross(incoming, Vector3.forward);
                Vector3 bisector = (normal + Vector3.Cross(outgoing, Vector3.forward)).normalized;
                Vector3 across = bisector * (2.40f / Vector3.Dot(bisector, normal));
                inside[i] = center[i] + across;
                outside[i] = center[i] - across;
            }

            var front = new TitanMesh();
            var side = new TitanMesh();
            var bevel = new TitanMesh();
            Vector3 face = Vector3.back * 2.50f;
            Vector3 inset = Vector3.back * 1.94f;
            Vector3 rear = Vector3.forward * 2.12f;
            int segments = closed ? center.Length : center.Length - 1;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % center.Length;
                Obstacles.AddStrip(gate, outside[i], outside[j], inside[j], inside[i], -2.50f, 2.12f);
                Vector3 a = Vector3.Lerp(outside[i], inside[i], .12f);
                Vector3 b = Vector3.Lerp(outside[j], inside[j], .12f);
                Vector3 c = Vector3.Lerp(inside[j], outside[j], .12f);
                Vector3 d = Vector3.Lerp(inside[i], outside[i], .12f);
                Vector3 away = outside[i] - inside[i];
                front.Face(a + face, b + face, c + face, d + face, Vector3.back);
                bevel.Face(outside[i] + inset, outside[j] + inset, b + face, a + face, away + Vector3.back);
                bevel.Face(d + face, c + face, inside[j] + inset, inside[i] + inset, -away + Vector3.back);
                side.Face(inside[i] + inset, inside[j] + inset, inside[j] + rear, inside[i] + rear, -away);
                side.Face(outside[i] + inset, outside[j] + inset, outside[j] + rear, outside[i] + rear, away);
                front.Face(outside[i] + rear, outside[j] + rear, inside[j] + rear, inside[i] + rear, Vector3.forward);
            }

            Model("Continuous orange portal", gate, front.Build("Portal shell"), orange);
            Model("Machined rim bevels", gate, bevel.Build("Portal bevels", smooth: true), bone);
            Model("Dark structural web", gate, side.Build("Portal sides", smooth: true), iron);
        }

        private void AddDigit(Transform parent, int value, Vector3 center)
        {
            int mask = DigitSegments[value];
            for (int i = 0; i < 7; i++)
            {
                if ((mask & (1 << i)) == 0)
                    continue;

                bool horizontal = i is 0 or 3 or 6;
                Vector3 offset = i switch
                {
                    0 => Vector3.up * 1.20f,
                    1 => new Vector3(.64f, .62f, 0f),
                    2 => new Vector3(.64f, -.62f, 0f),
                    3 => Vector3.down * 1.20f,
                    4 => new Vector3(-.64f, -.62f, 0f),
                    5 => new Vector3(-.64f, .62f, 0f),
                    _ => Vector3.zero
                };
                Vector3 scale = horizontal ? new Vector3(1.08f, .27f, .10f) : new Vector3(.27f, .91f, .10f);
                Block("Gate number stencil", parent, center + offset, scale, bone);
            }
        }

        private float Between(float minimum, float maximum) => Mathf.Lerp(minimum, maximum, (float)random.NextDouble());
    }
}
