using System;
using System.Text;
using UnityEngine;

namespace BurnWindow
{
    // AI driver test of each Ground car class with the handling players get (the default arcade preset):
    // acceleration and top speed, braking, steering response, a flat-out hot lap on three circuits and a
    // rival race in that class. Then checks the classes keep their order: the Racing class V-990X runs a
    // higher top speed than the Sports V-720R had before it was slowed, and responds faster in steering,
    // throttle and brakes.
    internal sealed class GroundClassVerification
    {
        // The V-720R's top speed before the Racing class came in (m/s, arcade preset, Earth gravity).
        internal const float SportsTopSpeedBefore = 88.79f;

        private const float SpeedAt100 = 100f / 3.6f;
        private const float SpeedAt200 = 200f / 3.6f;
        private const float BrakeFrom = 200f / 3.6f;
        private const float SteerSpeed = 30f;
        private const float HotLapPace = 200f;

        private enum Kind { Acceleration, Braking, Steering, Lap, Race }

        private static readonly (string Name, Func<GroundHandlingProfile> Profile)[] Cars =
        {
            ("V-720R Sports", GroundHandlingProfile.Club),
            ("V-990X Racing", GroundHandlingProfile.Racing)
        };

        private static readonly (string Name, Kind Test, int Layout)[] Tests =
        {
            ("Full throttle", Kind.Acceleration, 0),
            ("Braking from 200 km/h", Kind.Braking, 0),
            ("Full stick at 30 m/s", Kind.Steering, 0),
            ("Hot lap, Copper Ridge", Kind.Lap, GroundCourse.CopperRidgeIndex),
            ("Hot lap, oval", Kind.Lap, 1),
            ("Hot lap, Grand Prix", Kind.Lap, 2),
            ("Rival race, Copper Ridge, hard", Kind.Race, GroundCourse.CopperRidgeIndex)
        };

        private sealed class Result
        {
            internal float ZeroTo100 = float.NaN, ZeroTo200 = float.NaN, TopSpeed, BrakingDistance, SteerResponse;
            internal readonly float[] Laps = new float[3];
        }

        private static readonly int[] Field = { 3, 7, 2, 1 };
        private readonly Result[] results = { new(), new() };
        private readonly GroundTuning stockTuning = new();
        private readonly Transform root;
        private readonly Transform pad;
        private readonly GroundVerificationAsphalt asphalt;
        private GroundDriving car;
        private GameObject lapRoot;
        private GroundCourse course;
        private TimedGates timing;
        private GroundRival[] field;
        private TimedGates[] clocks;
        private RaceMotion[] motions;
        private readonly RivalTraffic[] traffic = new RivalTraffic[4];
        private int carIndex, test, failures, lapIndex;
        private float elapsed, station, peak, yawSum;
        private int yawSamples;
        private Vector3 previousPosition, start;
        private float previousSpeed;
        private bool done;

        internal GroundClassVerification(Transform root)
        {
            this.root = root;
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            pad = new GameObject("Class test asphalt").transform;
            pad.SetParent(root, false);
            asphalt = new GroundVerificationAsphalt(pad.gameObject);
        }

        private GroundHandlingProfile Profile() =>
            GroundHandlingProfile.CreatePreset(GroundHandlingProfile.DefaultPreset, Cars[carIndex].Profile());

        private string Label => $"{Cars[carIndex].Name} / {Tests[test].Name}";

        internal void Step(float dt)
        {
            if (done)
                return;
            switch (Tests[test].Test)
            {
                case Kind.Acceleration:
                    StepAcceleration(dt);
                    break;
                case Kind.Braking:
                    StepBraking(dt);
                    break;
                case Kind.Steering:
                    StepSteering(dt);
                    break;
                case Kind.Lap:
                    StepLap(dt);
                    break;
                case Kind.Race:
                    StepRace(dt);
                    break;
            }
        }

        private void StartPad(float z, float speed)
        {
            pad.gameObject.SetActive(true);
            car = (GroundDriving)GroundTimeTrial.CreateVehicle(pad, asphalt, false, null, profile: Profile(),
                tuningOverride: stockTuning).Vehicle;
            car.Reset(new Vector3(0f, .25f, z), Quaternion.identity, speed);
            Physics.SyncTransforms();
            start = car.Body.position;
            elapsed = peak = yawSum = 0f;
            yawSamples = 0;
            previousSpeed = speed;
        }

