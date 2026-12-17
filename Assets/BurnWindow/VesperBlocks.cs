using UnityEngine;

namespace BurnWindow
{
    internal sealed partial class VesperCity
    {
        private void BuildBlocks()
        {
            Material glassWater = GroundCourse.Material(new Color(.033f, .16f, .25f));
            glassWater.SetFloat("_Glossiness", .91f);
            Material garden = GroundCourse.Material(new Color(.073f, .231f, .184f));
            Material glasshouse = Glow("Grow light", new Color(.15f, .47f, .30f), .36f);
            for (int x = -GridRadius; x < GridRadius; x++)
            {
                for (int z = -GridRadius; z < GridRadius; z++)
                {
                    Vector3 center = new((x + .5f) * Block, 0f, (z + .5f) * Block);
                    int district = District(center);
                    if (district == 0)
                    {
                        BuildCoreBlock(center, x, z);
                        continue;
                    }

                    for (int col = -1; col <= 1; col += 2)
                    {
                        for (int line = -1; line <= 1; line += 2)
                        {
                            Vector3 plot = center + new Vector3(col * 49f, 0f, line * 49f);
                            float w = random.Next(43, 72);
                            float d = random.Next(43, 72);
                            float room = .5f * Mathf.Sqrt(w * w + d * d);
                            if (!ClearOfPaths(plot, room + 10f, diagonals) || !ClearOfPaths(plot, room + 9f, ramps) ||
                                !ClearOfPaths(plot, room + 9f, roads))
                                continue;
                            if (Mathf.Abs(plot.x) < 47f || Mathf.Abs(plot.z) < 47f)
                                continue;

                            int style = random.Next(0, 10);
                            if (style < (district == 1 ? 4 : 3))
                            {
                                BuildLowRise(plot, district, col, line, w, d);
                                continue;
                            }
                            switch (district)
                            {
                                case 1:
                                    Lantern(plot, w, d, style);
                                    break;
                                case 2:
                                    Industrial(plot, w, d, style);
                                    break;
                                case 3:
                                    Harbor(plot, w, d, style, glassWater);
                                    break;
                                default:
                                    Gardens(plot, w, d, style, garden, glasshouse);
                                    break;
                            }
                        }
                    }

                    if ((x + z) % 3 == 0 && ClearOfPaths(center, 19f, diagonals) && ClearOfPaths(center, 19f, ramps))
                        Box(center + Vector3.up * .026f, new Vector3(9.4f, .04f, 2.6f), Accent(district));
                }
            }

            DistrictMarker("LANTERN WARD", -660f, 660f, 1);
            DistrictMarker("HELIX WORKS", -660f, -660f, 2);
            DistrictMarker("GLASS HARBOR", 660f, 660f, 3);
            DistrictMarker("ASTER GARDENS", 660f, -660f, 4);
        }

        private static readonly string[] Streetfronts = { "PRISM TRANSIT", "AFTERLIGHT", "HELIX SUPPLY", "HARBOR DEPOT", "ASTER MARKET" };
        private static readonly (string Headline, string Tagline)[] AdCopy =
        {
            ("VESPER TRANSIT", "THE CITY IS OPEN"),
            ("AFTERLIGHT", "LANTERN NIGHT MARKET"),
            ("HELIX WORKS", "BUILT FOR TITAN"),
            ("GLASS HARBOR", "FREIGHT AND FERRY"),
            ("ASTER GROW", "FRESH FROM THE DOME")
        };

