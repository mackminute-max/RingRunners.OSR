using System.Collections.Generic;
using UnityEngine;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class OrbitalDebris
    {
        private const float ShipRadius = 3.2f;
        private const float ForecastSeconds = 2.25f;
        private static readonly int MarkerStyle = Shader.PropertyToID("_Style");

        private sealed class Chunk
        {
            internal int Id;
            internal Vector3 Anchor;
            internal Vector3 Drift;
            internal float Phase;
            internal float Radius;
            internal Vector3 Along;
            internal Vector3 Detour;
            internal Transform Model;
            internal MeshRenderer Marker;
            internal Vector2 MarkerAppearance;

            internal Vector3 Position(float time) => Anchor + Drift * Mathf.Sin(time * .37f + Phase);
        }

        private readonly Chunk[] chunks;
        private readonly Chunk[] primary;
        private readonly MaterialPropertyBlock markerStyle = new();
        internal readonly bool DenseField;

        internal OrbitalDebris(Transform parent, OrbitalCourse course, SaturnLighting lighting)
        {
            DenseField = course.HazardSpacing == 1;
            var list = new List<Chunk>();
            primary = new Chunk[course.Gates.Length];
            var random = new System.Random(course.Seed + 471);
            Transform debris = Group("Solid drifting debris", parent);
            Material ice = lighting.MakeIce("Dense collision ice", Color.Lerp(new Color(.78f, .83f, .91f), course.Ice, .22f));
            Material rock = lighting.MakeIce("Dense mineral fragments", Color.Lerp(new Color(.54f, .54f, .60f), course.Ice, .16f));
            ice.SetFloat("_DebrisFinish", 1f);
            rock.SetFloat("_DebrisFinish", 1f);
            Material metal = lighting.IlluminateDebris(Surface("Wreck alloy", new Color(.43f, .51f, .60f), .48f));
            Material dark = lighting.IlluminateDebris(Surface("Exposed pressure frame", new Color(.14f, .17f, .22f), .29f));
            Material stripe = lighting.IlluminateDebris(Surface("Hazard orange enamel", new Color(.98f, .41f, .09f), .39f));
            Material reflector = lighting.IlluminateDebris(Surface("Wreck retroreflectors", new Color(.96f, .67f, .31f), .32f));
            reflector.SetColor("_EmissionColor", new Color(.22f, .106f, .031f));
            var wreck = (Alloy: metal, Frame: dark, Stripe: stripe, Reflector: reflector);
            var marker = (Mesh: CreateMarkerMesh(), Material: ShaderMaterial("OrbitalHazardMarker", "Collision debris brackets"));

            for (int i = 2; i < course.Gates.Length; i++)
            {
                if ((i - 2) % course.HazardSpacing != 0 || (DenseField && i % 3 == 1))
                    continue;
                RaceGate gate = course.Gates[i];
                Vector3 start = course.Gates[i - 1].Center;
                Vector3 leg = gate.Center - start;
                Vector3 along = leg.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, along).normalized;
                Vector3 up = Vector3.Cross(along, right);
                float side = (i + course.Seed) % 2 == 0 ? 1f : -1f;
                Vector3 avoid = (i % 5 == 0 ? up * .90f + right * (.44f * side) : right * side).normalized;
                float radius = Mathf.Lerp(9f, 17f, (float)random.NextDouble());
                Vector3 anchor = start + leg * .52f - avoid * 3f;
                Chunk center = MakeChunk(debris, anchor, along, avoid, radius, i % 4 == 0, random, ice, rock, wreck, marker);
                primary[i] = center;
                list.Add(center);
                if (i % 3 == 0)
                {
                    Vector3 flank = anchor - avoid * (radius + 25f) + up * 20f + along * 9f;
                    list.Add(MakeChunk(debris, flank, along, -avoid, radius * .62f, i % 2 == 0, random, ice, rock, wreck, marker));
                }
            }

            chunks = list.ToArray();
            for (int i = 0; i < chunks.Length; i++)
                chunks[i].Id = i;
            Draw(0f);
        }

        private static Chunk MakeChunk(Transform parent, Vector3 anchor, Vector3 along, Vector3 avoid, float radius, bool scrap,
            System.Random random, Material ice, Material rock,
            (Material Alloy, Material Frame, Material Stripe, Material Reflector) wreck, (Mesh Mesh, Material Material) marker)
        {
            Transform model = Group(scrap ? "Hazard • derelict survey module" : "Hazard • solid ring rock", parent);
            if (scrap)
                BuildWreck(model, radius, wreck);
            else
            {
                var mesh = new TitanMesh();
                SaturnRingScenery.AddFragment(mesh, Vector3.zero, radius * 1.06f, random);
                Model("Solid fragment", model, mesh.Build("Tumbling rock"), random.Next(3) == 0 ? rock : ice);
            }

            MeshRenderer warning = Model("Collision debris brackets", parent, marker.Mesh, marker.Material);
            warning.transform.localScale = Vector3.one * radius;
            warning.enabled = false;
            warning.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            warning.receiveShadows = false;
            return new Chunk
            {
                Anchor = anchor,
                Along = along,
                Detour = avoid,
                Radius = radius,
                Drift = avoid * (4f + (float)random.NextDouble() * 5f) + Vector3.up * 3.2f,
                Phase = 6.28f * (float)random.NextDouble(),
                Model = model,
                Marker = warning
            };
        }

        private static Mesh CreateMarkerMesh()
        {
            var frame = new TitanMesh();
            frame.Face(new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0),
                new Vector3(-1, 1, 0), Vector3.back);
            Mesh mesh = frame.Build("Debris marker quad");
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
            return mesh;
        }

        private static void BuildWreck(Transform parent, float radius,
            (Material Alloy, Material Frame, Material Stripe, Material Reflector) material)
        {
            // Measurements are fractions of the existing collision radius.
            void Panel(string name, Vector3 center, Vector3 size, float bevel, Material finish) =>
                R47ShuttleArt.ChamferedBox(name, parent, center * radius, size * radius, bevel * radius, finish);
            void BeamBetween(string name, Vector3 a, Vector3 b, float thickness, Material finish) =>
                Beam(name, parent, a * radius, b * radius, thickness * radius, thickness * radius, finish);

            Panel("Sheared pressure shell", new(-.13f, 0f, -.10f), new(1.16f, 1.02f, .99f), .16f, material.Alloy);
            Panel("Cracked frame bulkhead", new(-.12f, 0f, .39f), new(1.23f, 1.06f, .13f), .19f, material.Frame);
            Panel("Exposed service tanks", new(-.26f, -.06f, .49f), new(.52f, .62f, .26f), .10f, material.Alloy);
            Panel("Broken equipment recess", new(.30f, -.12f, .49f), new(.35f, .42f, .15f), .047f, material.Frame);
            Panel("Service panel inset", new(-.19f, .14f, -.60f), new(.66f, .31f, .035f), .05f, material.Frame);

            foreach (float side in new[] { -1f, 1f })
            {
                float y = side * .425f;
                Panel("Transverse pressure rib", new(-.12f, y, -.05f), new(1.22f, .21f, .23f), .07f, material.Frame);
                Panel("Amber caution panel", new(-.19f, y, -.40f), new(.74f, .17f, .19f), .05f, material.Stripe);
                Panel("Amber edge reflector", new(.37f, y, .38f), new(.145f, .088f, .09f), .025f, material.Reflector);
                Panel("Stern edge reflector", new(-.48f, y, -.61f), new(.12f, .08f, .06f), .02f, material.Reflector);
            }
            BeamBetween("Bent external rail", new(.44f, .28f, -.61f), new(.66f, .40f, .43f), .094f, material.Alloy);
            BeamBetween("Torn coolant line", new(.17f, .30f, .45f), new(.49f, .35f, .69f), .068f, material.Stripe);
            BeamBetween("Exposed structural brace", new(.30f, -.33f, .42f), new(.57f, -.15f, .66f), .11f, material.Alloy);
        }

        internal void Draw(float time)
        {
            foreach (Chunk chunk in chunks)
            {
                chunk.Model.SetPositionAndRotation(chunk.Position(time),
                    Quaternion.Euler(time * 9f + chunk.Phase * 43f, time * 11f, chunk.Phase * 26f - time * 4f));
            }
        }

        internal Vector3 Avoid(int gate, Vector3 position, Vector3 target, bool recovering)
        {
            Chunk chunk = primary[gate];
            if (chunk == null || recovering || Vector3.Dot(position - chunk.Anchor, chunk.Along) > chunk.Radius + 8f)
                return target;
            return chunk.Anchor + chunk.Detour * (chunk.Radius + 25f) + chunk.Along * (chunk.Radius + 30f);
        }

        internal bool TryPlanDetour(int gate, Vector3 position, float time, float preview, float margin, bool recovering,
            ref Vector3 target)
        {
            Chunk chunk = primary[gate];
            if (chunk == null || recovering)
                return false;

            Vector3 center = chunk.Position(time + preview);
            float remaining = Vector3.Dot(center - position, chunk.Along);
            if (remaining < -chunk.Radius - 8f || remaining > 71f + preview * 68f)
                return false;
            target = center + chunk.Detour * (chunk.Radius + margin) + chunk.Along * (chunk.Radius + 26f);
            return true;
        }

        internal bool Resolve(ShuttleFlight craft, float time, float dt)
        {
            if (craft.DebrisContact >= 0)
            {
                Chunk previous = chunks[craft.DebrisContact];
                float separation = previous.Radius + ShipRadius + 11f;
                if ((craft.Position - previous.Position(time)).sqrMagnitude > separation * separation)
                    craft.DebrisContact = -1;
            }

            float earliest = 1f;
            Chunk hit = null;
            Vector3 endCenter = default;
            foreach (Chunk chunk in chunks)
            {
                float allowance = chunk.Radius + 16f;
                if (chunk.Anchor.z < Mathf.Min(craft.PreviousPosition.z, craft.Position.z) - allowance ||
                    chunk.Anchor.z > Mathf.Max(craft.PreviousPosition.z, craft.Position.z) + allowance)
                    continue;
                Vector3 end = chunk.Position(time);
                if (!Sweep(craft.PreviousPosition - chunk.Position(time - dt), craft.Position - end,
                    chunk.Radius + ShipRadius, out float crossing) || crossing >= earliest)
                    continue;
                earliest = crossing;
                hit = chunk;
                endCenter = end;
            }

            if (hit == null)
                return false;
            Vector3 impact = Vector3.Lerp(craft.PreviousPosition, craft.Position, earliest);
            Vector3 center = Vector3.Lerp(hit.Position(time - dt), endCenter, earliest);
            bool rubbing = craft.DebrisContact == hit.Id;
            craft.DebrisContact = hit.Id;
            return craft.HitDebris(endCenter, impact - center, hit.Radius + ShipRadius, time, rubbing);
        }

        internal void ResetWarnings()
        {
            foreach (Chunk chunk in chunks)
            {
                chunk.MarkerAppearance = Vector2.zero;
                chunk.Marker.enabled = false;
            }
        }

        internal bool DrawWarnings(Vector3 position, Vector3 velocity, float time, bool visible)
        {
            if (!visible)
            {
                ResetWarnings();
                return false;
            }

            Vector3 nearPosition = position + velocity * ForecastSeconds;
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            bool threatened = false;
            foreach (Chunk chunk in chunks)
            {
                Vector3 center = chunk.Model.position;
                Vector3 relative = position - center;
                Vector3 near = nearPosition - chunk.Position(time + ForecastSeconds);
                float closing = ClosingSpeed(relative, near);
                float lead = WarningLead(closing);
                Vector3 far = position + velocity * lead - chunk.Position(time + lead);
                float radius = chunk.Radius + ShipRadius + 4f;
                (Vector2 target, bool intercept) = WarningAppearance(relative, near, far, radius, closing, lead);
                threatened |= intercept;
                float response = target.x > chunk.MarkerAppearance.x ? 15f : 9f;
                chunk.MarkerAppearance = Vector2.Lerp(chunk.MarkerAppearance, target, 1f - Mathf.Exp(-response * dt));
                chunk.Marker.enabled = chunk.MarkerAppearance.x > .012f;
                if (!chunk.Marker.enabled)
                    continue;

                chunk.Marker.transform.position = center;
                markerStyle.SetVector(MarkerStyle,
                    new Vector4(chunk.MarkerAppearance.x, chunk.MarkerAppearance.y, 0f, 0f));
                chunk.Marker.SetPropertyBlock(markerStyle);
            }
            return threatened;
        }

        internal static float ClosingSpeed(Vector3 relative, Vector3 near) =>
            -Vector3.Dot(relative.normalized, near - relative) / ForecastSeconds;

        internal static float WarningLead(float closing) =>
            Mathf.Lerp(ForecastSeconds, 4.5f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 84f, closing)));

        internal static (Vector2 Appearance, bool Intercept) WarningAppearance(Vector3 relative, Vector3 near, Vector3 far,
            float radius, float closing, float lead)
        {
            float nearby = .17f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(78f, 210f, relative.magnitude)));
            if (closing < 6f && relative.sqrMagnitude > radius * radius)
                return (new Vector2(nearby, 0f), false);

            float nearRisk = LegEmphasis(relative, near, radius, 0f, ForecastSeconds, lead, out bool intercept);
            float farRisk = lead > ForecastSeconds ?
                LegEmphasis(near, far, radius, ForecastSeconds, lead - ForecastSeconds, lead, out _) : 0f;
            float risk = Mathf.Max(nearRisk, farRisk);
            return (new Vector2(Mathf.Lerp(nearby, .98f, risk), risk), intercept);
        }

        private static float LegEmphasis(Vector3 start, Vector3 end, float radius, float startTime, float duration,
            float lead, out bool intercept)
        {
            Vector3 motion = end - start;
            float closestFraction = Mathf.Clamp01(-Vector3.Dot(start, motion) / Mathf.Max(.0001f, motion.sqrMagnitude));
            float miss = (start + motion * closestFraction).magnitude - radius;
            intercept = Sweep(start, end, radius, out float hitFraction);
            float arrival = startTime + duration * (intercept ? hitFraction : closestFraction);
            float urgency = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, lead, arrival));

            // A wide miss keeps only the subdued proximity cue. Grazing paths ease out of emphasis.
            float alignment = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, 12f, miss));
            float missLimit = 1f - .78f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 5f, miss));
            return urgency * alignment * missLimit;
        }

        internal static bool Sweep(Vector3 from, Vector3 to, float radius, out float fraction)
        {
            fraction = 0f;
            float outside = from.sqrMagnitude - radius * radius;
            if (outside <= 0f)
                return true;
            Vector3 motion = to - from;
            float length = motion.sqrMagnitude;
            float approach = Vector3.Dot(from, motion);
            float discriminant = approach * approach - length * outside;
            if (length <= .00001f || approach >= 0f || discriminant < 0f)
                return false;
            fraction = (-approach - Mathf.Sqrt(discriminant)) / length;
            return fraction <= 1f;
        }
    }
}
