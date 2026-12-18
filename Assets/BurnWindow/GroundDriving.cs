using UnityEngine;

namespace BurnWindow
{
    internal struct GroundInput
    {
        internal float Steer, Throttle, Brake;
        internal float RiderWeight;
        internal bool Handbrake, Reverse;
    }

    internal interface IGroundSurface
    {
        bool IsSurface(Collider collider);
        float Grip(Collider collider);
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
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly IGroundSurface course;
        private readonly GroundTuning tuningOverride;
        private GroundHandlingProfile profile;
        private readonly Transform[] wheelModels;
        private readonly float modelWheelRadius;
        private readonly Wheel[] wheels = { new(), new(), new(), new() };
        private float shiftTimer;
        private float steering;
        private int gear;
        private bool reverse;

        private sealed class Wheel
        {
            internal Vector3 Mount, Point, Normal;
            internal float Length, Load, Surface, Omega, Angle, Steer, SlipDegrees;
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
        internal bool UsesGripBasedSteeringLock => profile.UseGripBasedSteeringLock;
        internal GroundStabilityAssist StabilityAssist { get; set; } = GroundStabilityAssist.Low;
        internal bool SampleHaptics { get; set; }
        internal float BrakeLimit { get; private set; }
        internal float PowerSlip { get; private set; }
        internal float TireSlip { get; private set; }
        internal float RoadVibration { get; private set; }

        internal GroundDriving(GameObject car, IGroundSurface course, GroundHandlingProfile handlingProfile,
            Transform[] wheelModels, GroundTuning tuningOverride = null)
        {
            this.course = course;
            this.tuningOverride = tuningOverride;
            this.wheelModels = wheelModels;
            modelWheelRadius = handlingProfile.WheelRadius;
            Body = car.AddComponent<Rigidbody>();
            SetProfile(handlingProfile);
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        internal void SetProfile(GroundHandlingProfile handlingProfile)
        {
            float spinScale = profile == null ? 1f : profile.WheelRadius / handlingProfile.WheelRadius;
            profile = handlingProfile;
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
            steering = shiftTimer = RearSlip = 0f;
            reverse = false;
            EngineRpm = profile.IdleRpm;
            Contacts = 0;
            BrakeLimit = PowerSlip = TireSlip = RoadVibration = 0f;
            Telemetry?.Reset(Body.linearVelocity);
            foreach (Wheel wheel in wheels)
            {
                wheel.Angle = wheel.Steer = wheel.Load = 0f;
                wheel.Omega = speed / profile.WheelRadius;
                wheel.Length = profile.ResetSuspensionLength;
            }
        }

        public void Step(GroundInput input, float dt)
        {
            Telemetry?.Sample(Body, dt);
            Vector3 up = Body.rotation * Vector3.up;
            Vector3 forward = Body.rotation * Vector3.forward;
            float signedSpeed = Vector3.Dot(Body.linearVelocity, forward);
            reverse = input.Reverse && (reverse || signedSpeed < profile.ReverseEngageSpeed);
            if (reverse)
                gear = 0;

            GroundTuning tuning = tuningOverride ?? DevPanel.Settings.CarHandling;
            input.Throttle = Pedal(input.Throttle, profile.ThrottleInputExponent);
            input.Brake = Pedal(input.Brake, profile.BrakeInputExponent);
            float lockAngle = AvailableSteeringLock(tuning);
            float response = Mathf.Sign(input.Steer) * Mathf.Pow(Mathf.Abs(input.Steer), profile.SteeringInputExponent);
            float steerRate = Mathf.Lerp(profile.LowSpeedSteeringRate, profile.HighSpeedSteeringRate,
                Mathf.InverseLerp(profile.SteeringRateFadeStartSpeed, profile.SteeringRateFadeEndSpeed, Speed)) *
                tuning.Get(GroundChannel.Response);
            MoveSteering(lockAngle * response, dt * steerRate);
            Contacts = 0;
            RearSlip = 0f;
            BrakeLimit = PowerSlip = TireSlip = RoadVibration = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                wheel.Steer = i < 2 ? Ackermann(steering, wheel.Mount.x) : 0f;
                FindContact(wheel, up, Quaternion.AngleAxis(wheel.Steer, up) * forward);
                if (wheel.Load > 0f)
                    Contacts++;
            }
            GroundSession.ApplyContactWeight(Body, Contacts, wheels.Length);

            float frontTransfer = AntiRoll(wheels[0], wheels[1], profile.FrontAntiRollRate);
            float rearTransfer = AntiRoll(wheels[2], wheels[3], profile.RearAntiRollRate);
            float wheelTorque = DriveTorque(input, dt) * tuning.Get(GroundChannel.Power);
            float gripScale = tuning.Get(GroundChannel.Grip);
            float brakeScale = tuning.Get(GroundChannel.Brakes);
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                bool rear = i >= 2;
                float brake = input.Brake;
                if (signedSpeed < -profile.ForwardReengageSpeed && !reverse && input.Throttle > 0f)
                    brake = Mathf.Max(brake, input.Throttle);
                if (!reverse && input.Reverse)
                    brake = 1f;

                float brakeTorque = brake * (rear ? profile.RearBrakeTorque : profile.FrontBrakeTorque) * brakeScale;
                if (rear && input.Handbrake)
                    brakeTorque += profile.HandbrakeTorque * tuning.Get(GroundChannel.RearBrake);
                float drive = rear && (reverse || signedSpeed >= -profile.ForwardReengageSpeed) ? wheelTorque : 0f;
                float transfer = (rear ? rearTransfer : frontTransfer) * (i % 2 == 0 ? 1f : -1f);
                ApplyTire(i, wheel.Load + transfer, drive, brakeTorque, forward, up, dt, gripScale);
            }

