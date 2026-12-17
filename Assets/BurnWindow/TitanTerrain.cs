using UnityEngine;

namespace BurnWindow
{
    internal enum TitanBiome { Shore, Dunes, Basin, Basalt, Frost, Canyon }

    internal sealed class TitanTerrain
    {
        internal static readonly TitanTerrain Shore = new(TitanBiome.Shore);
        internal readonly TitanBiome Biome;
        internal readonly Color Sand;
        internal readonly Color Rock;
        internal readonly Color Haze;
        internal readonly Color Liquid;
        internal bool IsDuneSea => Biome == TitanBiome.Dunes;
        internal bool IsShore => Biome == TitanBiome.Shore;
        internal readonly Vector3 Sun;

        // Rooted bedrock shoulders and distant scarps, in world meters.
        internal static readonly (Vector2 Center, Vector2 Extent, float Height)[] DuneOutcrops =
        {
            (new(-360f, 590f), new(190f, 300f), 64f),
            (new(557f, 1240f), new(165f, 320f), 108f),
            (new(-436f, 2240f), new(130f, 340f), 93f),
            (new(630f, 3260f), new(210f, 360f), 125f),
            (new(-620f, 4110f), new(290f, 410f), 96f),
            (new(1080f, 4700f), new(330f, 540f), 144f),
            (new(-1250f, 1420f), new(490f, 420f), 152f),
            (new(1340f, 2440f), new(410f, 660f), 181f)
        };
        internal readonly float Fog;
        internal bool IsCanyon => Biome == TitanBiome.Canyon;
        internal bool HasLake => Biome is TitanBiome.Shore or TitanBiome.Basin or TitanBiome.Canyon;
        internal float LakeLevel => IsShore ? 0f : 3f;

        private readonly Vector2[] spine;
        private readonly float spacing;
        private readonly float reliefScale;

        internal TitanTerrain(TitanBiome biome, Vector2[] spine = null, float spacing = 0f, float reliefScale = 1f)
        {
            Biome = biome;
            this.spine = spine;
            this.spacing = spacing;
            this.reliefScale = reliefScale;

            (Color Sand, Color Rock, Color Haze, Color Liquid, float Fog) palette = biome switch
            {
                TitanBiome.Dunes => (new(.55f, .345f, .225f), new(.60f, .52f, .43f), new(.66f, .44f, .277f), Color.black, .00095f),
                TitanBiome.Basin => (new(.58f, .41f, .29f), new(.60f, .48f, .35f), new(.67f, .47f, .32f), new(.105f, .078f, .067f), .00094f),
                TitanBiome.Basalt => (new(.42f, .322f, .263f), new(.51f, .434f, .376f), new(.53f, .392f, .305f), Color.black, .00113f),
                TitanBiome.Frost => (new(.62f, .448f, .31f), new(.70f, .602f, .493f), new(.66f, .422f, .27f), Color.black, .00122f),
                TitanBiome.Canyon => (new(.53f, .357f, .245f), new(.64f, .484f, .345f), new(.66f, .449f, .286f), new(.123f, .092f, .073f), .00092f),
                _ => (Color.white, Color.white, new(.80f, .48f, .29f), Color.black, .00145f)
            };
            (Sand, Rock, Haze, Liquid, Fog) = palette;
            Sun = biome switch
            {
                TitanBiome.Basin => new(.60f, .24f, .78f),
                TitanBiome.Basalt => new(-.55f, .32f, .76f),
                TitanBiome.Frost => new(-.72f, .34f, .56f),
                TitanBiome.Canyon => new(-.65f, .50f, .57f),
                _ => new(-.46f, .27f, .85f)
            };
        }

        internal Vector2 SampleSpine(float z)
        {
            float point = Mathf.Clamp(z / spacing, 0f, spine.Length - 1);
            int i = Mathf.Min((int)point, spine.Length - 2);
            float t = point - i;
            Vector2 a = spine[Mathf.Max(0, i - 1)];
            Vector2 b = spine[i];
            Vector2 c = spine[i + 1];
            Vector2 d = spine[Mathf.Min(spine.Length - 1, i + 2)];
            return .5f * ((2f * b) + (-a + c) * t +
                (2f * a - 5f * b + 4f * c - d) * (t * t) + (-a + 3f * b - 3f * c + d) * (t * t * t));
        }

        internal float Surface(float x, float z) => HasLake ? Mathf.Max(LakeLevel, Ground(x, z)) : Ground(x, z);

        internal float Ground(float x, float z) => SampleGround(x, z, out _, out _);

