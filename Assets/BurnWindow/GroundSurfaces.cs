using UnityEngine;

namespace BurnWindow
{
    // The kinds of ground a tyre can be on. The offroad terrain paints the first four as its layers.
    internal enum SurfaceKind
    {
        Dirt = 0,
        Gravel = 1,
        Ice = 2,
        Slush = 3,
        Rock = 4,
        Asphalt = 5
    }

    // One surface table for every Ground course (plans/offroad-course.md, 4.1). Grip is relative to asphalt at 1.37,
    // the value the tarmac courses have always used, so they drive exactly as before.
    internal static class GroundSurfaces
    {
        internal const float AsphaltGrip = 1.37f;

        internal readonly struct Surface
        {
            internal readonly float Grip;
            // Extra drag (m/s^2 per m/s of speed) while the tyre rolls through it.
            internal readonly float Drag;
            // 0 smooth, 1 very rough: feeds haptics, dust and the camera.
            internal readonly float Roughness;

            internal Surface(float grip, float drag, float roughness)
            {
                Grip = grip;
                Drag = drag;
                Roughness = roughness;
            }
        }

        private static readonly Surface[] Table =
        {
            new(1.05f, .010f, .45f), // Dirt: planted but slides on demand
            new(.90f, .022f, .75f),  // Gravel: drifty, rattly, scrubs speed
            new(.55f, .002f, .12f),  // Ice: long smooth slides, no sudden snap
            new(.70f, .085f, .40f),  // Slush (the methane ford): drags you down
            new(1.20f, .004f, .70f), // Rock: hard and grippy
            new(AsphaltGrip, 0f, .05f)
        };

        internal static Surface Get(SurfaceKind kind) => Table[(int)kind];

        internal static string Label(SurfaceKind kind) => kind.ToString().ToUpperInvariant();
    }

    // What one wheel finds under it: blended grip and drag, and the dominant surface for tracks and effects.
    internal struct SurfaceSample
    {
        internal float Grip, Drag, Roughness;
        internal SurfaceKind Kind;

        internal static SurfaceSample Of(SurfaceKind kind)
        {
            GroundSurfaces.Surface surface = GroundSurfaces.Get(kind);
            return new SurfaceSample { Grip = surface.Grip, Drag = surface.Drag, Roughness = surface.Roughness, Kind = kind };
        }

        internal static SurfaceSample Grippy(float grip) => new()
        {
            Grip = grip,
            Roughness = 1f - Mathf.InverseLerp(.6f, GroundSurfaces.AsphaltGrip, grip),
            Kind = grip >= 1.3f ? SurfaceKind.Asphalt : grip >= .95f ? SurfaceKind.Dirt : SurfaceKind.Gravel
        };
    }
}
