using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    // Moves a car model's visible suspension with its wheels. Models with exposed suspension (the V-740R)
    // name the parts Susp_<corner>_Upper, _Lower and _Damper, each with its origin at its chassis pivot
    // (the damper at its top mount). The arms swing about their pivots to follow the wheel hub up and down;
    // the damper aims at its lower mount on the lower arm and shortens or stretches along its length.
    // A coilover split into three (the V-740R) adds Susp_<corner>_Rod, the shaft riding on the lower arm with its
    // origin at the bottom eye, and Susp_<corner>_Spring, the coil with its origin at its upper seat: then the
    // body only turns, the rod slides into it, and the spring stretches between its seats.
    internal sealed class GroundSuspensionLinks : MonoBehaviour
    {
        private static readonly string[] Corners = { "FL", "FR", "RL", "RR" };

        private sealed class Arm
        {
            internal Transform Part;
            internal Vector3 Pivot, Rest;
            internal Quaternion RestRotation;
            internal Quaternion Swing = Quaternion.identity;
        }

        private sealed class Damper
        {
            internal Transform Part;
            internal Vector3 Top, Bottom, Scale;
            internal Quaternion RestRotation;
            internal int Axis;
            internal Arm Carrier;
            internal Transform Rod, Spring;
            internal Vector3 RodScale, SpringTop, SpringScale;
            internal Quaternion RodRotation, SpringRotation;
            internal float SpringLength;
        }

        private Transform[] hubs;
        private Vector3[] restHubs;
        private readonly List<(int Corner, Arm Arm)> arms = new();
        private readonly List<Damper> dampers = new();

        // shell: the car body transform the hubs hang under. hubs: FL, FR, RL, RR, at rest.
        internal static void Attach(Transform shell, Transform[] hubs)
        {
            var parts = new Dictionary<string, Transform>();
            foreach (Transform child in shell.GetComponentsInChildren<Transform>(true))
                if (child.name.StartsWith("Susp_"))
                    parts[child.name] = child;
            if (parts.Count == 0)
                return;

            var links = shell.gameObject.AddComponent<GroundSuspensionLinks>();
            links.hubs = hubs;
            links.restHubs = new Vector3[hubs.Length];
            for (int i = 0; i < hubs.Length; i++)
                links.restHubs[i] = hubs[i].localPosition;
            for (int i = 0; i < Corners.Length && i < hubs.Length; i++)
            {
                Arm lower = null;
                foreach (string side in new[] { "Upper", "Lower" })
                {
                    if (!parts.TryGetValue($"Susp_{Corners[i]}_{side}", out Transform part))
                        continue;
                    var arm = new Arm
                    {
                        Part = part,
                        Pivot = shell.InverseTransformPoint(part.position),
                        Rest = links.restHubs[i],
                        RestRotation = Quaternion.Inverse(shell.rotation) * part.rotation
                    };
                    links.arms.Add((i, arm));
                    if (side == "Lower")
                        lower = arm;
                }
                if (parts.TryGetValue($"Susp_{Corners[i]}_Damper", out Transform damperPart))
                {
                    parts.TryGetValue($"Susp_{Corners[i]}_Rod", out Transform rod);
                    parts.TryGetValue($"Susp_{Corners[i]}_Spring", out Transform spring);
                    links.dampers.Add(rod != null ? NewCoilover(shell, damperPart, rod, spring, lower) :
                        NewDamper(shell, damperPart, lower));
                }
            }
        }

        private static Damper NewDamper(Transform shell, Transform part, Arm carrier)
        {
            // The damper's length runs along the longest axis of its mesh; its bottom is the end of that axis
            // farther from the top mount.
            var filter = part.GetComponent<MeshFilter>();
            Bounds bounds = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds : new Bounds(Vector3.down, Vector3.one);
            int axis = bounds.size.x >= bounds.size.y && bounds.size.x >= bounds.size.z ? 0 : bounds.size.y >= bounds.size.z ? 1 : 2;
            float near = bounds.min[axis], far = bounds.max[axis];
            Vector3 end = Vector3.zero;
            end[axis] = Mathf.Abs(far) >= Mathf.Abs(near) ? far : near;
            return new Damper
            {
                Part = part,
                Top = shell.InverseTransformPoint(part.position),
                Bottom = shell.InverseTransformPoint(part.TransformPoint(end)),
                Scale = part.localScale,
                RestRotation = Quaternion.Inverse(shell.rotation) * part.rotation,
                Axis = axis,
                Carrier = carrier
            };
        }

        private static Damper NewCoilover(Transform shell, Transform body, Transform rod, Transform spring, Arm carrier)
        {
            var damper = new Damper
            {
                Part = body,
                Top = shell.InverseTransformPoint(body.position),
                Bottom = shell.InverseTransformPoint(rod.position),
                RestRotation = Quaternion.Inverse(shell.rotation) * body.rotation,
                Carrier = carrier,
                Rod = rod,
                RodRotation = Quaternion.Inverse(shell.rotation) * rod.rotation,
                RodScale = rod.localScale
            };
            if (spring != null)
            {
                // The coil hangs under a pivot whose up runs along the damper, so stretching the pivot's y
                // stretches the coil along its own axis.
                Vector3 axis = shell.TransformDirection(damper.Bottom - damper.Top).normalized;
                var pivot = new GameObject(spring.name + " pivot").transform;
                pivot.SetParent(spring.parent, false);
                pivot.SetPositionAndRotation(spring.position, Quaternion.FromToRotation(Vector3.up, axis) * shell.rotation);
                spring.SetParent(pivot, true);
                damper.Spring = pivot;
                damper.SpringTop = shell.InverseTransformPoint(pivot.position);
                damper.SpringRotation = Quaternion.Inverse(shell.rotation) * pivot.rotation;
                damper.SpringScale = pivot.localScale;
                // The coil runs from its upper seat to the perch on the rod; find its length from the mesh.
                var filter = spring.GetComponent<MeshFilter>();
                float length = 0f;
                if (filter != null && filter.sharedMesh != null)
                    foreach (Vector3 vertex in filter.sharedMesh.vertices)
                        length = Mathf.Max(length, Vector3.Dot(spring.TransformPoint(vertex) - pivot.position, axis));
                damper.SpringLength = Mathf.Max(.05f, length / Mathf.Max(.01f, shell.lossyScale.y));
            }
            return damper;
        }

        private void LateUpdate()
        {
            Quaternion shellRotation = transform.rotation;
            foreach ((int corner, Arm arm) in arms)
            {
                Vector3 hub = arm.Rest + (hubs[corner].localPosition - restHubs[corner]);
                arm.Swing = Quaternion.FromToRotation(arm.Rest - arm.Pivot, hub - arm.Pivot);
                arm.Part.rotation = shellRotation * arm.Swing * arm.RestRotation;
            }
            foreach (Damper damper in dampers)
            {
                Vector3 bottom = damper.Carrier == null ? damper.Bottom
                    : damper.Carrier.Pivot + damper.Carrier.Swing * (damper.Bottom - damper.Carrier.Pivot);
                Vector3 rest = damper.Bottom - damper.Top, now = bottom - damper.Top;
                Quaternion turn = Quaternion.FromToRotation(rest, now);
                damper.Part.rotation = shellRotation * turn * damper.RestRotation;
                if (damper.Rod != null)
                {
                    // The rod rides with the lower arm's mount and stays on the body's line.
                    damper.Rod.position = transform.TransformPoint(bottom);
                    damper.Rod.rotation = shellRotation * turn * damper.RodRotation;
                    if (damper.Spring == null)
                        continue;
                    // The spring's lower seat is fixed on the rod, so it loses exactly what the damper loses.
                    Vector3 seat = damper.Top + turn * (damper.SpringTop - damper.Top);
                    float stretch = (damper.SpringLength + now.magnitude - rest.magnitude) / damper.SpringLength;
                    damper.Spring.position = transform.TransformPoint(seat);
                    damper.Spring.rotation = shellRotation * turn * damper.SpringRotation;
                    Vector3 coil = damper.SpringScale;
                    coil.y *= Mathf.Clamp(stretch, .35f, 1.6f);
                    damper.Spring.localScale = coil;
                    continue;
                }
                Vector3 scale = damper.Scale;
                scale[damper.Axis] *= Mathf.Clamp(now.magnitude / Mathf.Max(.01f, rest.magnitude), .5f, 1.5f);
                damper.Part.localScale = scale;
            }
        }
    }
}
