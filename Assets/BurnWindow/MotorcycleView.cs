using UnityEngine;

namespace BurnWindow
{
    internal static class MotorcycleView
    {
        internal static (Transform Shell, Transform[] Wheels, Transform Rider) Create(Transform parent)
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
                Disc(carrier, label + " tire", MotorcycleDriving.Radius, width, black);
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
