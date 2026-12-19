using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    // The modular Ground trackside props built in Blender by tools/blender/rr_trackside_kit.py.
    // Each FBX root is the asset origin (see tools/blender/TRACKSIDE.md): Unity +Y up, +Z along the run.
    public sealed class TracksideKit
    {
        public const string Folder = "Ground/Track/RR_TRK_";
        public static readonly string[] Names =
        {
            "Barrier_Straight", "Barrier_Curve30", "Kerb_Straight", "Kerb_Curve30", "Gate_Standard", "CatchFence",
            "ImpactStack", "PitGarage", "Signage", "LightTower", "Grandstand", "Grandstand_Roof", "DomePylon",
            "Billboard_Large", "Billboard_Wide", "Road_Patch_A", "Road_Patch_B", "Road_Sealant", "Drain_Grate"
        };

        private readonly Dictionary<string, GameObject> prefabs = new();
        private readonly Dictionary<string, Material> materials;

        internal int Missing { get; private set; }

        // The enclosed-venue pieces (halls and tunnels) from tools/blender/rr_enclosed_kit.py.
        public const string EnclosedFolder = "Ground/Track/RR_ENC_";
        public static readonly string[] EnclosedNames =
        {
            "TunnelRib", "TunnelLight", "TunnelFan", "TunnelPortal", "HallColumn", "HallTruss", "HallLight", "HallBillboard"
        };

        internal TracksideKit(Dictionary<string, Material> materials) : this(materials, Folder, Names) { }

        internal TracksideKit(Dictionary<string, Material> materials, string folder, string[] names)
        {
            this.materials = materials;
            foreach (string name in names)
            {
                GameObject prefab = Resources.Load<GameObject>(folder + name);
                if (prefab == null)
                    Missing++;
                prefabs[name] = prefab;
            }
        }

        // Places one prop. Collision proxies stay hidden; solid ones become box colliders.
        internal GameObject Place(Transform parent, string name, Vector3 position, Quaternion rotation, bool solid = false)
        {
            if (!prefabs.TryGetValue(name, out GameObject prefab) || prefab == null)
                return null;
            // The imported root carries the FBX axis conversion, so it hangs under a clean placement transform.
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.SetLocalPositionAndRotation(position, rotation);
            GameObject model = Object.Instantiate(prefab, holder, false);
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.StartsWith("COL_"))
                {
                    if (solid)
                    {
                        Bounds bounds = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
                        var box = renderer.gameObject.AddComponent<BoxCollider>();
                        box.center = bounds.center;
                        box.size = bounds.size;
                    }
                    renderer.enabled = false;
                    continue;
                }
                renderer.shadowCastingMode = name.StartsWith("Kerb") ? UnityEngine.Rendering.ShadowCastingMode.Off :
                    UnityEngine.Rendering.ShadowCastingMode.On;
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && materials.TryGetValue(Key(slots[i].name), out Material material))
                        slots[i] = material;
                renderer.sharedMaterials = slots;
            }
            return holder.gameObject;
        }

        // Blender material names can pick up ".001" suffixes and Unity adds " (Instance)".
        private static string Key(string name)
        {
            int dot = name.IndexOf('.');
            if (dot >= 0) name = name.Substring(0, dot);
            int space = name.IndexOf(' ');
            return space >= 0 ? name.Substring(0, space) : name;
        }

        internal static Transform Find(GameObject placed, string child)
        {
            foreach (Transform t in placed.GetComponentsInChildren<Transform>(true))
                if (t.name == child || t.name.StartsWith(child + "."))
                    return t;
            return null;
        }
    }
}
