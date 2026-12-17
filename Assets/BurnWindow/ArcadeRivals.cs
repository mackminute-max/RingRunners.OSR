using UnityEngine;

namespace BurnWindow
{
    internal sealed class RotorcraftRival : IArcadeRival
    {
        private readonly RotorcraftFlight craft;
        private readonly TitanTerrain terrain;
        private readonly Transform model;
        private readonly CraftImpactEffects impacts;
        private readonly ThrusterPlume boost;
        private readonly RaceGate start;
        private readonly RivalTemperament temperament;
        private readonly RivalSkill skill;
        private readonly RivalNavigator navigator;
        private readonly RivalBurst burst = new();
        private readonly RivalRecovery recovery;

        public float BoostSeconds { get; private set; }

        internal RotorcraftRival(Transform model, int index, ArcadeDifficulty difficulty, RaceGate start, TitanTerrain terrain, GateObstacles obstacles)
        {
            this.model = model;
            this.start = start;
            this.terrain = terrain;
            boost = new ThrusterPlume(model);
            craft = new RotorcraftFlight(terrain: terrain) { Obstacles = obstacles };
            impacts = new CraftImpactEffects(model, terrain);
            temperament = RivalTemperament.For(index);
            skill = RivalSkill.For(difficulty);
            navigator = new RivalNavigator(index, temperament, skill);
            recovery = new RivalRecovery(index, skill.RecoveryDepth);
        }

        public void Reset(Vector3 gridOffset)
        {
            recovery.Reset();
            BoostSeconds = 0f;
            navigator.Reset();
            burst.Reset(temperament.BurstRest * .22f);
            craft.Reset(start, gridOffset);
            impacts.Reset();
            boost.SetFiring(false, snap: true);
            Render(active: false);
        }

