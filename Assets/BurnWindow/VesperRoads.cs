using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal sealed partial class VesperCity
    {
        private const float LaneMarkHeight = .027f;
        private const float DeckWidth = 17f;
        private const float RampWidth = 8.6f;
        private readonly List<Bounds> deckUndersides = new();

        private readonly struct Frame
        {
            internal readonly Vector3 Point;
            internal readonly Vector3 Right;
            internal readonly float Station;

            internal Frame(Vector3 point, Vector3 right, float station)
            {
                Point = point;
                Right = right;
                Station = station;
            }

            internal Vector3 At(float offset, float height = 0f) => Point + Right * offset + Vector3.up * height;
        }

        private void BuildRoads()
        {
            AddDiagonal(new(-1540f, 0f, -660f), new(-664f, 0f, 216f));
            AddDiagonal(new(660f, 0f, -1540f), new(1540f, 0f, -660f));

            roads.Add(Spline(new(-Edge, .02f, 0), new(-1390, 4.3f, 0), new(-1150, 15, 0), new(-890, 15, 0),
                new(890, 15, 0), new(1150, 15, 0), new(1390, 4.3f, 0), new(Edge, .02f, 0)));
            roads.Add(Spline(new(0, .02f, -Edge), new(0, 7, -1360), new(0, 26, -1120), new(0, 26, -860),
                new(0, 26, 860), new(0, 26, 1120), new(0, 7, 1360), new(0, .02f, Edge)));
            roads.Add(Spline(new(660, .02f, -Edge), new(660, 9, -1380), new(660, 30, -1220),
                new(660, 38, -1020), new(660, 38, 1020), new(660, 30, 1220), new(660, 9, 1380), new(660, .02f, Edge)));
            roads.Add(Spline(new(-Edge, .02f, 660), new(-1330, 13, 660), new(-1120, 42, 660),
                new(-900, 50, 660), new(900, 50, 660), new(1120, 42, 660), new(1330, 13, 660), new(Edge, .02f, 660)));

            // Merges feed the outer lane. Entries start and end tangent to streets with level pavement.
            AddRamp(new(-1100, .03f, -220), new(-1100, .03f, -173), new(-1073, 2.8f, -101), new(-987, 8.8f, -43),
                new(-860, 14.95f, -6), new(-720, 15, -5.1f), new(-682, 15, -5.1f));
            AddRamp(new(1100, .03f, 220), new(1100, .03f, 173), new(1073, 2.8f, 101), new(987, 8.8f, 43),
                new(860, 14.95f, 6), new(720, 15, 5.1f), new(682, 15, 5.1f));
            AddRamp(new(220, .03f, -1320), new(166, .03f, -1320), new(103, 4.0f, -1288), new(62, 12, -1190),
                new(21, 21, -1080), new(6.2f, 25.7f, -995), new(3.55f, 26, -920), new(3.55f, 26, -854));
            AddRamp(new(-220, .03f, 1320), new(-166, .03f, 1320), new(-103, 4.0f, 1288), new(-62, 12, 1190),
                new(-21, 21, 1080), new(-6.2f, 25.7f, 995), new(-3.55f, 26, 920), new(-3.55f, 26, 854));

            AddRamp(new(1100, .03f, -1100), new(990, .03f, -1100), new(854, 10, -1076),
                new(742, 24, -1030), new(686, 35, -973), new(676, 38, -927), new(663.5f, 38, -873), new(663.5f, 38, -790));
            AddRamp(new(-1320, .03f, 880), new(-1230, .03f, 880), new(-1130, 8, 852),
                new(-1030, 22, 790), new(-955, 36, 729), new(-898, 46, 690), new(-829, 50, 675), new(-766, 50, 666), new(-688, 50, 663.5f));
            AddRamp(new(1040, 15, -3.5f), new(915, 15, -3.5f), new(803, 19, -72),
                new(722, 26, -194), new(683, 35, -312), new(674, 38, -374), new(663.5f, 38, -431), new(663.5f, 38, -517));
            AddRamp(new(656.5f, 38, 255), new(656.5f, 38, 342), new(611, 40, 466),
                new(536, 43, 568), new(465, 47, 625), new(415, 50, 645), new(354, 50, 656.5f), new(259, 50, 656.5f));
            AddRamp(new(-3.5f, 26, 217), new(-3.5f, 26, 306), new(-41, 30, 424),
                new(-121, 38, 536), new(-224, 45, 621), new(-282, 50, 645), new(-347, 50, 656.5f), new(-449, 50, 656.5f));
            AddRamp(new(1100, .03f, 1100), new(990, .03f, 1100), new(854, 10, 1076),
                new(742, 24, 1030), new(686, 35, 973), new(676, 38, 927), new(663.5f, 38, 873), new(663.5f, 38, 790));

            for (int index = -GridRadius; index <= GridRadius; index++)
            {
                float offset = index * Block;
                float width = StreetHalfWidth(index);
                for (int block = -GridRadius; block < GridRadius; block++)
                {
                    float from = block * Block + StreetHalfWidth(block) + 3.3f;
                    float to = (block + 1) * Block - StreetHalfWidth(block + 1) - 3.3f;
                    MarkStreet(offset, width, from, to, false);
                    MarkStreet(offset, width, from, to, true);
                }
            }

            string[] names = { "East–West Expressway", "Spine Freeway", "Harbor Viaduct", "Lantern Terrace" };
            for (int i = 0; i < roads.Count; i++)
                BuildDeck(names[i], roads[i], DeckWidth, true, i);
            for (int i = 0; i < ramps.Count; i++)
                BuildDeck("Freeway connector " + (i + 1), ramps[i], RampWidth, false, i);

            for (int i = 0; i < 4; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 90f * i, 0f);
                Vector3 barrier = turn * new Vector3(0f, .85f, CityLimit - .85f);
                Batch(steel).Box(barrier, new Vector3(2f * CityLimit, 1.7f, 1.5f), turn);
                Batch(cyan).Box(barrier + Vector3.up * .91f, new Vector3(2f * CityLimit, .11f, .22f), turn);
                Solid("City perimeter wall", barrier, new Vector3(2f * CityLimit, 1.7f, 1.5f), turn);
            }

            RoadSign("WEST EXPRESSWAY", new Vector3(-1213, 6.0f, -28), 2, 17f, 90f);
            RoadSign("EAST EXPRESSWAY", new Vector3(1213, 6.0f, 28), 3, 17f, -90f);
            RoadSign("SPINE  /  NORTH", new Vector3(26, 5.2f, -1290), 3, 16f);
            RoadSign("SPINE  /  SOUTH", new Vector3(-26, 5.2f, 1290), 1, 16f, 180f);
            RoadSign("EXPRESS RAMP", new Vector3(-1082, 4.2f, -193), 2, 12f);
            RoadSign("EXPRESS RAMP", new Vector3(1082, 4.2f, 193), 3, 12f, 180f);
            RoadSign("SPINE RAMP", new Vector3(197, 4.2f, -1296), 4, 12f, -90f);
            RoadSign("SPINE RAMP", new Vector3(-197, 4.2f, 1296), 1, 12f, 90f);
            RoadSign("HARBOR VIADUCT", new Vector3(1065, 4.2f, -1123), 4, 16f, 90f);
            RoadSign("HARBOR VIADUCT", new Vector3(1065, 4.2f, 1123), 3, 16f, 90f);
            RoadSign("LANTERN TERRACE", new Vector3(-1275, 4.2f, 904), 1, 17f, -90f);
        }

        private void RoadSign(string text, Vector3 panel, int district, float width, float yaw = 0f)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 facing = turn * Vector3.forward;
            Vector3 side = turn * Vector3.right;
            Box(panel, new Vector3(width, 2.45f, .32f), steel, yaw);
            Box(panel + Vector3.up * 1.2f, new Vector3(width, .13f, .4f), Accent(district), yaw);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 post = panel + side * (i * width * .44f);
                post.y = panel.y * .49f;
                Box(post, new Vector3(.36f, panel.y, .37f), paving, yaw);
            }
            Sign(text, panel - facing * .183f, district, width > 13f ? 5f : 4f, yaw);
        }

        internal Vector3[] ConnectorPath(int index)
        {
            Frame[] frames = ramps[index];
            var positions = new Vector3[frames.Length];
            for (int i = 0; i < frames.Length; i++)
                positions[i] = frames[i].Point;
            return positions;
        }

        internal bool VerifyConnections()
        {
            for (int i = 0; i < ramps.Count; i++)
            {
                Frame[] ramp = ramps[i];
                for (int j = 1; j <= 3; j++)
                {
                    Frame at = Sample(ramp, ramp[^1].Station * j * .22f);
                    if (!ProbeSurface(at.Point + Vector3.up * .5f, 1.1f, out RaycastHit hit) ||
                        Mathf.Abs(hit.point.y - at.Point.y) > .13f)
                        return false;
                }
                Frame merge = ramp[^1];
                if (!ProbeSurface(ramp[0].Point + Vector3.up * .45f, .75f, out RaycastHit entryHit) ||
                    Mathf.Abs(entryHit.point.y - ramp[0].Point.y) > .13f ||
                    !ProbeSurface(merge.Point + Vector3.up * .62f, .9f, out RaycastHit mergeHit) ||
                    Mathf.Abs(mergeHit.point.y - merge.Point.y) > .13f)
                    return false;
            }
            return RenderSettings.skybox != null && RenderSettings.skybox.shader.name == "BurnWindow/SaturnRings";
        }

        private void AddRamp(params Vector3[] controls) => ramps.Add(Spline(controls));

        private void AddDiagonal(Vector3 start, Vector3 end)
        {
            Frame[] path = Spline(start, end);
            diagonals.Add(path);
            Strip(Batch(paving), path, -8.8f, 8.8f, .012f);
            Strip(Batch(road), path, -7.5f, 7.5f, .016f);
            Strip(Batch(paint), path, -7.22f, -7.11f, .033f);
            Strip(Batch(paint), path, 7.11f, 7.22f, .033f);
            AddDashes(path, 0f, 16f, 6f, .035f);
        }

        private static float StreetHalfWidth(int index) => index % 3 == 0 ? 13.3f : 8.8f;

        private void MarkStreet(float offset, float width, float start, float end, bool eastWest)
        {
            Vector3 At(float lane, float along, float y) =>
                eastWest ? new Vector3(along, y, lane + offset) : new Vector3(lane + offset, y, along);
            Quaternion turn = eastWest ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            Vector3 dimensions = new(.115f, .016f, end - start);
            Batch(paint).Box(At(width - .52f, (start + end) * .5f, LaneMarkHeight), dimensions, turn);
            Batch(paint).Box(At(-width + .52f, (start + end) * .5f, LaneMarkHeight), dimensions, turn);
            for (float s = start + 7f; s < end - 5f; s += 17f)
            {
                if (ClearOfPaths(At(0f, s, 0f), 10f, diagonals))
                    Batch(paint).Box(At(0f, s, LaneMarkHeight), new Vector3(.17f, .016f, 5.7f), turn);
            }

            for (float lane = -width + 1f; lane < width - .55f; lane += 1.35f)
            {
                Batch(paint).Box(At(lane, start + 1.1f, LaneMarkHeight), new Vector3(.52f, .017f, 1.7f), turn);
                Batch(paint).Box(At(lane, end - 1.1f, LaneMarkHeight), new Vector3(.52f, .017f, 1.7f), turn);
            }

            float lightOffset = width + 2.8f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (float s = start + 24f; s < end - 13f; s += 74f)
                {
                    Vector3 at = At(lightOffset * side, s, 0f);
                    if (!ClearOfPaths(at, 12f, diagonals) || !ClearOfPaths(at, 12f, ramps))
                        continue;
                    Vector3 arm = At((lightOffset - 2.25f) * side, s, 6.5f);
                    Beam(at, at + Vector3.up * 6.56f, .19f, .19f, steel);
                    Beam(at + Vector3.up * 6.45f, arm, .18f, .16f, steel);
                    Box(arm, eastWest ? new Vector3(.29f, .17f, 1.07f) : new Vector3(1.07f, .17f, .29f), pale);
                    RegisterLamp(arm - Vector3.up * .1f, District(at), 22f);
                    Box(at + Vector3.up * .75f, new Vector3(.27f, 1.27f, .27f), Accent(District(at)));
                }
            }
        }

        private void BuildDeck(string name, Frame[] path, float width, bool express, int index)
        {
            float half = width * .5f;
            var top = new Geometry();
            Strip(top, path, -half, half, 0f);
            surfaces.Add(top.Create(root, name, road, true));
            Strip(Batch(paint), path, -half + .32f, -half + .45f, LaneMarkHeight);
            Strip(Batch(paint), path, half - .45f, half - .32f, LaneMarkHeight);
            if (express)
                AddDashes(path, 0f, 17f, 6f, LaneMarkHeight);

            Geometry rails = new();
            Geometry cladding = Batch(soffit);
            Geometry underside = new();
            Geometry rim = Batch(index % 2 == 0 ? cyan : violet);
            for (int i = 1; i < path.Length; i++)
            {
                Frame a = path[i - 1];
                Frame b = path[i];
                float along = (a.Station + b.Station) * .5f;
                bool end = along < (express ? 24f : 32f) || along > path[^1].Station - (express ? 24f : 103f);
                underside.Quad(a.At(-half, -1.37f), a.At(half, -1.37f), b.At(half, -1.37f), b.At(-half, -1.37f));
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float edge = sign * half;
                    cladding.Quad(a.At(edge), b.At(edge), b.At(edge, -1.37f), a.At(edge, -1.37f));
                    cladding.Quad(a.At(edge, -1.37f), b.At(edge, -1.37f), b.At(edge), a.At(edge));
                    // Leave a full merge opening where connector decks meet the main carriageway.
                    Vector3 middle = (a.Point + b.Point) * .5f;
                    float axis = index is 0 or 3 ? middle.x : middle.z;
                    bool merge = express && HasMergeOpening(index, sign, axis);
                    if (end || merge)
                        continue;

                    Vector3 loA = a.At(edge, .04f), loB = b.At(edge, .04f);
                    Vector3 hiA = a.At(edge, 1.04f), hiB = b.At(edge, 1.04f);
                    rails.Quad(loA, hiA, hiB, loB);
                    rails.Quad(loB, hiB, hiA, loA);
                    rim.Quad(a.At(edge - .13f, 1.06f), b.At(edge - .13f, 1.06f),
                        b.At(edge + .13f, 1.06f), a.At(edge + .13f, 1.06f));
                }
            }
            rails.Create(root, name + " guardrails", steel, true);
            underside.Create(root, name + " soffit", soffit);
            deckUndersides.Add(underside.Bounds);

            AddDeckFixtures(path, half, express);
            if (!express)
                return;
            for (float s = 190f; s < path[^1].Station - 150f; s += 100f)
            {
                Frame frame = Sample(path, s);
                float under = frame.Point.y - 1.37f;
                float axis = index is 0 or 3 ? frame.Point.x : frame.Point.z;
                if (under < 4.5f || Mathf.Abs(axis - Mathf.Round(axis / Block) * Block) < 20f)
                    continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 topPoint = frame.At(side * 15.15f);
                    if (!ClearOfPaths(topPoint, 13f, ramps) || !ClearOfPaths(topPoint, 14f, diagonals) ||
                        !ClearOfOtherDecks(topPoint, path))
                        continue;
                    Vector3 center = new(topPoint.x, under * .5f, topPoint.z);
                    Vector3 size = new(2.6f, under, 2.6f);
                    Box(center, size, paving);
                    Solid("Expressway pier", center, size, Quaternion.identity);
                    Beam(topPoint - Vector3.up * 1.78f, frame.At(side * 6.78f, -1.78f), 2.05f, .9f, steel);
                }
            }
        }

        internal bool VerifySoffits()
        {
            if (soffit.shader.name != "BurnWindow/VesperConcrete" || deckUndersides.Count != DeckCount)
                return false;
            return deckUndersides.TrueForAll(deck => deck.size.x > 3f && deck.size.z > 3f);
        }

        private static bool HasMergeOpening(int deck, int side, float at) => deck switch
        {
            0 => Mathf.Abs(at) is > 676f and < 915f || (side > 0 && at is > 810f and < 1062f),
            1 => Mathf.Abs(at) is > 843f and < 1045f || (side < 0 && at is > 180f and < 415f),
            2 => side > 0 && (Mathf.Abs(at) is > 780f and < 973f || at is > -585f and < -300f) ||
                side < 0 && at is > 225f and < 459f,
            3 => side > 0 && (at is > 247f and < 467f || at is > -463f and < -221f) ||
                side < 0 && at is > -930f and < -668f,
            _ => false
        };

        private bool ClearOfOtherDecks(Vector3 point, Frame[] current)
        {
            foreach (Frame[] path in roads)
            {
                if (path == current)
                    continue;
                foreach (Frame frame in path)
                {
                    Vector3 delta = frame.Point - point;
                    if (delta.y <= 1.5f && delta.x * delta.x + delta.z * delta.z < 153f)
                        return false;
                }
            }
            return true;
        }

        private static void Strip(Geometry geometry, Frame[] path, float left, float right, float height)
        {
            for (int i = 1; i < path.Length; i++)
                geometry.Quad(path[i - 1].At(left, height), path[i].At(left, height),
                    path[i].At(right, height), path[i - 1].At(right, height));
        }

        private void AddDashes(Frame[] path, float offset, float every, float length, float y)
        {
            for (float s = 6f; s < path[^1].Station - length - 5f; s += every)
            {
                Frame a = Sample(path, s);
                Frame b = Sample(path, s + length);
                Batch(paint).Quad(a.At(offset - .085f, y), b.At(offset - .085f, y),
                    b.At(offset + .085f, y), a.At(offset + .085f, y));
            }
        }

        private static Frame Sample(Frame[] path, float station)
        {
            int lo = 0, hi = path.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (path[mid].Station < station) lo = mid;
                else hi = mid;
            }
            Frame a = path[lo], b = path[hi];
            float t = Mathf.InverseLerp(a.Station, b.Station, station);
            return new Frame(Vector3.Lerp(a.Point, b.Point, t), Vector3.Lerp(a.Right, b.Right, t).normalized, station);
        }

        private static Frame[] Spline(params Vector3[] key)
        {
            var samples = new List<Vector3>();
            for (int i = 0; i < key.Length - 1; i++)
            {
                Vector3 a = key[i], b = key[i + 1];
                Vector3 before = i > 0 ? key[i - 1] : 2f * a - b;
                Vector3 after = i + 2 < key.Length ? key[i + 2] : 2f * b - a;
                float length = Vector3.Distance(a, b);
                Vector3 ta = (b - before).normalized * length;
                Vector3 tb = (after - a).normalized * length;
                int pieces = Mathf.Max(2, Mathf.CeilToInt(length / 7f));
                for (int j = 0; j < pieces; j++)
                {
                    float t = (float)j / pieces;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    Vector3 p = (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * ta +
                        (-2f * t3 + 3f * t2) * b + (t3 - t2) * tb;
                    p.y = Mathf.Max(.018f, Mathf.Lerp(a.y, b.y, Mathf.SmoothStep(0f, 1f, t)));
                    samples.Add(p);
                }
            }
            samples.Add(key[^1]);
            var result = new Frame[samples.Count];
            float station = 0f;
            for (int i = 0; i < samples.Count; i++)
            {
                if (i > 0)
                    station += Vector3.Distance(samples[i - 1], samples[i]);
                Vector3 forward = samples[Mathf.Min(i + 1, samples.Count - 1)] - samples[Mathf.Max(i - 1, 0)];
                result[i] = new Frame(samples[i], Vector3.Cross(Vector3.up, forward).normalized, station);
            }
            return result;
        }

        private static bool ClearOfPaths(Vector3 point, float clearance, List<Frame[]> paths)
        {
            float squared = clearance * clearance;
            foreach (Frame[] path in paths)
                for (int i = 0; i < path.Length; i += 2)
                {
                    Vector3 delta = point - path[i].Point;
                    if (delta.x * delta.x + delta.z * delta.z < squared)
                        return false;
                }
            return true;
        }
    }
}
