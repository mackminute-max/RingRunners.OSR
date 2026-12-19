using System;
using System.Text;
using UnityEngine;

namespace BurnWindow
{
    // Watches an AI driven V-740R round an offroad course: lap and sector times, jumps (air time, landing speed),
    // which surfaces the tyres touched, rejoins, suspension travel and the tyre tracks. Used by the
    // -dunehammer-drive-smoke solo laps and the -dunehammer-smoke Arcade race (-offroad-course picks the course).
    internal sealed class DunehammerVerification
    {
        private const float JumpAir = .3f;

        private readonly GroundDriving car;
        private readonly GroundCourse course;
        private readonly TimedGates timing;
        private readonly bool[] surfaces = new bool[6];
        private readonly StringBuilder jumpLog = new();

        internal int Rejoins { get; set; }
        internal float Time { get; private set; }

        private float air, maxAir, fall, hardestLanding, topSpeed, lastLog, minCompression = 1f, maxCompression;
        private float lipSpeed, lastLap;
        private float airStation, slowestFord = float.PositiveInfinity, iceSpeed;
        private int jumps, flips, iceSamples;
        private float station, sink, sinkStation;

        internal DunehammerVerification(GroundDriving car, GroundCourse course, TimedGates timing)
        {
            this.car = car;
            this.course = course;
            this.timing = timing;
        }

        internal void Reset()
        {
            System.Array.Clear(surfaces, 0, surfaces.Length);
            jumpLog.Clear();
            Rejoins = jumps = flips = iceSamples = 0;
            Time = air = maxAir = fall = hardestLanding = topSpeed = lastLog = maxCompression = iceSpeed = 0f;
            minCompression = 1f;
            sink = sinkStation = 0f;
            sinkWhat = "";
            slowestFord = float.PositiveInfinity;
        }

        private string sinkWhat = "";

        internal void Step(float dt, float atStation)
        {
            station = atStation;
            Time += dt;
            topSpeed = Mathf.Max(topSpeed, car.Speed);
            for (int i = 0; i < car.WheelCount; i++)
            {
                if (car.WheelContact(i, out _, out _, out _, out SurfaceKind kind, out _))
                {
                    surfaces[(int)kind] = true;
                    // Measured on the course: off it, the ground is left rough and a rejoin follows.
                    GroundCourse.Frame frame = course.Sample(station);
                    bool onCourse = Mathf.Abs(Vector3.Dot(car.Body.position - frame.Center, frame.Right)) < course.RoadHalf + 3f;
                    float deep = onCourse ? car.WheelSink(i) : 0f;
                    if (deep > sink)
                    {
                        sink = deep;
                        sinkStation = Mathf.Repeat(station, course.Length);
                        sinkWhat = FormattableString.Invariant($"{car.SinkCollider}, wheel {i}, roll {Vector3.SignedAngle(Vector3.up, car.Body.transform.up, car.Body.transform.forward):F0}");
                    }
                    float compression = car.Compression(i);
                    minCompression = Mathf.Min(minCompression, compression);
                    maxCompression = Mathf.Max(maxCompression, compression);
                }
            }
            if (car.Contacts == 0)
            {
                if (air == 0f)
                    airStation = station;
                air += dt;
                fall = Mathf.Min(fall, car.Body.linearVelocity.y);
            }
            else
            {
                if (air > JumpAir)
                {
                    jumps++;
                    maxAir = Mathf.Max(maxAir, air);
                    hardestLanding = Mathf.Max(hardestLanding, -fall);
                    jumpLog.Append($" [{airStation:F0} m: {air:F2} s, landed {-fall:F1} m/s]");
                }
                air = 0f;
                fall = 0f;
            }
            if (Vector3.Dot(car.Body.rotation * Vector3.up, Vector3.up) < .2f)
                flips++;
            float lap = course.RouteStation(station);
            OffroadPlan plan = course.Plan;
            if (plan.FirstTable is OffroadPlan.Jump table && lastLap < table.Lip && lap >= table.Lip && lap < table.Lip + 20f)
                lipSpeed = car.Speed;
            lastLap = lap;
            if (!float.IsNaN(plan.Ford) && Mathf.Abs(lap - plan.Ford) < 6f)
                slowestFord = Mathf.Min(slowestFord, car.Speed);
            if (plan.IcePans.Length > 0 && plan.IcePans[0].Contains(lap))
            {
                iceSpeed += car.Speed;
                iceSamples++;
            }
            if (Time > lastLog + 15f)
            {
                lastLog = Time;
                Debug.Log($"OFFROAD RUN {course.Title} lap {timing.CurrentLap}, gate {timing.Next}, station {lap:F0}, speed {car.Speed:F1}, " +
                    $"grip {car.SurfaceGrip:F2}, gear {car.Gear}, jumps {jumps}, rejoins {Rejoins}");
            }
        }

