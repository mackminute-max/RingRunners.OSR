# Road surface system (paved circuits)

Mack, 2026-12-19: paved roads should not look or feel like a perfectly flat plane. Use the same hybrid
technique as Dunehammer (baked heightmap plus Blender pieces), with laid rubber on the high-traffic line and
real-track imperfections. Every paved GroundLayout gets it automatically (`RoadSurface.cs`), worked out from the
track's own path, so a new circuit needs no extra data.

## The heightmap (road space)
A grid of 1 m rows along the road by 33 columns across it. Composed of:
- a crown (edges 3 cm below the centre on flat road, less in banked turns),
- long low swells (about 1 cm, 41 m and 97 m waves) and a slight cross-fall that changes along the lap,
- braking ripples (2 mm, 5.5 m waves) in the two tyre lanes before corners,
- rutting (2 mm) where the rubber is laid,
- 2.5 mm dips about 2 m long at construction joints every 150 to 320 m.
The amplitudes were halved after the first pass made rival cars touch more at low gravity; keep the rival
race checks in -ground-slide-smoke and -ground-class-smoke passing when tuning them.
It never rises above the track frame, so cars, gates and props placed on the frame never start inside the road.
The road mesh (1 m rows, 17 columns) and its collider follow it, so cars feel the ripples. Off the paved road the
lift eases back to zero at the barrier line; shoulders, lines, kerbs and barriers follow it through
`GroundCourse.Lift(station, offset)`.

## The surface map (TrackSurface.shader)
Same grid, baked into a texture: R laid rubber, G asphalt age, B skid marks, A crack density.
- Racing line from the track's curvature: outside, apex, outside; steady just inside the middle on the oval.
- Rubber: two tyre lanes 0.85 m either side of the line on a wider haze, heavier in braking zones, corners,
  exits and over the grid and launch area.
- Skid marks in braking zones; resurfaced blocks of newer and older asphalt, some over one lane only;
  sealed crack clusters off the line and on old asphalt; marbles, oil drips and edge dust.
Over procedural asphalt grain with exposed stones that fade to their average in the distance.

## Blender pieces (tools/blender/rr_trackside_kit.py, made by Codex)
RR_TRK_Road_Patch_A / _B (saw-cut repairs), RR_TRK_Road_Sealant (crack sealant lines), RR_TRK_Drain_Grate
(edge drains, flat sections only), laid by `RoadSurface.LayPieces` on the heightmap with the local tilt.
Construction joints are drawn as surface-following bands (`RoadSurface.Decal`) so they follow the crown.
RR_TRK_Road_Seam exists in the kit for straight, flat joints.

## Checking
`-kraken-dome-smoke -dome-shots` (or `-ringward-dome-smoke`) logs a `road surface:` line (rows, mean rubber,
line range, braking zones, joints) and writes `surface-brake`, `surface-corner` and `surface-low` views of the
hardest braking zone.
