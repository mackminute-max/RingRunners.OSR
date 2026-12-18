using System;
using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundSlideVerification
    {
        private const float SetupTimeout = 25f;
        private const float ObservationSeconds = 5f;
        private const float StableHoldSeconds = .5f;
        private const float StableSlipDegrees = 4f;
        private const float StableYawDegreesPerSecond = 10f;

        private enum Maneuver { Lift, Power, Flick, Snap }
        private enum Phase { Approach, Corner, Disturb, Recover }

        // Entry speed (m/s), corner radius (m), and duration (s) of the scripted input.
        private static readonly (string Name, Maneuver Action, float Speed, float Radius, float Pulse)[] Scenarios =
        {
            ("Lift-off at 25 m/s", Maneuver.Lift, 25f, 68f, 0f),
            ("Lift-off at 35 m/s", Maneuver.Lift, 35f, 120f, 0f),
            ("Power oversteer", Maneuver.Power, 15f, 22f, .45f),
            ("Handbrake flick at 25 m/s", Maneuver.Flick, 25f, 0f, .28f),
            ("Cornering handbrake snap", Maneuver.Snap, 25f, 68f, .16f)
        };

        private static readonly (Func<GroundHandlingProfile> Profile, string Name, GroundStabilityAssist Assist)[] Setups =
        {
            (GroundHandlingProfile.Current, "Current", GroundStabilityAssist.Low),
            (GroundHandlingProfile.Planted, "Planted", GroundStabilityAssist.Low),
            (GroundHandlingProfile.Planted, "Planted", GroundStabilityAssist.Off),
            (GroundHandlingProfile.Lively, "Lively", GroundStabilityAssist.Low)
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

            internal bool Stable => Speed >= 3f && Contacts >= 3 &&
                Mathf.Abs(Slip) <= StableSlipDegrees && Mathf.Abs(Yaw) <= StableYawDegreesPerSecond;
        }

        private sealed class Driver
        {
            internal const float ReactionSeconds = .2f;
            private const float StickTravelPerSecond = 6f;
            private readonly Queue<Motion> history = new();
            private float steer;

            internal Motion Observe(Motion actual, float dt)
            {
                history.Enqueue(actual);
                int delaySteps = Mathf.CeilToInt(ReactionSeconds / dt);
                return history.Count > delaySteps ? history.Dequeue() : default;
            }

            internal GroundInput Controls(float targetSteer, float pedal, bool handbrake, float dt)
            {
                steer = Mathf.MoveTowards(steer, Mathf.Clamp(targetSteer, -1f, 1f), StickTravelPerSecond * dt);
                return new GroundInput
                {
                    Steer = steer,
                    Throttle = Mathf.Clamp01(pedal),
                    Brake = Mathf.Clamp01(-pedal),
                    Handbrake = handbrake
                };
            }

            internal GroundInput Recover(Motion seen, float entrySpeed, float dt)
            {
                // Positive slip means the direction of travel is to the right of the nose.
                float targetSteer = (seen.Slip - .08f * seen.Yaw) / 30f;
                // Coast while sideways, then feed in light throttle or brake once aligned.
                float aligned = 1f - Mathf.InverseLerp(.75f, 7f, Mathf.Abs(seen.Slip) + .1f * Mathf.Abs(seen.Yaw));
                float pedal = aligned * Mathf.Clamp((entrySpeed * .85f - seen.Speed) * .15f, -.16f, .22f);
                return Controls(targetSteer, pedal, false, dt);
            }
        }

        private readonly Transform pad;
        private readonly GroundVerificationAsphalt asphalt;
        private readonly GroundTuning stockTuning = new();
        private GroundDriving car;
        private Driver driver;
        private Phase phase;
        private int setupIndex, scenarioIndex, recovered, unavailable;
        private float setupElapsed, cornerElapsed, slideElapsed, cornerSteer, peakSlip;
        private float? stableSince;
        private Motion entry;

        internal GroundSlideVerification(Transform root)
        {
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            pad = new GameObject("Slide test asphalt").transform;
            pad.SetParent(root, false);
            asphalt = new GroundVerificationAsphalt(pad.gameObject);
        }

        private string SetupName => $"{Setups[setupIndex].Name} / {Setups[setupIndex].Assist}";
        private string ScenarioName => Scenarios[scenarioIndex].Name;

        private void StartScenario()
        {
            var setup = Setups[setupIndex];
            car = (GroundDriving)GroundTimeTrial.CreateVehicle(pad, asphalt, false, null,
                profile: setup.Profile(), tuningOverride: stockTuning).Vehicle;
            car.StabilityAssist = setup.Assist;
            car.Reset(new Vector3(0f, .25f, 0f), Quaternion.identity);
            Physics.SyncTransforms();
            driver = new Driver();
            phase = Phase.Approach;
            setupElapsed = cornerElapsed = slideElapsed = peakSlip = 0f;
            cornerSteer = .10f;
            stableSince = null;
        }

        internal void Step(float dt)
        {
            if (setupIndex == Setups.Length)
                return;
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
            float pedal = .18f + .45f * (scenario.Speed - seen.Speed);
            bool atSpeed = Mathf.Abs(scenario.Speed - seen.Speed) <= .75f && seen.Contacts >= 3;

            if (phase == Phase.Approach && atSpeed)
            {
                if (scenario.Action == Maneuver.Flick)
                    BeginSlide(actual);
                else
                    phase = Phase.Corner;
            }

            if (phase == Phase.Corner)
            {
                float targetYaw = scenario.Speed / scenario.Radius;
                cornerSteer = Mathf.Clamp(cornerSteer + .65f * (targetYaw - seen.Yaw * Mathf.Deg2Rad) * dt, 0f, .65f);
                cornerElapsed += dt;
                if (cornerElapsed >= 4f && atSpeed && seen.Yaw >= .6f * targetYaw * Mathf.Rad2Deg)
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
                car.Step(driver.Controls(phase == Phase.Corner ? cornerSteer : 0f, pedal, false, dt), dt);
                setupElapsed += dt;
                return;
            }

            // Sample every step for the full window, including the disturbance and the reaction delay.
            peakSlip = Mathf.Max(peakSlip, Mathf.Abs(actual.Slip));
            if (phase == Phase.Disturb && slideElapsed >= Mathf.Max(Driver.ReactionSeconds, scenario.Pulse))
                phase = Phase.Recover;
            if (phase == Phase.Recover && actual.Stable)
                stableSince ??= slideElapsed;
            else
                stableSince = null;

            if (slideElapsed >= ObservationSeconds)
            {
                ReportResult();
                return;
            }

            GroundInput input = phase == Phase.Recover ? driver.Recover(seen, scenario.Speed, dt) :
                scenario.Action switch
                {
                    Maneuver.Power => driver.Controls(.85f * cornerSteer, 1f, false, dt),
                    Maneuver.Flick => driver.Controls(.95f, 0f, slideElapsed < scenario.Pulse, dt),
                    Maneuver.Snap => driver.Controls(cornerSteer, 0f, slideElapsed < scenario.Pulse, dt),
                    _ => driver.Controls(cornerSteer, 0f, false, dt)
                };
            car.Step(input, dt);
            slideElapsed += dt;
        }

        private void BeginSlide(Motion actual)
        {
            phase = Phase.Disturb;
            entry = actual;
        }

        private void ReportResult()
        {
            bool spun = peakSlip > 90f;
            bool stable = stableSince is float since && slideElapsed - since >= StableHoldSeconds;
            bool caught = stable && !spun;
            if (caught)
                recovered++;
            string outcome = spun ? "spun" : caught ? "caught" : "unsettled";
            string stableTime = stable ? FormattableString.Invariant($"{stableSince.Value:F2} s") :
                FormattableString.Invariant($"not within {ObservationSeconds:F0} s");
            Debug.Log(FormattableString.Invariant(
                $"GROUND SLIDE: {SetupName} / {ScenarioName}, {outcome}, peak slip {peakSlip:F1} deg, stable after {stableTime}, entry {entry.Speed:F1} m/s at {entry.Yaw:F1} deg/s yaw."));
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
            if (++scenarioIndex == Scenarios.Length)
            {
                Debug.Log($"GROUND SLIDE: {SetupName}, recovered {recovered} of {Scenarios.Length}.");
                scenarioIndex = recovered = 0;
                setupIndex++;
            }

            if (setupIndex == Setups.Length)
            {
                Debug.Log(unavailable == 0 ? "GROUND SLIDE: SMOKE PASS." :
                    $"GROUND SLIDE: SMOKE FAIL, {unavailable} scenarios could not run.");
                Time.timeScale = 1f;
                Application.Quit(unavailable == 0 ? 0 : 1);
            }
        }
    }
}