        public RaceMotion Fly(TimedGates timing, RivalTraffic[] traffic, float raceTime, float dt)
        {
            RaceGate gate = timing.Gates[timing.Next];
            Vector3 forward = Quaternion.Euler(0f, craft.Heading, 0f) * Vector3.forward;
            Vector2 line = navigator.Plan(timing, recovery.IsRetrying || recovery.IsSettling(raceTime) || gate.IsPast(craft.Position) ?
                System.Array.Empty<RivalTraffic>() : traffic, craft.Position, forward * craft.Speed, raceTime,
                out float turn, out float distance);
            Vector3 target = recovery.Target(gate, timing.Next, line, craft.Position, 13f);
            float heading = Mathf.Abs(GuidanceHeading(craft, target));
            float room = Mathf.Max(75f, craft.Speed * skill.Preview * .83f);
            float corner = Mathf.InverseLerp(9f, 53f, turn) * (1f - Mathf.InverseLerp(20f, room, distance));
            float throttle = Mathf.Min(1f, temperament.TitanPower * skill.Pace) *
                Mathf.Lerp(1f, .48f + .14f * skill.LinePrecision, corner);

            if (navigator.PressingOn)
                throttle = Mathf.Min(1f, throttle + .13f);
            else if (navigator.HoldingBack)
                throttle = Mathf.Min(throttle, navigator.TrafficAction == RivalTrafficAction.Yielding ? -.22f : .24f);

            if (navigator.TrafficAction == RivalTrafficAction.StagingCounterpass)
                throttle *= .90f;
            if (navigator.TrafficAction == RivalTrafficAction.GivingRoom)
                throttle = Mathf.Min(throttle, .40f);

            float groundAhead = terrain.Surface(
                craft.Position.x + forward.x * 28f * skill.Preview,
                craft.Position.z + forward.z * 28f * skill.Preview);
            float terrainGap = craft.Position.y - groundAhead;
            if (terrain.IsCanyon)
                throttle *= Mathf.Lerp(.39f, .69f, 1f - Mathf.InverseLerp(7f, 33f, heading));

            if (heading > 47f)
                throttle = -.37f;
            else if (terrainGap < 5f && distance > 45f)
                throttle = Mathf.Min(throttle, .24f);

            throttle = recovery.TitanPower(throttle, heading, distance, raceTime);
            Vector3 gateOffset = Quaternion.Inverse(gate.Orientation) * (craft.Position - gate.Center);
            bool alignHeight = !recovery.Returning && gateOffset.z < 0f && -gateOffset.z < Mathf.Max(60f, craft.Speed * .79f) &&
                Mathf.Abs(gateOffset.y) > gate.InnerHalfHeight - 6f;
            if (alignHeight)
                throttle = Mathf.Min(throttle, -gateOffset.z < craft.Speed * .52f ? -.40f : .14f);
            bool clear = !recovery.IsRetrying && !recovery.IsSettling(raceTime) && !navigator.HoldingBack &&
                navigator.TrafficAction != RivalTrafficAction.GivingRoom &&
                navigator.TrafficAction != RivalTrafficAction.StagingCounterpass && throttle > .47f && !craft.BurstLimited && craft.BoostFuel > .01f &&
                craft.Heat < temperament.BurstHeat && heading < temperament.BurstTurn &&
                (turn < temperament.BurstTurn || distance > room * 1.38f) &&
                (!terrain.IsCanyon || (terrainGap > 21f && distance > 225f)) &&
                terrainGap > 6f && target.y - craft.Position.y < 25f;
            RotorcraftControls controls = Guide(craft, target, throttle);
            if (alignHeight && terrainGap > 12f)
                controls.Pitch = Mathf.Clamp((craft.Position.y - target.y) / 26f, -.55f, .55f);
            if (terrainGap < 8f && recovery.IsSettling(raceTime))
                controls.Climb = Mathf.Max(controls.Climb, recovery.TerrainClimb);
            controls.Boost = burst.Request(raceTime, clear, temperament);
            craft.Step(controls, dt);
            if (craft.IsBoosting)
                BoostSeconds += dt;


            return new RaceMotion(craft.PreviousPosition, craft.Position, craft.TerrainContact,
                gateContact: craft.GateContact, crashed: craft.Impact.Crashed);
        }

        internal static RotorcraftControls Guide(RotorcraftFlight craft, Vector3 target, float power) => new()
        {
            Bank = Mathf.Clamp(GuidanceHeading(craft, target) / 35f, -1f, 1f),
            Climb = Mathf.Clamp((target.y - craft.Position.y) / 9f, -1f, 1f),
            Power = power
        };

        private static float GuidanceHeading(RotorcraftFlight craft, Vector3 target)
        {
            Vector3 offset = target - craft.Position;
            float aim = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(craft.Heading, aim);
        }

        public void OnIncident(RivalIncident incident, float raceTime)
        {
            if ((incident & RivalIncident.CraftContact) != 0)
                craft.SlowForContact();
            navigator.Reset();
            recovery.OnIncident(incident, raceTime);
        }

        public void Render(bool active)
        {
            craft.ReadRenderPose(out Vector3 position, out Quaternion attitude);
            impacts.Draw(craft.Impact, ref position, ref attitude);
            model.SetPositionAndRotation(position, attitude);
            boost.SetFiring(active && craft.IsBoosting);
        }
    }

    internal sealed class ShuttleRival : IArcadeRival
    {
        private readonly ShuttleFlight craft;
        private readonly OrbitalDebris debris;
        private readonly Transform model;
        private readonly CraftImpactEffects impacts;
        private readonly RaceGate start;
        private readonly ThrusterPlume[] engines;
        private readonly RivalTemperament temperament;
        private readonly RivalSkill skill;
        private readonly RivalNavigator navigator;
        private readonly RivalBurst burst = new();
        private readonly RivalRecovery recovery;

        public float BoostSeconds { get; private set; }

