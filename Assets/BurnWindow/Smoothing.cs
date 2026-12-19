using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace BurnWindow
{
    internal enum AntiAliasingMode { Off, Msaa2, Msaa4, Msaa8, Fxaa, Smaa, Taa }

    // Game-wide picture smoothing: filtered textures, no high-range buffer (bright lines are clamped before their
    // edges are blended), and the anti-aliasing picked in Settings. MSAA is the camera's own; FXAA, SMAA and TAA
    // come from the Post Processing package, added to each game camera as it first renders.
    internal static class Smoothing
    {
        private static PostProcessResources resources;
        private static bool resourcesLoaded;

        internal static string Name(AntiAliasingMode mode) => mode switch
        {
            AntiAliasingMode.Msaa2 => "MSAA 2x",
            AntiAliasingMode.Msaa4 => "MSAA 4x",
            AntiAliasingMode.Msaa8 => "MSAA 8x",
            AntiAliasingMode.Fxaa => "FXAA",
            AntiAliasingMode.Smaa => "SMAA",
            AntiAliasingMode.Taa => "TAA",
            _ => "Off"
        };

        internal static AntiAliasingMode Next(AntiAliasingMode mode, int direction) =>
            (AntiAliasingMode)(((int)mode + direction + 7) % 7);

        private static AntiAliasingMode Mode => DevPanel.Settings.AntiAliasing;
        private static int MsaaSamples => Mode switch
        {
            AntiAliasingMode.Msaa2 => 2,
            AntiAliasingMode.Msaa4 => 4,
            AntiAliasingMode.Msaa8 => 8,
            _ => 0
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(8, 16);
            Camera.onPreCull -= Prepare;
            Camera.onPreCull += Prepare;
        }

        internal static void Apply()
        {
            QualitySettings.antiAliasing = MsaaSamples;
            foreach (Camera camera in Camera.allCameras)
                Configure(camera);
        }

        private static void Prepare(Camera camera)
        {
            camera.allowHDR = false;
            Configure(camera);
        }

        private static void Configure(Camera camera)
        {
            camera.allowMSAA = MsaaSamples > 0;
            if (camera.targetTexture != null || camera.cameraType != CameraType.Game)
                return;
            PostProcessLayer.Antialiasing wanted = Mode switch
            {
                AntiAliasingMode.Fxaa => PostProcessLayer.Antialiasing.FastApproximateAntialiasing,
                AntiAliasingMode.Smaa => PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing,
                AntiAliasingMode.Taa => PostProcessLayer.Antialiasing.TemporalAntialiasing,
                _ => PostProcessLayer.Antialiasing.None
            };
            var layer = camera.GetComponent<PostProcessLayer>();
            if (wanted == PostProcessLayer.Antialiasing.None)
            {
                if (layer != null && layer.enabled)
                    layer.enabled = false;
                return;
            }
            if (layer == null)
            {
                if (!resourcesLoaded)
                {
                    resourcesLoaded = true;
                    resources = Resources.Load<AntiAliasingResources>("AntiAliasingResources")?.resources;
                    if (resources == null)
                        Debug.LogWarning("Post-process anti-aliasing resources are missing; FXAA, SMAA and TAA are off.");
                }
                if (resources == null)
                    return;
                layer = camera.gameObject.AddComponent<PostProcessLayer>();
                layer.Init(resources);
                layer.volumeLayer = 0;
                layer.fastApproximateAntialiasing.keepAlpha = false;
                layer.subpixelMorphologicalAntialiasing.quality = SubpixelMorphologicalAntialiasing.Quality.High;
            }
            if (!layer.enabled)
                layer.enabled = true;
            layer.antialiasingMode = wanted;
        }
    }
}
