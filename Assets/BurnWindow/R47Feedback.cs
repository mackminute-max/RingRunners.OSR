using UnityEngine;
using static BurnWindow.TitanGeometry;

namespace BurnWindow
{
    internal sealed class R47Feedback
    {
        private const float ChimeGain = .40f;

        private readonly ThrusterPlume[] rear = new ThrusterPlume[2];
        private readonly ThrusterPlume[] nose = new ThrusterPlume[2];
        private readonly ThrusterPlume[] lateral = new ThrusterPlume[2];
        private readonly ThrusterPlume[] dorsal = new ThrusterPlume[2];
        private readonly ThrusterPlume[] ventral = new ThrusterPlume[2];
        private readonly AudioSource engine;
        private readonly AudioSource gateChime;
        private readonly OrbitalAudioLevels levels;
        private float enginePower;

        internal R47Feedback(Transform shuttle, Transform camera, OrbitalAudioLevels levels, bool tug)
        {
            this.levels = levels;
            engine = BlackshoreAudio.Source(camera, "R-47 engine", BlackshoreSounds.OrbitalEngine, loop: true);
            gateChime = BlackshoreAudio.Source(camera, "R-47 gate chime", BlackshoreSounds.Gate, loop: false);
            engine.Play();

            Material metal = Surface("R-47 thruster socket", new Color(.30f, .31f, .34f), .35f);
            Material throat = Surface("R-47 recessed thruster face", new Color(.07f, .085f, .11f), .20f);
            for (int i = 0; i < rear.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                rear[i] = MainExhaust(shuttle, side);
                nose[i] = Vent(shuttle, "Retro nozzle", new Vector3(.71f * side, .07f, 4.62f),
                    new Vector3(.40f * side, .06f, 1f), metal, throat, .52f, .80f);
                lateral[i] = Vent(shuttle, "Strafe nozzle", new Vector3((tug ? 2.48f : 2.04f) * side, .02f, 1.68f),
                    Vector3.right * side, metal, throat, .37f, .65f);
                dorsal[i] = Vent(shuttle, "Dorsal correction nozzle", (tug ? new Vector3(2.24f * side, 1.04f, .23f) : new Vector3(1.41f * side, .97f, -.10f)),
                    new Vector3(tug ? 0f : .19f * side, 1f, 0f), metal, throat, .32f, .53f);
                ventral[i] = Vent(shuttle, "Ventral correction nozzle", (tug ? new Vector3(2.24f * side, -.81f, -1.32f) : new Vector3(1.32f * side, -.68f, -1.32f)),
                    new Vector3(tug ? 0f : .32f * side, -1f, 0f), metal, throat, .32f, .53f);
            }
        }

        internal void SetThrust(Vector3 acceleration, bool snap = false)
        {
            float main = Mathf.Clamp01(acceleration.z / ShuttleFlight.ForwardAcceleration);
            float reverse = Mathf.Clamp01(-acceleration.z / ShuttleFlight.ReverseAcceleration);
            float lateralPower = acceleration.x / ShuttleFlight.TranslationAcceleration;
            float verticalPower = acceleration.y / ShuttleFlight.TranslationAcceleration;
            for (int i = 0; i < rear.Length; i++)
            {
                rear[i].SetPower(main, snap);
                nose[i].SetPower(reverse, snap);
                // A jet fires on the side opposite the acceleration it produces.
                lateral[i].SetPower(i == 0 ? lateralPower : -lateralPower, snap);
                dorsal[i].SetPower(-verticalPower, snap);
                ventral[i].SetPower(verticalPower, snap);
            }

            float correction = Mathf.Max(Mathf.Abs(lateralPower), Mathf.Abs(verticalPower));
            float target = Mathf.Max(main, Mathf.Max(reverse * .70f, correction * .47f));
            enginePower = snap ? 0f : Mathf.MoveTowards(enginePower, target, Mathf.Min(Time.unscaledDeltaTime, .05f) * 11f);
            engine.pitch = Mathf.Lerp(.83f, 1.17f, enginePower);
            engine.volume = .53f * enginePower * levels.Engine;
            gateChime.volume = ChimeGain * levels.GateChime;
        }

        internal void PlayGateChime()
        {
            gateChime.volume = ChimeGain * levels.GateChime;
            if (gateChime.volume > 0f)
                gateChime.Play();
        }

        internal void Reset()
        {
            SetThrust(Vector3.zero, snap: true);
            gateChime.Stop();
        }

        internal static ThrusterPlume MainExhaust(Transform shuttle, float side) => new(shuttle, "Main drive exhaust",
            new Vector3(1.68f * side, -.14f, -5.66f), Vector3.back, new Vector3(1.25f, 1.25f, 1.60f));

        private static ThrusterPlume Vent(Transform shuttle, string name, Vector3 origin, Vector3 direction,
            Material metal, Material throat, float width, float length)
        {
            direction.Normalize();
            Transform nozzle = Group(name, shuttle);
            nozzle.localPosition = origin;
            nozzle.localRotation = Quaternion.FromToRotation(Vector3.back, direction);
            R47ShuttleArt.ChamferedBox("Alloy socket", nozzle, Vector3.zero, new Vector3(width, width, width * .51f),
                width * .15f, metal);
            Block("Dark vent face", nozzle, Vector3.back * (width * .26f),
                new Vector3(width * .67f, width * .67f, .018f), throat);
            return new ThrusterPlume(nozzle, "Correction exhaust", Vector3.back * (width * .29f),
                Vector3.back, new Vector3(width * .67f, width * .67f, length));
        }
    }
}