            float leftLoad = wheels[0].Load + wheels[2].Load;
            float rightLoad = wheels[1].Load + wheels[3].Load;
            float rollSupport = Mathf.Clamp01(Mathf.Min(leftLoad, rightLoad) / profile.FullRollSupportLoad);
            float rollRate = Vector3.Dot(Body.angularVelocity, forward);
            Body.AddTorque(-forward * (rollRate * profile.RollDamper * rollSupport));
            GroundStabilityAssist assist = GroundSession.Active?.Player == this ? DevPanel.Settings.GroundAssist : StabilityAssist;
            bool highAssist = assist == GroundStabilityAssist.High;
            float yawGain = highAssist ? profile.HighStabilityYawGain : profile.LiftOffYawGain;
            if (assist != GroundStabilityAssist.Off && yawGain > 0f && Contacts >= 3 && signedSpeed > 0f && !input.Handbrake)
                StabilizeYaw(input.Throttle, signedSpeed, up, yawGain, highAssist);
            Body.AddForce(-Body.linearVelocity * (profile.LinearDrag + profile.QuadraticDrag * Speed));
            if (Contacts > 1)
            {
                Body.AddForce(-up * (profile.Downforce * Speed * Speed));
                if (profile.RearDownforce > 0f)
                    Body.AddForceAtPosition(-up * (profile.RearDownforce * Speed * Speed),
                        Body.worldCenterOfMass - forward * profile.HalfWheelbase);
            }
        }

        private static float Pedal(float travel, float exponent) =>
            exponent == 1f ? travel : Mathf.Pow(Mathf.Clamp01(travel), Mathf.Max(.1f, exponent));

        private float AvailableSteeringLock(GroundTuning tuning) =>
            profile.SteeringLock(Speed) * tuning.Get(GroundChannel.Steering);