        internal float SampleGround(float x, float z, out float stone, out float wet)
        {
            stone = wet = 0f;
            if (IsShore)
                return BlackshoreCourse.Surface(x, z);
            if (IsDuneSea)
                return DuneGround(x, z, out stone);

            Vector2 axis = SampleSpine(z);
            float lateral = x - axis.x;
            float broad = Relief(x, z, .0027f, 33f);
            float fine = Relief(x, z, .017f, 76f);
            float ground = Biome switch
            {
                TitanBiome.Basin => BasinGround(lateral, z, axis.y, broad, fine, out stone, out wet),
                TitanBiome.Basalt => BasaltGround(lateral, z, axis.y, broad, fine, out stone, out wet),
                TitanBiome.Frost => FrostGround(x, lateral, z, axis.y, broad, fine, out stone),
                _ => CanyonGround(lateral, z, axis.y, broad, fine, out stone, out wet)
            };
            return ground * reliefScale;
        }

        private static float BasinGround(float lateral, float z, float rise, float broad, float fine,
            out float stone, out float wet)
        {
            float headland = 144f + 96f * Mathf.Sin(z * .0027f + .6f) + 45f * Mathf.Sin(z * .009f) + 58f * broad;
            float mainland = Ramp(-26f, 112f, -lateral - headland);
            float scarp = Ramp(42f, 142f, -lateral - headland);
            float shelf = Ramp(240f, 680f, -lateral);
            float islandBank = 103f + 65f * Mathf.Sin(z * .003f - 1.2f);
            float islets = (1f - Ramp(18f, 108f, Mathf.Abs(lateral - islandBank))) * Ramp(.49f, .77f, broad);
            float line = (1f - Ramp(39f, 119f, Mathf.Abs(lateral + 27f * Mathf.Sin(z * .004f)))) * Ramp(3f, 14f, rise);
            float height = -10f + mainland * (23f + 23f * broad) + scarp * (29f + 24f * fine) +
                shelf * (25f + 56f * broad) + islets * (22f + 16f * fine) + line * (8f + rise) + 2.2f * fine;
            stone = Mathf.Clamp01(.76f * scarp + .63f * islets + .25f * line) * (.67f + .33f * fine);
            wet = (1f - Ramp(4f, 15f, height)) * .82f;
            return height;
        }

        private static float BasaltGround(float lateral, float z, float rise, float broad, float fine,
            out float stone, out float wet)
        {
            float edge = Mathf.Abs(lateral);
            float terraces = (rise + 4f * (broad - .5f)) / 12f;
            float table = (Mathf.Floor(terraces) + Ramp(.16f, .86f, Mathf.Repeat(terraces, 1f))) * 12f;
            float escarpment = 102f + 42f * Mathf.Sin(z * .004f + (lateral < 0f ? .9f : 2f)) + 59f * broad;
            float rim = Ramp(escarpment - 45f, escarpment + 26f, edge);
            float outer = Ramp(escarpment + 95f, escarpment + 165f, edge);
            float drainage = 35f * Mathf.Sin(z * .006f) + 20f * Mathf.Sin(z * .010f);
            float runnel = Mathf.Abs(lateral - drainage);
            float tributary = Mathf.Abs(lateral - drainage - 54f - 33f * Mathf.Sin(z * .005f));
            float channel = Mathf.Max(1f - Ramp(3f, 21f, runnel), (1f - Ramp(2f, 17f, tributary)) * Ramp(.39f, .63f, broad));
            float height = 9f + table + rim * (24f + 33f * broad) + outer * (30f + 43f * broad) +
                4.5f * fine - channel * 5.8f;
            stone = Mathf.Clamp01(.30f + .56f * rim + .26f * fine - .42f * channel);
            wet = Mathf.Clamp01(.24f + .68f * channel + .12f * broad - .20f * outer);
            return height;
        }

        private static float FrostGround(float x, float lateral, float z, float rise, float broad, float fine, out float stone)
        {
            float edge = Mathf.Abs(lateral);
            float band = Relief(x * .42f + z * .61f, z * .57f - x * .87f, .0068f, 6f);
            float ribs = Ramp(.40f, .79f, band) * (9f + 17f * broad);
            float paleBeds = Ramp(43f, 208f, edge) * Ramp(.40f, .76f, broad);
            float ledge = 111f + 36f * Mathf.Sin(z * .005f + (lateral < 0f ? .4f : 2.3f)) + 38f * fine;
            float scarp = Ramp(ledge, ledge + 26f, edge) * Ramp(.49f, .73f, band);
            float riseToBluff = Ramp(175f, 510f, edge);
            stone = Mathf.Clamp01(.74f * paleBeds + .72f * scarp + .41f * Ramp(.49f, .83f, band) + .13f * fine);
            return 6f + rise * .76f + 6f * broad + ribs + paleBeds * (12f + 23f * fine) +
                scarp * (10f + 16f * broad) + riseToBluff * (14f + 38f * broad);
        }

