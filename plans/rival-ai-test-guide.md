# Ground rivals: test guide (pass 2, better drivers, no rubber banding)

Mack's report after pass 1: still winning by 15 s or more on every track and vehicle (Ringward Dome in the
V-720R 1:18.9 against 1:32.7; Kraken Grand Prix in the V-990X 2:46.6 against 3:02.7).

## What was wrong
The rivals' driving itself was slow. They planned corners with only about 60% of each car's real cornering grip and
braked with about half of what the brakes can do (they planned 17 m/s^2 lateral and 12 m/s^2 braking; the V-720R
actually does 2.8 g and 21.7 m/s^2, the V-990X 3.2 g and 29 m/s^2). They also drove near the middle of a 16 m wide
road. Their best possible lap was 6-10% slower than Mack's.

## What changed
- **No more catch-up.** The pass 1 catch-up (extra risk when behind you) is gone. Rivals are only as fast as
  they drive.
- **A real racing line** (GroundRaceLine): for each course the AI works out the smoothest path that fits on the
  road, outside on the way in, clipping the apex and out to the edge on the exit, using the full width.
- **Braking points and corner speeds from the vehicle's real limits** (GroundPilot): every point of the lap gets
  the speed the car's grip allows on that line (banking counted), and a backward pass sets braking points as late
  as the brakes allow. The numbers were calibrated with AI hot-lap sweeps until the car started to go off. Then the
  driver steers the line by pure pursuit.
- **Skill is how much of the limit they trust**: Easy 84%, Normal 97%, Hard 103% of the calibrated limit (Hard
  drives right at the edge). Talent spread between drivers is about 2.5%.
- **Racecraft**: they drive off the line only to pass, defend or give room, then rejoin it. Easy drivers no longer
  defend their position.
- Research behind it: full-width line and late apex for exit speed, braking as late as possible
  ([Racing line](https://en.wikipedia.org/wiki/Racing_line),
  [Coach Dave racecraft](https://coachdaveacademy.com/tutorials/racecraft-how-to-get-better-in-sim-racing/)).

## Measured (lap times; Mack's from his screenshots, 3 laps from a standing start)
| | Old AI best possible lap | New AI at the limit | Normal race winner | Mack |
| --- | --- | --- | --- | --- |
| V-720R, Ringward Dome | 29.4 s | 26.3 s | 25.8 s/lap | 26.3 s/lap |
| V-990X, Kraken GP | 59.3 s | 51.3 s | 53.0 s/lap | 55.5 s/lap |
| V-720R, Kraken GP | 65.4 s | 56.8 s | 59.8 s/lap (Hard 56.7) | |
| V-280R, Kraken GP | 57.4 s | 57.9 s | 59.2 s/lap (Hard 57.9) | lost with 3 wrecks |

Race tests (2-3 laps): a stand-in for you drives at the limit and starts last. On Normal the winning rival beats
it by about 1-4%, on Hard by 5-7%; on Easy (stand-in on pole) it wins by about 8%.

The motorcycle gained least: the V-280R rivals were already near what the bike can hold. Tell me if bike races
still feel easy and I'll look at the bike's own corner limits next.

## Things to check
1. **Ringward Dome, V-720R, Normal, 3 laps**: you should need laps around 26 s to win.
2. **Kraken GP, V-990X, Normal and Hard**: Hard rivals should be quicker than your old winning pace.
3. Watch the rivals' lines: wide on entry, tight at the apex, out to the edge on exit.
4. Contact: they race close; say if it is too rough.
5. **Easy** should still be comfortable.

Automated checks: `-rival-pace-smoke` (10 races), and `-rival-pace-smoke -pilot-sweep [-pilot-trusts 1,1.05]`
runs solo AI laps at chosen trust levels to recalibrate after handling changes.
