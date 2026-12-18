using System.Text;
using UnityEditor;
using UnityEngine;

namespace BurnWindow.Editor
{
    // Batchmode check that the imported trackside kit arrives in meters with +Z along the run:
    // Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod BurnWindow.Editor.TrackKitCheck.Run
    public static class TrackKitCheck
    {
        [MenuItem(GameProfile.Title + "/Check Trackside Kit")]
        public static void Run()
        {
            var report = new StringBuilder("Trackside kit check\n");
            bool ok = true;
            foreach (string name in TracksideKit.Names)
            {
                GameObject prefab = Resources.Load<GameObject>(TracksideKit.Folder + name);
                if (prefab == null)
                {
                    report.AppendLine($"  MISSING {name}");
                    ok = false;
                    continue;
                }
                GameObject copy = Object.Instantiate(prefab);
                Bounds all = new(copy.transform.position, Vector3.zero);
                foreach (Renderer r in copy.GetComponentsInChildren<Renderer>())
                    if (!r.name.StartsWith("COL_"))
                        all.Encapsulate(r.bounds);
                report.AppendLine($"  {name}: root rot {copy.transform.localEulerAngles:F1} scale {copy.transform.lossyScale:F3} bounds {all.center:F2} size {all.size:F2}");
                foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Socket_") || t.name.StartsWith("Lamp") || t.name == "Display_Face" || t.name == "Sign_Face")
                        report.AppendLine($"    {t.name}: pos {t.position:F3} fwd {t.forward:F2} up {t.up:F2}");
                Object.DestroyImmediate(copy);
            }
            Debug.Log(report.ToString());
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
