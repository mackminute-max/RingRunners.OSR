using System;
using UnityEngine;

namespace BurnWindow
{
    [Serializable]
    public sealed class GroundHandlingProfile
    {
        // The car this profile belongs to: its model under Resources and its class. Not tuning, so they are
        // left out of saved presets; Copy keeps them.
        [NonSerialized] public string Model = SportsModel;
        [NonSerialized] public string ClassName = "Sports";
        public const string SportsModel = "Ground/Vanden_V720R";
        public const string RacingModel = "Ground/Vanden_V990X";
        public const string OffroadModel = "Ground/Vanden_V740R";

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
        // A firm rubber stop in the last part of the bump travel, so big landings do not bottom out hard.
        // Off (0) on the tarmac cars.
        public float BumpStopLength;
        public float BumpStopRate;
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
        public bool UseGripBasedSteeringLock;
        public float SteeringLockLateralAcceleration = 9.81f;
        public float SteeringLockSlipAllowance = 10f;
        public bool UseSteeringLockTable;
        public float SteeringLockAt50Kph = 24f;
        public float SteeringLockAt100Kph = 17f;
        public float SteeringLockAt150Kph = 14f;
        public float SteeringInputExponent = 1.25f;
        public float LiftOffYawGain;
        public float LiftOffYawSlipDegrees = 3f;
        public float LiftOffYawMaxTorque = 750f;
        public float LiftOffYawFadeThrottle = .35f;
        public float HighStabilityYawGain = 420f;
        public float HighStabilityYawMaxTorque = 1500f;
        public float LowSpeedSteeringRate = 138f;
        public float HighSpeedSteeringRate = 68f;
        public float SteeringRateFadeStartSpeed = 8f;
        public float SteeringRateFadeEndSpeed = 49f;
        public float SteeringReturnRateMultiplier = 1f;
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
        public bool UseSlideRecoveryTuning;
        public float RearLateralSlipFalloff = .04f;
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
        // A value of 1 gives linear pedal travel; higher values soften the initial torque.
        public float BrakeInputExponent = 1f;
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
        public float ForwardReengageSpeed = .8f;
        public float DriveTorquePerWheelMultiplier = .44f;
        public float ThrottleInputExponent = 1f;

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

        // Arcade handling: the stick asks for a turn rate and the car is helped to follow it.
        public bool Arcade;
        public float ArcadeSteeringLock = 36f;
        public float ArcadeStickExponent = 1.15f;
        public float ArcadeLateralAcceleration = 25f;
        public float ArcadeMaxYawRate = 2.4f;
        public float ArcadeYawResponse = 10f;
        public float ArcadeThrust = 7f;
        public float ArcadeThrustTopSpeed = 94f;
        public float ArcadeBrakeBoost = 6f;
        public float DriftMaxSlipDegrees = 40f;
        public float DriftMinSpeed = 10f;
        // How much of the grip lost on loose ground (dirt, gravel, ice, slush) the tyres win back in arcade
        // handling: 0 for road tyres, more for offroad tyres. Asphalt is unaffected.
        public float LooseSurfaceGrip = 0f;
        // Arcade help to level the car in the air, so jumps can be landed on all four wheels. 0 is off.
        public float AirLevelling = 0f;

        public static GroundHandlingProfile Club() => new();

        // Racing class: the Vanden V-990X factory prototype. Lighter, lower, more downforce and power, a
        // higher top speed and quicker steering, throttle and brakes than the Sports class V-720R.
        public static GroundHandlingProfile Racing() => new()
        {
            Model = RacingModel,
            ClassName = "Racing",
            Mass = 780f,
            CenterOfMassY = .27f,
            CenterOfMassZ = 0f,
            InertiaTensorX = 1240f,
            InertiaTensorY = 1420f,
            InertiaTensorZ = 400f,
            SpringRate = 36000f,
            DamperRate = 3500f,
            FrontAntiRollRate = 14500f,
            RearAntiRollRate = 7600f,
            LowSpeedSteeringLock = 36f,
            HighSpeedSteeringLock = 10f,
            LowSpeedSteeringRate = 175f,
            HighSpeedSteeringRate = 90f,
            GripAtReferenceLoad = 1.10f,
            ReferenceTireLoad = 2600f,
            FrontBrakeTorque = 1500f,
            RearBrakeTorque = 860f,
            QuadraticDrag = .27f,
            Downforce = 1.15f,
            FirstGearRatio = 2.70f,
            SecondGearRatio = 1.92f,
            ThirdGearRatio = 1.44f,
            FourthGearRatio = 1.12f,
            FifthGearRatio = .80f,
            SixthGearRatio = .62f,
            FinalDrive = 3.55f,
            ShiftTime = .08f,
            PeakTorque = 410f,
            LowRpmTorque = 320f,
            ArcadeSteeringLock = 38f,
            ArcadeLateralAcceleration = 30f,
            ArcadeMaxYawRate = 2.9f,
            ArcadeYawResponse = 13.5f,
            ArcadeThrust = 9f,
            ArcadeThrustTopSpeed = 125f,
            ArcadeBrakeBoost = 8.5f,
        };