        internal ShuttleRival(Transform model, int index, RaceGate start, ArcadeDifficulty difficulty, OrbitalDebris debris, bool career, int laps, float propellantAllowance, GateObstacles obstacles)
        {
            this.model = model;
            this.start = start;
            this.debris = debris;
            temperament = RivalTemperament.For(index);
            skill = RivalSkill.For(difficulty);
            navigator = new RivalNavigator(index, temperament, skill);
            recovery = new RivalRecovery(index, skill.RecoveryDepth);
            craft = new ShuttleFlight(build: career ? new OrbitalRaceBuild(false, false, 0) : default, laps: laps, propellantAllowance: propellantAllowance) { Obstacles = obstacles };
            impacts = new CraftImpactEffects(model);
            engines = new[] { R47Feedback.MainExhaust(model, -1f), R47Feedback.MainExhaust(model, 1f) };
        }

        public void Reset(Vector3 gridOffset)
        {
            recovery.Reset();
            BoostSeconds = 0f;
            navigator.Reset();
            burst.Reset(temperament.BurstRest * .13f);
            craft.Reset(start, gridOffset);
            impacts.Reset();
            foreach (ThrusterPlume engine in engines)
                engine.SetPower(0f, snap: true);
            Render(active: false);
        }

        public RaceMotion Fly(TimedGates timing, RivalTraffic[] traffic, float raceTime, float dt)
        {
            RaceGate gate = timing.Gates[timing.Next];
            Vector2 line = navigator.Plan(timing, recovery.IsRetrying || recovery.IsSettling(raceTime) || gate.IsPast(craft.Position) ?
                System.Array.Empty<RivalTraffic>() : traffic, craft.Position, craft.Velocity, raceTime,
                out float turn, out float distance);
            Vector3 target = recovery.Target(gate, timing.Next, line, craft.Position, 20f);
            float damageMargin = timing.LapCount > 1 ? Mathf.Min(8f, craft.ImpactDamage * .25f) : 0f;
            bool avoiding = debris != null && debris.TryPlanDetour(timing.NextPhysicalGate, craft.Position, raceTime,
                skill.Preview + damageMargin * .035f, skill.HazardMargin + damageMargin, recovery.Returning, ref target);
            Vector3 local = Quaternion.Inverse(craft.Attitude) * (target - craft.Position);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            Vector2 rotation = new(Mathf.Clamp(yaw / 65f, -1f, 1f), Mathf.Clamp(pitch / 55f, -1f, 1f));

            float pace = temperament.OrbitalPace * skill.Pace;
            if (debris?.DenseField == true)
                pace = Mathf.Min(pace, 42f + skill.LinePrecision * 1.5f);
            float room = Mathf.Max(45f, craft.Velocity.magnitude * (1.25f + skill.Preview * .77f));
            float corner = Mathf.InverseLerp(12f, 81f, turn) * (1f - Mathf.InverseLerp(16f, room, distance));
            pace *= Mathf.Lerp(1f, .63f + skill.LinePrecision * .12f, corner);
            if (navigator.PressingOn && !avoiding)
                pace *= 1.10f;
            else if (navigator.HoldingBack)
                pace *= navigator.TrafficAction == RivalTrafficAction.Yielding ? .68f : .84f;
            if (navigator.TrafficAction == RivalTrafficAction.StagingCounterpass)
                pace *= .94f;
            if (navigator.TrafficAction == RivalTrafficAction.GivingRoom)
                pace *= .87f;
            pace = recovery.OrbitalPace(pace, distance, raceTime);
            float progress = (float)timing.Next / timing.Gates.Length;
            bool sparePropellant = craft.UsableBudget > 150f &&
                craft.PropellantFraction > Mathf.Lerp(.39f, .15f, progress);
            bool clear = !recovery.IsRetrying && !recovery.IsSettling(raceTime) && !navigator.HoldingBack &&
                navigator.TrafficAction != RivalTrafficAction.GivingRoom &&
                navigator.TrafficAction != RivalTrafficAction.StagingCounterpass && !avoiding && debris?.DenseField != true && sparePropellant &&
                local.z > 42f && Mathf.Abs(yaw) + Mathf.Abs(pitch) < temperament.BurstTurn &&
                (turn < temperament.BurstTurn || distance > room * 1.12f);
            bool burn = burst.Request(raceTime, clear, temperament);
            if (burn)
                pace += temperament.BurstDuration * 4f;
            if (timing.LapCount > 1 && craft.UsableBudget < (timing.Gates.Length - timing.Next) * 54f)
                pace *= .86f;
            Vector3 translation = Guide(craft, gate, target, pace, skill.LinePrecision);
            bool retroBrake = recovery.UseRetroBrake(craft.Velocity, target - craft.Position, raceTime);
            craft.Step(rotation, translation, retroBrake, dt);
            if (burn && craft.LocalThrust.z > ShuttleFlight.ForwardAcceleration * .42f)
                BoostSeconds += dt;
            bool hit = debris?.Resolve(craft, raceTime, dt) == true;

            return new RaceMotion(craft.PreviousPosition, craft.Position, debrisContact: hit,
                gateContact: craft.GateContact, crashed: craft.Impact.Crashed);
        }

