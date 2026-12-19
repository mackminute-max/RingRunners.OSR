using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace BurnWindow.Editor
{
    internal static class AntiAliasingSetup
    {
        private const string Target = "Assets/BurnWindow/Resources/AntiAliasingResources.asset";
        private const string Package = "Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset";

        [MenuItem("RingRunners OSR/Rebuild anti-aliasing resources")]
        public static void Create()
        {
            var resources = AssetDatabase.LoadAssetAtPath<PostProcessResources>(Package);
            if (resources == null)
            {
                Debug.LogError("Post Processing resources not found at " + Package);
                EditorApplication.Exit(1);
                return;
            }
            var holder = AssetDatabase.LoadAssetAtPath<AntiAliasingResources>(Target);
            if (holder == null)
            {
                holder = ScriptableObject.CreateInstance<AntiAliasingResources>();
                AssetDatabase.CreateAsset(holder, Target);
            }
            holder.resources = resources;
            EditorUtility.SetDirty(holder);
            AssetDatabase.SaveAssets();
            Debug.Log("ANTI-ALIASING RESOURCES READY");
        }
    }
}