        internal float StickForSteeringAngle(float angle)
        {
            float lockAngle = AvailableSteeringLock(tuningOverride ?? DevPanel.Settings.CarHandling);
            if (lockAngle <= 0f)
                return 0f;
            return Mathf.Sign(angle) * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(angle) / lockAngle),
                1f / profile.SteeringInputExponent);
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
            float surface = 0f;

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
                surface += course.Grip(hit.collider) * weight;
            }

            wheel.Length = weightSum > 0f ? length / weightSum : profile.SuspensionTravel;
            wheel.Load = 0f;
            if (weightSum <= 0f)
                return;

            wheel.Point = point / weightSum;
            wheel.Normal = normal.normalized;
            wheel.Surface = surface / weightSum;
            float vertical = Vector3.Dot(Body.GetPointVelocity(mount), wheel.Normal);
            float spring = profile.SpringRate * (profile.SuspensionTravel - wheel.Length);
            wheel.Load = Mathf.Clamp(spring - profile.DamperRate * vertical, 0f, profile.MaxSuspensionLoad);
            if (SampleHaptics && wheel.Load > 0f)
            {
                float roughness = 1f - Mathf.InverseLerp(.6f, 1.37f, wheel.Surface);
                RoadVibration = Mathf.Max(RoadVibration, Mathf.Clamp01(.4f * roughness + .3f * Mathf.Abs(vertical)));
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

            float throttle = reverse ? 1f - input.Brake : input.Throttle;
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
            float dt, float gripScale)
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
                float longitudinalForce = (freeOmega * profile.WheelRadius - longitudinal) * stiffness /
                    (1f + stiffness * profile.WheelRadius * profile.WheelRadius * dt / profile.WheelInertia);
                float lateralForce = -(float)System.Math.Tanh(slip * (rear ? profile.RearLateralSlipGain : profile.FrontLateralSlipGain))
                    * load * profile.LateralForceScale;
                float loadSensitivity = Mathf.Clamp(profile.GripAtReferenceLoad -
                    profile.GripLoadSensitivity * (load / profile.ReferenceTireLoad - 1f),
                    profile.MinLoadGripMultiplier, profile.MaxLoadGripMultiplier);
                float grip = load * wheel.Surface * loadSensitivity * gripScale;
                float utilization = new Vector2(longitudinalForce, lateralForce).magnitude / grip;
                float scale = 1f / Mathf.Max(1f, utilization);
                longitudinalForce *= scale;
                lateralForce *= scale;
                if (profile.LateralSlipFalloff > 0f)
                    lateralForce *= 1f - profile.LateralSlipFalloff *
                        Mathf.InverseLerp(profile.LateralSlipFalloffStartDegrees, profile.LateralSlipFalloffEndDegrees,
                            Mathf.Abs(slip) * Mathf.Rad2Deg);

                // Brake against contact spin as well, allowing the handbrake to hold a locked rear axle.
                wheel.Omega = freeOmega - longitudinalForce * profile.WheelRadius * dt / profile.WheelInertia;
                if (brake > Mathf.Abs(drive))
                    wheel.Omega = Mathf.MoveTowards(wheel.Omega, 0f,
                        brake * dt * profile.ContactBrakeTorqueMultiplier / profile.WheelInertia);
                if (SampleHaptics && Mathf.Abs(longitudinal) > 3f)
                    SampleTireFeedback(wheel, longitudinal, drive, brake, utilization);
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

        private void SampleTireFeedback(Wheel wheel, float longitudinal, float drive, float brake, float utilization)
        {
            float slip = (wheel.Omega * profile.WheelRadius - longitudinal) / longitudinal;
            float gripLimit = Mathf.InverseLerp(.9f, 1.15f, utilization);
            float sliding = Mathf.InverseLerp(.08f, .32f, Mathf.Abs(slip));
            float lateralSlide = Mathf.InverseLerp(3f, 12f, Mathf.Abs(wheel.SlipDegrees));
            TireSlip = Mathf.Max(TireSlip, Mathf.Max(sliding, lateralSlide * gripLimit));
            if (brake > 0f)
                BrakeLimit = Mathf.Max(BrakeLimit, Mathf.Max(gripLimit, Mathf.InverseLerp(.22f, .7f, -slip)));
            if (drive * longitudinal > 0f)
                PowerSlip = Mathf.Max(PowerSlip, Mathf.InverseLerp(.06f, .25f, slip));
        }

        public void DrawWheels(Transform[] models)
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                models[i].localPosition = wheel.Mount - Vector3.up * wheel.Length;
                models[i].localRotation = Quaternion.Euler(0f, wheel.Steer, 0f) * Quaternion.Euler(wheel.Angle, 0f, 0f);
            }
        }
    }
}
