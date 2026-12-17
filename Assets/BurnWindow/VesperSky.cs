using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    internal sealed partial class VesperCity
    {
        private const float DomeRadius = 2360f;
        private const float DomeHeight = 1060f;

        private void BuildHorizon()
        {
            Material sky = SaturnLighting.For(SaturnEnvironment.Survey).MakeSky();
            sky.SetFloat("_SaturnScale", 0f);
            sky.SetVector("_SaturnCenter", new Vector3(-1.5f, 3.4f, 9.8f));
            sky.SetVector("_SaturnSun", new Vector3(-.51f, .44f, -.74f).normalized);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.29f, .37f, .52f);
            RenderSettings.ambientEquatorColor = new Color(.28f, .22f, .35f);
            RenderSettings.ambientGroundColor = new Color(.10f, .12f, .18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.08f, .11f, .19f);
            RenderSettings.fogDensity = .00048f;

            var fixture = new GameObject("Saturn night fill", typeof(Light));
            fixture.transform.SetParent(root, false);
            fixture.transform.rotation = Quaternion.Euler(30f, -24f, 0f);
            Light lamp = fixture.GetComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.color = new Color(.60f, .72f, 1f);
            lamp.intensity = .69f;
            lamp.shadows = LightShadows.None;

            Material ribs = Glow("Dome ribs", new Color(.115f, .224f, .348f), .61f);
            Material rim = Glow("Pressure seal", new Color(.26f, .47f, .67f), .78f);
            Material glass = new Material(Resources.Load<Shader>("VesperDomeGlass")) { name = "Dome glazing" };
            Material exterior = GroundCourse.Material(new Color(.224f, .126f, .124f));

            const int around = 120;
            const int rings = 14;
            var glazing = new Geometry();
            for (int layer = 0; layer < rings; layer++)
            {
                float p = Mathf.Lerp(0f, Mathf.PI * .5f, layer / (float)rings);
                float q = Mathf.Lerp(0f, Mathf.PI * .5f, (layer + 1f) / rings);
                for (int i = 0; i < around; i++)
                {
                    float a = i * 2f * Mathf.PI / around;
                    float b = (i + 1) * 2f * Mathf.PI / around;
                    glazing.Quad(Dome(a, p), Dome(a, q), Dome(b, q), Dome(b, p));
                }
            }
            glazing.Create(root, "Dome glazing", glass);

            for (int i = 0; i < around; i++)
            {
                float a = i * 2f * Mathf.PI / around;
                float b = (i + 1) * 2f * Mathf.PI / around;
                foreach (float pitch in new[] { .027f, .21f, .48f, .80f, 1.1f })
                    Beam(Dome(a, pitch), Dome(b, pitch), pitch < .04f ? 11f : 3.1f, pitch < .04f ? 6f : 2.8f,
                        pitch < .04f ? rim : ribs);

                if (i % 6 == 0)
                {
                    for (int j = 1; j <= 30; j++)
                    {
                        float pitch = j * Mathf.PI / 60f;
                        Beam(Dome(a, pitch - Mathf.PI / 60f), Dome(a, pitch), 6.1f, 3.6f, ribs);
                        if (j % 7 == 0)
                            Box(Dome(a, pitch), new Vector3(5f, 5f, 5f), i % 12 == 0 ? pale : rose);
                    }
                }

                if (i % 3 == 0)
                {
                    Vector3 outside = new(Mathf.Sin(a) * (2770f + (i % 4) * 107f), -66f,
                        Mathf.Cos(a) * (2770f + (i % 4) * 107f));
                    Batch(exterior).Box(outside, new Vector3(340f, random.Next(55, 220), random.Next(170, 370)),
                        Quaternion.Euler(random.Next(-10, 10), a * Mathf.Rad2Deg, random.Next(-9, 9)));
                }
            }
        }

        private static Vector3 Dome(float bearing, float pitch)
        {
            float horizontal = DomeRadius * Mathf.Cos(pitch);
            return new Vector3(Mathf.Sin(bearing) * horizontal, DomeHeight * Mathf.Sin(pitch) - 8f,
                Mathf.Cos(bearing) * horizontal);
        }
    }
}
