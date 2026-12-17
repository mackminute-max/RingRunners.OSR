using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundRolloverVerification
    {
        private readonly struct Maneuver
        {
            internal readonly string Name;
            internal readonly float Station, Offset, Speed, CourseAngle, Duration, MaximumTilt;
            internal readonly bool ExpectImpact;

            internal Maneuver(string name, float station, float offset, float speed, float courseAngle,
                float duration, float maximumTilt, bool expectImpact = false)
            {
                Name = name;
                Station = station;
                Offset = offset;
                Speed = speed;
                CourseAngle = courseAngle;
                Duration = duration;
                MaximumTilt = maximumTilt;
                ExpectImpact = expectImpact;
            }
        }

        private static readonly Maneuver[] Maneuvers =
        {
            new("full-lock turn", 100f, 0f, 40f, 0f, .74f, 13f),
            new("emergency direction change", 140f, 0f, 34f, 0f, 1.05f, 10f),
            new("braking over the bank", 435f, -1.5f, 31f, 0f, .95f, 10f),
            new("handbrake onto gravel", 185f, 3.2f, 31f, 7f, .8f, 31f),
            new("oblique guardrail impact", 245f, 7.6f, 38f, 19f, 1.12f, 25f, true),
            new("outside rail on elevated bank", 690f, -7.4f, 39f, -23f, 1.12f, 26f, true),
            new("high-speed turn", 115f, 0f, 51f, 0f, .68f, 13f)
        };

        private readonly GroundDriving car;
        private readonly GroundCourse course;
        private int run;
        private float elapsed, station, tilt, impact, timeTo100;
        private bool failed;

        internal GroundRolloverVerification(GroundDriving car, GroundCourse course)
        {
            this.car = car;
            this.course = course;
            Reset();
        }

        private void Reset()
        {
            Maneuver test = Maneuvers[run];
            station = test.Station;
            elapsed = tilt = impact = 0f;
            GroundCourse.Frame frame = course.Sample(station);
            Quaternion rotation = frame.Rotation * Quaternion.Euler(0f, test.CourseAngle, 0f);
            car.Reset(frame.At(test.Offset, .25f), rotation, test.Speed);
            Physics.SyncTransforms();
        }

        internal void Step(float dt)
        {
            if (run == Maneuvers.Length)
            {
                StepStraight(dt);
                return;
            }
            if (run > Maneuvers.Length)
                return;

            Maneuver test = Maneuvers[run];
            station = course.StationNear(car.Body.position, station);
            Vector3 roadUp = course.Sample(station).Up;
            tilt = Mathf.Max(tilt, Vector3.Angle(car.Body.rotation * Vector3.up, roadUp));
            elapsed += dt;
            if (elapsed >= test.Duration)
            {
                bool passed = tilt <= test.MaximumTilt && (!test.ExpectImpact || impact >= 5f);
                failed |= !passed;
                Debug.Log($"COPPER RIDGE ROLL  {test.Name}: peak tilt {tilt:F1}°, impact {impact:F1} m/s, {(passed ? "pass" : "fail")}.");
                run++;
                if (run == Maneuvers.Length)
                {
                    Debug.Log($"COPPER RIDGE ROLL SMOKE {(failed ? "FAIL" : "PASS")}");
                    station = 12f;
                    elapsed = impact = 0f;
                    GroundCourse.Frame start = course.Sample(station);
                    car.Reset(start.At(0f, .25f), start.Rotation);
                    Physics.SyncTransforms();
                    return;
                }
                Reset();
            }

            GroundInput input = run switch
            {
                0 => new GroundInput { Steer = 1f, Throttle = .7f },
                1 => new GroundInput { Steer = elapsed < .39f ? 1f : -1f, Throttle = .42f },
                2 => new GroundInput { Steer = 1f, Brake = .83f },
                3 => new GroundInput { Steer = .6f, Handbrake = elapsed < .39f },
                6 => new GroundInput { Steer = -1f, Throttle = 1f },
                _ => new GroundInput { Throttle = .31f }
            };
            car.Step(input, dt);
        }

        private void StepStraight(float dt)
        {
            elapsed += dt;
            station = course.StationNear(car.Body.position, station);
            float kph = car.Speed * 3.6f;
            if (timeTo100 == 0f && kph >= 100f)
                timeTo100 = elapsed;
            if (station >= 275f || elapsed >= 18f)
            {
                bool passed = station >= 275f && timeTo100 > 0f && impact < 2f;
                Debug.Log($"COPPER RIDGE PACE SMOKE {(passed ? "PASS" : "FAIL")}: 0–100 km/h in {timeTo100:F2}s; " +
                    $"opening straight at station {station:F0} m in {elapsed:F2}s at {kph:F1} km/h.");
                run++;
                Application.Quit(failed || !passed ? 1 : 0);
                return;
            }

            Vector3 forward = car.Body.rotation * Vector3.forward;
            Vector3 target = course.Sample(station + 12f).Center - car.Body.position;
            float error = Vector3.SignedAngle(Vector3.ProjectOnPlane(forward, Vector3.up),
                Vector3.ProjectOnPlane(target, Vector3.up), Vector3.up);
            car.Step(new GroundInput { Throttle = 1f, Steer = Mathf.Clamp(error / 15f, -1f, 1f) }, dt);
        }

        internal void Contact(Collision collision) => impact = Mathf.Max(impact, collision.relativeVelocity.magnitude);
    }
}
