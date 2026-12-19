using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    // The offroad courses (Dunehammer and the courses in OffroadPlan): a generated Unity Terrain dressed with the
    // offroad kit from tools/blender/rr_offroad_kit.py and some of the trackside kit, under Titan's amber haze, by day
    // or night. Everything a course has in particular comes from its OffroadPlan.
    internal sealed partial class GroundCourse
    {
        private OffroadGround offroadTerrain;
        private TerrainCollider terrainCollider;
        private readonly Dictionary<Collider, SurfaceKind> drivable = new();
        private float[] centreGrip;
        private Vector3 sunDirection;

        internal bool IsOffroad => Layout.Offroad;
        internal OffroadPlan Plan => Layout.Plan;
        internal OffroadEffects Effects { get; private set; }
        internal int MissingOffroadAssets { get; private set; }
        internal Terrain OffroadTerrain { get; private set; }
        internal OffroadGround DuneGround => offroadTerrain;

        public SurfaceSample SurfaceAt(Collider collider, Vector3 point)
        {
            if (collider == terrainCollider && offroadTerrain != null)
            {
                offroadTerrain.Weights(point.x, point.z, out float dirt, out float gravel, out float ice, out float slush);
                return Blend(dirt, gravel, ice, slush);
            }
            if (drivable.TryGetValue(collider, out SurfaceKind kind))
                return SurfaceSample.Of(kind);
            return SurfaceSample.Grippy(Grip(collider));
        }

        private static SurfaceSample Blend(float dirt, float gravel, float ice, float slush)
        {
            var sample = new SurfaceSample();
            float best = -1f;
            void Add(SurfaceKind kind, float weight)
            {
                GroundSurfaces.Surface surface = GroundSurfaces.Get(kind);
                sample.Grip += surface.Grip * weight;
                sample.Drag += surface.Drag * weight;
                sample.Roughness += surface.Roughness * weight;
                if (weight > best)
                {
                    best = weight;
                    sample.Kind = kind;
                }
            }
            Add(SurfaceKind.Dirt, dirt);
            Add(SurfaceKind.Gravel, gravel);
            Add(SurfaceKind.Ice, ice);
            Add(SurfaceKind.Slush, slush);
            return sample;
        }

        // A station on the route: round the lap on a circuit, held to the ends on a point-to-point.
        internal float RouteStation(float station) => Closed ? Mathf.Repeat(station, Length) : Mathf.Clamp(station, 0f, Length);

        // Grip along the course centre relative to asphalt, for the AI's braking and cornering plans.
        internal float CentreGrip(float station)
        {
            if (centreGrip == null)
                return 1f;
            station = RouteStation(station);
            int index = System.Array.BinarySearch(distances, station);
            return centreGrip[Mathf.Clamp(index >= 0 ? index : ~index, 0, centreGrip.Length - 1)];
        }

        // The speed a careful driver arrives at: tabletops are sized for their design speed, kickers want a little
        // less, fords drag, an ice pan ends in a bend and a crest throws a car that takes it too fast.
        internal float AdvisedSpeed(float station)
        {
            if (!IsOffroad)
                return float.PositiveInfinity;
            OffroadPlan plan = Plan;
            station = RouteStation(station);
            float advised = float.PositiveInfinity;
            foreach (OffroadPlan.Jump jump in plan.Jumps)
            {
                float entry = jump.Lip - jump.RampLength;
                if (station > entry - 4f && station < jump.Lip + 2f)
                    advised = Mathf.Min(advised, jump.Speed);
            }
            if (!float.IsNaN(plan.Ford) && Mathf.Abs(station - plan.Ford) < 18f)
                advised = Mathf.Min(advised, 24f);
            // Off the ice into the next bend: scrub the speed while still on the ice.
            foreach (OffroadPlan.Span pan in plan.IcePans)
                if (station > pan.End - 45f && station < pan.End + 20f)
                    advised = Mathf.Min(advised, 22f);
            // Over a crest without flying too far.
            foreach (float crest in plan.Crests)
                if (station > crest - 14f && station < crest + 3f)
                    advised = Mathf.Min(advised, 36f);
            return advised;
        }

        internal void ResetOffroadEffects() => Effects?.ResetTracks();

        // Lays tracks for a car, and lights its way at night.
        internal void TrackCar(GroundDriving car, bool player, float wheelRadius)
        {
            if (Effects == null)
                return;
            Effects.Register(car, player, wheelRadius);
            if (player && Night)
            {
                var lamp = new GameObject("Headlights", typeof(Light));
                lamp.transform.SetParent(car.Body.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 1.3f, 2.4f);
                lamp.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
                Light light = lamp.GetComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = 74f;
                light.innerSpotAngle = 38f;
                light.range = 95f;
                light.intensity = 4.6f;
                light.color = new Color(.82f, .9f, 1f);
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
            }
        }

        private MeshRenderer[][] BuildOffroad(Transform root)
        {
            OffroadPlan plan = Plan;
            var centers = new Vector3[frames.Length];
            var forwards = new Vector3[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                centers[i] = frames[i].Center;
                forwards[i] = frames[i].Forward;
            }
            float started = Time.realtimeSinceStartup;
            offroadTerrain = new OffroadGround(plan, Closed, centers, forwards, distances, RoadHalf);

            // The frames follow the carved road: centre on the ground, pitched with the road, rolled with its bank.
            float[] road = offroadTerrain.RoadHeights;
            int n = frames.Length - 1;
            for (int i = 0; i < frames.Length; i++)
            {
                Vector3 c = centers[i];
                c.y = offroadTerrain.HeightAt(c.x, c.z);
                int a = Closed ? (i - 3 + n) % n : Mathf.Max(0, i - 3);
                int b = Closed ? (i + 3) % n : Mathf.Min(n, i + 3);
                Vector3 tangent = new Vector3(centers[b].x, road[b], centers[b].z) - new Vector3(centers[a].x, road[a], centers[a].z);
                frames[i] = new Frame(c, Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, offroadTerrain.Tilts[i]));
            }
            centreGrip = new float[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                offroadTerrain.Weights(frames[i].Center.x, frames[i].Center.z, out float dirt, out float gravel, out float ice, out float slush);
                centreGrip[i] = Mathf.Min(1f, Blend(dirt, gravel, ice, slush).Grip / GroundSurfaces.AsphaltGrip);
            }

            // The wear map exists before the terrain's material, which takes it as it is assigned. It covers the
            // course and a margin round it.
            Rect wearArea = plan.WearArea ?? CourseBounds(60f);
            Effects = OffroadEffects.Create(root, wearArea, plan.WearSize);
            // The course reads as a used track: two packed, darker wheel lines with a lighter crown, fading out at
            // the edges and broken up by noise. The cars' own tracks add to it.
            float roadHalf = RoadHalf;
            Effects.Bed((x, z) =>
            {
                if (!offroadTerrain.OnCourse(x, z, out _, out float offset) || float.IsInfinity(offset))
                    return 0f;
                float d = Mathf.Abs(offset);
                float noise = Noise.Fbm(x / 6f, z / 6f, 3);
                float lines = Mathf.Exp(-Mathf.Pow((d - 1.6f) / 1.3f, 2f)) * .9f + .35f;
                float fade = 1f - Mathf.SmoothStep(0f, 1f, (d - roadHalf + 1.5f) / 3f);
                return Mathf.Clamp01(lines * fade * (.6f + .5f * noise));
            });
            bool night = Night;
            BuildTerrain(root, night);
            var venue = new GameObject(Title + " venue").transform;
            venue.SetParent(root, false);
            var signals = PlaceOffroadKit(venue, night);
            Camera camera = LightOffroad(root, night);
            camera.depthTextureMode |= DepthTextureMode.Depth;
            Debug.Log($"OFFROAD {Title} built in {Time.realtimeSinceStartup - started:F2} s; {(Closed ? "lap" : "route")} {Length:F0} m; " +
                $"{GateStations.Length} timing gates; {MissingOffroadAssets} offroad kit models missing");
            offroadCamera = camera;
            if (TrialVerification.Has("-dune-shots"))
                root.gameObject.AddComponent<OffroadShots>().Course = this;
            return signals;
        }

        // The ground the route covers, with a margin.
        private Rect CourseBounds(float margin)
        {
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            foreach (Frame frame in frames)
            {
                min = Vector2.Min(min, new Vector2(frame.Center.x, frame.Center.z));
                max = Vector2.Max(max, new Vector2(frame.Center.x, frame.Center.z));
            }
            return Rect.MinMaxRect(min.x - margin, min.y - margin, max.x + margin, max.y + margin);
        }

        private Camera offroadCamera;

        private void BuildTerrain(Transform root, bool night)
        {
            OffroadGround ground = offroadTerrain;
            var data = new TerrainData { name = Title + " terrain" };
            data.heightmapResolution = ground.Resolution;
            data.size = new Vector3(ground.TileSize, ground.HeightRange, ground.TileSize);
            data.SetHeights(0, 0, ground.HeightmapForUnity());
            data.alphamapResolution = ground.SplatResolution;
            var layers = new TerrainLayer[4];
            var albedo = new Texture2D[4];
            var detail = new Texture2D[4];
            for (int i = 0; i < 4; i++)
            {
                (albedo[i], detail[i]) = OffroadTextures.Build((OffroadTextures.Layer)i);
                layers[i] = new TerrainLayer { diffuseTexture = albedo[i], tileSize = new Vector2(5f, 5f) };
            }
            data.terrainLayers = layers;
            data.SetAlphamaps(0, 0, ground.AlphamapsForUnity());

            GameObject host = Terrain.CreateTerrainGameObject(data);
            host.name = Title + " ground";
            host.transform.SetParent(root, false);
            host.transform.position = ground.Origin;
            Terrain terrain = host.GetComponent<Terrain>();
            terrain.drawInstanced = false;
            terrain.heightmapPixelError = 3f;
            terrain.basemapDistance = 5000f;
            terrain.shadowCastingMode = ShadowCastingMode.TwoSided;
            terrain.drawTreesAndFoliage = false;
            var material = new Material(Resources.Load<Shader>("DunehammerTerrain")) { name = Title + " ground" };
            material.SetTexture("_Control", data.alphamapTextures[0]);
            for (int i = 0; i < 4; i++)
            {
                material.SetTexture("_A" + i, albedo[i]);
                material.SetTexture("_D" + i, detail[i]);
            }
            (Texture2D rockAlbedo, Texture2D rockDetail) = OffroadTextures.Build(OffroadTextures.Layer.Rock);
            rocks = (rockAlbedo, rockDetail);
            material.SetTexture("_RockA", rockAlbedo);
            material.SetTexture("_RockD", rockDetail);
            macro = OffroadTextures.Macro();
            material.SetTexture("_Macro", macro);
            material.SetVector("_Tiling", new Vector4(4.5f, 2.6f, 7f, 4f));
            material.SetFloat("_RockTiling", 11f);
            Vector3 origin = ground.Origin;
            material.SetVector("_TerrainRect", new Vector4(origin.x, origin.z, ground.TileSize, ground.TileSize));
            material.SetColor("_GroundFog", night ? new Color(.16f, .10f, .07f) : new Color(.80f, .53f, .33f));
            material.SetVector("_GroundFogLevel", new Vector4(12f + FogBase, 8f, .011f, 0f));
            material.SetTexture("_Wear", Effects.Wear);
            Rect wear = Effects.WearRect;
            material.SetVector("_WearRect", new Vector4(wear.x, wear.y, wear.width, wear.height));
            terrain.materialTemplate = material;
            OffroadTerrain = terrain;
            terrainCollider = host.GetComponent<TerrainCollider>();
            groundTextures = (albedo, detail);
        }

        // The ground fog sits on the course's low ground: Dunehammer's lowest road is 4.6 m.
        private float FogBase => Plan.LowestRoad - 4.6f;

        private (Texture2D Albedo, Texture2D Detail) rocks;
        private (Texture2D[] Albedo, Texture2D[] Detail) groundTextures;
        private Texture2D macro;

        public bool IsOffroadSurface(Collider collider) => collider == terrainCollider || drivable.ContainsKey(collider);

        // ---------- lighting, haze and fog ----------

        private Camera LightOffroad(Transform root, bool night)
        {
            // Dim amber daylight through Titan's haze, the sun low; at night, faint Saturnshine and the course lamps.
            sunDirection = Plan.Sun.normalized;
            var sunHost = new GameObject("Titan sun", typeof(Light));
            sunHost.transform.SetParent(root, false);
            sunHost.transform.rotation = Quaternion.LookRotation(-sunDirection);
            Light sun = sunHost.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = night ? .5f : .82f;

            var sky = new Material(Resources.Load<Shader>("RingwardSky")) { name = Title + " sky" };
            sky.SetVector("_SunDir", sunDirection);
            Vector3 saturn = new Vector3(.62f, .22f, -.75f).normalized;
            Vector3 tilt = new Vector3(.3f, 1f, .1f).normalized;
            tilt = (tilt - saturn * Vector3.Dot(tilt, saturn)).normalized;
            sky.SetVector("_SaturnDir", saturn);
            sky.SetVector("_RingNormal", tilt * Mathf.Cos(.3f) - saturn * Mathf.Sin(.3f));
            sky.SetFloat("_SaturnSize", .3f);
            sky.SetFloat("_Night", night ? 1f : 0f);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            // The big tiles are seen from further away: thin the haze a little so the far side still reads.
            float haze = Plan.Haze * Mathf.Sqrt(1536f / Plan.TileSize);
            if (!night)
            {
                sun.color = new Color(1f, .72f, .46f);
                sun.intensity = 1.02f;
                RenderSettings.ambientSkyColor = new Color(.70f, .50f, .36f);
                RenderSettings.ambientEquatorColor = new Color(.60f, .42f, .29f);
                RenderSettings.ambientGroundColor = new Color(.30f, .22f, .16f);
                RenderSettings.fogColor = new Color(.80f, .55f, .36f);
                RenderSettings.fogDensity = .0019f * haze;
            }
            else
            {
                // Saturn lights the night side: a cool low light from its direction.
                sunHost.transform.rotation = Quaternion.LookRotation(-new Vector3(saturn.x, .45f, saturn.z).normalized);
                sun.color = new Color(.62f, .66f, .82f);
                sun.intensity = .36f;
                RenderSettings.ambientSkyColor = new Color(.20f, .19f, .25f);
                RenderSettings.ambientEquatorColor = new Color(.19f, .13f, .10f);
                RenderSettings.ambientGroundColor = new Color(.06f, .05f, .04f);
                RenderSettings.fogColor = new Color(.13f, .08f, .055f);
                RenderSettings.fogDensity = .0021f * haze;
                QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 8);
            }
            BuildGroundFog(root, night);

            var chase = new GameObject("Ground chase camera", typeof(Camera));
            chase.transform.SetParent(root, false);
            Camera camera = chase.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .18f;
            camera.farClipPlane = Mathf.Max(2600f, Plan.TileSize * 1.3f);
            return camera;
        }

        // Ground fog: stacked translucent sheets over the low ground, so basins, fords and gullies fill with
        // drifting amber haze and cars drive through it.
        private void BuildGroundFog(Transform root, bool night)
        {
            var material = new Material(Resources.Load<Shader>("GroundFog")) { name = "Ground fog" };
            material.SetTexture("_Noise", macro);
            material.SetColor("_Color", night ? new Color(.30f, .19f, .13f, .16f) : new Color(.86f, .58f, .37f, .13f));
            material.SetVector("_Drift", new Vector4(.7f, .25f, 160f, 0f));
            var mesh = new Mesh { name = "Fog sheet" };
            const int cells = 24;
            float size = Plan.TileSize * 1300f / 1536f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int z = 0; z <= cells; z++)
                for (int x = 0; x <= cells; x++)
                    vertices.Add(new Vector3((x / (float)cells - .5f) * size, 0f, (z / (float)cells - .5f) * size));
            for (int z = 0; z < cells; z++)
                for (int x = 0; x < cells; x++)
                {
                    int v = z * (cells + 1) + x;
                    triangles.AddRange(new[] { v, v + cells + 1, v + 1, v + 1, v + cells + 1, v + cells + 2 });
                }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            // Thicker in the low ground (4-11 m above the lowest road) with a thinner layer reaching up over the
            // course's middle heights.
            float[] levels = { 5f, 6.4f, 7.8f, 9.2f, 10.6f, 12.4f, 15f, 18.5f, 22.5f };
            foreach (float level in levels)
            {
                var sheet = new GameObject("Ground fog sheet", typeof(MeshFilter), typeof(MeshRenderer));
                sheet.transform.SetParent(root, false);
                sheet.transform.position = new Vector3(0f, level + FogBase, 0f);
                sheet.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = sheet.GetComponent<MeshRenderer>();
                var layer = new Material(material);
                Color c = layer.GetColor("_Color");
                c.a *= level > 13f ? .45f : 1f;
                layer.SetColor("_Color", c);
                layer.SetVector("_Drift", new Vector4(.7f + level * .03f, .25f - level * .02f, 150f + level * 4f, 0f));
                renderer.sharedMaterial = layer;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        // ---------- the kit ----------

        private Vector3 GroundPoint(Vector3 at) => new(at.x, offroadTerrain.HeightAt(at.x, at.z), at.z);
        private static Vector3 Level(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up).normalized;

        private Dictionary<string, Material> OffroadMaterials(bool night)
        {
            Dictionary<string, Material> materials = KitMaterials();
            Material Triplanar(int layer, Color tint, Color top, float tiling, float topAmount, bool rock = false)
            {
                var m = new Material(Resources.Load<Shader>("OffroadTriplanar")) { enableInstancing = true };
                m.SetTexture("_Albedo", rock ? rocks.Albedo : groundTextures.Albedo[layer]);
                m.SetTexture("_Detail", rock ? rocks.Detail : groundTextures.Detail[layer]);
                m.SetColor("_Tint", tint);
                m.SetColor("_TopTint", top);
                m.SetFloat("_Tiling", tiling);
                m.SetFloat("_TopAmount", topAmount);
                return m;
            }
            Material Plain(Color color, float smooth)
            {
                Material m = Material(color);
                m.SetFloat("_Glossiness", smooth);
                m.enableInstancing = true;
                return m;
            }
            materials["MAT_RR_OFR_Rock"] = Triplanar(0, new Color(.95f, .9f, .86f), new Color(1.25f, 1.08f, .95f), 7f, .55f, rock: true);
            materials["MAT_RR_OFR_RockLight"] = Triplanar(0, new Color(1.15f, 1.06f, .98f), new Color(1.15f, 1.05f, .95f), 7f, .3f, rock: true);
            materials["MAT_RR_OFR_IceSlab"] = Triplanar(2, new Color(1f, 1f, 1.02f), new Color(1.12f, 1.12f, 1.12f), 5f, .5f);
            materials["MAT_RR_OFR_Dirt"] = Triplanar(0, Color.white, Color.white, 4.5f, 0f);
            materials["MAT_RR_OFR_Slush"] = Triplanar(3, Color.white, Color.white, 4f, 0f);
            materials["MAT_RR_OFR_Bale"] = Plain(new Color(.52f, .43f, .31f), .08f);
            materials["MAT_RR_OFR_Strap"] = Plain(new Color(.12f, .12f, .13f), .3f);
            materials["MAT_RR_OFR_Tape"] = Plain(new Color(.93f, .55f, .12f), .35f);
            materials["MAT_RR_OFR_Composite"] = Plain(new Color(.80f, .76f, .67f), .3f);
            materials["MAT_RR_OFR_Marker_Face"] = MarkerFace();
            var methane = new Material(Shader.Find("Standard")) { name = "Methane", color = new Color(.17f, .12f, .075f, .82f) };
            methane.SetFloat("_Mode", 3f);
            methane.SetInt("_SrcBlend", (int)BlendMode.One);
            methane.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            methane.SetInt("_ZWrite", 0);
            methane.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            methane.SetFloat("_Glossiness", .93f);
            methane.SetTexture("_BumpMap", groundTextures.Detail[3]);
            methane.EnableKeyword("_NORMALMAP");
            methane.mainTextureScale = new Vector2(3f, 3f);
            methane.renderQueue = 3000;
            materials["MAT_RR_OFR_Methane"] = methane;
            if (night)
            {
                // The lamps stand out against the dark.
                materials["MAT_RR_Emissive_Amber"] = Glow(new Color(1f, .62f, .24f), 4f);
                materials["MAT_RR_Emissive_Cyan"] = Glow(new Color(.35f, .88f, 1f), 3.6f);
            }
            return materials;
        }

        // Amber and black chevrons for the marker post faces.
        private static Material MarkerFace()
        {
            const int size = 64;
            var texture = new Texture2D(size, size * 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size * 2];
            for (int y = 0; y < size * 2; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)(size * 2);
                    bool amber = Mathf.Repeat(v * 5f + Mathf.Abs(u - .5f) * 1.6f, 1f) < .5f;
                    pixels[y * size + x] = amber ? new Color32(240, 150, 30, 255) : new Color32(25, 25, 28, 255);
                }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            Material m = Material(Color.white);
            m.mainTexture = texture;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(.25f, .15f, .04f));
            m.SetTexture("_EmissionMap", texture);
            m.SetFloat("_Glossiness", .5f);
            return m;
        }

        private MeshRenderer[][] PlaceOffroadKit(Transform venue, bool night)
        {
            OffroadPlan plan = Plan;
            Dictionary<string, Material> materials = OffroadMaterials(night);
            var kit = new OffroadKit(materials);
            var trackside = new TracksideKit(materials);
            var random = new System.Random(2222);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var taken = new List<(Vector3 Point, float Radius)>();
            bool Free(Vector3 p, float radius)
            {
                foreach ((Vector3 point, float r) in taken)
                    if ((point - p).sqrMagnitude < (r + radius) * (r + radius))
                        return false;
                return true;
            }
            // How far a point is from the course centre (nearest of the frames).
            float Clearance(Vector3 p)
            {
                offroadTerrain.OnCourse(p.x, p.z, out _, out float offset);
                return float.IsInfinity(offset) || float.IsNaN(offset) ? 999f : Mathf.Abs(offset);
            }
            GameObject Put(string name, Vector3 at, Vector3 forward, OffroadKit.Collision collision, float sink = 0f,
                Vector3? scale = null)
            {
                Vector3 ground = GroundPoint(at);
                ground.y -= sink;
                GameObject placed = kit.Place(venue, name, ground, Quaternion.LookRotation(Level(forward), Vector3.up), collision, scale);
                if (placed != null)
                    foreach (Collider c in placed.GetComponentsInChildren<Collider>())
                        if (kit.IsDrive(c))
                            drivable[c] = kit.DriveSurface(c);
                return placed;
            }
            bool NearJump(float s)
            {
                foreach (OffroadPlan.Jump jump in plan.Jumps)
                    if (jump.Table ? s > jump.Lip - 15f && s < jump.Lip + 75f : Mathf.Abs(s - jump.Lip) < 12f)
                        return true;
                return false;
            }
            bool OnIcePan(float s)
            {
                foreach (OffroadPlan.Span pan in plan.IcePans)
                    if (pan.Contains(s))
                        return true;
                return false;
            }

            // Timing: a pair of lamp posts and an arch (the kit's Gate_Checkpoint, Gate_Start on the start line) at
            // every timing gate. Each gate opens a zone of the course.
            var signalOffMaterial = signalOff;
            var result = new MeshRenderer[Markers][];
            var steel = Material(new Color(.16f, .17f, .19f));
            for (int i = 0; i < Markers; i++)
            {
                Frame frame = Sample(GateStations[i]);
                result[i] = new MeshRenderer[2];
                for (int side = 0; side < 2; side++)
                {
                    float offset = (side == 0 ? -1f : 1f) * (RoadHalf + 2.2f);
                    Vector3 at = GroundPoint(frame.At(offset));
                    Box(venue, "Timing post", at + Vector3.up * .9f, new Vector3(.25f, 1.8f, .25f), Quaternion.LookRotation(Level(frame.Forward)), steel, true);
                    result[i][side] = Box(venue, "Timing signal", at + Vector3.up * 2f, new Vector3(.5f, .3f, .5f),
                        Quaternion.LookRotation(Level(frame.Forward)), signalOffMaterial).GetComponent<MeshRenderer>();
                }
                {
                    Vector3 l = GroundPoint(frame.At(-8.9f)), r = GroundPoint(frame.At(8.9f));
                    Vector3 at = frame.Center;
                    at.y = Mathf.Min(l.y, r.y, at.y);
                    // A point-to-point finish line is a start arch too: the chequered end of the route.
                    bool line = i == 0 || (!Closed && i == Markers - 1);
                    var gate = kit.Place(venue, line ? "Gate_Start" : "Gate_Checkpoint", at,
                        Quaternion.LookRotation(Level(frame.Forward)), OffroadKit.Collision.Solid);
                    if (gate == null)
                        foreach (Vector3 leg in new[] { l, r })
                            Box(venue, "Gate leg", leg + Vector3.up * 4f, new Vector3(.8f, 8f, .8f), Quaternion.LookRotation(Level(frame.Forward)), steel, true);
                    taken.Add((at, 11f));
                }
            }

            // Jump ramps, stretched to the road's width.
            foreach (OffroadPlan.Jump jump in plan.Jumps)
            {
                Frame entry = Sample(jump.Lip - jump.RampLength);
                Vector3 at = entry.Center;
                at.y = offroadTerrain.RoadHeightAt(jump.Lip - jump.RampLength) - .04f;
                GameObject ramp = kit.Place(venue, jump.Ramp, at, Quaternion.LookRotation(Level(entry.Forward)), OffroadKit.Collision.Drive,
                    new Vector3((RoadHalf * 2f + 1f) / 8f, 1f, 1f));
                if (ramp != null)
                    foreach (Collider c in ramp.GetComponentsInChildren<Collider>())
                        if (kit.IsDrive(c))
                            drivable[c] = SurfaceKind.Dirt;
                if (ramp == null)
                    FallbackRamp(venue, entry, at.y, jump.RampLength, jump.Rise);
                taken.Add((entry.At(0f, 0f) + entry.Forward * jump.RampLength * .5f, jump.RampLength));
            }

            // The route is edged all the way along: marker posts on both sides every 22 m, closer (11 m) on the
            // outside of the bends and through ice pans, where the edge is hard to read. Jump faces stay clear, and so
            // does any other part of the route (where a figure-8 crosses itself).
            for (float s = 10f; s < Length - 5f; s += 11f)
            {
                float turn = Vector3.SignedAngle(Sample(s - 20f).Forward, Sample(s + 20f).Forward, Vector3.up);
                bool pan = OnIcePan(s);
                bool bend = Mathf.Abs(turn) >= 20f;
                bool even = Mathf.Repeat(s - 10f, 22f) < 11f;
                if (NearJump(s))
                    continue;
                Frame frame = Sample(s);
                foreach (int side in new[] { -1, 1 })
                {
                    bool outside = side == (turn > 0f ? -1 : 1);
                    if (!even && !pan && !(bend && outside))
                        continue;
                    Vector3 at = frame.At(side * (RoadHalf + 1.4f));
                    if (!Free(at, 1f) || Clearance(at) < RoadHalf + 1f)
                        continue;
                    GameObject post = Put("MarkerPost", at, frame.Forward * -1f, OffroadKit.Collision.None);
                    if (post != null)
                        KnockOverPost.Attach(post);
                }
            }

            // Berm edges on the outside lip of the bermed corners; bales round the corners and the ford exits.
            foreach (OffroadPlan.Run run in plan.Runs)
            {
                bool solidBales = run.Piece.StartsWith("Bale");
                for (float s = run.From; s < run.To; s += run.Pitch)
                {
                    Frame frame = Sample(s);
                    float turn = Vector3.SignedAngle(Sample(s - 15f).Forward, Sample(s + 15f).Forward, Vector3.up);
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (run.OutsideOnly && side != (turn > 0f ? -1 : 1))
                            continue;
                        Vector3 at = frame.At(side * run.Offset);
                        if (Clearance(at) < RoadHalf + 2f && solidBales)
                            continue;
                        // The pieces' road face is their -X (berm) side; turn them so it faces the course.
                        Vector3 forward = side > 0 ? frame.Forward : -frame.Forward;
                        Put(run.Piece, at, forward, OffroadKit.Collision.Solid, .15f);
                        taken.Add((GroundPoint(at), 2f));
                    }
                }
            }

            // The methane stream: liquid laid along its channel, depth posts at the crossing, a footbridge upstream.
            if (offroadTerrain.HasFord)
            {
                PlaceStream(kit, venue, materials);
                Frame ford = Sample(plan.Ford);
                foreach (int side in new[] { -1, 1 })
                    Put("Ford_DepthPost", ford.At(side * (RoadHalf + 1.6f)), ford.Forward, OffroadKit.Collision.Solid, .3f);
                float upstream = Mathf.Min(42f, plan.StreamReach - 8f);
                Vector3 bridge = offroadTerrain.FordCenter + offroadTerrain.FordAcross * upstream;
                if (Clearance(bridge) > RoadHalf + 12f)
                {
                    Put("Ford_Footbridge", bridge, offroadTerrain.FordAcross, OffroadKit.Collision.Solid);
                    taken.Add((bridge, 12f));
                }
                foreach (int side in new[] { -1, 1 })
                    foreach (float along in new[] { -32f, -20f, 20f, 32f })
                    {
                        Vector3 flow = Vector3.Cross(offroadTerrain.FordAcross, Vector3.up);
                        Vector3 at = offroadTerrain.FordCenter + offroadTerrain.FordAcross * along + flow * side * 9.5f;
                        if (Clearance(at) > RoadHalf + 5f)
                            Put("Ford_Bank", at, side > 0 ? offroadTerrain.FordAcross : -offroadTerrain.FordAcross, OffroadKit.Collision.Solid, .4f);
                    }
            }

            // Cliff faces along the canyon and gully walls, looking at the road.
            void Cliffs(string piece, float from, float to, float pitch, float offset, float sink)
            {
                for (float s = from; s < to; s += pitch)
                {
                    Frame frame = Sample(s);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 at = frame.At(side * (offset + R(-1f, 1.5f)));
                        // The face looks along its -Z: towards the road.
                        Vector3 back = frame.Right * side;
                        float sunk = sink + R(0f, 1f);
                        if (Clearance(at) < RoadHalf + 8f)
                            continue;
                        Put(piece, at, back, OffroadKit.Collision.Hull, sunk);
                        taken.Add((GroundPoint(at), 9f));
                    }
                }
            }
            foreach (OffroadPlan.Span canyon in plan.Canyons)
                Cliffs("Cliff_12", canyon.Start + 25f, canyon.End - 20f, 17f, RoadHalf + 13f, 2f);
            foreach (OffroadPlan.Span gully in plan.Gullies)
                Cliffs("Cliff_6", gully.Start + 20f, gully.End - 15f, 14f, RoadHalf + 12f, 1.5f);

            // Spectators: the outpost paddock at the start, platforms and tape lines along the route.
            PlacePaddock(trackside, venue, Put, taken, night);
            foreach ((float s, int side, string piece) in plan.Platforms)
            {
                Frame frame = Sample(s);
                Vector3 at = frame.At(side * (RoadHalf + 16f));
                if (Clearance(at) < RoadHalf + 10f || !Free(at, 8f))
                    continue;
                Put(piece, at, -frame.Right * side, OffroadKit.Collision.Solid);
                taken.Add((GroundPoint(at), 9f));
            }
            foreach ((float from, float to, int side) in plan.Tapes)
                TapeLine(kit, venue, from, to, side, RoadHalf + 9f);

            // Ice slabs and ridges heaved up round the ice pans.
            string[] ice = { "IceSlab_2", "IceSlab_4", "IceRidge_6", "IceRidge_8" };
            foreach (OffroadPlan.Span pan in plan.IcePans)
                for (int i = 0; i < 46; i++)
                {
                    float s = R(pan.Start - 20f, pan.End + 20f);
                    Frame frame = Sample(s);
                    Vector3 at = frame.At((random.Next(2) == 0 ? -1 : 1) * R(RoadHalf + 14f, RoadHalf + 42f));
                    if (Clearance(at) < RoadHalf + 12f || !Free(at, 3f))
                        continue;
                    Put(ice[random.Next(ice.Length)], at, Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward, OffroadKit.Collision.Hull, .1f);
                    taken.Add((GroundPoint(at), 3f));
                }

            // Boulders and rubble where the plan crowds them, outcrops further out, big rocks on the skyline.
            string[] small = { "Boulder_1", "Boulder_2_5", "Rubble", "Boulder_2_5" };
            int smallCount = Mathf.RoundToInt(260f * Mathf.Max(1f, Length / 2774f));
            for (int i = 0; i < smallCount; i++)
            {
                float s = R(0f, Length);
                Frame frame = Sample(s);
                if (!plan.InBusy(s) && random.Next(3) > 0)
                    continue;
                Vector3 at = frame.At((random.Next(2) == 0 ? -1 : 1) * R(RoadHalf + 7f, RoadHalf + 30f));
                if (Clearance(at) < RoadHalf + 6f || !Free(at, 2f))
                    continue;
                string piece = small[random.Next(small.Length)];
                Put(piece, at, Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward, OffroadKit.Collision.Hull, .2f,
                    Vector3.one * R(.8f, 1.3f));
                taken.Add((GroundPoint(at), 2f));
            }
            string[] big = { "Boulder_5", "Outcrop_8", "Outcrop_15", "Outcrop_8" };
            float reach = plan.TileSize * 600f / 1536f;
            int bigCount = Mathf.RoundToInt(160f * (plan.TileSize / 1536f) * (plan.TileSize / 1536f));
            for (int i = 0; i < bigCount; i++)
            {
                Vector3 at = new(R(-reach, reach), 0f, R(-reach, reach));
                float clear = Clearance(at);
                if (clear < RoadHalf + 26f || !Free(at, 12f))
                    continue;
                string piece = big[random.Next(big.Length)];
                Put(piece, at, Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward,
                    clear < 80f ? OffroadKit.Collision.Hull : OffroadKit.Collision.None, .6f, Vector3.one * R(.9f, 1.8f));
                taken.Add((GroundPoint(at), 10f));
            }

            // Beacon masts: a target beyond each tabletop, and the plan's own on the skyline.
            var beacons = new List<Vector3>();
            foreach (OffroadPlan.Jump jump in plan.Jumps)
                if (jump.Table)
                    beacons.Add(Sample(jump.Lip + 120f).At(-34f));
            beacons.AddRange(plan.Beacons);
            foreach (Vector3 at in beacons)
                if (Free(at, 8f) && Clearance(at) > RoadHalf + 14f)
                {
                    GameObject mast = Put("BeaconMast", at, Vector3.forward, OffroadKit.Collision.Solid);
                    if (mast != null)
                        Spinner.Attach(OffroadKit.Find(mast, "Rotor"), 40f);
                    taken.Add((GroundPoint(at), 8f));
                }

            ScatterPebbles(kit, venue);
            MissingOffroadAssets = kit.Missing;
            if (kit.Missing > 0)
                Debug.LogWarning($"{Title}: {kit.Missing} offroad kit models are missing from Resources/Ground/Offroad; grey stand-ins used.");
            return result;
        }

        private delegate GameObject Placer(string name, Vector3 at, Vector3 forward, OffroadKit.Collision collision, float sink = 0f,
            Vector3? scale = null);

        private void PlacePaddock(TracksideKit trackside, Transform venue, Placer put,
            List<(Vector3 Point, float Radius)> taken, bool night)
        {
            // On the levelled pad left of the start straight: habs in a row joined by connectors, an airlock, a
            // spectator platform, a beacon mast, sponsor boards and light towers.
            OffroadPlan plan = Plan;
            Frame a = Sample(95f);
            Vector3 along = Level(a.Forward), outward = -Level(a.Right);
            Vector3 origin = a.Center + outward * (RoadHalf + 30f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 hab = origin + along * (i * 11.6f);
                put("Outpost_Hab", hab, along, OffroadKit.Collision.Solid, .05f);
                if (i < 2)
                    put("Outpost_Connector", hab + along * 5.8f, along, OffroadKit.Collision.Solid, .05f);
                taken.Add((hab, 6f));
            }
            put("Outpost_Airlock", origin - along * 5.9f, along, OffroadKit.Collision.Solid, .05f);
            Frame stands = Sample(160f);
            put("Platform_L", stands.Center + outward * (RoadHalf + 12f), -outward, OffroadKit.Collision.Solid);
            taken.Add((stands.Center + outward * (RoadHalf + 12f), 10f));
            GameObject mast = put("BeaconMast", origin + along * 40f + outward * 8f, along, OffroadKit.Collision.Solid);
            if (mast != null)
                Spinner.Attach(OffroadKit.Find(mast, "Rotor"), 40f);
            // Boards and light towers at the start, and at a point-to-point finish too.
            var boards = new List<float> { 70f, 190f };
            if (!Closed)
                boards.Add(Length - 30f);
            foreach (float s in boards)
            {
                Frame f = Sample(s);
                Vector3 at = GroundPoint(f.At(-(RoadHalf + 8f)));
                trackside.Place(venue, "Signage", at, Quaternion.LookRotation(Level(f.Right)), solid: true);
                Vector3 tower = GroundPoint(f.At(-(RoadHalf + 22f)));
                GameObject placed = trackside.Place(venue, "LightTower", tower, Quaternion.LookRotation(Level(f.Right)), solid: true);
                if (night && placed != null)
                    Lamp(venue, tower + Vector3.up * 13.5f, 70f, 3.2f);
            }
            // Tyre walls where the paddock road joins.
            foreach (float s in new[] { 40f, 235f })
            {
                Frame f = Sample(s);
                trackside.Place(venue, "ImpactStack", GroundPoint(f.At(-(RoadHalf + 4f))), Quaternion.LookRotation(Level(f.Right)), solid: true);
            }
            if (!Closed)
            {
                // The end of the route: a tyre wall across the run-off past the finish.
                Frame end = Sample(Length);
                foreach (float x in new[] { -4f, -1.8f, .4f, 2.6f, 4.8f })
                    trackside.Place(venue, "ImpactStack", GroundPoint(end.At(x) + Level(end.Forward) * 6f),
                        Quaternion.LookRotation(-Level(end.Forward)), solid: true);
            }
            if (night)
            {
                // Working lights along the route, so the course reads in the dark.
                foreach (float s in plan.NightLamps)
                {
                    Frame f = Sample(s);
                    Lamp(venue, GroundPoint(f.At(-(RoadHalf + 9f))) + Vector3.up * 9f, 55f, 2.4f);
                }
            }
        }

        private static void Lamp(Transform venue, Vector3 at, float range, float intensity)
        {
            var host = new GameObject("Course lamp", typeof(Light));
            host.transform.SetParent(venue, false);
            host.transform.position = at;
            Light light = host.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1f, .74f, .45f);
            light.shadows = LightShadows.None;
        }

        private void TapeLine(OffroadKit kit, Transform venue, float from, float to, int side, float offset)
        {
            Vector3? previous = null;
            for (float s = from; s <= to; s += 3f)
            {
                Vector3 at = GroundPoint(Sample(s).At(side * offset));
                kit.Place(venue, "TapeStake", at, Quaternion.LookRotation(Level(Sample(s).Forward)), OffroadKit.Collision.None);
                if (previous is Vector3 last)
                {
                    Vector3 span = at - last;
                    var tape = kit.Place(venue, Mathf.Repeat(s, 9f) < 3f ? "Tape_Flutter" : "Tape_Sag", last,
                        Quaternion.LookRotation(Level(span)), OffroadKit.Collision.None,
                        new Vector3(1f, 1f, new Vector2(span.x, span.z).magnitude / 3f));
                    if (tape != null)
                    {
                        // Tilt the span to meet the next stake.
                        float rise = Mathf.Atan2(span.y, new Vector2(span.x, span.z).magnitude) * Mathf.Rad2Deg;
                        tape.transform.rotation = Quaternion.LookRotation(Level(span)) * Quaternion.Euler(-rise, 0f, 0f);
                    }
                }
                previous = at;
            }
        }

        // The stream's liquid surface, laid in overlapping plates along the channel.
        private void PlaceStream(OffroadKit kit, Transform venue, Dictionary<string, Material> materials)
        {
            Vector3 across = offroadTerrain.FordAcross;
            Vector3 flow = Vector3.Cross(across, Vector3.up);
            float reach = Mathf.Min(150f, Plan.StreamReach + 30f);
            for (float along = -reach; along <= reach; along += 16f)
            {
                Vector3 p = offroadTerrain.FordCenter + across * along;
                offroadTerrain.StreamDistance(p.x, p.z, out _);
                // Find the channel centre at this point: walk across the flow to the lowest ground.
                Vector3 best = p;
                float lowest = float.MaxValue;
                for (float t = -14f; t <= 14f; t += 1f)
                {
                    Vector3 q = p + flow * t;
                    float h = offroadTerrain.HeightAt(q.x, q.z);
                    if (h < lowest)
                    {
                        lowest = h;
                        best = q;
                    }
                }
                best.y = lowest + .55f;
                GameObject liquid = kit.Place(venue, "Ford_Liquid", best, Quaternion.LookRotation(across), OffroadKit.Collision.None,
                    new Vector3(.7f, 1f, 1f));
                if (liquid == null)
                {
                    GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(plane.GetComponent<Collider>());
                    plane.transform.SetParent(venue, false);
                    plane.transform.SetPositionAndRotation(best, Quaternion.LookRotation(Vector3.down, across));
                    plane.transform.localScale = new Vector3(13f, 20f, 1f);
                    plane.GetComponent<Renderer>().sharedMaterial = materials["MAT_RR_OFR_Methane"];
                    liquid = plane;
                }
                liquid.AddComponent<MethaneFlow>();
            }
        }

        // Ice pebbles and stones close to the course, drawn instanced (no colliders, no grip change).
        private void ScatterPebbles(OffroadKit kit, Transform venue)
        {
            var meshes = kit.PartMeshes("Pebbles", "Pebble_");
            if (meshes.Count == 0)
                return;
            var scatter = venue.gameObject.AddComponent<PebbleScatter>();
            var random = new System.Random(77);
            int count = Mathf.RoundToInt(2600f * Mathf.Max(1f, Length / 2774f));
            for (int m = 0; m < meshes.Count; m++)
            {
                var matrices = new List<Matrix4x4>();
                for (int i = 0; i < count; i++)
                {
                    float s = (float)random.NextDouble() * Length;
                    Frame frame = Sample(s);
                    float side = random.Next(2) == 0 ? -1f : 1f;
                    float offset = side * (RoadHalf + .5f + (float)(random.NextDouble() * random.NextDouble()) * 20f);
                    Vector3 at = GroundPoint(frame.At(offset));
                    at.y -= .02f;
                    float scale = .7f + (float)random.NextDouble() * .8f;
                    matrices.Add(Matrix4x4.TRS(at, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), Vector3.one * scale));
                }
                scatter.Add(meshes[m].Mesh, meshes[m].Material, matrices);
            }
        }

        private void FallbackRamp(Transform venue, Frame entry, float baseHeight, float run, float rise)
        {
            // A grey stand-in wedge when the Blender ramp is missing.
            var mesh = new Mesh { name = "Ramp stand-in" };
            float half = RoadHalf + .5f;
            mesh.vertices = new[]
            {
                new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), new Vector3(-half, rise, run), new Vector3(half, rise, run),
                new Vector3(-half, 0f, run), new Vector3(half, 0f, run)
            };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 3, 2, 4, 5, 3 };
            mesh.RecalculateNormals();
            var host = new GameObject("Ramp stand-in", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            host.transform.SetParent(venue, false);
            host.transform.SetPositionAndRotation(new Vector3(entry.Center.x, baseHeight, entry.Center.z), Quaternion.LookRotation(Level(entry.Forward)));
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            host.GetComponent<MeshRenderer>().sharedMaterial = Material(new Color(.45f, .35f, .26f));
            var collider = host.GetComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            drivable[collider] = SurfaceKind.Dirt;
        }
    }

    // Instanced pebble draws, in batches of up to 1023.
    internal sealed class PebbleScatter : MonoBehaviour
    {
        private readonly List<(Mesh Mesh, Material Material, Matrix4x4[] Batch)> batches = new();

        internal void Add(Mesh mesh, Material material, List<Matrix4x4> matrices)
        {
            material.enableInstancing = true;
            for (int i = 0; i < matrices.Count; i += 1023)
                batches.Add((mesh, material, matrices.GetRange(i, Mathf.Min(1023, matrices.Count - i)).ToArray()));
        }

        private void Update()
        {
            foreach ((Mesh mesh, Material material, Matrix4x4[] batch) in batches)
                Graphics.DrawMeshInstanced(mesh, 0, material, batch, batch.Length, null, ShadowCastingMode.Off, true);
        }
    }

    // Spins a beacon's rotor.
    internal sealed class Spinner : MonoBehaviour
    {
        private float rate;

        internal static void Attach(Transform rotor, float degreesPerSecond)
        {
            if (rotor != null)
                rotor.gameObject.AddComponent<Spinner>().rate = degreesPerSecond;
        }

        private void Update() => transform.Rotate(0f, rate * Time.deltaTime, 0f, Space.World);
    }

    // Scrolls the methane's ripples along the flow.
    internal sealed class MethaneFlow : MonoBehaviour
    {
        private Material material;

        private void Start()
        {
            var renderer = GetComponentInChildren<Renderer>();
            if (renderer != null)
                material = renderer.material;
        }

        private void Update()
        {
            if (material != null)
                material.mainTextureOffset = new Vector2(0f, Time.time * .05f);
        }
    }

    // A marker post that a car knocks flat; it springs back up after a few seconds.
    internal sealed class KnockOverPost : MonoBehaviour
    {
        private Transform post;
        private Quaternion rest;
        private Vector3 axis;
        private float angle, target, upAt;

        internal static void Attach(GameObject placed)
        {
            Transform post = OffroadKit.Find(placed, "Post");
            if (post == null)
                return;
            var trigger = post.gameObject.AddComponent<BoxCollider>();
            Bounds bounds = post.GetComponentInChildren<MeshFilter>()?.sharedMesh?.bounds ?? new Bounds(Vector3.up * .8f, new Vector3(.2f, 1.6f, .2f));
            trigger.center = bounds.center;
            trigger.size = bounds.size + Vector3.one * .3f;
            trigger.isTrigger = true;
            var knock = post.gameObject.AddComponent<KnockOverPost>();
            knock.post = post;
            knock.rest = post.localRotation;
        }

        private void OnTriggerEnter(Collider other)
        {
            Rigidbody body = other.attachedRigidbody;
            if (body == null || body.linearVelocity.sqrMagnitude < 4f)
                return;
            Vector3 push = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).normalized;
            axis = transform.parent.InverseTransformDirection(Vector3.Cross(Vector3.up, push));
            target = 82f;
            upAt = Time.time + 5f;
        }

        private void Update()
        {
            if (target > 0f && Time.time > upAt)
                target = 0f;
            angle = Mathf.MoveTowards(angle, target, (target > 0f ? 600f : 90f) * Time.deltaTime);
            if (post != null && axis != Vector3.zero)
                post.localRotation = Quaternion.AngleAxis(angle, axis) * rest;
        }
    }

    // Review captures of an offroad course: -dune-shots writes bitmaps named after the course to the verification
    // folder: the plan's views, an overview, and the car's suspension at rest and on its first hard landing.
    internal sealed class OffroadShots : MonoBehaviour
    {
        internal GroundCourse Course;
        private int frame;
        private float lastFall;
        private bool landed;

        private void LateUpdate()
        {
            if (++frame == 6)
                Capture(false);
            else if (frame > 6 && !landed && GameObject.Find("Ground car") is { } car &&
                     car.GetComponent<Rigidbody>() is { } body)
            {
                // The first hard landing, to see the coilovers compressed.
                float fall = body.linearVelocity.y;
                if (lastFall < -4.5f && fall > lastFall + 2.5f)
                {
                    landed = true;
                    Capture(true);
                }
                lastFall = fall;
            }
        }

        private void Capture(bool landing)
        {
            OffroadPlan plan = Course.Plan;
            var views = new List<OffroadPlan.Shot>(plan.Shots)
            {
                new("overview", 0f, 0f, 0f, 0f, 0f),
                new("suspension-front", 0f, 0f, 0f, 0f, 0f),
                new("suspension-rear", 0f, 0f, 0f, 0f, 0f)
            };
            var target = new RenderTexture(1600, 900, 24);
            var host = new GameObject("Review camera", typeof(Camera));
            Camera camera = host.GetComponent<Camera>();
            camera.CopyFrom(Course.Camera);
            camera.targetTexture = target;
            camera.fieldOfView = 62f;
            camera.depthTextureMode = DepthTextureMode.Depth;
            var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            string suffix = TrialVerification.Has("-night") ? "-night" : "";
            float scale = plan.TileSize / 1536f;
            foreach (OffroadPlan.Shot view in views)
            {
                if (landing && !view.Name.StartsWith("suspension"))
                    continue;
                GroundCourse.Frame at = Course.Sample(view.Station);
                if (view.Name == "overview")
                    host.transform.SetPositionAndRotation(new Vector3(0f, 650f * scale, -900f * scale), Quaternion.Euler(38f, 0f, 0f));
                else if (view.Name.StartsWith("suspension"))
                {
                    // Close on the left side of the car's front or rear corner, to check the coilover parts.
                    GameObject car = GameObject.Find("Ground car");
                    if (car == null)
                        continue;
                    Transform t = car.transform;
                    Vector3 corner = t.TransformPoint(new Vector3(-.9f, .75f, view.Name.EndsWith("front") ? 1.7f : -1.7f));
                    Vector3 eye = corner + t.right * -2.2f + t.up * .5f + t.forward * (view.Name.EndsWith("front") ? .8f : -.8f);
                    host.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(corner - eye, Vector3.up));
                }
                else
                {
                    Vector3 forward = Quaternion.AngleAxis(view.Look, Vector3.up) * at.Forward;
                    host.transform.SetPositionAndRotation(at.At(view.Offset, view.Height),
                        Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up), Vector3.up) * Quaternion.Euler(view.Pitch, 0f, 0f));
                }
                camera.farClipPlane = view.Name == "overview" ? 4000f * scale : Mathf.Max(2600f, plan.TileSize * 1.3f);
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                pixels.Apply();
                string path = System.IO.Path.Combine(TrialVerification.Folder, $"{plan.Key}-{view.Name}{(landing ? "-landing" : "")}{suffix}.bmp");
                System.IO.File.WriteAllBytes(path, RingwardDomeShots.Bitmap(pixels));
                Debug.Log("Offroad review shot " + path);
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            Destroy(host);
            target.Release();
        }
    }
}
