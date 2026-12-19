using UnityEngine;

namespace BurnWindow
{
    // Builds the motorcycle's look and moves its parts with the physics.
    internal static class MotorcycleView
    {
        private const string ModelPath = "Ground/Vanden_V280R";
        // Steering axis in body space: 12 degrees of rake, the top leaning back.
        private static readonly Vector3 SteeringAxis = new(0f, .978148f, -.207912f);

        internal static (Transform Shell, Transform[] Wheels, Transform Rider) Create(Transform parent)
        {
            var prefab = Resources.Load<GameObject>(ModelPath);
            if (prefab != null && FromModel(parent, prefab) is { } model)
                return model;
            return CreatePrimitive(parent);
        }

        // The V-280R model: the wheel hubs, steering and swingarms move with the physics.
        private static (Transform, Transform[], Transform)? FromModel(Transform parent, GameObject prefab)
        {
            var shell = new GameObject("V-280R body").transform;
            shell.SetParent(parent, false);
            var offset = new GameObject("V-280R centring").transform;
            offset.SetParent(shell, false);
            Object.Instantiate(prefab, offset, false).name = "V-280R model";
            var cache = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (Renderer renderer in shell.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string key = materials[i] != null ? materials[i].name : "";
                    if (!cache.TryGetValue(key, out Material material))
                        cache[key] = material = key.EndsWith("_Glass") ? SmokedGlass(key) : GroundTimeTrial.CarMaterial(key, null);
                    materials[i] = material;
                }
                renderer.sharedMaterials = materials;
            }
            foreach (Collider collider in shell.GetComponentsInChildren<Collider>())
                Object.Destroy(collider);

            Transform frontWheel = Find(shell, "Wheel_F"), rearWheel = Find(shell, "Wheel_R"), steer = Find(shell, "Steer_F");
            if (frontWheel == null || rearWheel == null || steer == null)
            {
                Object.Destroy(shell.gameObject);
                return null;
            }
            // Centre the model between its axles.
            Vector3 middle = (shell.InverseTransformPoint(frontWheel.position) + shell.InverseTransformPoint(rearWheel.position)) * .5f;
            offset.localPosition = new Vector3(-middle.x, 0f, -middle.z);

            var rig = parent.gameObject.AddComponent<MotorcycleRig>();
            rig.Shell = shell;
            rig.FrontHub = Hub(shell, frontWheel, "Front hub");
            steer.SetParent(rig.FrontHub, true);
            rig.Steer = steer;
            rig.SteerRest = steer.localRotation;
            rig.SteerAxis = rig.FrontHub.InverseTransformDirection(shell.TransformDirection(SteeringAxis)).normalized;
            rig.RearHub = Hub(shell, rearWheel, "Rear hub");
            // The rear wheel hangs from its hub, which rides the swingarm's arc (it was left on the body, so it
            // never moved with the suspension).
            rearWheel.SetParent(rig.RearHub, true);
            rig.FrontWheel = frontWheel;
            rig.RearWheel = rearWheel;
            rig.FrontWheelRest = frontWheel.localRotation;
            rig.RearWheelRest = rearWheel.localRotation;
            rig.FrontSpinAxis = frontWheel.parent.InverseTransformDirection(shell.right).normalized;
            rig.RearSpinAxis = rearWheel.parent.InverseTransformDirection(shell.right).normalized;
            rig.FrontArm = Arm(shell, Find(shell, "Susp_F_Arm"), rig.FrontHub);
            rig.RearArm = Arm(shell, Find(shell, "Susp_R_Arm"), rig.RearHub);
            rig.FrontDamper = Damper(shell, Find(shell, "Susp_F_Damper"), rig.FrontArm);
            rig.RearDamper = Damper(shell, Find(shell, "Susp_R_Damper"), rig.RearArm);