        internal static Vector3 Guide(ShuttleFlight craft, RaceGate gate, Vector3 target, float speed, float precision = .5f)
        {
            float opening = Mathf.InverseLerp(33f, 49f, gate.Height);
            float crossingSpeed = speed * Mathf.Lerp(.68f, 1f, opening);
            float entryDistance = -Vector3.Dot(craft.Position - gate.Center, gate.Normal);
            float brakingRoom = Mathf.Max(0f, entryDistance - Mathf.Lerp(14f, 36f, precision));
            float approachSpeed = Mathf.Min(speed, Mathf.Sqrt(crossingSpeed * crossingSpeed + 10f * brakingRoom));
            Vector3 desired = Vector3.ClampMagnitude((target - craft.Position) * .48f, approachSpeed);
            Vector3 local = Quaternion.Inverse(craft.Attitude) * (desired - craft.Velocity) * Mathf.Lerp(1.34f, 2.06f, precision);
            return new Vector3(
                Mathf.Clamp(local.x / ShuttleFlight.TranslationAcceleration, -1f, 1f),
                Mathf.Clamp(local.y / ShuttleFlight.TranslationAcceleration, -1f, 1f),
                Mathf.Clamp(local.z / (local.z < 0f ? ShuttleFlight.ReverseAcceleration : ShuttleFlight.ForwardAcceleration), -1f, 1f));
        }

        public void OnIncident(RivalIncident incident, float raceTime)
        {
            if ((incident & RivalIncident.CraftContact) != 0)
                craft.SlowForContact();
            navigator.Reset();
            recovery.OnIncident(incident, raceTime);
        }

        public void Render(bool active)
        {
            Vector3 position = craft.Position;
            Quaternion attitude = craft.Attitude;
            impacts.Draw(craft.Impact, ref position, ref attitude);
            model.SetPositionAndRotation(position, attitude);
            float power = active ? craft.LocalThrust.z / ShuttleFlight.ForwardAcceleration : 0f;
            foreach (ThrusterPlume engine in engines)
                engine.SetPower(power);
        }
    }

    internal static class RivalGuidance
    {
        internal static Vector3 Target(RaceGate gate, Vector2 lane, Vector3 position, float runThrough, ref bool recovering,
            float recoveryDepth = 65f)
        {
            float side = Vector3.Dot(position - gate.Center, gate.Normal);
            if (side >= 0f)
                recovering = true;
            else if (side <= -40f)
                recovering = false;

            Vector3 local = new(lane.x, lane.y, recovering ? -recoveryDepth : runThrough);
            return gate.Center + gate.Orientation * local;
        }
    }
}
