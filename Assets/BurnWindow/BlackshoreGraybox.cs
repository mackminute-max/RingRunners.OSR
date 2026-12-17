using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    internal sealed class BlackshoreGraybox
    {
        private readonly Transform root;
        private readonly Transform craft;
        private readonly BlackshoreScenery scenery;
        private readonly BlackshoreTr7 tr7;
        private readonly BlackshoreAtmosphere atmosphere;
        private readonly ThrusterPlume boost;
        private readonly CraftImpactEffects impacts;
        private readonly TitanTerrain terrain;
        private Vector3 previousCraftPosition;
        private Vector3 chaseOffset;

        internal Camera Camera { get; }
        internal GateObstacles Obstacles => scenery.Obstacles;
        internal CraftImpactEffects ImpactEffects => impacts;

        internal BlackshoreGraybox(Transform parent, TitanRoute route, RaceGate[] gates, TitanBuild build)
        {
            terrain = route.Terrain;
            root = TitanGeometry.Group(route.Name + " art", parent);
            var cameraObject = new GameObject("Chase Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(root, false);
            Camera = cameraObject.GetComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = terrain.Haze;
            Camera.fieldOfView = 66f;
            Camera.nearClipPlane = .25f;
            Camera.farClipPlane = terrain.IsShore ? 2350f : 2750f;

            var lightObject = new GameObject("Diffuse Titan Sun", typeof(Light));
            lightObject.transform.SetParent(root, false);
            lightObject.transform.rotation = Quaternion.LookRotation(new Vector3(.62f, -.65f, .53f));
            Light light = lightObject.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, .87f, .71f);
            light.intensity = 1.30f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .62f;
            light.shadowBias = .28f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.53f, .42f, .40f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = terrain.Haze;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = terrain.Fog;

            Material sky = TitanGeometry.ShaderMaterial("TitanSky", "Titan afternoon sky");
            if (!terrain.IsShore)
            {
                sky.SetFloat("_Environment", (int)terrain.Biome);
                sky.SetColor("_Horizon", terrain.Haze);
                sky.SetVector("_EnvironmentSun", terrain.Sun);
            }
            RenderSettings.skybox = sky;
            scenery = new BlackshoreScenery(root, route, gates);
            tr7 = new BlackshoreTr7();
            craft = tr7.Create(root, 0, build.Wing);
            boost = new ThrusterPlume(craft);
            impacts = new CraftImpactEffects(craft, terrain);
            atmosphere = new BlackshoreAtmosphere(root, terrain);
        }

        internal Transform CreateGhost() => TrialGhost.CreateModel(craft);

        internal IArcadeRival CreateRival(int index, ArcadeDifficulty difficulty, RaceGate start) =>
            new RotorcraftRival(tr7.Create(root, index), index, difficulty, start, terrain, Obstacles);

        internal void SetPose(RotorcraftFlight flight, bool snap, bool allowBoost = true)
        {
            if (snap)
                impacts.Reset();
            boost.SetFiring(allowBoost && flight.IsBoosting && !flight.Impact.Crashed, snap);
            flight.ReadRenderPose(out Vector3 position, out Quaternion attitude);
            Quaternion flightAttitude = attitude;
            impacts.Draw(flight.Impact, ref position, ref attitude);
            Vector3 forward = flightAttitude * Vector3.forward;
            Quaternion yaw = Quaternion.LookRotation(new Vector3(forward.x, 0f, forward.z));
            craft.SetPositionAndRotation(position, attitude);
            float speedBlend = Mathf.InverseLerp(RotorcraftFlight.CruiseSpeed, RotorcraftFlight.BurstSpeed, flight.Speed);
            float blend = snap ? 1f : 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
            Vector3 targetOffset = yaw * new Vector3(0f, Mathf.Lerp(6.1f, 6.6f, speedBlend), Mathf.Lerp(-12.8f, -14.5f, speedBlend));
            chaseOffset = Vector3.Lerp(chaseOffset, targetOffset, blend);
            Vector3 chase = position + chaseOffset;
            if (terrain.IsCanyon)
            {
                float center = terrain.SampleSpine(chase.z).x;
                float halfWidth = TitanTerrain.CanyonEdge(chase.z, chase.x - center) - 8f;
                chase.x = Mathf.Clamp(chase.x, center - halfWidth, center + halfWidth);
            }
            chase.y = Mathf.Max(chase.y, terrain.Surface(chase.x, chase.z) + 2.8f);
            float lookHeight = .48f + 3.5f * forward.y;
            Quaternion look = Quaternion.LookRotation(position + yaw * new Vector3(0f, lookHeight, 18f) - chase);
            float fovBlend = snap ? 1f : 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime);
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, Mathf.Lerp(66f, 84f, speedBlend), fovBlend);
            Transform camera = Camera.transform;
            camera.SetPositionAndRotation(chase, Quaternion.Slerp(camera.rotation, look, blend));
            bool moved = (position - previousCraftPosition).sqrMagnitude > .0001f;
            float clearance = position.y - terrain.Surface(position.x, position.z);
            atmosphere.Step(Camera, forward, flight.Speed, clearance, moved, snap);
            previousCraftPosition = position;
        }

        internal void SetTargetGate(int index) => scenery.SetTargetGate(index);

        internal bool TargetLightsMatch(int index) => scenery.TargetLightsMatch(index);
    }
}
