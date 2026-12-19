using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace BurnWindow
{
    /// <summary>Points the runtime at the Post Processing package's shaders so FXAA, SMAA and TAA can be added in code.
    /// The asset lives in Resources; BurnWindow.Editor.AntiAliasingSetup.Create rebuilds it.</summary>
    public sealed class AntiAliasingResources : ScriptableObject
    {
        public PostProcessResources resources;
    }
}
