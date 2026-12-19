using System;
using System.Text;
using UnityEngine;

namespace BurnWindow
{
    // AI rider test of the arcade motorcycle with the handling players get (stock tuning, Earth gravity):
    // acceleration and top speed, braking, a tight low-speed slalom, steering response at speed, and flat-out
    // hot laps on Kraken Grand Prix, Ringward Dome and Copper Ridge. On the Grand Prix it records the speed
    // through the tightest corners, which the bike should carry like a racing motorcycle, and compares the lap
    // with the V-720R Sports car's.
    internal sealed class MotorcycleArcadeVerification
    {
        // GROUND CLASS hot laps of the V-720R Sports car (arcade preset), Grand Prix / Ringward / Copper Ridge.
        private const float SportsGrandPrixLap = 65.36f;
        private const float HotLapPace = 200f;
        private const float BrakeFrom = 160f / 3.6f;

        private enum Kind { Acceleration, Braking, Slalom, Steering, Lap }

        private static readonly (string Name, Kind Test, int Layout, float A, float B)[] Tests =
        {
            ("Full throttle", Kind.Acceleration, 0, 0f, 0f),
            ("Braking from 160 km/h", Kind.Braking, 0, 0f, 0f),
            // Cones 12 m apart with a 1.5 m swing either side at 40 km/h; then 20 m apart at 80 km/h.
            ("Slalom, 12 m cones at 40 km/h", Kind.Slalom, 0, 12f, 40f / 3.6f),
            ("Slalom, 20 m cones at 80 km/h", Kind.Slalom, 0, 20f, 80f / 3.6f),
            ("Full stick at 30 m/s", Kind.Steering, 0, 30f, 0f),
            ("Full stick at 70 m/s", Kind.Steering, 0, 70f, 0f),
            ("Hot lap, Grand Prix", Kind.Lap, 2, 0f, 0f),
            ("Hot lap, Ringward Dome (banked)", Kind.Lap, GroundCourse.RingwardDomeIndex, 0f, 0f),
            ("Hot lap, Copper Ridge", Kind.Lap, GroundCourse.CopperRidgeIndex, 0f, 0f)
        };

        private readonly Transform root;
        private readonly Transform pad;
        private readonly GroundVerificationAsphalt asphalt;
        private MotorcycleDriving bike;
        private GameObject lapRoot;
        private GroundCourse course;
        private TimedGates timing;
        private int test, failures;
        private float elapsed, station, peak, low, errorSum, worstError, yawSum, maxLean;
        private int samples, crossed;
        private Vector3 previousPosition, start;
        private bool done, braking;
        private float[] corners;
        private float[] cornerSpeeds;
        private readonly float[] yawTrace = new float[600];

        // Results for the closing checks.
        private float zeroTo100 = float.NaN, zeroTo200 = float.NaN, topSpeed, brakeDistance, steerResponse, steerLateral, fastResponse, fastYaw;
        private float grandPrixLap = float.PositiveInfinity, grandPrixCornerSpeed;
        private readonly float[] slalomError = new float[2], slalomSpeed = new float[2];
        private int slalomIndex;

        internal MotorcycleArcadeVerification(Transform root)
        {
            this.root = root;
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            pad = new GameObject("Bike test asphalt").transform;
            pad.SetParent(root, false);
            asphalt = new GroundVerificationAsphalt(pad.gameObject);
        }

        private string Label => $"{MotorcycleDriving.Name} / {Tests[test].Name}";

        internal void Step(float dt)
        {
            if (done)
                return;
            switch (Tests[test].Test)
            {
                case Kind.Acceleration: StepAcceleration(dt); break;
                case Kind.Braking: StepBraking(dt); break;
                case Kind.Slalom: StepSlalom(dt); break;
                case Kind.Steering: StepSteering(dt); break;
                case Kind.Lap: StepLap(dt); break;
            }
        }

        private void StartPad(float speed)
        {
            pad.gameObject.SetActive(true);
            bike = (MotorcycleDriving)GroundTimeTrial.CreateVehicle(pad, asphalt, true, null).Vehicle;
            bike.Reset(new Vector3(0f, .26f, -1400f), Quaternion.identity, speed);
            Physics.SyncTransforms();
            start = bike.Body.position;
            elapsed = peak = yawSum = errorSum = worstError = maxLean = 0f;
            low = float.PositiveInfinity;
            samples = crossed = 0;
            braking = false;
        }

