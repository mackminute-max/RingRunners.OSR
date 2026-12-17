using System;

namespace BurnWindow
{
    [Serializable]
    public sealed class GroundHandlingProfile
    {
        // Chassis and wheel geometry
        public float Mass = 1280f;
        public float CenterOfMassX = 0f;
        public float CenterOfMassY = .36f;
        public float CenterOfMassZ = .03f;
        public float InertiaTensorX = 2150f;
        public float InertiaTensorY = 2360f;
        public float InertiaTensorZ = 770f;
        public float AngularDamping = .15f;
        public float MaxAngularVelocity = 14f;
        public float WheelRadius = .36f;
        public float HalfTrack = .86f;
        public float HalfWheelbase = 1.35f;
        public float WheelMountHeight = .43f;
        public float WheelInertia = 1.55f;

        // Suspension and contact sampling
        public float SuspensionTravel = .38f;
        public float ResetSuspensionLength = .29f;
        public float SpringRate = 39500f;
        public float DamperRate = 4400f;
        public float MaxSuspensionLoad = 21500f;
        public float ContactRayStartHeight = .24f;
        public float ContactSampleOffset = .17f;
        public float MinContactNormalDot = .45f;
        public float CenterContactWeight = 2f;
        public float FrontAntiRollRate = 11500f;
        public float RearAntiRollRate = 7800f;
        public float MaxAntiRollLoadFraction = .7f;
        public float RollCenterHeight = .16f;
        public float RollDamper = 1100f;
        public float FullRollSupportLoad = 2600f;

        // Steering lock and response (angles in degrees, speeds in m/s)
        public float LowSpeedSteeringLock = 34f;
        public float HighSpeedSteeringLock = 9f;
        public float SteeringLockFadeStartSpeed = 8f;
        public float SteeringLockFadeEndSpeed = 55f;
        public float SteeringInputExponent = 1.25f;
        public float LowSpeedSteeringRate = 138f;
        public float HighSpeedSteeringRate = 68f;
        public float SteeringRateFadeStartSpeed = 8f;
        public float SteeringRateFadeEndSpeed = 49f;
        public float MinAckermannAngle = .1f;

        // Tire force, slip and rolling resistance
        public float MinSlipAngleSpeed = 2.6f;
        public float LongitudinalStiffness = 16200f;
        public float MinLongitudinalStiffnessSpeed = 2.2f;
        public float FrontLateralSlipGain = 6.6f;
        public float RearLateralSlipGain = 6.3f;
        public float LateralForceScale = 1.65f;
        public float ReferenceTireLoad = 3200f;
        public float GripAtReferenceLoad = 1.04f;
        public float GripLoadSensitivity = .10f;
        public float MinLoadGripMultiplier = .76f;
        public float MaxLoadGripMultiplier = 1.14f;
        public float RollingResistance = 11f;
        public float MaxRollingResistanceLoadFraction = .022f;
        public float AirborneWheelDamping = .6f;
        public float MinWheelOmega = -240f;
        public float MaxWheelOmega = 280f;

        // Brakes and chassis drag
        public float FrontBrakeTorque = 1660f;
        public float RearBrakeTorque = 920f;
        public float HandbrakeTorque = 3000f;
        public float ContactBrakeTorqueMultiplier = .55f;
        public float LinearDrag = 20f;
        public float QuadraticDrag = .355f;
        public float Downforce = .85f;

        // Transmission
        public float FirstGearRatio = 3.13f;
        public float SecondGearRatio = 2.15f;
        public float ThirdGearRatio = 1.57f;
        public float FourthGearRatio = 1.19f;
        public float FifthGearRatio = .94f;
        public float SixthGearRatio = .77f;
        public float ReverseGearRatio = 3.02f;
        public float FinalDrive = 3.72f;
        public float ShiftTime = .125f;
        public float ShiftTorqueMultiplier = .30f;
        public float UpshiftRpm = 6550f;
        public float DownshiftRpm = 3150f;
        public float ReverseEngageSpeed = 1.2f;
        public float ForwardReengageSpeed = .8f;
        public float DriveTorquePerWheelMultiplier = .44f;

        // Engine and torque curve
        public float IdleRpm = 1000f;
        public float UncoupledBaseRpm = 1100f;
        public float UncoupledThrottleRpm = 1150f;
        public float MaxEngineRpm = 7300f;
        public float LowRpmTorque = 300f;
        public float PeakTorque = 385f;
        public float TorqueRiseStartRpm = 900f;
        public float TorqueRiseEndRpm = 3800f;
        public float TorqueFalloffStartRpm = 5300f;
        public float TorqueFalloffEndRpm = 7100f;
        public float HighRpmTorqueMultiplier = .62f;
        public float LowRpmForwardTorqueMultiplier = 1.09f;
        public float HighRpmForwardTorqueMultiplier = 1.28f;
        public float ForwardTorqueRiseStartRpm = 1900f;
        public float ForwardTorqueRiseEndRpm = 5100f;
        public float ForwardLimiterStartRpm = 6900f;
        public float ForwardLimiterEndRpm = 7350f;
        public float ReverseLimiterStartRpm = 3400f;
        public float ReverseLimiterEndRpm = 3950f;

        public static GroundHandlingProfile Club() => new();
    }
}