        // Offroad class: the Vanden V-740R terrain prototype. Heavier and taller, on long-travel soft
        // suspension with a firm bump stop; less grip and a lower top speed on tarmac, strong low-speed pull,
        // slower steering and wider, easier slides.
        public static GroundHandlingProfile Offroad() => new()
        {
            Model = OffroadModel,
            ClassName = "Offroad",
            Mass = 1450f,
            CenterOfMassY = .5f,
            CenterOfMassZ = 0f,
            InertiaTensorX = 2650f,
            InertiaTensorY = 2950f,
            InertiaTensorZ = 980f,
            SuspensionTravel = .62f,
            ResetSuspensionLength = .42f,
            SpringRate = 18000f,
            DamperRate = 3300f,
            // Tuned on Dunehammer: enough load to take the gully landing without bottoming hard.
            MaxSuspensionLoad = 38000f,
            BumpStopLength = .1f,
            BumpStopRate = 260000f,
            ContactRayStartHeight = .3f,
            FrontAntiRollRate = 14500f,
            RearAntiRollRate = 10500f,
            RollDamper = 1900f,
            LowSpeedSteeringLock = 30f,
            HighSpeedSteeringLock = 8f,
            LowSpeedSteeringRate = 120f,
            HighSpeedSteeringRate = 58f,
            GripAtReferenceLoad = .98f,
            ReferenceTireLoad = 3600f,
            FrontBrakeTorque = 1750f,
            RearBrakeTorque = 1000f,
            QuadraticDrag = .43f,
            Downforce = .45f,
            FirstGearRatio = 3.30f,
            SecondGearRatio = 2.30f,
            ThirdGearRatio = 1.70f,
            FourthGearRatio = 1.30f,
            FifthGearRatio = 1.06f,
            SixthGearRatio = .90f,
            PeakTorque = 430f,
            LowRpmTorque = 345f,
            ArcadeSteeringLock = 32f,
            ArcadeLateralAcceleration = 21.5f,
            ArcadeMaxYawRate = 2.25f,
            ArcadeYawResponse = 8.5f,
            ArcadeThrust = 7.5f,
            ArcadeThrustTopSpeed = 80f,
            ArcadeBrakeBoost = 5.2f,
            DriftMaxSlipDegrees = 48f,
            DriftMinSpeed = 8f,
            // Tuned on Dunehammer: the offroad tyres keep most of their bite on dirt and gravel; ice still slides.
            LooseSurfaceGrip = .58f,
            AirLevelling = 1f,
        };

        private const float ClubLowSpeedSteeringRate = 138f;
        private const float ClubHighSpeedSteeringRate = 68f;
        private const float ClubShiftTime = .125f;
        private const float ClubArcadeLateralAcceleration = 25f;
        private const float ClubArcadeBrakeBoost = 6f;
        private const float ClubArcadeThrustTopSpeed = 94f;

        // How much harder than the Club this car corners, brakes and how much faster it runs in arcade
        // handling. The AI guide plans its speeds with these.
        internal float CorneringScale => ArcadeLateralAcceleration / ClubArcadeLateralAcceleration;
        internal float BrakingScale => ArcadeBrakeBoost / ClubArcadeBrakeBoost;
        internal float PaceScale => ArcadeThrustTopSpeed / ClubArcadeThrustTopSpeed;

        internal const int CurrentPreset = 0;
        internal const int DefaultPreset = 1;
        internal static int PresetCount => Presets.Length;

        public static GroundHandlingProfile Current() => Club();
        public static GroundHandlingProfile Planted() => CreatePreset(DefaultPreset);
        public static GroundHandlingProfile Lively() => CreatePreset(2);
        internal GroundHandlingProfile Copy() => (GroundHandlingProfile)MemberwiseClone();

