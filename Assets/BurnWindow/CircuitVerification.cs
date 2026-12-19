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
        private const int RejoinLimit = 1, HitLimit = 2;

        private readonly Transform root;
        private readonly int[] circuits;
        private int circuit, failures;
        private bool riding, done, bikeOnly;
        private GameObject lapRoot;
        private GroundCourse course;
        private IGroundVehicle car;
        private TimedGates timing;
        private float station, elapsed, top, stuck;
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
            // -gp-circuit-bike: only the V-280R laps.
            bikeOnly = riding = TrialVerification.Has("-gp-circuit-bike");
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
            int missedBefore = timing.MissedGates;
            timing.Step(previous, car.Body.position, dt);
            if (timing.MissedGates > missedBefore)
            {
                GroundCourse.Frame gate = course.Sample(course.StationNear(car.Body.position, station));
                Debug.Log(FormattableString.Invariant(
                    $"CIRCUIT: {course.Title} missed gate {timing.NextPhysicalGate} at {station:F0} m, offset {Vector3.Dot(car.Body.position - gate.Center, gate.Right):F1} m, height {car.Body.position.y - gate.Center.y:F1} m, speed {car.Speed:F0} m/s"));
            }
            previous = car.Body.position;
            elapsed += dt;
            top = Mathf.Max(top, car.Body.linearVelocity.magnitude);
            station = course.StationNear(car.Body.position, station);
            GroundCourse.Frame at = course.Sample(station);
            bool fallen = car is MotorcycleDriving bike && bike.Fallen;
            bool lost = Mathf.Abs(Vector3.Dot(car.Body.position - at.Center, at.Right)) > course.RoadHalf + 6f ||
                car.Body.position.y < at.Center.y - 4f || fallen || Vector3.Dot(car.Body.rotation * Vector3.up, Vector3.up) < .2f;
            stuck = car.Speed < 2f && elapsed > 3f ? stuck + dt : 0f;
            if (lost || stuck > 4f)
            {
                rejoins++;
                Debug.Log(FormattableString.Invariant(
                    $"CIRCUIT: {course.Title} rejoin at {station:F0} m ({(stuck > 4f ? "stopped" : fallen ? "fell" : "left the road")}, offset {Vector3.Dot(car.Body.position - at.Center, at.Right):F1} m)"));
                stuck = 0f;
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
            timing = new TimedGates(course.TimingGates(1), 1, allowLapSkip: false, missRadius: course.MissRadius);
            // The car runs the player's default (arcade) handling with stock tuning, as GroundClassVerification's hot laps do.
            (IGroundVehicle created, Transform _, Transform[] _) = GroundTimeTrial.CreateVehicle(lapRoot.transform, course, riding, Contact,
                profile: riding ? null : GroundHandlingProfile.CreatePreset(GroundHandlingProfile.DefaultPreset, GroundHandlingProfile.Club()),
                tuningOverride: riding ? null : new GroundTuning());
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

        // Hard contacts with walls, barriers or kit pieces.
        private void Contact(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < 6f || timing == null)
                return;
            timing.AddCollision();
            GroundCourse.Frame frame = course.Sample(station);
            float offset = Vector3.Dot(car.Body.position - frame.Center, frame.Right);
            Debug.Log(FormattableString.Invariant(
                $"CIRCUIT: {course.Title} hit {collision.collider.name} at {station:F0} m, {collision.relativeVelocity.magnitude:F0} m/s, offset {offset:F1} m, speed {car.Speed:F0} m/s"));
        }

        private void Finish()
        {
            string label = $"{(riding ? "V-280R" : "V-720R")} / {course.Title}";
            if (timing.MissedGates > 0 || !timing.Finished)
                Debug.Log(FormattableString.Invariant(
                    $"CIRCUIT: {label} cut at {station:F0} m, speed {car.Speed:F1} m/s, next gate {timing.NextPhysicalGate}, missed {timing.MissedGates}"));
            bool pass = timing.Finished && rejoins <= RejoinLimit && timing.Collisions <= HitLimit && course.MissingKitAssets == 0;
            string line = FormattableString.Invariant(
                $"{label}: {(pass ? "PASS" : "FAIL")} lap {(timing.Finished ? $"{elapsed:F1} s" : "not finished")}, {course.Length:F0} m, average {course.Length / elapsed * 3.6f:F0} km/h, top {top * 3.6f:F0} km/h, rejoins {rejoins}, hits {timing.Collisions}, missing kit models {course.MissingKitAssets}");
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
            riding = bikeOnly;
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