        private static float FlatSpeed(GroundDriving car) => Vector3.ProjectOnPlane(car.Body.linearVelocity, Vector3.up).magnitude;

        private void StepAcceleration(float dt)
        {
            if (car == null)
                StartPad(-1550f, 0f);
            Result result = results[carIndex];
            float speed = FlatSpeed(car);
            float time = elapsed;
            if (float.IsNaN(result.ZeroTo100) && speed >= SpeedAt100)
                result.ZeroTo100 = time - dt + dt * Mathf.InverseLerp(previousSpeed, speed, SpeedAt100);
            if (float.IsNaN(result.ZeroTo200) && speed >= SpeedAt200)
                result.ZeroTo200 = time - dt + dt * Mathf.InverseLerp(previousSpeed, speed, SpeedAt200);
            result.TopSpeed = Mathf.Max(result.TopSpeed, speed);
            previousSpeed = speed;
            if (elapsed >= 32f || car.Body.position.z > 1560f || Mathf.Abs(car.Body.position.x) > 30f)
            {
                Report(!float.IsNaN(result.ZeroTo100) && Mathf.Abs(car.Body.position.x) < 30f, FormattableString.Invariant(
                    $"0-100 km/h {result.ZeroTo100:F2} s, 0-200 km/h {result.ZeroTo200:F2} s, top {result.TopSpeed:F2} m/s ({result.TopSpeed * 3.6f:F0} km/h)"));
                return;
            }
            float steer = Mathf.Clamp(-car.Body.position.x * .05f - car.Body.rotation.eulerAngles.y.WrapAngle() * .03f, -.3f, .3f);
            car.Step(new GroundInput { Throttle = 1f, Steer = steer }, dt);
            elapsed += dt;
        }

        private void StepBraking(float dt)
        {
            if (car == null)
                StartPad(0f, BrakeFrom);
            Result result = results[carIndex];
            float speed = FlatSpeed(car);
            if (elapsed > .4f && speed < .3f || elapsed > 15f)
            {
                result.BrakingDistance = Vector3.Distance(Flat(start), Flat(car.Body.position));
                Report(speed < .3f && Mathf.Abs(car.Body.position.x) < 6f, FormattableString.Invariant(
                    $"stopped in {result.BrakingDistance:F1} m, {elapsed:F2} s, drift {car.Body.position.x:F2} m"));
                return;
            }
            float steer = Mathf.Clamp(-car.Body.position.x * .05f, -.2f, .2f);
            car.Step(new GroundInput { Brake = 1f, Steer = steer }, dt);
            elapsed += dt;
        }

        // Time from a full-stick step until the yaw rate reaches 90% of its settled value.
        private void StepSteering(float dt)
        {
            if (car == null)
                StartPad(0f, SteerSpeed);
            Result result = results[carIndex];
            float speed = FlatSpeed(car);
            float pedal = Mathf.Clamp(.2f + .8f * (SteerSpeed - speed), -1f, 1f);
            var input = new GroundInput { Throttle = Mathf.Max(0f, pedal), Brake = Mathf.Max(0f, -pedal) };
            float time = elapsed - .6f;
            float yaw = car.Body.angularVelocity.y;
            if (time >= 0f)
            {
                input.Steer = 1f;
                if (time >= 1.5f && time < 2.5f)
                {
                    yawSum += yaw;
                    yawSamples++;
                }
                // Remember the yaw trace through peak: the time at which each 0.01 s sample first beats a level.
                if (time < 2.5f)
                    RecordYaw(time, yaw);
                if (time >= 2.5f)
                {
                    float settled = yawSum / Mathf.Max(1, yawSamples);
                    result.SteerResponse = ResponseTime(.9f * settled);
                    Report(result.SteerResponse > 0f && settled > .1f, FormattableString.Invariant(
                        $"90% yaw in {result.SteerResponse:F2} s, settled {settled * Mathf.Rad2Deg:F1} deg/s, lateral {settled * speed / 9.81f:F2} g"));
                    return;
                }
            }
            car.Step(input, dt);
            elapsed += dt;
        }

        private readonly float[] yawTrace = new float[260];

