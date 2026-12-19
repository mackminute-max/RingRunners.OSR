using UnityEngine;

namespace BurnWindow
{
    // An AI driver's plan for one vehicle on one course: the racing line, and the speed it can carry at every
    // point of it, worked out from what the vehicle can really do (its cornering grip at each speed, its brakes,
    // banking, and the surface). Braking points come from a backward pass over the lap, so the driver brakes as
    // late as the brakes allow and is at the apex speed when it turns in.
    // Skill scales the grip and brakes the plan trusts: 1 is the vehicle's limit.
    internal sealed class GroundPilot
    {
        private const float Gravity = 9.81f;
        // Solo lap sweeps (-rival-pace-smoke -pilot-sweep) found the clean limit about 1.35 x the arcade model's
        // numbers for cars (the tyres add grip of their own) and about 1.1 x for the motorcycle; trust 1 sits a
        // little inside that.
        private const float CarCalibration = 1.3f, BikeCalibration = 1.08f;

        private readonly GroundCourse course;
        private readonly IGroundVehicle vehicle;
        private readonly bool riding;
        private readonly float topSpeed;
        private float[] speeds;
        private float plannedCorner = float.NaN, plannedBrake = float.NaN;

        internal GroundRaceLine Line { get; }

        internal GroundPilot(GroundCourse course, IGroundVehicle vehicle, bool riding)
        {
            this.course = course;
            this.vehicle = vehicle;
            this.riding = riding;
            Line = GroundRaceLine.For(course, riding ? 1.8f : 1.9f);
            topSpeed = riding ? 95f : vehicle is GroundDriving car ? car.ArcadeTopSpeed + 3f : 90f;
        }

        // Arcade cars: the steering force plus what the tyres add (measured 1.06-1.13 x the setting at 30 m/s),
        // and brakes that add the tyres' own braking to the brake boost (fitted to the 200 km/h stops).
        private float Lateral(float speed)
        {
            float gravity = -Physics.gravity.y / Gravity;
            if (riding)
                // The rider's line command, as measured: a little more than asked at 30 m/s, about 0.8 of it flat out.
                return MotorcycleDriving.MaxCurvature(speed) * speed * speed * Mathf.Lerp(1.1f, .82f, Mathf.InverseLerp(30f, 75f, speed)) * 1.06f *
                    Mathf.Lerp(1f, gravity, .5f);
            if (vehicle is GroundDriving car)
                return 25f * car.CorneringScale * 1.08f * CarCalibration * Mathf.Lerp(1f, gravity, .5f);
            return 9f * gravity;
        }

        private float Braking()
        {
            float gravity = -Physics.gravity.y / Gravity;
            if (riding)
                return 16f * BikeCalibration * gravity;
            if (vehicle is GroundDriving car)
                return (3.7f + 18f * car.BrakingScale) * CarCalibration * Mathf.Lerp(1f, gravity, .7f);
            return 7f * gravity;
        }

        private float LooseGrip => vehicle is GroundDriving tyres ? tyres.LooseSurfaceGrip : 0f;

        private float Surface(float station) =>
            course.IsOffroad ? 1f - (1f - course.CentreGrip(station)) * (1f - LooseGrip) : 1f;

        // The speed profile for this much trust in grip (corner) and brakes (brake).
        private void Plan(float corner, float brake)
        {
            if (speeds != null && corner == plannedCorner && brake == plannedBrake && Physics.gravity.y == plannedGravity)
                return;
            plannedCorner = corner;
            plannedBrake = brake;
            plannedGravity = Physics.gravity.y;
            int n = Line.Count;
            float spacing = Line.Spacing;
            speeds = new float[n];
            float braking = Braking() * brake;
            for (int i = 0; i < n; i++)
            {
                float station = i * spacing;
                float k = Mathf.Abs(Line.CurvatureAt(i));
                float surface = Surface(station);
                // Banking presses a car's tyres into the turn and they grip far harder (the Ringward sweeps ran clean
                // at about 4 x the plain g sin(bank); the plan counts 3.2 x so a car pushed off the line still holds on); a rider already leans, and gains nothing the plan can count on.
                float help = Gravity * Line.BankAt(i) * Mathf.Sign(Line.CurvatureAt(i)) * (riding ? 0f : 3.2f);
                float v = topSpeed;
                if (k > 1e-4f)
                    for (int pass = 0; pass < 4; pass++)
                        v = Mathf.Min(topSpeed, Mathf.Sqrt(Mathf.Max(4f, Lateral(v) * corner * surface + help) / k));
                float advised = course.AdvisedSpeed(station);
                speeds[i] = float.IsPositiveInfinity(advised) ? v : Mathf.Min(v, advised);
            }
            // Backwards from every slow point: brake as late as the brakes allow. Twice round on a circuit.
            int laps = Line.Closed ? 2 : 1;
            for (int round = 0; round < laps; round++)
                for (int i = n - 2 + (Line.Closed ? 1 : 0); i >= 0; i--)
                {
                    int next = Line.Closed ? (i + 1) % n : i + 1;
                    float surface = Surface(i * spacing);
                    speeds[i] = Mathf.Min(speeds[i], Mathf.Sqrt(speeds[next] * speeds[next] + 2f * braking * surface * spacing));
                }
        }

