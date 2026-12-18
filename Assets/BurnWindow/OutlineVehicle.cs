using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    // Marks a craft or car model so the comic outline can give it its own line weight.
    internal sealed class OutlineVehicle : MonoBehaviour
    {
        internal static readonly List<OutlineVehicle> All = new();
        private static readonly int Flag = Shader.PropertyToID("_OutlineVehicle");
        private static MaterialPropertyBlock block;
        private bool applied;

        internal static void Mark(Component root)
        {
            if (root != null && !root.TryGetComponent<OutlineVehicle>(out _))
                root.gameObject.AddComponent<OutlineVehicle>();
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        // Property blocks reach the replacement shader without touching the model's materials.
        internal void Apply()
        {
            if (applied)
                return;
            applied = true;
            block ??= new MaterialPropertyBlock();
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            {
                part.GetPropertyBlock(block);
                block.SetFloat(Flag, 1f);
                part.SetPropertyBlock(block);
            }
        }
    }
}