        private void StepAcceleration(float dt)
        {
            if (bike == null)
            {
                StartPad(0f);
                return;
            }
            elapsed += dt;
            float speed = bike.Speed;
            if (float.IsNaN(zeroTo100) && speed >= 100f / 3.6f) zeroTo100 = elapsed;
            if (float.IsNaN(zeroTo200) && speed >= 200f / 3.6f) zeroTo200 = elapsed;
            peak = Mathf.Max(peak, speed);
            bike.Step(new GroundInput { Throttle = 1f, RiderWeight = speed > 13f ? 1f : 0f }, dt);
            if (elapsed < 40f && !bike.Fallen)
                return;
            topSpeed = peak;
            Report(!bike.Fallen && !float.IsNaN(zeroTo200), FormattableString.Invariant(
                $"0-100 {zeroTo100:F2} s, 0-200 {zeroTo200:F2} s, top {peak * 3.6f:F0} km/h"));
        }

        private void StepBraking(float dt)
        {
            if (bike == null)
            {
                StartPad(BrakeFrom);
                return;
            }
            elapsed += dt;
            bike.Step(new GroundInput { Brake = 1f }, dt);
            if (bike.Speed > .5f && elapsed < 15f && !bike.Fallen)
                return;
            brakeDistance = Vector3.Distance(start, bike.Body.position);
            Report(!bike.Fallen && bike.Speed <= .5f, FormattableString.Invariant(
                $"{brakeDistance:F1} m in {elapsed:F2} s, fallen {bike.Fallen}, {bike.Speed:F2} m/s, lean {bike.Lean:F0} deg, pitch {bike.Body.rotation.eulerAngles.x:F0} deg"));
        }

        // Rides a sine line through the cones (x = 2 sin(pi z / spacing)) with the same pure-pursuit steering
        // as the AI rider, holding the entry speed.
        private void StepSlalom(float dt)
        {
            float spacing = Tests[test].A, target = Tests[test].B;
            const float swing = 1.5f;
            if (bike == null)
            {
                StartPad(target);
                bike.Reset(new Vector3(0f, .26f, -1400f), Quaternion.identity, target);
                return;
            }
            elapsed += dt;
            Vector3 position = bike.Body.position;
            float z = position.z - start.z;
            float lineX(float at) => at < 2f * spacing ? 0f : swing * Mathf.Sin(Mathf.PI * (at - 2f * spacing) / spacing);
            float error = Mathf.Abs(position.x - lineX(z));
            if (z > 2f * spacing)
            {
                errorSum += error * error;
                samples++;
                worstError = Mathf.Max(worstError, error);
                low = Mathf.Min(low, bike.Speed);
                maxLean = Mathf.Max(maxLean, Mathf.Abs(bike.Lean));
            }

            float look = Mathf.Max(4f, bike.Speed * .32f);
            Vector3 aim = new(lineX(z + look), position.y, start.z + z + look);
            bike.Step(MotorcycleDriving.Follow(bike, aim, target), dt);
            float distance = 2f * spacing + 10f * spacing;
            if (z < distance && elapsed < 30f && !bike.Fallen)
                return;
            float rms = samples > 0 ? Mathf.Sqrt(errorSum / samples) : float.PositiveInfinity;
            slalomError[slalomIndex] = rms;
            slalomSpeed[slalomIndex++] = low;
            Report(!bike.Fallen && z >= distance && rms < .6f && worstError < 1.4f && low > target * .85f,
                FormattableString.Invariant(
                    $"10 cones, line error {rms:F2} m rms / {worstError:F2} m worst, slowest {low * 3.6f:F0} km/h, lean {maxLean:F0} deg"));
        }

        private void StepSteering(float dt)
        {
            if (bike == null)
            {
                StartPad(Tests[test].A);
                return;
            }
            elapsed += dt;
            Vector3 up = Vector3.up;
            float yaw = Vector3.Dot(bike.Body.angularVelocity, up);
            int index = Mathf.Min(yawTrace.Length - 1, Mathf.FloorToInt(elapsed / .01f));
            yawTrace[index] = Mathf.Abs(yaw);
            maxLean = Mathf.Max(maxLean, Mathf.Abs(bike.Lean));
            bike.Step(new GroundInput { Steer = 1f, Throttle = Mathf.Clamp01((Tests[test].A - bike.Speed) * .5f + .3f) }, dt);
            if (elapsed < 4f && !bike.Fallen)
                return;
            float steady = 0f;
            for (int i = 250; i < 400; i++)
                steady += yawTrace[i] / 150f;
            float response = 4f;
            for (int i = 0; i < 400; i++)
                if (yawTrace[i] >= steady * .9f)
                {
                    response = i * .01f;
                    break;
                }
            float lateralG = steady * bike.Speed / 9.81f;
            if (Tests[test].A < 50f)
            {
                steerResponse = response;
                steerLateral = lateralG;
            }
            else
            {
                fastResponse = response;
                fastYaw = steady * Mathf.Rad2Deg;
            }
            Report(!bike.Fallen, FormattableString.Invariant(
                $"90% yaw in {response:F2} s, {steady * Mathf.Rad2Deg:F0} deg/s, {lateralG:F2} g, lean {maxLean:F0} deg"));
        }

