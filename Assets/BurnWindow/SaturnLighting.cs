using UnityEngine;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal enum SaturnEnvironment { Survey, Division, EdgeWaves, IceWakes, Shadow, Streamers }

    internal readonly struct SaturnLighting
    {
        internal const float Scale = .00028f;
        internal const float PlanetRadius = 2.14f;
        internal readonly float Plane;
        private readonly Vector3 center;
        private readonly Vector3 sun;
        private readonly SaturnEnvironment environment;

        private SaturnLighting(SaturnEnvironment environment, float plane, Vector2 planet, Vector3 sun)
        {
            this.environment = environment;
            Plane = plane;
            center = new Vector3(planet.x, plane * Scale, planet.y);
            this.sun = sun.normalized;
        }

        internal static SaturnLighting For(SaturnEnvironment environment) => environment switch
        {
            SaturnEnvironment.Division => new(environment, -44f, new(3.3f, 4.2f), new(-.62f, .36f, -.66f)),
            SaturnEnvironment.EdgeWaves => new(environment, -51f, new(-3.7f, 4.6f), new(-.55f, .18f, -.81f)),
            SaturnEnvironment.IceWakes => new(environment, -58f, new(2.65f, 4.55f), new(-.69f, .52f, -.52f)),
            SaturnEnvironment.Shadow => new(environment, -52f, new(-2.7f, 5.7f), new(-.75f, .10f, .65f)),
            SaturnEnvironment.Streamers => new(environment, -46f, new(-3.22f, 5.35f), new(-.52f, .50f, .69f)),
            _ => new(environment, -47f, new(-3.58f, 4.9f), new(-.42f, .49f, -.76f))
        };

        internal Material MakeSky()
        {
            Material sky = Configure(ShaderMaterial("SaturnRings", "Saturn and its rings"));
            sky.SetFloat("_RingProfile", (int)environment);
            return sky;
        }

        internal Material Illuminate(Material material)
        {
            Configure(material);
            material.SetFloat("_SaturnSpace", 1f);
            return material;
        }

        internal Material MakeIce(string name, Color color, bool drifting = false)
        {
            Material material = Configure(ShaderMaterial("SaturnIce", name));
            material.color = color;
            material.SetFloat("_Drift", drifting ? 1f : 0f);
            material.SetFloat("_EclipseReadability", environment == SaturnEnvironment.Shadow ? (drifting ? .24f : 1f) : 0f);
            return material;
        }

        internal Material IlluminateDebris(Material material)
        {
            Illuminate(material);
            if (environment == SaturnEnvironment.Shadow)
                material.SetFloat("_EclipseReadability", 1f);
            return material;
        }

        internal Material Configure(Material material)
        {
            material.SetVector("_SaturnCenter", center);
            material.SetVector("_SaturnSun", sun);
            material.SetFloat("_SaturnScale", Scale);
            material.SetFloat("_SaturnRadius", PlanetRadius);
            return material;
        }
    }
}
