using UnityEngine;

namespace BurnWindow
{
    internal sealed class MotorcycleDriving : IGroundVehicle
    {
        internal const string Name = "MR-12 Road Sport";
        internal const float Radius = .322f;
        internal const float HalfWheelbase = .745f;
        private const float Travel = .39f;
        private const float WheelInertia = .61f;
        private const float Reduction = 4.72f;
        private const float ShiftTime = .115f;
        private static readonly float[] Ratios = { 2.57f, 1.94f, 1.57f, 1.31f, 1.14f, 1f };
        private readonly Tire front = new(HalfWheelbase, .40f, 25200f, 2050f);
        private readonly Tire rear = new(-HalfWheelbase, .39f, 23600f, 1950f);
        private readonly IGroundSurface course;
        private readonly Transform rider;
        private readonly Vector3 saddle;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private float weight, shiftTimer, desiredLateral, steerAngle, slidingFor, fastCornerDemand;
        private int gear;

        private sealed class Tire
        {
            internal readonly Vector3 Mount;
            internal readonly float Spring, Damper;
            internal Vector3 Point, Normal;
            internal float Length, Load, Surface, Omega, Spin, SlipAngle;

            internal Tire(float position, float height, float spring, float damper)
            {
                Mount = new Vector3(0f, height, position);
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

        internal MotorcycleDriving(GameObject host, IGroundSurface course, Transform rider)
        {
            this.course = course;
            this.rider = rider;
            saddle = rider.localPosition;
            Body = host.AddComponent<Rigidbody>();
            Body.mass = 241f;
            Body.centerOfMass = new Vector3(0f, .55f, .075f);
            Body.inertiaTensor = new Vector3(68f, 74f, 42f);
            Body.inertiaTensorRotation = Quaternion.identity;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.angularDamping = .18f;
            Body.maxAngularVelocity = 11f;
        }

        public void Reset(Vector3 position, Quaternion rotation, float speed = 0f)
        {
            Body.position = position;
            Body.rotation = rotation;
            Body.linearVelocity = rotation * Vector3.forward * speed;
            Body.angularVelocity = Vector3.zero;
            Body.centerOfMass = new Vector3(0f, .55f, .075f);
            weight = shiftTimer = desiredLateral = steerAngle = slidingFor = fastCornerDemand = Lean = Tuck = 0f;
            gear = Contacts = 0;
            EngineRpm = 1400f;
            Fallen = false;
            ResetTire(front, speed);
            ResetTire(rear, speed);
        }

        private static void ResetTire(Tire tire, float speed)
        {
            tire.Length = .335f;
            tire.Load = tire.Spin = tire.SlipAngle = 0f;
            tire.Omega = speed / Radius;
        }

        public void Step(GroundInput input, float dt)
        {
            GroundTuning tuning = DevPanel.Settings.MotorcycleHandling;
            Quaternion attitude = Body.rotation;
            Vector3 up = attitude * Vector3.up;
            Vector3 forward = attitude * Vector3.forward;
            Vector3 gravityUp = Vector3.ProjectOnPlane(Vector3.up, forward).normalized;
            float forwardSpeed = Mathf.Max(0f, Vector3.Dot(Body.linearVelocity, forward));
            Lean = -Vector3.SignedAngle(gravityUp, up, forward);
            if (Mathf.Abs(Lean) > 69f)
                Fallen = true;

            float targetWeight = Fallen ? 0f : input.RiderWeight;
            if (Mathf.Abs(targetWeight) < .05f)
                targetWeight = -.24f * input.Brake;
            weight = Mathf.MoveTowards(weight, targetWeight, dt * 4f);
            Tuck = Mathf.Clamp01(weight) * Mathf.InverseLerp(5f, 13f, forwardSpeed);
            if (!Fallen)
                Body.centerOfMass = new Vector3(0f, .55f - .07f * Tuck, .075f + .136f * weight);

            SampleTire(front, up, forward, Quaternion.AngleAxis(steerAngle, up) * forward);
            SampleTire(rear, up, forward, forward);
            Contacts = (front.Load > 0f ? 1 : 0) + (rear.Load > 0f ? 1 : 0);
            GroundSession.ApplyContactWeight(Body, Contacts, 2);
            float support = Mathf.Clamp01((front.Load + rear.Load) / 1550f);
            if (Fallen)
            {
                input = default;
                steerAngle = fastCornerDemand = 0f;
            }
            else
                ControlLean(input.Steer, forwardSpeed, forward, up, gravityUp, support, dt, tuning);

            // Linked braking follows load transfer and eases off before the unloaded rear starts to rise.
            float rearShare = Mathf.Lerp(.08f, .27f, Mathf.InverseLerp(100f, 1100f, rear.Load));
            float brakeBudget = Body.mass * 7.5f * Radius * input.Brake * tuning.Get(GroundChannel.Brakes);
            float frontBrake = brakeBudget * (1f - rearShare);
            float rearBrake = brakeBudget * rearShare + (input.Handbrake ? 330f * tuning.Get(GroundChannel.RearBrake) : 0f);
            if (front.Load > 400f && rear.Load < 310f && Vector3.Dot(forward, front.Normal) < -.055f)
                frontBrake *= .69f;

            float pitch = rear.Load > 0f ? Vector3.Dot(forward, rear.Normal) : forward.y;
            if (!Fallen && rear.Load > 0f && front.Load < 390f && pitch > .045f)
            {
                Vector3 pitchAxis = attitude * Vector3.right;
                float pitchRate = Vector3.Dot(Body.angularVelocity, pitchAxis);
                float riderCorrection = Mathf.Clamp((pitch - .045f) * 640f - pitchRate * 90f, 0f, 240f);
                Body.AddTorque(pitchAxis * riderCorrection);
            }
            float frontSupport = Mathf.Clamp01(front.Load / 620f);
            float cornerLoad = Mathf.Clamp01(Mathf.Abs(fastCornerDemand));
            float cornerPower = Mathf.Lerp(1f, Mathf.Lerp(.32f, 1f, frontSupport), cornerLoad);
            float drive = DriveTorque(input.Throttle * cornerPower, forwardSpeed, pitch, dt, tuning.Get(GroundChannel.Power));
            float gripScale = tuning.Get(GroundChannel.Grip);
            float cornerForce = fastCornerDemand * Mathf.Lerp(.37f, 1f, frontSupport);
            float tireRoll = ApplyTire(front, Quaternion.AngleAxis(steerAngle, up) * forward, forward, 0f, frontBrake,
                linkedBrake: !Fallen, dt, gripScale, cornerForce);
            tireRoll += ApplyTire(rear, forward, forward, drive, rearBrake, linkedBrake: !input.Handbrake && !Fallen, dt, gripScale, cornerForce);
            if (!Fallen)
            {
                // Represent the rider correcting disturbances from the contact patches through bars and body weight.
                // Leave part of the moment in the chassis, with limited authority on one tire.
                float authority = Contacts == 2 ? .76f : .38f;
                Body.AddTorque(-forward * Mathf.Clamp(tireRoll * authority * support, -980f, 980f));
            }

            bool sliding = Mathf.Abs(Lean) > 46f &&
                ((front.Load > 150f && Mathf.Abs(front.SlipAngle) > .42f) ||
                 (rear.Load > 150f && Mathf.Abs(rear.SlipAngle) > .48f));
            slidingFor = sliding ? slidingFor + dt : Mathf.Max(0f, slidingFor - 2f * dt);
            if (slidingFor > .39f)
                Fallen = true;

            float drag = Mathf.Lerp(.39f, .26f, Tuck);
            Body.AddForce(-Body.linearVelocity * (2.8f + drag * Speed));
        }

        private void ControlLean(float stick, float speed, Vector3 forward, Vector3 up,
            Vector3 gravityUp, float support, float dt, GroundTuning tuning)
        {
            float command = Mathf.Sign(stick) * Mathf.Pow(Mathf.Abs(stick), 1.12f);
            float wheelbase = 2f * HalfWheelbase;
            float lateralLimit = Mathf.Lerp(7.7f, 11.55f, Mathf.InverseLerp(7f, 23f, speed));
            float curvature = command * Mathf.Min(.37f, lateralLimit / Mathf.Max(1f, speed * speed));
            float response = tuning.Get(GroundChannel.Response);
            desiredLateral = Mathf.MoveTowards(desiredLateral, curvature * speed * speed, dt * 27f * response);
            Vector3 leanUp = (9.81f * gravityUp + desiredLateral * Vector3.Cross(gravityUp, forward)).normalized;
            Vector3 roadNormal = (front.Normal * front.Load + rear.Normal * rear.Load).normalized;
            if (support > .05f && roadNormal.sqrMagnitude > .5f)
            {
                Vector3 roadUp = Vector3.ProjectOnPlane(roadNormal, forward).normalized;
                float relativeLean = Vector3.SignedAngle(roadUp, leanUp, forward);
                leanUp = Quaternion.AngleAxis(Mathf.Clamp(relativeLean, -52f, 52f), forward) * roadUp;
            }
            float error = Vector3.SignedAngle(up, leanUp, forward) * Mathf.Deg2Rad;
            float rollRate = Vector3.Dot(Body.angularVelocity, forward);
            float damping = Mathf.Lerp(855f, 665f, Mathf.InverseLerp(2f, 13f, speed));
            float torque = Mathf.Clamp(error * 3550f - rollRate * damping, -2350f, 2350f);
            float tireAuthority = front.Load > 100f ? 1f : .53f;
            Body.AddTorque(forward * (torque * support * tireAuthority));

            float yawRate = Vector3.Dot(Body.angularVelocity, gravityUp);
            // Keep the lean target independent of the additional steering and cornering demand at speed.
            float fast = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 39f, speed));
            float turnGain = Mathf.Lerp(1.22f, 1.68f, fast) * tuning.MotorcycleTurnStrength(speed);
            float turnCurvature = curvature * turnGain;
            float cornerDemand = Mathf.Clamp(turnCurvature * speed * speed / 9.81f, -1.7f, 1.7f) * fast;
            fastCornerDemand = Mathf.MoveTowards(fastCornerDemand, cornerDemand, dt * 5.6f * response);
            float targetYawRate = turnCurvature * speed;
            float feedback = Mathf.InverseLerp(4f, 12f, speed);
            float yawLimit = Mathf.Lerp(415f, 555f, fast);
            float yawCorrection = Mathf.Clamp((targetYawRate - yawRate) * Mathf.Lerp(365f, 490f, fast), -yawLimit, yawLimit);
            float frontSupport = Mathf.Clamp01(front.Load / 750f);
            float surfaceAuthority = Mathf.Clamp01(front.Surface / 1.25f);
            Body.AddTorque(gravityUp * (yawCorrection * frontSupport * feedback * surfaceAuthority));
            float steer = Mathf.Atan(wheelbase * turnCurvature) + feedback *
                (.105f * (targetYawRate - yawRate) + .014f * error);
            float lockAngle = Mathf.Lerp(30f, 7f, Mathf.InverseLerp(6f, 35f, speed)) * turnGain;
            steerAngle = Mathf.MoveTowards(steerAngle, Mathf.Clamp(steer * Mathf.Rad2Deg, -lockAngle, lockAngle), dt * 130f * response);
        }

