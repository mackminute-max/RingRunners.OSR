using UnityEngine;

namespace BurnWindow
{
    // The Vanden V-280R enclosed racing motorcycle, tuned as an arcade machine: the suspension and tyre contacts
    // are physical (it rides the road, leans and pitches for real), but the stick asks directly for a line and the
    // bike's active balancing and steering deliver it, turning at 30-45 degrees a second even flat out, with a very tight turn at low
    // speed. Leaning follows the cornering force, so the bike banks as hard as it turns.
    internal sealed class MotorcycleDriving : IGroundVehicle
    {
        internal const string Name = "Vanden V-280R";
        // Rest geometry in body space, from the V-280R model (wheel hubs and radii).
        internal const float FrontRadius = .36f;
        internal const float RearRadius = .37f;
        // The tyres' round cross-section (the V-280R model's crown radius): leaned over, the bike rolls onto the
        // tyre's shoulder and the hub comes down towards the road.
        internal const float FrontCrown = .168f;
        internal const float RearCrown = .213f;
        internal const float FrontAxle = .80f;
        internal const float RearAxle = -.80f;
        private const float Wheelbase = FrontAxle - RearAxle;
        private const float Travel = .30f;
        private const float BumpStop = .05f;
        private const float MountHeight = .40f;

        // Arcade performance. Peak drive force (N), power (W), braking (m/s^2) and drag, chosen for about
        // 2.5 s to 100 km/h, 335 km/h tucked and a stop from 160 km/h in well under 70 m.
        private const float Mass = 225f;
        private const float PeakDrive = 2750f;
        private const float Power = 178000f;
        private const float BrakeDecel = 16f;
        private const float RollingDrag = 2f;
        private const float AeroUpright = .27f, AeroTucked = .195f;
        // Cornering: lateral acceleration (m/s^2) full stick asks for at low and high speed, and the tightest
        // line at walking pace (1/m).
        private const float LowSpeedLateral = 18f, HighSpeedLateral = 46f;
        private const float TightestCurvature = .26f;
        private const float MaxLean = 62f;
        private const float StickExponent = 1f;
        // Gear display only: the drive is electric, but the HUD and sound step through six bands (m/s).
        private static readonly float[] GearTop = { 22f, 37f, 52f, 66f, 80f, 999f };

        private readonly Tire front = new(FrontAxle, FrontRadius, FrontCrown, 30000f, 2300f);
        private readonly Tire rear = new(RearAxle, RearRadius, RearCrown, 30000f, 2300f);
        private readonly IGroundSurface course;
        private readonly Transform rider;
        private readonly Vector3 seat;
        private readonly Quaternion seatRotation;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private float weight, lateralCommand, steerAngle, curvature;
        private int gear;

        private sealed class Tire
        {
            internal readonly Vector3 Mount;
            internal readonly float Radius, Crown, Spring, Damper;
            internal Vector3 Point, Normal;
            internal float Length, Load, Surface, Spin;
            // The shortest suspension length any contact sample asks for, below zero when the suspension has
            // bottomed out and the tyre would be in the ground: the drawn hub rises to it.
            internal float Lowest;

            internal Tire(float position, float radius, float crown, float spring, float damper)
            {
                Mount = new Vector3(0f, MountHeight, position);
                Radius = radius;
                Crown = crown;
                Spring = spring;
                Damper = damper;
            }
        }

        public Rigidbody Body { get; }
        public float Speed => Body.linearVelocity.magnitude;
        public string Gear => (gear + 1).ToString();
        public float EngineRpm { get; private set; }
        public int Contacts { get; private set; }
        internal float Lean { get; private set; }
        internal bool Fallen { get; private set; }
        internal bool FrontLight => front.Load < 270f && rear.Load > 460f && Speed > 7f;
        internal float Tuck { get; private set; }
        internal bool OnGravel => (front.Load > 0f && front.Surface < 1.05f) ||
            (rear.Load > 0f && rear.Surface < 1.05f);
        internal float SteerAngle => steerAngle;
        // How far each wheel hangs below its rest mount (metres), and its rolled angle, for the model.
        internal bool FrontGrounded => front.Load > 0f;
        internal bool RearGrounded => rear.Load > 0f;
        // Where the hubs are drawn: the suspension length, lifted where the tyre's lower arc would otherwise cut
        // into the ground (a table edge or a kerb that the contact rays under the hub do not reach).
        internal float FrontDrop => Drawn(front);
        internal float RearDrop => Drawn(rear);