            // The rider sways a little about the hips, inside the canopy.
            Transform rider = Find(shell, "Rider");
            Transform hips = null;
            if (rider != null)
            {
                // The rider model's origin is its hip pivot; it may be one mesh or several parts.
                Bounds seated = default;
                bool any = false;
                foreach (Renderer part in rider.GetComponentsInChildren<Renderer>())
                {
                    Bounds local = LocalBounds(shell, part);
                    if (any) seated.Encapsulate(local); else seated = local;
                    any = true;
                }
                hips = new GameObject("Rider hips").transform;
                hips.SetParent(shell, false);
                hips.localPosition = shell.InverseTransformPoint(rider.position);
                rider.SetParent(hips, true);
                // Eye point for the cockpit camera.
                GroundCarView.Add(parent.gameObject, new Vector3(0f, seated.max.y - .12f, seated.center.z + .2f), 3f);
            }
            return (shell, new[] { rig.FrontHub, rig.RearHub }, hips);
        }

        // The canopy is smoked but see-through, so the rider shows inside.
        private static Material SmokedGlass(string name)
        {
            Material glass = GroundTimeTrial.CarMaterial(name, null);
            glass.color = new Color(.07f, .09f, .11f, .5f);
            glass.SetFloat("_Mode", 3f);
            glass.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            glass.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0);
            glass.DisableKeyword("_ALPHATEST_ON");
            glass.DisableKeyword("_ALPHABLEND_ON");
            glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return glass;
        }

        private static Transform Hub(Transform shell, Transform wheel, string name)
        {
            var hub = new GameObject(name).transform;
            hub.SetParent(shell, false);
            hub.localPosition = shell.InverseTransformPoint(wheel.position);
            return hub;
        }

        private static MotorcycleRig.Link Arm(Transform shell, Transform part, Transform hub)
        {
            if (part == null)
                return null;
            return new MotorcycleRig.Link
            {
                Part = part,
                Rest = part.localRotation,
                Pivot = shell.InverseTransformPoint(part.position),
                Target = hub.localPosition,
                Hub = hub
            };
        }

        // A damper hangs from its chassis mount (the part's origin) and reaches along its longest axis to the
        // swingarm; it turns and stretches to follow the arm.
        private static MotorcycleRig.Link Damper(Transform shell, Transform part, MotorcycleRig.Link arm)
        {
            if (part == null || arm == null)
                return null;
            var filter = part.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                return null;
            Bounds mesh = filter.sharedMesh.bounds;
            int axis = mesh.size.x > mesh.size.y ? (mesh.size.x > mesh.size.z ? 0 : 2) : (mesh.size.y > mesh.size.z ? 1 : 2);
            Vector3 near = mesh.center, far = mesh.center;
            near[axis] = mesh.min[axis];
            far[axis] = mesh.max[axis];
            // The far end is the one away from the origin.
            if (near.sqrMagnitude > far.sqrMagnitude)
                (near, far) = (far, near);
            return new MotorcycleRig.Link
            {
                Part = part,
                Rest = part.localRotation,
                Pivot = shell.InverseTransformPoint(part.position),
                Target = shell.InverseTransformPoint(part.TransformPoint(far)),
                Axis = axis,
                Scale = part.localScale,
                Carrier = arm
            };
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name)
                    return child;
            return null;
        }

        private static Bounds LocalBounds(Transform space, Renderer renderer)
        {
            Bounds world = renderer.bounds;
            var local = new Bounds(space.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = world.center + Vector3.Scale(world.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                local.Encapsulate(space.InverseTransformPoint(corner));
            }
            return local;
        }

        internal static void Draw(MotorcycleDriving bike, Transform[] hubs)
        {
            bike.PrepareDraw();
            if (bike.Body.TryGetComponent(out MotorcycleRig rig))
            {
                rig.Draw(bike);
                return;
            }
            // Primitive fallback: wheel carriers hang at the suspension length.
            float mount = MotorcycleDriving.MountY;
            hubs[0].localPosition = new Vector3(0f, mount - bike.FrontDrop, MotorcycleDriving.FrontAxle);
            hubs[0].localRotation = Quaternion.Euler(0f, bike.SteerAngle, 0f) * Quaternion.Euler(bike.FrontSpin, 0f, 0f);
            hubs[1].localPosition = new Vector3(0f, mount - bike.RearDrop, MotorcycleDriving.RearAxle);
            hubs[1].localRotation = Quaternion.Euler(bike.RearSpin, 0f, 0f);
        }

        // The MR-12's primitive shapes, kept as a fallback if the model asset is missing.
        private static (Transform Shell, Transform[] Wheels, Transform Rider) CreatePrimitive(Transform parent)
        {
            var shell = new GameObject("MR-12 model").transform;
            shell.SetParent(parent, false);

            Material orange = GroundCourse.Material(new Color(.89f, .24f, .071f));
            Material cream = GroundCourse.Material(new Color(.87f, .80f, .57f));
            Material black = GroundCourse.Material(new Color(.044f, .05f, .055f));
            Material slate = GroundCourse.Material(new Color(.096f, .125f, .143f));
            Material alloy = GroundCourse.Material(new Color(.52f, .59f, .574f));
            Material glass = GroundCourse.Material(new Color(.12f, .25f, .28f));
            Material red = GroundCourse.Material(new Color(.78f, .08f, .034f));

            Capsule(shell, "Fuel tank", new Vector3(0, .55f, .10f), new Vector3(.46f, .28f, .60f), orange);
            Capsule(shell, "Main fairing", new Vector3(0, .37f, .34f), new Vector3(.54f, .45f, .76f), cream);
            Capsule(shell, "Nose fairing", new Vector3(0, .58f, .56f), new Vector3(.49f, .31f, .46f), orange);
            Capsule(shell, "Windscreen", new Vector3(0, .765f, .42f), new Vector3(.345f, .16f, .27f), glass);
            Capsule(shell, "Engine", new Vector3(0, .35f, -.02f), new Vector3(.40f, .40f, .52f), slate);
            Capsule(shell, "Tail cowl", new Vector3(0, .54f, -.54f), new Vector3(.36f, .18f, .65f), orange);
            Capsule(shell, "Saddle", new Vector3(0, .62f, -.35f), new Vector3(.295f, .09f, .50f), black);
            Capsule(shell, "Headlight lens", new Vector3(0, .59f, .771f), new Vector3(.29f, .115f, .057f), cream);
            Capsule(shell, "Tail lamp", new Vector3(0, .549f, -.846f), new Vector3(.20f, .07f, .046f), red);
            Rod(shell, "Handlebar", new Vector3(-.34f, .665f, .31f), new Vector3(.34f, .665f, .31f), .029f, alloy);

            var rider = new GameObject("Rider pose").transform;
            rider.SetParent(shell, false);
            rider.localPosition = new Vector3(0, .628f, -.30f);
            Capsule(rider, "Hip armor", new Vector3(0, .036f, -.02f), new Vector3(.31f, .25f, .29f), slate);
            Capsule(rider, "Jacket", new Vector3(0, .25f, .049f), new Vector3(.395f, .39f, .24f), cream);
            Capsule(rider, "Back protector", new Vector3(0, .266f, -.065f), new Vector3(.26f, .29f, .095f), orange);
            Capsule(rider, "Helmet", new Vector3(0, .515f, .094f), new Vector3(.255f, .27f, .27f), cream);
            Capsule(rider, "Visor", new Vector3(0, .533f, .197f), new Vector3(.225f, .102f, .110f), glass);
            var wheels = new Transform[2];

            for (int axle = 0; axle < 2; axle++)
            {
                string label = axle == 0 ? "Front" : "Rear";
                var carrier = new GameObject(label + " wheel carrier").transform;
                carrier.SetParent(shell, false);
                float width = axle == 0 ? .118f : .18f;
                Disc(carrier, label + " tire", axle == 0 ? MotorcycleDriving.FrontRadius : MotorcycleDriving.RearRadius, width, black);
                Disc(carrier, label + " rim", .234f, width + .008f, slate);
                Disc(carrier, label + " hub", .077f, width + .033f, alloy);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * .4f;
                    Vector3 end = new(0f, Mathf.Cos(a) * .226f, Mathf.Sin(a) * .226f);
                    Rod(carrier, "Wheel spoke", new Vector3(width * .58f, end.y * .24f, end.z * .24f),
                        new Vector3(width * .58f, end.y, end.z), .014f, alloy);
                    Rod(carrier, "Wheel spoke", new Vector3(-width * .58f, end.y * .24f, end.z * .24f),
                        new Vector3(-width * .58f, end.y, end.z), .014f, alloy);
                }
                wheels[axle] = carrier;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Rod(shell, "Fork lower", new Vector3(side * .104f, .07f, .746f),
                    new Vector3(side * .116f, .58f, .545f), .032f, alloy);
                Rod(shell, "Rear swingarm", new Vector3(side * .118f, .07f, -.746f),
                    new Vector3(side * .151f, .254f, -.13f), .045f, alloy);
                Rod(shell, "Exhaust", new Vector3(side * .126f, .21f, -.32f),
                    new Vector3(side * .155f, .31f, -.79f), .043f, alloy);
                Vector3 shoulder = new(side * .154f, .365f, .09f);
                Vector3 elbow = new(side * .228f, .227f, .245f);
                Vector3 hand = new(side * .303f, .118f, .442f);
                Rod(rider, "Upper sleeve", shoulder, elbow, .065f, cream);
                Rod(rider, "Lower sleeve", elbow, hand, .049f, slate);
                Capsule(rider, "Glove", hand, new Vector3(.085f, .067f, .08f), black);
                Vector3 hip = new(side * .117f, .62f, -.335f);
                Vector3 knee = new(side * .251f, .39f, -.07f);
                Vector3 foot = new(side * .173f, .23f, -.333f);
                Rod(shell, "Thigh", hip, knee, .077f, slate);
                Rod(shell, "Shin", knee, foot, .059f, slate);
                Capsule(shell, "Boot", foot + Vector3.forward * .041f, new Vector3(.111f, .10f, .19f), black);
            }

            return (shell, wheels, rider);
        }

        private static void Capsule(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            Transform part = Shape(parent, PrimitiveType.Sphere, name, material);
            part.localPosition = position;
            part.localScale = size;
        }

        private static void Disc(Transform parent, string name, float radius, float width, Material material)
        {
            Transform part = Shape(parent, PrimitiveType.Cylinder, name, material);
            part.localRotation = Quaternion.Euler(0f, 0f, 90f);
            part.localScale = new Vector3(2f * radius, width * .5f, 2f * radius);
        }

        private static void Rod(Transform parent, string name, Vector3 start, Vector3 end, float radius, Material material)
        {
            Transform part = Shape(parent, PrimitiveType.Cylinder, name, material);
            Vector3 delta = end - start;
            part.SetLocalPositionAndRotation((start + end) * .5f, Quaternion.FromToRotation(Vector3.up, delta));
            part.localScale = new Vector3(2f * radius, delta.magnitude * .5f, 2f * radius);
        }

        private static Transform Shape(Transform parent, PrimitiveType type, string name, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            return part.transform;
        }
    }
}

