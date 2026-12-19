using System.Threading.Tasks;
using UnityEngine;

namespace BurnWindow
{
    // Seamless ground textures for the offroad terrain, painted from noise at load (the project carries no image
    // encoders and no texture packs). Each layer has an albedo map with height in alpha (for height blending) and a
    // detail map: tangent normal in RG, smoothness in B, occlusion in A.
    internal static class OffroadTextures
    {
        internal const int Size = 512;

        internal enum Layer { Dirt, Gravel, Ice, Slush, Rock }

        internal static (Texture2D Albedo, Texture2D Detail) Build(Layer layer)
        {
            var height = new float[Size * Size];
            var color = new Color[Size * Size];
            var smooth = new float[Size * Size];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = x / (float)Size, v = y / (float)Size;
                    int i = y * Size + x;
                    switch (layer)
                    {
                        case Layer.Dirt: Dirt(u, v, out height[i], out color[i], out smooth[i]); break;
                        case Layer.Gravel: Gravel(u, v, out height[i], out color[i], out smooth[i]); break;
                        case Layer.Ice: Ice(u, v, out height[i], out color[i], out smooth[i]); break;
                        case Layer.Slush: Slush(u, v, out height[i], out color[i], out smooth[i]); break;
                        default: Rock(u, v, out height[i], out color[i], out smooth[i]); break;
                    }
                }
            });

            float strength = layer switch
            {
                Layer.Gravel => 5.5f, Layer.Rock => 6f, Layer.Dirt => 4f, Layer.Ice => 2.2f, _ => 2.5f
            };
            var albedo = new Color32[Size * Size];
            var detail = new Color32[Size * Size];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    int i = y * Size + x;
                    float l = height[y * Size + (x + Size - 1) % Size], r = height[y * Size + (x + 1) % Size];
                    float d = height[((y + Size - 1) % Size) * Size + x], t = height[((y + 1) % Size) * Size + x];
                    var normal = new Vector3((l - r) * strength, (d - t) * strength, 1f).normalized;
                    float cavity = Mathf.Clamp01(.5f + (height[i] - (l + r + d + t) * .25f) * 6f);
                    Color c = color[i];
                    albedo[i] = new Color32(Byte(c.r), Byte(c.g), Byte(c.b), Byte(height[i]));
                    detail[i] = new Color32(Byte(normal.x * .5f + .5f), Byte(normal.y * .5f + .5f), Byte(smooth[i]),
                        Byte(Mathf.Lerp(.55f, 1f, cavity)));
                }
            });
            return (Texture(albedo, $"{layer} albedo", false), Texture(detail, $"{layer} detail", true));
        }

        // Large-scale variation over hundreds of metres, to break up tiling: R and G are two noise fields.
        internal static Texture2D Macro()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * 4f, v = y / (float)size * 4f;
                    float a = Noise.FbmTiled(u, v, 4, 5) * .5f + .5f;
                    float b = Noise.FbmTiled(u * 2f + 1.3f, v * 2f, 8, 4) * .5f + .5f;
                    pixels[y * size + x] = new Color32(Byte(a), Byte(b), 0, 255);
                }
            });
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Terrain macro", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Texture2D Texture(Color32[] pixels, string name, bool linear)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, linear)
            {
                name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static byte Byte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        private static float Smooth(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        // Packed orange-brown tholin dirt: fine grain, small clods and scuffs.
        private static void Dirt(float u, float v, out float height, out Color color, out float smooth)
        {
            float grain = Noise.FbmTiled(u * 64f, v * 64f, 64, 3);
            float soft = Noise.FbmTiled(u * 8f, v * 8f, 8, 4);
            Noise.Cells(u * 22f, v * 22f, 22, out float near, out float second, out int id);
            float clod = Smooth((.34f - near) / .2f) * (.4f + (id % 7) / 10f);
            Noise.Cells(u * 70f, v * 70f, 70, out float grit, out _, out int gid);
            float crumb = Smooth((.25f - grit) / .12f) * ((gid & 3) == 0 ? 1f : 0f);
            height = Mathf.Clamp01(.45f + soft * .35f + grain * .12f + clod * .22f + crumb * .12f);
            Color baseColor = Color.Lerp(new Color(.36f, .25f, .175f), new Color(.47f, .34f, .235f), .5f + soft * .9f);
            color = Color.Lerp(baseColor, new Color(.53f, .40f, .29f), clod * .5f + crumb * .4f) * (.9f + grain * .25f);
            smooth = .12f + grain * .03f;
        }

        // Rounded pale ice pebbles in a dark matrix.
        private static void Gravel(float u, float v, out float height, out Color color, out float smooth)
        {
            float matrix = Noise.FbmTiled(u * 48f, v * 48f, 48, 3);
            height = .18f + matrix * .08f;
            color = new Color(.25f, .195f, .155f) * (.9f + matrix * .3f);
            smooth = .1f;
            // Two sizes of stones, the bigger over the smaller.
            for (int pass = 0; pass < 2; pass++)
            {
                float scale = pass == 0 ? 46f : 22f;
                int period = pass == 0 ? 46 : 22;
                Noise.Cells(u * scale, v * scale, period, out float near, out _, out int id);
                float radius = .32f + (id % 13) / 40f;
                if (pass == 1 && (id & 1) == 0)
                    continue;
                float dome = Mathf.Sqrt(Mathf.Clamp01(1f - (near / radius) * (near / radius)));
                if (dome <= 0f)
                    continue;
                float stone = (pass == 0 ? .5f : .75f) + dome * .25f;
                if (stone <= height)
                    continue;
                height = stone;
                float tone = (id % 11) / 10f;
                Color pale = Color.Lerp(new Color(.56f, .55f, .52f), new Color(.70f, .66f, .60f), tone);
                Color dark = new Color(.43f, .37f, .32f);
                color = Color.Lerp(dark, pale, (id % 5) == 0 ? .3f : .9f) * (.8f + dome * .3f);
                smooth = .28f + dome * .12f;
            }
        }

        // Smooth grey-blue water ice with a thin frost, a few cracks and frozen bubbles.
        private static void Ice(float u, float v, out float height, out Color color, out float smooth)
        {
            float soft = Noise.FbmTiled(u * 6f, v * 6f, 6, 5);
            Noise.Cells(u * 9f, v * 9f, 9, out float near, out float second, out _);
            float crack = Smooth(1f - (second - near) / .045f);
            Noise.Cells(u * 31f, v * 31f, 31, out float fine, out float fine2, out _);
            float hairline = Smooth(1f - (fine2 - fine) / .03f) * .5f;
            float frost = Smooth(Noise.FbmTiled(u * 40f, v * 40f, 40, 3) * 1.6f + .2f);
            height = Mathf.Clamp01(.6f + soft * .15f - crack * .25f - hairline * .1f + frost * .05f);
            Color baseColor = Color.Lerp(new Color(.50f, .55f, .60f), new Color(.66f, .70f, .74f), .5f + soft);
            color = Color.Lerp(baseColor, new Color(.80f, .80f, .80f), frost * .35f);
            color = Color.Lerp(color, new Color(.30f, .33f, .37f), crack * .6f + hairline * .3f);
            smooth = Mathf.Lerp(.78f, .45f, frost) - crack * .2f;
        }

        // Dark methane-soaked ground: wet sheen, ripples and puddles.
        private static void Slush(float u, float v, out float height, out Color color, out float smooth)
        {
            float soft = Noise.FbmTiled(u * 10f, v * 10f, 10, 4);
            float ripple = Noise.FbmTiled(u * 3f, v * 36f, 3, 2);
            float puddle = Smooth((soft + .05f) / .15f);
            height = Mathf.Clamp01(.4f + soft * .2f + ripple * .05f * (1f - puddle));
            color = Color.Lerp(new Color(.20f, .15f, .11f), new Color(.11f, .085f, .07f), puddle);
            smooth = Mathf.Lerp(.55f, .9f, puddle);
        }

        // Fractured, layered water-ice bedrock for steep ground: strata, joints and sediment in the cracks.
        private static void Rock(float u, float v, out float height, out Color color, out float smooth)
        {
            float warp = Noise.FbmTiled(u * 4f, v * 4f, 4, 3);
            float warp2 = Noise.FbmTiled(u * 3f + 7.3f, v * 3f, 3, 3);
            // Strata dominate: bands of differing hardness, lightly wavy.
            float band = (v + warp * .06f) * 11f;
            float strata = Mathf.Sin(band * Mathf.PI * 2f) * .5f + .5f;
            float layer = Mathf.Floor(band) * .37f % 1f;
            // Broken joints, warped and stretched along the bedding so they read as fractured slabs, not tiles.
            Noise.Cells(Mathf.Repeat(u + warp2 * .12f, 1f) * 4f, Mathf.Repeat(v + warp * .1f, 1f) * 8f, 4, out float near, out float second, out int id);
            float joint = Smooth(1f - (second - near) / .025f) * Smooth(Noise.FbmTiled(u * 12f, v * 12f, 12, 2) * 3f + .4f);
            float grain = Noise.FbmTiled(u * 50f, v * 50f, 50, 3);
            float pits = Smooth((Noise.FbmTiled(u * 20f, v * 20f, 20, 3) - .25f) / .1f);
            float face = (id % 9) / 9f;
            height = Mathf.Clamp01(.5f + face * .1f + strata * .18f + layer * .1f + grain * .12f - joint * .25f - pits * .1f);
            Color baseColor = Color.Lerp(new Color(.40f, .36f, .33f), new Color(.56f, .53f, .50f),
                strata * .45f + layer * .35f + face * .2f);
            color = Color.Lerp(baseColor, new Color(.36f, .29f, .23f), joint * .35f + pits * .2f + Smooth(-grain * 2f) * .2f) *
                (.88f + grain * .24f);
            smooth = .22f + face * .1f;
        }

        // A tyre-tread strip for the tracks: tread blocks across, soft edges, alpha in A.
        internal static Texture2D Tread()
        {
            const int width = 64, length = 128;
            var pixels = new Color32[width * length];
            for (int y = 0; y < length; y++)
                for (int x = 0; x < width; x++)
                {
                    float u = (x + .5f) / width, v = (y + .5f) / length;
                    float edge = Smooth(Mathf.Min(u, 1f - u) / .14f);
                    // Chevron lugs, staggered left and right of the centre.
                    float side = u < .5f ? 1f : -1f;
                    float phase = Mathf.Repeat(v * 8f + Mathf.Abs(u - .5f) * 1.6f * side + (side > 0 ? 0f : .5f), 1f);
                    float lug = Smooth((phase - .1f) / .08f) * Smooth((.55f - phase) / .08f);
                    float groove = Smooth(1f - Mathf.Abs(u - .5f) / .04f);
                    float depth = Mathf.Lerp(.55f, 1f, lug) * (1f - groove * .6f);
                    pixels[y * width + x] = new Color32(Byte(depth), Byte(depth), Byte(depth), Byte(edge * (.6f + .4f * lug)));
                }
            var texture = new Texture2D(width, length, TextureFormat.RGBA32, true, true)
            {
                name = "Tyre tread", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
