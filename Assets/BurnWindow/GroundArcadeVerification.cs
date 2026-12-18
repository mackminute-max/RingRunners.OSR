using System;
using UnityEngine;

namespace BurnWindow
{
    // AI driver checks for the arcade feel: full-stick turning, a slalom and a held drift.
    // It drives through the same stick, trigger and R1 inputs a player has.
    internal sealed class GroundArcadeVerification
    {
        private enum Kind { Turn, Slalom, Drift, Lap }

        // Speed is in m/s. Size is the slalom cone spacing in metres, the drift direction, or the course driven.
        private static readonly (string Name, Kind Test, float Speed, float Size)[] Tests =
        {
            ("Full stick at 8 m/s", Kind.Turn, 8f, 0f),
            ("Full stick at 30 m/s", Kind.Turn, 30f, 0f),
            ("Full stick at 60 m/s", Kind.Turn, 60f, 0f),
            ("Slalom, 16 m cones at 16 m/s", Kind.Slalom, 16f, 16f),
            ("Slalom, 25 m cones at 25 m/s", Kind.Slalom, 25f, 25f),
            ("Drift right from 30 m/s", Kind.Drift, 30f, 1f),
            ("Drift left from 40 m/s", Kind.Drift, 40f, -1f),
            ("Copper Ridge, slowest easy rival", Kind.Lap, 63f * .87f, 0f),
            ("Copper Ridge, lead rival", Kind.Lap, GroundRival.LeadArcadePace, 0f),
            ("Copper Ridge, lead hard rival", Kind.Lap, GroundRival.LeadArcadePace * 1.06f, 0f),
            ("Oval, 2 laps at lead rival pace", Kind.Lap, GroundRival.LeadArcadePace, 1f),
            ("Oval, 2 laps at hard rival pace", Kind.Lap, GroundRival.LeadArcadePace * 1.06f, 1f),
            ("Grand Prix, 2 laps at lead rival pace", Kind.Lap, GroundRival.LeadArcadePace, 2f),
            ("Grand Prix, 2 laps at hard rival pace", Kind.Lap, GroundRival.LeadArcadePace * 1.06f, 2f)
        };

        private const int Cones = 8;
        private const float SlalomOffset = 2f;
        private const float ConeClearance = 1.1f;

        private readonly Transform pad;
        private readonly GroundVerificationAsphalt asphalt;
        private readonly GroundTuning stockTuning = new();
        private GroundDriving car;
        private int test, failures, cone, cleared;
        private float elapsed, turned, driftSeconds, peakSlide, speedSum;
        private int speedSamples;
        private Vector3 previousHeading, previousPosition;
        private GroundCourse course;
        private TimedGates timing;
        private GameObject lapRoot;
        private float station;

        internal bool Done => test == Tests.Length;
        internal int Failures => failures;

        internal GroundArcadeVerification(Transform pad, GroundVerificationAsphalt asphalt)
        {
            this.pad = pad;
            this.asphalt = asphalt;
        }

        internal void Step(float dt)
        {
            if (Done)
                return;
            var current = Tests[test];
            if (current.Test == Kind.Lap)
            {
                StepLap(current.Speed, (int)current.Size, dt);
                return;
            }
            if (car == null)
                Start(current.Speed);

            Vector3 position = car.Body.position;
            Vector3 heading = Vector3.ProjectOnPlane(car.Body.rotation * Vector3.forward, Vector3.up).normalized;
            Vector3 travel = Vector3.ProjectOnPlane(car.Body.linearVelocity, Vector3.up);
            float speed = travel.magnitude;
            float slide = speed > 3f ? -Vector3.SignedAngle(heading, travel, Vector3.up) : 0f;
            elapsed += dt;
            // A short straight run lets the suspension settle before the test starts.
            float time = elapsed - .6f;
            float pedal = Mathf.Clamp(.2f + .8f * (current.Speed - speed), -1f, 1f);
            var input = new GroundInput { Throttle = Mathf.Max(0f, pedal), Brake = Mathf.Max(0f, -pedal) };

            if (time < 0f)
            {
                previousHeading = heading;
                car.Step(input, dt);
                return;
            }

            turned += Vector3.SignedAngle(previousHeading, heading, Vector3.up);
            previousHeading = heading;
            peakSlide = Mathf.Max(peakSlide, Mathf.Abs(slide));

            switch (current.Test)
            {
                case Kind.Turn:
                    input.Steer = 1f;
                    if (time >= 1f && time < 2f)
                    {
                        speedSum += car.Body.angularVelocity.y;
                        speedSamples++;
                    }
                    if (time >= 2f)
                    {
                        float yaw = speedSum / Mathf.Max(1, speedSamples);
                        float radius = speed / Mathf.Max(.01f, yaw);
                        float limit = current.Speed < 10f ? 7f : current.Speed < 40f ? 50f : 190f;
                        Report(radius <= limit && peakSlide < 20f && speed > current.Speed * .7f, FormattableString.Invariant(
                            $"turn radius {radius:F1} m (limit {limit:F0}), lateral {yaw * speed / 9.81f:F2} g, peak slip {peakSlide:F1} deg, speed {speed:F1} m/s"));
                        return;
                    }
                    break;

                case Kind.Slalom:
                    float spacing = current.Size;
                    float start = 45f;
                    float look = position.z + Mathf.Max(5f, speed * .3f);
                    float phase = (look - start) / spacing;
                    float aimX = look < start - spacing * .5f ? 0f : SlalomOffset * Mathf.Cos(Mathf.PI * phase);
                    Vector3 to = new Vector3(aimX - position.x, 0f, look - position.z);
                    input.Steer = Mathf.Clamp(Vector3.SignedAngle(heading, to, Vector3.up) / 16f, -1f, 1f);
                    if (position.z >= start + cone * spacing)
                    {
                        float side = cone % 2 == 0 ? 1f : -1f;
                        if (position.x * side >= ConeClearance)
                            cleared++;
                        cone++;
                    }
                    if (position.z >= start)
                    {
                        speedSum += speed;
                        speedSamples++;
                    }
                    if (cone == Cones || time > 25f)
                    {
                        float average = speedSum / Mathf.Max(1, speedSamples);
                        Report(cleared == Cones && average >= current.Speed * .9f && peakSlide < 20f, FormattableString.Invariant(
                            $"cleared {cleared} of {Cones} cones, average {average:F1} m/s, peak slip {peakSlide:F1} deg"));
                        return;
                    }
                    break;

                case Kind.Drift:
                    float direction = current.Size;
                    float held = slide * direction;
                    if (time < 2.6f)
                    {
                        input.Throttle = 1f;
                        input.Brake = 0f;
                        input.Handbrake = time < .4f;
                        input.Steer = direction * (time < .4f ? 1f : Mathf.Clamp(.6f + (25f - held) * .04f, -.3f, 1f));
                        if (held > 12f && held < 55f)
                            driftSeconds += dt;
                    }
                    else
                    {
                        // Straighten up and drive out.
                        input.Throttle = .5f;
                        input.Brake = 0f;
                        input.Steer = Mathf.Clamp(-slide / 30f, -1f, 1f);
                    }
                    if (time >= 4.1f)
                    {
                        Report(driftSeconds >= 1.4f && turned * direction >= 70f && peakSlide < 70f &&
                            !car.Drifting && Mathf.Abs(slide) < 8f && speed > current.Speed * .6f, FormattableString.Invariant(
                            $"held {driftSeconds:F2} s, turned {turned * direction:F0} deg, peak slip {peakSlide:F1} deg, exit slip {slide:F1} deg at {speed:F1} m/s"));
                        return;
                    }
                    break;
            }

            car.Step(input, dt);
        }

