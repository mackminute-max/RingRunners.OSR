using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class RedMeridianGraybox
    {
        private static readonly Color ActiveSignal = new(.45f, .94f, 1f);
        private static readonly Color UnlitSignal = new(.092f, .117f, .15f);

        private readonly Transform root;
        private readonly Transform shuttle;
        private readonly CraftImpactEffects impacts;
        private readonly int laps;
        private readonly bool tug;
        private readonly float propellantAllowance;
        private readonly SaturnRingScenery scenery;
        private readonly R47ShuttleArt shuttleArt;
        private readonly Material[] signals;
        private readonly Transform[] gateHalos;
        private readonly LineRenderer velocityLine;
        private readonly LineRenderer velocityTip;
        private readonly Material velocityMaterial;
        private static readonly Color Slow = new(.27f, 1f, .42f);
        private static readonly Color Cruise = new(1f, .87f, .22f);
        private static readonly Color Fast = new(1f, .23f, .16f);
        private Vector3 chaseOffset;
        private int activeGate = -1;

        internal Camera Camera { get; }
        internal OrbitalDebris Debris { get; }
        internal GateObstacles Obstacles { get; } = new();
        internal CraftImpactEffects ImpactEffects => impacts;

        internal RedMeridianGraybox(Transform parent, OrbitalCourse course, OrbitalRaceBuild build)
        {
            root = Group(course.Name + " art", parent);
            RaceGate[] gates = course.Gates;
            laps = course.Laps;
            tug = build.Tug;
            propellantAllowance = course.RacePropellantAllowance;

            var cameraObject = new GameObject("Orbital Chase Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(root, false);
            Camera = cameraObject.GetComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = new Color(.013f, .020f, .043f);
            Camera.fieldOfView = 64f;
            Camera.nearClipPlane = .25f;
            Camera.farClipPlane = 3150f;

            RenderSettings.fog = false;
            SaturnLighting lighting = SaturnLighting.For(course.Environment);
            RenderSettings.skybox = lighting.MakeSky();
            scenery = new SaturnRingScenery(root, course, lighting);
            if (build.Career && course != OrbitalSeasonCourses.Standalone)
                Debris = new OrbitalDebris(root, course, lighting);
            signals = new Material[gates.Length];
            gateHalos = new Transform[gates.Length];
            CreateGates(gates, lighting);

            shuttleArt = new R47ShuttleArt(lighting);
            shuttle = shuttleArt.Create(root, 0, build.Tug);
            velocityMaterial = ShaderMaterial("TitanSignal", "Speed-colored velocity vector");
            velocityLine = CreateIndicator("Velocity line", 2);
            velocityTip = CreateIndicator("Velocity chevron", 3);
            impacts = new CraftImpactEffects(shuttle);
            velocityLine.startWidth = .14f;
            velocityLine.endWidth = .22f;
        }

        internal Transform CreateGhost() => TrialGhost.CreateModel(shuttle);

        internal R47Feedback CreateFeedback(OrbitalAudioLevels levels) => new(shuttle, Camera.transform, levels, tug);

        internal IArcadeRival CreateRival(int index, RaceGate start, ArcadeDifficulty difficulty, bool career) =>
            new ShuttleRival(shuttleArt.Create(root, index), index, start, difficulty, Debris, career, laps, propellantAllowance, Obstacles);

        internal void SetPose(ShuttleFlight craft, bool snap)
        {
            if (snap)
                impacts.Reset();
            Vector3 position = craft.Position;
            Quaternion attitude = craft.Attitude;
            impacts.Draw(craft.Impact, ref position, ref attitude);
            shuttle.SetPositionAndRotation(position, attitude);
            float blend = snap ? 1f : 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            Vector3 offset = craft.Attitude * new Vector3(0f, 6.0f, -16f);
            chaseOffset = Vector3.Lerp(chaseOffset, offset, blend);
            Quaternion look = Quaternion.LookRotation(-chaseOffset + craft.Attitude * new Vector3(0f, 1.9f, 20f),
                craft.Attitude * Vector3.up);
            Transform camera = Camera.transform;
            camera.SetPositionAndRotation(position + chaseOffset, Quaternion.Slerp(camera.rotation, look, blend));

            SetVelocityIndicator(position, craft.Impact.Crashed ? Vector3.zero : craft.Velocity);
        }

        private LineRenderer CreateIndicator(string name, int points)
        {
            var indicator = new GameObject(name, typeof(LineRenderer));
            indicator.transform.SetParent(root, false);
            var line = indicator.GetComponent<LineRenderer>();
            line.sharedMaterial = velocityMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = points;
            return line;
        }

        private void SetVelocityIndicator(Vector3 origin, Vector3 velocity)
        {
            float speed = velocity.magnitude;
            velocityLine.enabled = speed > 1f;
            velocityTip.enabled = false;
            if (!velocityLine.enabled)
                return;

            velocityMaterial.color = speed < 34f
                ? Color.Lerp(Slow, Cruise, speed / 34f)
                : Color.Lerp(Cruise, Fast, Mathf.InverseLerp(34f, 68f, speed));
            Vector3 end = origin + velocity.normalized * Mathf.Clamp(speed * 1.15f, 22f, 130f);
            velocityLine.SetPosition(0, origin);
            velocityLine.SetPosition(1, end);

            Vector3 tip = Camera.WorldToScreenPoint(end);
            if (tip.z <= Camera.nearClipPlane)
                return;

            Vector3 start = Camera.WorldToScreenPoint(origin);
            Vector2 forward = (tip - start);
            forward = forward.sqrMagnitude >= 1f ? forward.normalized : Vector2.up;
            Vector2 side = new(-forward.y, forward.x);
            float size = Camera.pixelHeight * .018f;
            Vector3 wingBase = tip - (Vector3)(forward * size);
            Vector3 wingOffset = (Vector3)(side * (size * .66f));
            Vector3 wing = Camera.ScreenToWorldPoint(wingBase + wingOffset);
            Vector3 otherWing = Camera.ScreenToWorldPoint(wingBase - wingOffset);
            velocityTip.widthMultiplier = Vector3.Distance(wing, otherWing) * .17f;
            velocityTip.SetPosition(0, wing);
            velocityTip.SetPosition(1, end);
            velocityTip.SetPosition(2, otherWing);
            velocityTip.enabled = true;
        }

        internal void SetEnvironmentTime(float time) => scenery.SetTime(time);

        internal void SetTargetGate(int index)
        {
            if (index == activeGate)
                return;
            if (activeGate >= 0)
                SetGateSignal(activeGate, false);
            activeGate = index;
            if (activeGate >= 0)
                SetGateSignal(activeGate, true);
        }

        private void SetGateSignal(int index, bool lit)
        {
            signals[index].color = lit ? ActiveSignal : UnlitSignal;
            gateHalos[index].gameObject.SetActive(lit);
        }

        internal bool TargetLightsMatch(int index)
        {
            for (int i = 0; i < signals.Length; i++)
            {
                bool lit = index == i;
                if (gateHalos[i].gameObject.activeSelf != lit || signals[i].color != (lit ? ActiveSignal : UnlitSignal))
                    return false;
            }
            return true;
        }

        private void CreateGates(RaceGate[] gates, SaturnLighting lighting)
        {
            Transform timingCourse = Group("Orbital timing frames", root);
            Material enamel = Surface("Timing frame enamel", new Color(.94f, .49f, .16f), .24f);
            Material cream = Surface("Timing frame ivory edge", new Color(.86f, .77f, .64f), .27f);
            Material steel = Surface("Timing frame graphite sides", new Color(.15f, .18f, .25f), .23f);
            lighting.Illuminate(enamel);
            lighting.Illuminate(cream);
            lighting.Illuminate(steel);
            Material halo = ShaderMaterial("TitanGateGlow", "Orbital timing halo");
            Material unlitLens = ShaderMaterial("TitanSignal", "Inactive secondary orbital lamp");
            unlitLens.color = UnlitSignal;
            var frames = new Dictionary<Vector2, (Mesh[] Shell, Vector2[] Outline)>();
            var glare = new TitanMesh();
            glare.Face(new Vector3(-20f, -2.5f, 0f), new Vector3(20f, -2.5f, 0f),
                new Vector3(20f, 2.5f, 0f), new Vector3(-20f, 2.5f, 0f), Vector3.back);
            Mesh haloMesh = glare.Build("Timing bar glare");

            for (int i = 0; i < gates.Length; i++)
            {
                RaceGate gate = gates[i];
                Vector2 opening = new(gate.Width, gate.Height);
                if (!frames.TryGetValue(opening, out var geometry))
                {
                    Mesh[] mesh = CreateFrameMeshes(gate.Width, gate.Height, out Vector2[] outline);
                    geometry = (mesh, outline);
                    frames.Add(opening, geometry);
                }

                Transform frame = Group($"Orbital gate {i + 1:00}", timingCourse);
                frame.SetPositionAndRotation(gate.Center, gate.Orientation);
                Obstacles.BeginFrame(gate.Center);
                Vector2[] perimeter = geometry.Outline;
                for (int segment = 0; segment < perimeter.Length; segment++)
                {
                    Vector2 a = perimeter[segment];
                    Vector2 b = perimeter[(segment + 1) % perimeter.Length];
                    Obstacles.AddStrip(frame, a, b, b * .875f, a * .875f, -2.15f, 1.73f);
                }
                Mesh[] shell = geometry.Shell;
                Model("Orbital timing frame", frame, shell[0], enamel);
                Model("Machined inner and outer bevels", frame, shell[1], cream);
                Model("Metal web", frame, shell[2], steel);

                Material signal = ShaderMaterial("TitanSignal", "Gate timing lens " + (i + 1));
                signals[i] = signal;
                Transform glow = Group("Active timing spill", frame);
                gateHalos[i] = glow;
                SetGateSignal(i, false);

                for (int side = -1; side <= 1; side += 2)
                {
                    float y = side * (gate.Height * .5f + 10.2f);
                    Block("Timing bar socket", frame, new Vector3(0f, y, -2.25f), new Vector3(34f, 2.3f, .48f), steel);
                    Block("Timing bar", frame, new Vector3(0f, y, -2.53f), new Vector3(26f, .63f, .17f), side > 0 ? signal : unlitLens);
                    if (side > 0)
                    {
                        if (laps > 1)
                        {
                            Block("Rear timing bar", frame, new Vector3(0f, y, 2.53f), new Vector3(26f, .63f, .17f), signal);
                            if (i == 0)
                                AddLapLineMarkings(frame, cream, steel, y, 2.68f);
                        }
                        MeshRenderer light = Model("Timing bar glow", glow, haloMesh, halo);
                        light.transform.localPosition = new Vector3(0f, y, -2.68f);
                        light.shadowCastingMode = ShadowCastingMode.Off;
                        light.receiveShadows = false;
                    }

                    float x = (gate.Width * .5f + 11f) * side;
                    Block("Outer service case", frame, new Vector3(x, 0f, -.82f), new Vector3(4.4f, 8.1f, 3.3f), steel);
                    Block("Ivory service panel", frame, new Vector3(x, 0f, -2.54f), new Vector3(3.8f, 5.8f, .25f), cream);
                    Block("Service locator", frame, new Vector3(x, 0f, -2.75f), new Vector3(1.2f, 3.3f, .15f), unlitLens);

                    for (int vertical = -1; vertical <= 1; vertical += 2)
                    {
                        Vector3 corner = new(side * gate.InnerHalfWidth, vertical * gate.InnerHalfHeight, -.06f);
                        Beam("Legal aperture horizontal cue", frame, corner, corner - Vector3.right * side * 5.2f,
                            .18f, .18f, cream);
                        Beam("Legal aperture vertical cue", frame, corner, corner - Vector3.up * vertical * 3.3f,
                            .18f, .18f, cream);
                    }
                }
            }
        }

        private static Mesh[] CreateFrameMeshes(float width, float height, out Vector2[] center)
        {
            float x = width * .5f;
            float y = height * .5f;
            var outline = new Vector2[]
            {
                new(-x - 13.4f, -y + 2f), new(-x - 13.4f, y - 2f), new(-x + 1.2f, y + 12.7f),
                new(x - 1.2f, y + 12.7f), new(x + 13.4f, y - 2f), new(x + 13.4f, -y + 2f),
                new(x - 1.2f, -y - 12.7f), new(-x + 1.2f, -y - 12.7f)
            };

            center = new Vector2[outline.Length * 2];
            for (int i = 0; i < outline.Length; i++)
            {
                center[i * 2] = Vector2.MoveTowards(outline[i], outline[(i + outline.Length - 1) % outline.Length], 2.0f);
                center[i * 2 + 1] = Vector2.MoveTowards(outline[i], outline[(i + 1) % outline.Length], 2.0f);
            }

            var fascia = new TitanMesh();
            var bevel = new TitanMesh();
            var web = new TitanMesh();
            for (int i = 0; i < center.Length; i++)
            {
                Vector2 a = center[i];
                Vector2 b = center[(i + 1) % center.Length];
                Vector3 outward = (a + b).normalized;
                Vector3 innerA = (Vector3)(a * .875f);
                Vector3 innerB = (Vector3)(b * .875f);
                Vector3 outerA = a;
                Vector3 outerB = b;
                Vector3 front = Vector3.back * 2.15f;
                Vector3 shoulder = Vector3.back * 1.62f;
                Vector3 rear = Vector3.forward * 1.73f;
                Vector3 rimA = Vector3.Lerp(outerA, innerA, .13f);
                Vector3 rimB = Vector3.Lerp(outerB, innerB, .13f);
                Vector3 lipA = Vector3.Lerp(innerA, outerA, .13f);
                Vector3 lipB = Vector3.Lerp(innerB, outerB, .13f);

                fascia.Face(rimA + front, rimB + front, lipB + front, lipA + front, Vector3.back);
                fascia.Face(outerA + rear, outerB + rear, innerB + rear, innerA + rear, Vector3.forward);
                bevel.Face(outerA + shoulder, outerB + shoulder, rimB + front, rimA + front, outward + Vector3.back);
                bevel.Face(innerA + shoulder, innerB + shoulder, lipB + front, lipA + front, -outward + Vector3.back);
                web.Face(outerA + shoulder, outerB + shoulder, outerB + rear, outerA + rear, outward);
                web.Face(innerA + shoulder, innerB + shoulder, innerB + rear, innerA + rear, -outward);
            }

            return new[]
            {
                fascia.Build("Saturn gate enamel"), bevel.Build("Saturn gate bevels", smooth: true),
                web.Build("Saturn gate depth", smooth: true)
            };
        }
    }
}
