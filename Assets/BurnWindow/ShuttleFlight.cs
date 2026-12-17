using UnityEngine;

namespace BurnWindow
{
    internal sealed class ShuttleFlight
    {
        internal const float StartingBudget = 1050f;
        internal const float ForwardAcceleration = 15f;
        internal const float ReverseAcceleration = 10f;
        internal const float TranslationAcceleration = 9f;
        internal const float BrakeAcceleration = 13f;
        private const float RecoveryBudget = 45f;
        private const float RotationSpeed = 64f;

        private readonly OrbitalHandling handling;
        private readonly OrbitalRaceBuild build;
        private readonly ControllerTuning tuning;
        private readonly float basePropellantCapacity;
        private float propellantCapacity;
        private float lastImpact;

        internal ShuttleFlight(OrbitalHandling handling = null, OrbitalRaceBuild build = default, int laps = 1, float propellantAllowance = 1f,
            ControllerTuning tuning = null)
        {
            this.handling = handling;
            this.build = build;
            this.tuning = tuning;
            basePropellantCapacity = (laps > 1 ? (build.Tug ? 3950f : 3550f) : build.Budget) * propellantAllowance;
        }

        internal int DebrisContact { get; set; } = -1;
        internal CraftImpact Impact { get; } = new();
        internal GateObstacles Obstacles { get; set; }
        internal bool GateContact { get; private set; }
        internal int HullDamage => Impact.Condition;
        internal int ImpactDamage => Impact.Damage;
        private float DriveCondition => 1f - HullDamage * .0036f;
        internal float BrakingAcceleration => BrakeAcceleration * build.Brake * DriveCondition * (handling?.BrakeStrength ?? 1f);
        private float SideAcceleration => TranslationAcceleration * build.Translation * (handling?.SideThrusterPower ?? 1f);

        internal Vector3 PreviousPosition { get; private set; }
        internal Vector3 Position { get; private set; }
        internal Vector3 Velocity { get; private set; }
        internal Vector3 LocalThrust { get; private set; }
        internal Quaternion Attitude { get; private set; }
        internal float Budget { get; private set; }
        internal float PropellantFraction => propellantCapacity > 0f ? Mathf.Clamp01(Budget / propellantCapacity) : 0f;
        internal float Recovery => Mathf.Min(Budget, Mathf.Max(RecoveryBudget, Velocity.magnitude));
        internal float UsableBudget => Budget - Recovery;
        internal bool PropellantLow => PropellantFraction <= .22f;
        internal bool OnBrakeReserve => UsableBudget < 1f;

        internal void Reset(RaceGate start, Vector3 gridOffset = default)
        {
            Position = start.Center - start.Normal * 60f + gridOffset;
            PreviousPosition = Position;
            Attitude = start.Orientation;
            Velocity = LocalThrust = Vector3.zero;
            propellantCapacity = basePropellantCapacity * (tuning?.Fuel.Get(FuelChannel.OrbitalCapacity) ?? 1f);
            Budget = propellantCapacity;
            Impact.Reset(build.Wear);
            GateContact = false;
            lastImpact = float.NegativeInfinity;
            DebrisContact = -1;
        }

        internal void SlowForContact()
        {
            if (Impact.Crashed)
                return;
            Impact.Hit(Position, -Velocity.normalized, Velocity, .25f);
            Velocity *= .79f;
        }

        internal bool HitDebris(Vector3 center, Vector3 outward, float separation, float time, bool rubbing = false)
        {
            if (Impact.Crashed || GateContact)
                return false;

            Vector3 incoming = Velocity;
            Vector3 normal = outward.sqrMagnitude > .001f ? outward.normalized : -(Attitude * Vector3.forward);
            Position = center + normal * (separation + 1.5f);
            float closing = Mathf.Max(0f, -Vector3.Dot(Velocity, normal));
            Velocity += normal * closing;
            if (rubbing || time - lastImpact < .35f)
                return false;

            int damage = Mathf.Clamp(Mathf.RoundToInt(2f + closing * .15f + Velocity.magnitude * .025f), 3, 20);
            Impact.Hit(Position - normal * 1.5f, normal, incoming, Mathf.Max(.25f, closing / 70f), damage,
                crash: closing >= 76f, extreme: closing >= 95f);
            Velocity *= Impact.Crashed ? 0f : .60f;
            lastImpact = time;
            return true;
        }