namespace BurnWindow
{
    // The moving parts of the V-280R model, in its body space.
    internal sealed class MotorcycleRig : MonoBehaviour
    {
        internal sealed class Link
        {
            internal Transform Part, Hub;
            internal Quaternion Rest;
            internal Vector3 Pivot, Target, Scale;
            internal int Axis;
            internal Link Carrier;
            // The arm's swing this frame, about the body's right axis.
            internal Quaternion Swing = Quaternion.identity;
        }

        internal Transform Shell, FrontHub, RearHub, Steer, FrontWheel, RearWheel;
        internal Quaternion SteerRest, FrontWheelRest, RearWheelRest;
        internal Vector3 SteerAxis, FrontSpinAxis, RearSpinAxis;
        internal Link FrontArm, RearArm, FrontDamper, RearDamper;
        private Vector3 frontRest, rearRest;
        private bool started;

        internal void Draw(MotorcycleDriving bike)
        {
            if (!started)
            {
                frontRest = FrontHub.localPosition;
                rearRest = RearHub.localPosition;
                started = true;
            }
            // Hubs ride at the suspension length. They may droop a little past the model's rest and rise through
            // the whole travel, so a hard landing or braking never draws a tyre into the road.
            Shell.localPosition = Shell.parent.InverseTransformDirection(Vector3.down * bike.ShellSink);
            float mount = MotorcycleDriving.MountY;
            FrontHub.localPosition = new Vector3(frontRest.x,
                Mathf.Clamp(mount - bike.FrontDrop, frontRest.y - .08f, frontRest.y + .42f), frontRest.z);
            RearHub.localPosition = new Vector3(rearRest.x,
                Mathf.Clamp(mount - bike.RearDrop, rearRest.y - .08f, rearRest.y + .42f), rearRest.z);
            // The rear wheel rides on the swingarm, so its hub follows the arm's arc rather than a straight line.
            OnArc(RearArm, RearHub);
            Steer.localRotation = Quaternion.AngleAxis(bike.SteerAngle, SteerAxis) * SteerRest;
            FrontWheel.localRotation = Quaternion.AngleAxis(bike.FrontSpin, FrontSpinAxis) * FrontWheelRest;
            RearWheel.localRotation = Quaternion.AngleAxis(bike.RearSpin, RearSpinAxis) * RearWheelRest;
            Swing(FrontArm);
            Swing(RearArm);
            Stretch(FrontDamper);
            Stretch(RearDamper);
        }

