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
- The arch is 18 m between legs at scale 1. On paved circuits X is scaled so the legs stand 1.5 m behind the
  barrier line (`RoadHalf + 5.2 m + 1.5 m` each side), and Y/Z by 1.35 so it reads as a large gate (about 12 m
  tall). Legs are solid colliders.
- Timing planes span barrier to barrier, so a car on the run-off still crosses them.

## How it works in code (SplitGates.cs)
- `GroundLayout.SplitPoints`: plan points (x, z) where each zone ends. Gate 0 (start/finish) is station 27 m.
  The course finds the nearest station to each point, then slides it up to 70 m either way until the arch sits
  on a straight bit (no more than 4 degrees of turn over 30 m) with no other part of the circuit near its legs.
  The log line `<track>: split N arch at station S m` shows where each one landed.
- Gate count is per layout now (`GroundCourse.Markers` is `GateStations.Length`). Offroad courses keep
  `GroundLayout.Markers`; a paved layout with no split points still gets 9 evenly spread markers.
- Arches live under a "Split gates" object, not the static-batched venue, so the display on the next gate can
  light green (`SetGate`). The venue keeps its stands, towers and billboards clear of the arches.
- Timing planes span barrier to barrier (`Shoulder * 2`). Records keep their ids: ghost splits are worked out
  from the replay at the current gates, so personal bests survive the change.

## Current tracks
- Ringward Dome: start/finish at 27 m, split at 1158 m (middle of the back straight) of 1816 m.
- Kraken Grand Prix: start/finish 27 m, splits at 853 m (after the north hairpins), 1639 m (after the esses),
  2495 m (after the inner hairpin), of 3113 m.

## Adding a new circuit
Set `SplitPoints` to the zone ends from the track map (3 to 5 for a road course, one opposite start/finish on
an oval), build, and check the log lines and the `-dome-shots` split views (`<track>-split-N.bmp`).
