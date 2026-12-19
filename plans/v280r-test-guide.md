# Vanden V-280R motorcycle: test guide

The motorcycle is now the Vanden V-280R enclosed racer, modelled from the art handoff, with new arcade handling.
Pick it with **Vehicle: Motorcycle** in Quick Race, Time Trial, Free Roam or the Garage.

## What changed
- **Model**: compact teardrop body, smoked see-through canopy with the rider inside, fat round racing tyres,
  hub-centre front steering. The front wheel and fender steer, both wheels spin, and the swingarms and dampers
  move with the suspension.
- **Handling** (second pass, after Mack's playtest): the stick asks for a line and the bike delivers it at once.
  It reaches 90% of its turn rate in about 0.12 s, turns at about 43 degrees a second at 110 km/h and 31 degrees a
  second at 250 km/h (the first pass managed about 17 there), and leans deep into the turn (55-60 degrees, up to
  about 66 on banking). Cornering grip is arcade: up to about 4 g.
  No more sim-style low sides from sliding: only a hard, square wall hit puts the rider down.
- **Speed**: electric drive, 0-100 km/h in 2.4 s, 0-200 in 5.1 s, 337 km/h flat out when tucked (about 305
  upright). It stops from 160 km/h in about 57 m without lifting the rear.
- **Sense of speed**: the chase camera sits lower and closer, banks a little with the lean, and the view widens
  a bit more at top speed than in a car.

## Controls (unchanged)
- Steer: left stick / A D. Throttle: R2 / W. Brake: L2 / S.
- Tuck: right stick up / Up arrow (lower drag, higher top speed). Sit up: right stick down / Down arrow.
- R1 / Space: rear brake; at low speed it also tightens the turn for hairpins.
- Triangle / C cycles chase, low chase and cockpit views (cockpit is now inside the canopy).

## Things to check
1. **Kraken Grand Prix, Time Trial, motorcycle.** Take the hairpins at speed: the AI rider carries about
   115-130 km/h through the four tightest corners and laps in 57.4 s (first pass 62.8 s, the V-720R car 65.4 s,
   the V-990X 59.3 s, the old bike 136 s).
2. **Slalom feel.** On any straight, weave left and right at 40-80 km/h: the bike should flick quickly and hold
   a tight line without wobbling.
3. **High-speed sweepers** on Ringward Dome's banking: the bike should lean into the bank and hold the line flat out.
4. **Sense of speed** in the chase and low chase views above 250 km/h. Say if you want more camera bank, more
   widening or stronger speed streaks.
5. **Model (rider and front-end pass)**: the rider is now the full racing-suit driver from the turnaround (burgundy,
   ivory and charcoal suit, Vanden helmet with a dark visor, number 28), seated under the canopy and leaning with the
   bike. The front end is reworked: a chunkier swingarm, a steering upright plate with linkage, and a gold coil-over
   shock. Watch the front wheel steer and the suspension work over kerbs.
6. Hard braking from top speed: the bike should dive slightly and stop straight.

## Tuning
Pause, Dev tools, Motorcycle handling tuning: Low/High speed turning, Response, Grip, Power and Brakes still work
on the new model (1.0 is the stock tune).

Automated check: `-bike-arcade-smoke` (AI rider: acceleration, braking, two slaloms, steering response, hot laps
on Kraken Grand Prix, Ringward Dome and Copper Ridge, corner speeds). `-bike-arcade-smoke -bike-shots` (with
graphics) also writes review pictures of the bike on the Grand Prix.