        // How far the drawn bike is lowered (metres, straight down) so its tyres' round profile sits on the road:
        // leaned over, the physics, which treats the tyres more simply, rides the body higher than the real
        // shape would.
        internal float ShellSink { get; private set; }

        // Settles the drawn bike before its hubs are placed; called once per drawn frame.
        internal void PrepareDraw()
        {
            float sink = float.PositiveInfinity;
            foreach (Tire tire in new[] { front, rear })
            {
                if (tire.Load <= 0f)
                    continue;
                float gap = Gap(tire, Vector3.zero, Mathf.Min(tire.Length, tire.Lowest), out Vector3 normal);
                if (!float.IsNaN(gap))
                    sink = Mathf.Min(sink, gap / Mathf.Max(.4f, normal.y));
            }
            ShellSink = float.IsInfinity(sink) ? 0f : Mathf.Clamp(sink, 0f, .35f);
        }

        // The gap (metres, along the ground's normal) under a tyre's round profile with its hub hung at drop below
        // the mount, the mount moved by shift.
        private float Gap(Tire tire, Vector3 shift, float drop, out Vector3 normal)
        {
            Transform pose = Body.transform;
            Vector3 up = pose.up, right = pose.right;
            Vector3 mount = pose.TransformPoint(tire.Mount) + shift;
            normal = Vector3.up;
            float gap = float.NaN;
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 toGround = Vector3.ProjectOnPlane(-normal, right);
                if (toGround.sqrMagnitude < 1e-4f)
                    return float.NaN;
                Vector3 crown = mount - up * drop + toGround.normalized * (tire.Radius - tire.Crown);
                if (!GroundUnder(crown - normal * tire.Crown, out Vector3 ground, out normal))
                    return float.NaN;
                gap = Vector3.Dot(crown - ground, normal) - tire.Crown;
            }
            return gap;
        }

