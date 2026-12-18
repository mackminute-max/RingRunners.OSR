using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundSession
    {
        internal const int EarthGravity = 0;
        private const float EarthAcceleration = 9.81f;
        private static readonly (string Name, float Acceleration)[] Gravities =
        {
            ("Earth", EarthAcceleration),
            ("Titan-tuned", 5f),
            ("Titan", 1.35f),
            ("Offroad balance", 7f)
        };

        private readonly int preset;
        private GroundHandlingProfile stock;
        private GroundHaptics haptics;

        internal static GroundSession Active { get; private set; }
        internal GroundDriving Player { get; private set; }

        internal static int GravityCount => Gravities.Length;
        internal static int GravityIndex(int index) => index >= 0 && index < GravityCount ? index : EarthGravity;
        internal static int NextGravity(int index) => (GravityIndex(index) + 1) % Gravities.Length;
        internal static string GravityName(int index) => Gravities[GravityIndex(index)].Name;
        internal static float GravityAcceleration(int index) => Gravities[GravityIndex(index)].Acceleration;
        internal static void ApplyGravity(int index) => Physics.gravity = Vector3.down * GravityAcceleration(index);

        internal static void ApplyContactWeight(Rigidbody body, int contacts, int wheelCount)
        {
            float missingGravity = EarthAcceleration + Physics.gravity.y;
            if (missingGravity > 0f && contacts > 0)
                body.AddForce(Vector3.down * (body.mass * missingGravity * ((float)contacts / wheelCount)));
        }

        internal GroundSession()
        {
            bool verification = TrialVerification.Active;
            preset = verification ? GroundHandlingProfile.CurrentPreset : DevPanel.Settings.GroundPreset;
            Active = this;
            ApplyGravity(verification ? EarthGravity : DevPanel.Settings.GroundGravity);
        }

        internal GroundHandlingProfile PlayerProfile(GroundHandlingProfile vehicleProfile)
        {
            stock = vehicleProfile ?? GroundHandlingProfile.Club();
            return DefaultProfile();
        }

        internal void Register(GroundDriving player)
        {
            if (!TrialVerification.Active)
            {
                Player = player;
                player.EnableTelemetry();
                if (!Application.isBatchMode)
                {
                    haptics = new GroundHaptics();
                    Application.focusChanged += OnFocusChanged;
                }
            }
        }

        internal void UpdateHaptics(bool driving)
        {
            if (haptics == null)
                return;

            bool active = driving && Application.isFocused && !DevPanel.BlocksControls &&
                !DevPanel.GroundEditorCapturesKeyboard;
            Player.SampleHaptics = active && TrialInput.Pad != null &&
                (DevPanel.Settings.AdaptiveTriggers || DevPanel.Settings.FlightRumble);
            haptics.Update(Player, active);
        }

        private void OnFocusChanged(bool focused)
        {
            if (!focused)
            {
                Player.SampleHaptics = false;
                haptics.Stop();
            }
        }

        internal GroundHandlingProfile DefaultProfile() => VehicleProfile(stock);

        internal GroundHandlingProfile VehicleProfile(GroundHandlingProfile vehicleProfile) =>
            GroundHandlingProfile.CreatePreset(preset, vehicleProfile?.Copy());

        internal void End()
        {
            if (haptics != null)
            {
                Application.focusChanged -= OnFocusChanged;
                haptics.Stop();
                haptics = null;
            }
            if (Active != this)
                return;

            Active = null;
            ApplyGravity(EarthGravity);
        }
    }
}