        internal void Step(Vector2 rotation, Vector3 translation, bool brake, float dt)
        {
            PreviousPosition = Position;
            GateContact = false;
            if (Impact.Crashed)
                return;

            Attitude = (Attitude * Quaternion.Euler(-rotation.y * RotationSpeed * build.Steering * dt,
                rotation.x * RotationSpeed * build.Steering * dt, 0f)).normalized;

            Vector3 oldVelocity = Velocity;
            Vector3 velocityChange;
            float fuelPerImpulse = 1f;
            if (brake)
            {
                float brakingImpulse = Mathf.Min(Budget, BrakingAcceleration * dt);
                // Round off negligible drift when the stopping impulse and remaining fuel coincide.
                velocityChange = oldVelocity.magnitude <= brakingImpulse + .001f ?
                    -oldVelocity : -Vector3.ClampMagnitude(oldVelocity, brakingImpulse);
            }
            else
            {
                Vector3 local = new(translation.x * SideAcceleration,
                    translation.y * TranslationAcceleration * build.Translation,
                    translation.z * (translation.z < 0f ? ReverseAcceleration : ForwardAcceleration * build.Forward));
                float corrections = Mathf.Clamp01(new Vector2(translation.x, translation.y).magnitude);
                float forward = Mathf.Clamp01(translation.z);
                fuelPerImpulse += .18f * corrections + .08f * Mathf.Clamp01(-translation.z) +
                    .10f * forward * forward * forward;
                if (tuning != null)
                {
                    float drive = Mathf.Abs(local.z);
                    float lateral = new Vector2(local.x, local.y).magnitude;
                    if (drive + lateral > 0f)
                        fuelPerImpulse *= Mathf.Lerp(tuning.Fuel.Get(FuelChannel.OrbitalCorrectionUse),
                            tuning.Fuel.Get(FuelChannel.OrbitalThrustUse), drive / (drive + lateral));
                }

                // Protect both the minimum reserve and the stopping impulse this burn could add.
                float stoppingMargin = Mathf.Max(0f, Budget - oldVelocity.magnitude);
                float available = Mathf.Min(Mathf.Max(0f, Budget - RecoveryBudget) / fuelPerImpulse,
                    stoppingMargin / (fuelPerImpulse + 1f));
                velocityChange = Attitude * Vector3.ClampMagnitude(local * DriveCondition, ForwardAcceleration * DriveCondition) * dt;
                velocityChange = Vector3.ClampMagnitude(velocityChange, available);
            }

            LocalThrust = dt > 0f ? Quaternion.Inverse(Attitude) * (velocityChange / dt) : Vector3.zero;
            Velocity += velocityChange;
            Budget = Mathf.Max(0f, Budget - velocityChange.magnitude * fuelPerImpulse);
            Vector3 next = Position + (oldVelocity + Velocity) * (.5f * dt);
            const float gateRadius = 1.5f;
            if (Obstacles != null && Obstacles.SweepCraft(Position, next, Attitude, gateRadius, 1.6f, 3.6f, dt, out GateImpact hit))
            {
                Impact.HitGate(hit, Velocity, orbital: true);
                next = hit.Center + hit.Normal * .12f;
                Velocity = Impact.Crashed ? Vector3.zero : Vector3.Reflect(Velocity, hit.Normal) * .37f;
                LocalThrust = Vector3.zero;
                GateContact = true;
            }
            Position = next;
        }
    }
}