        private void RecordYaw(float time, float yaw)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(time * 100f), 0, yawTrace.Length - 1);
            yawTrace[i] = yaw;
        }

        private float ResponseTime(float level)
        {
            for (int i = 0; i < yawTrace.Length; i++)
                if (yawTrace[i] >= level)
                    return i * .01f;
            return -1f;
        }

        // Flat out on the racing line: the guide's speed is limited only by what the car can corner and stop.
        private void StepLap(float dt)
        {
            if (car == null)
            {
                pad.gameObject.SetActive(false);
                lapRoot = new GameObject("Class test lap");
                lapRoot.transform.SetParent(root, false);
                course = new GroundCourse(lapRoot.transform, Tests[test].Layout);
                timing = new TimedGates(course.Gates, 1, allowLapSkip: false, missRadius: course.MissRadius);
                car = (GroundDriving)GroundTimeTrial.CreateVehicle(lapRoot.transform, course, false, LapContact,
                    profile: Profile(), tuningOverride: stockTuning).Vehicle;
                station = 8f;
                GroundCourse.Frame frame = course.Sample(station);
                car.Reset(frame.At(0f, .25f), frame.Rotation);
                Physics.SyncTransforms();
                previousPosition = car.Body.position;
                elapsed = peak = 0f;
            }
            else
                timing.Step(previousPosition, car.Body.position, dt);

            Vector3 position = car.Body.position;
            previousPosition = position;
            station = course.StationNear(position, station);
            GroundCourse.Frame at = course.Sample(station);
            float offset = Mathf.Abs(Vector3.Dot(position - at.Center, at.Right));
            peak = Mathf.Max(peak, car.Speed);
            elapsed += dt;
            bool lost = offset > course.RoadHalf + 6.2f || position.y < at.Center.y - 3f;
            if (timing.Finished || lost || timing.MissedGates > 0 || elapsed > 240f)
            {
                bool clean = timing.Finished && !lost && timing.MissedGates == 0 && timing.Collisions == 0;
                results[carIndex].Laps[lapIndex++] = clean ? timing.Elapsed : float.PositiveInfinity;
                lapRoot.SetActive(false);
                UnityEngine.Object.Destroy(lapRoot);
                lapRoot = null;
                Report(clean, FormattableString.Invariant(
                    $"time {timing.Elapsed:F2} s, top {peak:F1} m/s, missed {timing.MissedGates}, hits {timing.Collisions}, off course {lost}"),
                    destroyCar: false);
                return;
            }
            car.Step(GroundTimeTrial.Guide(course, car, station, false, HotLapPace), dt);
        }

        private void StepRace(float dt)
        {
            if (field == null)
            {
                pad.gameObject.SetActive(false);
                lapRoot = new GameObject("Class test race");
                lapRoot.transform.SetParent(root, false);
                course = new GroundCourse(lapRoot.transform, Tests[test].Layout);
                field = new GroundRival[Field.Length];
                clocks = new TimedGates[Field.Length];
                motions = new RaceMotion[Field.Length];
                for (int i = 0; i < Field.Length; i++)
                {
                    clocks[i] = new TimedGates(course.Gates, 1, allowLapSkip: false, missRadius: course.MissRadius);
                    field[i] = new GroundRival(lapRoot.transform, course, Field[i], ArcadeDifficulty.Hard, Profile(),
                        false, stockTuning);
                    float lane = GroundTimeTrial.GridLane;
                    Vector3 slot = new(i % 2 == 1 ? -2f * lane : 0f, 0f, -8f * (i / 2) - 2f * (i % 2));
                    field[i].Reset(course.Gates[0].Orientation * (slot + Vector3.right * -lane));
                    clocks[i].StartClock();
                    motions[i] = new RaceMotion(field[i].Body.position, field[i].Body.position);
                }
                elapsed = 0f;
                return;
            }

            elapsed += dt;
            for (int i = 0; i < field.Length; i++)
                traffic[i] = new RivalTraffic(Field[i], motions[i], !clocks[i].Finished, dt, clocks[i].Next);
            bool finishedAll = true;
            for (int i = 0; i < field.Length; i++)
            {
                if (clocks[i].Finished)
                {
                    field[i].Hold(dt);
                    continue;
                }
                motions[i] = field[i].Fly(clocks[i], traffic, elapsed, dt);
                if (motions[i].GateContact)
                {
                    clocks[i].AddCollision();
                    field[i].OnIncident(RivalIncident.CraftContact, elapsed);
                }
                clocks[i].Step(motions[i].Rejoining ? motions[i].To : motions[i].From, motions[i].To, dt);
                finishedAll &= clocks[i].Finished;
            }
            if (!finishedAll && elapsed < 200f)
                return;

            var lines = new StringBuilder();
            int finished = 0, rejoins = 0, hits = 0, missed = 0;
            for (int i = 0; i < field.Length; i++)
            {
                finished += clocks[i].Finished ? 1 : 0;
                rejoins += field[i].Rejoins;
                hits += clocks[i].Collisions;
                missed += clocks[i].MissedGates;
                lines.Append(FormattableString.Invariant(
                    $" {ArcadeRace.Names[Field[i]]} {clocks[i].Elapsed:F1}s/{clocks[i].Collisions}h/{field[i].Rejoins}r/{field[i].Passes}p"));
            }
            lapRoot.SetActive(false);
            UnityEngine.Object.Destroy(lapRoot);
            lapRoot = null;
            field = null;
            Report(finished == Field.Length && rejoins <= 3 && hits <= 8 && missed == 0,
                $"finished {finished}, hits {hits}, rejoins {rejoins}, missed {missed}:{lines}", destroyCar: false);
        }

        private void LapContact(Collision collision)
        {
            if (collision.relativeVelocity.magnitude >= 6f)
                timing.AddCollision();
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private void Report(bool passed, string detail, bool destroyCar = true)
        {
            string line = $"GROUND CLASS: {Label}, {detail}, {(passed ? "PASS" : "FAIL")}";
            if (passed)
                Debug.Log(line);
            else
            {
                failures++;
                Debug.LogError(line);
            }
            if (car != null && destroyCar)
            {
                car.Body.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(car.Body.gameObject);
            }
            car = null;
            Array.Clear(yawTrace, 0, yawTrace.Length);
            if (++test < Tests.Length)
                return;
            test = 0;
            lapIndex = 0;
            if (++carIndex < Cars.Length)
                return;
            Finish();
        }

        private void Check(bool passed, string detail)
        {
            string line = $"GROUND CLASS: {detail}, {(passed ? "PASS" : "FAIL")}";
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
            Result sports = results[0], racing = results[1];
            Check(racing.TopSpeed > SportsTopSpeedBefore * 1.12f, FormattableString.Invariant(
                $"Racing top speed {racing.TopSpeed:F1} m/s at least 12% over the Sports car's former {SportsTopSpeedBefore:F1} m/s"));
            Check(sports.TopSpeed < SportsTopSpeedBefore * .985f && sports.TopSpeed > SportsTopSpeedBefore * .9f,
                FormattableString.Invariant($"Sports top speed {sports.TopSpeed:F1} m/s a little under its former {SportsTopSpeedBefore:F1} m/s"));
            Check(racing.ZeroTo100 < sports.ZeroTo100 && racing.ZeroTo200 < sports.ZeroTo200, FormattableString.Invariant(
                $"Racing throttle response: 0-100 {racing.ZeroTo100:F2} s vs {sports.ZeroTo100:F2} s, 0-200 {racing.ZeroTo200:F2} s vs {sports.ZeroTo200:F2} s"));
            Check(racing.BrakingDistance < sports.BrakingDistance, FormattableString.Invariant(
                $"Racing brakes: {racing.BrakingDistance:F1} m vs {sports.BrakingDistance:F1} m from 200 km/h"));
            Check(racing.SteerResponse < sports.SteerResponse, FormattableString.Invariant(
                $"Racing steering response: {racing.SteerResponse:F2} s vs {sports.SteerResponse:F2} s to 90% yaw"));
            for (int i = 0; i < sports.Laps.Length; i++)
                Check(racing.Laps[i] < sports.Laps[i], FormattableString.Invariant(
                    $"Racing hot lap {i + 1}: {racing.Laps[i]:F2} s vs {sports.Laps[i]:F2} s"));
            bool passed = failures == 0;
            if (passed)
                Debug.Log("GROUND CLASS: SMOKE PASS.");
            else
                Debug.LogError($"GROUND CLASS: SMOKE FAIL, {failures} checks failed.");
            Time.timeScale = 1f;
            Application.Quit(passed ? 0 : 1);
        }
    }

    internal static class AngleExtensions
    {
        internal static float WrapAngle(this float degrees) => Mathf.DeltaAngle(0f, degrees);
    }
}