        // The report, and whether the run passes. The solo laps also have to make a reasonable pace.
        internal bool Verify(bool solo, out string report)
        {
            var text = new StringBuilder();
            float best = float.PositiveInfinity;
            if (solo && timing.Finished)
            {
                // A point-to-point run is timed from the start line to the finish line, its last gate.
                bool route = !course.Closed;
                for (int lap = 0; lap < timing.LapCount; lap++)
                {
                    float time = route ? timing.Splits[^1] - timing.Splits[0] : timing.LapTime(lap);
                    best = Mathf.Min(best, time);
                    text.Append(route ? $"run {time:F2}s " : $"lap {lap + 1} {time:F2}s ");
                }
                text.Append(route ? "| gate to gate" : "| last lap gate to gate");
                int sectors = route ? timing.Layout.Length - 1 : timing.Layout.Length;
                for (int s = 0; s < sectors; s++)
                    {
                    int at = (timing.LapCount - 1) * sectors + s;
                    text.Append($" {timing.Splits[at + 1] - timing.Splits[at]:F1}");
                }
                text.Append(" | ");
            }
            text.Append($"{course.Title}: {course.Length:F0} m, jump lip {lipSpeed:F1} m/s, top {topSpeed:F1} m/s, jumps {jumps}, longest air {maxAir:F2}s, hardest landing {hardestLanding:F1} m/s, ");
            text.Append($"ford {(float.IsPositiveInfinity(slowestFord) ? 0f : slowestFord):F1} m/s, ice {(iceSamples > 0 ? iceSpeed / iceSamples : 0f):F1} m/s, ");
            text.Append($"suspension {minCompression:F2}-{maxCompression:F2}, rejoins {Rejoins}, flips {flips}, ");
            text.Append($"tyre sink {sink * 100f:F1} cm at {sinkStation:F0} m, penalties {timing.Penalty:F0}s, surfaces");
            for (int i = 0; i < surfaces.Length; i++)
                if (surfaces[i])
                    text.Append(' ').Append((SurfaceKind)i);
            int stamps = course.Effects != null ? course.Effects.Stamps : 0;
            text.Append($", track stamps {stamps}, missing models {course.MissingOffroadAssets}.");
            text.Append(" Jumps:").Append(jumpLog);

            var failures = new StringBuilder();
            int laps = solo ? timing.LapCount : 1;
            if (solo && !timing.Finished)
                failures.Append(" did not finish;");
            if (course.MissingOffroadAssets > 0)
                failures.Append($" {course.MissingOffroadAssets} offroad models missing;");
            // Every surface the course lays on its route has to have been driven on.
            OffroadPlan plan = course.Plan;
            var expected = new System.Collections.Generic.List<SurfaceKind> { SurfaceKind.Dirt };
            if (plan.Gravel.Length > 0) expected.Add(SurfaceKind.Gravel);
            if (plan.IcePans.Length > 0) expected.Add(SurfaceKind.Ice);
            if (!float.IsNaN(plan.Ford)) expected.Add(SurfaceKind.Slush);
            foreach (SurfaceKind kind in expected)
                if (!surfaces[(int)kind])
                    failures.Append($" never drove on {kind};");
            int planned = Mathf.Min(2, plan.Jumps.Length);
            if (jumps < planned * laps)
                failures.Append($" only {jumps} jumps;");
            if (sink > .05f)
                failures.Append($" tyres sink {sink * 100f:F1} cm into the ground at {sinkStation:F0} m ({sinkWhat});");
            if (stamps == 0)
                failures.Append(" no tyre tracks;");
            if (maxCompression - minCompression < .25f)
                failures.Append(" the suspension barely moved;");
            if (solo && Rejoins > laps)
                failures.Append($" {Rejoins} rejoins;");
            if (flips > 0 && solo)
                failures.Append(" rolled over;");
            // Anything slower than 15 m/s on average means the car is struggling.
            if (solo && timing.Finished && best > course.Length / 15f)
                failures.Append($" best lap {best:F1}s is too slow;");
            report = text.ToString();
            if (failures.Length > 0)
                report = "FAILED:" + failures + " " + report;
            return failures.Length == 0;
        }
    }
}
