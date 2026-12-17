using UnityEngine;

namespace BurnWindow
{
    internal struct GroundInput
    {
        internal float Steer, Throttle, Brake;
        internal float RiderWeight;
        internal bool Handbrake, Reverse;
    }

    internal interface IGroundSurface
    {
        bool IsSurface(Collider collider);
        float Grip(Collider collider);
    }

    internal interface IGroundVehicle
    {
        Rigidbody Body { get; }
        float Speed { get; }
        string Gear { get; }
        float EngineRpm { get; }
        int Contacts { get; }
        void Reset(Vector3 position, Quaternion rotation, float speed = 0f);
        void Step(GroundInput input, float dt);
        void DrawWheels(Transform[] models);
    }

    // A sprung rigid body with four independently loaded tires and a rear-wheel drivetrain.
    internal sealed class GroundDriving : IGroundVehicle
    {
        internal const float Radius = .36f;
        internal const float HalfTrack = .86f;
        internal const float HalfWheelbase = 1.35f;
        private const float Travel = .38f;
        private const float RollCenterHeight = .16f;
        private const float RollDamper = 1100f;
        private const float WheelInertia = 1.55f;
        private const float FinalDrive = 3.72f;
        private const float ShiftTime = .125f;
        private static readonly float[] Ratios = { 3.13f, 2.15f, 1.57f, 1.19f, .94f, .77f };
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly IGroundSurface course;
        private readonly Wheel[] wheels = { new(), new(), new(), new() };
        private float shiftTimer;
        private float steering;
        private int gear;
        private bool reverse;

        private sealed class Wheel
        {
            internal Vector3 Mount, Point, Normal;
            internal float Length, Load, Surface, Omega, Angle, Steer;
        }

        public Rigidbody Body { get; }
        public float Speed => Body.linearVelocity.magnitude;
        public string Gear => reverse ? "R" : (gear + 1).ToString();
        public int Contacts { get; private set; }
        internal float RearSlip { get; private set; }
        public float EngineRpm { get; private set; }