        private void StepLap(float dt)
        {
            if (bike == null)
            {
                pad.gameObject.SetActive(false);
                lapRoot = new GameObject("Bike test lap");
                lapRoot.transform.SetParent(root, false);
                course = new GroundCourse(lapRoot.transform, Tests[test].Layout);
                timing = new TimedGates(course.Gates, 1, allowLapSkip: false, missRadius: course.MissRadius);
                bike = (MotorcycleDriving)GroundTimeTrial.CreateVehicle(lapRoot.transform, course, true, LapContact).Vehicle;
                station = 8f;
                GroundCourse.Frame frame = course.Sample(station);
                bike.Reset(frame.At(0f, .26f), frame.Rotation);
                Physics.SyncTransforms();
                previousPosition = bike.Body.position;
                elapsed = peak = maxLean = 0f;
                corners = TightestCorners(course, 4);
                cornerSpeeds = new float[corners.Length];
                for (int i = 0; i < cornerSpeeds.Length; i++)
                    cornerSpeeds[i] = float.PositiveInfinity;
                return;
            }
            timing.Step(previousPosition, bike.Body.position, dt);
            Vector3 position = bike.Body.position;
            previousPosition = position;
            float before = station;
            station = course.StationNear(position, station);
            GroundCourse.Frame at = course.Sample(station);
            float offset = Mathf.Abs(Vector3.Dot(position - at.Center, at.Right));
            peak = Mathf.Max(peak, bike.Speed);
            maxLean = Mathf.Max(maxLean, Mathf.Abs(bike.Lean));
            elapsed += dt;
            for (int i = 0; i < corners.Length; i++)
                if (elapsed > 3f && Mathf.Abs(Mathf.DeltaAngle(station / course.Length * 360f, corners[i] / course.Length * 360f)) <
                    40f / course.Length * 360f)
                    cornerSpeeds[i] = Mathf.Min(cornerSpeeds[i], bike.Speed);

            bool lost = offset > course.RoadHalf + 6.2f || position.y < at.Center.y - 3f || bike.Fallen;
            if (timing.Finished || lost || timing.MissedGates > 0 || elapsed > 240f)
            {
                bool clean = timing.Finished && !lost && timing.MissedGates == 0 && timing.Collisions == 0;
                var corner = new StringBuilder();
                float sum = 0f;
                for (int i = 0; i < corners.Length; i++)
                {
                    corner.Append(FormattableString.Invariant($" {corners[i]:F0} m {cornerSpeeds[i] * 3.6f:F0} km/h;"));
                    sum += cornerSpeeds[i];
                }
                if (Tests[test].Layout == 2)
                {
                    grandPrixLap = clean ? timing.Elapsed : float.PositiveInfinity;
                    grandPrixCornerSpeed = sum / corners.Length;
                }
                lapRoot.SetActive(false);
                UnityEngine.Object.Destroy(lapRoot);
                lapRoot = null;
                Report(clean, FormattableString.Invariant(
                    $"time {timing.Elapsed:F2} s, top {peak * 3.6f:F0} km/h, lean {maxLean:F0} deg, missed {timing.MissedGates}, hits {timing.Collisions}, fallen {bike.Fallen}, off course {lost}; tightest corners:{corner}"),
                    destroyBike: false);
                return;
            }
            bike.Step(GroundTimeTrial.Guide(course, bike, station, true, HotLapPace), dt);
            if (Shots && Tests[test].Layout == 2)
            {
                bike.DrawWheels(System.Array.Empty<Transform>());
                if (shot == 0 && elapsed > 1.5f) Capture("launch");
                else if (shot == 1 && Mathf.Abs(bike.Lean) > 45f) Capture("lean");
                else if (shot == 2 && bike.Speed > 70f) Capture("flat-out");
                else if (shot == 3 && elapsed > 20f && Mathf.Abs(bike.Lean) > 40f) Capture("corner");
            }
        }

        // -bike-shots: review pictures of the bike on the Grand Prix hot lap (needs graphics).
        private static bool Shots => TrialVerification.Has("-bike-shots");
        private int shot;