        private float Drawn(Tire tire)
        {
            Transform pose = Body.transform;
            Vector3 up = pose.up, forward = pose.forward;
            Vector3 shift = Vector3.down * ShellSink;
            Vector3 mount = pose.TransformPoint(tire.Mount) + shift;
            float drop = Mathf.Min(tire.Length, tire.Lowest);
            if (tire.Load > 0f)
            {
                // What the lowered body leaves: settle this hub onto the ground under its own contact patch.
                float gap = Gap(tire, shift, drop, out Vector3 normal);
                if (!float.IsNaN(gap))
                    drop += Mathf.Clamp(gap / Mathf.Max(.3f, Vector3.Dot(up, normal)), -.12f, .12f);
            }
            float clear = float.PositiveInfinity;
            foreach (float f in new[] { 0f, .35f, -.35f, .7f, -.7f, .93f, -.93f })
            {
                float arc = tire.Radius * Mathf.Sqrt(1f - f * f);
                Vector3 origin = mount + forward * (f * tire.Radius) + up * .3f;
                int count = Physics.RaycastNonAlloc(origin, -up, hits, Travel + tire.Radius + .3f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (course.IsSurface(hits[i].collider))
                        clear = Mathf.Min(clear, hits[i].distance - .3f - arc);
            }
            return Mathf.Clamp(Mathf.Min(drop, clear), -.15f, Travel);
        }

        private bool GroundUnder(Vector3 point, out Vector3 ground, out Vector3 normal)
        {
            ground = point;
            normal = Vector3.up;
            float best = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(point + Vector3.up, Vector3.down, hits, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (course.IsSurface(hits[i].collider) && hits[i].normal.y > .3f && hits[i].distance < best)
                {
                    best = hits[i].distance;
                    ground = hits[i].point;
                    normal = hits[i].normal;
                }
            return best < float.PositiveInfinity;
        }

        internal float FrontSpin => front.Spin;
        internal float RearSpin => rear.Spin;
        internal static float MountY => MountHeight;

        internal MotorcycleDriving(GameObject host, IGroundSurface course, Transform rider)
        {
            this.course = course;
            this.rider = rider;
            if (rider != null)
            {
                seat = rider.localPosition;
                seatRotation = rider.localRotation;
            }
            Body = host.AddComponent<Rigidbody>();
            Body.mass = Mass;
            Body.centerOfMass = new Vector3(0f, .52f, 0f);
            Body.inertiaTensor = new Vector3(52f, 58f, 26f);
            Body.inertiaTensorRotation = Quaternion.identity;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.angularDamping = .3f;
            Body.maxAngularVelocity = 14f;
        }

        public void Reset(Vector3 position, Quaternion rotation, float speed = 0f)
        {
            Body.position = position;
            Body.rotation = rotation;
            Body.linearVelocity = rotation * Vector3.forward * speed;
            Body.angularVelocity = Vector3.zero;
            weight = lateralCommand = steerAngle = curvature = Lean = Tuck = 0f;
            gear = Contacts = 0;
            Fallen = false;
            front.Length = rear.Length = Travel * .4f;
            front.Lowest = rear.Lowest = Travel;
            front.Load = rear.Load = 0f;
            Gearing(speed, 0f);
        }

        // The tightest line full stick asks for at this speed (1/m).
        internal static float MaxCurvature(float speed)
        {
            float lateral = Mathf.Lerp(LowSpeedLateral, HighSpeedLateral, Mathf.InverseLerp(10f, 75f, speed));
            return Mathf.Min(TightestCurvature, lateral / Mathf.Max(1f, speed * speed));
        }

        // The stick position that asks for a line of this curvature (1/m, positive to the right).
        internal static float StickForCurvature(float curvature, float speed) =>
            Mathf.Sign(curvature) * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(curvature) / MaxCurvature(speed)), 1f / StickExponent);