        internal float SteeringLock(float speed)
        {
            if (Arcade)
                return ArcadeSteeringLock;

            if (UseSteeringLockTable)
            {
                float kph = speed * 3.6f;
                float maxLock;
                if (kph <= 50f)
                {
                    float start = Mathf.Min(SteeringLockFadeStartSpeed * 3.6f, 49f);
                    maxLock = Mathf.Lerp(LowSpeedSteeringLock, SteeringLockAt50Kph, Mathf.InverseLerp(start, 50f, kph));
                }
                else if (kph <= 100f)
                    maxLock = Mathf.Lerp(SteeringLockAt50Kph, SteeringLockAt100Kph, Mathf.InverseLerp(50f, 100f, kph));
                else
                    maxLock = Mathf.Lerp(SteeringLockAt100Kph, SteeringLockAt150Kph, Mathf.InverseLerp(100f, 150f, kph));
                return Mathf.Min(LowSpeedSteeringLock, maxLock);
            }

            if (!UseGripBasedSteeringLock)
                return Mathf.Lerp(LowSpeedSteeringLock, HighSpeedSteeringLock,
                    Mathf.InverseLerp(SteeringLockFadeStartSpeed, SteeringLockFadeEndSpeed, speed));

            float geometricAngle = Mathf.Atan2(2f * HalfWheelbase * SteeringLockLateralAcceleration, speed * speed) * Mathf.Rad2Deg;
            return Mathf.Min(LowSpeedSteeringLock, geometricAngle + SteeringLockSlipAllowance);
        }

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
                nameof(DamperRate), nameof(MaxSuspensionLoad), nameof(BumpStopLength), nameof(BumpStopRate), nameof(ContactRayStartHeight),
                nameof(ContactSampleOffset), nameof(MinContactNormalDot), nameof(CenterContactWeight),
                nameof(FrontAntiRollRate), nameof(RearAntiRollRate), nameof(MaxAntiRollLoadFraction),
                nameof(RollCenterHeight), nameof(RollDamper), nameof(FullRollSupportLoad),
            }),
            ("Steering", new[]
            {
                nameof(LowSpeedSteeringLock), nameof(HighSpeedSteeringLock),
                nameof(SteeringLockFadeStartSpeed), nameof(SteeringLockFadeEndSpeed),
                nameof(SteeringLockLateralAcceleration), nameof(SteeringLockSlipAllowance),
                nameof(SteeringLockAt50Kph), nameof(SteeringLockAt100Kph), nameof(SteeringLockAt150Kph),
                nameof(SteeringInputExponent), nameof(LowSpeedSteeringRate), nameof(HighSpeedSteeringRate),
                nameof(SteeringRateFadeStartSpeed), nameof(SteeringRateFadeEndSpeed), nameof(SteeringReturnRateMultiplier),
                nameof(MinAckermannAngle), nameof(LiftOffYawGain), nameof(LiftOffYawSlipDegrees),
                nameof(LiftOffYawMaxTorque), nameof(LiftOffYawFadeThrottle), nameof(HighStabilityYawGain),
                nameof(HighStabilityYawMaxTorque),
            }),
            ("Tires", new[]
            {
                nameof(MinSlipAngleSpeed), nameof(LongitudinalStiffness),
                nameof(MinLongitudinalStiffnessSpeed), nameof(FrontLateralSlipGain),
                nameof(RearLateralSlipGain), nameof(LateralForceScale), nameof(ReferenceTireLoad),
                nameof(GripAtReferenceLoad), nameof(GripLoadSensitivity), nameof(MinLoadGripMultiplier),
                nameof(MaxLoadGripMultiplier), nameof(LateralSlipFalloff), nameof(RearLateralSlipFalloff),
                nameof(LateralSlipFalloffStartDegrees),
                nameof(LateralSlipFalloffEndDegrees), nameof(RollingResistance),
                nameof(MaxRollingResistanceLoadFraction), nameof(AirborneWheelDamping), nameof(MinWheelOmega),
                nameof(MaxWheelOmega),
            }),
            ("Arcade", new[]
            {
                nameof(ArcadeSteeringLock), nameof(ArcadeStickExponent), nameof(ArcadeLateralAcceleration),
                nameof(ArcadeMaxYawRate), nameof(ArcadeYawResponse), nameof(ArcadeThrust), nameof(ArcadeThrustTopSpeed),
                nameof(ArcadeBrakeBoost), nameof(DriftMaxSlipDegrees), nameof(DriftMinSpeed),
            }),
            ("Brakes", new[]
            {
                nameof(FrontBrakeTorque), nameof(RearBrakeTorque), nameof(HandbrakeTorque),
                nameof(ContactBrakeTorqueMultiplier), nameof(BrakeInputExponent),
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
                nameof(UpshiftRpm), nameof(DownshiftRpm),
                nameof(ForwardReengageSpeed), nameof(DriveTorquePerWheelMultiplier), nameof(ThrottleInputExponent), nameof(IdleRpm),
                nameof(UncoupledBaseRpm), nameof(UncoupledThrottleRpm), nameof(MaxEngineRpm),
                nameof(LowRpmTorque), nameof(PeakTorque), nameof(TorqueRiseStartRpm), nameof(TorqueRiseEndRpm),
                nameof(TorqueFalloffStartRpm), nameof(TorqueFalloffEndRpm), nameof(HighRpmTorqueMultiplier),
                nameof(LowRpmForwardTorqueMultiplier), nameof(HighRpmForwardTorqueMultiplier),
                nameof(ForwardTorqueRiseStartRpm), nameof(ForwardTorqueRiseEndRpm),
                nameof(ForwardLimiterStartRpm), nameof(ForwardLimiterEndRpm), nameof(ReverseLimiterStartRpm),
                nameof(ReverseLimiterEndRpm),
            }),
        };

        private static readonly (string Name, float Grip, float FrontSlipGain, float RearSlipGain,
            float FrontAntiRoll, float RearAntiRoll, float CenterOfMass, float RollCenter,
            float RearAero, float Falloff, float ThrottleCurve, float BrakeCurve, float YawGain,
            float SteeringReturnRate, float Power)[] Presets =
        {
            ("Current", 1f, 1f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f, 0f, 1f, 1f),
            ("Planted", 1.09f, .95f, 1.15f, 1.18f, 1.02f, .72f, 1f, .10f, .12f, 1f, 1.25f, 210f, 1.15f, 1.32f),
            ("Lively", .95f, 1.08f, 1.08f, .89f, .89f, 1.10f, .93f, 0f, .12f, 1f, 1.25f, 0f, 1.15f, 1.32f)
        };

        internal static int PresetIndex(int index) => index >= 0 && index < PresetCount ? index : DefaultPreset;
        internal static int NextPreset(int index) => (PresetIndex(index) + 1) % Presets.Length;
        internal static string PresetName(int index) => Presets[PresetIndex(index)].Name;

        internal static GroundHandlingProfile CreatePreset(int index, GroundHandlingProfile stock = null)
        {
            index = PresetIndex(index);
            var profile = stock ?? Club();
            if (index == CurrentPreset)
                return profile;

            var preset = Presets[index];
            profile.GripAtReferenceLoad *= preset.Grip;
            profile.GripLoadSensitivity *= preset.Grip;
            profile.MinLoadGripMultiplier *= preset.Grip;
            profile.MaxLoadGripMultiplier *= preset.Grip;
            profile.FrontLateralSlipGain *= preset.FrontSlipGain;
            profile.RearLateralSlipGain *= preset.RearSlipGain;
            profile.FrontAntiRollRate *= preset.FrontAntiRoll;
            profile.RearAntiRollRate *= preset.RearAntiRoll;
            profile.CenterOfMassY *= preset.CenterOfMass;
            profile.RollCenterHeight *= preset.RollCenter;
            profile.RearDownforce = profile.Downforce * preset.RearAero;
            profile.LateralSlipFalloff = preset.Falloff;
            profile.LateralSlipFalloffEndDegrees = 42f;
            profile.ThrottleInputExponent = preset.ThrottleCurve;
            profile.BrakeInputExponent = preset.BrakeCurve;
            profile.LiftOffYawGain = preset.YawGain;
            profile.UseSteeringLockTable = true;
            profile.UseSlideRecoveryTuning = true;
            profile.SteeringInputExponent = 1.58f;
            profile.SteeringReturnRateMultiplier = preset.SteeringReturnRate;
            profile.DriveTorquePerWheelMultiplier *= preset.Power;
            profile.Arcade = true;
            profile.SteeringInputExponent = profile.ArcadeStickExponent;
            // Quick arcade steering, scaled by how much quicker the car's own rack is than the Club's.
            profile.LowSpeedSteeringRate = 260f * profile.LowSpeedSteeringRate / ClubLowSpeedSteeringRate;
            profile.HighSpeedSteeringRate = 180f * profile.HighSpeedSteeringRate / ClubHighSpeedSteeringRate;
            profile.SteeringReturnRateMultiplier = 1.3f;
            // Short, shallow shifts so acceleration pulls without pauses.
            profile.ShiftTime = .07f * profile.ShiftTime / ClubShiftTime;
            profile.ShiftTorqueMultiplier = .85f;
            return profile;
        }
    }
}
