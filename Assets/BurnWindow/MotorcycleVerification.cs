using UnityEngine;

namespace BurnWindow
{
    internal sealed class MotorcycleVerification
    {
        private readonly MotorcycleDriving bike;
        private readonly GroundCourse course;
        private int stage;
        private float station, elapsed, to100, uprightSpeed, maxLean, impact;
        private bool gravel, failed;
        private readonly float originalLowTurning, originalHighTurning;
        private Quaternion startRotation;
        private float lowerHeading, lowerLean;
        private const int FinalStage = 12;
        private float stockLowHeading;
        private readonly float originalResponse;
        private float stockTravelTurn, maxLaneError, minimumCornerSpeed;

        internal MotorcycleVerification(MotorcycleDriving bike, GroundCourse course)
        {
            this.bike = bike;
            this.course = course;
            originalLowTurning = DevPanel.Settings.MotorcycleHandling.Get(GroundChannel.LowSpeedTurning);
            originalHighTurning = DevPanel.Settings.MotorcycleHandling.Get(GroundChannel.HighSpeedTurning);
            originalResponse = DevPanel.Settings.MotorcycleHandling.Get(GroundChannel.Response);
            Reset();
        }

        private void Reset()
        {
            elapsed = to100 = maxLean = impact = maxLaneError = 0f;
            minimumCornerSpeed = float.PositiveInfinity;
            gravel = false;
            (float at, float lane, float yaw, float speed) = stage switch
            {
                2 => (1240f, 0f, 0f, 30f),
                3 => (108f, 4.7f, 5f, 21f),
                4 => (250f, 7.1f, 52f, 35f),
                5 or 6 or 10 or 12 => (95f, 0f, 0f, 20f),
                7 or 8 or 11 => (95f, -2.4f, 0f, 42f),
                9 => (940f, 0f, 0f, 37f),
                _ => (12f, 0f, 0f, 0f)
            };
            station = at;
            GroundCourse.Frame frame = course.Sample(at);
            if (stage >= 5)
            {
                GroundTuning tuning = DevPanel.Settings.MotorcycleHandling;
                float low = stage switch
                {
                    5 => GroundTuning.Min(GroundChannel.LowSpeedTurning),
                    11 or 12 => GroundTuning.Max(GroundChannel.LowSpeedTurning),
                    _ => 1f
                };
                tuning.Set(GroundChannel.LowSpeedTurning, low);
                tuning.Set(GroundChannel.HighSpeedTurning, stage is 8 or 10 ? GroundTuning.Max(GroundChannel.HighSpeedTurning) : 1f);
                tuning.Set(GroundChannel.Response, stage == 8 ? GroundTuning.Max(GroundChannel.Response) : 1f);
            }
            startRotation = frame.Rotation * Quaternion.Euler(0f, yaw, 0f);
            bike.Reset(frame.At(lane, .27f), startRotation, speed);
            Physics.SyncTransforms();
        }

        internal void Step(float dt)
        {
            if (stage > FinalStage)
                return;

            elapsed += dt;
            station = course.StationNear(bike.Body.position, station);
            maxLean = Mathf.Max(maxLean, Mathf.Abs(bike.Lean));
            gravel |= bike.OnGravel;
            if (stage < 2)
            {
                Straight(dt);
                return;
            }

            switch (stage)
            {
                case 2:
                    if (elapsed >= 1.17f)
                        Complete(!bike.Fallen && bike.Speed < 24f && bike.Contacts > 0,
                            $"linked downhill braking from 30 to {bike.Speed:F1} m/s, lean {maxLean:F0}°");
                    else
                        bike.Step(new GroundInput { Brake = .88f, RiderWeight = -.65f, Steer = FollowRoad() }, dt);
                    break;
                case 3:
                    if (elapsed >= 1.25f)
                        Complete(gravel && !bike.Fallen && bike.Contacts == 2,
                            $"gravel transition, lean {maxLean:F0}°, both tires tracked");
                    else
                        bike.Step(new GroundInput { Steer = elapsed < .79f ? 0f : -.52f, Throttle = .14f }, dt);
                    break;
                case 4:
                    if (bike.Fallen || elapsed >= 1.15f)
                        Complete(bike.Fallen, $"heavy oblique guardrail hit at {impact:F1} m/s, fallen={bike.Fallen}");
                    else
                        bike.Step(default, dt);
                    break;
                case 5 or 6 or 10 or 12:
                    CompareTurning(dt);
                    break;
                case 7 or 8 or 11:
                    CompareHighSpeedTurning(dt);
                    break;
                case 9:
                    RunSweeper(dt);
                    break;
            }
        }

        private void CompareTurning(float dt)
        {
            if (elapsed < 1.05f)
            {
                bike.Step(new GroundInput { Steer = .48f, Throttle = .20f }, dt);
                return;
            }

            Vector3 initial = Vector3.ProjectOnPlane(startRotation * Vector3.forward, Vector3.up);
            Vector3 current = Vector3.ProjectOnPlane(bike.Body.rotation * Vector3.forward, Vector3.up);
            float heading = Vector3.SignedAngle(initial, current, Vector3.up);
            if (stage == 5)
            {
                lowerHeading = heading;
                lowerLean = maxLean;
                Complete(!bike.Fallen && heading > 3f, $"softer turn {heading:F1}° at {maxLean:F1}° peak lean");
            }
            else if (stage == 6)
            {
                stockLowHeading = heading;
                Complete(!bike.Fallen && heading > lowerHeading + 1.25f && Mathf.Abs(maxLean - lowerLean) < 4f,
                    $"stock low-speed turn {heading:F1}° at {maxLean:F1}° peak lean");
            }
            else if (stage == 10)
                Complete(!bike.Fallen && Mathf.Abs(heading - stockLowHeading) < .10f,
                    $"low-speed turn with high-speed slider maxed {heading:F1}° versus {stockLowHeading:F1}° stock");
            else
                Complete(!bike.Fallen && heading > stockLowHeading + 1.25f,
                    $"maximum low-speed turn {heading:F1}° versus {stockLowHeading:F1}° stock");
        }

