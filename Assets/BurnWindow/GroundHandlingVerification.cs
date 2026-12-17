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
        private static readonly float[] SkidSteers = { .35f, .55f, .75f, 1f };
        private static readonly float[] SkidSpeeds = { 12f, 16f, 20f, 24f, 28f };

        private enum Phase { FullThrottle, BrakeApproach, Braking, Skidpad, Lap, Done }

        [Serializable]
        private sealed class Metrics
        {
            public float zeroTo100Seconds;
            public float brakingDistanceMeters;
            public float topSpeedMetersPerSecond;
            public float skidpadLateralG;
            public float copperRidgeLapSeconds;
        }

        private sealed class FlatAsphalt : IGroundSurface
        {
            private readonly Collider surface;

            internal FlatAsphalt(GameObject pad)
            {
                var box = pad.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, -.5f, 0f);
                box.size = new Vector3(3200f, 1f, 3200f);
                surface = box;
            }

            public bool IsSurface(Collider collider) => collider == surface;
            public float Grip(Collider collider) => 1.37f; // Copper Ridge asphalt.
        }

        private readonly Metrics results = new();
        private readonly Transform root;
        private readonly GameObject pad;
        private GroundDriving car;
        private Phase phase;
        private int steps, skidRun;
        private Vector3 previousPosition, previousVelocity;
        private float lateralSum, lateralSquaredSum;
        private int lateralSamples;
        private bool unstable;
        private GroundCourse course;
        private TimedGates timing;
        private float station;

        internal GroundHandlingVerification(Transform root)
        {
            this.root = root;
            pad = new GameObject("Handling test asphalt");
            pad.transform.SetParent(root, false);
            car = (GroundDriving)GroundTimeTrial.CreateVehicle(pad.transform, new FlatAsphalt(pad), false, null).Vehicle;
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
            else if (!(results.skidpadLateralG > 0f))
                Fail("No skidpad run sustained stable cornering.");
            else
                StartLap(dt);
        }

        private void StartLap(float dt)
        {
            phase = Phase.Lap;
            pad.SetActive(false);
            UnityEngine.Object.Destroy(pad);
            course = new GroundCourse(root);
            timing = new TimedGates(course.Gates, allowLapSkip: false);
            car = (GroundDriving)GroundTimeTrial.CreateVehicle(root, course, false, LapContact).Vehicle;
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
                Fail($"Copper Ridge run was invalid at gate {timing.Next} (misses {timing.MissedGates}, collisions {timing.Collisions}).");
                return;
            }
            if (timing.Finished)
            {
                results.copperRidgeLapSeconds = timing.Elapsed;
                RecordResults();
                return;
            }
            if (steps >= Mathf.RoundToInt(160f / dt))
            {
                Fail($"Copper Ridge run timed out at gate {timing.Next}.");
                return;
            }
            station = course.StationNear(position, station);
            Drive(GroundTimeTrial.Guide(course, car, station, false, 49f), dt);
        }

        private void RecordResults()
        {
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
                Debug.Log(FormattableString.Invariant($"GROUND HANDLING: 0-100 km/h time = {results.zeroTo100Seconds:F3} s"));
                Debug.Log(FormattableString.Invariant($"GROUND HANDLING: 100-0 km/h braking distance = {results.brakingDistanceMeters:F3} m"));
                Debug.Log(FormattableString.Invariant($"GROUND HANDLING: top speed (20 s) = {results.topSpeedMetersPerSecond:F3} m/s"));
                Debug.Log(FormattableString.Invariant($"GROUND HANDLING: skidpad lateral g = {results.skidpadLateralG:F3} g"));
                Debug.Log(FormattableString.Invariant($"GROUND HANDLING: Copper Ridge lap time = {results.copperRidgeLapSeconds:F3} s"));

                if (baselineIndex >= 0)
                {
                    if (string.IsNullOrWhiteSpace(baselinePath) || baselinePath.StartsWith("-", StringComparison.Ordinal))
                    {
                        Fail($"{BaselineFlag} requires a file path.");
                        return;
                    }
                    Metrics baseline = JsonUtility.FromJson<Metrics>(File.ReadAllText(baselinePath));
                    if (baseline == null || !CompareBaseline(baseline))
                    {
                        Fail($"Baseline comparison failed for {baselinePath}.");
                        return;
                    }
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
            WithinTolerance(nameof(Metrics.copperRidgeLapSeconds), results.copperRidgeLapSeconds, baseline.copperRidgeLapSeconds, PaceTolerance);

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
}