        private void SampleTire(Tire tire, Vector3 up, Vector3 forward, Vector3 heading)
        {
            Vector3 mount = Body.position + Body.rotation * tire.Mount;
            float weightSum = 0f, length = 0f, grip = 0f;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            Vector3 tread = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
            for (int sample = -1; sample <= 1; sample++)
            {
                Vector3 origin = mount + Vector3.up * .24f + tread * (sample * .11f);
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, Travel + Radius + .24f,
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
                float camber = Mathf.Abs(Vector3.Dot(
                    Vector3.ProjectOnPlane(hit.normal, forward).normalized, up));
                float loadedRadius = Radius - .12f * (1f - camber);
                length += Mathf.Max(0f, hit.distance - loadedRadius - .24f) * sampleWeight;
                normal += hit.normal * sampleWeight;
                point += hit.point * sampleWeight;
                grip += course.Grip(hit.collider) * sampleWeight;
                weightSum += sampleWeight;
            }
            tire.Length = weightSum > 0f ? length / weightSum : Travel;
            tire.Load = 0f;
            if (weightSum <= 0f || Fallen)
                return;

            tire.Point = point / weightSum;
            tire.Normal = normal.normalized;
            tire.Surface = grip / weightSum;
            float velocity = Vector3.Dot(Body.GetPointVelocity(mount), tire.Normal);
            tire.Load = Mathf.Clamp((Travel - tire.Length) * tire.Spring - velocity * tire.Damper, 0f, 6200f);
        }

