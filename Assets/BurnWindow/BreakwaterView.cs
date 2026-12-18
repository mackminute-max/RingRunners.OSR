using UnityEngine;
using UnityEngine.Rendering;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class BreakwaterView
    {
        private readonly Transform root;
        private readonly HoverCourse course;
        private readonly Material signal = Surface("Active timing cyan", new Color(.08f, .84f, .92f));
        private readonly Material warning = Surface("Breakwater enamel", new Color(.88f, .37f, .12f));
        private readonly Material structure = Surface("Breakwater metal", new Color(.105f, .164f, .19f));
        private readonly Transform[] lights;
        private readonly Transform[] alternateLights;
        private int activeGate = -1;
        private int activeRoute = -1;

        internal Camera Camera { get; }

        internal BreakwaterView(Transform parent, HoverCourse course)
        {
            this.course = course;
            root = Group(course.IsSprint ? "Switchyard freight district" : course.HasJump ? "Kestrel freight transfer" : "Breakwater harbor", parent);
            Camera = new GameObject("Breakwater chase", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            Camera.transform.SetParent(root, false);
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(.40f, .58f, .63f);
            Camera.farClipPlane = 1750f;
            Camera.nearClipPlane = .2f;
            Camera.fieldOfView = 68f;
            var sun = new GameObject("Harbor sun", typeof(Light)).GetComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.transform.rotation = Quaternion.Euler(44f, -34f, 0f);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .86f, .65f);
            sun.intensity = 1.35f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.60f, .66f, .70f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = Camera.backgroundColor;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 360f;
            RenderSettings.fogEndDistance = 1330f;
            signal.EnableKeyword("_EMISSION");
            signal.SetColor("_EmissionColor", new Color(.08f, .65f, .7f));
            lights = new Transform[course.Gates.Length];
            alternateLights = new Transform[course.Gates.Length];
            if (course.IsSprint)
                BuildSwitchyard();
            else
            {
                BuildRoad();
                BuildHarbor();
                if (course.HasJump)
                    BuildJumpMarkings();
            }
            BuildGates();
        }

        internal Transform CreateCraft(int pilot)
        {
            Transform craft = Group(pilot == 0 ? HoverCourse.Chassis : ArcadeRace.Names[pilot], root);
            Material enamel = Surface("Skimmer livery", pilot == 0 ? new Color(.80f, .26f, .105f) : ArcadeRace.Colors[pilot]);
            Material alloy = Surface("Skimmer panels", new Color(.77f, .81f, .75f));
            var hull = new TitanMesh();
            Vector3 noseLeft = new(-.67f, -.19f, 3.45f);
            Vector3 noseRight = new(.67f, -.19f, 3.45f);
            Vector3 rearLeft = new(-2.22f, .13f, -2.7f);
            Vector3 rearRight = new(2.22f, .13f, -2.7f);
            Vector3 spineLeft = new(-.8f, .73f, -1.68f);
            Vector3 spineRight = new(.8f, .73f, -1.68f);
            hull.Face(noseLeft, noseRight, spineRight, spineLeft, Vector3.up);
            hull.Face(noseLeft, spineLeft, rearLeft, rearLeft + Vector3.down * .44f, Vector3.left);
            hull.Face(noseRight, rearRight + Vector3.down * .44f, rearRight, spineRight, Vector3.right);
            hull.Face(rearLeft, spineLeft, spineRight, rearRight, Vector3.back);
            hull.Face(noseRight, noseLeft, rearLeft + Vector3.down * .44f, rearRight + Vector3.down * .44f, Vector3.down);
            Model("Tapered pressure body", craft, hull.Build("Breakwater skimmer body"), enamel);
            Block("Low canopy", craft, new Vector3(0f, .67f, .42f), new Vector3(1.07f, .27f, 1.34f), structure);
            Block("Ivory nose stripe", craft, new Vector3(0f, .035f, 2.54f), new Vector3(.30f, .12f, 1.2f), alloy)
                .localRotation = Quaternion.Euler(11f, 0f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pod = new(1.72f * side, -.13f, -1.2f);
                Block("Lift pod", craft, pod, new Vector3(.86f, .52f, 2.94f), alloy)
                    .localRotation = Quaternion.Euler(0f, -side * 11f, 0f);
                Block("Lift status", craft, pod + Vector3.back * 1.43f, new Vector3(.48f, .24f, .15f), signal);
                Transform hinge = Group(side < 0 ? "Left airbrake" : "Right airbrake", craft);
                hinge.localPosition = new Vector3(2.04f * side, .26f, -1.73f);
                Block("Airbrake plate", hinge, new Vector3(.31f * side, 0f, -.33f), new Vector3(.64f, .10f, .75f), enamel);
            }
            OutlineVehicle.Mark(craft);
            return craft;
        }

        internal void SetGate(int gate, int route = -1)
        {
            if (activeGate == gate && activeRoute == route)
                return;
            if (activeGate >= 0)
            {
                lights[activeGate].gameObject.SetActive(false);
                if (alternateLights[activeGate] != null)
                    alternateLights[activeGate].gameObject.SetActive(false);
            }

            activeGate = gate;
            activeRoute = route;
            if (gate < 0)
                return;
            bool forkGate = alternateLights[gate] != null;
            lights[gate].gameObject.SetActive(!forkGate || route != SwitchyardTrack.Bypass);
            if (forkGate)
                alternateLights[gate].gameObject.SetActive(route != SwitchyardTrack.Service);
        }

        private void BuildSwitchyard()
        {
            var deck = new TitanMesh();
            var service = new TitanMesh();
            var bypass = new TitanMesh();
            var barriers = new TitanMesh();
            for (int i = 0; i < course.SectionCount; i++)
            {
                float aStation = course.Station(i);
                float bStation = course.Station(i + 1);
                float midpoint = (aStation + bStation) * .5f;
                bool split = SwitchyardTrack.IsSplit(midpoint);
                for (int route = 0; route < (split ? 2 : 1); route++)
                {
                    HoverCourse.Frame a = course.Sample(aStation, route);
                    HoverCourse.Frame b = course.Sample(bStation, route);
                    float aw = course.WidthAt(aStation, route);
                    float bw = course.WidthAt(bStation, route);
                    Vector3 al = a.Surface(-aw);
                    Vector3 ar = a.Surface(aw);
                    Vector3 bl = b.Surface(-bw);
                    Vector3 br = b.Surface(bw);
                    if (split)
                    {
                        if (route == SwitchyardTrack.Service)
                        {
                            ar.x = Mathf.Min(ar.x, 0f);
                            br.x = Mathf.Min(br.x, 0f);
                        }
                        else
                        {
                            al.x = Mathf.Max(al.x, 0f);
                            bl.x = Mathf.Max(bl.x, 0f);
                        }
                    }
                    deck.Face(al, bl, br, ar, a.Up);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        bool inner = split && (side > 0) == (route == SwitchyardTrack.Service);
                        if (inner && !SwitchyardTrack.HasDivider(midpoint))
                            continue;
                        float ae = aw * side;
                        float be = bw * side;
                        barriers.Face(a.Surface(ae), b.Surface(be), b.Surface(be, .81f), a.Surface(ae, .81f), -side * a.Right);
                        TitanMesh paint = split && route == SwitchyardTrack.Bypass ? bypass : service;
                        paint.Face(a.Surface(ae, .06f), b.Surface(be, .06f),
                            b.Surface(be - .48f * side, .06f), a.Surface(ae - .48f * side, .06f), a.Up);
                    }
                }
            }

            Model("Freight district guideway", root, deck.Build("Split racing deck"), Surface("Yard asphalt", new Color(.19f, .24f, .29f)));
            Model("Amber service curbs", root, service.Build("Service markings"), warning);
            Model("Cyan bypass curbs", root, bypass.Build("Bypass markings"), signal);
            Model("Yard retaining rails", root, barriers.Build("Yard rail faces"), structure);
            Material ground = Surface("Freight yard concrete", new Color(.33f, .34f, .33f));
            Block("Transfer district floor", root, new Vector3(45f, 0f, 785f), new Vector3(1680f, 2f, 1840f), ground);
            for (int depot = 0; depot < 12; depot++)
            {
                float z = 45f + depot * 130f;
                Block("Western transfer shed", root, new Vector3(-139f, 9f, z), new Vector3(51f, 17f, 66f), structure);
                float east = depot > 2 && depot < 9 ? 275f : 179f;
                Block("Eastern cargo stacks", root, new Vector3(east, 8f, z + 33f), new Vector3(36f, 15f, 42f), warning);
            }
            for (int i = 0; i < 4; i++)
            {
                float station = 471f + i * 109f;
                HoverCourse.Frame frame = course.Sample(station);
                Transform pipe = Group("Service conduit bridge", root);
                pipe.SetPositionAndRotation(frame.Center, Quaternion.LookRotation(frame.Forward, frame.Up));
                for (int side = -1; side <= 1; side += 2)
                    Block("Conduit support", pipe, new Vector3(side * 13f, 4.8f, 0f), new Vector3(1.35f, 12f, 2f), structure);
                Block("Overhead conduit", pipe, new Vector3(0f, 10f, 0f), new Vector3(27f, 1.25f, 2.5f), structure);
            }
            BuildForkMarkers();
        }

        private void BuildForkMarkers()
        {
            for (int i = 0; i < 3; i++)
            {
                float station = 251f + i * 39f;
                for (int side = -1; side <= 1; side += 2)
                {
                    HoverCourse.Frame road = course.Sample(station, side < 0 ? SwitchyardTrack.Service : SwitchyardTrack.Bypass);
                    Transform arrow = Group(side < 0 ? "Service cut arrow" : "Bypass arrow", root);
                    arrow.SetPositionAndRotation(road.Surface(side * 7.4f, .075f),
                        Quaternion.LookRotation(road.Forward, road.Up) * Quaternion.Euler(0f, side * 18f, 0f));
                    Material material = side < 0 ? warning : signal;
                    Beam("Left arrow stroke", arrow, new Vector3(-2.8f, 0f, -1.9f), new Vector3(0f, 0f, 2.5f), .52f, .07f, material);
                    Beam("Right arrow stroke", arrow, new Vector3(2.8f, 0f, -1.9f), new Vector3(0f, 0f, 2.5f), .52f, .07f, material);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                int route = side < 0 ? SwitchyardTrack.Service : SwitchyardTrack.Bypass;
                HoverCourse.Frame fork = course.Sample(439f, route);
                float width = course.WidthAt(439f, route) + 1f;
                Transform marker = Group(side < 0 ? "Service cut marker" : "Bypass marker", root);
                marker.SetPositionAndRotation(fork.Center, Quaternion.LookRotation(fork.Forward, fork.Up));
                Block("Entrance light", marker, new Vector3(0f, 6.6f, 0f), new Vector3(11f, .63f, 1.2f), side < 0 ? warning : signal);
                Block("Entrance truss", marker, new Vector3(0f, 6.9f, .5f), new Vector3(width * 2f + .8f, .46f, 1.4f), structure);
                for (int post = -1; post <= 1; post += 2)
                    Block("Entrance column", marker, new Vector3(post * width, 3.2f, 0f), new Vector3(.75f, 6.7f, .9f), structure);
            }
        }

        private void BuildRoad()
        {
            var road = new TitanMesh();
            var curb = new TitanMesh();
            var wall = new TitanMesh();
            var paint = new TitanMesh();
            var landing = new TitanMesh();
            var compression = new TitanMesh();
            for (int segment = 0; segment < course.SectionCount; segment++)
            {
                float station = course.Station(segment);
                float midpoint = (station + course.Station(segment + 1)) * .5f;
                if (course.InGap(midpoint))
                    continue;
                HoverCourse.Frame a = course.Sample(station);
                HoverCourse.Frame b = course.Sample(course.Station(segment + 1));
                const float edge = HoverCourse.HalfWidth;
                Stripe(road, a, b, -edge, edge, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float outer = side * edge;
                    Stripe(curb, a, b, outer, outer - side * .9f, .07f);
                    wall.Face(a.Surface(outer), b.Surface(outer), b.Surface(outer, .9f), a.Surface(outer, .9f), -side * a.Right);
                    if (segment % 5 < 2)
                        Stripe(paint, a, b, side * 9f, side * 9f + .19f, .025f);
                }
                if (course.HasJump && station >= course.Landing && station < course.ApronEnd)
                {
                    Stripe(landing, a, b, -16.5f, -14.8f, .11f);
                    Stripe(landing, a, b, 14.8f, 16.5f, .11f);
                    if (segment % 3 == 0)
                        Stripe(landing, a, b, -.30f, .30f, .08f);
                }
                if (course.HasJump && midpoint >= course.CompressionStart && midpoint <= course.CompressionEnd && segment % 3 == 0)
                    Stripe(compression, a, b, -12f, 12f, .05f);
                if (segment % 6 == 0)
                {
                    float height = a.Center.y - 1.2f;
                    Block("Pier support", root, a.Center - Vector3.up * (height * .5f + 1f),
                        new Vector3(19f, height, 6f), structure);
                    Block("Pier crosshead", root, a.Center - Vector3.up * 1.6f, new Vector3(35f, 1.8f, 7f), structure)
                        .rotation = Quaternion.LookRotation(a.Forward, a.Up);
                }
            }
            Model("Banked concrete guideway", root, road.Build("Continuous racing deck"), Surface("Deck", new Color(.24f, .32f, .37f)));
            Model("Safety curbs", root, curb.Build("Orange curbs"), warning);
            Model("Low retaining rails", root, wall.Build("Guideway walls"), structure);
            Model("Guide lines", root, paint.Build("Segmented ivory track paint"), Surface("Markings", new Color(.70f, .82f, .76f)));
            if (course.HasJump)
            {
                Model("Cyan landing apron", root, landing.Build("Landing guide lights"), signal);
                Model("Compression rumble markings", root, compression.Build("Compression caution stripes"), warning);
            }
        }

        private static void Stripe(TitanMesh mesh, HoverCourse.Frame a, HoverCourse.Frame b, float left, float right, float height) =>
            mesh.Face(a.Surface(left, height), b.Surface(left, height), b.Surface(right, height), a.Surface(right, height), a.Up);

        private void BuildHarbor()
        {
            Material water = Surface("Bay water", new Color(.073f, .233f, .264f), .32f);
            Material pier = Surface("Weathered harbor concrete", new Color(.42f, .43f, .36f));
            Block("Harbor basin", root, new Vector3(-220, -1f, 200), new Vector3(2800f, 1f, 2600f), water);
            Block("Outer breakwater", root, new Vector3(-755f, 2.4f, 192f), new Vector3(85f, 6f, 990f), pier);
            Block("Terminal apron", root, new Vector3(188f, 3f, 165f), new Vector3(240f, 9f, 850f), pier);
            for (int bay = 0; bay < 7; bay++)
            {
                float z = -211f + bay * 115f;
                Block("Cargo terminal shed", root, new Vector3(194f, 16f, z), new Vector3(79f, 19f, 78f), structure);
                Block("Shed roof", root, new Vector3(194f, 26f, z), new Vector3(82f, 1.7f, 81f), warning);
                Block("Breakwater marker", root, new Vector3(-714f, 7f, z), new Vector3(2.3f, 5f, 2.3f), warning);
            }
            if (course.HasJump)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 tower = new(72f + side * 63f, 37f, 1010f);
                    Block("Transfer tower", root, tower, new Vector3(14f, 76f, 19f), structure);
                    Block("Transfer tower cap", root, tower + Vector3.up * 39f, new Vector3(18f, 5f, 23f), warning);
                    Block("Tower locator", root, tower + new Vector3(0f, 37f, -10f), new Vector3(5f, 1.3f, .5f), signal);
                }
            }
            else
            {
                Block("Hairpin signal tower", root, new Vector3(-536f, 20f, 715f), new Vector3(13f, 42f, 13f), structure);
                Block("Signal tower crown", root, new Vector3(-536f, 42f, 715f), new Vector3(17f, 4f, 17f), warning);
            }
        }

        private void BuildJumpMarkings()
        {
            for (int i = 0; i < 3; i++)
            {
                HoverCourse.Frame approach = course.Sample(course.Lip - 92f + i * 33f);
                Transform mark = Group("Jump approach chevron", root);
                mark.SetPositionAndRotation(approach.Center, Quaternion.LookRotation(approach.Forward, approach.Up));
                Beam("Launch arrow left", mark, new Vector3(-5f, .07f, -2.2f), new Vector3(0f, .07f, 3.2f), .57f, .09f, warning);
                Beam("Launch arrow right", mark, new Vector3(5f, .07f, -2.2f), new Vector3(0f, .07f, 3.2f), .57f, .09f, warning);
            }
            HoverCourse.Frame lip = course.Sample(course.Lip - .4f);
            Transform threshold = Group("Amber ramp edge", root);
            threshold.SetPositionAndRotation(lip.Center, Quaternion.LookRotation(lip.Forward, lip.Up));
            Block("Jump lip", threshold, new Vector3(0f, .06f, 0f), new Vector3(33.5f, .11f, .70f), warning);

            HoverCourse.Frame apron = course.Sample(course.Landing + .3f);
            Transform marker = Group("Landing threshold beacons", root);
            marker.SetPositionAndRotation(apron.Center, Quaternion.LookRotation(apron.Forward, apron.Up));
            Block("Cyan touchdown stripe", marker, new Vector3(0f, .11f, 0f), new Vector3(32f, .13f, 1.8f), signal);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = 18.3f * side;
                Block("Landing beacon mast", marker, new Vector3(x, 3.4f, 0f), new Vector3(1.4f, 7f, 1.5f), structure);
                Block("Upper landing light", marker, new Vector3(x, 6.7f, -.85f), new Vector3(2.1f, 1.05f, .45f), signal);
                Block("Lower landing light", marker, new Vector3(x, 3.5f, -.85f), new Vector3(2.1f, 1.05f, .45f), signal);
            }
        }

        private void BuildGates()
        {
            for (int i = 0; i < course.Gates.Length; i++)
            {
                lights[i] = BuildGate(course.Gates[i], i);
                if (course.AlternateGates != null && course.AlternateGates[i] is RaceGate alternate)
                    alternateLights[i] = BuildGate(alternate, i);
            }
        }

        private Transform BuildGate(RaceGate gate, int index)
        {
            string finish = course.IsSprint && index == course.Gates.Length - 1 ? "Finish" : $"Checkpoint {index}";
            Transform marker = Group(index == 0 ? "Start timing" : finish, root);
            marker.SetPositionAndRotation(gate.Center, gate.Orientation);
            float post = gate.Width * .5f + .9f;
            Block("Left gantry leg", marker, new Vector3(-post, .4f, 0f), new Vector3(1.2f, 8.0f, 1.2f), warning);
            Block("Right gantry leg", marker, new Vector3(post, .4f, 0f), new Vector3(1.2f, 8.0f, 1.2f), warning);
            Block("Gantry beam", marker, new Vector3(0f, 4.4f, 0f), new Vector3(post * 2f + 1f, .9f, 1.4f), structure);
            Transform light = Block("Active checkpoint bar", marker, new Vector3(0f, 4.3f, -.75f),
                new Vector3(index == 0 ? 16f : 10f, .25f, .18f), signal);
            light.gameObject.SetActive(false);
            if (index != 0 && !(course.IsSprint && index == course.Gates.Length - 1))
                return light;
            for (int tile = 0; tile < 14; tile++)
                for (int stripe = 0; stripe < 2; stripe++)
                    Block("Start stripe", marker, new Vector3((tile - 6.5f) * 2.36f, -2.76f, (stripe - .5f) * 1.1f),
                        new Vector3(2.36f, .04f, 1.1f), (tile + stripe) % 2 == 0 ? signal : structure);
            return light;
        }
    }
}
