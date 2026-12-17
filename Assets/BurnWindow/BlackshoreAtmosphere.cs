using UnityEngine;

namespace BurnWindow
{
    internal sealed class BlackshoreAtmosphere
    {
        private const int HazeCount = 82;
        private const int AirCount = 156;
        private static readonly Color WarmHaze = new(1.0f, .58f, .31f);
        private static readonly Color AirGlint = new(1.0f, .78f, .47f);

        private struct Mote
        {
            internal Vector3 Position;
            internal float Size;
            internal float Phase;
        }

        private readonly System.Random random = new(774910);
        private readonly Mote[] motes = new Mote[HazeCount + AirCount];
        private readonly Vector3[] vertices;
        private readonly Color[] colors;
        private readonly Mesh mesh;
        private readonly TitanTerrain terrain;
        private float flyingSpeed;
        private float airTime;

        internal BlackshoreAtmosphere(Transform parent, TitanTerrain terrain)
        {
            this.terrain = terrain;
            vertices = new Vector3[motes.Length * 4];
            colors = new Color[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var indices = new int[motes.Length * 6];
            for (int i = 0; i < motes.Length; i++)
            {
                int vertex = i * 4;
                uv[vertex] = Vector2.zero;
                uv[vertex + 1] = Vector2.right;
                uv[vertex + 2] = Vector2.one;
                uv[vertex + 3] = Vector2.up;
                int index = i * 6;
                indices[index] = vertex;
                indices[index + 1] = vertex + 1;
                indices[index + 2] = vertex + 2;
                indices[index + 3] = vertex;
                indices[index + 4] = vertex + 2;
                indices[index + 5] = vertex + 3;
            }

            mesh = new Mesh { name = "Atmospheric streamers and haze" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = indices;
            var material = TitanGeometry.ShaderMaterial("TitanAir", "Suspended Titan haze");
            var renderer = TitanGeometry.Model("World-space haze and speed particles", parent, mesh, material);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Step(Camera camera, Vector3 flightDirection, float speed, float clearance, bool moved, bool reset)
        {
            Transform eye = camera.transform;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (reset)
            {
                flyingSpeed = 0f;
                airTime = 0f;
            }
            else if (dt > 0f)
            {
                flyingSpeed = Mathf.MoveTowards(flyingSpeed, moved ? speed : 0f, 130f * dt);
                airTime += dt;
            }

            float motionWeight = Mathf.InverseLerp(14f, RotorcraftFlight.FullPowerSpeed, flyingSpeed);
            float boostWeight = Mathf.InverseLerp(RotorcraftFlight.FullPowerSpeed, RotorcraftFlight.BurstSpeed, flyingSpeed);
            float groundHaze = 1f - .43f * Mathf.InverseLerp(12f, 90f, clearance);
            bool dusty = terrain.Biome == TitanBiome.Frost;
            bool storm = terrain.Biome == TitanBiome.Basalt;
            Vector3 wind = (dusty ? new Vector3(11f, .04f, -3.6f) : new Vector3(2.9f, .075f, -1.6f)) * dt;
            Vector3 rainFall = new(6.5f, -28f, -4.5f);
            float aspect = camera.aspect;

            for (int i = 0; i < motes.Length; i++)
            {
                bool haze = i < HazeCount;
                bool rain = storm && i >= HazeCount + AirCount / 2;
                ref Mote mote = ref motes[i];
                Vector3 relative = mote.Position - eye.position;
                float depth = Vector3.Dot(relative, eye.forward);
                if (reset || depth < 1.6f || relative.sqrMagnitude > 44000f ||
                    (rain && relative.y < -23f) || (dusty && haze && Mathf.Abs(relative.x) > 115f))
                {
                    Place(ref mote, eye, aspect, haze, rain, dusty, reset);
                    relative = mote.Position - eye.position;
                    depth = Vector3.Dot(relative, eye.forward);
                }
                else
                {
                    mote.Position += rain ? rainFall * dt : wind * (haze ? 1f : 1.5f);
                }

                float side = Vector3.Dot(relative, eye.right);
                float vertical = Vector3.Dot(relative, eye.up);
                float screenRadius = new Vector2(side, vertical * aspect).magnitude / Mathf.Max(1f, depth);
                float awayFromGates = Mathf.SmoothStep(.21f, 1f, Mathf.InverseLerp(.12f, .65f, screenRadius));
                float inFront = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, haze ? 18f : 9f, depth));
                float pulse = .78f + .22f * Mathf.Sin(mote.Phase + airTime * .9f);
                Vector3 across;
                Vector3 up;
                Color tint;
                if (haze)
                {
                    across = eye.right * mote.Size * (dusty ? 2.5f : 1.65f);
                    up = eye.up * mote.Size * (dusty ? .23f : .31f);
                    tint = dusty ? new Color(.73f, .46f, .27f) :
                        terrain.IsShore ? WarmHaze : Color.Lerp(terrain.Haze, WarmHaze, .42f);
                    tint.a = (dusty ? .236f : .105f) + .20f * motionWeight;
                    tint.a *= groundHaze * awayFromGates * inFront * pulse;
                }
                else if (rain)
                {
                    across = rainFall.normalized * mote.Size * .85f;
                    up = Vector3.Cross(relative.normalized, rainFall.normalized).normalized * .047f;
                    tint = new Color(.78f, .69f, .58f, (.30f + .17f * motionWeight) * inFront * pulse);
                }
                else
                {
                    Vector3 sight = relative.normalized;
                    Vector3 perpendicular = Vector3.Cross(sight, flightDirection).normalized;
                    across = flightDirection * mote.Size * (.36f + motionWeight * 3.4f + boostWeight * 2.4f);
                    up = perpendicular * (.056f + .055f * motionWeight) * mote.Size;
                    tint = AirGlint;
                    tint.a = motionWeight * (.27f + boostWeight * .32f) * awayFromGates * inFront * pulse;
                }

                int vertex = i * 4;
                Vector3 center = mote.Position;
                vertices[vertex] = center - across - up;
                vertices[vertex + 1] = center + across - up;
                vertices[vertex + 2] = center + across + up;
                vertices[vertex + 3] = center - across + up;
                colors[vertex] = colors[vertex + 1] = colors[vertex + 2] = colors[vertex + 3] = tint;
            }

            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.bounds = new Bounds(eye.position, Vector3.one * 620f);
        }

        private void Place(ref Mote mote, Transform eye, float aspect, bool haze, bool rain, bool dusty, bool reset)
        {
            float depth = haze ? Between(reset ? 8f : 24f, 120f) : Between(reset ? 3f : 19f, 78f);
            float x = Between(-.71f, .71f) * aspect * depth;
            float y = rain ? Between(-.25f, .85f) * depth + 8f :
                Between(haze ? -.58f : -.72f, haze ? .28f : .66f) * depth;
            mote.Position = eye.position + eye.forward * depth + eye.right * x + eye.up * y;
            float surface = terrain.Surface(mote.Position.x, mote.Position.z);
            float nearGround = surface + Between(.6f, haze ? 5f : 11f);
            mote.Position.y = haze && dusty ? nearGround + Between(0f, 14f) : Mathf.Max(mote.Position.y, nearGround);
            mote.Size = rain ? Between(.85f, 2.8f) : haze ? Between(3.5f, dusty ? 24f : 15f) : Between(.48f, 1.8f);
            mote.Phase = Between(0f, 2f * Mathf.PI);
        }

        private float Between(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