        private static void OnArc(Link arm, Transform hub)
        {
            if (arm == null)
                return;
            Vector3 rest = arm.Target - arm.Pivot, at = hub.localPosition;
            float length = new Vector2(rest.y, rest.z).magnitude;
            float rise = Mathf.Clamp(at.y - arm.Pivot.y, -.95f * length, .95f * length);
            at.y = arm.Pivot.y + rise;
            at.z = arm.Pivot.z + Mathf.Sign(rest.z) * Mathf.Sqrt(length * length - rise * rise);
            hub.localPosition = at;
        }

        private void Swing(Link arm)
        {
            if (arm == null)
                return;
            Vector3 rest = arm.Target - arm.Pivot, now = arm.Hub.localPosition - arm.Pivot;
            float angle = Mathf.Atan2(now.y, Mathf.Abs(now.z)) - Mathf.Atan2(rest.y, Mathf.Abs(rest.z));
            // Pointing forward or backward decides which way a rising hub turns the arm.
            float sign = rest.z >= 0f ? -1f : 1f;
            arm.Swing = Quaternion.AngleAxis(sign * angle * Mathf.Rad2Deg, Vector3.right);
            Vector3 axis = arm.Part.parent.InverseTransformDirection(Shell.right);
            arm.Part.localRotation = Quaternion.AngleAxis(sign * angle * Mathf.Rad2Deg, axis) * arm.Rest;
        }

        private void Stretch(Link damper)
        {
            if (damper == null)
                return;
            Link arm = damper.Carrier;
            Vector3 end = arm.Pivot + arm.Swing * (damper.Target - arm.Pivot);
            Vector3 rest = damper.Target - damper.Pivot, now = end - damper.Pivot;
            Quaternion turn = Quaternion.FromToRotation(rest, now);
            // Express the body-space turn in the damper's parent space.
            Quaternion toParent = Quaternion.Inverse(damper.Part.parent.rotation) * Shell.rotation;
            damper.Part.localRotation = toParent * turn * Quaternion.Inverse(toParent) * damper.Rest;
            Vector3 scale = damper.Scale;
            scale[damper.Axis] *= now.magnitude / Mathf.Max(.01f, rest.magnitude);
            damper.Part.localScale = scale;
        }
    }
}
