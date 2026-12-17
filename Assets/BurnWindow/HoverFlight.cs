using UnityEngine;

namespace BurnWindow
{
    internal struct HoverControls
    {
        internal float Steer;
        internal float Throttle;
        internal float Brake;
        internal float LeftAirbrake;
        internal float RightAirbrake;
        internal bool Boost;
    }

    internal sealed class HoverFlight
    {
        private const float TopSpeed = 89f;
        private const float BoostSpeed = 125f;
        private const float HeatRate = .43f;
        private const float BankSupport = 28f;
        private readonly HoverCourse course;
        private readonly ControllerTuning playerTuning;
        private float steerCommand;
        private Vector2 velocity;
        private float heading;
        private float visualRoll;
        private bool scraping;
        private bool compressionContact;
        private float verticalVelocity;
        private float jumpLap;
        private Vector3 inAir;
        private const float JumpGravity = 20f;

        internal float Station { get; private set; }
        internal int Route { get; private set; }
        internal bool RouteLocked { get; private set; }
        internal float Lateral { get; private set; }
        internal Vector3 Position { get; private set; }
        internal Vector3 PreviousPosition { get; private set; }
        internal Quaternion Attitude { get; private set; }
        internal float Speed => velocity.magnitude;
        internal float Heat { get; private set; }
        internal bool Cooling { get; private set; }
        internal bool Boosting { get; private set; }
        internal float Heading => heading;
        internal float Slip { get; private set; }
        internal float LeftAirbrake { get; private set; }
        internal float RightAirbrake { get; private set; }
        internal float BoostSeconds { get; private set; }
        internal bool Airborne { get; private set; }
        internal int Landings { get; private set; }
        internal int MissedLandings { get; private set; }
        internal bool BottomingOut { get; private set; }

        internal HoverFlight(HoverCourse course, ControllerTuning playerTuning = null)
        {
            this.course = course;
            this.playerTuning = playerTuning;
        }

        internal void Reset(float station, float lateral)
        {
            Route = SwitchyardTrack.Service;
            RouteLocked = false;
            Place(station, lateral);
            Heat = BoostSeconds = 0f;
            Landings = MissedLandings = 0;
            Cooling = false;
        }

        private void Place(float station, float lateral)
        {
            Station = station;
            Lateral = lateral;
            HoverCourse.Frame road = course.Sample(station, Route);
            heading = Mathf.Atan2(road.Forward.x, road.Forward.z) * Mathf.Rad2Deg;
            Position = PreviousPosition = road.Surface(lateral, HoverCourse.HoverHeight);
            Attitude = Quaternion.LookRotation(road.Forward, road.Up);
            velocity = Vector2.zero;
            Slip = visualRoll = LeftAirbrake = RightAirbrake = 0f;
            Boosting = scraping = Airborne = compressionContact = BottomingOut = false;
            verticalVelocity = steerCommand = 0f;
        }

