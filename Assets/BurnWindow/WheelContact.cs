using UnityEngine;

namespace BurnWindow
{
    // Where a drawn wheel's tyre sits against the ground, measured from the rendered tyre mesh itself (not the
    // physics): positive is a gap under the tyre (floating), negative is the tyre sunk into the ground.
    internal static class WheelContact
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        // The tyre: the largest round renderer under the wheel transform (two equal extents, the third the axle).
        internal static Renderer FindTyre(Transform wheel)
        {
            Renderer best = null;
            float bestRadius = 0f;
            foreach (Renderer renderer in wheel.GetComponentsInChildren<Renderer>())
            {
                if (!Round(renderer, out _, out float radius, out _) || radius <= bestRadius)
                    continue;
                best = renderer;
                bestRadius = radius;
            }
            return best;
        }

        private static bool Round(Renderer renderer, out Vector3 centre, out float radius, out Vector3 axle)
        {
            Bounds local = renderer.localBounds;
            Vector3 scale = renderer.transform.lossyScale;
            Vector3 size = Vector3.Scale(local.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            float a = size[(thin + 1) % 3], b = size[(thin + 2) % 3];
            centre = renderer.transform.TransformPoint(local.center);
            radius = Mathf.Max(a, b) * .5f;
            Vector3 axis = Vector3.zero;
            axis[thin] = 1f;
            axle = renderer.transform.TransformDirection(axis).normalized;
            return Mathf.Abs(a - b) < .12f * Mathf.Max(a, b) && size[thin] < .8f * Mathf.Max(a, b);
        }

        // The gap under the tyre, along the ground normal under it; NaN when there is no ground within reach.
        // crown: the radius of a round tyre's cross-section (a motorcycle's), 0 for a flat car tyre.
        internal static float Gap(Renderer tyre, IGroundSurface surface, float crown = 0f)
        {
            Round(tyre, out Vector3 centre, out float radius, out Vector3 axle);
            float best = float.PositiveInfinity;
            Vector3 normal = Vector3.up;
            int count = Physics.RaycastNonAlloc(centre + Vector3.up * 1.5f, Vector3.down, Hits, 3f + radius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (surface.IsSurface(Hits[i].collider) && Hits[i].distance < best)
                {
                    best = Hits[i].distance;
                    normal = Hits[i].normal;
                }
            if (float.IsInfinity(best))
                return float.NaN;
            Vector3 ground = centre + Vector3.up * (1.5f - best);
            // The tyre's lowest point towards the ground: in the wheel's plane, straight at the ground's normal.
            Vector3 down = Vector3.ProjectOnPlane(-normal, axle);
            if (down.sqrMagnitude < 1e-4f)
                return float.NaN;
            Vector3 lowest = centre + down.normalized * (radius - crown) - normal * crown;
            return Vector3.Dot(lowest - ground, normal);
        }
    }
}
