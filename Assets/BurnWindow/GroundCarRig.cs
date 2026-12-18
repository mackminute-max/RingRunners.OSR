using UnityEngine;

namespace BurnWindow
{
    // The physical layout of a car, read from its visual model so the physics fits the model and not the
    // other way around. Each car model can have its own wheelbase, track, wheel size and body size.
    internal sealed class GroundCarRig
    {
        // Clearance between the body collider and the ground when the suspension is fully compressed.
        private const float ColliderGroundClearance = .2f;
        private const float EarthAcceleration = 9.81f;

        internal float WheelRadius { get; }
        internal float HalfTrack { get; }
        internal float HalfWheelbase { get; }
        // Height of the wheel hubs above the body origin when the car sits at rest, as modelled.
        internal float HubHeight { get; }
        internal Bounds Body { get; }
        internal Bounds Canopy { get; }

        // hubs: FL, FR, RL, RR in body space, already centred so the axles sit at +-HalfWheelbase.
        internal GroundCarRig(Vector3[] hubs, float wheelRadius, Bounds body, Bounds canopy)
        {
            WheelRadius = wheelRadius;
            HalfTrack = (Mathf.Abs(hubs[0].x) + Mathf.Abs(hubs[1].x) + Mathf.Abs(hubs[2].x) + Mathf.Abs(hubs[3].x)) * .25f;
            HalfWheelbase = ((hubs[0].z + hubs[1].z) - (hubs[2].z + hubs[3].z)) * .25f;
            HubHeight = (hubs[0].y + hubs[1].y + hubs[2].y + hubs[3].y) * .25f;
            Body = body;
            Canopy = canopy;
        }

        // The suspension length at rest under the car's own weight.
        private static float RestLength(GroundHandlingProfile profile) =>
            Mathf.Clamp(profile.SuspensionTravel - profile.Mass * EarthAcceleration * .25f / profile.SpringRate,
                0f, profile.SuspensionTravel);

        // A copy of the handling profile with this car's geometry, mounted so the wheels sit where the model
        // puts them at rest. Tuning (mass, springs, grip, power) still comes from the profile.
        internal GroundHandlingProfile Apply(GroundHandlingProfile profile)
        {
            GroundHandlingProfile fitted = profile.Copy();
            // The profile's gearing, brakes and wheel inertia are tuned for its own wheel size. Scale them so a
            // bigger or smaller wheel puts the same force on the road at the same engine speed.
            float scale = WheelRadius / profile.WheelRadius;
            fitted.FinalDrive *= scale;
            fitted.FrontBrakeTorque *= scale;
            fitted.RearBrakeTorque *= scale;
            fitted.HandbrakeTorque *= scale;
            fitted.WheelInertia *= scale * scale;
            fitted.WheelRadius = WheelRadius;
            fitted.HalfTrack = HalfTrack;
            fitted.HalfWheelbase = HalfWheelbase;
            fitted.WheelMountHeight = HubHeight + RestLength(fitted);
            return fitted;
        }

        // Sizes the chassis box to the body, kept clear of the ground at full suspension compression.
        internal void FitCollider(BoxCollider collider, GroundHandlingProfile profile)
        {
            float mount = HubHeight + RestLength(profile);
            float bottom = Mathf.Max(Body.min.y, mount - WheelRadius + ColliderGroundClearance);
            float top = Mathf.Max(Body.max.y, Canopy.size == Vector3.zero ? Body.max.y : Canopy.max.y);
            collider.center = new Vector3(0f, (bottom + top) * .5f, Body.center.z);
            collider.size = new Vector3(Body.size.x * .9f, Mathf.Max(.3f, top - bottom), Body.size.z * .98f);
        }

        // Hood camera: at the front of the canopy, looking down over the nose and both front housings.
        internal Vector3 HoodSeat => Canopy.size == Vector3.zero
            ? new Vector3(0f, Body.max.y + .1f, Body.center.z + Body.extents.z * .3f)
            : new Vector3(0f, Canopy.max.y - .05f, Canopy.max.z - .55f);
        internal const float HoodPitch = 6f;
    }
}
