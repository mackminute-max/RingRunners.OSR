# Ground rivals: test guide (faster, more aggressive AI)

Mack's report: races were too easy, and on the V-280R he lapped the field on Kraken Grand Prix.

## What was wrong
- **Motorcycle rivals were capped at about 145 km/h** (a limit left over from the old bike), on a bike that does
  337 km/h. They also only cornered at about 80% of what the bike can do and held back steering.
- Car rivals were close to the car's limits but held a little back everywhere (about 2-4% under top speed, 1-3%
  softer in corners), drove a narrower racing line, and the player always started on pole.

## What changed
- **Rivals run flat out** on Normal and Hard in every vehicle: the car or bike's own top speed is the limit.
  Easy rivals still hold speed back.
- **They corner harder**: Normal rivals now corner and brake a little harder than the AI hot lap (the flat-out
  AI driver used in the handling tests), Hard rivals about 10% harder. The field is closer together, so they race
  as a pack instead of strung out.
- **More aggressive racecraft**: they follow closer before passing (about 4-7 m instead of 5-11 m), go for a pass
  with less of a speed advantage and also into corners, commit to a pass for longer, react faster, hold a tighter
  racing line, and the Yield type only gives way to a much faster car.
- **Catch-up**: a rival that is more than about 25 m behind you takes a little more risk in the corners (up to 6%
  on Normal, 7% on Hard, 2% on Easy), so a lead is harder to hold. Rivals ahead of you never slow down for you.
- **You start at the back of the grid** in Quick Race and season races, and have to work through the field.
- Motorcycle rivals use most of the road's racing line and nearly full lean (they were limited to 74% of the
  stick and 40% of the road).

## Measured (AI race test, 2 laps of Kraken GP, 3 laps of Ringward Dome, 1 of Dunehammer)
A pace setter stands in for the player: it starts last and drives the flat-out AI line, passing cleanly.
Negative is rivals ahead of it.

| Race | Winning rival vs pace setter, before | After |
| --- | --- | --- |
| V-280R, Kraken GP, Normal | 38.2 s behind (+31%), it won | 3.8 s ahead (-3.0%), it finished 3rd |
| V-280R, Kraken GP, Hard | 32.6 s behind (+26.5%) | 4.0 s ahead (-3.1%), last of 4 |
| V-280R, Ringward Dome, Normal | 49.3 s behind (+54%) | 2.3 s ahead (-2.6%) |
| V-720R, Kraken GP, Normal | 5.5 s ahead (-3.7%) | 5.0 s ahead (-3.5%), whole field within 0.7 s of it |
| V-720R, Kraken GP, Hard | 9.0 s ahead (-6.3%) | 10.4 s ahead (-7.3%), last of 4 |
| V-720R, Ringward Dome, Normal | 1.6 s behind, it won | 3.7 s ahead (-3.7%) |
| V-990X, Kraken GP, Normal | 0.6 s ahead | 4.5 s ahead (-3.4%), last of 4 |
| V-740R, Kraken GP, Normal | 1.5 s behind, it won | 13.4 s ahead (-8.5%) |
| V-740R, Dunehammer, Normal | 0.2 s behind, it won (at Earth gravity) | 2.1 s ahead (-2.4%, at the current 7 m/s^2 offroad gravity) |
| V-720R, Kraken GP, Easy | 15.6 s behind | 8.1 s behind (it still wins) |

The pace setter is a clean, steady AI driver. A quick human should now have a real fight on Normal and need near
perfect laps to win on Hard.

## Things to check
1. **V-280R on Kraken Grand Prix, Quick Race, Normal, 3 laps.** You start at the back. The bikes should pull away
   at the start, pass each other, and you should have to work to get by. Lapping the field should be impossible.
2. **Same on Hard.** Winning should take very clean laps.
3. **V-720R and V-990X on Ringward Dome and Kraken GP**: watch for rivals diving down the inside, staying in your
   mirrors after you pass, and racing side by side.
4. **V-740R on Dunehammer**: rivals should keep close; tell me if they crash or roll too often on the rough parts.
   They push about 4% less there and get no catch-up, because loose ground and the jumps punish mistakes.
5. **Easy**: still beatable without a perfect lap.
6. Tell me if contact feels too rough now that they follow closer, or if the catch-up feels unfair.

Automated check: `-rival-pace-smoke` (10 races: every vehicle on Kraken GP, plus Ringward Dome and Dunehammer,
across Easy, Normal and Hard). `-rival-pace-only bike` (or sports, racing, offroad) runs a subset.
