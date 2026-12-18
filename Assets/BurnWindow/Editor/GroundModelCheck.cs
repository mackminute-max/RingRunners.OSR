using System.Text;
using UnityEditor;
using UnityEngine;

namespace BurnWindow.Editor
{
    // Batchmode check that the imported Ground car model lines up with the physics:
    // Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod BurnWindow.Editor.GroundModelCheck.Run
    public static class GroundModelCheck
    {
        private static readonly (string Name, Vector3 Hub)[] Wheels =
        {
            ("Wheel_FL", new Vector3(-.86f, .13f, 1.35f)), ("Wheel_FR", new Vector3(.86f, .13f, 1.35f)),
            ("Wheel_RL", new Vector3(-.86f, .13f, -1.35f)), ("Wheel_RR", new Vector3(.86f, .13f, -1.35f)),
        };

        [MenuItem(GameProfile.Title + "/Check Ground Car Model")]
        public static void Run()
        {
            var report = new StringBuilder("Ground car model check\n");
            bool ok = true;
            var prefab = Resources.Load<GameObject>("Ground/Vanden_V720R");
            if (prefab == null)
            {
                Debug.LogError("Ground car model missing from Resources/Ground/Vanden_V720R");
                Exit(false);
                return;
            }
            GameObject car = Object.Instantiate(prefab);
            Transform root = car.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                Mesh mesh = t.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                report.AppendLine($"  {t.name}: pos {t.position:F3} rot {t.localEulerAngles:F1} " +
                                  $"scale {t.lossyScale:F3}" + (mesh != null ? $" bounds {t.GetComponent<Renderer>().bounds}" : ""));
            }
            foreach ((string name, Vector3 hub) in Wheels)
            {
                Transform wheel = null;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name)
                        wheel = t;
                if (wheel == null)
                {
                    report.AppendLine($"  MISSING {name}");
                    ok = false;
                    continue;
                }
                Vector3 at = wheel.position;  // the model is instantiated at the origin, as under the car body
                Bounds bounds = wheel.GetComponent<Renderer>().bounds;
                // The tyre is 0.30 wide along X and 0.72 tall: its spin axis must be X.
                bool axis = bounds.size.x < .4f && bounds.size.y > .65f && bounds.size.z > .65f;
                bool centred = Vector3.Distance(bounds.center, wheel.position) < .03f;
                bool placed = Vector3.Distance(at, hub) < .01f;
                ok &= axis && centred && placed;
                report.AppendLine($"  {name}: hub {at:F3} expected {hub:F3} placed {placed} spin-axis-X {axis} pivot-at-hub {centred}");
            }
            Bounds all = new(root.position, Vector3.zero);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                all.Encapsulate(r.bounds);
            bool forward = false;
            Transform livery = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "Livery")
                    livery = t;
            if (livery != null)
                forward = true;
            report.AppendLine($"  overall bounds {all}");
            report.AppendLine($"  livery layer present {forward}");
            ok &= forward && all.size.z > 4f && all.size.z < 4.8f && all.size.x < 2.2f;
            Object.DestroyImmediate(car);
            report.AppendLine(ok ? "PASS" : "FAIL");
            Debug.Log(report.ToString());
            Exit(ok);
        }

        private static void Exit(bool ok)
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
