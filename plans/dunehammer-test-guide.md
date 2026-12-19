# Dunehammer test guide

Dunehammer is the Offroad class rally-cross course on Titan: about 2.8 km a lap over dirt, gravel, an ice pan,
a methane ford, a canyon, a hairpin, the gully jump, the whoops and the kicker before the line.

## Getting there

1. Racing > Ground (or the Racing Hub's Ground page).
2. Course: step to **Dunehammer**. The Ground tracks are Kraken Grand Prix, Ringward Dome and Dunehammer (Copper
   Ridge and the open Ringward Oval have been removed from the game).
3. Car: **Vanden V-740R** (Offroad). Other cars run too, but they are tuned for tarmac.
4. Sky: **Day** (amber haze, low sun) or **Night** (Saturnshine, headlight, lit paddock and gates).
5. Solo time trial or Arcade race.

Dunehammer runs at the Ground gravity setting like the other circuits (Earth, 9.81 m/s², by default).

## What to look at

- **Terrain**: rolling eroded dunes, ridges and the rim around the basin, not flat planes. The course is carved in,
  with banked berms on the fast corners, a packed darker racing line, and loose gravel at the edges.
- **Surfaces**: dirt (default), gravel in the switchbacks and after the hairpin (looser), the ice pan (very slippery,
  long braking), the ford (slush, drag, splash). The tyres leave tracks that fade, and the line darkens as you lap.
- **Jumps**: the gully jump (about 2.0 km) is a tabletop: at about 29 m/s (105 km/h) you clear the table and land
  on its down slope; slower and you land on the flat top. The kicker before the line is small. The car levels itself a little in the air.
- **Suspension**: on the V-740R, chase cam or free look: the arms swing, the damper rod slides into its body and the
  spring compresses, front and rear, on landings, whoops and berms.
- **Wheels**: no tyre should sink into banks, berms, crests or kerbs on any car (this was a reported bug).
- **Fog and haze**: amber ground fog pools in the basin, the ford and the gully; it is darker and bluer at night.
- **Route marking**: an arch over every checkpoint, and marker posts along both edges all the way round (closer on
  the outside of bends and on the ice pan).
- **Kit**: start and checkpoint arches, timing posts, marker posts (knock them over), bales, ramps, cliffs, boulders,
  paddock habs and beacon masts, all from the Blender offroad kit.

## Things to report

- Any spot where the car snags, gets stuck, launches oddly or is put back on track (rejoin) when you were fine.
- Any tyre or body visibly inside the ground.
- Corners where the AI pace in the Arcade race feels wrong.
- Fog that looks like flat sheets, or night views that are too dark to drive.

## Smoke checks

    .\tools\run-smoke-tests.ps1 -Only dunehammer

`-dunehammer-drive-smoke` drives three AI laps in the V-740R and checks every surface, both jumps, suspension
travel, tyre tracks, rejoins and tyre clipping; `-dunehammer-smoke` runs a two lap Arcade race. Add `-dune-shots`
(and `-night`) to the drive to write review captures to the verification folder.
