using UnityEngine;

namespace BurnWindow
{
    internal readonly struct BlackshoreMix
    {
        internal readonly float Rotor;
        internal readonly float RotorPitch;
        internal readonly float Wind;
        internal readonly float WindPitch;
        internal readonly float Boost;
        internal readonly float BoostPitch;

        internal BlackshoreMix(float speed, bool boosting)
        {
            float travel = Mathf.InverseLerp(0f, RotorcraftFlight.BurstSpeed, speed);
            Rotor = .11f + .24f * travel;
            RotorPitch = Mathf.Lerp(.76f, 1.44f, travel);
            Wind = .48f * Mathf.Pow(travel, 1.52f);
            WindPitch = Mathf.Lerp(.83f, 1.31f, travel);
            Boost = boosting ? .43f : 0f;
            BoostPitch = Mathf.Lerp(.94f, 1.13f, travel);
        }
    }

    internal sealed class BlackshoreAudio
    {
        private const float IgnitionGain = .60f * .43f;
        private const float GateChimeGain = .60f * .67f;
        private readonly BlackshoreAudioLevels levels;
        private readonly AudioSource rotor;
        private readonly AudioSource wind;
        private readonly AudioSource boost;
        private readonly AudioSource ignition;
        private readonly AudioSource gateChime;
        private float rotorGain;
        private float windGain;
        private float boostGain;
        private bool previouslyBoosting;

        internal int GateChimes { get; private set; }

        internal BlackshoreAudio(Transform parent, BlackshoreAudioLevels levels)
        {
            this.levels = levels;
            var rig = new GameObject("TR-7 listening mix").transform;
            rig.SetParent(parent, false);
            rotor = Source(rig, "Rotor blades", BlackshoreSounds.Rotor, true);
            wind = Source(rig, "Titan wind", BlackshoreSounds.Wind, true);
            boost = Source(rig, "Boost turbine", BlackshoreSounds.Boost, true);
            ignition = Source(rig, "Boost ignition", BlackshoreSounds.Ignition, false);
            gateChime = Source(rig, "Gate chime", BlackshoreSounds.Gate, false);
            Reset();
            rotor.Play();
            wind.Play();
        }

        internal void Reset()
        {
            GateChimes = 0;
            previouslyBoosting = false;
            var idle = new BlackshoreMix(0f, false);
            rotorGain = idle.Rotor;
            windGain = boostGain = 0f;
            rotor.pitch = idle.RotorPitch;
            wind.pitch = idle.WindPitch;
            boost.Stop();
            ignition.Stop();
            gateChime.Stop();
            ApplyChannelVolumes();
        }

        internal void SetFocused(bool focused)
        {
            rotor.mute = wind.mute = boost.mute = ignition.mute = gateChime.mute = !focused;
        }

        internal void FollowFlight(float speed, bool boosting, float dt)
        {
            var mix = new BlackshoreMix(speed, boosting);
            rotorGain = Mathf.MoveTowards(rotorGain, mix.Rotor, 4f * dt);
            windGain = Mathf.MoveTowards(windGain, mix.Wind, 3f * dt);
            boostGain = Mathf.MoveTowards(boostGain, mix.Boost, (boosting ? 7.5f : 3.3f) * dt);
            rotor.pitch = Mathf.MoveTowards(rotor.pitch, mix.RotorPitch, 2.8f * dt);
            wind.pitch = Mathf.MoveTowards(wind.pitch, mix.WindPitch, 2f * dt);
            boost.pitch = Mathf.MoveTowards(boost.pitch, mix.BoostPitch, 3f * dt);
            ApplyChannelVolumes();

            if (boosting && !previouslyBoosting)
            {
                if (!boost.isPlaying)
                    boost.Play();
                ignition.Play();
            }

            previouslyBoosting = boosting;
            if (!boosting && boostGain == 0f && boost.isPlaying)
                boost.Stop();
        }

        internal void PlayGateChime()
        {
            gateChime.volume = GateChimeGain * levels.Level(BlackshoreAudioChannel.GateChime);
            gateChime.PlayOneShot(gateChime.clip);
            GateChimes++;
        }

        private void ApplyChannelVolumes()
        {
            rotor.volume = rotorGain * levels.Level(BlackshoreAudioChannel.Rotor);
            wind.volume = windGain * levels.Level(BlackshoreAudioChannel.Wind);
            float boostLevel = levels.Level(BlackshoreAudioChannel.Boost);
            boost.volume = boostGain * boostLevel;
            ignition.volume = IgnitionGain * boostLevel;
            gateChime.volume = GateChimeGain * levels.Level(BlackshoreAudioChannel.GateChime);
        }

        internal static AudioSource Source(Transform parent, string name, AudioClip clip, bool loop)
        {
            var emitter = new GameObject(name);
            emitter.transform.SetParent(parent, false);
            var source = emitter.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.clip = clip;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }
    }

    internal static class BlackshoreSounds
    {
        private const int SampleRate = 32000;
        private const float Tau = 2f * Mathf.PI;

        private static AudioClip rotor;
        private static AudioClip wind;
        private static AudioClip boost;
        private static AudioClip ignition;
        private static AudioClip gate;
        private static AudioClip orbitalEngine;

        internal static AudioClip Rotor => rotor != null ? rotor : rotor = CreateRotor();
        internal static AudioClip Wind => wind != null ? wind : wind = CreateWind();
        internal static AudioClip Boost => boost != null ? boost : boost = CreateBoost();
        internal static AudioClip Ignition => ignition != null ? ignition : ignition = CreateIgnition();
        internal static AudioClip Gate => gate != null ? gate : gate = CreateGate();

