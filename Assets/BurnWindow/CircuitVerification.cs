using System;
using System.Text;
using UnityEngine;

namespace BurnWindow
{
    // -gp-circuits-smoke: the AI guide drives a timed lap of each traced Grand Prix circuit (Ligeia Strand, Punga Ring, Xanadu Hall,
    // Hotei Foundry, Sotra Bore, Menrva Deep) in the V-720R and on the V-280R. Each lap must finish without leaving the road,
    // and every trackside and enclosed kit model must load. -gp-circuit-only <index> runs one circuit; add -dome-shots for review
    // captures of each venue.
    internal sealed class CircuitVerification
    {
        private const float Pace = 200f, Cap = 240f;
        private const int RejoinLimit = 1;

        private readonly Transform root;
        private readonly int[] circuits;
        private int circuit, failures;
        private bool riding, done;
        private GameObject lapRoot;
        private GroundCourse course;
        private IGroundVehicle car;
        private TimedGates timing;
        private float station, elapsed, top;
        private int rejoins;
        private Vector3 previous;
        private readonly StringBuilder summary = new();

        internal CircuitVerification(Transform root)
        {
            this.root = root;
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            circuits = GroundCourse.TracedIndices;
            int only = Array.IndexOf(TrialVerification.Arguments, "-gp-circuit-only");
            if (only >= 0 && only + 1 < TrialVerification.Arguments.Length && int.TryParse(TrialVerification.Arguments[only + 1], out int index))
                circuits = new[] { index };
        }

        internal void Step(float dt)
        {
            if (done)
                return;
            if (car == null)
            {
                Begin();
                return;
            }
            timing.Step(previous, car.Body.position, dt);
            previous = car.Body.position;
            elapsed += dt;
            top = Mathf.Max(top, car.Body.linearVelocity.magnitude);
            station = course.StationNear(car.Body.position, station);
            GroundCourse.Frame at = course.Sample(station);
            bool fallen = car is MotorcycleDriving bike && bike.Fallen;
            bool lost = Mathf.Abs(Vector3.Dot(car.Body.position - at.Center, at.Right)) > course.RoadHalf + 6f ||
                car.Body.position.y < at.Center.y - 4f || fallen || Vector3.Dot(car.Body.rotation * Vector3.up, Vector3.up) < .2f;
            if (lost)
            {
                rejoins++;
                Debug.Log(FormattableString.Invariant($"CIRCUIT: {course.Title} rejoin at {station:F0} m"));
                GroundCourse.Frame back = course.Sample(station + 10f);
                car.Reset(back.At(0f, .3f), back.Rotation, 12f);
                Physics.SyncTransforms();
                previous = car.Body.position;
            }
            if (timing.Finished || elapsed > Cap)
            {
                Finish();
                return;
            }
            car.Step(GroundTimeTrial.Guide(course, car, station, riding, Pace), dt);
        }

        private void Begin()
        {
            lapRoot = new GameObject("Circuit test");
            lapRoot.transform.SetParent(root, false);
            course = new GroundCourse(lapRoot.transform, circuits[circuit]);
            timing = new TimedGates(course.Gates, 1, allowLapSkip: false, missRadius: course.MissRadius);
            (IGroundVehicle created, Transform _, Transform[] _) = GroundTimeTrial.CreateVehicle(lapRoot.transform, course, riding, _ => { },
                profile: riding ? null : GroundHandlingProfile.Club());
            car = created;
            car.Body.interpolation = RigidbodyInterpolation.None;
            station = 8f;
            GroundCourse.Frame frame = course.Sample(station);
            car.Reset(frame.At(0f, .3f), frame.Rotation);
            Physics.SyncTransforms();
            previous = car.Body.position;
            elapsed = top = 0f;
            rejoins = 0;
        }

        private void Finish()
        {
            string label = $"{(riding ? "V-280R" : "V-720R")} / {course.Title}";
            bool pass = timing.Finished && rejoins <= RejoinLimit && course.MissingKitAssets == 0;
            string line = FormattableString.Invariant(
                $"{label}: {(pass ? "PASS" : "FAIL")} lap {(timing.Finished ? $"{elapsed:F1} s" : "not finished")}, {course.Length:F0} m, average {course.Length / elapsed * 3.6f:F0} km/h, top {top * 3.6f:F0} km/h, rejoins {rejoins}, missing kit models {course.MissingKitAssets}");
            Debug.Log("CIRCUIT: " + line);
            summary.AppendLine(line);
            if (!pass)
                failures++;
            lapRoot.SetActive(false);
            UnityEngine.Object.Destroy(lapRoot);
            lapRoot = null;
            car = null;
            if (!riding)
            {
                riding = true;
                return;
            }
            riding = false;
            if (++circuit < circuits.Length)
                return;
            done = true;
            if (failures == 0)
                Debug.Log("CIRCUIT SMOKE PASS.\n" + summary);
            else
                Debug.LogError($"CIRCUIT SMOKE FAIL, {failures} of {circuits.Length * 2} laps.\n{summary}");
            Time.timeScale = 1f;
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