        internal RaceMotion Step(HoverControls input, TimedGates timing, float dt)
        {
            if (Airborne)
                return FlyJump(input, dt);

            float expected = course.ExpectedStation(timing.Next);
            if (Station > expected + 9f)
            {
                // A recovery moves the craft behind the missed gate without sweeping a scoreable segment.
                if (course.IsSprint && expected < SwitchyardTrack.Commit)
                    RouteLocked = false;
                Place(expected - 18f, 0f);
                return new RaceMotion(Position, Position, gateContact: true, routeProgress: Station);
            }

            PreviousPosition = Position;
            HoverCourse.Frame currentRoad = course.Sample(Station, Route);
            LeftAirbrake = Mathf.MoveTowards(LeftAirbrake, input.LeftAirbrake, 9f * dt);
            RightAirbrake = Mathf.MoveTowards(RightAirbrake, input.RightAirbrake, 9f * dt);
            float airbrake = Mathf.Max(LeftAirbrake, RightAirbrake);
            float directional = RightAirbrake - LeftAirbrake;
            float speed = Speed;
            HoverHandling handling = playerTuning?.HoverHandling;
            float turnRate = handling?.Get(HoverChannel.TurnRate) ?? 1f;
            float response = handling?.Get(HoverChannel.Response) ?? 1f;
            float brakeTurn = handling?.Get(HoverChannel.AirbrakeTurn) ?? 1f;
            float steeringRate = Mathf.Lerp(108f, 69f, Mathf.InverseLerp(10f, TopSpeed, speed));
            steerCommand = Mathf.Lerp(steerCommand, input.Steer, 1f - Mathf.Exp(-24f * response * dt));
            heading += (steerCommand * steeringRate * turnRate + directional * 43f * brakeTurn) * dt;
            Vector2 nose = new(Mathf.Sin(heading * Mathf.Deg2Rad), Mathf.Cos(heading * Mathf.Deg2Rad));

            float burn = input.Boost && input.Throttle > .2f && input.Brake < .12f && !Cooling ?
                Mathf.Min(dt, (1f - Heat) / HeatRate) : 0f;
            Boosting = burn > 0f;
            BoostSeconds += burn;
            Heat = Mathf.Clamp01(Heat + (Boosting ? burn * HeatRate : -.24f * dt));
            if (Heat >= .9999f)
                Cooling = true;
            else if (Heat <= .43f)
                Cooling = false;

            // A directional brake turns the nose quickly without immediately redirecting momentum.
            Vector2 travel = speed > .15f ? velocity / speed : nose;
            float travelAngle = Mathf.Atan2(travel.x, travel.y) * Mathf.Rad2Deg;
            float gripTuning = handling?.Get(HoverChannel.Grip) ?? 1f;
            float brakeGripTuning = handling?.Get(HoverChannel.AirbrakeGrip) ?? 1f;
            float cornerGrip = 7.15f * gripTuning;
            float settledGrip = cornerGrip * Mathf.Lerp(1.19f, 1f, Mathf.Abs(steerCommand));
            float brakeGrip = Mathf.Min(settledGrip, 2.35f * brakeGripTuning);
            float grip = Mathf.Lerp(settledGrip, brakeGrip, airbrake);
            float slipAngle = Mathf.DeltaAngle(travelAngle, heading);
            float crossfall = Mathf.Abs(currentRoad.Right.y);
            float support = Mathf.Sqrt(1f - crossfall * crossfall);
            float lateralLimit = Mathf.Lerp(155f * gripTuning, 65f * brakeGripTuning, airbrake) * Mathf.Lerp(1f, support, .55f);
            travelAngle = RedirectTravel(travelAngle, heading, speed, grip, lateralLimit, dt);
            Slip = Mathf.Abs(slipAngle);
            float target = Mathf.Lerp(TopSpeed * input.Throttle, BoostSpeed, burn / dt) * (1f - input.Brake * .90f);
            float acceleration = speed < target ? 32f : Mathf.Lerp(13f, 67f, input.Brake);
            speed = Mathf.MoveTowards(speed, target, acceleration * dt);
            speed = Mathf.Max(0f, speed - (18f * airbrake +
                Mathf.Min(28f, Mathf.Max(0f, Slip - 3f) * .39f) * Mathf.Lerp(1f, .32f, airbrake)) * dt);
            velocity = new Vector2(Mathf.Sin(travelAngle * Mathf.Deg2Rad), Mathf.Cos(travelAngle * Mathf.Deg2Rad)) * speed;
            velocity += BankAcceleration(currentRoad, speed) * dt;
            if (velocity.sqrMagnitude > .0225f)
                Slip = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg, heading));

            Vector3 next = currentRoad.Surface(Lateral) + new Vector3(velocity.x, 0f, velocity.y) * dt;
            if (course.IsSprint && !RouteLocked && next.z >= SwitchyardTrack.DecisionStart)
            {
                Route = next.x >= 0f ? SwitchyardTrack.Bypass : SwitchyardTrack.Service;
                RouteLocked = next.z >= SwitchyardTrack.Commit;
            }
            float station = course.Project(next, Station, Route);
            HoverCourse.Frame road = course.Sample(station, Route);
            Vector3 flatRight = new(road.Right.x, 0f, road.Right.z);
            float lateral = Vector3.Dot(next - road.Center, flatRight) / flatRight.sqrMagnitude;
            float edge = course.WidthAt(station, Route) - 1.25f;
            bool contact = Mathf.Abs(lateral) > edge;
            if (contact)
            {
                Vector2 wall = new Vector2(flatRight.x, flatRight.z).normalized * Mathf.Sign(lateral);
                float outward = Mathf.Max(0f, Vector2.Dot(velocity, wall));
                // A shallow rail brush on a bank keeps speed along the rail. A nose-first strike still scrubs it.
                float bankWeight = Mathf.InverseLerp(.06f, .36f, crossfall);
                float bankRetention = scraping ? 1f - Mathf.Clamp01(outward / 18f) * .026f :
                    Mathf.Lerp(.97f, .71f, Mathf.Clamp01(outward / 35f));
                float retention = Mathf.Lerp(scraping ? .987f : .71f, bankRetention, bankWeight);
                velocity = (velocity - wall * outward * 1.16f) * retention;
            }

            if (course.HasJump && course.InGap(station))
            {
                float lip = station - course.LapStation(station) + course.Lip;
                if (Station >= lip || station < Station)
                {
                    Place(Station + 5f, 0f);
                    return new RaceMotion(Position, Position, gateContact: true, routeProgress: Station);
                }
                return LaunchJump(lip, station, lateral, dt);
            }

