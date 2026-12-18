using System;
using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundSlideVerification
    {
        private const float SetupTimeout = 4.5f;
        private const float ApproachSeconds = .65f;
        private const float CornerSeconds = 1.5f;
        private const float RecoverySeconds = 3.5f;
        private const float PowerLiftSeconds = .4f;
        private const float MinScoredSpeed = 3f;
        private const float StableHoldSeconds = .5f;
        private const float StableSlipDegrees = 4f;
        private const float StableYawDegreesPerSecond = 10f;

        private enum Maneuver { Lift, Power, Flick, Snap }
        private enum Phase { Approach, Corner, Disturb, Recover }

        // Entry speed (m/s), corner radius (m), scripted hold (s), and stick during the power hit.
        private static readonly (string Name, Maneuver Action, float Speed, float Radius, float Hold, float PowerStick)[] Scenarios =
        {
            ("Lift-off at 25 m/s", Maneuver.Lift, 25f, 68f, 0f, 0f),
            ("Lift-off at 35 m/s", Maneuver.Lift, 35f, 120f, 0f, 0f),
            ("Power oversteer (low)", Maneuver.Power, 15f, 22f, .75f, .55f),
            ("Power oversteer (medium)", Maneuver.Power, 15f, 22f, 1.10f, .8f),
            ("Power oversteer (high)", Maneuver.Power, 15f, 22f, 1.50f, 1f),
            ("Handbrake flick at 25 m/s (0.30 s)", Maneuver.Flick, 25f, 0f, .30f, 0f),
            ("Handbrake flick at 35 m/s (0.55 s)", Maneuver.Flick, 35f, 0f, .55f, 0f),
            ("Handbrake flick at 45 m/s (0.80 s)", Maneuver.Flick, 45f, 0f, .80f, 0f),
            ("Powered cornering handbrake snap at 35 m/s (0.50 s)", Maneuver.Snap, 35f, 120f, .50f, 0f)
        };

        private static readonly (string Name, float Reaction, float SlipGain, float YawDamping, float StickRate)[] Drivers =
        {
            ("competent", .2f, 1f / 30f, .08f, 6f),
            ("sloppy", .3f, 1f / 15f, .02f, 10f)
        };

        // Recovery minimums follow the driver order above. The 45 m/s flick is optional for both drivers.
        private static readonly (Func<GroundHandlingProfile> Profile, string Name, GroundStabilityAssist Assist,
            int[] MinimumRecoveries, float RequiredRecoverySpeed)[] Setups =
        {
            (GroundHandlingProfile.Current, "Current", GroundStabilityAssist.Low, null, 0f),
            (GroundHandlingProfile.Planted, "Planted", GroundStabilityAssist.Low, new[] { 8, 7 }, 35f),
            (GroundHandlingProfile.Planted, "Planted", GroundStabilityAssist.Off, null, 0f),
            (GroundHandlingProfile.Lively, "Lively", GroundStabilityAssist.Low, null, 0f)
        };

        private readonly struct Motion
        {
            internal readonly float Speed, Slip, Yaw;
            internal readonly int Contacts;

            internal Motion(GroundDriving car)
            {
                Vector3 velocity = Vector3.ProjectOnPlane(car.Body.linearVelocity, Vector3.up);
                Vector3 heading = Vector3.ProjectOnPlane(car.Body.rotation * Vector3.forward, Vector3.up);
                Speed = velocity.magnitude;
                // At rest the direction of travel is undefined.
                Slip = Speed >= .1f ? Vector3.SignedAngle(heading, velocity, Vector3.up) : 0f;
                Yaw = car.Body.angularVelocity.y * Mathf.Rad2Deg;
                Contacts = car.Contacts;
            }

            internal bool Stable => Speed >= MinScoredSpeed && Contacts >= 3 &&
                Mathf.Abs(Slip) <= StableSlipDegrees && Mathf.Abs(Yaw) <= StableYawDegreesPerSecond;
        }

        private sealed class Driver
        {
            private readonly Queue<Motion> history = new();
            private readonly int styleIndex;
            private float steer;

            internal Driver(int styleIndex) => this.styleIndex = styleIndex;

            internal float ReactionSeconds => Drivers[styleIndex].Reaction;

            internal Motion Observe(Motion actual, float dt)
            {
                history.Enqueue(actual);
                int delaySteps = Mathf.RoundToInt(ReactionSeconds / dt);
                return history.Count > delaySteps ? history.Dequeue() : default;
            }

            internal GroundInput Hold(float stick, float pedal, bool handbrake = false)
            {
                steer = stick;
                return new GroundInput
                {
                    Steer = steer,
                    Throttle = Mathf.Clamp01(pedal),
                    Brake = Mathf.Clamp01(-pedal),
                    Handbrake = handbrake
                };
            }

            internal GroundInput Recover(Motion seen, float entrySpeed, float powerLift, float dt)
            {
                var style = Drivers[styleIndex];
                // Positive slip means the direction of travel is to the right of the nose.
                // The sloppy driver winds on more opposite lock and damps yaw less as the nose comes back.
                float targetSteer = (seen.Slip - style.YawDamping * seen.Yaw) * style.SlipGain;
                float stick = Mathf.MoveTowards(steer, Mathf.Clamp(targetSteer, -1f, 1f), style.StickRate * dt);
                // Coast while sideways, then feed in light throttle or brake once aligned.
                float aligned = 1f - Mathf.InverseLerp(.75f, 7f, Mathf.Abs(seen.Slip) + .1f * Mathf.Abs(seen.Yaw));
                float pedal = aligned * Mathf.Clamp((entrySpeed * .85f - seen.Speed) * .15f, -.16f, .22f);
                return Hold(stick, Mathf.Lerp(1f, pedal, powerLift));
            }
        }

        private readonly Transform pad;
        private readonly GroundVerificationAsphalt asphalt;
        private readonly GroundTuning stockTuning = new();
        private GroundDriving car;
        private GroundArcadeVerification arcade;
        private Driver driver;
        private Phase phase;
        private readonly int[] recovered = new int[Drivers.Length];
        private readonly float?[] recoverableSlip = new float?[Drivers.Length];
        private int setupIndex, scenarioIndex, driverIndex, unavailable, recoveryFailures;
        private float setupElapsed, cornerElapsed, slideElapsed, recoveryElapsed, cornerSteer, inducedSlip, peakSlip;
        private float? stableSince, powerSlideStarted;
        private Motion entry;

        internal GroundSlideVerification(Transform root)
        {
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            pad = new GameObject("Slide test asphalt").transform;
            pad.SetParent(root, false);
            asphalt = new GroundVerificationAsphalt(pad.gameObject);
        }

        private string SetupName => $"{Setups[setupIndex].Name} / {Setups[setupIndex].Assist}";
        private string ScenarioName => $"{Scenarios[scenarioIndex].Name} / {Drivers[driverIndex].Name}";

        private void StartScenario()
        {
            var setup = Setups[setupIndex];
            car = (GroundDriving)GroundTimeTrial.CreateVehicle(pad, asphalt, false, null,
                profile: setup.Profile(), tuningOverride: stockTuning).Vehicle;
            car.StabilityAssist = setup.Assist;
            // Start rolling with matched wheel speeds, then settle and build the corner on the pad.
            car.Reset(new Vector3(0f, .25f, 0f), Quaternion.identity, Scenarios[scenarioIndex].Speed);
            Physics.SyncTransforms();
            driver = new Driver(driverIndex);
            phase = Phase.Approach;
            setupElapsed = cornerElapsed = slideElapsed = recoveryElapsed = inducedSlip = peakSlip = 0f;
            cornerSteer = .10f;
            stableSince = powerSlideStarted = null;
        }

        internal void Step(float dt)
        {
            if (setupIndex == Setups.Length)
            {
                if (arcade?.Done != true)
                    StepArcade(dt);
                return;
            }
            if (car == null)
                StartScenario();

            var actual = new Motion(car);
            Vector3 position = car.Body.position;
            if (!float.IsFinite(actual.Speed) || !float.IsFinite(actual.Yaw) || !float.IsFinite(actual.Slip) ||
                !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z) || position.y < -1f)
            {
                CannotRun("invalid motion on the test pad");
                return;
            }

            var scenario = Scenarios[scenarioIndex];
            Motion seen = driver.Observe(actual, dt);
            bool atSpeed = Mathf.Abs(scenario.Speed - actual.Speed) <= .75f && actual.Contacts >= 3;

            if (phase == Phase.Approach && setupElapsed >= ApproachSeconds && atSpeed)
            {
                if (scenario.Action == Maneuver.Flick)
                    BeginSlide(actual);
                else
                    phase = Phase.Corner;
            }

            if (phase == Phase.Corner)
            {
                float targetYaw = scenario.Speed / scenario.Radius;
                cornerSteer = Mathf.Clamp(cornerSteer + .65f * (targetYaw - actual.Yaw * Mathf.Deg2Rad) * dt, 0f, .65f);
                cornerElapsed += dt;
                if (cornerElapsed >= CornerSeconds && atSpeed && actual.Yaw >= .6f * targetYaw * Mathf.Rad2Deg)
                    BeginSlide(actual);
            }

            if (phase == Phase.Approach || phase == Phase.Corner)
            {
                if (setupElapsed >= SetupTimeout)
                {
                    CannotRun(FormattableString.Invariant(
                        $"entry timed out at {actual.Speed:F1} m/s, yaw {actual.Yaw:F1} deg/s, {actual.Contacts} contacts"));
                    return;
                }
                float pedal = .18f + .8f * (scenario.Speed - actual.Speed);
                car.Step(driver.Hold(phase == Phase.Corner ? cornerSteer : 0f, pedal), dt);
                setupElapsed += dt;
                return;
            }

            float slip = actual.Speed >= MinScoredSpeed ? Mathf.Abs(actual.Slip) : 0f;
            peakSlip = Mathf.Max(peakSlip, slip);
            if (phase == Phase.Disturb)
            {
                inducedSlip = peakSlip;
                float releaseAt = scenario.Hold;
                if (scenario.Action == Maneuver.Power)
                {
                    if (slip >= Mathf.Max(8f, Mathf.Abs(entry.Slip) + 5f))
                        powerSlideStarted ??= slideElapsed;
                    // Hold full throttle through the onset and the driver's delay. The timed hold
                    // also gives a bounded exit if this preset never reaches the onset threshold.
                    releaseAt = Mathf.Max(scenario.Hold, powerSlideStarted ?? scenario.Hold);
                }

                float sampleTime = slideElapsed + .5f * dt;
                if (sampleTime < releaseAt + driver.ReactionSeconds)
                {
                    bool holding = sampleTime < scenario.Hold;
                    GroundInput input = scenario.Action switch
                    {
                        Maneuver.Power => driver.Hold(scenario.PowerStick, 1f),
                        Maneuver.Flick => driver.Hold(holding ? 1f : 0f, 0f, holding),
                        Maneuver.Snap => driver.Hold(holding ? 1f : cornerSteer, 1f, holding),
                        _ => driver.Hold(cornerSteer, 0f)
                    };
                    car.Step(input, dt);
                    slideElapsed += dt;
                    return;
                }

                phase = Phase.Recover;
            }

            stableSince = actual.Stable ? stableSince ?? recoveryElapsed : null;
            if (recoveryElapsed >= RecoverySeconds)
            {
                ReportResult();
                return;
            }

            float powerLift = scenario.Action == Maneuver.Power ? recoveryElapsed / PowerLiftSeconds : 1f;
            car.Step(driver.Recover(seen, scenario.Speed, powerLift, dt), dt);
            recoveryElapsed += dt;
        }

        private void BeginSlide(Motion actual)
        {
            phase = Phase.Disturb;
            entry = actual;
        }

        private void ReportResult()
        {
            bool spun = peakSlip > 90f;
            bool stable = stableSince is float since && recoveryElapsed - since >= StableHoldSeconds;
            bool caught = stable && !spun;
            if (caught)
            {
                recovered[driverIndex]++;
                recoverableSlip[driverIndex] = Mathf.Max(recoverableSlip[driverIndex] ?? 0f, inducedSlip);
            }
            string outcome = spun ? "spun" : caught ? "caught" : "unsettled";
            string stability = stable ? FormattableString.Invariant($"stable from {stableSince.Value:F2} s of recovery") :
                FormattableString.Invariant($"no sustained stability within {RecoverySeconds:F1} s of recovery");
            Debug.Log(FormattableString.Invariant(
                $"GROUND SLIDE: {SetupName} / {ScenarioName}, {outcome}, induced slip {inducedSlip:F1} deg, peak slip {peakSlip:F1} deg, {stability}, entry {entry.Speed:F1} m/s at {entry.Yaw:F1} deg/s yaw."));
            if (!caught && Scenarios[scenarioIndex].Speed == Setups[setupIndex].RequiredRecoverySpeed)
            {
                recoveryFailures++;
                Debug.LogError($"GROUND SLIDE: {SetupName} / {ScenarioName} must recover.");
            }
            NextScenario();
        }

        private void CannotRun(string reason)
        {
            unavailable++;
            Debug.Log($"GROUND SLIDE: {SetupName} / {ScenarioName}, could not run ({reason}).");
            NextScenario();
        }

        private void NextScenario()
        {
            car.Body.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(car.Body.gameObject);
            car = null;
            if (++driverIndex < Drivers.Length)
                return;

            driverIndex = 0;
            if (++scenarioIndex == Scenarios.Length)
            {
                ReportSetup();
                scenarioIndex = 0;
                setupIndex++;
            }

        }

        // Slide recovery is followed by the arcade driving checks: turning, slalom and drift.
        private void StepArcade(float dt)
        {
            arcade ??= new GroundArcadeVerification(pad, asphalt);
            arcade.Step(dt);
            if (!arcade.Done)
                return;

            bool passed = unavailable == 0 && recoveryFailures == 0 && arcade.Failures == 0;
            if (passed)
                Debug.Log("GROUND SLIDE: SMOKE PASS.");
            else
                Debug.LogError($"GROUND SLIDE: SMOKE FAIL, {unavailable} scenarios could not run, {recoveryFailures} recovery requirements and {arcade.Failures} driving checks failed.");
            Time.timeScale = 1f;
            Application.Quit(passed ? 0 : 1);
        }

        private void ReportSetup()
        {
            int total = 0;
            float? maxSlip = null;
            for (int i = 0; i < Drivers.Length; i++)
            {
                total += recovered[i];
                if (recoverableSlip[i] is float slip)
                    maxSlip = Mathf.Max(maxSlip ?? 0f, slip);
            }

            Debug.Log($"GROUND SLIDE: {SetupName}, recovered {total} of {Scenarios.Length * Drivers.Length}, recoverable-slip limit {SlipLimit(maxSlip)}.");
            int[] minimums = Setups[setupIndex].MinimumRecoveries;
            for (int i = 0; i < Drivers.Length; i++)
            {
                Debug.Log($"GROUND SLIDE: {SetupName} / {Drivers[i].Name}, recovered {recovered[i]} of {Scenarios.Length}, recoverable-slip limit {SlipLimit(recoverableSlip[i])}.");
                if (minimums != null && recovered[i] < minimums[i])
                {
                    recoveryFailures++;
                    Debug.LogError($"GROUND SLIDE: {SetupName} / {Drivers[i].Name} must recover at least {minimums[i]} of {Scenarios.Length}.");
                }
                recovered[i] = 0;
                recoverableSlip[i] = null;
            }
        }

        private static string SlipLimit(float? limit) => limit is float slip ?
            FormattableString.Invariant($"{slip:F1} deg") : "none recovered";
    }
}
