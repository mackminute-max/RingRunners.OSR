using UnityEngine;

namespace BurnWindow
{
    internal struct GroundInput
    {
        internal float Steer, Throttle, Brake;
        internal float RiderWeight;
        internal bool Handbrake, DirectionPedals;
    }

    internal interface IGroundSurface
    {
        bool IsSurface(Collider collider);
        float Grip(Collider collider);
        // The surface at one point of a collider. Courses with one grip per collider keep this default;
        // the offroad terrain blends its painted layers.
        SurfaceSample SurfaceAt(Collider collider, Vector3 point) => SurfaceSample.Grippy(Grip(collider));
    }

    internal interface IGroundVehicle
    {
        Rigidbody Body { get; }
        float Speed { get; }
        string Gear { get; }
        float EngineRpm { get; }
        int Contacts { get; }
        void Reset(Vector3 position, Quaternion rotation, float speed = 0f);
        void Step(GroundInput input, float dt);
        void DrawWheels(Transform[] models);
    }

    // A sprung rigid body with four independently loaded tires and a rear-wheel drivetrain.
    internal sealed class GroundDriving : IGroundVehicle
    {
        private const int GearCount = 6;
        private const float DirectionChangeSpeed = .18f;
        // Triggers rarely rest at exactly zero, and a braked car can creep, so gear changes need some slack.
        private const float PedalDeadzone = .05f;
        private const float GearChangeSpeed = 1.2f;
        private const float ExtraLockResponseStart = .24f;
        private const float HandbrakeReleaseSeconds = .14f;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly IGroundSurface course;
        // Loose-surface grip and air levelling only apply off road; tarmac circuits keep their tuned handling.
        private readonly bool looseGround;
        private readonly GroundTuning tuningOverride;
        private GroundHandlingProfile profile;
        private readonly GroundCarRig rig;
        private readonly Transform[] wheelModels;
        private readonly float modelWheelRadius;
        private readonly Wheel[] wheels = { new(), new(), new(), new() };
        private float shiftTimer;
        private float steering;
        private float handbrakeRelease, slideRecovery;
        private float airTime, jumpFeedback, airborne;
        private int gear;
        private bool reverse;
        // +1 while drifting with the nose swung to the right, -1 to the left, 0 with grip.
        private float driftDirection;

        private sealed class Wheel
        {
            internal Vector3 Mount, Point, Normal;
            internal float Length, Load, Surface, Omega, Angle, Steer, ShownSteer, SlipDegrees;
            internal float Drag, Roughness;
            // The drawn suspension length: never lets the tyre's circle or its width sink into the ground.
            internal float Shown;
            internal SurfaceKind Kind;
        }

        public Rigidbody Body { get; }
        public float Speed => Body.linearVelocity.magnitude;
        public string Gear => reverse ? "R" : (gear + 1).ToString();
        public int Contacts { get; private set; }
        internal float RearSlip { get; private set; }
        public float EngineRpm { get; private set; }
        internal GroundTelemetry Telemetry { get; private set; }
        internal void EnableTelemetry() => Telemetry = new GroundTelemetry();
        internal GroundHandlingProfile CopyProfile() => profile.Copy();
        internal bool UsesSpeedSensitiveSteeringLock => profile.Arcade || profile.UseSteeringLockTable || profile.UseGripBasedSteeringLock;
        internal GroundStabilityAssist StabilityAssist { get; set; } = GroundStabilityAssist.Low;
        internal bool SampleHaptics { get; set; }
        internal float BrakeLimit { get; private set; }
        internal float RoadVibration { get; private set; }
        internal float BrakingVibration { get; private set; }
        internal bool Reversing => reverse;
        internal bool Drifting => driftDirection != 0f;
        internal bool Arcade => profile.Arcade;
        internal float CorneringScale => profile.CorneringScale;
        internal float LooseSurfaceGrip => profile.LooseSurfaceGrip;
        internal float BrakingScale => profile.BrakingScale;
        internal float ArcadeTopSpeed => profile.ArcadeThrustTopSpeed;