            Station = station;
            Lateral = Mathf.Clamp(lateral, -edge, edge);
            Position = road.Surface(Lateral, HoverCourse.HoverHeight);
            Vector3 forward = Vector3.ProjectOnPlane(new Vector3(nose.x, 0f, nose.y), road.Up).normalized;
            visualRoll = Mathf.MoveTowards(visualRoll, -steerCommand * 9f - directional * 7f, 48f * dt);
            Attitude = Quaternion.LookRotation(forward, road.Up) * Quaternion.Euler(0f, 0f, visualRoll);
            bool newContact = contact && !scraping;
            scraping = contact;
            if (course.HasJump)
            {
                float lapStation = course.LapStation(Station);
                bool inCompression = lapStation >= course.CompressionStart && lapStation <= course.CompressionEnd;
                if (!inCompression)
                {
                    compressionContact = false;
                    BottomingOut = false;
                }
                else if (!compressionContact && Speed > 92f)
                {
                    compressionContact = BottomingOut = true;
                    velocity *= .78f;
                    newContact = true;
                }
            }
            return new RaceMotion(PreviousPosition, Position, gateContact: newContact, routeProgress: Station);
        }

        internal static Vector2 BankAcceleration(HoverCourse.Frame road, float speed)
        {
            // Only the crossfall acts here. A crest or ramp with no bank contributes no sideways force.
            Vector2 horizontalRight = new(road.Right.x, road.Right.z);
            float moving = Mathf.InverseLerp(7f, 24f, speed);
            return horizontalRight * (-road.Right.y * BankSupport * moving);
        }

        internal static float RedirectTravel(float travel, float heading, float speed, float grip, float lateralLimit, float dt)
        {
            float response = Mathf.Abs(Mathf.DeltaAngle(travel, heading)) * (1f - Mathf.Exp(-grip * dt));
            float maxTurn = lateralLimit / Mathf.Max(8f, speed) * Mathf.Rad2Deg * dt;
            return Mathf.MoveTowardsAngle(travel, heading, Mathf.Min(response, maxTurn));
        }

        private RaceMotion LaunchJump(float lip, float proposedStation, float lateral, float dt)
        {
            float crossing = Mathf.InverseLerp(Station, proposedStation, lip);
            HoverCourse.Frame ramp = course.Sample(lip - .01f);
            Lateral = Mathf.Clamp(lateral, -HoverCourse.HalfWidth + 1.25f, HoverCourse.HalfWidth - 1.25f);
            jumpLap = lip - course.Lip;
            Station = lip;
            inAir = ramp.Surface(Lateral, HoverCourse.HoverHeight);
            verticalVelocity = Speed * HoverCourse.KestrelLaunchGrade;
            Airborne = true;
            Boosting = false;
            return FlyJump(default, dt * (1f - crossing), preservePrevious: true);
        }

        private RaceMotion FlyJump(HoverControls input, float dt, bool preservePrevious = false)
        {
            if (!preservePrevious)
                PreviousPosition = Position;
            Boosting = false;
            Heat = Mathf.Max(0f, Heat - .24f * dt);
            if (Heat <= .43f)
                Cooling = false;

            heading += input.Steer * 32f * (playerTuning?.HoverHandling.Get(HoverChannel.TurnRate) ?? 1f) * dt;
            Vector3 horizontal = new(velocity.x, 0f, velocity.y);
            inAir += horizontal * dt + Vector3.up * (verticalVelocity * dt - .5f * JumpGravity * dt * dt);
            verticalVelocity -= JumpGravity * dt;
            Station = course.Project(inAir, Station);
            HoverCourse.Frame road = course.Sample(Station);
            Vector3 right = new(road.Right.x, 0f, road.Right.z);
            Lateral = Vector3.Dot(inAir - road.Center, right) / right.sqrMagnitude;
            Position = inAir;
            Vector3 nose = new(Mathf.Sin(heading * Mathf.Deg2Rad), verticalVelocity / Mathf.Max(18f, Speed),
                Mathf.Cos(heading * Mathf.Deg2Rad));
            Attitude = Quaternion.LookRotation(nose, Vector3.up);

            float along = Station - jumpLap;
            float landingHeight = course.Sample(course.Landing).Surface(0f, HoverCourse.HoverHeight).y;
            if (along > course.ApronEnd || (along < course.Landing && inAir.y < landingHeight - 1.1f && verticalVelocity < 0f))
                return MissJump();

            if (along >= course.Landing && verticalVelocity <= 0f)
            {
                Vector3 surface = road.Surface(Lateral, HoverCourse.HoverHeight);
                if (inAir.y <= surface.y)
                {
                    if (Mathf.Abs(Lateral) > HoverCourse.HalfWidth - 1.25f)
                        return MissJump();

                    bool rough = verticalVelocity < -22f || Slip > 28f;
                    if (rough)
                        velocity *= .78f;
                    Position = surface;
                    Airborne = false;
                    Landings++;
                    return new RaceMotion(PreviousPosition, Position, gateContact: rough, routeProgress: Station);
                }
            }
            return new RaceMotion(PreviousPosition, Position, routeProgress: Station);
        }

        private RaceMotion MissJump()
        {
            MissedLandings++;
            if (TrialVerification.KestrelSmoke)
                Debug.LogWarning($"KESTREL missed jump at {Station - jumpLap - course.Lip:F1} m, lateral {Lateral:F1} m, altitude {Position.y:F1} m, speed {Speed:F1} m/s.");
            Place(jumpLap + course.Lip - 62f, 0f);
            return new RaceMotion(Position, Position, gateContact: true, routeProgress: Station);
        }

        internal void SlowForContact() => velocity *= .83f;
    }
}
