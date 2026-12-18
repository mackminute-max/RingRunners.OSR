using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundSession
    {
        internal const int EarthGravity = 0;
        private static readonly (string Name, float Acceleration, float Grip, float AntiRoll,
            float CenterOfMassDrop, float MaxCenterOfMassY, float RollCenterScale)[] Gravities =
        {
            ("Earth", 9.81f, 1f, 1f, 0f, float.PositiveInfinity, 1f),
            ("Titan-tuned", 5f, 1f, 1.55f, .24f, float.PositiveInfinity, .70f),
            ("Titan", 1.35f, 1.05f, 2f, .42f, -.15f, .45f),
            ("Offroad balance", 7f, 1f, 1.25f, .12f, float.PositiveInfinity, .90f)
        };

        private readonly int preset;
        private readonly int gravity;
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

        internal GroundSession()
        {
            bool verification = TrialVerification.Active;
            preset = verification ? GroundHandlingProfile.CurrentPreset : DevPanel.Settings.GroundPreset;
            gravity = verification ? EarthGravity : DevPanel.Settings.GroundGravity;
            Active = this;
            ApplyGravity(gravity);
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
            WithGravity(GroundHandlingProfile.CreatePreset(preset, vehicleProfile?.Copy()), gravity);

        internal static GroundHandlingProfile WithGravity(GroundHandlingProfile profile, int gravity)
        {
            if (gravity == EarthGravity)
                return profile;

            // Preserve static sag, damping ratio and tire force at the lower normal load.
            var option = Gravities[gravity];
            float loadScale = option.Acceleration / Gravities[EarthGravity].Acceleration;
            float dampingScale = Mathf.Sqrt(loadScale);
            float gripScale = option.Grip / loadScale;
            profile.SpringRate *= loadScale;
            profile.DamperRate *= dampingScale;
            profile.FrontAntiRollRate *= loadScale * option.AntiRoll;
            profile.RearAntiRollRate *= loadScale * option.AntiRoll;
            // Real Titan also caps the height so the taller presets keep braking and cornering support.
            profile.CenterOfMassY = Mathf.Min(profile.CenterOfMassY - option.CenterOfMassDrop, option.MaxCenterOfMassY);
            profile.RollCenterHeight *= option.RollCenterScale;
            profile.FullRollSupportLoad *= loadScale;
            profile.RollDamper *= dampingScale;
            profile.ReferenceTireLoad *= loadScale;
            profile.GripAtReferenceLoad *= gripScale;
            profile.GripLoadSensitivity *= gripScale;
            profile.MinLoadGripMultiplier *= gripScale;
            profile.MaxLoadGripMultiplier *= gripScale;
            profile.LateralForceScale /= loadScale;
            profile.Downforce *= loadScale;
            profile.RearDownforce *= loadScale;
            return profile;
        }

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
