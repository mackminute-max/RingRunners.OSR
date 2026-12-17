using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal readonly struct GateImpact
    {
        internal readonly Vector3 Center;
        internal readonly Vector3 Normal;
        internal readonly Vector3 Surface;
        internal readonly float Fraction;
        internal readonly float Speed;

        internal GateImpact(Vector3 center, Vector3 normal, Vector3 surface, float fraction, float speed)
        {
            Center = center;
            Normal = normal;
            Surface = surface;
            Fraction = fraction;
            Speed = speed;
        }
    }

    internal sealed class GateObstacles
    {
        private readonly List<Frame> frames = new();
        private Frame frame;

        private sealed class Frame
        {
            internal Bounds Bounds;
            internal readonly List<Plane[]> Solids = new();
        }

        internal void BeginFrame(Vector3 center)
        {
            frame = new Frame { Bounds = new Bounds(center, Vector3.zero) };
            frames.Add(frame);
        }

        internal void AddStrip(Transform mount, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float front, float rear)
        {
            Vector3[] face = { mount.TransformPoint(a), mount.TransformPoint(b), mount.TransformPoint(c), mount.TransformPoint(d) };
            Vector3 center = (face[0] + face[1] + face[2] + face[3]) * .25f;
            Vector3 axis = mount.forward;
            Vector3 near = mount.TransformVector(Vector3.forward * front);
            Vector3 far = mount.TransformVector(Vector3.forward * rear);
            var planes = new Plane[6];
            planes[0] = new Plane(-axis, face[0] + near);
            planes[1] = new Plane(axis, face[0] + far);
            for (int i = 0; i < face.Length; i++)
            {
                Vector3 normal = Vector3.Cross(face[(i + 1) % face.Length] - face[i], axis).normalized;
                if (Vector3.Dot(normal, center - face[i]) > 0f)
                    normal = -normal;
                planes[i + 2] = new Plane(normal, face[i]);
                frame.Bounds.Encapsulate(face[i] + near);
                frame.Bounds.Encapsulate(face[i] + far);
            }
            frame.Solids.Add(planes);
        }

        internal void AddBox(Transform box) => AddStrip(box, new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f),
            new Vector3(.5f, .5f), new Vector3(.5f, -.5f), -.5f, .5f);

        internal bool SweepCraft(Vector3 from, Vector3 to, Quaternion attitude, float radius,
            float wingSpan, float nose, float dt, out GateImpact impact)
        {
            bool found = Sweep(from, to, radius, dt, out impact);
            Vector3 wing = attitude * (Vector3.right * wingSpan);
            Vector3 tip = attitude * (Vector3.forward * nose);
            CheckProbe(from, to, wing, radius, dt, ref found, ref impact);
            CheckProbe(from, to, -wing, radius, dt, ref found, ref impact);
            CheckProbe(from, to, tip, radius, dt, ref found, ref impact);
            return found;
        }

        private void CheckProbe(Vector3 from, Vector3 to, Vector3 offset, float radius, float dt,
            ref bool found, ref GateImpact closest)
        {
            if (!Sweep(from + offset, to + offset, radius, dt, out GateImpact hit) ||
                (found && hit.Fraction >= closest.Fraction))
                return;

            found = true;
            closest = new GateImpact(hit.Center - offset, hit.Normal, hit.Surface, hit.Fraction, hit.Speed);
        }

        internal bool Sweep(Vector3 from, Vector3 to, float radius, float dt, out GateImpact impact)
        {
            impact = default;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < .0001f)
                return false;

            Ray ray = new(from, delta / length);
            float earliest = 1f;
            Vector3 normal = Vector3.zero;
            foreach (Frame candidate in frames)
            {
                Bounds bounds = candidate.Bounds;
                bounds.Expand(radius * 2f);
                if (!bounds.IntersectRay(ray, out float distance) || distance > length * earliest)
                    continue;

                foreach (Plane[] solid in candidate.Solids)
                {
                    if (Intersect(solid, from, delta, radius, out float entry, out Vector3 face) && entry <= earliest)
                    {
                        earliest = entry;
                        normal = face;
                    }
                }
            }

            if (normal == Vector3.zero)
                return false;
            Vector3 center = from + delta * earliest;
            impact = new GateImpact(center, normal, center - normal * radius, earliest,
                Mathf.Max(0f, -Vector3.Dot(delta, normal) / dt));
            return true;
        }

        private static bool Intersect(Plane[] solid, Vector3 from, Vector3 delta, float radius, out float entry, out Vector3 normal)
        {
            entry = 0f;
            normal = Vector3.zero;
            float exit = 1f;
            foreach (Plane plane in solid)
            {
                float distance = plane.GetDistanceToPoint(from) - radius;
                float travel = Vector3.Dot(plane.normal, delta);
                if (Mathf.Abs(travel) < .0001f)
                {
                    if (distance > 0f)
                        return false;
                    continue;
                }

                float crossing = -distance / travel;
                if (travel < 0f && crossing >= entry)
                {
                    entry = crossing;
                    normal = plane.normal;
                }
                else if (travel > 0f)
                    exit = Mathf.Min(exit, crossing);

                if (entry > exit)
                    return false;
            }
            return normal != Vector3.zero;
        }
    }
}