        internal GroundDriving(GameObject car, IGroundSurface course)
        {
            this.course = course;
            Body = car.AddComponent<Rigidbody>();
            Body.mass = 1280f;
            Body.centerOfMass = new Vector3(0f, .36f, .03f);
            Body.inertiaTensor = new Vector3(2150f, 2360f, 770f);
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.angularDamping = .15f;
            Body.maxAngularVelocity = 14f;

            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].Mount = new Vector3(i % 2 == 0 ? -HalfTrack : HalfTrack, .43f,
                    i < 2 ? HalfWheelbase : -HalfWheelbase);
            }
        }

        public void Reset(Vector3 position, Quaternion rotation, float speed = 0f)
        {
            Body.position = position;
            Body.rotation = rotation;
            Body.linearVelocity = rotation * Vector3.forward * speed;
            Body.angularVelocity = Vector3.zero;
            gear = 0;
            steering = shiftTimer = RearSlip = 0f;
            reverse = false;
            EngineRpm = 1000f;
            Contacts = 0;
            foreach (Wheel wheel in wheels)
            {
                wheel.Angle = wheel.Steer = wheel.Load = 0f;
                wheel.Omega = speed / Radius;
                wheel.Length = .29f;
            }
        }

        public void Step(GroundInput input, float dt)
        {
            Vector3 up = Body.rotation * Vector3.up;
            Vector3 forward = Body.rotation * Vector3.forward;
            float signedSpeed = Vector3.Dot(Body.linearVelocity, forward);
            reverse = input.Reverse && (reverse || signedSpeed < 1.2f);
            if (reverse)
                gear = 0;

            GroundTuning tuning = DevPanel.Settings.CarHandling;
            float lockAngle = Mathf.Lerp(34f, 9f, Mathf.InverseLerp(8f, 55f, Speed)) * tuning.Get(GroundChannel.Steering);
            float response = Mathf.Sign(input.Steer) * Mathf.Pow(Mathf.Abs(input.Steer), 1.25f);
            float steerRate = Mathf.Lerp(138f, 68f, Mathf.InverseLerp(8f, 49f, Speed)) * tuning.Get(GroundChannel.Response);
            steering = Mathf.MoveTowards(steering, lockAngle * response, dt * steerRate);
            Contacts = 0;
            RearSlip = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                wheel.Steer = i < 2 ? Ackermann(steering, wheel.Mount.x) : 0f;
                FindContact(wheel, up, Quaternion.AngleAxis(wheel.Steer, up) * forward);
                if (wheel.Load > 0f)
                    Contacts++;
            }

            float frontTransfer = AntiRoll(wheels[0], wheels[1], 11500f);
            float rearTransfer = AntiRoll(wheels[2], wheels[3], 7800f);
            float wheelTorque = DriveTorque(input, dt) * tuning.Get(GroundChannel.Power);
            float gripScale = tuning.Get(GroundChannel.Grip);
            float brakeScale = tuning.Get(GroundChannel.Brakes);
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                bool rear = i >= 2;
                float brake = input.Brake;
                if (signedSpeed < -.8f && !reverse && input.Throttle > 0f)
                    brake = Mathf.Max(brake, input.Throttle);
                if (!reverse && input.Reverse)
                    brake = 1f;

                float brakeTorque = brake * (rear ? 920f : 1660f) * brakeScale;
                if (rear && input.Handbrake)
                    brakeTorque += 3000f * tuning.Get(GroundChannel.RearBrake);
                float drive = rear && (reverse || signedSpeed >= -.8f) ? wheelTorque : 0f;
                float transfer = (rear ? rearTransfer : frontTransfer) * (i % 2 == 0 ? 1f : -1f);
                ApplyTire(wheel, wheel.Load + transfer, drive, brakeTorque, forward, up, dt, rear, gripScale);
            }

            float leftLoad = wheels[0].Load + wheels[2].Load;
            float rightLoad = wheels[1].Load + wheels[3].Load;
            float rollSupport = Mathf.Clamp01(Mathf.Min(leftLoad, rightLoad) / 2600f);
            float rollRate = Vector3.Dot(Body.angularVelocity, forward);
            Body.AddTorque(-forward * (rollRate * RollDamper * rollSupport));
            Body.AddForce(-Body.linearVelocity * (20f + .355f * Speed));
            if (Contacts > 1)
                Body.AddForce(-up * (.85f * Speed * Speed));
        }

        private static float Ackermann(float angle, float x)
        {
            if (Mathf.Abs(angle) < .1f)
                return angle;
            float turnRadius = 2f * HalfWheelbase / Mathf.Tan(angle * Mathf.Deg2Rad);
            return Mathf.Atan(2f * HalfWheelbase / (turnRadius - x)) * Mathf.Rad2Deg;
        }

        private void FindContact(Wheel wheel, Vector3 up, Vector3 forward)
        {
            Vector3 mount = Body.position + Body.rotation * wheel.Mount;
            float length = 0f;
            float weightSum = 0f;
            Vector3 normal = Vector3.zero;
            Vector3 point = Vector3.zero;
            float surface = 0f;

            // Sample the center and both ends of the footprint so painted curbs do not act like steps.
            for (int sample = -1; sample <= 1; sample++)
            {
                Vector3 origin = mount + up * .24f + forward * (sample * .17f);
                int count = Physics.RaycastNonAlloc(origin, -up, hits, Travel + Radius + .24f, ~0,
                    QueryTriggerInteraction.Ignore);
                int best = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!course.IsSurface(hits[i].collider) || Vector3.Dot(hits[i].normal, up) < .45f)
                        continue;
                    if (best < 0 || hits[i].distance < hits[best].distance)
                        best = i;
                }
                if (best < 0)
                    continue;

                RaycastHit hit = hits[best];
                float weight = sample == 0 ? 2f : 1f;
                weightSum += weight;
                length += Mathf.Max(0f, hit.distance - Radius - .24f) * weight;
                point += hit.point * weight;
                normal += hit.normal * weight;
                surface += course.Grip(hit.collider) * weight;
            }

            wheel.Length = weightSum > 0f ? length / weightSum : Travel;
            wheel.Load = 0f;
            if (weightSum <= 0f)
                return;

            wheel.Point = point / weightSum;
            wheel.Normal = normal.normalized;
            wheel.Surface = surface / weightSum;
            float vertical = Vector3.Dot(Body.GetPointVelocity(mount), wheel.Normal);
            float spring = 39500f * (Travel - wheel.Length);
            wheel.Load = Mathf.Clamp(spring - 4400f * vertical, 0f, 21500f);
        }

        private static float AntiRoll(Wheel left, Wheel right, float rate)
        {
            // Transfer load between the paired contact patches without adding net lift.
            if (left.Load <= 0f || right.Load <= 0f)
                return 0f;
            float transfer = (right.Length - left.Length) * rate;
            return Mathf.Clamp(transfer, -left.Load * .7f, right.Load * .7f);
        }

        private float DriveTorque(GroundInput input, float dt)
        {
            float axleRpm = Mathf.Abs(wheels[2].Omega + wheels[3].Omega) * .5f * 60f / (2f * Mathf.PI);
            float ratio = reverse ? 3.02f : Ratios[gear];
            float coupledRpm = axleRpm * ratio * FinalDrive;
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            if (!reverse && shiftTimer <= 0f)
            {
                int previous = gear;
                if (coupledRpm > 6550f && gear < Ratios.Length - 1) gear++;
                else if (coupledRpm < 3150f && gear > 0) gear--;
                if (gear != previous)
                {
                    ratio = Ratios[gear];
                    coupledRpm = axleRpm * ratio * FinalDrive;
                    shiftTimer = ShiftTime;
                }
            }

            float throttle = reverse ? 1f - input.Brake : input.Throttle;
            EngineRpm = Mathf.Clamp(Mathf.Max(1100f + throttle * 1150f, coupledRpm), 1000f, 7300f);
            float torqueCurve = Mathf.Lerp(300f, 385f, Mathf.InverseLerp(900f, 3800f, EngineRpm)) *
                Mathf.Lerp(1f, .62f, Mathf.InverseLerp(5300f, 7100f, EngineRpm));
            if (!reverse)
                torqueCurve *= Mathf.Lerp(1.09f, 1.28f, Mathf.InverseLerp(1900f, 5100f, EngineRpm));
            float limiter = 1f - Mathf.InverseLerp(reverse ? 3400f : 6900f, reverse ? 3950f : 7350f, coupledRpm);
            float shift = Mathf.Lerp(.30f, 1f, 1f - shiftTimer / ShiftTime);
            return (reverse ? -1f : 1f) * throttle * torqueCurve * ratio * FinalDrive * .44f * shift * limiter;
        }

        private void ApplyTire(Wheel wheel, float load, float drive, float brake, Vector3 forward, Vector3 up, float dt, bool rear, float gripScale)
        {
            float freeOmega = wheel.Omega + drive * dt / WheelInertia;
            freeOmega = Mathf.MoveTowards(freeOmega, 0f, brake * dt / WheelInertia);

            if (load > 0f)
            {
                Vector3 heading = Quaternion.AngleAxis(wheel.Steer, up) * forward;
                heading = Vector3.ProjectOnPlane(heading, wheel.Normal).normalized;
                Vector3 side = Vector3.Cross(wheel.Normal, heading);
                Vector3 velocity = Body.GetPointVelocity(wheel.Point);
                float longitudinal = Vector3.Dot(velocity, heading);
                float lateral = Vector3.Dot(velocity, side);
                float slip = Mathf.Atan2(lateral, Mathf.Max(2.6f, Mathf.Abs(longitudinal)));
                if (rear)
                    RearSlip = Mathf.Max(RearSlip, Mathf.Abs(slip * Mathf.Rad2Deg));

                // The longitudinal spring is solved against wheel inertia before applying the shared friction limit.
                float stiffness = 16200f / Mathf.Max(2.2f, Mathf.Abs(longitudinal));
                float longitudinalForce = (freeOmega * Radius - longitudinal) * stiffness /
                    (1f + stiffness * Radius * Radius * dt / WheelInertia);
                float lateralForce = -(float)System.Math.Tanh(slip * (rear ? 6.3f : 6.6f)) * load * 1.65f;
                float loadSensitivity = Mathf.Clamp(1.04f - .10f * (load / 3200f - 1f), .76f, 1.14f);
                float grip = load * wheel.Surface * loadSensitivity * gripScale;
                float utilization = new Vector2(longitudinalForce, lateralForce).magnitude / grip;
                float scale = 1f / Mathf.Max(1f, utilization);
                longitudinalForce *= scale;
                lateralForce *= scale;

                // Brake against contact spin as well, allowing the handbrake to hold a locked rear axle.
                wheel.Omega = freeOmega - longitudinalForce * Radius * dt / WheelInertia;
                if (brake > Mathf.Abs(drive))
                    wheel.Omega = Mathf.MoveTowards(wheel.Omega, 0f, brake * dt * .55f / WheelInertia);
                float rolling = Mathf.Clamp(longitudinal * 11f, -load * .022f, load * .022f);
                Body.AddForceAtPosition(wheel.Normal * load + heading * (longitudinalForce - rolling), wheel.Point);
                // Apply cornering load at the effective suspension roll center. Keep braking at the patch.
                Body.AddForceAtPosition(side * lateralForce, wheel.Point + wheel.Normal * RollCenterHeight);
            }
            else
                wheel.Omega = freeOmega * Mathf.Exp(-.6f * dt);

            wheel.Omega = Mathf.Clamp(wheel.Omega, -240f, 280f);
            wheel.Angle = Mathf.Repeat(wheel.Angle + wheel.Omega * dt * Mathf.Rad2Deg, 360f);
        }

        public void DrawWheels(Transform[] models)
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                models[i].localPosition = wheel.Mount - Vector3.up * wheel.Length;
                models[i].localRotation = Quaternion.Euler(0f, wheel.Steer, 0f) * Quaternion.Euler(wheel.Angle, 0f, 0f);
            }
        }
    }
}
