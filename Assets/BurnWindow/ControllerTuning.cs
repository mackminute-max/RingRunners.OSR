using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurnWindow
{
    internal enum StickAxis
    {
        LeftX,
        LeftY,
        RightX,
        RightY
    }

    [Serializable]
    internal sealed class StickTuning
    {
        internal const float Minimum = .25f;
        internal const float Maximum = 2f;
        internal const float DefaultDeadzone = .125f;
        internal const float MaximumDeadzone = .50f;

        public bool invertPitch;
        [SerializeField] private float leftX = 1f;
        [SerializeField] private float leftY = 1f;
        [SerializeField] private float rightX = 1f;
        [SerializeField] private float rightY = 1f;
        [SerializeField] private float leftDeadzone = DefaultDeadzone;
        [SerializeField] private float rightDeadzone = DefaultDeadzone;

        internal float Deadzone(bool rightStick)
        {
            float value = rightStick ? rightDeadzone : leftDeadzone;
            return float.IsNaN(value) || float.IsInfinity(value) ? DefaultDeadzone :
                Mathf.Clamp(value, 0f, MaximumDeadzone);
        }

        internal void SetDeadzone(bool rightStick, float value)
        {
            value = Mathf.Clamp(value, 0f, MaximumDeadzone);
            if (rightStick)
                rightDeadzone = value;
            else
                leftDeadzone = value;
        }

        internal void UseDefaultDeadzones()
        {
            leftDeadzone = rightDeadzone = DefaultDeadzone;
        }

        internal Vector2 ApplyDeadzone(Vector2 raw, bool rightStick)
        {
            float magnitude = raw.magnitude;
            float minimum = Deadzone(rightStick);
            if (magnitude <= minimum)
                return Vector2.zero;

            float maximum = Mathf.Max(minimum + .001f, InputSystem.settings.defaultDeadzoneMax);
            float travel = Mathf.InverseLerp(minimum, maximum, magnitude);
            return raw * (travel / magnitude);
        }

        internal float Sensitivity(StickAxis axis)
        {
            float value = axis switch
            {
                StickAxis.LeftX => leftX,
                StickAxis.LeftY => leftY,
                StickAxis.RightX => rightX,
                _ => rightY
            };
            return float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? 1f :
                Mathf.Clamp(value, Minimum, Maximum);
        }

        internal void SetSensitivity(StickAxis axis, float value)
        {
            value = Mathf.Clamp(value, Minimum, Maximum);
            switch (axis)
            {
                case StickAxis.LeftX: leftX = value; break;
                case StickAxis.LeftY: leftY = value; break;
                case StickAxis.RightX: rightX = value; break;
                case StickAxis.RightY: rightY = value; break;
            }
        }

        internal float Apply(StickAxis axis, float input) =>
            Mathf.Clamp(input * Sensitivity(axis), -1f, 1f);

        internal float ApplyPitch(StickAxis axis, float input) =>
            Apply(axis, invertPitch ? -input : input);
    }

    internal enum BlackshoreAudioChannel
    {
        Rotor,
        Wind,
        Boost,
        GateChime
    }

    [Serializable]
    internal sealed class BlackshoreAudioLevels
    {
        [SerializeField] private float rotor = 1f;
        [SerializeField] private float wind = 1f;
        [SerializeField] private float boost = 1f;
        [SerializeField] private float gateChime = 1f;

        internal float Level(BlackshoreAudioChannel channel)
        {
            float value = channel switch
            {
                BlackshoreAudioChannel.Rotor => rotor,
                BlackshoreAudioChannel.Wind => wind,
                BlackshoreAudioChannel.Boost => boost,
                _ => gateChime
            };
            return float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp01(value);
        }

        internal void SetLevel(BlackshoreAudioChannel channel, float value)
        {
            value = Mathf.Clamp01(value);
            switch (channel)
            {
                case BlackshoreAudioChannel.Rotor: rotor = value; break;
                case BlackshoreAudioChannel.Wind: wind = value; break;
                case BlackshoreAudioChannel.Boost: boost = value; break;
                case BlackshoreAudioChannel.GateChime: gateChime = value; break;
            }
        }

        internal void Reset() => rotor = wind = boost = gateChime = 1f;
    }

    [Serializable]
    internal sealed class OrbitalAudioLevels
    {
        [SerializeField] private float engine = 1f;
        [SerializeField] private float gateChime = 1f;

        internal float Engine { get => Read(engine); set => engine = Mathf.Clamp01(value); }
        internal float GateChime { get => Read(gateChime); set => gateChime = Mathf.Clamp01(value); }

        internal void Reset() => engine = gateChime = 1f;

        private static float Read(float value) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp01(value);
    }

    [Serializable]
    internal sealed class OrbitalHandling
    {
        internal const float Minimum = .50f;
        internal const float Maximum = 1.50f;

        [SerializeField] private float brakeStrength = 1f;
        [SerializeField] private float sideThrusterPower = 1f;

        internal float BrakeStrength { get => Clamp(brakeStrength); set => brakeStrength = Clamp(value); }
        internal float SideThrusterPower { get => Clamp(sideThrusterPower); set => sideThrusterPower = Clamp(value); }

        internal void Reset() => brakeStrength = sideThrusterPower = 1f;

        private static float Clamp(float value) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp(value, Minimum, Maximum);
    }

    internal enum FeedbackAxis { LeftTrigger, RightTrigger, Rumble }

    [Serializable]
    internal sealed class FlightFeedbackTuning
    {
        internal const float DefaultRumble = .75f;
        [SerializeField] private float leftTrigger = .375f;
        [SerializeField] private float rightTrigger = .25f;
        [SerializeField] private float rumble = DefaultRumble;

        internal float LeftTrigger => Level(FeedbackAxis.LeftTrigger);
        internal float RightTrigger => Level(FeedbackAxis.RightTrigger);
        internal float Rumble => Level(FeedbackAxis.Rumble);

        internal float Level(FeedbackAxis axis)
        {
            float value = axis switch
            {
                FeedbackAxis.LeftTrigger => leftTrigger,
                FeedbackAxis.RightTrigger => rightTrigger,
                _ => rumble
            };
            return float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp01(value);
        }

        internal void SetLevel(FeedbackAxis axis, float value)
        {
            value = Mathf.Clamp01(value);
            switch (axis)
            {
                case FeedbackAxis.LeftTrigger: leftTrigger = value; break;
                case FeedbackAxis.RightTrigger: rightTrigger = value; break;
                case FeedbackAxis.Rumble: rumble = value; break;
            }
        }
    }

    internal enum FuelChannel
    {
        TitanBoostCapacity, TitanHeatBuildup, OrbitalCapacity, OrbitalThrustUse, OrbitalCorrectionUse
    }

    [Serializable]
    internal sealed class FuelTuning
    {
        internal const float Minimum = .5f;
        internal const float Maximum = 2f;

        [SerializeField] private float titanBoostCapacity = 1f;
        [SerializeField] private float titanHeatBuildup = 1f;
        [SerializeField] private float orbitalCapacity = 1f;
        [SerializeField] private float orbitalThrustUse = 1f;
        [SerializeField] private float orbitalCorrectionUse = 1f;

        internal float Get(FuelChannel channel) => Clamp(channel switch
        {
            FuelChannel.TitanBoostCapacity => titanBoostCapacity,
            FuelChannel.TitanHeatBuildup => titanHeatBuildup,
            FuelChannel.OrbitalCapacity => orbitalCapacity,
            FuelChannel.OrbitalThrustUse => orbitalThrustUse,
            FuelChannel.OrbitalCorrectionUse => orbitalCorrectionUse,
            _ => 1f
        });

        internal void Set(FuelChannel channel, float value)
        {
            value = Clamp(value);
            switch (channel)
            {
                case FuelChannel.TitanBoostCapacity: titanBoostCapacity = value; break;
                case FuelChannel.TitanHeatBuildup: titanHeatBuildup = value; break;
                case FuelChannel.OrbitalCapacity: orbitalCapacity = value; break;
                case FuelChannel.OrbitalThrustUse: orbitalThrustUse = value; break;
                case FuelChannel.OrbitalCorrectionUse: orbitalCorrectionUse = value; break;
            }
        }

        private static float Clamp(float value) => float.IsNaN(value) || float.IsInfinity(value) ?
            1f : Mathf.Clamp(value, Minimum, Maximum);
    }

    [Serializable]
    internal sealed class TitanHandling
    {
        internal const float Minimum = .4f;
        internal const float Maximum = 2.5f;

        [SerializeField] private float bankSmoothing = 1f;
        [SerializeField] private float pitchSmoothing = 1f;

        internal float BankSmoothing { get => Clamp(bankSmoothing); set => bankSmoothing = Clamp(value); }
        internal float PitchSmoothing { get => Clamp(pitchSmoothing); set => pitchSmoothing = Clamp(value); }

        private static float Clamp(float value) => float.IsNaN(value) || float.IsInfinity(value) ?
            1f : Mathf.Clamp(value, Minimum, Maximum);
    }

    internal enum HoverChannel
    {
        TurnRate, Response, Grip, AirbrakeTurn, AirbrakeGrip, Deadzone
    }

    [Serializable]
    internal sealed class HoverHandling
    {
        [SerializeField] private float hoverTurnRate = 1f;
        [SerializeField] private float hoverSteeringResponse = 1f;
        [SerializeField] private float hoverCorneringGrip = 1f;
        [SerializeField] private float hoverAirbrakeTurn = 1f;
        [SerializeField] private float hoverAirbrakeGrip = 1f;
        [SerializeField] private float hoverSteeringDeadzone = .085f;

        internal static float Min(HoverChannel channel) => channel == HoverChannel.Deadzone ? 0f : .5f;
        internal static float Max(HoverChannel channel) => channel == HoverChannel.Deadzone ? .30f : 1.8f;

        internal float Get(HoverChannel channel) => Clamp(channel, channel switch
        {
            HoverChannel.TurnRate => hoverTurnRate,
            HoverChannel.Response => hoverSteeringResponse,
            HoverChannel.Grip => hoverCorneringGrip,
            HoverChannel.AirbrakeTurn => hoverAirbrakeTurn,
            HoverChannel.AirbrakeGrip => hoverAirbrakeGrip,
            _ => hoverSteeringDeadzone
        });

        internal void Set(HoverChannel channel, float value)
        {
            value = Clamp(channel, value);
            switch (channel)
            {
                case HoverChannel.TurnRate: hoverTurnRate = value; break;
                case HoverChannel.Response: hoverSteeringResponse = value; break;
                case HoverChannel.Grip: hoverCorneringGrip = value; break;
                case HoverChannel.AirbrakeTurn: hoverAirbrakeTurn = value; break;
                case HoverChannel.AirbrakeGrip: hoverAirbrakeGrip = value; break;
                case HoverChannel.Deadzone: hoverSteeringDeadzone = value; break;
            }
        }

        private static float Clamp(HoverChannel channel, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return channel == HoverChannel.Deadzone ? .085f : 1f;
            return Mathf.Clamp(value, Min(channel), Max(channel));
        }
    }

    internal enum GroundChannel
    {
        Steering, Response, Grip, Brakes, Power, SteeringDeadzone, RearBrake, WeightDeadzone,
        LowSpeedTurning, HighSpeedTurning
    }

    [Serializable]
    internal sealed class GroundTuning
    {
        [SerializeField] private float steering = 1f;
        [SerializeField] private float response = 1f;
        [SerializeField] private float grip = 1f;
        [SerializeField] private float brakes = 1f;
        [SerializeField] private float power = 1f;
        [SerializeField] private float steeringDeadzone = .09f;
        [SerializeField] private float rearBrake = 1f;
        [SerializeField] private float weightDeadzone = .09f;
        [SerializeField] private float lowSpeedTurning = 1f;
        [SerializeField] private float highSpeedTurning = 1f;

        internal const float LowSpeedEndKph = 80f;
        internal const float HighSpeedStartKph = 125f;

        internal static bool IsDeadzone(GroundChannel channel) =>
            channel is GroundChannel.SteeringDeadzone or GroundChannel.WeightDeadzone;

        internal static float Min(GroundChannel channel) => channel switch
        {
            GroundChannel.SteeringDeadzone or GroundChannel.WeightDeadzone => 0f,
            GroundChannel.LowSpeedTurning or GroundChannel.HighSpeedTurning => .40f,
            _ => .65f
        };
        internal static float Max(GroundChannel channel) => channel switch
        {
            GroundChannel.SteeringDeadzone or GroundChannel.WeightDeadzone => .30f,
            GroundChannel.Steering or GroundChannel.Response => 1.45f,
            GroundChannel.LowSpeedTurning or GroundChannel.HighSpeedTurning => 2f,
            GroundChannel.Grip => 1.20f,
            _ => 1.35f
        };

        internal float Get(GroundChannel channel) => Validate(channel, channel switch
        {
            GroundChannel.Steering => steering,
            GroundChannel.Response => response,
            GroundChannel.Grip => grip,
            GroundChannel.Brakes => brakes,
            GroundChannel.Power => power,
            GroundChannel.RearBrake => rearBrake,
            GroundChannel.WeightDeadzone => weightDeadzone,
            GroundChannel.LowSpeedTurning => lowSpeedTurning,
            GroundChannel.HighSpeedTurning => highSpeedTurning,
            _ => steeringDeadzone
        });

        internal void Set(GroundChannel channel, float value)
        {
            value = Validate(channel, value);
            switch (channel)
            {
                case GroundChannel.Steering: steering = value; break;
                case GroundChannel.Response: response = value; break;
                case GroundChannel.Grip: grip = value; break;
                case GroundChannel.Brakes: brakes = value; break;
                case GroundChannel.Power: power = value; break;
                case GroundChannel.SteeringDeadzone: steeringDeadzone = value; break;
                case GroundChannel.RearBrake: rearBrake = value; break;
                case GroundChannel.WeightDeadzone: weightDeadzone = value; break;
                case GroundChannel.LowSpeedTurning: lowSpeedTurning = value; break;
                case GroundChannel.HighSpeedTurning: highSpeedTurning = value; break;
            }
        }

        internal float MotorcycleTurnStrength(float speed)
        {
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LowSpeedEndKph, HighSpeedStartKph, speed * 3.6f));
            return Mathf.Lerp(Get(GroundChannel.LowSpeedTurning), Get(GroundChannel.HighSpeedTurning), blend);
        }

        internal void MigrateMotorcycleTurning()
        {
            float previous = Get(GroundChannel.Steering);
            Set(GroundChannel.LowSpeedTurning, previous);
            Set(GroundChannel.HighSpeedTurning, previous);
        }

        private static float Validate(GroundChannel channel, float value) =>
            float.IsNaN(value) || float.IsInfinity(value) ? (IsDeadzone(channel) ? .09f : 1f) :
                Mathf.Clamp(Mathf.Round(value * 100f) * .01f, Min(channel), Max(channel));
    }

    internal enum GroundStabilityAssist
    {
        Low = 0, // Default for settings saved before this option existed.
        High = 1,
        Off = 2
    }

    [Serializable]
    internal sealed class ControllerTuning
    {
        private const int CurrentVersion = 13;
        internal const float DefaultVolume = 0f;

        [SerializeField] private int version;
        [SerializeField] private bool windowed;
        [SerializeField] private bool reducedEffects;
        [SerializeField] private bool adaptiveTriggers = true;
        [SerializeField] private bool flightRumble = true;
        [SerializeField] private float masterVolume = DefaultVolume;
        [SerializeField] private BlackshoreAudioLevels blackshoreAudio = new();

        [SerializeField] private OrbitalAudioLevels orbitalAudio = new();
        [SerializeField] private OrbitalHandling orbitalHandling = new();
        [SerializeField] private FlightFeedbackTuning titanFeedback = new();
        [SerializeField] private FlightFeedbackTuning orbitalFeedback = new();

        [SerializeField] private FuelTuning fuel = new();

        [SerializeField] private TitanHandling titanHandling = new();
        internal TitanHandling TitanHandling => titanHandling;
        internal void ResetTitanHandling() => titanHandling = new TitanHandling();

        [SerializeField] private HoverHandling hoverHandling = new();
        internal HoverHandling HoverHandling => hoverHandling;
        internal void ResetHoverHandling() => hoverHandling = new HoverHandling();

        [SerializeField] private GroundTuning groundCar = new();
        [SerializeField] private GroundTuning groundMotorcycle = new();
        [SerializeField] private int groundPreset = GroundHandlingProfile.DefaultPreset;
        [SerializeField] private int groundGravity;
        [SerializeField] private GroundStabilityAssist groundAssist;
        internal int GroundPreset
        {
            get => GroundHandlingProfile.PresetIndex(groundPreset);
            set => groundPreset = GroundHandlingProfile.PresetIndex(value);
        }
        internal int GroundGravity
        {
            get => GroundSession.GravityIndex(groundGravity);
            set => groundGravity = GroundSession.GravityIndex(value);
        }
        internal GroundStabilityAssist GroundAssist
        {
            get => groundAssist is GroundStabilityAssist.Off or GroundStabilityAssist.High
                ? groundAssist : GroundStabilityAssist.Low;
            set => groundAssist = value;
        }
        internal GroundTuning CarHandling => groundCar;
        internal GroundTuning MotorcycleHandling => groundMotorcycle;

        internal void ResetGroundHandling(bool motorcycle)
        {
            if (motorcycle)
                groundMotorcycle = new GroundTuning();
            else
                groundCar = new GroundTuning();
        }

        internal FuelTuning Fuel => fuel;
        internal void ResetFuel() => fuel = new FuelTuning();

        internal BlackshoreAudioLevels BlackshoreAudio => blackshoreAudio;
        internal OrbitalAudioLevels OrbitalAudio => orbitalAudio;
        internal OrbitalHandling OrbitalHandling => orbitalHandling;
        internal FlightFeedbackTuning TitanFeedback => titanFeedback;
        internal FlightFeedbackTuning OrbitalFeedback => orbitalFeedback;

        // Optional picture filters, all off unless chosen.
        [SerializeField] private bool outline;
        [SerializeField] private float vehicleLine = 2.5f;
        [SerializeField] private float trackLine = 1.5f;
        [SerializeField] private bool painted;
        [SerializeField] private float paintedStrength = .6f;
        [SerializeField] private bool crt;
        [SerializeField] private float crtStrength = .5f;
        internal const float MinimumLine = .5f;
        internal const float MaximumLine = 6f;
        internal bool Outline { get => outline; set => outline = value; }
        internal float VehicleLine { get => Line(vehicleLine); set => vehicleLine = Line(value); }
        internal float TrackLine { get => Line(trackLine); set => trackLine = Line(value); }
        internal bool Painted { get => painted; set => painted = value; }
        internal float PaintedStrength { get => Mathf.Clamp01(paintedStrength); set => paintedStrength = Mathf.Clamp01(value); }
        internal bool Crt { get => crt; set => crt = value; }
        internal float CrtStrength { get => Mathf.Clamp01(crtStrength); set => crtStrength = Mathf.Clamp01(value); }
        private static float Line(float value) =>
            float.IsNaN(value) ? 2f : Mathf.Clamp(value, MinimumLine, MaximumLine);

        internal bool Windowed { get => windowed; set => windowed = value; }
        internal bool ReducedEffects { get => reducedEffects; set => reducedEffects = value; }
        internal bool AdaptiveTriggers { get => adaptiveTriggers; set => adaptiveTriggers = value; }
        internal bool FlightRumble { get => flightRumble; set => flightRumble = value; }

        internal float MasterVolume
        {
            get => float.IsNaN(masterVolume) || float.IsInfinity(masterVolume) ? DefaultVolume : Mathf.Clamp01(masterVolume);
            set => masterVolume = Mathf.Clamp01(value);
        }

        public StickTuning blackshore = new();
        public StickTuning redMeridian = new();

        private static string SavePath => Path.Combine(TrialVerification.Folder ?? Application.persistentDataPath,
            "controller-tuning.json");

        internal static ControllerTuning Load()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    var tuning = new ControllerTuning();
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(SavePath), tuning);
                    tuning.blackshore ??= new StickTuning();
                    tuning.redMeridian ??= new StickTuning();
                    if (tuning.version < 1)
                    {
                        tuning.blackshore.UseDefaultDeadzones();
                        tuning.redMeridian.UseDefaultDeadzones();
                    }
                    if (tuning.version < 7)
                        tuning.masterVolume = DefaultVolume;
                    if (tuning.version < 3 || tuning.blackshoreAudio == null)
                        tuning.blackshoreAudio = new BlackshoreAudioLevels();
                    if (tuning.version < 4 || tuning.orbitalAudio == null)
                        tuning.orbitalAudio = new OrbitalAudioLevels();
                    if (tuning.version < 5 || tuning.orbitalHandling == null)
                        tuning.orbitalHandling = new OrbitalHandling();
                    tuning.titanFeedback ??= new FlightFeedbackTuning();
                    tuning.orbitalFeedback ??= new FlightFeedbackTuning();
                    tuning.fuel ??= new FuelTuning();
                    tuning.titanHandling ??= new TitanHandling();
                    tuning.hoverHandling ??= new HoverHandling();
                    tuning.groundCar ??= new GroundTuning();
                    tuning.groundMotorcycle ??= new GroundTuning();
                    if (tuning.version < 13)
                        tuning.groundMotorcycle.MigrateMotorcycleTurning();
                    return tuning;
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning($"Controller tuning could not be read: {error.Message}");
            }

            return new ControllerTuning();
        }

        [Serializable]
        private sealed class TuningExport
        {
            public string game;
            public string gameVersion;
            public string exportedUtc;
            public ControllerTuning tuning;
        }

        internal bool Export(out string path, out string json)
        {
            DateTime now = DateTime.UtcNow;
            string directory = Path.Combine(Path.GetDirectoryName(SavePath), "Tuning Exports");
            path = Path.Combine(directory, $"RingRunners-tunings-{now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
            version = CurrentVersion;
            json = JsonUtility.ToJson(new TuningExport
            {
                game = Application.productName,
                gameVersion = Application.version,
                exportedUtc = now.ToString("O"),
                tuning = this
            }, true);
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(path, json);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Tuning export could not be saved: {error.Message}");
                return false;
            }
        }

        internal bool Save()
        {
            string path = SavePath;
            string pending = path + ".pending";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                version = CurrentVersion;
                File.WriteAllText(pending, JsonUtility.ToJson(this, true));
                if (File.Exists(path))
                    File.Replace(pending, path, null);
                else
                    File.Move(pending, path);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Controller tuning could not be saved: {error.Message}");
                return false;
            }
        }
    }
}
