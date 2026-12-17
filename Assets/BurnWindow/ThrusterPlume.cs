using UnityEngine;
using UnityEngine.Rendering;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class ThrusterPlume
    {
        private static readonly int PowerId = Shader.PropertyToID("_Power");
        private static readonly int CoreId = Shader.PropertyToID("_Core");
        private static Mesh nozzleMesh;
        private static Material plumeMaterial;
        private static Material coreMaterial;

        private readonly Transform plume;
        private readonly Vector3 fullScale;
        private readonly MeshRenderer outer;
        private readonly MeshRenderer core;
        private readonly MaterialPropertyBlock properties = new();
        private float strength;

        internal ThrusterPlume(Transform model)
            : this(model, "TR-7 boost exhaust", new Vector3(0f, -.06f, -4.26f), Vector3.back, Vector3.one)
        {
        }

        internal ThrusterPlume(Transform model, string name, Vector3 origin, Vector3 direction, Vector3 scale)
        {
            fullScale = scale;
            if (nozzleMesh == null)
                nozzleMesh = BuildPlume();
            if (plumeMaterial == null)
            {
                plumeMaterial = ShaderMaterial("TR7Boost", "Exhaust plasma");
                coreMaterial = new Material(plumeMaterial)
                {
                    name = "Bright exhaust core",
                    renderQueue = plumeMaterial.renderQueue + 1
                };
            }

            plume = Group(name, model);
            plume.localPosition = origin;
            plume.localRotation = Quaternion.FromToRotation(Vector3.back, direction);
            outer = Model("Blue exhaust envelope", plume, nozzleMesh, plumeMaterial);
            core = Model("White-hot exhaust core", plume, nozzleMesh, coreMaterial);
            core.transform.localScale = new Vector3(.58f, .58f, .72f);
            foreach (MeshRenderer renderer in new[] { outer, core })
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            plume.gameObject.SetActive(false);
        }

        internal void SetFiring(bool firing, bool snap = false) => SetPower(firing ? 1f : 0f, snap);

        internal void SetPower(float power, bool snap = false)
        {
            float target = Mathf.Clamp01(power);
            float dt = Mathf.Min(.05f, Time.deltaTime);
            strength = snap ? target : Mathf.MoveTowards(strength, target, dt * (target > strength ? 17f : 7.5f));
            bool visible = strength > .002f;
            if (plume.gameObject.activeSelf != visible)
                plume.gameObject.SetActive(visible);
            if (!visible)
                return;

            plume.localScale = Vector3.Scale(fullScale, new Vector3(
                Mathf.Lerp(.56f, 1f, strength), Mathf.Lerp(.56f, 1f, strength), Mathf.Lerp(.20f, 1f, strength)));
            SetLayer(outer, 0f);
            SetLayer(core, 1f);
        }

        private void SetLayer(MeshRenderer layer, float coreAmount)
        {
            properties.SetFloat(PowerId, strength);
            properties.SetFloat(CoreId, coreAmount);
            layer.SetPropertyBlock(properties);
        }

        private static Mesh BuildPlume()
        {
            const int sides = 18;
            const float length = 5.4f;
            float[] depth = { 0f, .13f, .27f, .46f, .68f, .86f, 1f };
            float[] radii = { .39f, .54f, .64f, .50f, .30f, .14f, .012f };
            var mesh = new TitanMesh();
            for (int i = 0; i < depth.Length - 1; i++)
            {
                int next = i + 1;
                for (int side = 0; side < sides; side++)
                {
                    float start = (float)side / sides;
                    float end = (float)(side + 1) / sides;
                    Vector3 a = Radial(start);
                    Vector3 b = Radial(end);
                    mesh.Face(a * radii[i] + Vector3.back * (depth[i] * length),
                        b * radii[i] + Vector3.back * (depth[i] * length),
                        b * radii[next] + Vector3.back * (depth[next] * length),
                        a * radii[next] + Vector3.back * (depth[next] * length),
                        a + b, new Vector2(start, depth[i]), new Vector2(end, depth[i]),
                        new Vector2(end, depth[next]), new Vector2(start, depth[next]));
                }
            }
            return mesh.Build("Tapered exhaust plume", smooth: true);
        }

        private static Vector3 Radial(float turn)
        {
            float angle = turn * 2f * Mathf.PI;
            return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }
    }
}