        // The route the rivals drive, at their speed: every gate, no hard hits, without leaving the course.
        private void StepLap(float pace, int layout, float dt)
        {
            if (car == null)
            {
                pad.gameObject.SetActive(false);
                lapRoot = new GameObject("Arcade test Copper Ridge");
                lapRoot.transform.SetParent(pad.parent, false);
                course = new GroundCourse(lapRoot.transform, layout);
                timing = new TimedGates(course.Gates, course.Closed ? 2 : 1, allowLapSkip: false,
                    missRadius: course.MissRadius);
                car = (GroundDriving)GroundTimeTrial.CreateVehicle(lapRoot.transform, course, false, LapContact,
                    profile: GroundHandlingProfile.Planted(), tuningOverride: stockTuning).Vehicle;
                station = 8f;
                GroundCourse.Frame start = course.Sample(station);
                car.Reset(start.At(0f, .25f), start.Rotation);
                Physics.SyncTransforms();
                previousPosition = car.Body.position;
                elapsed = speedSum = 0f;
            }
            else
                timing.Step(previousPosition, car.Body.position, dt);

            Vector3 position = car.Body.position;
            previousPosition = position;
            station = course.StationNear(position, station);
            GroundCourse.Frame frame = course.Sample(station);
            float offset = Mathf.Abs(Vector3.Dot(position - frame.Center, frame.Right));
            speedSum = Mathf.Max(speedSum, car.Speed);
            elapsed += dt;
            bool lost = offset > course.RoadHalf + 6.2f || position.y < frame.Center.y - 3f;
            if (timing.Finished || lost || timing.MissedGates > 0 || elapsed > 200f)
            {
                Report(timing.Finished && !lost && timing.MissedGates == 0 && timing.Collisions == 0, FormattableString.Invariant(
                    $"time {timing.Elapsed:F2} s, top {speedSum:F1} m/s, gate {timing.Next}, missed {timing.MissedGates}, hits {timing.Collisions}, off course {lost}"));
                lapRoot.SetActive(false);
                UnityEngine.Object.Destroy(lapRoot);
                return;
            }
            car.Step(GroundTimeTrial.Guide(course, car, station, false, pace, 0f, pace / GroundRival.LeadArcadePace), dt);
        }

        private void LapContact(Collision collision)
        {
            if (collision.relativeVelocity.magnitude >= 6f)
                timing.AddCollision();
        }

        private void Start(float speed)
        {
            car = (GroundDriving)GroundTimeTrial.CreateVehicle(pad, asphalt, false, null,
                profile: GroundHandlingProfile.Planted(), tuningOverride: stockTuning).Vehicle;
            car.Reset(new Vector3(0f, .25f, 0f), Quaternion.identity, speed);
            Physics.SyncTransforms();
            elapsed = turned = driftSeconds = peakSlide = speedSum = 0f;
            speedSamples = cone = cleared = 0;
        }

        private void Report(bool passed, string detail)
        {
            string line = $"GROUND ARCADE: {Tests[test].Name}, {detail}, {(passed ? "PASS" : "FAIL")}";
            if (passed)
                Debug.Log(line);
            else
            {
                failures++;
                Debug.LogError(line);
            }
            car.Body.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(car.Body.gameObject);
            car = null;
            test++;
        }
    }
}
