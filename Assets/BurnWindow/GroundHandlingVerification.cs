using System;
using System.IO;
using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundHandlingVerification
    {
        private const float SpeedAt100 = 100f / 3.6f;
        private const float StoppedSpeed = .1f;
        private const float StandardGravity = 9.80665f;
        private const string ResultsFile = "ground-handling.json";
        private const string BaselineFlag = "-ground-handling-baseline";
        private const float PaceTolerance = .02f;
        private const float GripTolerance = .03f;
        private const float LiftSpeed = 35f;
        private const float LiftRadius = 130f;
        private const float MinimumGravitySpeedRatio = .8f;
        private const float MaximumSkidpadTilt = 60f;
        private static readonly float[] SkidSteers = { .35f, .55f, .75f, 1f };
        private static readonly float[] SkidSpeeds = { 12f, 16f, 20f, 24f, 28f };

        private enum Phase { FullThrottle, BrakeApproach, Braking, Skidpad, Lap, GravitySpeed, LiftApproach, LiftCoast, Done }

        [Serializable]
        private sealed class Metrics
        {
            public float zeroTo100Seconds;
            public float brakingDistanceMeters;
            public float topSpeedMetersPerSecond;
            public float skidpadLateralG;
            public float domeLapSeconds;
            public float liftOffRearSlipDegrees;
            public float liftOffYawOvershootDegreesPerSecond;
        }

        private Metrics results = new();
        private Metrics baselineRun;
        private readonly GroundTuning stockTuning = new();
        private readonly Transform root;
        private readonly GameObject pad;
        private readonly GroundDriving padCar;
        private GameObject lapRoot;
        private GroundDriving car;
        private Phase phase;
        private int preset = GroundHandlingProfile.CurrentPreset;
        private int gravity = GroundSession.EarthGravity;
        private int steps, skidRun;
        private Vector3 previousPosition, previousVelocity;
        private float lateralSum, lateralSquaredSum;
        private int lateralSamples;
        private bool unstable;
        private GroundCourse course;
        private TimedGates timing;
        private float station;
        private float liftSteer, liftYawSum, liftEntryYaw, peakTilt;
        private int liftYawSamples;
        private bool liftEntryStable, gravityChecksPassed = true;
        private float gravitySpeed, earthSpeed;
        private float plantedEarthTilt, plantedEarthSkidpadG;
        private bool plantedEarthEntryStable;

        internal GroundHandlingVerification(Transform root)
        {
            this.root = root;
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            pad = new GameObject("Handling test asphalt");
            pad.transform.SetParent(root, false);
            padCar = (GroundDriving)GroundTimeTrial.CreateVehicle(pad.transform, new GroundVerificationAsphalt(pad), false, null,
                profile: GroundHandlingProfile.Current(), tuningOverride: stockTuning).Vehicle;
            car = padCar;
            ResetFlat(0f);
        }

        private void ResetFlat(float speed)
        {
            car.Reset(new Vector3(0f, .25f, 0f), Quaternion.identity, speed);
            previousPosition = car.Body.position;
            previousVelocity = car.Body.linearVelocity;
            steps = 0;
            Physics.SyncTransforms();
        }

        internal void Step(float dt)
        {
            if (phase == Phase.Done)
                return;

            Vector3 position = car.Body.position;
            Vector3 velocity = Flat(car.Body.linearVelocity);
            float speed = velocity.magnitude;
            if (float.IsNaN(speed) || float.IsInfinity(speed) || (phase != Phase.Lap && position.y < -1f))
            {
                Fail($"Invalid vehicle motion during {phase}.");
                return;
            }

            switch (phase)
            {
                case Phase.FullThrottle:
                    StepFullThrottle(speed, dt);
                    break;
                case Phase.BrakeApproach:
                case Phase.Braking:
                    StepBraking(position, speed, dt);
                    break;
                case Phase.Skidpad:
                    StepSkidpad(velocity, speed, dt);
                    break;
                case Phase.Lap:
                    StepLap(position, dt);
                    break;
                case Phase.GravitySpeed:
                    StepGravitySpeed(speed, dt);
                    break;
                case Phase.LiftApproach:
                case Phase.LiftCoast:
                    StepLiftOff(speed, dt);
                    break;
            }
        }

        private void Drive(GroundInput input, float dt)
        {
            previousPosition = car.Body.position;
            previousVelocity = Flat(car.Body.linearVelocity);
            car.Step(input, dt);
            steps++;
        }

        private void StepFullThrottle(float speed, float dt)
        {
            if (results.zeroTo100Seconds == 0f && speed >= SpeedAt100)
            {
                float fraction = Mathf.InverseLerp(previousVelocity.magnitude, speed, SpeedAt100);
                results.zeroTo100Seconds = (steps - 1 + fraction) * dt;
            }
            results.topSpeedMetersPerSecond = Mathf.Max(results.topSpeedMetersPerSecond, speed);
            if (steps >= Mathf.RoundToInt(20f / dt))
            {
                if (results.zeroTo100Seconds <= 0f)
                {
                    Fail("The car did not reach 100 km/h in 20 seconds of full throttle.");
                    return;
                }
                phase = Phase.BrakeApproach;
                ResetFlat(0f);
            }
            Drive(new GroundInput { Throttle = 1f }, dt);
        }

        private void StepBraking(Vector3 position, float speed, float dt)
        {
            if (phase == Phase.BrakeApproach)
            {
                if (speed < SpeedAt100)
                {
                    if (steps >= Mathf.RoundToInt(20f / dt))
                        Fail("The braking run did not reach 100 km/h.");
                    else
                        Drive(new GroundInput { Throttle = 1f }, dt);
                    return;
                }
                // Start measuring at the first physics step where full brake can be applied.
                phase = Phase.Braking;
                steps = 0;
            }
            else
            {
                results.brakingDistanceMeters += Flat(position - previousPosition).magnitude;
                if (speed <= StoppedSpeed)
                {
                    phase = Phase.Skidpad;
                    StartSkidRun(dt);
                    return;
                }
                if (steps >= Mathf.RoundToInt(15f / dt))
                {
                    Fail("The car did not stop within 15 seconds of braking.");
                    return;
                }
            }
            Drive(new GroundInput { Brake = 1f }, dt);
        }

        private float SkidSpeed => SkidSpeeds[skidRun % SkidSpeeds.Length];
        private float SkidSteer => SkidSteers[skidRun / SkidSpeeds.Length];

        private void StartSkidRun(float dt)
        {
            lateralSum = lateralSquaredSum = 0f;
            lateralSamples = 0;
            unstable = false;
            ResetFlat(SkidSpeed);
            DriveSkid(SkidSpeed, dt);
        }

        private void DriveSkid(float speed, float dt)
        {
            float error = SkidSpeed - speed;
            Drive(new GroundInput
            {
                Steer = SkidSteer,
                Throttle = Mathf.Clamp01(.2f + error * .8f),
                Brake = Mathf.Clamp01(-error * .8f - .2f)
            }, dt);
        }

        private void StepSkidpad(Vector3 velocity, float speed, float dt)
        {
            // Allow five seconds to settle, then measure three seconds of fixed-steer cornering.
            if (steps > Mathf.RoundToInt(5f / dt))
            {
                Vector3 direction = velocity.normalized;
                Vector3 forward = Flat(car.Body.rotation * Vector3.forward).normalized;
                float lateralG = Vector3.Dot(velocity - previousVelocity, Vector3.Cross(Vector3.up, direction)) /
                    (dt * StandardGravity);
                unstable |= car.Contacts != 4 || Mathf.Abs(speed - SkidSpeed) > 1f ||
                    Vector3.Dot(forward, direction) < .966f || lateralG <= 0f;
                lateralSum += lateralG;
                lateralSquaredSum += lateralG * lateralG;
                lateralSamples++;
            }

            if (steps < Mathf.RoundToInt(8f / dt))
            {
                DriveSkid(speed, dt);
                return;
            }

            float mean = lateralSum / lateralSamples;
            float variance = lateralSquaredSum / lateralSamples - mean * mean;
            if (!unstable && variance <= .12f * .12f)
                results.skidpadLateralG = Mathf.Max(results.skidpadLateralG, mean);
            skidRun++;
            if (skidRun < SkidSpeeds.Length * SkidSteers.Length)
                StartSkidRun(dt);
            else if (gravity != GroundSession.EarthGravity)
                StartLiftOff(dt);
            else if (preset == GroundHandlingProfile.CurrentPreset && !(results.skidpadLateralG > 0f))
                Fail("No skidpad run sustained stable cornering.");
            else
                StartLap(dt);
        }

        private void StartLap(float dt)
        {
            phase = Phase.Lap;
            pad.SetActive(false);
            lapRoot = new GameObject("Handling test Ringward Dome");
            lapRoot.transform.SetParent(root, false);
            course = new GroundCourse(lapRoot.transform, GroundCourse.RingwardDomeIndex);
            // A full lap, line to line, whatever split gates the circuit has.
            timing = new TimedGates(course.TimingGates(1), 1, allowLapSkip: false, missRadius: course.MissRadius);
            car = (GroundDriving)GroundTimeTrial.CreateVehicle(lapRoot.transform, course, false, LapContact,
                profile: GroundHandlingProfile.CreatePreset(preset), tuningOverride: stockTuning).Vehicle;
            station = 8f;
            GroundCourse.Frame start = course.Sample(station);
            car.Reset(start.At(0f, .25f), start.Rotation);
            Physics.SyncTransforms();
            steps = 0;
            Drive(GroundTimeTrial.Guide(course, car, station, false, 49f), dt);
        }

        private void LapContact(Collision collision)
        {
            if (phase == Phase.Lap && collision.relativeVelocity.magnitude >= 6f)
                timing.AddCollision();
        }

        private void StepLap(Vector3 position, float dt)
        {
            timing.Step(previousPosition, position, dt);
            if (timing.MissedGates > 0 || timing.Collisions > 0)
            {
                InvalidLap($"Ringward Dome lap was invalid at gate {timing.Next} (misses {timing.MissedGates}, collisions {timing.Collisions}).", dt);
                return;
            }
            if (timing.Finished)
            {
                results.domeLapSeconds = timing.Elapsed;
                StartLiftOff(dt);
                return;
            }
            if (steps >= Mathf.RoundToInt(160f / dt))
            {
                InvalidLap($"Ringward Dome lap timed out at gate {timing.Next}.", dt);
                return;
            }
            station = course.StationNear(position, station);
            Drive(GroundTimeTrial.Guide(course, car, station, false, 49f), dt);
        }

        private void InvalidLap(string message, float dt)
        {
            if (preset == GroundHandlingProfile.CurrentPreset)
            {
                Fail(message);
                return;
            }
            Debug.LogWarning($"GROUND HANDLING: {GroundHandlingProfile.PresetName(preset)} / Earth: {message}");
            StartLiftOff(dt);
        }

        private void StartLiftOff(float dt)
        {
            if (phase == Phase.Lap)
            {
                lapRoot.SetActive(false);
                UnityEngine.Object.Destroy(lapRoot);
                pad.SetActive(true);
                car = padCar;
            }
            if (preset == GroundHandlingProfile.DefaultPreset || gravity != GroundSession.EarthGravity)
            {
                // Use the original Planted steering response to compare lift-off results across assist and gravity options.
                GroundHandlingProfile liftProfile = GroundHandlingProfile.Planted();
                liftProfile.Arcade = false;
                liftProfile.UseSteeringLockTable = false;
                liftProfile.UseGripBasedSteeringLock = false;
                liftProfile.SteeringInputExponent = GroundHandlingProfile.Current().SteeringInputExponent;
                liftProfile.SteeringReturnRateMultiplier = 1f;
                car.SetProfile(liftProfile);
            }
            phase = Phase.LiftApproach;
            results.liftOffRearSlipDegrees = results.liftOffYawOvershootDegreesPerSecond = 0f;
            liftSteer = .12f;
            liftYawSum = peakTilt = 0f;
            liftYawSamples = 0;
            ResetFlat(LiftSpeed);
            DriveLiftApproach(LiftSpeed, dt);
        }

        private void DriveLiftApproach(float speed, float dt)
        {
            float pedal = .30f + (LiftSpeed - speed) * .8f;
            Drive(new GroundInput
            {
                Steer = liftSteer,
                Throttle = Mathf.Clamp01(pedal),
                Brake = Mathf.Clamp01(-pedal)
            }, dt);
        }

        private void StepLiftOff(float speed, float dt)
        {
            float yaw = Vector3.Dot(car.Body.angularVelocity, Vector3.up);
            peakTilt = Mathf.Max(peakTilt, Vector3.Angle(car.Body.rotation * Vector3.up, Vector3.up));
            if (phase == Phase.LiftApproach)
            {
                float targetYaw = speed / LiftRadius;
                if (steps >= Mathf.RoundToInt(7f / dt))
                {
                    liftYawSum += yaw;
                    liftYawSamples++;
                }
                if (steps < Mathf.RoundToInt(8f / dt))
                {
                    liftSteer = Mathf.Clamp(liftSteer + .8f * (targetYaw - yaw) * dt, 0f, .55f);
                    DriveLiftApproach(speed, dt);
                    return;
                }
                liftEntryYaw = liftYawSum / liftYawSamples;
                liftEntryStable = Mathf.Abs(speed - LiftSpeed) <= 2f && car.Contacts == 4 &&
                    Mathf.Abs(liftEntryYaw - targetYaw) <= targetYaw * .2f;
                if (gravity == GroundSession.EarthGravity && !liftEntryStable)
                    Debug.LogWarning(FormattableString.Invariant(
                        $"GROUND HANDLING: {GroundHandlingProfile.PresetName(preset)} / {car.StabilityAssist} lift-off entry missed the target (speed {speed:F2} m/s, yaw {liftEntryYaw * Mathf.Rad2Deg:F2} deg/s, contacts {car.Contacts})."));
                phase = Phase.LiftCoast;
                steps = 0;
            }
            else
            {
                if (gravity == GroundSession.EarthGravity)
                {
                    results.liftOffRearSlipDegrees = Mathf.Max(results.liftOffRearSlipDegrees, car.RearSlip);
                    results.liftOffYawOvershootDegreesPerSecond = Mathf.Max(results.liftOffYawOvershootDegreesPerSecond,
                        (yaw - liftEntryYaw) * Mathf.Rad2Deg);
                }
                if (steps >= Mathf.RoundToInt(2f / dt))
                {
                    FinishLiftOff(dt);
                    return;
                }
            }
            Drive(new GroundInput { Steer = liftSteer }, dt);
        }

        private void FinishLiftOff(float dt)
        {
            if (gravity != GroundSession.EarthGravity)
            {
                CheckGravity(gravity, gravitySpeed, peakTilt, liftEntryStable, results.skidpadLateralG);
                StartNextGravity(dt);
                return;
            }

            LogLiftOff();
            if (car.StabilityAssist == GroundStabilityAssist.Low)
                LogPreset();
            if (preset == GroundHandlingProfile.CurrentPreset)
                baselineRun = results;
            if (preset == GroundHandlingProfile.DefaultPreset)
            {
                switch (car.StabilityAssist)
                {
                    case GroundStabilityAssist.Low:
                        earthSpeed = results.topSpeedMetersPerSecond;
                        plantedEarthTilt = peakTilt;
                        plantedEarthEntryStable = liftEntryStable;
                        plantedEarthSkidpadG = results.skidpadLateralG;
                        car.StabilityAssist = GroundStabilityAssist.Off;
                        StartLiftOff(dt);
                        return;
                    case GroundStabilityAssist.Off:
                        car.StabilityAssist = GroundStabilityAssist.High;
                        StartLiftOff(dt);
                        return;
                    case GroundStabilityAssist.High:
                        car.StabilityAssist = GroundStabilityAssist.Low;
                        break;
                }
            }
            if (++preset == GroundHandlingProfile.PresetCount)
            {
                CheckGravity(GroundSession.EarthGravity, earthSpeed, plantedEarthTilt, plantedEarthEntryStable, plantedEarthSkidpadG);
                StartNextGravity(dt);
                return;
            }
            results = new Metrics();
            skidRun = 0;
            car.SetProfile(GroundHandlingProfile.CreatePreset(preset));
            phase = Phase.FullThrottle;
            ResetFlat(0f);
            Drive(new GroundInput { Throttle = 1f }, dt);
        }

        private void StartNextGravity(float dt)
        {
            if (++gravity == GroundSession.GravityCount)
            {
                GroundSession.ApplyGravity(GroundSession.EarthGravity);
                RecordResults();
                return;
            }

            GroundSession.ApplyGravity(gravity);
            car.SetProfile(GroundHandlingProfile.Planted());
            results = new Metrics();
            gravitySpeed = 0f;
            phase = Phase.GravitySpeed;
            ResetFlat(0f);
            Drive(new GroundInput { Throttle = 1f }, dt);
        }

        private void StepGravitySpeed(float speed, float dt)
        {
            gravitySpeed = Mathf.Max(gravitySpeed, speed);
            if (steps >= Mathf.RoundToInt(20f / dt))
            {
                phase = Phase.Skidpad;
                skidRun = 0;
                StartSkidRun(dt);
            }
            else
                Drive(new GroundInput { Throttle = 1f }, dt);
        }

        private void CheckGravity(int option, float speed, float tilt, bool stableEntry, float skidpadG)
        {
            float ratio = speed / earthSpeed;
            bool passed = ratio >= MinimumGravitySpeedRatio && tilt < MaximumSkidpadTilt && stableEntry;
            gravityChecksPassed &= passed;
            Debug.Log(FormattableString.Invariant(
                $"GROUND HANDLING: Planted / {GroundSession.GravityName(option)} ({GroundSession.GravityAcceleration(option):F2} m/s^2), top speed (20 s) {speed:F2} m/s ({ratio:P1} of Earth), skidpad {skidpadG:F3} g, peak skidpad tilt {tilt:F2} deg, steady entry {stableEntry}, {(passed ? "PASS" : "FAIL")}"));
        }

        private void LogPreset()
        {
            string label = $"GROUND HANDLING: {GroundHandlingProfile.PresetName(preset)} / Earth";
            string lap = results.domeLapSeconds > 0f
                ? FormattableString.Invariant($"{results.domeLapSeconds:F3} s") : "invalid";
            Debug.Log(FormattableString.Invariant(
                $"{label}, 0-100 {results.zeroTo100Seconds:F3} s, braking {results.brakingDistanceMeters:F3} m, top speed (20 s) {results.topSpeedMetersPerSecond:F3} m/s, skidpad {results.skidpadLateralG:F3} g, Ringward Dome {lap}"));
            GroundHandlingProfile handling = GroundHandlingProfile.CreatePreset(preset);
            Debug.Log(FormattableString.Invariant(
                $"{label}, steering lock at 50/100/150 km/h: {handling.SteeringLock(50f / 3.6f):F2}/{handling.SteeringLock(SpeedAt100):F2}/{handling.SteeringLock(150f / 3.6f):F2} deg"));
        }

        private void LogLiftOff()
        {
            string steering = preset == GroundHandlingProfile.DefaultPreset ? " (legacy steering)" : "";
            Debug.Log(FormattableString.Invariant(
                $"GROUND HANDLING: {GroundHandlingProfile.PresetName(preset)} / Earth, stability assist {car.StabilityAssist}{steering}, lift-off at {LiftSpeed:F0} m/s on {LiftRadius:F0} m radius, peak rear slip {results.liftOffRearSlipDegrees:F3} deg, peak yaw-rate overshoot {results.liftOffYawOvershootDegreesPerSecond:F3} deg/s"));
        }

        private void RecordResults()
        {
            results = baselineRun;
            int baselineIndex = Array.IndexOf(TrialVerification.Arguments, BaselineFlag);
            string baselinePath = baselineIndex >= 0 && baselineIndex + 1 < TrialVerification.Arguments.Length
                ? TrialVerification.Arguments[baselineIndex + 1] : null;

            try
            {
                string folder = TrialVerification.Folder;
                string outputPath = Path.GetFullPath(Path.Combine(folder, ResultsFile));
                if (!string.IsNullOrWhiteSpace(baselinePath) &&
                    string.Equals(outputPath, Path.GetFullPath(baselinePath), StringComparison.OrdinalIgnoreCase))
                {
                    Fail("The baseline and result paths must be different.");
                    return;
                }

                Directory.CreateDirectory(folder);
                File.WriteAllText(outputPath, JsonUtility.ToJson(results, true) + "\n");
                Debug.Log($"GROUND HANDLING: results written to {outputPath}");
                if (baselineIndex >= 0)
                {
                    if (string.IsNullOrWhiteSpace(baselinePath) || baselinePath.StartsWith("-", StringComparison.Ordinal))
                    {
                        Fail($"{BaselineFlag} requires a file path.");
                        return;
                    }
                    var baseline = new Metrics
                    {
                        liftOffRearSlipDegrees = -1f,
                        liftOffYawOvershootDegreesPerSecond = -1f
                    };
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(baselinePath), baseline);
                    if (!CompareBaseline(baseline))
                    {
                        Fail($"Baseline comparison failed for {baselinePath}.");
                        return;
                    }
                }
                if (!gravityChecksPassed)
                {
                    Fail("A Planted gravity option missed the skidpad or top-speed requirement.");
                    return;
                }
                phase = Phase.Done;
                Debug.Log(baselineIndex < 0 ? "GROUND HANDLING SMOKE PASS (recorded)" : "GROUND HANDLING SMOKE PASS");
                Application.Quit(0);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is NotSupportedException)
            {
                Fail(error.Message);
            }
        }

        private bool CompareBaseline(Metrics baseline) =>
            WithinTolerance(nameof(Metrics.zeroTo100Seconds), results.zeroTo100Seconds, baseline.zeroTo100Seconds, PaceTolerance) &
            WithinTolerance(nameof(Metrics.brakingDistanceMeters), results.brakingDistanceMeters, baseline.brakingDistanceMeters, PaceTolerance) &
            WithinTolerance(nameof(Metrics.topSpeedMetersPerSecond), results.topSpeedMetersPerSecond, baseline.topSpeedMetersPerSecond, PaceTolerance) &
            WithinTolerance(nameof(Metrics.skidpadLateralG), results.skidpadLateralG, baseline.skidpadLateralG, GripTolerance) &
            WithinTolerance(nameof(Metrics.domeLapSeconds), results.domeLapSeconds, baseline.domeLapSeconds, PaceTolerance) &
            CompareLiftMetric(nameof(Metrics.liftOffRearSlipDegrees), results.liftOffRearSlipDegrees, baseline.liftOffRearSlipDegrees) &
            CompareLiftMetric(nameof(Metrics.liftOffYawOvershootDegreesPerSecond), results.liftOffYawOvershootDegreesPerSecond,
                baseline.liftOffYawOvershootDegreesPerSecond);

        private static bool CompareLiftMetric(string name, float actual, float expected)
        {
            if (expected == -1f)
            {
                Debug.Log($"GROUND HANDLING: baseline has no {name}; metric recorded.");
                return true;
            }
            if (expected >= 0f && !float.IsInfinity(expected) &&
                Mathf.Abs(actual - expected) <= Mathf.Max(.25f, expected * GripTolerance))
                return true;
            Debug.LogError(FormattableString.Invariant(
                $"GROUND HANDLING: {name} exceeded tolerance (actual {actual:F3}, baseline {expected:F3})."));
            return false;
        }

        private static bool WithinTolerance(string name, float actual, float expected, float tolerance)
        {
            if (!(expected > 0f) || float.IsInfinity(expected))
            {
                Debug.LogError($"GROUND HANDLING: baseline {name} must be positive and finite.");
                return false;
            }

            float relativeError = Mathf.Abs(actual - expected) / expected;
            if (relativeError <= tolerance)
                return true;

            Debug.LogError(FormattableString.Invariant(
                $"GROUND HANDLING: {name} differs by {relativeError:P2} (actual {actual:F3}, baseline {expected:F3}, limit {tolerance:P0})."));
            return false;
        }

        private void Fail(string message)
        {
            phase = Phase.Done;
            Debug.LogError($"GROUND HANDLING SMOKE FAIL: {message}");
            Application.Quit(1);
        }

        private static Vector3 Flat(Vector3 vector) => new(vector.x, 0f, vector.z);
    }

    internal sealed class GroundVerificationAsphalt : IGroundSurface
    {
        private readonly Collider surface;
        private readonly System.Collections.Generic.HashSet<Collider> extra = new();

        internal GroundVerificationAsphalt(GameObject pad)
        {
            var box = pad.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -.5f, 0f);
            box.size = new Vector3(3200f, 1f, 3200f);
            surface = box;
        }

        public bool IsSurface(Collider collider) => collider == surface || extra.Contains(collider);
        // Extra driveable shapes on the pad, such as the class test's whoops.
        internal void Add(Collider collider) => extra.Add(collider);
        internal void ClearExtra() => extra.Clear();
        public float Grip(Collider collider) => 1.37f; // Ground course asphalt.
    }
}
