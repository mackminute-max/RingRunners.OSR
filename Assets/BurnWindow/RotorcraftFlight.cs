using UnityEngine;

namespace BurnWindow
{
    internal struct RotorcraftControls
    {
        internal float Bank;
        internal float Pitch;
        internal float Yaw;
        internal float Climb;
        internal float Power;
        internal bool Boost;
    }

    internal sealed class RotorcraftFlight
    {
        private const float PaceScale = 2f;
        internal const float CruiseSpeed = 49f * PaceScale;
        internal const float FullPowerSpeed = 84f * PaceScale;
        internal const float BurstSpeed = 108f * PaceScale;
        internal const float MinClearance = 2.8f;
        private const float HeatPerBoostSecond = .30f;
        internal const float BoostCapacity = 2f / HeatPerBoostSecond;
        private const float MinimumSpeed = 13f * PaceScale;
        private const float MaxBank = 42f;
        private const float MaxPitch = 16f;
        private const float BankResponse = .082f;
        private const float PitchResponse = .145f;

        internal Vector3 Position { get; private set; }
        internal Vector3 PreviousPosition { get; private set; }
        internal float Heading { get; private set; }
        internal float Bank { get; private set; }
        internal float Pitch { get; private set; }
        internal Quaternion Attitude => Quaternion.Euler(Pitch, Heading, Bank);
        internal float RenderFraction => Mathf.Clamp01((float)(Time.timeAsDouble - lastStepTime) / Time.fixedDeltaTime);
        internal float Speed { get; private set; }
        internal float Heat { get; private set; }
        internal float BoostFuel { get; private set; }
        internal float BoostFuelFraction => boostCapacity > 0f ? BoostFuel / boostCapacity : 0f;
        internal bool BurstLimited { get; private set; }
        internal bool IsBoosting { get; private set; }
        internal bool TerrainContact { get; private set; }
        internal bool GateContact { get; private set; }
        internal CraftImpact Impact { get; } = new();
        internal GateObstacles Obstacles { get; set; }

        private readonly TitanBuild build;
        private readonly TitanTerrain terrain;
        private readonly ControllerTuning tuning;
        private Quaternion previousAttitude;
        private double lastStepTime;
        private float turnBank;
        private float bankRate;
        private float pitchRate;
        private Vector3 gateRecoil;
        private float gateImpactCooldown;
        private float boostCapacity;
        private float climbRate;
        private float yawRate;

        internal RotorcraftFlight(TitanBuild build = default, TitanTerrain terrain = null, ControllerTuning tuning = null)
        {
            this.build = build;
            this.tuning = tuning;
            this.terrain = terrain ?? TitanTerrain.Shore;
        }

        internal void Reset(Vector3 gridOffset = default) => Reset(BlackshoreCourse.Gates[0], gridOffset);

        internal void Reset(RaceGate start, Vector3 gridOffset = default)
        {
            Vector3 spawn = start.Center - start.Normal * 88f + gridOffset;
            spawn.y = Mathf.Max(spawn.y, terrain.Surface(spawn.x, spawn.z) + MinClearance);
            Position = PreviousPosition = spawn;
            Heading = Mathf.Atan2(start.Normal.x, start.Normal.z) * Mathf.Rad2Deg;
            Speed = CruiseSpeed * build.SpeedScale;
            Bank = Pitch = turnBank = bankRate = pitchRate = 0f;
            previousAttitude = Attitude;
            gateRecoil = Vector3.zero;
            gateImpactCooldown = 0f;
            lastStepTime = double.NegativeInfinity;
            climbRate = yawRate = Heat = 0f;
            boostCapacity = BoostCapacity * (tuning?.Fuel.Get(FuelChannel.TitanBoostCapacity) ?? 1f);
            BoostFuel = boostCapacity;
            IsBoosting = BurstLimited = TerrainContact = GateContact = false;
            Impact.Reset(build.Wear);
        }

        internal void ReadRenderPose(out Vector3 position, out Quaternion attitude)
        {
            // Display between the last two physics poses to keep motion smooth at any render rate.
            float fraction = RenderFraction;
            position = Vector3.Lerp(PreviousPosition, Position, fraction);
            attitude = Quaternion.Slerp(previousAttitude, Attitude, fraction);
        }

