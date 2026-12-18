using UnityEngine;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class BlackshoreTr7
    {
        private static readonly Color Cobalt = new(.065f, .34f, .69f);
        private readonly Material shell = Surface("Ivory composite", new Color(.89f, .88f, .78f), .27f);
        private readonly Material belly = Surface("Midnight blue underbody", new Color(.045f, .077f, .14f));
        private readonly Material glass = Surface("Smoked canopy glazing", new Color(.055f, .115f, .15f), .78f);
        private readonly Material metal = Surface("Brushed rotor metal", new Color(.26f, .32f, .36f), .37f);
        private readonly Material bright = Surface("Coolant and running lights", new Color(.34f, .86f, .85f), .35f);
        private readonly Material decal;
        private readonly Material stencil;
        private readonly Material deckPaint;
        private readonly Material podIvory;
        private readonly Material seal = Surface("Charcoal panel seals", new Color(.082f, .10f, .125f), .18f);
        private readonly Material trim = Surface("Bright machined alloy", new Color(.61f, .68f, .71f), .63f);
        private readonly Material hotMetal = Surface("Dark exhaust nickel", new Color(.19f, .19f, .21f), .54f);
        private readonly Material[] podPaint = new Material[ArcadeRace.Names.Length];
        private readonly Material[] livery = new Material[ArcadeRace.Names.Length];

        internal BlackshoreTr7()
        {
            bright.SetColor("_EmissionColor", new Color(.22f, .75f, .74f));
            decal = Surface("TR-7 markings from turnaround", Color.white, .12f);
            decal.mainTexture = Resources.Load<Texture2D>("TR7Turnaround");
            stencil = new Material(decal) { name = "Turnaround 07 white stencil" };
            stencil.SetFloat("_WhiteStencil", 1f);

            deckPaint = new Material(shell) { name = "TR-7 access panels and fasteners", mainTexture = Resources.Load<Texture2D>("TR7CenterDeck") };
            Texture pods = Resources.Load<Texture2D>("TR7RotorPods");
            podIvory = new Material(shell) { name = "Ivory pod panels and cooling slots", mainTexture = pods };

            livery[0] = Surface("TR-7 number 07 cobalt", Cobalt, .26f);
            for (int i = 1; i < livery.Length; i++)
                livery[i] = Surface("Rival racing stripe", ArcadeRace.Colors[i] * .8f, .23f);
            for (int i = 0; i < livery.Length; i++)
                podPaint[i] = new Material(livery[i]) { name = "Painted rotor pod access panels", mainTexture = pods };
        }

        internal Transform Create(Transform parent, int rival, bool wing = false)
        {
            Transform model = Group(wing ? "WC-9 Wing Courier" : rival == 0 ? "TR-7 Survey Racer" : ArcadeRace.Names[rival], parent);
            Material stripe = livery[rival];
            CreateFuselage(model, stripe, rival == 0 && !wing);
            CreateCanopy(CraftBreakup.Section(model, "canopy"));
            for (int side = -1; side <= 1; side += 2)
            {
                string sideName = side < 0 ? "left" : "right";
                Transform pod = CraftBreakup.Section(model, sideName + " rotor pod", wing: true);
                CreatePod(pod, side, stripe, podPaint[rival], rival == 0);
                CreateSideHardware(pod, side);
                CreateTail(CraftBreakup.Section(model, sideName + " tail vane"), side, stripe, rival == 0);
                if (wing)
                    CreateCourierWing(pod, side, stripe);
            }

            CreateRearDrive(CraftBreakup.Section(model, "rear drive"), stripe);
            OutlineVehicle.Mark(model);
            return model;
        }

        private void CreateCourierWing(Transform parent, int side, Material paint)
        {
            var wing = new TitanMesh();
            Vector3 root = new(side * 1.5f, .13f, 1.75f);
            Vector3 tip = new(side * 6.8f, .33f, -2.5f);
            Vector3 tipTrail = new(side * 6.6f, .29f, -3.65f);
            Vector3 trail = new(side * 1.5f, .02f, -3.55f);
            Vector3 keel = Vector3.down * .29f;
            wing.Face(root, tip, tipTrail, trail, Vector3.up);
            wing.Face(root + keel, trail + keel, tipTrail + keel, tip + keel, Vector3.down);
            wing.Face(root, root + keel, tip + keel, tip, Vector3.forward);
            wing.Face(trail, tipTrail, tipTrail + keel, trail + keel, Vector3.back);
            Model("Courier swept wing", parent, wing.Build("WC-9 swept lift surface"), paint);
            Block("Courier wingtip light", parent, tipTrail, new Vector3(.21f, .21f, .48f), bright);
        }

        private void CreateFuselage(Transform model, Material stripe, bool showMarkings)
        {
            float[] z = { -4.12f, -3.43f, -.65f, 1.78f, 3.68f, 5.04f };
            float[] width = { 1.05f, 1.39f, 1.52f, 1.30f, .93f, .61f };
            float[] top = { .36f, .43f, .44f, .45f, .19f, -.02f };
            var deck = new TitanMesh();
            var chines = new TitanMesh();
            var underside = new TitanMesh();

            for (int i = 0; i < z.Length - 1; i++)
            {
                int next = i + 1;
                Vector3 left = new(-width[i] * .78f, top[i], z[i]);
                Vector3 right = new(width[i] * .78f, top[i], z[i]);
                Vector3 nextRight = new(width[next] * .78f, top[next], z[next]);
                Vector3 nextLeft = new(-width[next] * .78f, top[next], z[next]);
                deck.Face(left, right, nextRight, nextLeft, Vector3.up, DeckUv(left), DeckUv(right), DeckUv(nextRight), DeckUv(nextLeft));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 normal = Vector3.right * side;
                    Vector3 a = new(width[i] * .78f * side, top[i], z[i]);
                    Vector3 b = new(width[i] * side, top[i] - .22f, z[i]);
                    Vector3 c = new(width[next] * side, top[next] - .22f, z[next]);
                    Vector3 d = new(width[next] * .78f * side, top[next], z[next]);
                    chines.Face(a, b, c, d, normal + Vector3.up * .5f);
                    if (showMarkings && z[i] <= -.24f && z[next] >= .92f)
                    {
                        Vector3 offset = (normal + Vector3.up * .5f).normalized * .015f;
                        Vector3 BadgePoint(float across, float along) =>
                            FacePoint(a, b, c, d, across, Mathf.InverseLerp(z[i], z[next], along)) + offset;
                        Marking("TR-7 and blue roundel", model, BadgePoint(.88f, .92f), BadgePoint(.88f, -.24f),
                            BadgePoint(.13f, -.24f), BadgePoint(.13f, .92f), normal, 213, 326, 304, 354);
                    }
                    underside.Face(b, new Vector3(width[i] * .82f * side, -.55f, z[i]),
                        new Vector3(width[next] * .82f * side, -.55f, z[next]), c, normal);
                }
                underside.Face(new Vector3(-width[i] * .82f, -.55f, z[i]), new Vector3(width[i] * .82f, -.55f, z[i]),
                    new Vector3(width[next] * .82f, -.55f, z[next]), new Vector3(-width[next] * .82f, -.55f, z[next]), Vector3.down);
            }

            for (int i = 0; i < z.Length; i += z.Length - 1)
                underside.Face(new Vector3(-width[i] * .82f, -.55f, z[i]), new Vector3(width[i] * .82f, -.55f, z[i]),
                    new Vector3(width[i] * .78f, top[i], z[i]), new Vector3(-width[i] * .78f, top[i], z[i]),
                    i == 0 ? Vector3.back : Vector3.forward);

            Model("Center deck", model, deck.Build("TR-7 deck"), deckPaint);
            Model("Blue swept chines", model, chines.Build("TR-7 chines", smooth: true), stripe);
            Model("Navy pressure hull", model, underside.Build("TR-7 underside", smooth: true), belly);
            for (int side = -1; side <= 1; side += 2)
            {
                Block("Recessed nose lamp housing", model, new Vector3(.35f * side, -.33f, 5.038f), new Vector3(.34f, .25f, .16f), seal);
                Block("Nose running light", model, new Vector3(.35f * side, -.33f, 5.13f), new Vector3(.23f, .105f, .035f), bright);
            }
            Block("Nose intake recess", model, new Vector3(0f, -.16f, 5.06f), new Vector3(.32f, .105f, .13f), seal);
        }

        private void CreateCanopy(Transform model)
        {
            const int across = 12;
            float[] z = { -1.81f, -1.50f, -.99f, -.44f, .32f, 1.03f, 1.48f, 1.99f, 2.43f, 2.70f };
            float[] width = { .77f, .79f, .78f, .75f, .74f, .73f, .72f, .69f, .66f, .63f };
            float[] height = { .46f, .69f, 1.01f, 1.16f, 1.22f, 1.18f, 1.09f, .91f, .66f, .47f };
            const float sill = .43f;

            Vector3 Point(int ring, int side)
            {
                float angle = Mathf.Lerp(-Mathf.PI * .5f, Mathf.PI * .5f, (float)side / across);
                return new Vector3(Mathf.Sin(angle) * width[ring], sill + Mathf.Cos(angle) * (height[ring] - sill), z[ring]);
            }

            var glassMesh = new TitanMesh();
            var frame = new TitanMesh();
            for (int ring = 0; ring < z.Length - 1; ring++)
            {
                for (int side = 0; side < across; side++)
                {
                    Vector3 a = Point(ring, side);
                    Vector3 b = Point(ring + 1, side);
                    Vector3 c = Point(ring + 1, side + 1);
                    Vector3 d = Point(ring, side + 1);
                    Vector3 outward = new((a.x + d.x) * .5f, .8f, 0f);
                    bool rail = side == 0 || side == across - 1;
                    var surface = rail ? frame : glassMesh;
                    surface.Face(a, b, c, d, outward);

                    if (!rail)
                    {
                        Vector3 offset = outward.normalized * .014f;
                        if (ring == 2 || ring == 6)
                            frame.Face(Vector3.Lerp(a, b, .78f) + offset, b + offset, c + offset,
                                Vector3.Lerp(d, c, .78f) + offset, outward);

                        if (side == 3 || side == 8)
                            frame.Face(a + offset, b + offset, Vector3.Lerp(b, c, .16f) + offset,
                                Vector3.Lerp(a, d, .16f) + offset, outward);
                    }
                }
            }

            Model("Rounded canopy glazing", model, glassMesh.Build("TR-7 lofted canopy", smooth: true), glass);
            Model("Ivory canopy rails", model, frame.Build("TR-7 canopy frame", smooth: true), shell);
        }

        private void CreatePod(Transform model, int side, Material stripe, Material paintedPanels, bool number)
        {
            Vector2[] outline =
            {
                new(1.03f, 5.16f), new(1.72f, 5.16f), new(2.67f, 2.26f), new(3.62f, .60f),
                new(3.38f, -.28f), new(4.13f, -.90f), new(4.21f, -2.81f), new(3.13f, -4.14f),
                new(1.59f, -4.23f), new(1.20f, -2.63f), new(1.33f, -.19f), new(1.05f, 2.62f)
            };
            Vector2[] plan = RoundPlan(outline);
            Vector3 hub = new(2.72f * side, .40f, -1.77f);
            var deck = new TitanMesh();
            var finish = new TitanMesh();
            var hull = new TitanMesh();
            var duct = new TitanMesh();
            Vector3[] inside = new Vector3[plan.Length];
            Vector3[] outside = new Vector3[plan.Length];
            for (int i = 0; i < plan.Length; i++)
            {
                Vector3 edge = new(plan[i].x * side, plan[i].y > 3f ? .05f : .27f, plan[i].y);
                outside[i] = edge;
                Vector3 radial = edge - hub;
                radial.y = 0f;
                inside[i] = hub + radial.normalized * 1.13f;
            }

            for (int i = 0; i < plan.Length; i++)
            {
                int j = (i + 1) % plan.Length;
                Vector3 a = outside[i];
                Vector3 b = outside[j];
                Vector3 insetA = Vector3.Lerp(a, hub, .065f) - Vector3.up * .65f;
                Vector3 insetB = Vector3.Lerp(b, hub, .065f) - Vector3.up * .65f;
                Vector3 outerNormal = (a + b) * .5f - hub;
                hull.Face(a, b, insetB, insetA, outerNormal);
                hull.Triangle(insetA, insetB, hub - Vector3.up * .86f, Vector3.down);
                int panel = i / 2;
                TitanMesh facet = panel is 0 or 1 or 2 or 6 or 7 or 8 ? finish : deck;
                facet.Face(a, b, inside[j], inside[i], Vector3.up,
                    PodUv(a), PodUv(b), PodUv(inside[j]), PodUv(inside[i]));

                Vector3 inA = inside[i];
                Vector3 inB = inside[j];
                Vector3 lipA = hub + (inA - hub) * .90f + Vector3.up * .015f;
                Vector3 lipB = hub + (inB - hub) * .90f + Vector3.up * .015f;
                duct.Face(inA, inB, lipB, lipA, Vector3.up);
                hull.Face(lipA, lipB, lipB - Vector3.up * .31f, lipA - Vector3.up * .31f, hub - (lipA + lipB) * .5f);
            }

            Model("Composite wing root", model, deck.Build("TR-7 wing deck", smooth: true), podIvory);
            Model("Painted wing panels", model, finish.Build("TR-7 wing livery", smooth: true), paintedPanels);
            Model("Wing lower shell", model, hull.Build("TR-7 wing hull", smooth: true), belly);
            Model("Fan inlet lip", model, duct.Build("TR-7 inlet ring", smooth: true), metal);
            Disc("Deep rotor duct", model, hub - Vector3.up * .31f, Vector3.right, Vector3.forward, Vector3.up, 1.06f, belly, 40);
            RingBevel("Machined duct rim", model, hub + Vector3.up * .045f, Vector3.right, Vector3.forward, Vector3.up,
                1.025f, 1.145f, .075f, trim, 40);
            Annulus("Rotor rim gasket", model, hub + Vector3.up * .056f, Vector3.right, Vector3.forward,
                Vector3.up, 1.126f, 1.161f, seal, 40);
            RingFasteners("Duct mounting bolts", model, hub + Vector3.up * .067f, Vector3.right, Vector3.forward, Vector3.up, 1.102f, 12, .026f);
            BuildRotor(model, hub - Vector3.up * .21f, stripe);
            if (number)
            {
                float left = side < 0 ? -2.73f : 2.25f;
                float right = side < 0 ? -2.25f : 2.73f;
                Vector3 NumberPoint(float x, float z) =>
                    DeckSurfacePoint(x, z, outside[15], outside[16], inside[16], inside[15]) + Vector3.up * .013f;
                Marking("Deck number 07", model, NumberPoint(left, -3.95f), NumberPoint(right, -3.95f),
                    NumberPoint(right, -3.55f), NumberPoint(left, -3.55f), Vector3.up, 483, 270, 528, 304, whiteNumber: true);
            }
        }

        private static Vector2[] RoundPlan(Vector2[] outline)
        {
            var plan = new Vector2[outline.Length * 2];
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 corner = outline[i];
                plan[i * 2] = Vector2.Lerp(corner, outline[(i + outline.Length - 1) % outline.Length], .19f);
                plan[i * 2 + 1] = Vector2.Lerp(corner, outline[(i + 1) % outline.Length], .19f);
            }
            return plan;
        }

        private void BuildRotor(Transform model, Vector3 center, Material stripe)
        {
            Transform rotor = Group("Rotor assembly", model);
            rotor.localPosition = center;
            var bladeMesh = new TitanMesh();
            var leadingEdges = new TitanMesh();
            for (int blade = 0; blade < 11; blade++)
            {
                Quaternion turn = Quaternion.Euler(0f, blade * (360f / 11f), 0f);
                Vector3 root = turn * new Vector3(.13f, .085f, .22f);
                Vector3 tip = turn * new Vector3(.04f, .02f, .96f);
                Vector3 trailingTip = turn * new Vector3(-.19f, -.035f, .91f);
                Vector3 trailingRoot = turn * new Vector3(-.025f, .02f, .25f);
                bladeMesh.Face(root, tip, trailingTip, trailingRoot, Vector3.up);
                bladeMesh.Face(root, trailingRoot, trailingTip, tip, Vector3.down);
                Vector3 offset = Vector3.up * .008f;
                leadingEdges.Face(root + offset, tip + offset, Vector3.Lerp(tip, trailingTip, .20f) + offset,
                    Vector3.Lerp(root, trailingRoot, .20f) + offset, Vector3.up);
            }

            Model("Eleven swept fan blades", rotor, bladeMesh.Build("TR-7 fan blades"), metal);
            Model("Bright blade leading edges", rotor, leadingEdges.Build("TR-7 leading edges"), trim);
            RingBevel("Rotor hub rim", rotor, Vector3.up * .092f, Vector3.right, Vector3.forward, Vector3.up,
                .145f, .245f, .05f, trim, 24);
            Disc("Painted rotor hub", rotor, Vector3.up * .095f, Vector3.right, Vector3.forward, Vector3.up, .147f, stripe, 24);
            Disc("Hub axle seal", rotor, Vector3.up * .103f, Vector3.right, Vector3.forward, Vector3.up, .05f, seal, 16);
            Tr7RotorSpin spin = rotor.gameObject.AddComponent<Tr7RotorSpin>();
            spin.Direction = center.x < 0f ? 1f : -1f;
        }

        private void CreateTail(Transform model, int side, Material material, bool number)
        {
            Vector3 a = new(1.31f * side, .23f, -2.97f);
            Vector3 b = new(1.85f * side, 1.82f, -4.00f);
            Vector3 c = new(1.84f * side, 1.76f, -4.63f);
            Vector3 d = new(1.47f * side, .25f, -4.55f);
            Vector3 normal = Vector3.right * side;
            Vector3 thickness = normal * .13f;
            var fin = new TitanMesh();
            fin.Face(a, b, c, d, -normal);
            fin.Face(a + thickness, b + thickness, c + thickness, d + thickness, normal);
            fin.Face(a, b, b + thickness, a + thickness, Vector3.forward);
            fin.Face(b, c, c + thickness, b + thickness, Vector3.up);
            fin.Face(c, d, d + thickness, c + thickness, Vector3.back);
            Model("Canted tail vane", model, fin.Build("TR-7 tail vane"), material);
            var tip = new TitanMesh();
            Vector3 outer = normal * .133f;
            tip.Face(Vector3.Lerp(a, b, .91f) + outer, b + outer, c + outer, Vector3.Lerp(d, c, .91f) + outer, normal);
            tip.Face(Vector3.Lerp(a, b, .91f) - normal * .003f, b - normal * .003f,
                c - normal * .003f, Vector3.Lerp(d, c, .91f) - normal * .003f, -normal);
            Model("Ivory vane tip markings", model, tip.Build("TR-7 vane tip trim"), shell);
            if (!number)
                return;

            Vector3 offset = normal * .142f;
            Vector3 lowerFront = Vector3.Lerp(a, b, .44f) + offset + Vector3.back * .34f;
            Vector3 lowerRear = Vector3.Lerp(d, c, .44f) + offset + Vector3.forward * .09f;
            Vector3 upperRear = Vector3.Lerp(d, c, .86f) + offset + Vector3.forward * .11f;
            Vector3 upperFront = Vector3.Lerp(a, b, .86f) + offset + Vector3.back * .13f;
            Marking("Number 07", model, lowerFront, lowerRear, upperRear, upperFront, normal, 483, 270, 528, 304, whiteNumber: true);
        }

        // Sample the same two triangles used by TitanMesh.Face so the markings follow the skin.
        private static Vector3 FacePoint(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u, float v) =>
            u >= v ? a + (b - a) * u + (c - b) * v : a + (d - a) * v + (c - d) * u;

        private static Vector3 DeckSurfacePoint(float x, float z, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 point = new(x, a.y, z);
            Vector3 diagonal = c - a;
            bool firstTriangle = Vector3.Cross(diagonal, point - a).y * Vector3.Cross(diagonal, b - a).y >= 0f;
            Vector3 normal = Vector3.Cross(diagonal, (firstTriangle ? b : d) - a);
            point.y -= Vector3.Dot(normal, point - a) / normal.y;
            return point;
        }

        private void Marking(string name, Transform model, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector3 normal, float left, float top, float right, float bottom, bool whiteNumber = false)
        {
            var panel = new TitanMesh();
            bool flip = normal.x > 0f;
            float start = flip ? right : left;
            float end = flip ? left : right;
            panel.Face(a, b, c, d, normal, Atlas(start, bottom), Atlas(end, bottom), Atlas(end, top), Atlas(start, top));
            Model(name, model, panel.Build(name), whiteNumber ? stencil : decal);
        }

        private static Vector2 DeckUv(Vector3 p) => new(.5f + p.x / 2.45f, Mathf.InverseLerp(-4.12f, 5.04f, p.z));
        private static Vector2 PodUv(Vector3 p) => new(Mathf.InverseLerp(.94f, 4.27f, Mathf.Abs(p.x)),
            Mathf.InverseLerp(-4.25f, 5.18f, p.z));

        private void CreateSideHardware(Transform model, int side)
        {
            Vector3 cooler = new(side * 3.17f, -.08f, -3.71f);
            Block("Rear pod cooling grille surround", model, cooler, new Vector3(.68f, .25f, .14f), seal);
            for (int rib = -2; rib <= 2; rib++)
                Block("Rear pod cooling slat", model, cooler + new Vector3(rib * .103f, 0f, -.08f),
                    new Vector3(.025f, .15f, .05f), trim);

            Vector3 lower = new(side * 2.35f, -.50f, 1.25f);
            Block("Underside service hatch", model, lower, new Vector3(.68f, .085f, 1.22f), seal);
            Block("Underside hatch plate", model, lower + Vector3.down * .053f, new Vector3(.56f, .043f, 1.08f), metal);
            Vector3 tip = new(side * 1.47f, -.11f, 5.10f);
            Block("Pod tip lamp casing", model, tip, new Vector3(.22f, .14f, .17f), seal);
            Block("Pod tip navigation lamp", model, tip + Vector3.forward * .089f, new Vector3(.13f, .075f, .03f), bright);
        }

        private void CreateRearDrive(Transform model, Material paint)
        {
            Vector3 drive = new(0f, -.06f, -4.22f);
            R47ShuttleArt.ChamferedBox("Raised rear drive cowling", model, new Vector3(0f, .45f, -3.62f),
                new Vector3(1.76f, .79f, 1.02f), .13f, paint);
            RingBevel("Octagonal drive housing", model, drive, Vector3.right, Vector3.up,
                Vector3.back, .61f, .94f, .23f, hotMetal, 8);
            RingBevel("Machined exhaust flange", model, drive + Vector3.back * .066f, Vector3.right, Vector3.up,
                Vector3.back, .52f, .79f, .096f, trim, 8);
            Annulus("Painted exhaust collar", model, drive + Vector3.back * .084f, Vector3.right, Vector3.up,
                Vector3.back, .46f, .57f, paint, 8);
            RingBevel("Inconel exhaust throat", model, drive + Vector3.back * .051f, Vector3.right, Vector3.up,
                Vector3.back, .35f, .46f, .18f, hotMetal, 16);
            Disc("Recessed drive chamber", model, drive + Vector3.forward * .035f, Vector3.right, Vector3.up,
                Vector3.back, .44f, seal, 24);
            Annulus("Recessed turbine scroll", model, drive + Vector3.forward * .025f, Vector3.right, Vector3.up,
                Vector3.back, .19f, .31f, metal, 20);
            RingFasteners("Octagonal drive fasteners", model, drive + Vector3.back * .095f, Vector3.right,
                Vector3.up, Vector3.back, .69f, 8, .033f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 grille = new(side * .53f, .69f, -4.11f);
                Block("Aft cooling grille recess", model, grille, new Vector3(.40f, .43f, .16f), seal);
                for (int row = -1; row <= 1; row++)
                    Block("Aft grille slat", model, grille + new Vector3(0f, row * .096f, -.09f),
                        new Vector3(.31f, .029f, .041f), metal);
            }
        }

        private static void RingBevel(string name, Transform parent, Vector3 front, Vector3 right, Vector3 up,
            Vector3 normal, float inner, float outer, float depth, Material material, int sides)
        {
            var mesh = new TitanMesh();
            Vector3 rear = front - normal * depth;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Radial(i, sides, right, up);
                Vector3 b = Radial(i + 1, sides, right, up);
                mesh.Face(front + a * inner, front + a * outer, front + b * outer, front + b * inner, normal);
                mesh.Face(front + a * outer, rear + a * (outer + .035f), rear + b * (outer + .035f), front + b * outer, a + b);
                mesh.Face(front + a * inner, front + b * inner, rear + b * (inner - .035f), rear + a * (inner - .035f), -(a + b));
            }

            Model(name, parent, mesh.Build(name, smooth: sides > 8), material);
        }

        private void RingFasteners(string name, Transform parent, Vector3 center, Vector3 right, Vector3 up,
            Vector3 normal, float radius, int count, float size)
        {
            var mesh = new TitanMesh();
            for (int i = 0; i < count; i++)
            {
                Vector3 bolt = center + Radial(i, count, right, up) * radius;
                for (int flat = 0; flat < 6; flat++)
                    mesh.Triangle(bolt, bolt + Radial(flat, 6, right, up) * size,
                        bolt + Radial(flat + 1, 6, right, up) * size, normal);
            }

            Model(name, parent, mesh.Build(name), trim);
        }

        private static Vector2 Atlas(float x, float y) => new(x / 1672f, 1f - y / 941f);

        private static void Disc(string name, Transform model, Vector3 center, Vector3 right, Vector3 up,
            Vector3 normal, float radius, Material material, int sides)
        {
            var mesh = new TitanMesh();
            for (int i = 0; i < sides; i++)
                mesh.Triangle(center, center + Radial(i, sides, right, up) * radius,
                    center + Radial(i + 1, sides, right, up) * radius, normal);
            Model(name, model, mesh.Build(name), material);
        }

        private static void Annulus(string name, Transform model, Vector3 center, Vector3 right, Vector3 up,
            Vector3 normal, float inner, float outer, Material material, int sides)
        {
            var mesh = new TitanMesh();
            for (int i = 0; i < sides; i++)
            {
                Vector3 first = Radial(i, sides, right, up);
                Vector3 second = Radial(i + 1, sides, right, up);
                mesh.Face(center + first * inner, center + first * outer,
                    center + second * outer, center + second * inner, normal);
            }
            Model(name, model, mesh.Build(name), material);
        }

        private static Vector3 Radial(int index, int sides, Vector3 right, Vector3 up)
        {
            float angle = index * Mathf.PI * 2f / sides;
            return right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
        }
    }

    internal sealed class Tr7RotorSpin : MonoBehaviour
    {
        internal float Direction { get; set; }
        private void Update() => transform.Rotate(0f, Direction * 1620f * Time.deltaTime, 0f, Space.Self);
    }
}
