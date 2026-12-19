# Split gates rule (all circuits, new tracks included)

Mack, 2026-12-19: small timing posts and gates are replaced by fewer, larger time-split gates built from the
offroad kit's Gate Checkpoint Arch (`Resources/Ground/Offroad/RR_OFR_Gate_Checkpoint.fbx`, start line uses
`RR_OFR_Gate_Start.fbx`).

## Placement
- Gate 0 is always start/finish (Gate_Start arch).
- Ovals: exactly one split, at the halfway point of the back straight, opposite start/finish. 2 gates total.
- Longer circuits: split the lap into logical zones (sectors), one arch where each zone ends. A zone is a
  readable piece of the track: a long straight, a complex of linked corners, a hairpin section. Put the arch on a
  straight or the exit of a corner, never at a braking point or apex. Aim for 3 to 5 gates per lap; Kraken GP
  gets 4 (start/finish plus 3 zone splits).
- Point-to-point: start arch, zone splits as above, finish arch at the end.
- Offroad: arches clear of jump faces and landings (Dunehammer already places its own via `Layout.Markers`).

## Size
- The arch is 18 m between legs at scale 1. On paved circuits scale X so the legs stand on the barrier line
  (`RoadHalf + 5.2 m` each side), and scale Y/Z by about 1.3 so it reads as a large gate. Legs are solid colliders.
- Timing planes stay the full road width plus shoulders, so a car on the run-off still crosses them.

## Code notes (to do)
- `GroundCourse.Markers` is a constant 9 today; make the gate count per layout (`GroundLayout.Markers` stations)
  and check every user of `GateStations`/`Gates` (rivals, arcade race, HUD splits, verification flags).
- Remove the timing pylons/signal boxes on paved circuits; light the arch display instead for the active gate.