        private float DriveTorque(float throttle, float forwardSpeed, float pitch, float dt, float powerScale)
        {
            float axleRpm = Mathf.Abs(rear.Omega) * 60f / (2f * Mathf.PI);
            float ratio = Ratios[gear] * Reduction;
            float coupled = axleRpm * ratio;
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            if (shiftTimer <= 0f)
            {
                int previous = gear;
                if (coupled > 10600f && gear < Ratios.Length - 1) gear++;
                else if (coupled < 5700f && gear > 0) gear--;
                if (gear != previous)
                {
                    ratio = Ratios[gear] * Reduction;
                    coupled = axleRpm * ratio;
                    shiftTimer = ShiftTime;
                }
            }

            EngineRpm = Mathf.Clamp(Mathf.Max(1400f + throttle * 2100f, coupled), 1400f, 11800f);
            float engineTorque = Mathf.Lerp(74f, 119f, Mathf.InverseLerp(1800f, 7550f, EngineRpm)) *
                Mathf.Lerp(1f, .76f, Mathf.InverseLerp(8900f, 11600f, EngineRpm));
            float shift = Mathf.Lerp(.28f, 1f, 1f - shiftTimer / ShiftTime);
            float limiter = 1f - Mathf.InverseLerp(11150f, 11800f, coupled);
            // Control launch wheelspin and soften drive as the front rises, before the fork loses support.
            float wheelspin = rear.Omega * Radius - forwardSpeed;
            float traction = Mathf.Lerp(1f, .34f, Mathf.InverseLerp(1.1f, 5.5f, wheelspin));
            float lift = Mathf.InverseLerp(.065f, .23f, pitch);
            float torqueLimit = Radius * Body.mass * (9.65f - 5.5f * lift);
            float request = ratio * engineTorque * .91f * shift * limiter;
            float leanTraction = 1f - .38f * Mathf.InverseLerp(19f, 50f, Mathf.Abs(Lean));
            return Mathf.Min(request * traction * powerScale, torqueLimit) * throttle * leanTraction;
        }