        private void Capture(string name)
        {
            shot++;
            Transform body = bike.Body.transform;
            Vector3 heading = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            Vector3 centre = body.position + Vector3.up * .5f;
            var views = new (string View, Vector3 Eye)[]
            {
                ("chase", centre - heading * 5.3f + Vector3.up * 1f),
                ("front", centre + heading * 3.2f + right * 1.6f + Vector3.up * .2f),
                ("side", centre + right * 3.4f + heading * .3f),
            };
            var target = new RenderTexture(1600, 900, 24);
            var host = new GameObject("Bike review camera", typeof(Camera));
            Camera camera = host.GetComponent<Camera>();
            camera.CopyFrom(course.Camera);
            camera.targetTexture = target;
            camera.fieldOfView = 50f;
            var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            foreach (var view in views)
            {
                host.transform.SetPositionAndRotation(view.Eye, Quaternion.LookRotation(centre - view.Eye, Vector3.up));
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                pixels.Apply();
                string path = System.IO.Path.Combine(TrialVerification.Folder, $"bike-{name}-{view.View}.bmp");
                System.IO.File.WriteAllBytes(path, RingwardDomeShots.Bitmap(pixels));
                Debug.Log("Bike review shot " + path);
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(host);
            target.Release();
        }

        // Stations of the sharpest turns, at least 80 m apart.
        private static float[] TightestCorners(GroundCourse course, int count)
        {
            int steps = Mathf.FloorToInt(course.Length / 4f);
            var change = new float[steps];
            for (int i = 0; i < steps; i++)
            {
                float s = i * 4f;
                change[i] = Mathf.Abs(Vector3.SignedAngle(course.Sample(s - 10f).Forward, course.Sample(s + 10f).Forward, Vector3.up));
            }
            var picked = new float[count];
            for (int c = 0; c < count; c++)
            {
                int best = -1;
                for (int i = 0; i < steps; i++)
                {
                    bool near = false;
                    for (int p = 0; p < c; p++)
                        near |= Mathf.Abs(Mathf.DeltaAngle(i * 4f / course.Length * 360f, picked[p] / course.Length * 360f)) <
                            80f / course.Length * 360f;
                    if (!near && (best < 0 || change[i] > change[best]))
                        best = i;
                }
                picked[c] = best * 4f;
            }
            Array.Sort(picked);
            return picked;
        }

        private void LapContact(Collision collision)
        {
            if (collision.relativeVelocity.magnitude >= 6f)
                timing.AddCollision();
        }

        private void Report(bool passed, string detail, bool destroyBike = true)
        {
            Check(passed, $"{Label}, {detail}");
            if (bike != null && destroyBike)
            {
                bike.Body.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(bike.Body.gameObject);
            }
            bike = null;
            Array.Clear(yawTrace, 0, yawTrace.Length);
            if (++test < Tests.Length)
                return;
            Finish();
        }

        private void Check(bool passed, string detail)
        {
            string line = $"BIKE ARCADE: {detail}, {(passed ? "PASS" : "FAIL")}";
            if (passed)
                Debug.Log(line);
            else
            {
                failures++;
                Debug.LogError(line);
            }
        }

        private void Finish()
        {
            done = true;
            // Arcade targets: a 2222 racing bike that feels fast. Quick off the line, a high top speed,
            // a quick flick into turns, and a Grand Prix lap close to the Sports car's.
            Check(zeroTo100 < 2.9f && zeroTo200 < 7.5f, FormattableString.Invariant(
                $"Quick off the line: 0-100 {zeroTo100:F2} s, 0-200 {zeroTo200:F2} s"));
            Check(topSpeed * 3.6f > 300f, FormattableString.Invariant($"Top speed {topSpeed * 3.6f:F0} km/h over 300"));
            Check(brakeDistance < 75f, FormattableString.Invariant($"Stops from 160 km/h in {brakeDistance:F1} m"));
            Check(steerResponse < .35f && steerLateral > 2.2f, FormattableString.Invariant(
                $"Turns in quickly at 30 m/s: 90% yaw in {steerResponse:F2} s, {steerLateral:F2} g"));
            // Flat out the stick still turns the bike hard: an arcade 30 degrees a second or more at 250 km/h.
            Check(fastResponse < .4f && fastYaw > 30f, FormattableString.Invariant(
                $"Turns hard at 250 km/h: 90% yaw in {fastResponse:F2} s, {fastYaw:F0} deg/s"));
            Check(grandPrixLap < SportsGrandPrixLap * .95f, FormattableString.Invariant(
                $"Grand Prix lap {grandPrixLap:F2} s at least 5% under the Sports car's {SportsGrandPrixLap:F2} s"));
            Check(grandPrixCornerSpeed * 3.6f > 120f, FormattableString.Invariant(
                $"Carries {grandPrixCornerSpeed * 3.6f:F0} km/h on average through the Grand Prix's four tightest corners"));
            bool passed = failures == 0;
            if (passed)
                Debug.Log("BIKE ARCADE: SMOKE PASS.");
            else
                Debug.LogError($"BIKE ARCADE: SMOKE FAIL, {failures} checks failed.");
            Time.timeScale = 1f;
            Application.Quit(passed ? 0 : 1);
        }
    }
}