        // A simple rider for tests: steer an arc through the aim point and hold the target speed.
        internal static GroundInput Follow(MotorcycleDriving bike, Vector3 aim, float targetSpeed)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(bike.Body.rotation * Vector3.forward, Vector3.up).normalized;
            Vector3 motion = Vector3.ProjectOnPlane(bike.Body.linearVelocity, Vector3.up);
            Vector3 heading = motion.sqrMagnitude > 16f ? motion.normalized : flatForward;
            Vector3 to = Vector3.ProjectOnPlane(aim - bike.Body.position, Vector3.up);
            float angle = Vector3.SignedAngle(heading, to, Vector3.up);
            float curvature = 2f * Mathf.Sin(angle * Mathf.Deg2Rad) / Mathf.Max(2f, to.magnitude);
            return new GroundInput
            {
                Steer = StickForCurvature(curvature, bike.Speed),
                Throttle = Mathf.Clamp01((targetSpeed - bike.Speed) * .49f + .12f),
                Brake = Mathf.Clamp01((bike.Speed - targetSpeed) * .45f)
            };
        }

        public void Step(GroundInput input, float dt)
        {
            GroundTuning tuning = DevPanel.Settings.MotorcycleHandling;
            Quaternion attitude = Body.rotation;
            Vector3 up = attitude * Vector3.up;
            Vector3 forward = attitude * Vector3.forward;
            Vector3 gravityUp = Vector3.ProjectOnPlane(Vector3.up, forward).normalized;
            Lean = -Vector3.SignedAngle(gravityUp, up, forward);
            if (Mathf.Abs(Lean) > 80f || Vector3.Dot(up, Vector3.up) < .1f)
                Fallen = true;
            if (Fallen)
                input = default;

            Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);
            Vector3 velocity = Body.linearVelocity;
            float along = Vector3.Dot(velocity, flatForward);
            float speed = Mathf.Max(0f, along);

            float targetWeight = input.RiderWeight;
            if (Mathf.Abs(targetWeight) < .05f)
                targetWeight = -.24f * input.Brake;
            weight = Mathf.MoveTowards(weight, targetWeight, dt * 4f);
            Tuck = Mathf.Clamp01(weight) * Mathf.InverseLerp(5f, 13f, speed);

            SampleTire(front, forward);
            SampleTire(rear, forward);
            Contacts = (front.Load > 0f ? 1 : 0) + (rear.Load > 0f ? 1 : 0);
            GroundSession.ApplyContactWeight(Body, Contacts, 2);
            float load = front.Load + rear.Load;
            Vector3 contact = load > 0f ? (front.Point * front.Load + rear.Point * rear.Load) / load : Body.worldCenterOfMass;
            Vector3 roadNormal = load > 0f ? (front.Normal * front.Load + rear.Normal * rear.Load).normalized : Vector3.up;
            float surface = load > 0f ? (front.Surface * front.Load + rear.Surface * rear.Load) / load : 1f;
            float grounded = Mathf.Clamp01(load / (Mass * 9.81f * .35f));

            if (Fallen)
            {
                // Down and sliding: the tyres and bodywork scrub the speed off.
                if (load > 0f)
                    Body.AddForceAtPosition(-velocity * Mass * 1.6f, contact);
                steerAngle = Mathf.MoveTowards(steerAngle, 0f, dt * 90f);
                Gearing(speed, 0f);
                SpinWheels(along, dt);
                return;
            }

            float response = tuning.Get(GroundChannel.Response);
            float gripScale = tuning.Get(GroundChannel.Grip);
            // Arcade grip in g: ground course asphalt (1.37) gives about 4 g, gravel much less.
            float grip = 3.5f * surface * gripScale;

            // Line: the stick asks for a curvature; the lateral acceleration it implies is rate limited so
            // the bike flicks from full lean one way to the other in well under a quarter of a second.
            float command = Mathf.Sign(input.Steer) * Mathf.Pow(Mathf.Abs(input.Steer), StickExponent);
            float strength = tuning.MotorcycleTurnStrength(speed);
            float boost = input.Handbrake ? Mathf.Lerp(1.35f, 1f, Mathf.InverseLerp(10f, 30f, speed)) : 1f;
            float wanted = command * MaxCurvature(speed) * strength * boost * Mathf.Max(speed * speed, 1f);
            wanted = Mathf.Clamp(wanted, -grip * 9.81f, grip * 9.81f);
            lateralCommand = Mathf.MoveTowards(lateralCommand, wanted, dt * 320f * response);
            curvature = lateralCommand / Mathf.Max(speed * speed, 1f);

            // Lean: bank into the asked-for acceleration (relative to the road, so banking adds to it), and
            // hold it actively. Below walking pace the bike's balancing keeps it upright.
            float leanAngle = Mathf.Clamp(Mathf.Atan2(lateralCommand, 9.81f) * Mathf.Rad2Deg, -MaxLean, MaxLean);
            // On a banked turn the lean is measured from the road, but never past 68 degrees from upright.
            float bank = Vector3.SignedAngle(gravityUp, Vector3.ProjectOnPlane(roadNormal, forward), forward);
            if (speed < 4f)
                leanAngle *= Mathf.InverseLerp(1f, 4f, speed);
            Vector3 roadUp = Vector3.ProjectOnPlane(roadNormal, forward);
            roadUp = Contacts > 0 && roadUp.sqrMagnitude > .25f ? roadUp.normalized : gravityUp;
            if (Contacts > 0)
                leanAngle = Mathf.Clamp(leanAngle, bank - 68f, bank + 68f);
            Vector3 leanUp = Quaternion.AngleAxis(-leanAngle, forward) * roadUp;
            float rollError = Vector3.SignedAngle(up, leanUp, forward) * Mathf.Deg2Rad;
            float rollRate = Vector3.Dot(Body.angularVelocity, forward);
            float rollTorque = Mathf.Clamp(rollError * 9000f - rollRate * 1350f, -7000f, 7000f) * Mathf.Lerp(.35f, 1f, grounded);
            Body.AddTorque(forward * rollTorque);

            // Pitch: keep the chassis level with the road, so ramps, crests and jumps land flat.
            Vector3 pitchAxis = attitude * Vector3.right;
            Vector3 roadForward = Vector3.ProjectOnPlane(forward, Contacts > 0 ? roadNormal : Vector3.up).normalized;
            float pitchError = Vector3.SignedAngle(forward, roadForward, pitchAxis) * Mathf.Deg2Rad;
            float pitchRate = Vector3.Dot(Body.angularVelocity, pitchAxis);
            Body.AddTorque(pitchAxis * Mathf.Clamp(pitchError * (Contacts > 0 ? 900f : 2200f) - pitchRate * 260f, -2500f, 2500f));

            // Yaw: turn the heading at the rate the line needs; the tyres keep the motion on the heading.
            float yawRate = Vector3.Dot(Body.angularVelocity, Vector3.up);
            float targetYaw = curvature * along;
            if (Contacts > 0)
                Body.AddTorque(Vector3.up * Mathf.Clamp((targetYaw - yawRate) * 1100f, -4500f, 4500f) * grounded);

            // Tyres: lateral force bends the path onto the heading (centripetal plus slip correction); drive and
            // brakes take the grip that is left.
            float slip = Vector3.Dot(velocity, flatRight);
            float available = grip * load;
            float lateral = Mathf.Clamp(Mass * (along * yawRate) - slip * Mass * 9f, -available, available);
            float spare = Mathf.Sqrt(Mathf.Max(0f, available * available - lateral * lateral));

            Gearing(speed, input.Throttle);
            float power = tuning.Get(GroundChannel.Power);
            float drive = input.Throttle * Mathf.Min(PeakDrive * power, Power * power / Mathf.Max(speed, 1f));
            // Soften the drive as the front rises, so full throttle never loops the bike.
            if (FrontLight)
                drive *= .6f;
            drive = Mathf.Min(drive, Mathf.Max(spare, available * .3f)) * Mathf.Clamp01(rear.Load / 200f + .2f);
            float brake = (input.Brake * BrakeDecel * tuning.Get(GroundChannel.Brakes) +
                (input.Handbrake ? 3.5f * tuning.Get(GroundChannel.RearBrake) : 0f)) * Mass;
            brake = Mathf.Min(brake, Mathf.Max(spare, available * .5f));
            // As the rear goes light under hard braking, ease the brakes as a rider would.
            brake *= Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(60f, 320f, rear.Load));
            float longitudinal = drive - (Mathf.Abs(along) > .6f ? Mathf.Sign(along) * brake : along * Mass * 12f * input.Brake);
            if (load > 0f)
            {
                // Applied a little above the road: the chassis still squats and dives, without stoppies.
                Vector3 ahead = Vector3.ProjectOnPlane(flatForward, roadNormal).normalized;
                Vector3 side = Vector3.Cross(roadNormal, ahead);
                // Straight below the centre of mass, so the tyre forces add no yaw of their own.
                Vector3 centre = Body.worldCenterOfMass;
                Vector3 below = centre - roadNormal * Vector3.Dot(centre - contact, roadNormal);
                // Lateral force low (it balances the lean); drive and brakes close to the centre of mass, so the
                // chassis squats and dives a little but never wheelies or stoppies over.
                Body.AddForceAtPosition(side * lateral * grounded, Vector3.Lerp(below, centre, .8f));
                Body.AddForceAtPosition(ahead * longitudinal * grounded, Vector3.Lerp(below, centre, .85f));
            }

            float aero = Mathf.Lerp(AeroUpright, AeroTucked, Tuck);
            Body.AddForce(-velocity * (RollingDrag + aero * Speed));

            float leanSteer = Mathf.Atan(Wheelbase * curvature) * Mathf.Rad2Deg;
            steerAngle = Mathf.MoveTowards(steerAngle, Mathf.Clamp(leanSteer, -30f, 30f), dt * 220f);
            SpinWheels(along, dt);
        }

        private void Gearing(float speed, float throttle)
        {
            while (gear < GearTop.Length - 1 && speed > GearTop[gear])
                gear++;
            while (gear > 0 && speed < GearTop[gear - 1] - 3f)
                gear--;
            float low = gear == 0 ? 0f : GearTop[gear - 1] - 3f;
            float high = gear == GearTop.Length - 1 ? 95f : GearTop[gear];
            float band = Mathf.Clamp01((speed - low) / Mathf.Max(1f, high - low));
            float idle = Mathf.Lerp(1400f, 3400f, throttle);
            EngineRpm = Mathf.Max(idle, Mathf.Lerp(gear == 0 ? 1400f : 7200f, 11800f, band));
        }

        private void SpinWheels(float along, float dt)
        {
            front.Spin = Mathf.Repeat(front.Spin + along / FrontRadius * dt * Mathf.Rad2Deg, 360f);
            rear.Spin = Mathf.Repeat(rear.Spin + along / RearRadius * dt * Mathf.Rad2Deg, 360f);
        }

        private void SampleTire(Tire tire, Vector3 forward)
        {
            Vector3 mount = Body.position + Body.rotation * tire.Mount;
            Vector3 up = Body.rotation * Vector3.up;
            float weightSum = 0f, length = 0f, grip = 0f;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            Vector3 tread = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            float lowest = float.PositiveInfinity;
            for (int sample = -1; sample <= 1; sample++)
            {
                Vector3 origin = mount + Vector3.up * .24f + tread * (sample * .11f);
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, Travel + tire.Radius + .6f,
                    ~0, QueryTriggerInteraction.Ignore);
                int best = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!course.IsSurface(hits[i].collider) || hits[i].normal.y < .48f)
                        continue;
                    if (best < 0 || hits[i].distance < hits[best].distance)
                        best = i;
                }

                if (best < 0)
                    continue;
                RaycastHit hit = hits[best];
                float sampleWeight = sample == 0 ? 2f : 1f;
                // A leaned, round-section tyre touches down closer to the hub. (The handling is tuned on this simple
                // model; the drawn bike is settled onto the tyres' true round profile in PrepareDraw.)
                float camber = Mathf.Abs(Vector3.Dot(Vector3.ProjectOnPlane(hit.normal, forward).normalized, up));
                float loadedRadius = tire.Radius - .1f * (1f - camber);
                float drop = hit.distance - loadedRadius - .24f;
                length += Mathf.Max(0f, drop) * sampleWeight;
                lowest = Mathf.Min(lowest, drop);
                normal += hit.normal * sampleWeight;
                point += hit.point * sampleWeight;
                grip += course.Grip(hit.collider) * sampleWeight;
                weightSum += sampleWeight;
            }
            tire.Lowest = lowest;
            float reach = weightSum > 0f ? length / weightSum : float.PositiveInfinity;
            tire.Length = Mathf.Min(Travel, reach);
            tire.Load = 0f;
            if (reach >= Travel)
                return;

            tire.Point = point / weightSum;
            tire.Normal = normal.normalized;
            tire.Surface = grip / weightSum;
            float velocity = Vector3.Dot(Body.GetPointVelocity(mount), tire.Normal);
            // A bump stop over the last 5 cm, so hard landings do not bottom the tyre into the ground.
            float bump = Mathf.Max(0f, BumpStop - tire.Length) * 250000f;
            tire.Load = Mathf.Clamp((Travel - tire.Length) * tire.Spring + bump - velocity * tire.Damper, 0f, 24000f);
            Body.AddForceAtPosition(tire.Normal * tire.Load, tire.Point);
        }

        internal void Hit(Collision collision)
        {
            // Arcade: glancing wall hits scrub speed; only a hard square impact puts the rider down.
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 normal = collision.GetContact(i).normal;
                if (Mathf.Abs(normal.y) < .65f && Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)) > 16f)
                {
                    Fallen = true;
                    return;
                }
            }
        }

        public void DrawWheels(Transform[] models)
        {
            MotorcycleView.Draw(this, models);
            if (rider == null)
                return;
            rider.localPosition = seat + new Vector3(Mathf.Sin(Lean * Mathf.Deg2Rad) * .04f, -.03f * Tuck, .03f * weight);
            rider.localRotation = seatRotation * Quaternion.Euler(6f * Tuck, 0f, -Lean * .12f);
        }
    }
}
