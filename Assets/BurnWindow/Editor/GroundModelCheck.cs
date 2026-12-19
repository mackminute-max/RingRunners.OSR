using System.Text;
using UnityEditor;
using UnityEngine;

namespace BurnWindow.Editor
{
    // Batchmode check that the imported Ground car model has a layout the physics can be fitted to:
    // Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod BurnWindow.Editor.GroundModelCheck.Run
    public static class GroundModelCheck
    {
        private static readonly string[] Wheels = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };

        [MenuItem(GameProfile.Title + "/Check Ground Car Model")]
        public static void Run()
        {
            bool ok = true;
            foreach (string model in new[] { GroundHandlingProfile.SportsModel, GroundHandlingProfile.RacingModel, GroundHandlingProfile.OffroadModel })
                ok &= Check(model);
            Exit(ok);
        }

        private static bool Check(string model)
        {
            var report = new StringBuilder($"Ground car model check: {model}\n");
            bool ok = true;
            var prefab = Resources.Load<GameObject>(model);
            if (prefab == null)
            {
                Debug.LogError($"Ground car model missing from Resources/{model}");
                return false;
            }
            GameObject car = Object.Instantiate(prefab);
            Transform root = car.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                Mesh mesh = t.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                report.AppendLine($"  {t.name}: pos {t.position:F3} rot {t.localEulerAngles:F1} " +
                                  $"scale {t.lossyScale:F3}" + (mesh != null ? $" bounds {t.GetComponent<Renderer>().bounds}" : ""));
            }
            // The car's geometry comes from the model, so check the layout is sane rather than fixed:
            // left/right symmetric pairs, FL/RL on -X, front axle ahead, tyres touching the ground
            // (origin 0.23 m above it), spin axis X and pivot at the hub.
            var hubs = new Vector3[Wheels.Length];
            var radii = new float[Wheels.Length];
            for (int i = 0; i < Wheels.Length; i++)
            {
                Transform wheel = null;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == Wheels[i])
                        wheel = t;
                if (wheel == null)
                {
                    report.AppendLine($"  MISSING {Wheels[i]}");
                    ok = false;
                    continue;
                }
                Bounds bounds = wheel.GetComponent<Renderer>().bounds;
                hubs[i] = wheel.position;  // the model is instantiated at the origin, as under the car body
                radii[i] = bounds.extents.y;
                bool axis = bounds.size.x < bounds.size.y * .6f && Mathf.Abs(bounds.size.y - bounds.size.z) < .03f;
                bool centred = Vector3.Distance(bounds.center, wheel.position) < .03f;
                bool grounded = Mathf.Abs(hubs[i].y - radii[i] + .23f) < .03f;
                bool side = i % 2 == 0 ? hubs[i].x < 0f : hubs[i].x > 0f;
                ok &= axis && centred && grounded && side;
                report.AppendLine($"  {Wheels[i]}: hub {hubs[i]:F3} radius {radii[i]:F3} spin-axis-X {axis} " +
                                  $"pivot-at-hub {centred} on-ground {grounded} side {side}");
            }
            bool symmetric = Mathf.Abs(hubs[0].x + hubs[1].x) < .01f && Mathf.Abs(hubs[2].x + hubs[3].x) < .01f &&
                             Mathf.Abs(hubs[0].z - hubs[1].z) < .01f && Mathf.Abs(hubs[2].z - hubs[3].z) < .01f &&
                             hubs[0].z > hubs[2].z + 2f;
            ok &= symmetric;
            report.AppendLine($"  wheelbase {hubs[0].z - hubs[2].z:F3} front track {hubs[1].x - hubs[0].x:F3} " +
                              $"rear track {hubs[3].x - hubs[2].x:F3} symmetric {symmetric}");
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
            ok &= forward && all.size.z > 3.6f && all.size.z < 5.1f && all.size.x < 2.6f;
            Object.DestroyImmediate(car);
            report.AppendLine(ok ? "PASS" : "FAIL");
            Debug.Log(report.ToString());
            return ok;
        }

        private static void Exit(bool ok)
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
