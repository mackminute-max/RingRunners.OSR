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
        public float LateralSlipFalloff;
        public float LateralSlipFalloffStartDegrees = 9f;
        public float LateralSlipFalloffEndDegrees = 25f;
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
        public float RearDownforce;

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

        public static GroundHandlingProfile Current() => Club();
        public static GroundHandlingProfile Planted() => CreatePreset(1);
        public static GroundHandlingProfile Lively() => CreatePreset(2);
        internal GroundHandlingProfile Copy() => (GroundHandlingProfile)MemberwiseClone();

        internal static readonly (string Name, string[] Fields)[] TuningGroups =
        {
            ("Chassis", new[]
            {
                nameof(Mass), nameof(CenterOfMassX), nameof(CenterOfMassY), nameof(CenterOfMassZ),
                nameof(InertiaTensorX), nameof(InertiaTensorY), nameof(InertiaTensorZ), nameof(AngularDamping),
                nameof(MaxAngularVelocity), nameof(WheelRadius), nameof(HalfTrack), nameof(HalfWheelbase),
                nameof(WheelMountHeight), nameof(WheelInertia),
            }),
            ("Suspension", new[]
            {
                nameof(SuspensionTravel), nameof(ResetSuspensionLength), nameof(SpringRate),
                nameof(DamperRate), nameof(MaxSuspensionLoad), nameof(ContactRayStartHeight),
                nameof(ContactSampleOffset), nameof(MinContactNormalDot), nameof(CenterContactWeight),
                nameof(FrontAntiRollRate), nameof(RearAntiRollRate), nameof(MaxAntiRollLoadFraction),
                nameof(RollCenterHeight), nameof(RollDamper), nameof(FullRollSupportLoad),
            }),
            ("Steering", new[]
            {
                nameof(LowSpeedSteeringLock), nameof(HighSpeedSteeringLock),
                nameof(SteeringLockFadeStartSpeed), nameof(SteeringLockFadeEndSpeed),
                nameof(SteeringInputExponent), nameof(LowSpeedSteeringRate), nameof(HighSpeedSteeringRate),
                nameof(SteeringRateFadeStartSpeed), nameof(SteeringRateFadeEndSpeed),
                nameof(MinAckermannAngle),
            }),
            ("Tires", new[]
            {
                nameof(MinSlipAngleSpeed), nameof(LongitudinalStiffness),
                nameof(MinLongitudinalStiffnessSpeed), nameof(FrontLateralSlipGain),
                nameof(RearLateralSlipGain), nameof(LateralForceScale), nameof(ReferenceTireLoad),
                nameof(GripAtReferenceLoad), nameof(GripLoadSensitivity), nameof(MinLoadGripMultiplier),
                nameof(MaxLoadGripMultiplier), nameof(LateralSlipFalloff), nameof(LateralSlipFalloffStartDegrees),
                nameof(LateralSlipFalloffEndDegrees), nameof(RollingResistance),
                nameof(MaxRollingResistanceLoadFraction), nameof(AirborneWheelDamping), nameof(MinWheelOmega),
                nameof(MaxWheelOmega),
            }),
            ("Brakes", new[]
            {
                nameof(FrontBrakeTorque), nameof(RearBrakeTorque), nameof(HandbrakeTorque),
                nameof(ContactBrakeTorqueMultiplier),
            }),
            ("Aero", new[]
            {
                nameof(LinearDrag), nameof(QuadraticDrag), nameof(Downforce), nameof(RearDownforce),
            }),
            ("Drivetrain", new[]
            {
                nameof(FirstGearRatio), nameof(SecondGearRatio), nameof(ThirdGearRatio),
                nameof(FourthGearRatio), nameof(FifthGearRatio), nameof(SixthGearRatio),
                nameof(ReverseGearRatio), nameof(FinalDrive), nameof(ShiftTime), nameof(ShiftTorqueMultiplier),
                nameof(UpshiftRpm), nameof(DownshiftRpm), nameof(ReverseEngageSpeed),
                nameof(ForwardReengageSpeed), nameof(DriveTorquePerWheelMultiplier), nameof(IdleRpm),
                nameof(UncoupledBaseRpm), nameof(UncoupledThrottleRpm), nameof(MaxEngineRpm),
                nameof(LowRpmTorque), nameof(PeakTorque), nameof(TorqueRiseStartRpm), nameof(TorqueRiseEndRpm),
                nameof(TorqueFalloffStartRpm), nameof(TorqueFalloffEndRpm), nameof(HighRpmTorqueMultiplier),
                nameof(LowRpmForwardTorqueMultiplier), nameof(HighRpmForwardTorqueMultiplier),
                nameof(ForwardTorqueRiseStartRpm), nameof(ForwardTorqueRiseEndRpm),
                nameof(ForwardLimiterStartRpm), nameof(ForwardLimiterEndRpm), nameof(ReverseLimiterStartRpm),
                nameof(ReverseLimiterEndRpm),
            }),
        };

        private static readonly (string Name, float Grip, float SlipGain, float AntiRoll, float CenterOfMass,
            float RollCenter, float RearAero, float Falloff)[] Presets =
        {
            ("Current", 1f, 1f, 1f, 1f, 1f, 0f, 0f),
            ("Planted", 1.09f, .95f, 1.10f, 1f, 1f, .10f, 0f),
            ("Lively", .95f, 1.08f, .89f, 1.10f, .93f, 0f, .12f)
        };

        internal static int PresetIndex(int index) => index >= 0 && index < Presets.Length ? index : 0;
        internal static int NextPreset(int index) => (PresetIndex(index) + 1) % Presets.Length;
        internal static string PresetName(int index) => Presets[PresetIndex(index)].Name;

        internal static GroundHandlingProfile CreatePreset(int index, GroundHandlingProfile stock = null)
        {
            index = PresetIndex(index);
            var profile = stock ?? Club();
            if (index == 0)
                return profile;

            var preset = Presets[index];
            profile.GripAtReferenceLoad *= preset.Grip;
            profile.GripLoadSensitivity *= preset.Grip;
            profile.MinLoadGripMultiplier *= preset.Grip;
            profile.MaxLoadGripMultiplier *= preset.Grip;
            profile.FrontLateralSlipGain *= preset.SlipGain;
            profile.RearLateralSlipGain *= preset.SlipGain;
            profile.FrontAntiRollRate *= preset.AntiRoll;
            profile.RearAntiRollRate *= preset.AntiRoll;
            profile.CenterOfMassY *= preset.CenterOfMass;
            profile.RollCenterHeight *= preset.RollCenter;
            profile.RearDownforce = profile.Downforce * preset.RearAero;
            profile.LateralSlipFalloff = preset.Falloff;
            return profile;
        }
    }
}
