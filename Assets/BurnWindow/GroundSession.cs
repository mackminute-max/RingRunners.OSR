using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundSession
    {
        private static readonly (string Name, float Acceleration, bool Compensated)[] Gravities =
        {
            ("Earth", 9.81f, false),
            ("Titan-tuned", 5f, true),
            ("Titan", 1.35f, false)
        };

        private readonly int preset;
        private readonly int gravity;
        private GroundHandlingProfile stock;

        internal static GroundSession Active { get; private set; }
        internal GroundDriving Player { get; private set; }

        internal static int GravityIndex(int index) => index >= 0 && index < Gravities.Length ? index : 0;
        internal static int NextGravity(int index) => (GravityIndex(index) + 1) % Gravities.Length;
        internal static string GravityName(int index) => Gravities[GravityIndex(index)].Name;

        internal GroundSession()
        {
            bool verification = TrialVerification.Active;
            preset = verification ? 0 : DevPanel.Settings.GroundPreset;
            gravity = verification ? 0 : DevPanel.Settings.GroundGravity;
            Active = this;
            Physics.gravity = Vector3.down * Gravities[gravity].Acceleration;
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
            }
        }

        internal GroundHandlingProfile DefaultProfile()
        {
            GroundHandlingProfile profile = GroundHandlingProfile.CreatePreset(preset, stock?.Copy());
            if (!Gravities[gravity].Compensated)
                return profile;

            // Preserve static sag, damping ratio and tire force at the lower normal load.
            float loadScale = Gravities[gravity].Acceleration / Gravities[0].Acceleration;
            float dampingScale = Mathf.Sqrt(loadScale);
            profile.SpringRate *= loadScale;
            profile.DamperRate *= dampingScale;
            profile.FrontAntiRollRate *= loadScale;
            profile.RearAntiRollRate *= loadScale;
            profile.FullRollSupportLoad *= loadScale;
            profile.RollDamper *= dampingScale;
            profile.ReferenceTireLoad *= loadScale;
            profile.GripAtReferenceLoad /= loadScale;
            profile.GripLoadSensitivity /= loadScale;
            profile.MinLoadGripMultiplier /= loadScale;
            profile.MaxLoadGripMultiplier /= loadScale;
            profile.LateralForceScale /= loadScale;
            profile.Downforce *= loadScale;
            profile.RearDownforce *= loadScale;
            return profile;
        }

        internal void End()
        {
            if (Active != this)
                return;

            Active = null;
            Physics.gravity = Vector3.down * Gravities[0].Acceleration;
        }
    }
}
