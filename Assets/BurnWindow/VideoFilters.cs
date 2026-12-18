using UnityEngine;

namespace BurnWindow
{
    // Optional picture filters on the 3D view. The on-screen displays are drawn afterwards and stay crisp.
    [RequireComponent(typeof(Camera))]
    internal sealed class VideoFilters : MonoBehaviour
    {
        private static Camera[] cameras = new Camera[8];
        private static Material material;
        private static Shader geometryShader;
        private Camera view, geometryCamera;

        internal static bool Wanted => DevPanel.Settings.Outline || DevPanel.Settings.Painted || DevPanel.Settings.Crt;

        // Called every frame: puts the filters on whichever cameras draw to the screen, only while one is switched on.
        internal static void Attach()
        {
            if (Application.isBatchMode)
                return;
            bool wanted = Wanted;
            if (cameras.Length < Camera.allCamerasCount)
                cameras = new Camera[Camera.allCamerasCount];
            int count = Camera.GetAllCameras(cameras);
            for (int i = 0; i < count; i++)
            {
                Camera camera = cameras[i];
                if (camera.targetTexture != null)
                    continue;
                if (camera.TryGetComponent(out VideoFilters filters))
                    filters.enabled = wanted;
                else if (wanted)
                    camera.gameObject.AddComponent<VideoFilters>();
            }
        }

        private void Awake() => view = GetComponent<Camera>();

        private void OnDestroy()
        {
            if (geometryCamera != null)
                Destroy(geometryCamera.gameObject);
        }

        private static bool Load()
        {
            if (material != null)
                return true;
            Shader filters = Resources.Load<Shader>("VideoFilters");
            geometryShader = Resources.Load<Shader>("VideoGeometry");
            if (filters == null || geometryShader == null || !filters.isSupported)
                return false;
            material = new Material(filters) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            ControllerTuning settings = DevPanel.Settings;
            if (!Load() || !Wanted)
            {
                Graphics.Blit(source, destination);
                return;
            }

            RenderTexture current = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            RenderTexture next = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            Graphics.Blit(source, current);
            if (settings.Painted)
            {
                material.SetFloat("_Strength", settings.PaintedStrength);
                material.SetFloat("_Radius", Mathf.Lerp(2f, 7f, settings.PaintedStrength) * source.height / 1080f);
                Graphics.Blit(current, next, material, 0);
                (current, next) = (next, current);
            }
            if (settings.Outline)
            {
                RenderTexture geometry = DrawGeometry(source.width, source.height);
                float scale = source.height / 1080f;
                material.SetTexture("_Geometry", geometry);
                material.SetFloat("_VehicleRadius", settings.VehicleLine * scale * .6f);
                material.SetFloat("_TrackRadius", settings.TrackLine * scale * .6f);
                Graphics.Blit(current, next, material, 1);
                (current, next) = (next, current);
                RenderTexture.ReleaseTemporary(geometry);
            }
            if (settings.Crt)
            {
                material.SetFloat("_Strength", settings.CrtStrength);
                Graphics.Blit(current, next, material, 2);
                (current, next) = (next, current);
            }
            Graphics.Blit(current, destination);
            RenderTexture.ReleaseTemporary(current);
            RenderTexture.ReleaseTemporary(next);
        }

        // Draws the solid scenery once more, recording only its shape.
        private RenderTexture DrawGeometry(int width, int height)
        {
            foreach (OutlineVehicle vehicle in OutlineVehicle.All)
                vehicle.Apply();
            if (geometryCamera == null)
            {
                geometryCamera = new GameObject("Outline geometry", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave }
                    .GetComponent<Camera>();
                geometryCamera.enabled = false;
            }
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Linear);
            target.filterMode = FilterMode.Point;
            geometryCamera.CopyFrom(view);
            geometryCamera.enabled = false;
            geometryCamera.targetTexture = target;
            geometryCamera.clearFlags = CameraClearFlags.SolidColor;
            geometryCamera.backgroundColor = Color.clear;
            geometryCamera.allowMSAA = false;
            geometryCamera.allowHDR = false;
            geometryCamera.RenderWithShader(geometryShader, "RenderType");
            geometryCamera.targetTexture = null;
            return target;
        }
    }
}
