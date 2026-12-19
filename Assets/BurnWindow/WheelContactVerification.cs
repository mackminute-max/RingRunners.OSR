using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace BurnWindow
{
    // -wheel-contact-smoke: every Ground car and the bike drive a lap of every playable course (Kraken Grand Prix,
    // Ringward Dome, Dunehammer) with the AI guide, and the drawn tyres are measured against the ground under them
    // whenever the physics wheel is loaded: no visible gap (floating) and no visible sinking.
    internal sealed class WheelContactVerification
    {
        private const float FloatLimit = .015f;   // a loaded tyre's typical gap (95th percentile)
        private const float MeanLimit = .008f;    // the average gap either way
        private const float SinkLimit = .03f;     // deepest sinking on tarmac
        private const float OffroadSinkLimit = .05f;

        private static readonly (string Name, Func<GroundHandlingProfile> Profile)[] Vehicles =
        {
            ("V-720R Sports", GroundHandlingProfile.Club),
            ("V-990X Racing", GroundHandlingProfile.Racing),
            ("V-740R Offroad", GroundHandlingProfile.Offroad),
            (MotorcycleDriving.Name, null)
        };

        private static readonly (string Name, int Layout, float Pace, float Cap)[] Courses =
        {
            ("Kraken Grand Prix", GroundCourse.KrakenIndex, 200f, 150f),
            ("Ringward Dome", GroundCourse.RingwardDomeIndex, 200f, 150f),
            ("Dunehammer", GroundCourse.DunehammerIndex, 80f, 170f)
        };

        private readonly Transform root;
        private int vehicle, courseIndex, failures, rejoins;
        private GameObject lapRoot;
        private GroundCourse course;
        private IGroundVehicle car;
        private Transform[] wheels;
        private Renderer[] tyres;
        private TimedGates timing;
        private float station, elapsed, worstSink;
        private string worstAt = "";
        private readonly List<float> gaps = new();
        private readonly float[] leanGap = new float[3];
        private readonly int[] leanCount = new int[3];
        private Vector3 previous;
        private bool done;
        private readonly StringBuilder summary = new();

        internal WheelContactVerification(Transform root)
        {
            this.root = root;
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            // -wheel-contact-bike: only the bike's runs.
            if (TrialVerification.Has("-wheel-contact-bike"))
                vehicle = Vehicles.Length - 1;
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
            station = course.StationNear(car.Body.position, station);
            Measure();

            GroundCourse.Frame at = course.Sample(station);
            bool fallen = car is MotorcycleDriving bike && bike.Fallen;
            bool lost = Mathf.Abs(Vector3.Dot(car.Body.position - at.Center, at.Right)) > course.RoadHalf + 8f ||
                car.Body.position.y < at.Center.y - 4f || fallen || Vector3.Dot(car.Body.rotation * Vector3.up, Vector3.up) < .2f;
            if (lost)
            {
                rejoins++;
                GroundCourse.Frame back = course.Sample(station + 10f);
                car.Reset(back.At(0f, .3f), back.Rotation, 12f);
                Physics.SyncTransforms();
                previous = car.Body.position;
            }
            if (timing.Finished || elapsed > Courses[courseIndex].Cap)
            {
                Finish();
                return;
            }
            car.Step(GroundTimeTrial.Guide(course, car, station, car is MotorcycleDriving, Courses[courseIndex].Pace), dt);
        }

        private void Begin()
        {
            lapRoot = new GameObject("Wheel contact test");
            lapRoot.transform.SetParent(root, false);
            course = new GroundCourse(lapRoot.transform, Courses[courseIndex].Layout);
            timing = new TimedGates(course.TimingGates(1), 1, allowLapSkip: false, missRadius: course.MissRadius);
            bool useBike = Vehicles[vehicle].Profile == null;
            (IGroundVehicle created, Transform _, Transform[] models) = GroundTimeTrial.CreateVehicle(lapRoot.transform, course, useBike, _ => { },
                profile: useBike ? null : Vehicles[vehicle].Profile());
            car = created;
            car.Body.interpolation = RigidbodyInterpolation.None;
            wheels = models;
            tyres = new Renderer[models.Length];
            // The bike's wheels hang off its fork and swingarm, not under the hubs the physics drives.
            Transform[] tyreParts = useBike && car.Body.TryGetComponent(out MotorcycleRig rig)
                ? new[] { rig.FrontWheel, rig.RearWheel }
                : models;
            for (int i = 0; i < tyreParts.Length; i++)
                tyres[i] = WheelContact.FindTyre(tyreParts[i]);
            station = 8f;
            GroundCourse.Frame frame = course.Sample(station);
            car.Reset(frame.At(0f, .3f), frame.Rotation);
            Physics.SyncTransforms();
            previous = car.Body.position;
            elapsed = worstSink = 0f;
            worstAt = "";
            rejoins = 0;
            gaps.Clear();
            Array.Clear(leanGap, 0, 3);
            Array.Clear(leanCount, 0, 3);
        }

        private bool Grounded(int i) => car switch
        {
            GroundDriving driving => driving.WheelGrounded(i),
            MotorcycleDriving bike => i == 0 ? bike.FrontGrounded : bike.RearGrounded,
            _ => false
        };

        private void Measure()
        {
            if (elapsed < 1.5f)
                return;
            car.DrawWheels(wheels);
            for (int i = 0; i < tyres.Length; i++)
            {
                if (tyres[i] == null || !Grounded(i))
                    continue;
                float crown = car is MotorcycleDriving ? (i == 0 ? MotorcycleDriving.FrontCrown : MotorcycleDriving.RearCrown) : 0f;
                float gap = WheelContact.Gap(tyres[i], course, crown);
                if (float.IsNaN(gap))
                    continue;
                gaps.Add(gap);
                if (car is MotorcycleDriving leaning)
                {
                    int bin = Mathf.Abs(leaning.Lean) < 15f ? 0 : Mathf.Abs(leaning.Lean) < 35f ? 1 : 2;
                    leanGap[bin] += gap;
                    leanCount[bin]++;
                }
                if (-gap > worstSink)
                {
                    worstSink = -gap;
                    worstAt = FormattableString.Invariant($"wheel {i} at {station:F0} m");
                    if (car is MotorcycleDriving b && b.Body.TryGetComponent(out MotorcycleRig r))
                    {
                        Transform hub = i == 0 ? r.FrontHub : r.RearHub;
                        Vector3 c = tyres[i].bounds.center;
                        worstAt += FormattableString.Invariant(
                            $" [drop {(i == 0 ? b.FrontDrop : b.RearDrop):F3}, hub y {hub.localPosition.y:F3}, lean {b.Lean:F0}, pitch {b.Body.rotation.eulerAngles.x:F0}, tyre-hub {(c - hub.position).magnitude:F3}, speed {b.Speed:F0}]");
                    }
                }
            }
        }

        private string Bin(int i) => leanCount[i] > 0
            ? FormattableString.Invariant($"{leanGap[i] / leanCount[i] * 100f:F1} ({leanCount[i]})") : "-";

        private void Finish()
        {
            string label = $"{Vehicles[vehicle].Name} / {Courses[courseIndex].Name}";
            bool missing = Array.Exists(tyres, t => t == null);
            gaps.Sort();
            float mean = 0f;
            foreach (float g in gaps)
                mean += g;
            mean = gaps.Count > 0 ? mean / gaps.Count : float.NaN;
            float p95 = gaps.Count > 0 ? gaps[(int)(gaps.Count * .95f)] : float.NaN;
            float p50 = gaps.Count > 0 ? gaps[gaps.Count / 2] : float.NaN;
            float sinkLimit = Courses[courseIndex].Layout == GroundCourse.DunehammerIndex ? OffroadSinkLimit : SinkLimit;
            bool pass = !missing && gaps.Count > 200 && p95 < FloatLimit && Mathf.Abs(mean) < MeanLimit && worstSink < sinkLimit;
            string line = FormattableString.Invariant(
                $"{label}: {(pass ? "PASS" : "FAIL")} gap mean {mean * 100f:F2} cm, median {p50 * 100f:F2} cm, 95% {p95 * 100f:F2} cm, deepest sink {worstSink * 100f:F1} cm ({worstAt}), samples {gaps.Count}, lap {(timing.Finished ? "done" : "cut")} in {elapsed:F0} s, rejoins {rejoins}{(missing ? ", TYRE MESH NOT FOUND" : "")}");
            if (car is MotorcycleDriving)
                line += FormattableString.Invariant(
                    $"; mean gap by lean: under 15 deg {Bin(0)} cm, 15-35 deg {Bin(1)} cm, over 35 deg {Bin(2)} cm");
            Debug.Log("WHEEL CONTACT: " + line);
            summary.AppendLine(line);
            if (!pass)
                failures++;
            lapRoot.SetActive(false);
            UnityEngine.Object.Destroy(lapRoot);
            lapRoot = null;
            car = null;
            if (++courseIndex < Courses.Length)
                return;
            courseIndex = 0;
            if (++vehicle < Vehicles.Length)
                return;
            done = true;
            if (failures == 0)
                Debug.Log("WHEEL CONTACT SMOKE PASS.");
            else
                Debug.LogError($"WHEEL CONTACT SMOKE FAIL, {failures} of {Vehicles.Length * Courses.Length} runs.\n{summary}");
            Time.timeScale = 1f;
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