        private float plannedGravity;

        internal float PlannedSpeed(float station, float corner, float brake)
        {
            Plan(corner, brake);
            float spacing = Line.Spacing;
            station = Line.Closed ? Mathf.Repeat(station, course.Length) : Mathf.Clamp(station, 0f, course.Length - .01f);
            float f = station / spacing;
            int i = Mathf.FloorToInt(f);
            int n = speeds.Length;
            int a = Line.Closed ? i % n : Mathf.Min(i, n - 1), b = Line.Closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1);
            return Mathf.Lerp(speeds[a], speeds[b], f - i);
        }

        // Drive the racing line moved sideways by deviation (metres; overtaking, defending, giving room).
        // speedCap limits the plan (following a car, rejoining); corner and brake are the trust in grip and brakes.
        internal GroundInput Drive(float station, float deviation, float speedCap, float corner, float brake)
        {
            float speed = vehicle.Speed;
            Vector3 position = vehicle.Body.position;
            Vector3 forward = vehicle.Body.rotation * Vector3.forward;
            Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            Vector3 motion = Vector3.ProjectOnPlane(vehicle.Body.linearVelocity, Vector3.up);
            Vector3 heading = motion.sqrMagnitude > 16f ? Vector3.Lerp(flatForward, motion.normalized, .6f).normalized : flatForward;

            // Pure pursuit: aim at the line a little ahead and steer the arc that reaches it.
            float look = Mathf.Clamp(speed * (riding ? .38f : .32f), 6f, 34f);
            float aheadStation = station + look;
            float lane = Mathf.Clamp(Line.Offset(aheadStation) + deviation, -(course.RoadHalf - (riding ? .9f : 1.4f)),
                course.RoadHalf - (riding ? .9f : 1.4f));
            Vector3 to = Vector3.ProjectOnPlane(course.Sample(aheadStation).At(lane) - position, Vector3.up);
            float angle = Vector3.SignedAngle(heading, to, Vector3.up) * Mathf.Deg2Rad;
            float pathCurvature = 2f * Mathf.Sin(angle) / Mathf.Max(3f, to.magnitude);
            float steer = riding ? MotorcycleDriving.StickForCurvature(pathCurvature, speed) :
                vehicle is GroundDriving car ? car.StickForCurvature(pathCurvature) : Mathf.Clamp(angle * 2f, -1f, 1f);

            // Speed: the plan a moment ahead (the time it takes the pedals to bite), less when off the line,
            // where the radius is tighter than the plan assumed.
            float target = Mathf.Min(speedCap, PlannedSpeed(station + speed * .2f, corner, brake));
            // Off the line by choice (passing, giving room) or knocked off it: either way the planned speed no
            // longer fits, so ease off in proportion and get the car back before asking for the limit again.
            GroundCourse.Frame frame = course.Sample(station);
            float lateral = Vector3.Dot(position - frame.Center, frame.Right);
            float off = Mathf.Max(Mathf.Abs(deviation), Mathf.Abs(lateral - Line.Offset(station) - deviation));
            if (off > .8f)
            {
                float bend = Mathf.Abs(Line.Curvature(station + look)) * Mathf.Max(8f, speed);
                target *= 1f - Mathf.Clamp01((off - .8f) / 6f) * Mathf.Clamp01(bend * 1.5f) * .25f;
            }
            // Wide of the road: ease off to get back.
            float wide = Mathf.Abs(lateral) - course.RoadHalf;
            if (wide > 0f)
                target = Mathf.Min(target, Mathf.Max(18f, speed * .9f));

            return new GroundInput
            {
                Steer = Mathf.Clamp(steer, -1f, 1f),
                Throttle = Mathf.Clamp01((target - speed) * .6f + .15f),
                Brake = Mathf.Clamp01((speed - target) * .5f),
                RiderWeight = riding && speed > 13f && Mathf.Abs(steer) < .1f && target >= speed - 1f ? .8f : 0f
            };
        }
    }
}