        internal static AudioClip OrbitalEngine => orbitalEngine != null ? orbitalEngine : orbitalEngine = CreateOrbitalEngine();

        private static AudioClip CreateOrbitalEngine()
        {
            float[] exhaust = BandNoise(SampleRate * 2, 147, 75f, 1900f);
            for (int i = 0; i < exhaust.Length; i++)
            {
                float t = i / (float)SampleRate;
                float drive = .18f * Wave(t, 62f) + .10f * Wave(t, 79f) + .075f * Wave(t, 186f);
                float whine = .09f * Wave(t, 310f) + .055f * Wave(t, 473f);
                float pulse = .88f + .12f * Wave(t, 8f);
                exhaust[i] = (float)System.Math.Tanh((drive + whine + exhaust[i] * 1.35f) * pulse);
            }
            return MakeClip("R-47 sustained engine burn", exhaust);
        }

        private static AudioClip CreateRotor()
        {
            float[] air = BandNoise(SampleRate * 2, 33, 80f, 1230f);
            for (int i = 0; i < air.Length; i++)
            {
                float t = i / (float)SampleRate;
                float port = Tau * (47.5f * t) + .34f * Wave(t, 3f);
                float starboard = Tau * (51.5f * t) + .27f * Wave(t, 2.5f);
                float blades = .23f * Mathf.Sin(port) + .16f * Mathf.Sin(starboard);
                blades += .11f * Mathf.Sin(port * 2f) + .085f * Mathf.Sin(starboard * 2f);
                blades += .045f * Mathf.Sin(port * 4f) + .034f * Mathf.Sin(starboard * 5f);
                air[i] = blades + air[i] * (.31f + .14f * Mathf.Sin(port));
            }
            return MakeClip("TR-7 twin rotors", air);
        }

        private static AudioClip CreateWind()
        {
            float[] body = BandNoise(SampleRate * 4, 805, 56f, 710f);
            float[] hiss = BandNoise(body.Length, 23, 575f, 3450f);
            for (int i = 0; i < body.Length; i++)
            {
                float t = i / (float)SampleRate;
                float gust = .84f + .09f * Wave(t, 1.25f) + .07f * Wave(t, 2.75f);
                body[i] = gust * (float)System.Math.Tanh(2.0f * body[i] + 1.20f * hiss[i]) * .85f;
            }
            return MakeClip("Titan airflow", body);
        }

        private static AudioClip CreateBoost()
        {
            float[] pressure = BandNoise(SampleRate * 2, 733, 125f, 1540f);
            for (int i = 0; i < pressure.Length; i++)
            {
                float t = i / (float)SampleRate;
                float phase = Tau * (123f * t) + .34f * Wave(t, 6.5f);
                float pulse = .88f + .12f * Wave(t, 9f);
                float turbine = .27f * Mathf.Sin(phase) + .15f * Mathf.Sin(phase * 2f);
                turbine += .080f * Wave(t, 369f) + .066f * Wave(t, 612f);
                pressure[i] = (float)System.Math.Tanh(pulse * (turbine + pressure[i] * 1.25f)) * .91f;
            }
            return MakeClip("TR-7 boost turbine", pressure);
        }

        private static AudioClip CreateIgnition()
        {
            float[] air = BandNoise(Mathf.RoundToInt(SampleRate * .22f), 51, 170f, 3000f);
            for (int i = 0; i < air.Length; i++)
            {
                float t = i / (float)SampleRate;
                float phase = Tau * (87f * t + 560f * t * t);
                float envelope = Mathf.SmoothStep(0f, 1f, t / .018f) * (1f - Mathf.SmoothStep(0f, 1f, (t - .044f) / .175f));
                air[i] = (air[i] * 1.1f + .30f * Mathf.Sin(phase) + .12f * Mathf.Sin(phase * 2.04f)) * envelope;
            }
            return MakeClip("Boost ignition", air);
        }

        private static AudioClip CreateGate()
        {
            var samples = new float[Mathf.RoundToInt(SampleRate * .24f)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate;
                float tail = 1f - Mathf.SmoothStep(0f, 1f, (t - .179f) / .060f);
                samples[i] = (Bell(t, 784f, .37f) + Bell(t - .055f, 1174.66f, .47f)) * tail;
            }
            return MakeClip("Gate clearance chime", samples);
        }

        private static float Bell(float time, float frequency, float gain)
        {
            if (time <= 0f)
                return 0f;

            float attack = Mathf.SmoothStep(0f, 1f, time / .008f);
            float partial = Wave(time, frequency) + .31f * Wave(time, frequency * 2.01f) * Mathf.Exp(-time * 37f);
            return partial * attack * Mathf.Exp(-time * 25f) * gain;
        }

        private static float Wave(float time, float frequency) => Mathf.Sin(Tau * frequency * time);

        private static AudioClip MakeClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float[] BandNoise(int count, int seed, float lowHz, float highHz)
        {
            var random = new System.Random(seed);
            var white = new float[count];
            var filtered = new float[count];
            for (int i = 0; i < count; i++)
                white[i] = (float)(random.NextDouble() * 2.0 - 1.0);

            float lowWeight = 1f - Mathf.Exp(-Tau * lowHz / SampleRate);
            float highWeight = 1f - Mathf.Exp(-Tau * highHz / SampleRate);
            float low = 0f;
            float high = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    low += (white[i] - low) * lowWeight;
                    high += (white[i] - high) * highWeight;
                    filtered[i] = high - low;
                }
            }
            return filtered;
        }
    }
}
