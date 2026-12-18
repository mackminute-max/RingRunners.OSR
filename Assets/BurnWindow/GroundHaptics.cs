using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundHaptics
    {
        private readonly GamepadHaptics device = new();
        private (int Low, int High, int Left, int Right) previous;
        private float lastSend = float.NegativeInfinity;
        private float brakePulseUntil;
        private bool atBrakeLimit;

        internal void Update(GroundDriving car, bool active)
        {
            var pad = active ? TrialInput.Pad : null;
            if (pad != device.Pad)
            {
                if (!Stop())
                    return;
                device.Use(pad);
            }
            if (device.Pad == null)
                return;

            ControllerTuning settings = DevPanel.Settings;
            FlightFeedbackTuning tuning = settings.TitanFeedback;
            float now = Time.unscaledTime;
            float speed = Mathf.InverseLerp(0f, 32f, car.Speed);
            float rpm = Mathf.InverseLerp(1000f, 6500f, car.EngineRpm);
            float rumble = settings.FlightRumble ? tuning.Rumble : 0f;
            int low = Percent(rumble * (.12f * rpm + speed * (.07f + car.RoadVibration * .52f)));
            int high = Percent(rumble * car.TireSlip * .85f);

            int left = 0;
            int right = 0;
            if (settings.AdaptiveTriggers && device.Adaptive)
            {
                float brake = device.Pad.leftTrigger.ReadValue();
                float throttle = device.Pad.rightTrigger.ReadValue();
                bool limit = brake > .05f && car.BrakeLimit > .45f;
                if (limit && !atBrakeLimit)
                    brakePulseUntil = now + .24f;
                atBrakeLimit = limit;
                if (brake <= .05f)
                    brakePulseUntil = 0f;

                float pulse = brake > .05f && (limit || now < brakePulseUntil) && Pulse(now, 8f) ? .35f : 0f;
                left = GamepadHaptics.ResistanceLevel(tuning.LeftTrigger * Mathf.Clamp01(brake * .68f + pulse));
                float texture = Pulse(now, 10f) ? car.PowerSlip : car.PowerSlip * .2f;
                right = GamepadHaptics.ResistanceLevel(tuning.RightTrigger * throttle * texture);
            }
            else
            {
                atBrakeLimit = false;
                brakePulseUntil = 0f;
            }

            var output = (low, high, left, right);
            if (output == previous)
                return;
            bool clearing = (low == 0 && high == 0 && (previous.Low != 0 || previous.High != 0)) ||
                (left == 0 && right == 0 && (previous.Left != 0 || previous.Right != 0));
            if (!clearing && now - lastSend < .025f)
                return;
            if (device.Send(low * .01f, high * .01f, left, right))
            {
                previous = output;
                lastSend = now;
            }
        }

        internal bool Stop()
        {
            if (!device.Stop())
                return false;
            previous = default;
            brakePulseUntil = 0f;
            atBrakeLimit = false;
            lastSend = float.NegativeInfinity;
            return true;
        }

        private static int Percent(float strength) => Mathf.RoundToInt(Mathf.Clamp01(strength) * 100f);
        private static bool Pulse(float time, float frequency) => Mathf.Repeat(time * frequency, 1f) < .5f;
    }
}
