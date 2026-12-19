using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    // What cars leave on Dunehammer (plans/offroad-course.md, section 5): fresh tyre tracks as tread strips laid at each
    // contact patch (darker and wider when sliding, a different look per surface, fading over about a minute), a worn
    // racing line painted into a wear map that the terrain shader darkens, and dust, gravel spray, frost and splash.
    internal sealed class OffroadEffects : MonoBehaviour
    {
        private const float StampSpacing = .45f;
        private const float FadeSeconds = 60f;
        private int WearSize = 1024;

        private sealed class Car
        {
            internal GroundDriving Driving;
            internal Mesh Mesh;
            internal Vector3[] Vertices;
            internal Color32[] Colors;
            internal Vector2[] Uvs, Births;
            internal int Next, Capacity;
            internal bool Dirty;
            internal readonly Vector3[] Last = new Vector3[4];
            internal readonly bool[] Had = new bool[4];
            internal readonly float[] Along = new float[4];
            internal float Width;
        }

        private readonly List<Car> cars = new();
        private Material trackMaterial;
        private ParticleSystem dust;
        private Texture2D wear;
        private byte[] wearPixels, bedded;
        private bool wearDirty;
        private float wearApplyAt;
        private Rect wearRect;
        internal int Stamps { get; private set; }
        internal readonly int[] SurfaceStamps = new int[6];

        internal Texture Wear => wear;
        internal Rect WearRect => wearRect;

        internal static OffroadEffects Create(Transform root, Rect wearArea, int wearSize = 1024)
        {
            var effects = new GameObject("Tyre tracks and dust").AddComponent<OffroadEffects>();
            effects.transform.SetParent(root, false);
            effects.wearRect = wearArea;
            effects.WearSize = wearSize;
            effects.Build();
            return effects;
        }

        private void Build()
        {
            trackMaterial = new Material(Resources.Load<Shader>("OffroadTrack")) { name = "Tyre tracks", mainTexture = OffroadTextures.Tread() };
            trackMaterial.SetFloat("_FadeSeconds", FadeSeconds);
            wear = new Texture2D(WearSize, WearSize, TextureFormat.R8, false, true)
            {
                name = "Racing line wear", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            wearPixels = new byte[WearSize * WearSize];
            wear.SetPixelData(wearPixels, 0);
            wear.Apply(false);
            dust = CreateDust();
        }

        // Each car gets one track mesh; the player keeps more of its tracks than the rivals.
        internal void Register(GroundDriving driving, bool player, float wheelRadius)
        {
            int capacity = player ? 2400 : 700;
            var car = new Car
            {
                Driving = driving,
                Capacity = capacity,
                Vertices = new Vector3[capacity * 4],
                Colors = new Color32[capacity * 4],
                Uvs = new Vector2[capacity * 4],
                Births = new Vector2[capacity * 4],
                Width = Mathf.Clamp(wheelRadius * .9f, .26f, .5f),
                Mesh = new Mesh { name = "Tyre tracks" }
            };
            for (int i = 0; i < car.Births.Length; i++)
                car.Births[i] = new Vector2(-1000f, 0f);
            car.Mesh.indexFormat = IndexFormat.UInt32;
            car.Mesh.SetVertices(car.Vertices);
            car.Mesh.SetColors(car.Colors);
            car.Mesh.SetUVs(0, car.Uvs);
            car.Mesh.SetUVs(1, car.Births);
            var triangles = new int[capacity * 6];
            for (int i = 0; i < capacity; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            car.Mesh.SetTriangles(triangles, 0);
            car.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            var host = new GameObject("Tracks", typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(transform, false);
            host.GetComponent<MeshFilter>().sharedMesh = car.Mesh;
            var renderer = host.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = trackMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            cars.Add(car);
        }

        // A new race: fresh ground.
        // Lays down the course's existing wear before any car runs: amount(x, z) in 0..1 at each map texel.
        internal void Bed(System.Func<float, float, float> amount)
        {
            bedded = new byte[wearPixels.Length];
            System.Threading.Tasks.Parallel.For(0, WearSize, row =>
            {
                for (int col = 0; col < WearSize; col++)
                {
                    float x = wearRect.x + (col + .5f) / WearSize * wearRect.width;
                    float z = wearRect.y + (row + .5f) / WearSize * wearRect.height;
                    bedded[row * WearSize + col] = (byte)(Mathf.Clamp01(amount(x, z)) * 200f);
                }
            });
            System.Array.Copy(bedded, wearPixels, wearPixels.Length);
            wear.SetPixelData(wearPixels, 0);
            wear.Apply(false);
            long total = 0;
            int marked = 0;
            foreach (byte b in bedded)
            {
                total += b;
                marked += b > 20 ? 1 : 0;
            }
            Debug.Log($"Dunehammer racing line bedded: {marked} texels marked, mean {total / (float)bedded.Length:F1}");
        }

        internal void ResetTracks()
        {
            foreach (Car car in cars)
            {
                for (int i = 0; i < car.Births.Length; i++)
                    car.Births[i] = new Vector2(-1000f, 0f);
                for (int w = 0; w < 4; w++)
                    car.Had[w] = false;
                car.Dirty = true;
            }
            if (bedded != null)
                System.Array.Copy(bedded, wearPixels, wearPixels.Length);
            else
                System.Array.Clear(wearPixels, 0, wearPixels.Length);
            wearDirty = true;
            Stamps = 0;
            System.Array.Clear(SurfaceStamps, 0, SurfaceStamps.Length);
            dust.Clear();
        }

        private void LateUpdate()
        {
            float now = Time.timeSinceLevelLoad;
            foreach (Car car in cars)
            {
                GroundDriving driving = car.Driving;
                if (driving?.Body == null)
                    continue;
                float speed = driving.Speed;
                for (int w = 0; w < driving.WheelCount && w < 4; w++)
                {
                    if (!driving.WheelContact(w, out Vector3 point, out Vector3 normal, out float slip, out SurfaceKind kind, out float load) ||
                        speed < 1.2f)
                    {
                        car.Had[w] = false;
                        continue;
                    }
                    Vector3 at = point + normal * .025f;
                    if (!car.Had[w])
                    {
                        car.Last[w] = at;
                        car.Had[w] = true;
                        continue;
                    }
                    Vector3 step = at - car.Last[w];
                    if (step.sqrMagnitude < StampSpacing * StampSpacing)
                        continue;
                    if (step.sqrMagnitude > 9f)
                    {
                        // A jump or a reset: start a new run.
                        car.Last[w] = at;
                        continue;
                    }
                    float sliding = Mathf.InverseLerp(5f, 25f, slip);
                    Stamp(car, car.Last[w], at, normal, kind, sliding, now, ref car.Along[w]);
                    Paint(at, sliding);
                    SurfaceStamps[(int)kind]++;
                    Stamps++;
                    Spray(at, driving.Body.linearVelocity, kind, speed, sliding);
                    car.Last[w] = at;
                }
                if (car.Dirty)
                {
                    car.Mesh.SetVertices(car.Vertices);
                    car.Mesh.SetColors(car.Colors);
                    car.Mesh.SetUVs(0, car.Uvs);
                    car.Mesh.SetUVs(1, car.Births);
                    car.Dirty = false;
                }
            }
            if (wearDirty && now >= wearApplyAt)
            {
                wear.SetPixelData(wearPixels, 0);
                wear.Apply(false);
                wearDirty = false;
                wearApplyAt = now + .3f;
            }
        }

        private static Color32 TrackColor(SurfaceKind kind, float sliding) => kind switch
        {
            // Dark packed ruts in dirt; scattered gravel lines; pale scratches on ice; dark wet trails out of the ford.
            SurfaceKind.Dirt => new Color32(70, 50, 36, (byte)(120 + 90 * sliding)),
            SurfaceKind.Gravel => new Color32(60, 50, 44, (byte)(95 + 80 * sliding)),
            SurfaceKind.Ice => new Color32(235, 240, 245, (byte)(50 + 90 * sliding)),
            SurfaceKind.Slush => new Color32(25, 18, 14, 200),
            SurfaceKind.Rock => new Color32(40, 36, 34, (byte)(30 + 60 * sliding)),
            _ => new Color32(20, 20, 20, (byte)(40 * sliding))
        };

        private void Stamp(Car car, Vector3 from, Vector3 to, Vector3 normal, SurfaceKind kind, float sliding, float now,
            ref float along)
        {
            Vector3 direction = (to - from).normalized;
            Vector3 side = Vector3.Cross(normal, direction).normalized * (car.Width * (1f + .5f * sliding) * .5f);
            // A little overlap so the strip reads as continuous.
            Vector3 start = from - direction * .06f;
            int v = car.Next * 4;
            car.Vertices[v] = start - side;
            car.Vertices[v + 1] = start + side;
            car.Vertices[v + 2] = to - side;
            car.Vertices[v + 3] = to + side;
            float length = Vector3.Distance(start, to) / (car.Width * 2.2f);
            car.Uvs[v] = new Vector2(0f, along);
            car.Uvs[v + 1] = new Vector2(1f, along);
            car.Uvs[v + 2] = new Vector2(0f, along + length);
            car.Uvs[v + 3] = new Vector2(1f, along + length);
            along = Mathf.Repeat(along + length, 64f);
            Color32 color = TrackColor(kind, sliding);
            for (int i = 0; i < 4; i++)
            {
                car.Colors[v + i] = color;
                car.Births[v + i] = new Vector2(now, 0f);
            }
            car.Next = (car.Next + 1) % car.Capacity;
            car.Dirty = true;
        }

        // The wear map beds the line in, lap after lap.
        private void Paint(Vector3 at, float sliding)
        {
            int x = Mathf.RoundToInt((at.x - wearRect.x) / wearRect.width * WearSize);
            int y = Mathf.RoundToInt((at.z - wearRect.y) / wearRect.height * WearSize);
            int amount = Mathf.RoundToInt(5f + 5f * sliding);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px < 0 || py < 0 || px >= WearSize || py >= WearSize)
                        continue;
                    int k = py * WearSize + px;
                    int gain = dx == 0 && dy == 0 ? amount : amount / 2;
                    wearPixels[k] = (byte)Mathf.Min(200, wearPixels[k] + gain);
                }
            wearDirty = true;
        }

        private void Spray(Vector3 at, Vector3 velocity, SurfaceKind kind, float speed, float sliding)
        {
            float chance = Mathf.InverseLerp(4f, 40f, speed) * .35f + sliding * .5f;
            if (kind == SurfaceKind.Slush)
                chance = Mathf.Max(chance, .9f);
            if (Random.value > chance)
                return;
            Color color = kind switch
            {
                SurfaceKind.Dirt => new Color(.62f, .45f, .31f, .38f),
                SurfaceKind.Gravel => new Color(.55f, .48f, .42f, .32f),
                SurfaceKind.Ice => new Color(.92f, .94f, .97f, .3f),
                SurfaceKind.Slush => new Color(.16f, .12f, .09f, .7f),
                _ => new Color(.5f, .45f, .4f, .2f)
            };
            bool splash = kind == SurfaceKind.Slush;
            var emit = new ParticleSystem.EmitParams
            {
                position = at + Vector3.up * .15f,
                velocity = -velocity * (splash ? .12f : .06f) + Vector3.up * (splash ? 3.5f : 1.2f) + Random.insideUnitSphere * 1.2f,
                startColor = color,
                startSize = splash ? Random.Range(.4f, .9f) : Random.Range(.9f, 2.2f) * (1f + sliding),
                startLifetime = splash ? Random.Range(.5f, .9f) : Random.Range(1.4f, 2.8f)
            };
            dust.Emit(emit, 1);
        }

        private ParticleSystem CreateDust()
        {
            var host = new GameObject("Dust", typeof(ParticleSystem));
            host.transform.SetParent(transform, false);
            var system = host.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 2500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .12f;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var colors = system.colorOverLifetime;
            colors.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.6f, .4f), new GradientAlphaKey(0f, 1f) });
            colors.color = fade;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .5f, 1f, 1.6f));
            var drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.4f;
            var renderer = host.GetComponent<ParticleSystemRenderer>();
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                    pixels[y * 32 + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - radius), 2f));
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            renderer.sharedMaterial = new Material(Resources.Load<Shader>("CraftImpactParticle")) { mainTexture = texture, name = "Dust" };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
            return system;
        }
    }
}