        private float ApplyTire(Tire tire, Vector3 heading, Vector3 forward, float drive, float brake, bool linkedBrake, float dt, float gripScale, float cornerDemand)
        {
            tire.SlipAngle = 0f;
            if (tire.Load <= 0f)
            {
                tire.Omega = Mathf.MoveTowards(tire.Omega + drive * dt / WheelInertia, 0f, brake * dt / WheelInertia);
                tire.Omega = Mathf.Clamp(tire.Omega, -200f, 265f);
                tire.Spin = Mathf.Repeat(tire.Spin + tire.Omega * dt * Mathf.Rad2Deg, 360f);
                return 0f;
            }

            heading = Vector3.ProjectOnPlane(heading, tire.Normal).normalized;
            Vector3 side = Vector3.Cross(tire.Normal, heading);
            Vector3 velocity = Body.GetPointVelocity(tire.Point);
            float along = Vector3.Dot(velocity, heading);
            float lateral = Vector3.Dot(velocity, side);
            tire.SlipAngle = Mathf.Atan2(lateral, Mathf.Max(2f, Mathf.Abs(along)));
            float grip = tire.Load * tire.Surface * gripScale *
                Mathf.Clamp(1f - .08f * (tire.Load / 1200f - 1f), .77f, 1.12f);
            float camber = -Vector3.Dot(Body.rotation * Vector3.up, side);
            float slipForce = -(float)System.Math.Tanh(tire.SlipAngle * 8.1f + .38f * camber) * grip;
            float roadSupport = Mathf.InverseLerp(.58f, 1.32f, tire.Surface);
            float cornerForce = cornerDemand * tire.Load * .90f * roadSupport;
            float lateralForce = Mathf.Clamp(slipForce + cornerForce, -.98f * grip, .98f * grip);
            float available = Mathf.Sqrt(Mathf.Max(0f, grip * grip - lateralForce * lateralForce));
            if (linkedBrake && Mathf.Abs(along) > 2.5f)
                brake = Mathf.Min(brake, available * Radius * .97f);

            // Reserve lateral grip on fast corners before spending the remainder on rear-wheel drive.
            float cornerPriority = Mathf.Clamp01(Mathf.Abs(cornerDemand) * roadSupport);
            drive = Mathf.Lerp(drive, Mathf.Min(drive, available * Radius), cornerPriority);

            float freeOmega = Mathf.MoveTowards(tire.Omega + drive * dt / WheelInertia, 0f, brake * dt / WheelInertia);
            float stiffness = 8600f / Mathf.Max(2.1f, Mathf.Abs(along));
            float longForce = (freeOmega * Radius - along) * stiffness /
                (1f + stiffness * Radius * Radius * dt / WheelInertia);
            float scale = grip / Mathf.Max(grip, new Vector2(longForce, lateralForce).magnitude);
            longForce *= scale;
            lateralForce *= scale;
            tire.Omega = Mathf.Clamp(freeOmega - longForce * Radius * dt / WheelInertia, -200f, 265f);
            tire.Spin = Mathf.Repeat(tire.Spin + tire.Omega * dt * Mathf.Rad2Deg, 360f);

            Vector3 force = tire.Normal * tire.Load + heading *
                (longForce - Mathf.Clamp(along * 4f, -tire.Load * .018f, tire.Load * .018f)) + side * lateralForce;
            Body.AddForceAtPosition(force, tire.Point);
            return Vector3.Dot(Vector3.Cross(tire.Point - Body.worldCenterOfMass, force), forward);
        }

        internal void Hit(Collision collision)
        {
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 normal = collision.GetContact(i).normal;
                if (Mathf.Abs(normal.y) < .65f && Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)) > 10.5f)
                {
                    Fallen = true;
                    return;
                }
            }
        }

        public void DrawWheels(Transform[] models)
        {
            DrawTire(front, models[0], steerAngle);
            DrawTire(rear, models[1], 0f);
            float pitch = Fallen ? 15f : 13f + weight * 19f;
            rider.localPosition = saddle + new Vector3(Mathf.Sin(Lean * Mathf.Deg2Rad) * .11f, -.06f * Tuck, weight * .115f);
            rider.localRotation = Quaternion.Euler(pitch, 0f, -Lean * .23f);
        }

        private void DrawTire(Tire tire, Transform model, float steer)
        {
            Vector3 localDrop = Quaternion.Inverse(Body.rotation) * (Vector3.down * tire.Length);
            model.localPosition = tire.Mount + localDrop;
            model.localRotation = Quaternion.Euler(0f, steer, 0f) * Quaternion.Euler(tire.Spin, 0f, 0f);
        }
    }
}