        private static float CanyonGround(float lateral, float z, float rise, float broad, float fine,
            out float stone, out float wet)
        {
            float edge = Mathf.Abs(lateral);
            float side = lateral < 0f ? -1f : 1f;
            float gullyPhase = .5f + .5f * Mathf.Sin(z * .009f + side * 1.25f);
            float width = CanyonEdge(z, lateral) + Ramp(.74f, .99f, gullyPhase) * (14f + 44f * broad);
            float wallEdge = width + 9f * (fine - .5f);
            float lowerWall = Ramp(wallEdge - 15f, wallEdge + 24f, edge);
            float upperWall = Ramp(wallEdge + 14f, wallEdge + 63f, edge);
            float cap = Ramp(wallEdge + 63f, wallEdge + 118f, edge);
            float channelAxis = 13f * Mathf.Sin(z * .005f) + 6f * Mathf.Sin(z * .012f);
            float bank = Ramp(9f + 6f * broad, 27f + 10f * broad, Mathf.Abs(lateral - channelAxis));
            float floor = Mathf.Lerp(-3f + fine * 2.6f, 7f + rise * .41f + fine * 3.5f, bank);
            float height = floor + lowerWall * (35f + 24f * broad) + upperWall * (83f + 25f * broad) +
                cap * (14f + 21f * fine);
            stone = Mathf.Clamp01(.81f * lowerWall + .16f * upperWall - .19f * cap + .14f * fine);
            wet = 1f - Ramp(3f, 13f, height);
            return height;
        }

        private static float Relief(float x, float z, float scale, float seed) =>
            Mathf.Clamp01(Mathf.PerlinNoise(x * scale + seed, z * scale + seed * .61f));

        internal static float DuneGround(float x, float z, out float exposedStone)
        {
            float along = x * .51f + z * .86f;
            float across = x * .86f - z * .51f;
            float phase = Mathf.Repeat((across + 30f * Mathf.Sin(along * .0045f) +
                11f * Mathf.Sin(along * .012f + 1.1f)) / 168f + .17f, 1f);
            // Broad windward slope with a much shorter slip face.
            float crest = phase < .78f ? Ramp(0f, .78f, phase) : 1f - Ramp(.78f, 1f, phase);
            float height = 21f + 11f * Mathf.Sin(along * .0036f + across * .009f) +
                5f * Mathf.Sin(along * .0083f - across * .011f);
            float basin = 5f + 7f * Mathf.Sin(along * .0017f) + 3f * Mathf.Cos(across * .013f);
            float bedrock = 0f;
            exposedStone = 0f;
            foreach (var outcrop in DuneOutcrops)
            {
                float dx = (x - outcrop.Center.x) / outcrop.Extent.x;
                float dz = (z - outcrop.Center.y) / outcrop.Extent.y;
                float extent = dx * dx + dz * dz;
                if (extent >= 1.24f)
                    continue;

                float rockX = x * .82f + z * .57f;
                float rockZ = z * .82f - x * .57f;
                float erosion = Mathf.Clamp01(Mathf.PerlinNoise(rockX * .022f + 16.1f, rockZ * .014f + 53.2f)) - .5f;
                float cracks = Mathf.Clamp01(Mathf.PerlinNoise(rockX * .056f + 87.6f, rockZ * .029f + 9.3f)) - .5f;
                float radius = Mathf.Sqrt(extent) + .104f * erosion + .033f * cracks;
                float scree = 1f - Ramp(.32f, 1.05f, radius);
                float scarp = 1f - Ramp(.42f, .78f, radius);
                float cap = 1f - Ramp(.27f, .48f, radius);
                bedrock = Mathf.Max(bedrock, outcrop.Height * (.27f * scree + .55f * scarp + .18f * cap));
                exposedStone = Mathf.Max(exposedStone, 1f - Ramp(.39f, .89f, radius));
            }
            return basin + Mathf.Lerp(height * crest, 0f, exposedStone * .86f) + bedrock;
        }

        internal static float CanyonEdge(float z, float offset)
        {
            float throat = Mathf.SmoothStep(94f, 62f, Mathf.InverseLerp(140f, 600f, z));
            return throat + 10f * Mathf.Sin(z * .013f + (offset < 0f ? 1.4f : -.75f)) +
                5f * Mathf.Sin(z * .041f + (offset < 0f ? 2.1f : .41f));
        }

        private static float Ramp(float from, float to, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    }
}