        // The stick an arcade car needs to follow a line of this curvature (1/m, positive to the right).
        internal float StickForCurvature(float curvature)
        {
            if (!profile.Arcade)
                return StickForSteeringAngle(Mathf.Atan(2f * profile.HalfWheelbase * curvature) * Mathf.Rad2Deg);
            GroundTuning tuning = tuningOverride ?? DevPanel.Settings.CarHandling;
            float speed = Mathf.Max(1f, Speed);
            float maximum = ArcadeMaxTurnRate(speed, profile.ArcadeSteeringLock * tuning.Get(GroundChannel.Steering));
            if (maximum <= .001f)
                return Mathf.Sign(curvature);
            return Mathf.Sign(curvature) * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(curvature) * speed / maximum),
                1f / profile.SteeringInputExponent);
        }

        internal GroundDriving(GameObject car, IGroundSurface course, GroundHandlingProfile handlingProfile,
            Transform[] wheelModels, GroundTuning tuningOverride = null, GroundCarRig rig = null)
        {
            this.course = course;
            looseGround = course is GroundCourse { IsOffroad: true };
            this.tuningOverride = tuningOverride;
            this.wheelModels = wheelModels;
            this.rig = rig;
            modelWheelRadius = rig?.WheelRadius ?? handlingProfile.WheelRadius;
            Body = car.AddComponent<Rigidbody>();
            SetProfile(handlingProfile);
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        internal void SetProfile(GroundHandlingProfile handlingProfile)
        {
            // The car's geometry comes from its model, whatever profile is applied on top of it.
            if (rig != null)
                handlingProfile = rig.Apply(handlingProfile);
            float spinScale = profile == null ? 1f : profile.WheelRadius / handlingProfile.WheelRadius;
            profile = handlingProfile;
            handbrakeRelease = slideRecovery = driftDirection = 0f;
            Body.mass = profile.Mass;
            Body.centerOfMass = new Vector3(profile.CenterOfMassX, profile.CenterOfMassY, profile.CenterOfMassZ);
            Body.inertiaTensor = new Vector3(profile.InertiaTensorX, profile.InertiaTensorY, profile.InertiaTensorZ);
            Body.angularDamping = profile.AngularDamping;
            Body.maxAngularVelocity = profile.MaxAngularVelocity;

            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].Mount = new Vector3(i % 2 == 0 ? -profile.HalfTrack : profile.HalfTrack,
                    profile.WheelMountHeight, i < 2 ? profile.HalfWheelbase : -profile.HalfWheelbase);
                if (spinScale != 1f)
                {
                    wheels[i].Omega *= spinScale;
                    float modelScale = profile.WheelRadius / modelWheelRadius;
                    wheelModels[i].localScale = new Vector3(1f, modelScale, modelScale);
                }
            }
        }

        public void Reset(Vector3 position, Quaternion rotation, float speed = 0f)
        {
            Body.position = position;
            Body.rotation = rotation;
            Body.linearVelocity = rotation * Vector3.forward * speed;
            Body.angularVelocity = Vector3.zero;
            gear = 0;
            steering = shiftTimer = RearSlip = driftDirection = 0f;
            handbrakeRelease = slideRecovery = airTime = jumpFeedback = airborne = 0f;
            reverse = false;
            EngineRpm = profile.IdleRpm;
            Contacts = 0;
            BrakeLimit = RoadVibration = BrakingVibration = 0f;
            Telemetry?.Reset(Body.linearVelocity);
            foreach (Wheel wheel in wheels)
            {
                wheel.Angle = wheel.Steer = wheel.ShownSteer = wheel.Load = 0f;
                wheel.Omega = speed / profile.WheelRadius;
                wheel.Length = wheel.Shown = profile.ResetSuspensionLength;
            }
        }

        public void Step(GroundInput input, float dt)
        {
            Telemetry?.Sample(Body, dt);
            Vector3 up = Body.rotation * Vector3.up;
            Vector3 forward = Body.rotation * Vector3.forward;
            float signedSpeed = Vector3.Dot(Body.linearVelocity, forward);
            ResolveDirectionPedals(ref input, signedSpeed);

            GroundTuning tuning = tuningOverride ?? DevPanel.Settings.CarHandling;
            input.Throttle = Pedal(input.Throttle, profile.ThrottleInputExponent);
            input.Brake = Pedal(input.Brake, profile.BrakeInputExponent);
            GroundStabilityAssist assist = GroundSession.Active?.Player == this ? DevPanel.Settings.GroundAssist : StabilityAssist;
            float lockAngle = AvailableSteeringLock(tuning);
            float yawRate = Vector3.Dot(Body.angularVelocity, up);
            float extraLock = ExtraSteeringLock(input.Steer, yawRate, lockAngle, tuning);
            float response = Mathf.Sign(input.Steer) * Mathf.Pow(Mathf.Abs(input.Steer), profile.SteeringInputExponent);
            float target = lockAngle * response + Mathf.Sign(response) * extraLock *
                Mathf.InverseLerp(ExtraLockResponseStart, 1f, Mathf.Abs(response));
            // Arcade handling steers the car itself, so the older slide helpers stay out of the way.
            float assistTorque = profile.Arcade ? 0f :
                CountersteerHelp(ref target, input, assist, yawRate, signedSpeed, lockAngle + extraLock, dt);
            float steerRate = Mathf.Lerp(profile.LowSpeedSteeringRate, profile.HighSpeedSteeringRate,
                Mathf.InverseLerp(profile.SteeringRateFadeStartSpeed, profile.SteeringRateFadeEndSpeed, Speed)) *
                tuning.Get(GroundChannel.Response);
            MoveSteering(target, dt * steerRate);
            int previousContacts = Contacts;
            Contacts = 0;
            RearSlip = 0f;
            BrakeLimit = RoadVibration = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                wheel.Steer = i < 2 ? Ackermann(TireSteering(), wheel.Mount.x) : 0f;
                wheel.ShownSteer = i < 2 ? Ackermann(steering, wheel.Mount.x) : 0f;
                FindContact(wheel, up, Quaternion.AngleAxis(wheel.Steer, up) * forward);
                if (wheel.Load > 0f)
                    Contacts++;
            }
            GroundSession.ApplyContactWeight(Body, Contacts, wheels.Length);
            airborne = Contacts == 0 ? airborne + dt : 0f;
            if (SampleHaptics)
                SampleDrivingFeedback(input, signedSpeed, previousContacts, dt);
            else
                airTime = jumpFeedback = BrakingVibration = 0f;

            float frontTransfer = AntiRoll(wheels[0], wheels[1], profile.FrontAntiRollRate);
            float rearTransfer = AntiRoll(wheels[2], wheels[3], profile.RearAntiRollRate);
            float wheelTorque = DriveTorque(input, dt) * tuning.Get(GroundChannel.Power);
            float gripScale = tuning.Get(GroundChannel.Grip);
            float brakeScale = tuning.Get(GroundChannel.Brakes);
            float brake = input.Brake;
            if (!input.DirectionPedals && signedSpeed < -profile.ForwardReengageSpeed && input.Throttle > 0f)
                brake = Mathf.Max(brake, input.Throttle);
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                bool rear = i >= 2;
                float brakeTorque = brake * (rear ? profile.RearBrakeTorque : profile.FrontBrakeTorque) * brakeScale;
                if (rear && input.Handbrake)
                    brakeTorque += profile.HandbrakeTorque * tuning.Get(GroundChannel.RearBrake) * (Drifting ? .2f : 1f);
                float drive = rear && (reverse || signedSpeed >= -profile.ForwardReengageSpeed) ? wheelTorque : 0f;
                float transfer = (rear ? rearTransfer : frontTransfer) * (i % 2 == 0 ? 1f : -1f);
                ApplyTire(i, wheel.Load + transfer, drive, brakeTorque, forward, up, dt, gripScale, input.Handbrake);
            }
            handbrakeRelease = input.Handbrake ? HandbrakeReleaseSeconds : Mathf.Max(0f, handbrakeRelease - dt);

            float leftLoad = wheels[0].Load + wheels[2].Load;
            float rightLoad = wheels[1].Load + wheels[3].Load;
            float rollSupport = Mathf.Clamp01(Mathf.Min(leftLoad, rightLoad) / profile.FullRollSupportLoad);
            float rollRate = Vector3.Dot(Body.angularVelocity, forward);
            Body.AddTorque(-forward * (rollRate * profile.RollDamper * rollSupport));
            bool highAssist = assist == GroundStabilityAssist.High;
            float yawGain = highAssist ? profile.HighStabilityYawGain : profile.LiftOffYawGain;
            if (profile.Arcade)
                ArcadeHandling(input, tuning, up, forward, signedSpeed, dt);
            else if (assist != GroundStabilityAssist.Off && yawGain > 0f && Contacts >= 3 && signedSpeed > 0f && !input.Handbrake)
                StabilizeYaw(input.Throttle, signedSpeed, up, yawGain, highAssist);
            if (Contacts >= 3 && assistTorque != 0f)
                Body.AddTorque(up * assistTorque);
            Body.AddForce(-Body.linearVelocity * (profile.LinearDrag + profile.QuadraticDrag * Speed));
            // Loose ground and the methane ford drag the car down through its tyres.
            float rolling = 0f;
            foreach (Wheel wheel in wheels)
                if (wheel.Load > 0f)
                    rolling += wheel.Drag * .25f;
            if (rolling > 0f)
                Body.AddForce(-Vector3.ProjectOnPlane(Body.linearVelocity, up) * rolling, ForceMode.Acceleration);
            if (Contacts > 1)
            {
                Body.AddForce(-up * (profile.Downforce * Speed * Speed));
                if (profile.RearDownforce > 0f)
                    Body.AddForceAtPosition(-up * (profile.RearDownforce * Speed * Speed),
                        Body.worldCenterOfMass - forward * profile.HalfWheelbase);
            }
        }

        private static float ArcadeGravityScale => Mathf.Lerp(1f, -Physics.gravity.y / 9.81f, .5f);

        private float ArcadeMaxTurnRate(float speed, float lockDegrees) => Mathf.Min(profile.ArcadeMaxYawRate,
            Mathf.Min(profile.ArcadeLateralAcceleration * ArcadeGravityScale / Mathf.Max(1f, speed),
                speed * Mathf.Tan(lockDegrees * Mathf.Deg2Rad) / (2f * profile.HalfWheelbase)));

        // The front wheels show full lock, but at speed the tires are only turned as far as the path needs.
        // Turning them further would act as a brake.
        private float TireSteering()
        {
            if (!profile.Arcade || Speed <= 6f)
                return steering;
            float needed = Mathf.Atan(2f * profile.HalfWheelbase * profile.ArcadeLateralAcceleration / (Speed * Speed)) *
                Mathf.Rad2Deg + 3f;
            return Mathf.Clamp(steering, -needed, needed);
        }

        // Grip under an axle relative to asphalt, with offroad tyres winning back some of what loose ground takes.
        private float AxleGrip(int left, int right)
        {
            if (!looseGround)
                return 1f;
            Wheel a = wheels[left], b = wheels[right];
            float grip = a.Load > 0f && b.Load > 0f ? (a.Surface + b.Surface) * .5f :
                a.Load > 0f ? a.Surface : b.Load > 0f ? b.Surface : GroundSurfaces.AsphaltGrip;
            float relative = Mathf.Min(1f, grip / GroundSurfaces.AsphaltGrip);
            return 1f - (1f - relative) * (1f - profile.LooseSurfaceGrip);
        }

        // The surface the car is on, as the arcade handling sees it: 1 on asphalt, less on loose ground.
        internal float SurfaceGrip => (AxleGrip(0, 1) + AxleGrip(2, 3)) * .5f;

        private void ArcadeHandling(GroundInput input, GroundTuning tuning, Vector3 up, Vector3 forward, float signedSpeed,
            float dt)
        {
            if (Contacts < 3)
            {
                if (Contacts == 0)
                {
                    driftDirection = 0f;
                    LevelInAir(up, forward, dt);
                }
                return;
            }

            Vector3 travel = Vector3.ProjectOnPlane(Body.linearVelocity, up);
            Vector3 heading = Vector3.ProjectOnPlane(forward, up).normalized;
            float speed = travel.magnitude;
            // Positive when the nose points to the right of the direction of travel.
            float slide = speed > 3f ? -Vector3.SignedAngle(heading, travel, up) : 0f;
            bool backwards = signedSpeed < 0f;
            float gravityScale = ArcadeGravityScale;
            // Loose ground: less traction, braking and cornering grip, and a lazier nose, so the car slides.
            float frontGrip = AxleGrip(0, 1), rearGrip = AxleGrip(2, 3);
            float surface = (frontGrip + rearGrip) * .5f;

            float thrust = profile.ArcadeThrust * tuning.Get(GroundChannel.Power) * gravityScale * Mathf.Min(1f, surface * 1.12f);
            if (!reverse && signedSpeed > -1f && input.Throttle > 0f)
            {
                float fade = Mathf.Clamp01((profile.ArcadeThrustTopSpeed - speed) / 30f);
                Vector3 push = Drifting && speed > 1f ? travel / speed : heading;
                Body.AddForce(push * (input.Throttle * thrust * fade), ForceMode.Acceleration);
            }
            if (input.Brake > 0f && speed > 1f)
            {
                Body.AddForce(-travel / speed * (input.Brake * profile.ArcadeBrakeBoost * gravityScale * surface *
                    Mathf.Clamp01(speed / 5f)), ForceMode.Acceleration);
                // The grippier side brakes harder and pulls the nose towards it.
                float pull = (AxleGrip(1, 3) - AxleGrip(0, 2)) * input.Brake * Mathf.InverseLerp(5f, 25f, speed);
                Body.AddTorque(up * (pull * 1.6f * gravityScale), ForceMode.Acceleration);
            }

            float lateral = profile.ArcadeLateralAcceleration * surface;
            float lockDegrees = profile.ArcadeSteeringLock * tuning.Get(GroundChannel.Steering);
            float command = Mathf.Clamp(steering / Mathf.Max(1f, lockDegrees), -1f, 1f);
            UpdateDrift(input, command, speed, slide, backwards);

            float yawRate = Vector3.Dot(Body.angularVelocity, up);
            float targetYaw;
            if (Drifting)
            {
                float into = command * driftDirection;
                float amount = Mathf.InverseLerp(-.6f, 1f, into);
                float targetSlide = profile.DriftMaxSlipDegrees * amount;
                float pathRate = Mathf.Lerp(.1f, 1f, amount) * driftDirection *
                    Mathf.Min(1.5f, .8f * lateral * gravityScale / Mathf.Max(8f, speed));
                if (speed > 1f)
                    Body.AddForce(Quaternion.AngleAxis(pathRate * Mathf.Rad2Deg * dt, up) * travel - travel,
                        ForceMode.VelocityChange);
                targetYaw = pathRate + (targetSlide * driftDirection - slide) * Mathf.Deg2Rad * 3.5f;
            }
            else
            {
                // A spin or a knock that leaves the car mostly sideways is left to the tires.
                if (Mathf.Abs(slide) > 100f && !backwards)
                    return;
                // A slippery rear axle lets the nose come round further than the path.
                float rotation = 1f + Mathf.Clamp(frontGrip - rearGrip, 0f, .4f) * .8f;
                targetYaw = command * ArcadeMaxTurnRate(speed, lockDegrees) * (backwards ? -1f : 1f) * rotation;
                Vector3 wanted = (backwards ? -heading : heading) * speed;
                if (speed > 3f && !input.Handbrake)
                {
                    float turn = lateral * gravityScale / Mathf.Max(4f, speed) * dt;
                    Body.AddForce(Vector3.RotateTowards(travel, wanted, turn, 0f) - travel, ForceMode.VelocityChange);
                }
            }

            float grip = Mathf.InverseLerp(.5f, 4f, speed) * Mathf.Lerp(.55f, 1f, surface);
            float push2 = Mathf.Clamp((targetYaw - yawRate) * profile.ArcadeYawResponse, -14f, 14f) * gravityScale;
            Body.AddTorque(up * (push2 * grip), ForceMode.Acceleration);
        }

        // In the air, an arcade car with levelling eases its pitch and roll towards level, so it lands on its wheels.
        private void LevelInAir(Vector3 up, Vector3 forward, float dt)
        {
            if (!looseGround || profile.AirLevelling <= 0f || airborne < .12f)
                return;
            Vector3 level = Vector3.Cross(up, Vector3.up);
            Vector3 spin = Body.angularVelocity;
            Vector3 yaw = Vector3.Project(spin, up);
            Vector3 correction = level * 3.2f - (spin - yaw) * 1.6f;
            Body.AddTorque(correction * profile.AirLevelling, ForceMode.Acceleration);
        }

        // R1 while steering starts a drift. It ends when the car is straightened out, counter-steered or too slow.
        private void UpdateDrift(GroundInput input, float command, float speed, float slide, bool backwards)
        {
            if (!Drifting)
            {
                if (input.Handbrake && !backwards && speed > profile.DriftMinSpeed && Mathf.Abs(command) > .2f)
                    driftDirection = Mathf.Sign(command);
                return;
            }

            float into = command * driftDirection;
            float held = slide * driftDirection;
            bool straightened = !input.Handbrake && into < .15f && (held < 22f || input.Throttle < .1f);
            bool countered = !input.Handbrake && into < -.45f && held < 25f;
            if (speed < profile.DriftMinSpeed * .7f || backwards || Mathf.Abs(slide) > 100f || straightened || countered)
                driftDirection = 0f;
        }

        private void ResolveDirectionPedals(ref GroundInput input, float signedSpeed)
        {
            if (!input.DirectionPedals)
            {
                reverse = false;
                return;
            }

            // Throttle and brake carry the forward and reverse pedal travel until the gear is resolved.
            float forwardPedal = input.Throttle > PedalDeadzone ? input.Throttle : 0f;
            float reversePedal = input.Brake > PedalDeadzone ? input.Brake : 0f;
            if (Contacts >= 2 && !input.Handbrake)
            {
                // Reverse needs the car stopped. Going forward again only needs L2 released and the
                // backward roll almost braked off.
                if (reversePedal > 0f && forwardPedal == 0f && Mathf.Abs(signedSpeed) <= DirectionChangeSpeed)
                    reverse = true;
                else if (forwardPedal > 0f && reversePedal == 0f && signedSpeed >= -GearChangeSpeed)
                    reverse = false;
            }

            input.Throttle = reverse ? reversePedal : forwardPedal;
            input.Brake = reverse ? forwardPedal : reversePedal;
            if (input.Throttle > 0f && (reverse ? signedSpeed : -signedSpeed) > DirectionChangeSpeed)
                input.Brake = Mathf.Max(input.Brake, input.Throttle);
            if (input.Brake > 0f)
                input.Throttle = 0f;
            if (reverse)
                gear = 0;
        }

        private static float Pedal(float travel, float exponent) =>
            exponent == 1f ? travel : Mathf.Pow(Mathf.Clamp01(travel), Mathf.Max(.1f, exponent));

        private float AvailableSteeringLock(GroundTuning tuning) =>
            profile.SteeringLock(Speed) * tuning.Get(GroundChannel.Steering);

        private float ExtraSteeringLock(float direction, float yawRate, float normalLock, GroundTuning tuning)
        {
            if (!profile.UseSteeringLockTable)
                return 0f;

            float slide = Mathf.InverseLerp(6f, 11f, RearSlip);
            float countersteer = direction * yawRate < 0f ? Mathf.InverseLerp(.15f, .4f, Mathf.Abs(yawRate)) : 0f;
            return (profile.LowSpeedSteeringLock * tuning.Get(GroundChannel.Steering) - normalLock) *
                Mathf.Max(slide, countersteer);
        }

        internal float StickForSteeringAngle(float angle)
        {
            GroundTuning tuning = tuningOverride ?? DevPanel.Settings.CarHandling;
            if (profile.Arcade)
            {
                // Ask for the same turn that this wheel angle would give a car with perfect grip.
                float speed = Speed;
                float maximum = ArcadeMaxTurnRate(speed, profile.ArcadeSteeringLock * tuning.Get(GroundChannel.Steering));
                if (maximum <= .001f)
                    return Mathf.Clamp(angle / profile.ArcadeSteeringLock, -1f, 1f);
                float wanted = speed * Mathf.Tan(angle * Mathf.Deg2Rad) / (2f * profile.HalfWheelbase);
                return Mathf.Sign(angle) * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(wanted) / maximum), 1f / profile.SteeringInputExponent);
            }
            float lockAngle = AvailableSteeringLock(tuning);
            if (lockAngle <= 0f)
                return 0f;
            float yawRate = Vector3.Dot(Body.angularVelocity, Body.rotation * Vector3.up);
            float extraLock = ExtraSteeringLock(angle, yawRate, lockAngle, tuning);
            float absAngle = Mathf.Abs(angle);
            float extraStartsAt = lockAngle * ExtraLockResponseStart;
            float response = absAngle <= extraStartsAt ? absAngle / lockAngle :
                Mathf.Lerp(ExtraLockResponseStart, 1f, Mathf.InverseLerp(extraStartsAt, lockAngle + extraLock, absAngle));
            return Mathf.Sign(angle) * Mathf.Pow(response, 1f / profile.SteeringInputExponent);
        }

        private float CountersteerHelp(ref float target, GroundInput input, GroundStabilityAssist assist,
            float yawRate, float signedSpeed, float lockAngle, float dt)
        {
            if (!profile.UseSlideRecoveryTuning || assist == GroundStabilityAssist.Off ||
                input.Handbrake || Contacts < 3 || signedSpeed <= 5f)
            {
                slideRecovery = 0f;
                return 0f;
            }

            // Let the correction fade after a catch so the first correction does not start a second slide.
            slideRecovery = Mathf.Max(Mathf.InverseLerp(6f, 14f, RearSlip), slideRecovery - .24f * dt);
            float countersteer = input.Steer * yawRate < 0f ? Mathf.InverseLerp(.12f, .32f, Mathf.Abs(yawRate)) : 0f;
            float support = Mathf.Max(slideRecovery, .6f * countersteer) * Mathf.InverseLerp(5f, 12f, signedSpeed);
            if (support <= 0f)
                return 0f;

            Vector3 frontAxle = Body.position + Body.rotation * (Vector3.forward * profile.HalfWheelbase);
            Vector3 localTravel = Quaternion.Inverse(Body.rotation) * Body.GetPointVelocity(frontAxle);
            float align = Mathf.Atan2(localTravel.x, Mathf.Max(profile.MinSlipAngleSpeed, localTravel.z)) * Mathf.Rad2Deg;
            float correction = Mathf.Clamp(align - yawRate * Mathf.Rad2Deg * .12f, -lockAngle, lockAngle);
            bool high = assist == GroundStabilityAssist.High;
            // Give full stick authority during a large, deliberate catch.
            float driverAuthority = input.Steer * yawRate < 0f
                ? Mathf.InverseLerp(20f, 32f, Mathf.Abs(align)) * Mathf.InverseLerp(.85f, 1f, Mathf.Abs(input.Steer))
                : 0f;
            target = Mathf.Lerp(target, correction, support * (1f - driverAuthority) * (high ? .72f : .55f));
            float maxTorque = high ? 2750f : 1800f;
            return Mathf.Clamp(-yawRate * support * (high ? 3600f : 2500f), -maxTorque, maxTorque);
        }

        private void MoveSteering(float target, float step)
        {
            float returnRate = profile.SteeringReturnRateMultiplier;
            if (returnRate != 1f && steering != 0f && (target - steering) * steering < 0f)
            {
                if (target * steering >= 0f || step * returnRate <= Mathf.Abs(steering))
                {
                    steering = Mathf.MoveTowards(steering, target, step * returnRate);
                    return;
                }

                // When steering reverses, spend the rest of the step turning in at the normal rate.
                step -= Mathf.Abs(steering) / returnRate;
                steering = 0f;
            }
            steering = Mathf.MoveTowards(steering, target, step);
        }

        private void StabilizeYaw(float throttle, float speed, Vector3 up, float gain, bool highAssist)
        {
            float rearAngle = (wheels[2].SlipDegrees + wheels[3].SlipDegrees) * .5f;
            float yawRate = Vector3.Dot(Body.angularVelocity, up);
            // Excess rear slip in the direction of a spin calls for opposing yaw torque.
            if (rearAngle * yawRate >= 0f)
                return;

            float excess = Mathf.Max(0f, Mathf.Abs(rearAngle) - profile.LiftOffYawSlipDegrees);
            float throttleScale = highAssist ? 1f : 1f - Mathf.InverseLerp(0f, profile.LiftOffYawFadeThrottle, throttle);
            float support = Mathf.InverseLerp(8f, 20f, speed) * Mathf.InverseLerp(0f, .2f, Mathf.Abs(yawRate));
            float maxTorque = highAssist ? profile.HighStabilityYawMaxTorque : profile.LiftOffYawMaxTorque;
            float torque = Mathf.Min(excess * gain, maxTorque);
            Body.AddTorque(up * (Mathf.Sign(rearAngle) * torque * throttleScale * support));
        }

        private float Ackermann(float angle, float x)
        {
            if (Mathf.Abs(angle) < profile.MinAckermannAngle)
                return angle;
            float turnRadius = 2f * profile.HalfWheelbase / Mathf.Tan(angle * Mathf.Deg2Rad);
            return Mathf.Atan(2f * profile.HalfWheelbase / (turnRadius - x)) * Mathf.Rad2Deg;
        }

        private void FindContact(Wheel wheel, Vector3 up, Vector3 forward)
        {
            Vector3 mount = Body.position + Body.rotation * wheel.Mount;
            float length = 0f;
            float weightSum = 0f;
            Vector3 normal = Vector3.zero;
            Vector3 point = Vector3.zero;
            float surface = 0f, drag = 0f, roughness = 0f;
            SurfaceKind kind = SurfaceKind.Asphalt;
            float kindWeight = -1f;

            // Sample the center and both ends of the footprint so painted curbs do not act like steps.
            for (int sample = -1; sample <= 1; sample++)
            {
                Vector3 origin = mount + up * profile.ContactRayStartHeight + forward * (sample * profile.ContactSampleOffset);
                int count = Physics.RaycastNonAlloc(origin, -up, hits,
                    profile.SuspensionTravel + profile.WheelRadius + profile.ContactRayStartHeight, ~0,
                    QueryTriggerInteraction.Ignore);
                int best = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!course.IsSurface(hits[i].collider) || Vector3.Dot(hits[i].normal, up) < profile.MinContactNormalDot)
                        continue;
                    if (best < 0 || hits[i].distance < hits[best].distance)
                        best = i;
                }
                if (best < 0)
                    continue;

                RaycastHit hit = hits[best];
                float weight = sample == 0 ? profile.CenterContactWeight : 1f;
                weightSum += weight;
                length += Mathf.Max(0f, hit.distance - profile.WheelRadius - profile.ContactRayStartHeight) * weight;
                point += hit.point * weight;
                normal += hit.normal * weight;
                SurfaceSample found = course.SurfaceAt(hit.collider, hit.point);
                surface += found.Grip * weight;
                drag += found.Drag * weight;
                roughness += found.Roughness * weight;
                if (weight > kindWeight)
                {
                    kind = found.Kind;
                    kindWeight = weight;
                }
            }

            wheel.Length = weightSum > 0f ? length / weightSum : profile.SuspensionTravel;
            wheel.Load = 0f;
            if (weightSum <= 0f)
                return;

            wheel.Point = point / weightSum;
            wheel.Normal = normal.normalized;
            wheel.Surface = surface / weightSum;
            wheel.Drag = drag / weightSum;
            wheel.Roughness = roughness / weightSum;
            wheel.Kind = kind;
            float vertical = Vector3.Dot(Body.GetPointVelocity(mount), wheel.Normal);
            float spring = profile.SpringRate * (profile.SuspensionTravel - wheel.Length) +
                profile.BumpStopRate * Mathf.Max(0f, profile.BumpStopLength - wheel.Length);
            wheel.Load = Mathf.Clamp(spring - profile.DamperRate * vertical, 0f, profile.MaxSuspensionLoad);
            if (SampleHaptics && wheel.Load > 0f)
            {
                RoadVibration = Mathf.Max(RoadVibration, Mathf.Clamp01(.4f * wheel.Roughness + .3f * Mathf.Abs(vertical)));
            }
        }

        private float AntiRoll(Wheel left, Wheel right, float rate)
        {
            // Transfer load between the paired contact patches without adding net lift.
            if (left.Load <= 0f || right.Load <= 0f)
                return 0f;
            float transfer = (right.Length - left.Length) * rate;
            return Mathf.Clamp(transfer, -left.Load * profile.MaxAntiRollLoadFraction,
                right.Load * profile.MaxAntiRollLoadFraction);
        }

        private float GearRatio(int index) => index switch
        {
            0 => profile.FirstGearRatio,
            1 => profile.SecondGearRatio,
            2 => profile.ThirdGearRatio,
            3 => profile.FourthGearRatio,
            4 => profile.FifthGearRatio,
            5 => profile.SixthGearRatio,
            _ => throw new System.ArgumentOutOfRangeException(nameof(index))
        };

        private float DriveTorque(GroundInput input, float dt)
        {
            float axleRpm = Mathf.Abs(wheels[2].Omega + wheels[3].Omega) * .5f * 60f / (2f * Mathf.PI);
            float ratio = reverse ? profile.ReverseGearRatio : GearRatio(gear);
            float coupledRpm = axleRpm * ratio * profile.FinalDrive;
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            if (!reverse && shiftTimer <= 0f)
            {
                int previous = gear;
                if (coupledRpm > profile.UpshiftRpm && gear < GearCount - 1) gear++;
                else if (coupledRpm < profile.DownshiftRpm && gear > 0) gear--;
                if (gear != previous)
                {
                    ratio = GearRatio(gear);
                    coupledRpm = axleRpm * ratio * profile.FinalDrive;
                    shiftTimer = profile.ShiftTime;
                }
            }

            float throttle = input.Throttle;
            EngineRpm = Mathf.Clamp(Mathf.Max(profile.UncoupledBaseRpm + throttle * profile.UncoupledThrottleRpm,
                coupledRpm), profile.IdleRpm, profile.MaxEngineRpm);
            float torqueCurve = Mathf.Lerp(profile.LowRpmTorque, profile.PeakTorque,
                Mathf.InverseLerp(profile.TorqueRiseStartRpm, profile.TorqueRiseEndRpm, EngineRpm)) *
                Mathf.Lerp(1f, profile.HighRpmTorqueMultiplier,
                    Mathf.InverseLerp(profile.TorqueFalloffStartRpm, profile.TorqueFalloffEndRpm, EngineRpm));
            if (!reverse)
                torqueCurve *= Mathf.Lerp(profile.LowRpmForwardTorqueMultiplier, profile.HighRpmForwardTorqueMultiplier,
                    Mathf.InverseLerp(profile.ForwardTorqueRiseStartRpm, profile.ForwardTorqueRiseEndRpm, EngineRpm));
            float limiter = 1f - Mathf.InverseLerp(reverse ? profile.ReverseLimiterStartRpm : profile.ForwardLimiterStartRpm,
                reverse ? profile.ReverseLimiterEndRpm : profile.ForwardLimiterEndRpm, coupledRpm);
            float shift = Mathf.Lerp(profile.ShiftTorqueMultiplier, 1f, 1f - shiftTimer / profile.ShiftTime);
            return (reverse ? -1f : 1f) * throttle * torqueCurve * ratio * profile.FinalDrive *
                profile.DriveTorquePerWheelMultiplier * shift * limiter;
        }

        private void ApplyTire(int index, float load, float drive, float brake, Vector3 forward, Vector3 up,
            float dt, float gripScale, bool handbrake)
        {
            Wheel wheel = wheels[index];
            wheel.SlipDegrees = 0f;
            bool rear = index >= 2;
            float freeOmega = wheel.Omega + drive * dt / profile.WheelInertia;
            freeOmega = Mathf.MoveTowards(freeOmega, 0f, brake * dt / profile.WheelInertia);

            if (load > 0f)
            {
                Vector3 heading = Quaternion.AngleAxis(wheel.Steer, up) * forward;
                heading = Vector3.ProjectOnPlane(heading, wheel.Normal).normalized;
                Vector3 side = Vector3.Cross(wheel.Normal, heading);
                Vector3 velocity = Body.GetPointVelocity(wheel.Point);
                float longitudinal = Vector3.Dot(velocity, heading);
                float lateral = Vector3.Dot(velocity, side);
                float slip = Mathf.Atan2(lateral, Mathf.Max(profile.MinSlipAngleSpeed, Mathf.Abs(longitudinal)));
                wheel.SlipDegrees = slip * Mathf.Rad2Deg;
                if (Telemetry != null)
                    Telemetry.SetTire(index, wheel.SlipDegrees,
                        (wheel.Omega * profile.WheelRadius - longitudinal) /
                        Mathf.Max(profile.MinLongitudinalStiffnessSpeed, Mathf.Abs(longitudinal)), load);
                if (rear)
                    RearSlip = Mathf.Max(RearSlip, Mathf.Abs(wheel.SlipDegrees));

                // The longitudinal spring is solved against wheel inertia before applying the shared friction limit.
                float stiffness = profile.LongitudinalStiffness /
                    Mathf.Max(profile.MinLongitudinalStiffnessSpeed, Mathf.Abs(longitudinal));
                float inertiaCorrection = 1f + stiffness * profile.WheelRadius * profile.WheelRadius * dt / profile.WheelInertia;
                float lateralForce = -(float)System.Math.Tanh(slip * (rear ? profile.RearLateralSlipGain : profile.FrontLateralSlipGain))
                    * load * profile.LateralForceScale;
                float loadSensitivity = Mathf.Clamp(profile.GripAtReferenceLoad -
                    profile.GripLoadSensitivity * (load / profile.ReferenceTireLoad - 1f),
                    profile.MinLoadGripMultiplier, profile.MaxLoadGripMultiplier);
                float grip = load * wheel.Surface * loadSensitivity * gripScale;
                float slipDegrees = Mathf.Abs(wheel.SlipDegrees);
                bool tunedRear = rear && profile.UseSlideRecoveryTuning;
                bool releasing = tunedRear && !handbrake && handbrakeRelease > 0f && brake == 0f;
                if (tunedRear)
                {
                    if (handbrake)
                        lateralForce *= .94f;
                    float direction = Mathf.Sign(longitudinal);
                    if (releasing && wheel.Omega * profile.WheelRadius * direction < Mathf.Abs(longitudinal))
                        wheel.Omega = Mathf.Lerp(wheel.Omega, longitudinal / profile.WheelRadius, 1f - Mathf.Exp(-dt / .045f));
                    if (drive * direction > 0f && Mathf.Abs(longitudinal) > 3f)
                    {
                        // Keep more of the rear tires' force available for cornering as rear slip builds.
                        float lateralDemand = Mathf.Min(Mathf.Abs(lateralForce), grip * .94f);
                        float remainingGrip = Mathf.Sqrt(grip * grip - lateralDemand * lateralDemand);
                        float driveForce = Mathf.Lerp(grip, remainingGrip, Mathf.InverseLerp(6f, 18f, slipDegrees));
                        float allowedSpin = driveForce * inertiaCorrection / stiffness;
                        float currentSpin = wheel.Omega * profile.WheelRadius * direction - Mathf.Abs(longitudinal);
                        float torqueLimit = (allowedSpin - currentSpin) * profile.WheelInertia / (dt * profile.WheelRadius);
                        drive = direction * Mathf.Clamp(torqueLimit, .15f * Mathf.Abs(drive), Mathf.Abs(drive));
                    }
                    freeOmega = Mathf.MoveTowards(wheel.Omega + drive * dt / profile.WheelInertia, 0f,
                        brake * dt / profile.WheelInertia);
                }
                float longitudinalForce = (freeOmega * profile.WheelRadius - longitudinal) * stiffness / inertiaCorrection;
                if (tunedRear && handbrake)
                {
                    // A locked rear tire still generates a lateral force. Reserve more grip as it swings out.
                    float limit = grip * Mathf.Lerp(.68f, .48f, Mathf.InverseLerp(5f, 23f, slipDegrees));
                    longitudinalForce = Mathf.Clamp(longitudinalForce, -limit, limit);
                }
                else if (releasing && longitudinalForce * longitudinal < 0f)
                    longitudinalForce = Mathf.Sign(longitudinalForce) * Mathf.Min(Mathf.Abs(longitudinalForce), grip * .35f);
                float utilization = new Vector2(longitudinalForce, lateralForce).magnitude / grip;
                float scale = 1f / Mathf.Max(1f, utilization);
                longitudinalForce *= scale;
                lateralForce *= scale;
                if (Drifting)
                    lateralForce *= .3f;
                float falloff = tunedRear ? profile.RearLateralSlipFalloff : profile.LateralSlipFalloff;
                if (falloff > 0f)
                {
                    float pastPeak = Mathf.InverseLerp(profile.LateralSlipFalloffStartDegrees,
                        profile.LateralSlipFalloffEndDegrees, slipDegrees);
                    if (profile.UseSlideRecoveryTuning)
                        pastPeak = Mathf.SmoothStep(0f, 1f, pastPeak);
                    lateralForce *= 1f - falloff * pastPeak;
                }

                // Brake against contact spin as well, allowing the handbrake to hold a locked rear axle.
                wheel.Omega = freeOmega - longitudinalForce * profile.WheelRadius * dt / profile.WheelInertia;
                if (brake > Mathf.Abs(drive))
                    wheel.Omega = Mathf.MoveTowards(wheel.Omega, 0f,
                        brake * dt * profile.ContactBrakeTorqueMultiplier / profile.WheelInertia);
                if (SampleHaptics && Mathf.Abs(longitudinal) > 3f)
                    SampleTireFeedback(wheel, longitudinal, brake, utilization);
                float rolling = Mathf.Clamp(longitudinal * profile.RollingResistance,
                    -load * profile.MaxRollingResistanceLoadFraction, load * profile.MaxRollingResistanceLoadFraction);
                Body.AddForceAtPosition(wheel.Normal * load + heading * (longitudinalForce - rolling), wheel.Point);
                // Apply cornering load at the effective suspension roll center. Keep braking at the patch.
                Body.AddForceAtPosition(side * lateralForce, wheel.Point + wheel.Normal * profile.RollCenterHeight);
            }
            else
            {
                wheel.Omega = freeOmega * Mathf.Exp(-profile.AirborneWheelDamping * dt);
                Telemetry?.SetTire(index, 0f, 0f, 0f);
            }

            wheel.Omega = Mathf.Clamp(wheel.Omega, profile.MinWheelOmega, profile.MaxWheelOmega);
            wheel.Angle = Mathf.Repeat(wheel.Angle + wheel.Omega * dt * Mathf.Rad2Deg, 360f);
        }

        private void SampleTireFeedback(Wheel wheel, float longitudinal, float brake, float utilization)
        {
            float slip = (wheel.Omega * profile.WheelRadius - longitudinal) / longitudinal;
            float gripLimit = Mathf.InverseLerp(.9f, 1.15f, utilization);
            if (brake > 0f)
                BrakeLimit = Mathf.Max(BrakeLimit, Mathf.Max(gripLimit, Mathf.InverseLerp(.22f, .7f, -slip)));
        }

        private void SampleDrivingFeedback(GroundInput input, float signedSpeed, int previousContacts, float dt)
        {
            float longitudinalG = Telemetry?.LongitudinalG ?? 0f;
            float stoppingG = signedSpeed < 0f ? longitudinalG : -longitudinalG;
            BrakingVibration = (input.Brake > 0f || input.Handbrake) && Contacts >= 2 ?
                Mathf.InverseLerp(.10f, 1.05f, stoppingG) : 0f;

            jumpFeedback = Mathf.Max(0f, jumpFeedback - dt * 6f);
            float verticalSpeed = Body.linearVelocity.y;
            if (Contacts < 2)
            {
                if (previousContacts >= 2)
                    jumpFeedback = Mathf.Max(jumpFeedback, .45f * Mathf.InverseLerp(.55f, 2.5f, verticalSpeed));
                airTime += dt;
            }
            else
            {
                if (airTime > .06f)
                    jumpFeedback = Mathf.Max(jumpFeedback, Mathf.InverseLerp(.7f, 4.5f, -verticalSpeed));
                airTime = 0f;
            }
            RoadVibration = Mathf.Max(RoadVibration * Mathf.InverseLerp(.6f, 12f, Speed), jumpFeedback);
        }

        internal int WheelCount => wheels.Length;

        // Where a wheel touches the ground, for tyre tracks and dust. False while it is in the air.
        internal bool WheelContact(int index, out Vector3 point, out Vector3 normal, out float slip, out SurfaceKind kind,
            out float load)
        {
            Wheel wheel = wheels[index];
            point = wheel.Point;
            normal = wheel.Normal;
            kind = wheel.Kind;
            load = wheel.Load;
            slip = Mathf.Abs(wheel.SlipDegrees);
            return wheel.Load > 0f;
        }

        // How far the suspension at a wheel is compressed: 0 fully extended, 1 at the bump stop end of travel.
        internal float Compression(int index) => 1f - Mathf.Clamp01(wheels[index].Shown / profile.SuspensionTravel);

        // The drawn suspension length for a wheel with the body at this pose. The physics averages the footprint at
        // the start of the step, which lets a tyre's leading edge or outer shoulder dip into a crest, a dip's far
        // face or a bank, and lags a landing by a step; the drawn wheel looks again under the tyre's arc and across
        // its width at the pose being drawn, and is lifted (into the arch on a hard landing) rather than sink.
        private float DrawnLength(Wheel wheel, Vector3 position, Quaternion rotation)
        {
            Vector3 up = rotation * Vector3.up, forward = rotation * Vector3.forward, side = rotation * Vector3.right;
            Vector3 mount = position + rotation * wheel.Mount;
            float radius = profile.WheelRadius, clear = float.PositiveInfinity;
            Probe(mount, up, Vector3.zero, radius, ref clear);
            foreach (float f in new[] { .35f, .7f, .93f })
            {
                float drop = Mathf.Sqrt(radius * radius - f * f * radius * radius);
                Probe(mount, up, forward * (f * radius), drop, ref clear);
                Probe(mount, up, -forward * (f * radius), drop, ref clear);
            }
            Probe(mount, up, side * (radius * .42f), radius, ref clear);
            Probe(mount, up, -side * (radius * .42f), radius, ref clear);
            return Mathf.Clamp(Mathf.Min(wheel.Length, clear), -.16f, profile.SuspensionTravel);
        }

        // Lowers clear to keep the tyre above the ground found at mount + offset, drop: how far below the wheel's
        // centre the tyre's surface sits there.
        private void Probe(Vector3 mount, Vector3 up, Vector3 offset, float drop, ref float clear)
        {
            Vector3 origin = mount + offset + up * profile.ContactRayStartHeight;
            int count = Physics.RaycastNonAlloc(origin, -up, hits,
                profile.SuspensionTravel + profile.WheelRadius + profile.ContactRayStartHeight, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (course.IsSurface(hits[i].collider))
                    clear = Mathf.Min(clear, hits[i].distance - profile.ContactRayStartHeight - drop);
        }

        // How far the drawn tyre sinks into the ground at its worst point (metres): checked over its lower arc and
        // across its width, independently of how the drawn position was found. For the clipping checks.
        internal bool WheelGrounded(int index) => wheels[index].Load > 0f;
        // The collider the deepest WheelSink sample found, for the test reports.
        internal string SinkCollider { get; private set; } = "";

        internal float WheelSink(int index)
        {
            Wheel wheel = wheels[index];
            if (wheel.Load <= 0f && wheel.Length >= profile.SuspensionTravel)
                return 0f;
            Vector3 up = Body.rotation * Vector3.up, forward = Body.rotation * Vector3.forward, side = Body.rotation * Vector3.right;
            Vector3 centre = Body.position + Body.rotation * (wheel.Mount - Vector3.up * DrawnLength(wheel, Body.position, Body.rotation));
            float radius = profile.WheelRadius, worst = 0f;
            for (int a = -3; a <= 3; a++)
            {
                float angle = a * 22f * Mathf.Deg2Rad;
                for (int w = -1; w <= 1; w++)
                {
                    Vector3 origin = centre + forward * (radius * Mathf.Sin(angle)) + side * (w * radius * .38f) + up * (radius + .3f);
                    int count = Physics.RaycastNonAlloc(origin, -up, hits, 2f * radius + .6f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; i++)
                        if (course.IsSurface(hits[i].collider))
                        {
                            float deep = radius * Mathf.Cos(angle) - (hits[i].distance - radius - .3f);
                            if (deep > worst)
                            {
                                worst = deep;
                                SinkCollider = hits[i].collider.name;
                            }
                        }
                }
            }
            return worst;
        }

        public void DrawWheels(Transform[] models)
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                // Drawn at the interpolated pose the model is rendered at.
                wheel.Shown = DrawnLength(wheel, Body.transform.position, Body.transform.rotation);
                models[i].localPosition = wheel.Mount - Vector3.up * wheel.Shown;
                models[i].localRotation = Quaternion.Euler(0f, wheel.ShownSteer, 0f) * Quaternion.Euler(wheel.Angle, 0f, 0f);
            }
        }
    }
}