        private void CompareHighSpeedTurning(float dt)
        {
            if (elapsed < 1.05f)
            {
                bike.Step(new GroundInput { Steer = .66f, Throttle = .55f }, dt);
                return;
            }

            Vector3 initial = Vector3.ProjectOnPlane(startRotation * Vector3.forward, Vector3.up);
            Vector3 travel = Vector3.ProjectOnPlane(bike.Body.linearVelocity, Vector3.up);
            float turn = Vector3.SignedAngle(initial, travel, Vector3.up);
            if (stage == 7)
                stockTravelTurn = turn;
            if (stage == 11)
            {
                Complete(!bike.Fallen && !gravel && Mathf.Abs(turn - stockTravelTurn) < .10f,
                    $"high-speed turn with low-speed slider maxed {turn:F1}° versus {stockTravelTurn:F1}° stock");
                return;
            }

            bool passes = !bike.Fallen && !gravel && bike.Speed >= 40f &&
                (stage == 7 ? turn >= 10f : turn >= stockTravelTurn * 1.20f);
            Complete(passes, $"{(stage == 7 ? "stock" : "maximum high-speed settings")} powered turn from 151 km/h, " +
                $"travel direction changed {turn:F1}°, peak lean {maxLean:F1}°, exit {bike.Speed * 3.6f:F0} km/h");
        }

        private void RunSweeper(float dt)
        {
            GroundCourse.Frame frame = course.Sample(station);
            float lane = Mathf.Abs(Vector3.Dot(bike.Body.position - frame.Center, frame.Right));
            maxLaneError = Mathf.Max(maxLaneError, lane);
            minimumCornerSpeed = Mathf.Min(minimumCornerSpeed, bike.Speed);
            if (station >= 1025f || elapsed >= 3.4f || bike.Fallen)
            {
                Complete(!bike.Fallen && !gravel && station >= 1025f && maxLaneError < 2.9f && minimumCornerSpeed > 33f,
                    $"downhill sweeper without braking, {minimumCornerSpeed * 3.6f:F0} km/h minimum, " +
                    $"largest lane error {maxLaneError:F1} m, station {station:F0} m");
                return;
            }

            Vector3 direction = Vector3.ProjectOnPlane(bike.Body.linearVelocity, Vector3.up);
            Vector3 target = Vector3.ProjectOnPlane(course.Sample(station + 33f).Center - bike.Body.position, Vector3.up);
            float error = Vector3.SignedAngle(direction, target, Vector3.up);
            bike.Step(new GroundInput { Steer = Mathf.Clamp(error / 8f, -1f, 1f), Throttle = .28f }, dt);
        }

        private void Straight(float dt)
        {
            float kph = bike.Speed * 3.6f;
            if (to100 == 0f && kph >= 100f)
                to100 = elapsed;

            if (station >= 275f || elapsed >= 19f || bike.Fallen)
            {
                bool success = station >= 275f && to100 > 0f && !bike.Fallen;
                if (stage == 0)
                    uprightSpeed = kph;
                else
                    success &= kph > uprightSpeed + 2f;
                Complete(success, $"{(stage == 0 ? "upright" : "tucked")} launch 0–100 km/h in {to100:F2}s, {kph:F1} km/h at station {station:F0} m");
                return;
            }

            bike.Step(new GroundInput { Throttle = 1f, RiderWeight = stage == 1 ? 1f : 0f, Steer = FollowRoad() }, dt);
        }

        private float FollowRoad()
        {
            Vector3 target = course.Sample(station + 17f).Center - bike.Body.position;
            Vector3 forward = bike.Body.rotation * Vector3.forward;
            float error = Vector3.SignedAngle(Vector3.ProjectOnPlane(forward, Vector3.up),
                Vector3.ProjectOnPlane(target, Vector3.up), Vector3.up);
            return Mathf.Clamp(error / 12f, -1f, 1f);
        }

        internal void Contact(Collision collision)
        {
            impact = Mathf.Max(impact, collision.relativeVelocity.magnitude);
            bike.Hit(collision);
        }

        private void Complete(bool passed, string message)
        {
            Debug.Log($"COPPER RIDGE MOTORCYCLE {(passed ? "PASS" : "FAIL")}  {message}.");
            failed |= !passed;
            stage++;
            if (stage <= FinalStage)
                Reset();
            else
            {
                GroundTuning tuning = DevPanel.Settings.MotorcycleHandling;
                tuning.Set(GroundChannel.LowSpeedTurning, originalLowTurning);
                tuning.Set(GroundChannel.HighSpeedTurning, originalHighTurning);
                tuning.Set(GroundChannel.Response, originalResponse);
                Debug.Log($"COPPER RIDGE MOTORCYCLE DYNAMICS SMOKE {(failed ? "FAIL" : "PASS")}");
                Application.Quit(failed ? 1 : 0);
            }
        }
    }
}
