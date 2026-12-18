using UnityEngine;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class R47ShuttleArt
    {
        private readonly Material ivory = Surface("R-47 warm ivory hull", new Color(.90f, .83f, .69f), .29f);
        private readonly Material graphite = Surface("R-47 graphite framework", new Color(.105f, .115f, .145f), .25f);
        private readonly Material brightMetal = Surface("R-47 engine alloy", new Color(.31f, .32f, .35f), .48f);
        private readonly Material bronze = Surface("R-47 hot engine alloy", new Color(.70f, .30f, .085f), .42f);
        private readonly Material glazing = Surface("R-47 blue cockpit glass", new Color(.085f, .145f, .22f), .78f);
        private readonly Material lights = Surface("R-47 amber running lights", new Color(.83f, .48f, .09f), .24f);
        private readonly Material decal;
        private readonly Material inspectionCover;
        private readonly Material[] cargoCover = new Material[ArcadeRace.Names.Length];
        private readonly Material tugPaint = Surface("R-61 industrial ochre", new Color(.89f, .62f, .11f), .20f);
        private readonly Material tugTank = Surface("R-61 slate pressure vessel", new Color(.22f, .36f, .39f), .31f);
        private readonly Material tugMarkings = Surface("R-61 hazard striped registry plate", Color.white, .12f);
        private readonly Material tugCargoCover;
        private readonly Material nozzleLip = Surface("R-47 machined nozzle rim", new Color(.55f, .57f, .59f), .50f);
        private readonly Material injector = Surface("R-47 nickel injector ribs", new Color(.57f, .31f, .10f), .48f);
        private readonly Material[] paint = new Material[ArcadeRace.Names.Length];

        internal R47ShuttleArt(SaturnLighting lighting)
        {
            lights.SetColor("_EmissionColor", new Color(.60f, .32f, .054f));
            decal = Surface("R-47 markings from the turnaround", Color.white, .13f);
            decal.mainTexture = Resources.Load<Texture2D>("R47Turnaround");
            decal.SetFloat("_DarkStencil", 1f);
            inspectionCover = Surface("R-47 riveted inspection cover", ivory.color, .24f);
            inspectionCover.mainTexture = Resources.Load<Texture2D>("R47InspectionCover");
            Texture cargoTexture = Resources.Load<Texture2D>("R47CargoCover");
            paint[0] = Surface("R-47 safety orange", new Color(.95f, .36f, .075f), .29f);
            for (int i = 1; i < paint.Length; i++)
                paint[i] = Surface("Rival hull paint", ArcadeRace.Colors[i] * .86f, .28f);
            foreach (Material part in new[] { ivory, graphite, brightMetal, bronze, glazing, lights, decal, inspectionCover, nozzleLip, injector })
                lighting.Illuminate(part);
            for (int i = 0; i < paint.Length; i++)
            {
                lighting.Illuminate(paint[i]);
                Material lid = Surface("R-47 riveted cargo cover and livery", ivory.color, .23f);
                lid.mainTexture = cargoTexture;
                lid.SetFloat("_CargoStripe", 1f);
                lid.SetColor("_CargoColor", paint[i].color);
                lighting.Illuminate(lid);
                cargoCover[i] = lid;
            }

            tugMarkings.mainTexture = Resources.Load<Texture2D>("R61Markings");
            lighting.Illuminate(tugMarkings);
            lighting.Illuminate(tugPaint);
            lighting.Illuminate(tugTank);
            tugCargoCover = new Material(cargoCover[0]) { name = "R-61 ochre cargo cover", color = tugTank.color };
            tugCargoCover.SetColor("_CargoColor", tugPaint.color);
        }

        internal Transform Create(Transform parent, int rival, bool tug = false)
        {
            Transform shuttle = Group(tug ? "R-61 Ring Tug" : rival == 0 ? "R-47 Inspection Shuttle" : ArcadeRace.Names[rival], parent);
            Material stripe = tug ? tugPaint : paint[rival];
            CreatePressureHull(shuttle, stripe, rival == 0 && !tug);
            CreateCanopy(CraftBreakup.Section(shuttle, "canopy"), rival == 0 && !tug);
            CreatePayloadDeck(CraftBreakup.Section(shuttle, "payload panels"), stripe, tug ? tugCargoCover : cargoCover[rival], rival == 0 && !tug, showSidePanels: !tug);
            CreateKeel(shuttle);
            ChamferedBox("Rear engine cradle", shuttle, new Vector3(0f, -.15f, -4.07f),
                new Vector3(4.32f, 1.56f, 1.26f), .19f, graphite);
            ChamferedBox("Rear service panel", shuttle, new Vector3(0f, -.09f, -5.00f),
                new Vector3(1.08f, 1.27f, .55f), .11f, ivory);
            Block("Rear amber locator gasket", shuttle, new Vector3(0f, .23f, -5.288f), new Vector3(.73f, .21f, .12f), graphite);
            Block("Rear amber locator", shuttle, new Vector3(0f, .23f, -5.355f), new Vector3(.51f, .096f, .032f), lights);
            for (int slot = -2; slot <= 2; slot++)
                Block("Rear equipment grille", shuttle, new Vector3(slot * .108f, -.27f, -5.29f),
                    new Vector3(.05f, .32f, .03f), graphite);
            for (int side = -1; side <= 1; side += 2)
            {
                string sideName = side < 0 ? "left" : "right";
                CreateEngine(CraftBreakup.Section(shuttle, sideName + " engine"), side, stripe);
                CreateFrame(CraftBreakup.Section(shuttle, sideName + " frame"), side, stripe);
                if (tug)
                    CreateTugTank(CraftBreakup.Section(shuttle, sideName + " tug tank"), side);
            }

            ChamferedBox("Navigation mast base", shuttle, new Vector3(.82f, 1.47f, 2.24f),
                new Vector3(.18f, .105f, .22f), .026f, graphite);
            Block("Short navigation mast", shuttle, new Vector3(.82f, 1.74f, 2.24f),
                new Vector3(.065f, .80f, .070f), graphite);
            Block("Navigation locator", shuttle, new Vector3(.82f, 2.15f, 2.24f),
                new Vector3(.11f, .10f, .11f), lights);
            if (tug)
                CreateTugFittings(shuttle);
            OutlineVehicle.Mark(shuttle);
            return shuttle;
        }

        private void CreateTugTank(Transform shuttle, int side)
        {
            Vector3 axis = new(side * 2.24f, .13f, 0f);
            float[] z = { -3.69f, -3.39f, -3.03f, -2.76f, -1.04f, -.77f, .23f, .62f };
            float[] radius = { .51f, .78f, .80f, .80f, .80f, .80f, .78f, .50f };
            var shell = new TitanMesh();
            var bands = new TitanMesh();
            var ends = new TitanMesh();
            const int segments = 28;
            for (int i = 0; i < segments; i++)
            {
                Vector3 a = Radial(i, segments);
                Vector3 b = Radial(i + 1, segments);
                for (int row = 0; row < z.Length - 1; row++)
                {
                    TitanMesh skin = row is 2 or 4 ? bands : shell;
                    Vector3 from = axis + Vector3.forward * z[row];
                    Vector3 to = axis + Vector3.forward * z[row + 1];
                    skin.Face(from + a * radius[row], from + b * radius[row], to + b * radius[row + 1],
                        to + a * radius[row + 1], a + b);
                }

                Vector3 fore = axis + Vector3.forward * z[^1];
                Vector3 aft = axis + Vector3.forward * z[0];
                ends.Triangle(fore, fore + a * radius[^1], fore + b * radius[^1], Vector3.forward);
                ends.Triangle(aft, aft + a * radius[0], aft + b * radius[0], Vector3.back);
            }

            Model("Cylindrical propellant vessel", shuttle, shell.Build("R-61 pressure tank shell", smooth: true), tugTank);
            Model("Ochre tank restraint bands", shuttle, bands.Build("R-61 tank bands", smooth: true), tugPaint);
            Model("Tank end plates", shuttle, ends.Build("R-61 pressure tank bulkheads"), brightMetal);

            Vector3 clamp = new(side * 2.89f, .58f, -2.45f);
            ChamferedBox("External tank service manifold", shuttle, clamp, new Vector3(.34f, .30f, .53f), .05f, graphite);
            for (int pin = -1; pin <= 1; pin++)
                Block("Manifold coupling", shuttle, clamp + new Vector3(side * .20f, 0f, pin * .145f),
                    new Vector3(.11f, .105f, .094f), brightMetal);

            Vector3 guardFront = new(side * 3.04f, -.45f, .64f);
            Vector3 guardBack = new(side * 3.04f, -.45f, -3.64f);
            BeamOnDeck("Tank protection rail", shuttle, guardFront, guardBack, .23f, graphite);
            BeamOnDeck("Forward guard outrigger", shuttle, guardFront, new Vector3(side * 1.95f, -.43f, .99f), .26f, tugPaint);
            BeamOnDeck("Rear guard outrigger", shuttle, guardBack, new Vector3(side * 1.97f, -.41f, -4.02f), .26f, tugPaint);

            Block("Upper jet mounting boss", shuttle, new Vector3(side * 2.24f, .94f, .23f),
                new Vector3(.42f, .18f, .42f), graphite);
            Block("Lower jet mounting boss", shuttle, new Vector3(side * 2.24f, -.70f, -1.32f),
                new Vector3(.40f, .20f, .40f), graphite);
            ChamferedBox("Outboard strafe socket support", shuttle, new Vector3(side * 2.16f, .02f, 1.68f),
                new Vector3(.59f, .42f, .63f), .10f, tugPaint);
        }

        private void CreateTugFittings(Transform shuttle)
        {
            var badge = new TitanMesh();
            const float y = 1.367f;
            badge.Face(new Vector3(-1.08f, y, -2.80f), new Vector3(.28f, y, -2.80f),
                new Vector3(.28f, y, -2.12f), new Vector3(-1.08f, y, -2.12f), Vector3.up);
            Block("Registry panel mount", shuttle, new Vector3(-.40f, 1.327f, -2.46f),
                new Vector3(1.43f, .057f, .74f), graphite);
            Model("R-61 ring service registry and hazard markings", shuttle, badge.Build("R-61 registry face"), tugMarkings);
            Block("Tow-gear crosshead", shuttle, new Vector3(0f, -.65f, -5.42f), new Vector3(1.05f, .26f, .18f), graphite);
            for (int side = -1; side <= 1; side += 2)
            {
                ChamferedBox("Tow-gear clevis", shuttle, new Vector3(side * .37f, -.73f, -5.61f),
                    new Vector3(.21f, .33f, .45f), .065f, tugPaint);
            }
            Block("Retrieval pin", shuttle, new Vector3(0f, -.76f, -5.78f), new Vector3(.76f, .13f, .13f), brightMetal);
        }

        private void CreatePressureHull(Transform shuttle, Material stripe, bool player)
        {
            float[] z = { -4.66f, -3.72f, -2.31f, .63f, 2.11f, 3.52f, 4.58f, 5.29f };
            float[] w = { 1.26f, 1.40f, 1.48f, 1.35f, 1.39f, 1.21f, .83f, .46f };
            float[] top = { .50f, .77f, .83f, .84f, .95f, .70f, .38f, .08f };
            var deck = new TitanMesh();
            var orange = new TitanMesh();
            var baseHull = new TitanMesh();
            var identifiers = new TitanMesh();

            Vector3[] Ring(int i)
            {
                float bottom = i == z.Length - 1 ? -.28f : -.77f;
                return new Vector3[]
                {
                    new(-w[i] * .71f, top[i], z[i]), new(w[i] * .71f, top[i], z[i]),
                    new(w[i], top[i] - .24f, z[i]), new(w[i] * .96f, bottom + .17f, z[i]),
                    new(w[i] * .72f, bottom, z[i]), new(-w[i] * .72f, bottom, z[i]),
                    new(-w[i] * .96f, bottom + .17f, z[i]), new(-w[i], top[i] - .24f, z[i])
                };
            }

            for (int i = 0; i < z.Length - 1; i++)
            {
                Vector3[] a = Ring(i);
                Vector3[] b = Ring(i + 1);
                for (int face = 0; face < a.Length; face++)
                {
                    int j = (face + 1) % a.Length;
                    Vector3 center = (a[face] + a[j] + b[j] + b[face]) * .25f;
                    Vector3 outward = new(center.x, center.y, 0f);
                    TitanMesh skin = face is 3 or 4 or 5 ? baseHull : i >= 5 ? orange : deck;
                    skin.Face(a[face], a[j], b[j], b[face], outward);
                    if (player && i == 4 && face is 2 or 6)
                        SideIdentifier(identifiers, a[face], a[j], b[j], b[face], face == 2);
                }
            }

            for (int end = 0; end <= 1; end++)
            {
                int row = end == 0 ? 0 : z.Length - 1;
                Vector3[] shape = Ring(row);
                Vector3 center = new(0f, (shape[0].y + shape[4].y) * .5f, z[row]);
                for (int i = 0; i < shape.Length; i++)
                    orange.Triangle(center, shape[i], shape[(i + 1) % shape.Length], end == 0 ? Vector3.back : Vector3.forward);
            }

            Model("Ivory pressure hull", shuttle, deck.Build("R-47 faceted hull", smooth: true), ivory);
            Model("Orange nose and drive bulkhead", shuttle, orange.Build("R-47 nose skin", smooth: true), stripe);
            Model("Reinforced hull underside", shuttle, baseHull.Build("R-47 lower armor", smooth: true), graphite);
            if (player)
                Model("Cabin side registration", shuttle, identifiers.Build("R-47 side stencil"), decal);

            for (int side = -1; side <= 1; side += 2)
            {
                ChamferedBox("Nose lamp housing", shuttle, new Vector3(.53f * side, -.20f, 4.94f),
                    new Vector3(.37f, .20f, .28f), .048f, graphite);
                Block("Forward amber lamp", shuttle, new Vector3(.54f * side, -.195f, 5.10f), new Vector3(.27f, .104f, .045f), lights);
                ChamferedBox("Cabin reaction jet fairing", shuttle, new Vector3(1.25f * side, -.28f, 3.61f),
                    new Vector3(.24f, .30f, .44f), .07f, brightMetal);
            }
        }

        private static void SideIdentifier(TitanMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool starboard)
        {
            Vector3 normal = Vector3.right * (starboard ? 1f : -1f);
            float left = starboard ? .13f : .87f;
            float right = 1f - left;
            float top = starboard ? .18f : .82f;
            float bottom = starboard ? .45f : .55f;
            Vector3 Point(float across, float along) =>
                (across >= along ? a + (b - a) * across + (c - b) * along :
                    a + (d - a) * along + (c - d) * across) + normal * .018f;
            AtlasFace(mesh, Point(bottom, left), Point(bottom, right), Point(top, right), Point(top, left),
                normal, 350, 344, 444, 390);
        }

        private void CreateCanopy(Transform shuttle, bool player)
        {
            var frame = new TitanMesh();
            var glass = new TitanMesh();
            Vector3 a = new(-.58f, .43f, 4.73f);
            Vector3 b = new(.58f, .43f, 4.73f);
            Vector3 c = new(.82f, 1.36f, 3.37f);
            Vector3 d = new(-.82f, 1.36f, 3.37f);
            Vector3 e = new(-.94f, 1.45f, 2.15f);
            Vector3 f = new(.94f, 1.45f, 2.15f);
            Vector3 g = new(.99f, .86f, 1.56f);
            Vector3 h = new(-.99f, .86f, 1.56f);
            GlazedFace(frame, glass, a, b, c, d, Vector3.forward + Vector3.up, .13f);
            frame.Face(d, c, f, e, Vector3.up);
            frame.Face(e, f, g, h, Vector3.back);
            GlazedFace(frame, glass, a, d, e, h, Vector3.left, .19f);
            GlazedFace(frame, glass, b, g, f, c, Vector3.right, .19f);
            Model("Cockpit pressure frame", shuttle, frame.Build("R-47 pressure-glass enclosure"), ivory);
            Model("Wraparound pressure glazing", shuttle, glass.Build("R-47 cockpit glass"), glazing);
            BeamOnDeck("Windscreen mullion", shuttle, new Vector3(0f, .52f, 4.63f),
                new Vector3(0f, 1.30f, 3.48f), .080f, ivory);
            if (player)
            {
                Vector3 Roof(float x, float z) => new(x, Mathf.Lerp(e.y, d.y, Mathf.InverseLerp(e.z, d.z, z)) + .015f, z);
                var marking = new TitanMesh();
                AtlasFace(marking, Roof(-.56f, 2.66f), Roof(.56f, 2.66f), Roof(.56f, 3.19f), Roof(-.56f, 3.19f),
                    Vector3.up, 364, 111, 451, 153);
                Model("Cockpit roof registration", shuttle, marking.Build("R-47 roof stencil"), decal);
            }
        }

        private static void GlazedFace(TitanMesh frame, TitanMesh glass, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector3 outward, float trim)
        {
            Vector3 center = (a + b + c + d) * .25f;
            Vector3 ga = Vector3.Lerp(a, center, trim);
            Vector3 gb = Vector3.Lerp(b, center, trim);
            Vector3 gc = Vector3.Lerp(c, center, trim);
            Vector3 gd = Vector3.Lerp(d, center, trim);
            frame.Face(a, b, gb, ga, outward);
            frame.Face(b, c, gc, gb, outward);
            frame.Face(c, d, gd, gc, outward);
            frame.Face(d, a, ga, gd, outward);
            glass.Face(ga, gb, gc, gd, outward);
        }

        private void CreatePayloadDeck(Transform shuttle, Material stripe, Material aftCover, bool player, bool showSidePanels)
        {
            ChamferedBox("Forward inspection container", shuttle, new Vector3(0f, .45f, .31f),
                new Vector3(3.14f, 1.44f, 2.23f), .25f, ivory);
            ChamferedBox("Aft inspection container", shuttle, new Vector3(0f, .46f, -2.20f),
                new Vector3(3.23f, 1.54f, 2.47f), .26f, ivory);

            AddCover(shuttle, "Forward inspection cover", new Vector3(0f, 1.247f, .31f), 2.40f, 1.72f, inspectionCover);
            AddCover(shuttle, "Aft cargo cover", new Vector3(0f, 1.295f, -2.20f), 2.62f, 2.05f, aftCover);
            BeamOnDeck("Raised lid brace", shuttle, new Vector3(-.68f, 1.276f, -.22f),
                new Vector3(.68f, 1.276f, .84f), .073f, brightMetal);
            BeamOnDeck("Raised lid brace", shuttle, new Vector3(.68f, 1.276f, -.22f),
                new Vector3(-.68f, 1.276f, .84f), .073f, brightMetal);

            if (player)
            {
                var marking = new TitanMesh();
                // Trace the three pieces of the turnaround emblem on the flat half of the lid.
                Vector3 Point(float x, float z) => new(-1.02f + x * .78f, 1.307f, -2.68f + z * .61f);
                marking.Face(Point(0f, 0f), Point(.22f, 0f), Point(.61f, 1f), Point(.48f, .92f), Vector3.up);
                marking.Face(Point(.31f, 0f), Point(.48f, 0f), Point(.77f, .65f), Point(.68f, .85f), Vector3.up);
                marking.Face(Point(.55f, 0f), Point(1f, 0f), Point(.82f, .39f), Point(.71f, .20f), Vector3.up);
                Model("Aft inspection emblem", shuttle, marking.Build("R-47 traced cargo emblem"), graphite);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                if (showSidePanels)
                {
                    AddModulePanel(shuttle, side, "Inspection module side panel", 1.57f, .20f, 1.82f, inspectionCover);
                    AddModulePanel(shuttle, side, "Aft module side panel", 1.615f, -2.115f, 1.82f, aftCover);
                }
                for (int mount = 0; mount < 4; mount++)
                {
                    float z = .99f - mount * 1.37f;
                    ChamferedBox("Orange module latch", shuttle, new Vector3(1.56f * side, .84f, z),
                        new Vector3(.26f, .43f, .24f), .061f, stripe);
                    Block("Latch pin", shuttle, new Vector3(1.71f * side, .85f, z), new Vector3(.06f, .17f, .125f), brightMetal);
                }
            }
        }

        private void AddModulePanel(Transform shuttle, int side, string name, float hullX, float z, float length, Material material)
        {
            Vector3 center = new(side * (hullX + .018f), .30f, z);
            Block(name + " surround", shuttle, center, new Vector3(.065f, .56f, length), graphite);
            Vector3 face = center + Vector3.right * side * .039f;
            Vector3 horizontal = Vector3.forward * side * (length * .5f - .065f);
            Vector3 vertical = Vector3.up * .23f;
            var skin = new TitanMesh();
            skin.Face(face - horizontal - vertical, face + horizontal - vertical,
                face + horizontal + vertical, face - horizontal + vertical, Vector3.right * side);
            Model(name, shuttle, skin.Build(name), material);
        }

        private void AddCover(Transform shuttle, string name, Vector3 center, float width, float length, Material material)
        {
            ChamferedBox(name + " gasket", shuttle, center - Vector3.up * .050f,
                new Vector3(width + .13f, .075f, length + .11f), .02f, graphite);
            Vector3 across = Vector3.right * (width * .5f);
            Vector3 along = Vector3.forward * (length * .5f);
            var lid = new TitanMesh();
            lid.Face(center - across - along, center + across - along, center + across + along, center - across + along, Vector3.up);
            Model(name, shuttle, lid.Build(name), material);
        }

        private void CreateKeel(Transform shuttle)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 center = new(0f, -.79f, 1.18f - i * 1.54f);
                ChamferedBox("Keel service hatch gasket", shuttle, center, new Vector3(1.58f, .11f, 1.23f), .035f, graphite);
                ChamferedBox("Keel service hatch", shuttle, center + Vector3.down * .066f,
                    new Vector3(1.35f, .095f, 1.02f), .034f, brightMetal);
                for (int side = -1; side <= 1; side += 2)
                    Block("Keel hatch captive fastener", shuttle, center + new Vector3(side * .51f, -.12f, .36f),
                        new Vector3(.087f, .023f, .087f), graphite);
            }
        }

        private void CreateFrame(Transform shuttle, int side, Material stripe)
        {
            Vector3 front = new(side * 1.40f, -.27f, 2.02f);
            Vector3 railFront = new(side * 1.97f, -.42f, 1.12f);
            Vector3 railRear = new(side * 2.06f, -.42f, -3.70f);
            Vector3 rear = new(side * 1.82f, .13f, -4.52f);
            BeamOnDeck("Forward angled cage", shuttle, front, railFront, .28f, brightMetal);
            BeamOnDeck("Inspection cage side rail", shuttle, railFront, railRear, .24f, brightMetal);
            BeamOnDeck("Rear angled cage", shuttle, railRear, rear, .28f, stripe);
            ChamferedBox("Side reaction control pod", shuttle, new Vector3(side * 1.70f, -.02f, 1.68f),
                new Vector3(.67f, .61f, .95f), .15f, ivory);
            ChamferedBox("Side cooling assembly", shuttle, new Vector3(side * 1.75f, -.55f, 2.62f),
                new Vector3(.57f, .37f, 1.27f), .14f, graphite);
            for (int i = 0; i < 3; i++)
                Block("Side cooling stripe", shuttle, new Vector3(side * 2.05f, -.53f, 2.26f + .27f * i),
                    new Vector3(.05f, .19f, .098f), stripe);
            for (int i = 0; i < 4; i++)
                Block("Exposed rear service vent", shuttle, new Vector3(side * 1.91f, .31f, -3.18f - i * .18f),
                    new Vector3(.31f, .09f, .067f), graphite);
        }

        private void CreateEngine(Transform shuttle, int side, Material stripe)
        {
            Vector3 axis = new(side * 1.68f, -.14f, 0f);
            float[] z = { -3.80f, -4.26f, -4.56f, -5.31f, -5.65f };
            float[] radius = { .69f, .86f, .95f, .91f, .78f };
            var barrel = new TitanMesh();
            var collar = new TitanMesh();
            var cone = new TitanMesh();
            var core = new TitanMesh();
            var injectorRibs = new TitanMesh();
            var rim = new TitanMesh();
            var seams = new TitanMesh();
            const int sides = 36;
            for (int sideIndex = 0; sideIndex < sides; sideIndex++)
            {
                Vector3 radialA = Radial(sideIndex, sides);
                Vector3 radialB = Radial(sideIndex + 1, sides);
                Vector3 outward = radialA + radialB;
                for (int row = 0; row < z.Length - 1; row++)
                {
                    var target = row == 1 ? collar : barrel;
                    target.Face(axis + radialA * radius[row] + Vector3.forward * z[row],
                        axis + radialB * radius[row] + Vector3.forward * z[row],
                        axis + radialB * radius[row + 1] + Vector3.forward * z[row + 1],
                        axis + radialA * radius[row + 1] + Vector3.forward * z[row + 1], outward);
                }

                Vector3 mouth = axis + Vector3.back * 5.65f;
                Vector3 throat = axis + Vector3.back * 5.30f;
                collar.Face(mouth + radialA * .78f, mouth + radialB * .78f,
                    mouth + radialB * .62f, mouth + radialA * .62f, Vector3.back);
                cone.Face(mouth + radialA * .62f, mouth + radialB * .62f,
                    throat + radialB * .24f, throat + radialA * .24f, Vector3.back - outward);
                Vector3 discharge = throat + Vector3.forward * .025f;
                core.Triangle(discharge, discharge + radialA * .27f, discharge + radialB * .27f, Vector3.back);
                Vector3 edge = mouth + Vector3.back * .012f;
                rim.Face(edge + radialA * .69f, edge + radialB * .69f,
                    edge + radialB * .749f, edge + radialA * .749f, Vector3.back);
                if (sideIndex % 6 == 0)
                {
                    Vector3 edgeA = radialA;
                    Vector3 edgeB = Vector3.Lerp(radialA, radialB, .16f).normalized;
                    Vector3 forward = axis + Vector3.back * 4.63f;
                    Vector3 rear = axis + Vector3.back * 5.23f;
                    seams.Face(forward + edgeA * .960f, forward + edgeB * .960f,
                        rear + edgeB * .929f, rear + edgeA * .929f, outward);
                }
                if (sideIndex % 2 == 0)
                {
                    Vector3 left = Vector3.Lerp(radialA, radialB, .24f).normalized;
                    Vector3 right = Vector3.Lerp(radialA, radialB, .76f).normalized;
                    Vector3 outerEdge = Vector3.Lerp(mouth, throat, .19f);
                    Vector3 innerEdge = Vector3.Lerp(mouth, throat, .84f);
                    injectorRibs.Face(outerEdge + left * .524f, outerEdge + right * .524f,
                        innerEdge + right * .287f, innerEdge + left * .287f, Vector3.back - outward);
                }
            }

            Model("Recessed drive bell", shuttle, barrel.Build("R-47 flared turbine bell", smooth: true), graphite);
            Model("Drive bell trim rings", shuttle, collar.Build("R-47 orange rings", smooth: true), stripe);
            Model("Bronze nozzle interior", shuttle, cone.Build("R-47 nozzle thermal lining", smooth: true), bronze);
            Model("Engine jacket service seams", shuttle, seams.Build("R-47 engine jacket seams"), brightMetal);
            Model("Machined exhaust edge", shuttle, rim.Build("R-47 nozzle face ring"), nozzleLip);
            Model("Nozzle injector ribs", shuttle, injectorRibs.Build("R-47 internal nozzle ribbing"), injector);
            Model("Amber nozzle core", shuttle, core.Build("R-47 warm engine core"), lights);
        }

        private static Vector3 Radial(int i, int sides)
        {
            float angle = i * (2f * Mathf.PI / sides);
            return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        internal static void ChamferedBox(string name, Transform parent, Vector3 center, Vector3 size, float bevel, Material material)
        {
            float x = size.x * .5f;
            float y = size.y * .5f;
            float z = size.z * .5f;
            var outline = new Vector2[]
            {
                new(-x + bevel, y), new(x - bevel, y), new(x, y - bevel), new(x, -y + bevel),
                new(x - bevel, -y), new(-x + bevel, -y), new(-x, -y + bevel), new(-x, y - bevel)
            };
            var mesh = new TitanMesh();
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[(i + 1) % outline.Length];
                Vector3 rearA = center + new Vector3(a.x, a.y, -z);
                Vector3 rearB = center + new Vector3(b.x, b.y, -z);
                Vector3 frontB = center + new Vector3(b.x, b.y, z);
                Vector3 frontA = center + new Vector3(a.x, a.y, z);
                mesh.Face(rearA, rearB, frontB, frontA, new Vector3(a.x + b.x, a.y + b.y, 0f));
                mesh.Triangle(center + Vector3.back * z, rearA, rearB, Vector3.back);
                mesh.Triangle(center + Vector3.forward * z, frontA, frontB, Vector3.forward);
            }
            Model(name, parent, mesh.Build(name), material);
        }

        private static void BeamOnDeck(string name, Transform parent, Vector3 a, Vector3 b, float width, Material material)
        {
            Vector3 delta = b - a;
            Transform bar = Block(name, parent, (a + b) * .5f, new Vector3(width, width, delta.magnitude), material);
            bar.localRotation = Quaternion.LookRotation(delta.normalized);
        }

        private static void AtlasFace(TitanMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            float left, float top, float right, float bottom)
        {
            Vector2 Uv(float x, float y) => new(x / 1774f, 1f - y / 887f);
            mesh.Face(a, b, c, d, normal, Uv(left, bottom), Uv(right, bottom), Uv(right, top), Uv(left, top));
        }
    }
}