        internal void Step(RotorcraftControls controls, float dt)
        {
            PreviousPosition = Position;
            previousAttitude = Attitude;
            lastStepTime = Time.fixedTimeAsDouble;
            GateContact = false;
            if (Impact.Crashed)
                return;

            bool wasOnTerrain = TerrainContact;
            float power = controls.Power;
            float heatRate = HeatPerBoostSecond * build.HeatScale * (tuning?.Fuel.Get(FuelChannel.TitanHeatBuildup) ?? 1f);
            float burn = controls.Boost && !BurstLimited && power >= 0f ?
                Mathf.Min(Mathf.Min(dt, BoostFuel), (1f - Heat) / heatRate) : 0f;
            IsBoosting = burn > 0f;
            BoostFuel = Mathf.Max(0f, BoostFuel - burn);
            Heat = Mathf.Clamp01(Heat + (IsBoosting ? heatRate * burn : -.22f * dt));
            if (Heat >= .99999f)
                BurstLimited = true;
            else if (Heat <= .40f)
                BurstLimited = false;
            float targetSpeed = power < 0f
                ? Mathf.Lerp(CruiseSpeed, MinimumSpeed, -power)
                : Mathf.Lerp(CruiseSpeed, FullPowerSpeed, power);
            if (IsBoosting)
                targetSpeed = Mathf.Lerp(targetSpeed, BurstSpeed * build.BurstScale, burn / dt);
            targetSpeed *= build.SpeedScale;

            // Scale handling with pace so a given maneuver still fits in the same stretch of course.
            float responseStep = dt * PaceScale;
            Speed = Mathf.MoveTowards(Speed, targetSpeed, (power < 0f ? 48f : 28f) * PaceScale * responseStep);
            float targetBank = -controls.Bank * MaxBank;
            // The airframe eases into roll while bank steering keeps its established turn-in.
            float bankSmoothing = tuning?.TitanHandling.BankSmoothing ?? 1f;
            float pitchSmoothing = tuning?.TitanHandling.PitchSmoothing ?? 1f;
            turnBank = Mathf.MoveTowards(turnBank, targetBank, 155f * responseStep / bankSmoothing);
            Bank = Mathf.SmoothDamp(Bank, targetBank, ref bankRate, BankResponse * bankSmoothing, Mathf.Infinity, dt);
            Pitch = Mathf.SmoothDamp(Pitch, controls.Pitch * MaxPitch, ref pitchRate, PitchResponse * pitchSmoothing, Mathf.Infinity, dt);
            float speedFraction = Mathf.InverseLerp(MinimumSpeed, BurstSpeed, Speed);
            float turnRate = Mathf.Lerp(79f, 47f, speedFraction);
            float directYaw = controls.Yaw * Mathf.Lerp(46f, 28f, speedFraction);
            yawRate = Mathf.MoveTowards(yawRate, directYaw, 165f * responseStep);
            Heading += (yawRate - turnBank / MaxBank * turnRate) * responseStep * build.TurnScale;
            climbRate = Mathf.MoveTowards(climbRate, controls.Climb * 21f * PaceScale * build.ClimbScale, 46f * PaceScale * responseStep);

            Vector3 forward = Attitude * Vector3.forward;
            gateRecoil *= Mathf.Exp(-7f * dt);
            gateImpactCooldown = Mathf.Max(0f, gateImpactCooldown - dt);
            Vector3 next = Position + (forward * Speed + Vector3.up * climbRate + gateRecoil) * dt;
            const float gateRadius = 1.3f;
            if (Obstacles != null && Obstacles.SweepCraft(Position, next, Attitude, gateRadius, 2.6f, 3.8f, dt, out GateImpact hit))
            {
                Vector3 velocity = (next - Position) / dt;
                Vector3 slide = Vector3.ProjectOnPlane(next - hit.Center, hit.Normal);
                next = hit.Center + hit.Normal * .15f + slide;
                IsBoosting = false;
                if (gateImpactCooldown <= 0f)
                {
                    Impact.HitGate(hit, velocity, orbital: false);
                    GateContact = true;
                    gateImpactCooldown = .38f;
                    Speed *= Impact.Crashed ? 0f : .46f;
                    gateRecoil = hit.Normal * Mathf.Max(22f, hit.Speed * .53f);
                }
            }

            float floor = terrain.Surface(next.x, next.z) + MinClearance;
            TerrainContact = next.y < floor;
            if (TerrainContact)
            {
                if (!wasOnTerrain && !GateContact)
                    Impact.Hit(next - Vector3.up * MinClearance, Vector3.up, forward * Speed, .25f);
                if (terrain.IsCanyon && floor > Position.y + 9f)
                    next = SlideAlongCanyon(next);
                next.y = Mathf.Max(next.y, terrain.Surface(next.x, next.z) + MinClearance);
                Speed = Mathf.MoveTowards(Speed, MinimumSpeed, 75f * PaceScale * responseStep);
                climbRate = Mathf.Max(0f, climbRate);
            }

            next.y = Mathf.Min(next.y, 125f);
            Position = next;
        }

        private Vector3 SlideAlongCanyon(Vector3 next)
        {
            const float distance = 3f;
            Vector2 slope = new(
                terrain.Surface(next.x + distance, next.z) - terrain.Surface(next.x - distance, next.z),
                terrain.Surface(next.x, next.z + distance) - terrain.Surface(next.x, next.z - distance));
            Vector2 uphill = slope.normalized;
            Vector2 delta = new(next.x - Position.x, next.z - Position.z);
            delta -= uphill * Mathf.Max(0f, Vector2.Dot(delta, uphill));
            Vector3 slide = new(Position.x + delta.x, next.y, Position.z + delta.y);
            if (terrain.Surface(slide.x, slide.z) + MinClearance > Position.y + 9f)
                return new Vector3(Position.x, next.y, Position.z);
            return slide;
        }

        internal void SlowForContact()
        {
            if (Impact.Crashed)
                return;
            Vector3 forward = Attitude * Vector3.forward;
            Impact.Hit(Position, -forward, forward * Speed, .27f);
            Speed = Mathf.Max(MinimumSpeed, Speed * .78f);
        }
    }
}
