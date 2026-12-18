using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    // Ringward Dome: the oval dressed with the Blender trackside kit under a pressure dome, with Saturn overhead.
    // The oval runs anticlockwise, so the infield is always on the driver's left (side -1).
    internal sealed partial class GroundCourse
    {
        private const float BarrierPitch = 3f;
        private const float DomeSpring = 41.14f;   // height of the pylon arm tips, where the ribs start
        private const float DomeRise = 92f;
        private const float DomeFoot = 178f;       // pylon distance from the oval's centre line
        private static readonly Vector3 DomeSouth = new(-130f, 0f, 0f), DomeNorth = new(-130f, 0f, 500f);
        private static readonly Vector3 SunDirection = new Vector3(.62f, .36f, .44f).normalized;

        internal int MissingKitAssets { get; private set; }

        private void BuildDome(Transform root)
        {
            var venue = new GameObject("Ringward Dome venue").transform;
            venue.SetParent(root, false);
            var materials = KitMaterials();
            var kit = new TracksideKit(materials);
            MissingKitAssets = kit.Missing;
            if (kit.Missing > 0)
                Debug.LogError($"Ringward Dome: {kit.Missing} trackside kit models are missing from Resources/Ground/Track.");

            Material glowWhite = Glow(new Color(.97f, .95f, .9f), 2.2f);
            Material glowAmber = Glow(new Color(1f, .55f, .18f), 2.6f);
            foreach (int side in new[] { -1, 1 })
            {
                // Lit road edges; no centre line.
                float edge = side * (RoadHalf - .25f);
                Strip(venue, "Lit edge line", edge - .09f, edge + .09f, .021f, .021f, glowWhite, false);
                // An amber light strip runs along the foot of each barrier.
                float foot = side * (Shoulder - .03f);
                Strip(venue, "Barrier light strip", foot, foot, .07f, .16f, glowAmber, false, facingIn: side == -1);
            }

            for (float s = 0f; s + BarrierPitch <= Length + .01f; s += BarrierPitch)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    GameObject barrier = Run(kit, venue, "Barrier_Straight", s, side, Shoulder + .225f, -.06f, false);
                    if (barrier != null)
                        Run(kit, venue, "CatchFence", s, side, Shoulder + .225f, 1.04f, false);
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

            Frame line = Sample(GateStations[0]);
            kit.Place(venue, "Gate_Standard", line.Center, line.Rotation, solid: true);
            foreach (int side in new[] { -1, 1 })
            {
                Frame before = Sample(GateStations[0] - 2.2f);
                kit.Place(venue, "ImpactStack", before.At(side * 11.3f), Quaternion.LookRotation(-before.Forward, before.Up), solid: true);
            }

            // Main straight: grandstands outside, pit garages in the infield.
            for (float s = 70f; s <= 430f; s += 8f)
            {
                Frame end = Sample(s + 8f);
                Quaternion facing = Quaternion.LookRotation(Flat(end.Right), Vector3.up);
                GameObject stand = kit.Place(venue, "Grandstand", Ground(end.At(Shoulder + 3.4f)), facing);
                if (stand != null)
                    kit.Place(venue, "Grandstand_Roof", stand.transform.position + Vector3.up * 3.28f, facing);
            }
            for (float s = 150f; s <= 330f; s += 8f)
            {
                Frame end = Sample(Length * .5f + s + 8f);
                Quaternion facing = Quaternion.LookRotation(Flat(end.Right), Vector3.up);
                GameObject stand = kit.Place(venue, "Grandstand", Ground(end.At(Shoulder + 3.4f)), facing);
                if (stand != null)
                    kit.Place(venue, "Grandstand_Roof", stand.transform.position + Vector3.up * 3.28f, facing);
            }
            Material apron = Textured("VesperConcrete", new Color(.50f, .47f, .44f), 5f);
            for (float s = 110f; s <= 385f; s += 5f)
            {
                Frame frame = Sample(s);
                kit.Place(venue, "PitGarage", Ground(frame.At(-(Shoulder + 10f))), Quaternion.LookRotation(-Flat(frame.Right), Vector3.up));
            }
            Frame pit = Sample(250f);
            Box(venue, "Pit apron", Ground(pit.At(-(Shoulder + 5f))) - Vector3.up * .45f, new Vector3(9.6f, 1f, 300f),
                Quaternion.LookRotation(Flat(pit.Forward)), apron);
            foreach (float s in new[] { 104f, 396f })
            {
                Frame frame = Sample(s);
                for (int i = 0; i < 3; i++)
                    kit.Place(venue, "ImpactStack", Ground(frame.At(-(Shoulder + 2f + 2.2f * i))),
                        Quaternion.LookRotation(Flat(frame.Forward) * (s < 200f ? 1f : -1f), Vector3.up));
            }

            // Billboards behind the barriers, light towers around the circuit.
            for (float s = 40f; s < Length - 20f; s += 115f)
            {
                Frame frame = Sample(s);
                int side = Turning(s - 30f, s + 30f) ? 1 : (int)Mathf.Repeat(s / 115f, 2f) * 2 - 1;
                if (side == 1 && s > 60f && s < 440f)
                    continue; // the grandstands are there
                kit.Place(venue, "Signage", Ground(frame.At(side * (Shoulder + 1.6f))),
                    Quaternion.LookRotation(-side * Flat(frame.Right), Vector3.up));
            }
            for (float s = 20f; s < Length; s += 68f)
            {
                Frame frame = Sample(s);
                foreach (int side in new[] { -1, 1 })
                {
                    float offset = side == 1 ? Shoulder + 12.5f : -(Shoulder + (s > 100f && s < 400f ? 21f : 5f));
                    kit.Place(venue, "LightTower", Ground(frame.At(offset)),
                        Quaternion.LookRotation(-Mathf.Sign(offset) * Flat(frame.Right), Vector3.up));
                }
            }

            BuildDomeShell(kit, venue, materials);
            BuildSkyline(venue);
            StaticBatchingUtility.Combine(venue.gameObject);
            if (TrialVerification.Has("-ringward-dome-shots"))
                venue.gameObject.AddComponent<RingwardDomeShots>().Course = this;
        }

        // Places one modular run piece from station s to s + 3 m. Road-facing is the model's +X.
        private GameObject Run(TracksideKit kit, Transform parent, string name, float s, int side, float offset, float lift, bool banked)
        {
            Frame a = Sample(s), b = Sample(s + BarrierPitch);
            Vector3 from = a.At(side * offset), to = b.At(side * offset);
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
            };
        }

        // Pylons ring a stadium-shaped footprint; each arm tip springs a rib that arches up to the dome's ridge.
        private void BuildDomeShell(TracksideKit kit, Transform venue, Dictionary<string, Material> materials)
        {
            Material rib = Material(new Color(.80f, .76f, .68f));
            Material trim = materials["MAT_RR_Track_Charcoal"];
            float straight = DomeNorth.z - DomeSouth.z;
            var stations = new List<float>();
            for (int i = 0; i < 6; i++) stations.Add(straight * (i + .5f) / 6f);
            float arc = Mathf.PI * DomeFoot;
            for (int i = 0; i <= 6; i++) stations.Add(straight + arc * i / 6f);
            for (int i = 0; i < 6; i++) stations.Add(straight + arc + straight * (i + .5f) / 6f);
            for (int i = 0; i <= 6; i++) stations.Add(2f * straight + arc + arc * i / 6f);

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
            const int around = 240, rings = 12;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= around; i++)
            {
                Vector3 foot = Perimeter(perimeter * i / around, DomeFoot, out Vector3 inward) + inward * 4.13f + Vector3.up * DomeSpring;
                for (int j = 0; j <= rings; j++)
                    vertices.Add(DomeSurface(foot, j * Mathf.PI * .5f / rings));
            }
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
            renderer.sharedMaterial = new Material(Resources.Load<Shader>("RingwardGlass")) { name = "Dome glazing" };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // A point on the dome: the rib from a footing point, at angle theta (0 at the springing, pi/2 at the ridge).
        private static Vector3 DomeSurface(Vector3 spring, float theta)
        {
            Vector3 ridge = new(DomeSouth.x, 0f, Mathf.Clamp(spring.z, DomeSouth.z, DomeNorth.z));
            Vector3 out_ = new(spring.x - ridge.x, 0f, spring.z - ridge.z);
            return ridge + out_ * Mathf.Cos(theta) + Vector3.up * (DomeSpring + DomeRise * Mathf.Sin(theta));
        }

        // A point on a stadium outline around the oval's centre line, measured anticlockwise from the south-east.
        private static Vector3 Perimeter(float t, float radius, out Vector3 inward)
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
        private static void BuildSkyline(Transform venue)
        {
            var random = new System.Random(2222);
            Material shell = Textured("VesperConcrete", new Color(.52f, .44f, .38f), 9f);
            Material dark = Material(new Color(.30f, .25f, .23f));
            Vector3 centre = (DomeSouth + DomeNorth) * .5f;
            for (int i = 0; i < 70; i++)
            {
                float bearing = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = 520f + (float)random.NextDouble() * 900f;
                Vector3 p = centre + new Vector3(Mathf.Cos(bearing), 0f, Mathf.Sin(bearing) * 1.35f) * distance;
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
            var sun = new GameObject("Ringward Dome sun", typeof(Light));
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
            Vector3 tilt = new Vector3(.32f, 1f, 0f).normalized;
            tilt = (tilt - saturn * Vector3.Dot(tilt, saturn)).normalized;
            sky.SetVector("_SaturnDir", saturn);
            sky.SetVector("_RingNormal", tilt * Mathf.Cos(.35f) - saturn * Mathf.Sin(.35f));
            sky.SetFloat("_SaturnSize", .23f);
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

            var chase = new GameObject("Ground chase camera", typeof(Camera));
            chase.transform.SetParent(root, false);
            Camera camera = chase.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .18f;
            camera.farClipPlane = 3200f;
            return camera;
        }
    }

    // Review captures of the venue from fixed viewpoints: -ringward-dome-shots writes PNGs to the verification folder.
    internal sealed class RingwardDomeShots : MonoBehaviour
    {
        internal GroundCourse Course;
        private int frame;

        private void LateUpdate()
        {
            if (++frame != 90)
                return;
            var views = new (string Name, float Station, float Offset, float Height, float Look, float Pitch)[]
            {
                ("grid", 0f, 3f, 2.2f, 0f, 4f),
                ("gantry", -60f, -6f, 6f, 0f, 2f),
                ("stands", 260f, -11f, 3f, 32f, 4f),
                ("turn", 560f, 5f, 1.8f, -20f, 2f),
                ("back", 1100f, -10f, 8f, 35f, -6f),
                ("high", 250f, -150f, 55f, 75f, -22f),
            };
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
                string path = System.IO.Path.Combine(TrialVerification.Folder, $"ringward-dome-{view.Name}.bmp");
                System.IO.File.WriteAllBytes(path, Bitmap(pixels));
                Debug.Log("Ringward Dome review shot " + path);
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            Destroy(host);
            target.Release();
        }

        // A 24-bit BMP; the project leaves out Unity's image encoders.
        private static byte[] Bitmap(Texture2D texture)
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
