using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    // The offroad props built in Blender by tools/blender/rr_offroad_kit.py (see tools/blender/OFFROAD.md), from Mack's
    // Titan offroad terrain handoff. Each FBX root is the asset origin: Unity +Y up, +Z along the run. Collision proxies
    // are COL_ meshes: they are hidden, and become colliders as the placement asks.
    public sealed class OffroadKit
    {
        public const string Folder = "Ground/Offroad/RR_OFR_";
        public static readonly string[] Names =
        {
            "MarkerPost", "Boulder_1", "Boulder_2_5", "Boulder_5", "Outcrop_8", "Outcrop_15", "Rubble",
            "JumpRamp_S", "JumpRamp_L", "Bale_Straight", "Bale_Curve30", "Bale_Stack", "Gate_Checkpoint", "Gate_Start",
            "Ford_Bank", "Ford_Bed", "Ford_DepthPost", "Ford_Liquid", "Ford_Footbridge", "TapeStake", "Tape_Taut",
            "Tape_Sag", "Tape_Flutter", "Cliff_6", "Cliff_12", "Cliff_20", "Cliff_Cap", "Cliff_Toe", "Platform_S",
            "Platform_L", "Outpost_Hab", "Outpost_Airlock", "Outpost_Connector", "BeaconMast", "Berm_Ice_Straight",
            "Berm_Ice_Curve30", "Berm_Plank_Straight", "Berm_Plank_Curve30", "IceSlab_2", "IceSlab_4", "IceRidge_6",
            "IceRidge_8", "Pebbles", "LandingDeck"
        };

        internal enum Collision
        {
            None,
            // Box colliders from the proxies' bounds.
            Solid,
            // Convex hulls from the proxies, for rocks and cliffs.
            Hull,
            // Only the drivable surface (COL_Drive) collides, as a smooth mesh.
            Drive
        }

        private readonly Dictionary<string, GameObject> prefabs = new();
        private readonly HashSet<string> missing = new();
        private readonly Dictionary<string, Material> materials;
        private readonly Dictionary<Collider, SurfaceKind> drive = new();
        private readonly Dictionary<Mesh, Mesh> hulls = new();

        internal int Missing => missing.Count;

        internal OffroadKit(Dictionary<string, Material> materials) => this.materials = materials;

        private GameObject Prefab(string name)
        {
            if (prefabs.TryGetValue(name, out GameObject prefab))
                return prefab;
            prefab = Resources.Load<GameObject>(Folder + name);
            prefabs[name] = prefab;
            if (prefab == null)
                missing.Add(name);
            return prefab;
        }

        internal static bool Exists(string name) => Resources.Load<GameObject>(Folder + name) != null;

        internal bool IsDrive(Collider collider) => drive.ContainsKey(collider);
        internal SurfaceKind DriveSurface(Collider collider) => drive.TryGetValue(collider, out SurfaceKind kind) ? kind : SurfaceKind.Dirt;

        internal GameObject Place(Transform parent, string name, Vector3 position, Quaternion rotation, Collision collision,
            Vector3? scale = null)
        {
            GameObject prefab = Prefab(name);
            if (prefab == null)
                return null;
            // The imported root carries the FBX axis conversion, so it hangs under a clean placement transform.
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(position, rotation);
            holder.localScale = scale ?? Vector3.one;
            GameObject model = Object.Instantiate(prefab, holder, false);
            bool slush = false;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.StartsWith("COL_"))
                {
                    renderer.enabled = false;
                    AddCollider(renderer, collision, ref slush);
                    continue;
                }
                renderer.shadowCastingMode = name.StartsWith("Tape") || name == "Ford_Liquid" || name == "Pebbles"
                    ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null)
                        continue;
                    string key = Key(slots[i].name);
                    if (key == "MAT_RR_OFR_Slush")
                        slush = true;
                    if (materials.TryGetValue(key, out Material material))
                        slots[i] = material;
                }
                renderer.sharedMaterials = slots;
            }
            if (slush)
                foreach (Collider c in holder.GetComponentsInChildren<Collider>())
                    if (drive.ContainsKey(c))
                        drive[c] = SurfaceKind.Slush;
            return holder.gameObject;
        }

        private void AddCollider(Renderer renderer, Collision collision, ref bool slush)
        {
            Mesh mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null || collision == Collision.None)
                return;
            bool isDrive = renderer.name.StartsWith("COL_Drive");
            if (collision == Collision.Drive && !isDrive)
                return;
            if (isDrive)
            {
                var surface = renderer.gameObject.AddComponent<MeshCollider>();
                surface.sharedMesh = mesh;
                drive[surface] = SurfaceKind.Dirt;
                return;
            }
            if (collision == Collision.Hull)
            {
                var hull = renderer.gameObject.AddComponent<MeshCollider>();
                hull.sharedMesh = mesh;
                hull.convex = true;
                return;
            }
            var box = renderer.gameObject.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
        }

        // The meshes and materials of an asset's parts whose names start with prefix (the pebble set).
        internal List<(Mesh Mesh, Material Material)> PartMeshes(string asset, string prefix)
        {
            var result = new List<(Mesh, Material)>();
            GameObject prefab = Prefab(asset);
            if (prefab == null)
                return result;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith(prefix) || filter.sharedMesh == null)
                    continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                Material material = renderer != null && renderer.sharedMaterial != null &&
                    materials.TryGetValue(Key(renderer.sharedMaterial.name), out Material m) ? m : materials["MAT_RR_OFR_Rock"];
                // Pebble meshes are stored in the FBX's axes; bake the part's own rotation and scale so they stand upright.
                Mesh baked = Object.Instantiate(filter.sharedMesh);
                Matrix4x4 local = Matrix4x4.TRS(Vector3.zero, filter.transform.rotation, filter.transform.lossyScale);
                var vertices = baked.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = local.MultiplyPoint3x4(vertices[i]);
                baked.vertices = vertices;
                baked.RecalculateNormals();
                baked.RecalculateBounds();
                result.Add((baked, material));
            }
            return result;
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
            if (placed == null)
                return null;
            foreach (Transform t in placed.GetComponentsInChildren<Transform>(true))
                if (t.name == child || t.name.StartsWith(child + "."))
                    return t;
            return null;
        }
    }
}
