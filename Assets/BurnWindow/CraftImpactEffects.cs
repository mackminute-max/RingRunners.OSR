using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow
{
    internal sealed class CraftImpactEffects
    {
        private static Material particles;
        private readonly Transform model;
        private readonly TitanTerrain terrain;
        private readonly CraftBreakup breakup;
        private readonly ParticleSystem wreckSmoke;
        private readonly ParticleSystem smoke;
        private readonly ParticleSystem sparks;
        private readonly ParticleSystem fire;
        private readonly Light flash;
        private int revision;
        private bool exploding;
        private float flashTime;
        private float shake;
        private Vector3 wreck;
        private Vector3 velocity;
        private Quaternion wreckRotation;
        private Vector3 tumbleAxis;
        private float tumbleRate;

        internal bool Exploded => exploding;
        internal int DetachedParts => breakup.DetachedCount;
        internal bool WreckSmokeEmitting => wreckSmoke != null && wreckSmoke.emission.rateOverTime.constant > 0f;

        internal CraftImpactEffects(Transform model, TitanTerrain terrain = null)
        {
            this.model = model;
            this.terrain = terrain;
            Transform parent = model.parent;
            breakup = new CraftBreakup(model, terrain);
            smoke = Create(parent, "Damage smoke", 160);
            if (terrain != null)
                wreckSmoke = CreateWreckTrail(parent);
            sparks = Create(parent, "Impact sparks", 200, streaks: true);
            fire = Create(parent, "Explosion fireball", 95, fireball: true);
            var light = new GameObject("Explosion flash", typeof(Light));
            light.transform.SetParent(parent, false);
            flash = light.GetComponent<Light>();
            flash.type = LightType.Point;
            flash.shadows = LightShadows.None;
            flash.color = new Color(1f, .50f, .16f);
            flash.enabled = false;
        }

        internal void Reset()
        {
            revision = 0;
            exploding = false;
            flashTime = shake = 0f;
            breakup.Reset();
            model.gameObject.SetActive(true);
            flash.enabled = false;
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (wreckSmoke != null)
            {
                SetWreckTrail(false, Vector3.zero);
                wreckSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        internal void Draw(CraftImpact impact, ref Vector3 position, ref Quaternion rotation)
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (revision != impact.Revision)
            {
                revision = impact.Revision;
                shake = Mathf.Max(shake, .18f + impact.Strength * .32f);
                Emit(sparks, impact.Contact, impact.Direction * 11f, 14 + Mathf.RoundToInt(impact.Strength * 30),
                    14f, .31f, .45f, new Color(1f, .63f, .17f));
                if (impact.Crashed)
                {
                    wreck = position;
                    velocity = impact.WreckVelocity;
                    wreckRotation = rotation;
                    tumbleAxis = (rotation * new Vector3(.75f, .4f, .38f) + impact.Direction).normalized;
                    tumbleRate = 108f + 92f * impact.Strength;
                    if (terrain == null || impact.ImmediateExplosion)
                        Explode(wreck, airborne: true, velocity);
                    else
                    {
                        model.SetPositionAndRotation(wreck, wreckRotation);
                        breakup.ShedWing(impact.Contact, velocity);
                    }
                }
            }

            if (impact.Crashed)
            {
                if (!exploding)
                {
                    Vector3 next = wreck + velocity * dt;
                    velocity += Vector3.down * (19f * dt);
                    wreckRotation = Quaternion.AngleAxis(tumbleRate * dt, tumbleAxis) * wreckRotation;
                    if (next.y <= terrain.Surface(next.x, next.z) + 1.1f)
                    {
                        next.y = terrain.Surface(next.x, next.z) + 1.1f;
                        Explode(next, airborne: false, velocity);
                    }
                    wreck = next;
                }
                position = wreck;
                rotation = wreckRotation;
            }
            else if (shake > 0f)
            {
                shake = Mathf.Max(0f, shake - dt);
                float recoil = Mathf.Sin(shake * 64f) * shake;
                rotation *= Quaternion.Euler(recoil * 11f, recoil * 4f, recoil * 21f);
            }

            var emission = smoke.emission;
            bool damaged = impact.Damage >= 16 && !impact.Crashed;
            emission.rateOverTime = damaged ? 8f + impact.Damage * .31f : 0f;
            if (damaged && !smoke.isPlaying)
                smoke.Play();
            smoke.transform.position = position - rotation * Vector3.forward * 1.55f;
            if (wreckSmoke != null)
                SetWreckTrail(impact.Crashed && !exploding, position + rotation * new Vector3(0f, .48f, -2.5f));
            breakup.Step(dt);

            if (flash.enabled)
            {
                flashTime -= dt;
                flash.intensity = Mathf.Max(0f, flashTime * 45f);
                if (flashTime <= 0f)
                    flash.enabled = false;
            }
        }

        private void Explode(Vector3 position, bool airborne, Vector3 drift)
        {
            exploding = true;
            model.SetPositionAndRotation(position, wreckRotation);
            breakup.Scatter(drift, ground: !airborne);
            model.gameObject.SetActive(false);
            Vector3 lift = airborne ? drift * .10f : Vector3.up * 9f;
            Emit(fire, position, lift, 57, airborne ? 26f : 22f, 5.0f, .85f, new Color(1f, .36f, .055f));
            Emit(fire, position, lift * .55f, 23, 9f, 3.2f, .43f, new Color(1f, .86f, .48f));
            Emit(sparks, position, lift, 105, airborne ? 53f : 39f, .68f, 1.2f, new Color(1f, .72f, .29f));
            Emit(smoke, position, lift * .61f, 51, 11f, 6.4f, 3.6f,
                terrain == null ? new Color(.39f, .40f, .43f, .72f) : new Color(.28f, .22f, .19f, .84f));
            if (!airborne)
                Emit(smoke, position + Vector3.up * .28f, Vector3.up * 2f, 35, 16f, 5.8f, 2.1f,
                    new Color(.60f, .44f, .29f, .69f), flatten: true);

            flash.transform.position = position + Vector3.up * 2f;
            flash.range = airborne ? 37f : 48f;
            flashTime = .26f;
            flash.enabled = !DevPanel.Settings.ReducedEffects;
        }

        private void SetWreckTrail(bool emitting, Vector3 position)
        {
            wreckSmoke.transform.position = position;
            var emission = wreckSmoke.emission;
            emission.rateOverTime = emitting ? 31f : 0f;
            emission.rateOverDistance = emitting ? .21f : 0f;
            if (emitting && !wreckSmoke.isPlaying)
                wreckSmoke.Play();
        }

        private static ParticleSystem CreateWreckTrail(Transform parent)
        {
            ParticleSystem trail = Create(parent, "Falling wreck smoke trail", 240);
            var main = trail.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.7f, 4.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(3.1f, 5.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.15f, .13f, .12f, .9f),
                new Color(.28f, .23f, .20f, .81f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, 1.65f);
            var shape = trail.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .55f;
            var size = trail.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .62f, 1f, 2.2f));
            return trail;
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector3 drift, int count,
            float speed, float size, float life, Color color, bool flatten = false)
        {
            if (!system.isPlaying)
                system.Play();
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                if (flatten)
                    direction.y = Mathf.Abs(direction.y) * .13f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = position + direction * Random.Range(0f, .75f),
                    velocity = drift + direction * Random.Range(speed * .20f, speed),
                    startSize = Random.Range(size * .4f, size * 1.35f),
                    startLifetime = Random.Range(life * .4f, life * 1.20f),
                    startColor = color
                };
                system.Emit(particle, 1);
            }
        }

        private static ParticleSystem Create(Transform parent, string name, int capacity, bool streaks = false, bool fireball = false)
        {
            var host = new GameObject(name, typeof(ParticleSystem));
            host.transform.SetParent(parent, false);
            var system = host.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.55f;
            main.startSpeed = .9f;
            main.startSize = 2f;
            main.startColor = new Color(.28f, .25f, .23f, .64f);
            var emission = system.emission;
            emission.rateOverTime = 0f;
            var colors = system.colorOverLifetime;
            colors.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(.97f, 0f), new GradientAlphaKey(.65f, .42f), new GradientAlphaKey(0f, 1f) });
            colors.color = fade;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, fireball ? .32f : .50f, 1f, streaks ? .15f : 1f));

            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (streaks)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 2.5f;
                renderer.velocityScale = .08f;
            }
            return system;
        }

        private static Material ParticleMaterial()
        {
            if (particles != null)
                return particles;
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                pixels[y * 32 + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - radius), 1.55f));
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            particles = new Material(Resources.Load<Shader>("CraftImpactParticle")) { mainTexture = texture, name = "Impact particles" };
            return particles;
        }
    }
}
