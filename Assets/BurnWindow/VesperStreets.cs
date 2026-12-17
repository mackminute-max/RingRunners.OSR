using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal sealed partial class VesperCity
    {
        private const float WalkHeight = .19f;
        private const float WalkWidth = 5.6f;
        private const int LampBudget = 12;
        private readonly Material soffit, walkway, curb;
        private readonly List<CityLamp> lamps = new();
        private readonly List<Light> lampPool = new();
        private readonly int[] closestLamps = new int[LampBudget];
        private readonly float[] closestDistances = new float[LampBudget];
        private Collider sidewalkSurface;
        private float nextLightUpdate;

        private readonly struct CityLamp
        {
            internal readonly Vector3 Position;
            internal readonly Color Tint;
            internal readonly float Range;
            internal CityLamp(Vector3 position, Color tint, float range)
            {
                Position = position;
                Tint = tint;
                Range = range;
            }
        }

        private void BuildStreetDetails()
        {
            var slabs = new Geometry();
            var curbs = new Geometry();
            for (int street = -GridRadius; street <= GridRadius; street++)
            {
                float offset = street * Block;
                float width = StreetHalfWidth(street);
                for (int block = -GridRadius; block < GridRadius; block++)
                {
                    float start = block * Block + StreetHalfWidth(block) + 2.5f;
                    float end = (block + 1) * Block - StreetHalfWidth(block + 1) - 2.5f;
                    BuildSidewalk(slabs, curbs, offset, width, start, end, false);
                    BuildSidewalk(slabs, curbs, offset, width, start, end, true);
                }
            }
            sidewalkSurface = slabs.Create(root, "Raised sidewalk slabs", walkway, true);
            surfaces.Add(sidewalkSurface);
            surfaces.Add(curbs.Create(root, "Beveled physical curbs", curb, true));

            for (int x = -GridRadius + 1; x < GridRadius; x += 2)
            {
                for (int z = -GridRadius + 1; z < GridRadius; z += 2)
                {
                    Vector3 corner = new(x * Block + StreetHalfWidth(x) + 3.8f, 0f, z * Block + StreetHalfWidth(z) + 3.8f);
                    if (!StreetClear(corner, 10f))
                        continue;
                    AddStreetBlade(corner, x, z);
                }
            }

            for (int i = 0; i < LampBudget; i++)
            {
                var host = new GameObject("Street illumination", typeof(Light));
                host.transform.SetParent(root, false);
                host.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Light light = host.GetComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = 119f;
                light.innerSpotAngle = 65f;
                light.intensity = 4.25f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                lampPool.Add(light);
            }
        }

        private void BuildSidewalk(Geometry slabs, Geometry curbMesh, float offset, float width, float start, float end, bool eastWest)
        {
            Vector3 At(float lane, float along, float y) =>
                eastWest ? new Vector3(along, y, lane + offset) : new Vector3(lane + offset, y, along);
            for (int side = -1; side <= 1; side += 2)
            {
                // Leave access mouths into block interiors and taper to road level at crosswalks.
                float mid = (start + end) * .5f;
                for (float from = start; from < end; from += 4f)
                {
                    float until = Mathf.Min(from + 4f, end);
                    float along = (from + until) * .5f;
                    if (Mathf.Abs(along - mid) < 9f || !StreetClear(At(side * (width + 2.7f), along, 0), 10f))
                        continue;

                    float inner = side * (width + .32f), outer = side * (width + WalkWidth);
                    float y0 = WalkHeight * Mathf.Min(Mathf.InverseLerp(0f, 4.5f, from - start), Mathf.InverseLerp(0f, 4.5f, end - from));
                    float y1 = WalkHeight * Mathf.Min(Mathf.InverseLerp(0f, 4.5f, until - start), Mathf.InverseLerp(0f, 4.5f, end - until));
                    UpQuad(slabs, At(inner, from, y0), At(inner, until, y1), At(outer, until, y1), At(outer, from, y0));
                    UpQuad(curbMesh, At(side * width, from, .008f), At(side * width, until, .008f),
                        At(inner, until, y1), At(inner, from, y0));
                    UpQuad(curbMesh, At(outer, from, y0), At(outer, until, y1),
                        At(outer + side * .34f, until, .01f), At(outer + side * .34f, from, .01f));
                }
            }
        }

        private bool StreetClear(Vector3 position, float clearance)
        {
            if (!ClearOfPaths(position, clearance, diagonals))
                return false;
            float squared = clearance * clearance;
            foreach (Frame[] ramp in ramps)
            for (int i = 0; i < ramp.Length; i++)
            {
                Vector3 delta = ramp[i].Point - position;
                if (delta.y < 2.9f && delta.x * delta.x + delta.z * delta.z < squared)
                    return false;
            }
            return true;
        }

        private static void UpQuad(Geometry geometry, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (Vector3.Cross(b - a, c - a).y >= 0f)
                geometry.Quad(a, b, c, d);
            else
                geometry.Quad(d, c, b, a);
        }

        private void AddStreetBlade(Vector3 position, int x, int z)
        {
            int district = District(position);
            Material tone = Accent(district);
            Box(position + Vector3.up * 1.85f, new Vector3(.16f, 3.7f, .16f), steel);
            Vector3 upper = position + new Vector3(1.6f, 3.55f, 0);
            Vector3 lower = position + new Vector3(0, 3.13f, 1.6f);
            Box(upper, new Vector3(3.75f, .45f, .16f), steel);
            Box(lower, new Vector3(.16f, .45f, 3.75f), steel);
            Box(upper + Vector3.up * .23f, new Vector3(3.8f, .06f, .18f), tone);
            Box(lower + Vector3.up * .23f, new Vector3(.18f, .06f, 3.8f), tone);
            string street = z == 0 ? "MERIDIAN AVE" : $"{Mathf.Abs(z) + 1:00}{(z < 0 ? "S" : "N")} STREET";
            string avenue = x == 0 ? "SPINE AVE" : $"{Mathf.Abs(x) + 1:00}{(x < 0 ? "W" : "E")} AVENUE";
            Sign(street, upper - .089f * Vector3.forward, district, .83f);
            Sign(street, upper + .089f * Vector3.forward, district, .83f, 180f);
            Sign(avenue, lower - .089f * Vector3.right, district, .83f, 90f);
            Sign(avenue, lower + .089f * Vector3.right, district, .83f, -90f);
        }

        private void AddDeckFixtures(Frame[] path, float half, bool express)
        {
            float step = express ? 65f : 49f;
            for (float s = 38f; s < path[^1].Station - 25f; s += step)
            {
                Frame frame = Sample(path, s);
                Frame next = Sample(path, s + 5f);
                if (frame.Point.y < 4.5f)
                    continue;
                Box(frame.At(0f, -1.55f), new Vector3(1.8f, .24f, half * 2f - .7f), steel,
                    Quaternion.LookRotation(frame.Right).eulerAngles.y);
                Beam(frame.At(-half * .66f, -1.72f), next.At(-half * .66f, -1.72f), .38f, .13f, pale);
                Beam(frame.At(half * .66f, -1.72f), next.At(half * .66f, -1.72f), .38f, .13f, pale);
                if (frame.Point.y < 31f)
                    RegisterLamp(frame.At(0f, -1.78f), District(frame.Point), 28f);
                if (!express)
                    continue;
                Vector3 stile = frame.At(half + .23f);
                Vector3 tip = frame.At(half - 2.0f, 5.55f);
                Beam(stile, stile + Vector3.up * 5.57f, .17f, .17f, steel);
                Beam(stile + Vector3.up * 5.48f, tip, .19f, .14f, steel);
                Box(tip, new Vector3(.5f, .17f, .77f), pale);
                RegisterLamp(tip - Vector3.up * .11f, District(tip), 20f);
            }
        }

        private void RegisterLamp(Vector3 at, int district, float range)
        {
            Color color = Color.Lerp(new Color(.66f, .87f, 1f), Accent(district).color, .37f);
            lamps.Add(new CityLamp(at, color, range));
        }

        internal bool VerifyDistrictLights()
        {
            if (lamps.Count < 100)
                return false;
            nextLightUpdate = 0;
            UpdateLamps(new Vector3(-440, 0, -396));
            return lampPool.Exists(light => light.enabled && light.intensity > 0f);
        }

        internal void UpdateLamps(Vector3 observer)
        {
            if (Time.unscaledTime < nextLightUpdate)
                return;
            nextLightUpdate = Time.unscaledTime + .19f;
            for (int i = 0; i < closestLamps.Length; i++)
            {
                closestLamps[i] = -1;
                closestDistances[i] = 12500f;
            }
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 relative = lamps[i].Position - observer;
                if (relative.y < .8f || relative.y > lamps[i].Range + 5f)
                    continue;
                float distance = relative.x * relative.x + relative.z * relative.z + relative.y * relative.y * 1.8f;
                if (distance >= closestDistances[^1])
                    continue;
                int slot = closestDistances.Length - 1;
                while (slot > 0 && distance < closestDistances[slot - 1])
                {
                    closestDistances[slot] = closestDistances[slot - 1];
                    closestLamps[slot] = closestLamps[slot - 1];
                    slot--;
                }
                closestDistances[slot] = distance;
                closestLamps[slot] = i;
            }
            for (int i = 0; i < lampPool.Count; i++)
            {
                Light light = lampPool[i];
                int source = closestLamps[i];
                light.enabled = source >= 0;
                if (source < 0)
                    continue;
                CityLamp plan = lamps[source];
                light.transform.localPosition = plan.Position;
                light.color = plan.Tint;
                light.range = plan.Range;
            }
        }
    }
}
