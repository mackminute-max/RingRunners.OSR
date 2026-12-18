using UnityEngine;

namespace BurnWindow
{
    // Game-wide picture smoothing: the most edge samples the card offers, filtered textures, and no
    // high-range buffer, so bright lines are clamped before their edges are blended.
    internal static class Smoothing
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            QualitySettings.antiAliasing = 8;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(8, 16);
            Camera.onPreCull -= Prepare;
            Camera.onPreCull += Prepare;
        }

        private static void Prepare(Camera camera)
        {
            camera.allowHDR = false;
            camera.allowMSAA = true;
        }
    }
}