        private void BuildLowRise(Vector3 plot, int district, int col, int line, float width, float depth)
        {
            float yaw = line < 0 ? 0f : 180f;
            bool facesAvenue = (random.Next() & 1) == 0;
            if (facesAvenue)
                yaw = col < 0 ? 90f : -90f;
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            Vector3 side = turn * Vector3.right;
            Vector3 outward = -(turn * Vector3.forward);
            float rowWidth = Mathf.Min(width, depth) * .86f;

            for (int i = -1; i <= 1; i++)
            {
                Vector3 foot = plot + side * (i * rowWidth * .34f) + outward * (i == 0 ? 4f : -1.5f);
                float w = rowWidth * .29f;
                float d = random.Next(13, 27);
                float h = random.Next(5, 16);
                Vector3 position = foot + Vector3.up * (h * .5f);
                Vector3 size = new(w, h, d);
                Box(position, size, facades[district], yaw);
                Solid("Low-rise shop", position, size, turn);
                Box(foot + Vector3.up * h, new Vector3(w + 1f, .39f, d + .9f), steel, yaw);
                Vector3 front = foot + outward * (d * .5f);
                Box(front + Vector3.up * 2.0f + outward * .055f, new Vector3(w * .84f, 3.5f, .13f), steel, yaw);
                Box(front + Vector3.up * 2.25f + outward * .135f, new Vector3(w * .67f, 2.32f, .15f), paving, yaw);
                Vector3 awning = front + Vector3.up * 3.85f + outward * 1.0f;
                Box(awning, new Vector3(w * 1.02f, .31f, 2.25f), Accent(district), yaw);
                RegisterLamp(awning + outward * .43f - Vector3.up * .21f, district, 13f);
                if (i == 0)
                {
                    Sign(Streetfronts[district], front + Vector3.up * 4.46f + outward * .22f, district, 2.6f, yaw);
                    if (random.Next(4) == 0)
                        Billboard(foot + Vector3.up * (h + 4.1f), yaw, district, Mathf.Max(w + 1.8f, 16f));
                }
                else
                {
                    Vector3 vent = foot + Vector3.up * (h + .85f) - outward * 3f;
                    Box(vent, new Vector3(3.6f, 1.7f, 2.9f), steel, yaw);
                    Box(vent + Vector3.up * .91f, new Vector3(1.8f, .1f, 1.4f), paving, yaw);
                }
            }
        }

        private void Billboard(Vector3 panel, float yaw, int district, float width)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 face = -(turn * Vector3.forward);
            Vector3 side = turn * Vector3.right;
            float height = width * .33f;
            Material trim = Accent(district);
            Box(panel, new Vector3(width + .65f, height + .55f, .54f), steel, yaw);
            Box(panel + face * .29f, new Vector3(width, height, .11f), paving, yaw);
            Box(panel + face * .37f + side * width * .405f, new Vector3(width * .14f, height * .87f, .12f), trim, yaw);
            Box(panel + face * .40f - side * width * .053f - Vector3.up * height * .40f,
                new Vector3(width * .77f, .13f, .16f), trim, yaw);
            foreach (int i in new[] { -1, 1 })
            {
                Vector3 support = panel + side * (i * width * .37f) - Vector3.up * (height * .49f + 1.5f);
                Box(support, new Vector3(.36f, 3.05f, .44f), steel, yaw);
            }
            var content = AdCopy[district];
            Vector3 front = panel + face * .48f - side * width * .08f;
            Sign(content.Headline, front + Vector3.up * height * .13f, district, width * .24f, yaw);
            Sign(content.Tagline, front - Vector3.up * height * .23f, district, width * .117f, yaw);
        }

        private void DistrictMarker(string name, float x, float z, int district)
        {
            Vector3 panel = new(x, 9.6f, z + 38f);
            Box(panel, new Vector3(36f, 6.7f, .8f), steel);
            Box(panel + Vector3.up * 3.15f, new Vector3(36f, .20f, 1.05f), Accent(district));
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 leg = panel + Vector3.right * side * 17.7f;
                leg.y = 4.7f;
                Box(leg, new Vector3(1.4f, 9.4f, 1.4f), paving);
                Solid("District sign support", leg, new Vector3(1.4f, 9.4f, 1.4f), Quaternion.identity);
            }
            Sign(name, panel - Vector3.forward * .48f, district, 6.6f);
            Sign(name, panel + Vector3.forward * .48f, district, 6.6f, 180f);
        }

        private void BuildCoreBlock(Vector3 center, int x, int z)
        {
            bool west = x < 0;
            bool north = z >= 0;
            Vector3 plaza = center + new Vector3(west ? 37f : -37f, .025f, north ? -34f : 34f);
            if (ClearOfPaths(plaza, 55f, diagonals))
            {
                Box(plaza, new Vector3(118, .035f, 115), paving);
                foreach (int side in new[] { -1, 1 })
                {
                    Box(plaza + new Vector3(side * 49f, .025f, 0f), new Vector3(.39f, .033f, 94f), cyan);
                    Box(plaza + new Vector3(0, .025f, side * 46f), new Vector3(99f, .033f, .39f), cyan);
                }
            }

            Vector3 tower = new(west ? -164f : 164f, 0f, north ? 158f : -163f);
            if (!ClearOfPaths(tower, 57f, diagonals))
                tower += new Vector3(0f, 0f, north ? 16f : -15f);
            if (ClearOfPaths(tower, 50f, diagonals))
            {
                float height = north ? (west ? 189f : 230f) : 141f;
                Podium(tower, 74f, 61f, 18f, 0);
                Tower(tower + Vector3.up * 18f, 57f, 48f, height, 0, true);
                Box(tower + Vector3.up * (height + 53f), new Vector3(1.6f, 66f, 1.6f), steel);
                Box(tower + Vector3.up * (height + 86f), new Vector3(3.1f, 2.4f, 3.1f), rose);
                Billboard(tower + new Vector3(0f, 24f, -26.5f), 0f, 0, 38f);
            }

            if (!west || north)
                return;
            DistrictMarker("PRISM CORE", -220f, -102f, 0);
            Vector3 gateway = new(-26f, 6.1f, -28f);
            Box(gateway, new Vector3(22f, 4f, .65f), steel);
            Box(gateway + Vector3.up * 1.96f, new Vector3(22f, .13f, .83f), cyan);
            Sign("VESPER DOME", gateway - Vector3.forward * .37f, 0, 5.3f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 leg = gateway + Vector3.right * (side * 10.75f);
                leg.y = 3.0f;
                Box(leg, new Vector3(.9f, 6f, .9f), paving);
                Solid("Plaza gateway support", leg, new Vector3(.9f, 6f, .9f), Quaternion.identity);
            }
        }

        private void Lantern(Vector3 plot, float w, float d, int style)
        {
            Podium(plot, w, d, 8f + style, 1);
            if (style > 1)
                Tower(plot + new Vector3(0, 8f + style, -3f), w * .70f, d * .72f, random.Next(42, 111), 1, style % 2 == 0);
            Box(plot + new Vector3(0f, 4f, -d * .52f), new Vector3(w * .68f, .41f, .81f), rose);
            Box(plot + new Vector3(w * .38f, 13.5f, -d * .52f), new Vector3(.62f, 18f, .58f), violet);
            Box(plot + new Vector3(-w * .38f, 12f, -d * .515f), new Vector3(.95f, 13.5f, .55f), cyan);
            if (style == 6)
                Billboard(plot + new Vector3(0f, 19.5f, -d * .54f), 0f, 1, 24f);
        }

        private void Industrial(Vector3 plot, float w, float d, int style)
        {
            Podium(plot, w, d, 11f + style * 1.1f, 2);
            if (style < 6)
            {
                for (int i = -1; i <= 1; i++)
                {
                    float height = 31f + 5f * (i + style);
                    Vector3 stack = plot + new Vector3(i * w * .27f, height * .5f, d * .21f);
                    Box(stack, new Vector3(4.8f, height, 5.8f), steel);
                    for (float y = height - 10f; y < height; y += 3.7f)
                        Box(new Vector3(stack.x, y, stack.z), new Vector3(5.5f, .49f, 6.1f), amber);
                }
                Box(plot + new Vector3(0, 19f, -d * .26f), new Vector3(w * .74f, 5f, 5.5f), steel);
                Beam(plot + new Vector3(-w * .44f, 23f, 0), plot + new Vector3(w * .44f, 28f, 0), 2.7f, 2.7f, paving);
            }
            else
                Tower(plot + Vector3.up * 17f, w * .68f, d * .68f, random.Next(24, 73), 2, false);
        }

        private void Harbor(Vector3 plot, float w, float d, int style, Material water)
        {
            if (style < 3)
            {
                Box(plot + new Vector3(0f, .015f, 0f), new Vector3(w, .025f, d), water);
                foreach (int side in new[] { -1, 1 })
                {
                    Box(plot + new Vector3(side * w * .5f, .35f, 0f), new Vector3(.8f, .7f, d), paving);
                    Box(plot + new Vector3(0f, .35f, side * d * .5f), new Vector3(w, .7f, .8f), violet);
                }
                return;
            }
            Podium(plot, w, d, 10f, 3);
            Tower(plot + Vector3.up * 10f, w * .68f, d * .66f, random.Next(56, 151), 3, true);
            if (style > 6)
                Tower(plot + new Vector3(w * .26f, 10f, d * .1f), w * .37f, d * .43f, random.Next(32, 75), 3, false);
        }

        private void Gardens(Vector3 plot, float w, float d, int style, Material garden, Material glasshouse)
        {
            if (style < 5)
            {
                Box(plot + Vector3.up * .052f, new Vector3(w, .10f, d), garden);
                for (int x = -1; x <= 1; x++)
                {
                    for (int z = -1; z <= 1; z++)
                    {
                        Vector3 at = plot + new Vector3(w * .29f * x, 0f, d * .29f * z);
                        float h = random.Next(6, 13);
                        Box(at + Vector3.up * (h * .35f), new Vector3(.42f, h * .7f, .42f), steel);
                        Box(at + Vector3.up * (h * .76f), new Vector3(h * .54f, h * .43f, h * .49f), garden, 37f);
                        Box(at + Vector3.up * (h * .98f), new Vector3(h * .32f, h * .30f, h * .34f), glasshouse, 29f);
                    }
                }
                return;
            }

            Podium(plot, w, d, 10f, 4);
            Tower(plot + Vector3.up * 10f, w * .65f, d * .72f, random.Next(31, 84), 4, style >= 7);
            Box(plot + new Vector3(0, 10.4f, 0), new Vector3(w * .97f, .75f, d * .97f), garden);
        }

        private void Podium(Vector3 plot, float width, float depth, float height, int district)
        {
            Vector3 position = plot + Vector3.up * (height * .5f);
            Vector3 size = new(width, height, depth);
            Box(position, size, facades[district]);
            Solid("Building", position, size, Quaternion.identity);
            Box(plot + Vector3.up * height, new Vector3(width + 1.3f, .56f, depth + 1.3f), steel);
            Box(plot + new Vector3(0f, height + .41f, -depth * .52f), new Vector3(width + .74f, .13f, .33f), Accent(district));
        }

        private void Tower(Vector3 foot, float width, float depth, float height, int district, bool stepped)
        {
            Vector3 size = new(width, height, depth);
            Vector3 center = foot + Vector3.up * (height * .5f);
            Box(center, size, facades[district]);
            Solid("Tower", center, size, Quaternion.identity);
            float cap = stepped ? 13f + height * .16f : 4.5f;
            Vector3 roof = foot + Vector3.up * height;
            Box(roof + Vector3.up * (cap * .41f), new Vector3(width * .68f, cap, depth * .68f), facades[district]);
            for (int i = 0; i < 3; i++)
            {
                float y = height * (.30f + i * .33f);
                Box(foot + Vector3.up * y, new Vector3(width * 1.045f, .42f, depth * 1.042f), steel);
            }
            Material trim = Accent(district);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * width * .503f;
                Box(foot + new Vector3(x, height * .52f, -depth * .501f),
                    new Vector3(.16f, height * .88f, .38f), trim);
                Box(foot + new Vector3(x, height * .52f, depth * .501f),
                    new Vector3(.16f, height * .88f, .38f), trim);
            }
            Box(roof + new Vector3(0f, cap * .89f, 0f), new Vector3(width * .7f, .38f, depth * .7f), trim);
        }
    }
}
