# First Offroad Course: Dunehammer (Shangri-La)

Version 1.1 | 2026-12-18 | Planning only, no game code changed

_v1.1: the course now targets the **Vanden V-740R**, Mack's dedicated offroad car (terrain racing prototype, built in its own thread), instead of a V-720R rally setup._

Mack's ask (2026-12-18): plan the first Ground offroad course, built the **hybrid** way, with a list of the assets to model in Blender.

**Hybrid means:**
- **Unity Terrain** carries the ground you drive on: a heightmap for the shape and paint layers (dirt, gravel, ice) that double as a **per-wheel surface map**, each layer with its own grip and slide feel.
- **Blender hero shapes** (rocks, cliffs, jumps, berm faces, the methane crossing, course furniture) are modeled by Codex from Mack's turnarounds and placed on the terrain.
- **Tyres leave tracks**, and the ground looks and drives organic, never like flat planes.

This sits under stage G3 (track catalog) in [ground-roadmap.md](ground-roadmap.md). Dunehammer is the offroad track already named there.

---

## 1. What exists today (read from `main`)

| Area | Today | What offroad needs |
|---|---|---|
| Surfaces | `IGroundSurface.Grip(collider)`: one grip number per collider. Proving ground has GRAVEL .75 and DIRT .85 boxes | Grip and slide feel per **point** on a terrain, blended from paint layers |
| Arcade handling (PR 27 baseline) | The arcade steering/yaw path does **not** read surface grip; only the sim tire path does (`GroundDriving.cs`, `wheel.Surface`) | Arcade lateral grip, yaw response and traction scaled by the surface under each wheel |
| Gravity | `GroundSession` already has an **Offroad balance** gravity of 7 m/s², and `ApplyContactWeight` tops grounded wheels back up to Earth grip load | The course sets this itself: floatier air, normal grip on the ground |
| Suspension | 0.38 m travel, tuned for tarmac | The V-740R's own long-travel handling profile (see 4.4) |
| Terrain | Titan routes use generated meshes (`TitanTerrain`, `TitanTerrainMesh`); no Unity Terrain yet. Render pipeline is built-in | Unity Terrain + a custom terrain shader (the project already writes its own shaders) |
| Feedback | Speed FX and haptics; no skid marks or dust yet | Tyre tracks, dust/spray/splash per surface |
| Blender | `tools/blender/rr_trackside_kit.py` builds the 10 circuit pieces with sockets, `COL_` proxies and shared materials | A second kit script in the same style, `rr_offroad_kit.py` |

---

## 2. Course concept

**Dunehammer** is a rally-cross loop on the edge of the Shangri-La dune sea, run by an outpost crew who mark it with posts and tape between ice-rock outcrops. Amber haze, dim daylight, Saturn low in the sky. The track crosses every surface we want to teach: packed tholin dirt on the dunes, rounded ice-pebble gravel in the basin (the pebbles Huygens actually photographed), a frozen ice pan, and a shallow methane ford.

| Item | Target |
|---|---|
| Format | Closed loop, 3 laps per race, time trial + ghost, Arcade vs rivals |
| Lap length | About 3.2 km, about 2:00 a lap |
| Width | 10-14 m, wider at braking zones and jump landings |
| Terrain | One 1024 x 1024 m tile, 2049 heightmap (0.5 m per sample), surrounded by a low-detail backdrop (the existing Titan terrain generator) |
| Gravity | Offroad balance 7 m/s² with the grounded grip top-up |
| Car | **Vanden V-740R** terrain racing prototype: oversized tyres, wide track, long wheelbase, long-travel suspension |
| Alternate route | One: a high gap-jump line vs a longer, safer low line (sector 7) |

### Layout (one lap)

```
            [5 Canyon chicane]---[6 Hairpin berm climb]
           /                                         \
 [4 Ice pan sweeper]                          [7 Gully: jump high / ford low]
          \                                          |
 [3 Methane ford]                             [8 Dune whoops]
           \                                         |
 [2 Gravel switchbacks]                       [9 Final berm]
             \                                      /
   [1 Hammer crest jump] <-- T1 berm <-- START / OUTPOST
```

| # | Sector | Surface | What it tests | Hero assets |
|---|---|---|---|---|
| S | Start/finish at the outpost | Packed dirt | Launch on loose ground | Outpost module, gate arch, spectator platforms, beacon mast |
| 1 | T1 wide left berm, then **Hammer crest** jump | Dirt | Lean on a berm; first air | Berm edge set, jump ramp (L), marker posts |
| 2 | Gravel switchbacks down into the basin | Gravel | Throttle control, slides, braking on loose stone | Rock outcrops, bale barriers, tape fencing |
| 3 | **Methane ford** | Slush (crossing) | Drag, splash, lost grip, a line choice across | Methane crossing kit |
| 4 | Ice pan sweeper | Ice | Long smooth drifts, gentle inputs | Ice slab edges, marker posts |
| 5 | Canyon chicane | Dirt, rock walls | Precision between hard edges | Cliff set, rock outcrops |
| 6 | Hairpin berm climb | Dirt to gravel | Drift on demand, uphill traction | Berm edge set, spectator platform |
| 7 | Gully split: **gap jump** high line, or a low line through a second ford | Dirt / slush | Risk vs reward | Jump ramp (L), crossing kit, beacon mast as a visual target |
| 8 | Dune whoops | Dirt | Rhythm, suspension, bike-style rollers | Marker posts |
| 9 | Final berm and kicker into the straight | Dirt | Exit speed | Berm edge set, jump ramp (S), bale barrier |

Checkpoint arches stand at S, 3, 5 and 7 (lap validation and split times). Rivals use both routes in 7 by personality (bold vs careful), which ties into the rival AI already built.

### Jump numbers at 7 m/s²

Air time = 2·v·sin(angle)/g. These size the jump ramps and the landing slopes cut into the terrain:

| Jump | Speed | Lip angle | Air time | Distance (flat) | Peak height | Earth gravity for comparison |
|---|---|---|---|---|---|---|
| Kicker (S) | 72 km/h | 10° | 1.0 s | 20 m | 0.9 m | 0.7 s, 14 m |
| Hammer crest (L) | 90 km/h | 15° | 1.8 s | 45 m | 3.0 m | 1.3 s, 32 m |
| Gully gap (L) | 108 km/h | 12° | 1.8 s | 52 m | 2.8 m | 1.3 s, 37 m |

Landings are downslopes that match the arc, so a clean jump lands smooth and a mistimed one lands hard. The gully gap is a little short at low speed on purpose: you need the run-up.

---

## 3. Terrain: the hybrid build

### 3.1 Course data first
A new `OffroadCourse` data file holds a spline: per node, the position, width, camber/bank, surface, and tags (berm, jump, whoops, ford, checkpoint). This is the "track data files" item from G3, so the same file drives the terrain carve, paint, asset placement, checkpoints and the rivals' racing line.

### 3.2 Making the heightmap organic
Built by an editor tool (`OffroadTerrainBuilder`) that writes a `TerrainData` asset. Unity's own terrain brushes can then touch it up by hand, and the builder keeps hand edits outside the course corridor when it runs again.

1. **Base land:** layered noise with domain warp, shaped as Shangri-La's long east-west dunes (ridged noise along one axis), plus a basin and a gully.
2. **Erosion:** a short thermal-erosion pass so slopes settle and ridges soften; no knife-edge procedural look.
3. **Course carve:** the road bed follows the spline with a smooth falloff to the land. It keeps **30-50% of the underlying roll**, so the course rises and falls with the dunes rather than lying on a flat shelf.
4. **Authored shapes from the spline tags:** banked berms (bank angle per node), crests and landing slopes, whoops (0.3-0.5 m rollers about 8 m apart), off-camber bits, the ford channel.
5. **Micro-relief:** 0.05-0.15 m bumps at 2-6 m wavelength inside the corridor. The wheels feel it through the suspension and haptics; it is what stops the ground feeling like a plane.
6. **Stamps under hero meshes:** each Blender piece has a footprint that sinks and blends the terrain under it, so rocks and ramps sit **in** the ground, not on it.

### 3.3 Paint layers (look + surface map)
Four layers, each a Terrain Layer with CC0 textures gathered for Mack's review first (ambientCG / Poly Haven), recoloured to Titan:

| Layer | Look | Where it is painted |
|---|---|---|
| **Dirt** | Packed orange-brown tholin dust | Default course surface, dunes, berms |
| **Gravel** | Rounded pale ice pebbles in dark matrix | Basin, switchbacks, run-off |
| **Ice** | Smooth grey-blue water-ice pan, thin frost | Ice pan, exposed bedrock patches |
| **Slush** | Dark wet methane-soaked ground | Ford banks and beds |

Auto-paint by slope, height and spline tag, then a hand-paint pass in the editor. Paint edges are blended and noisy, so grip changes over a metre or two (a feel you can read), not on a hard line.

Small ice pebbles and rubble are added as **terrain detail meshes** (no collision) for close-up texture.

---

## 4. Surface physics

### 4.1 One surface table
A shared `GroundSurface` table (this is G1 item 6, grown). Each surface has:

| Field | Meaning |
|---|---|
| Grip | Peak grip, relative to asphalt 1.37 |
| Slide feel | How gently grip falls away past the peak (wider = longer, more controllable slides) |
| Peak slip | Slip angle where grip peaks (loose surfaces peak later) |
| Rolling drag | Extra drag on throttle-off and in the ford |
| Roughness | Feeds suspension micro-bumps, haptics and camera shake |
| Track | Which tyre-track look, how dark, how long it lasts |
| FX | Dust, stone spray, frost spray or splash |

Starting values (tuned on the proving ground, then in PT-O1):

| Surface | Grip | Slide feel | Rolling drag | Roughness | Feel in one line |
|---|---|---|---|---|---|
| Asphalt (ref) | 1.37 | Tarmac | Low | Low | Today's baseline |
| Dirt | 1.05 | Wide | Medium | Medium | Planted but slides on demand |
| Gravel | 0.90 | Wide, floaty | High | High | Drifty, rattly, scrubs speed |
| Ice | 0.55 | Very wide, very gentle | Very low | Low | Long smooth slides, no sudden snap |
| Slush (ford) | 0.70 | Wide | Very high, by depth | Medium | Drags you down, splashes |
| Rock (hero meshes) | 1.20 | Tarmac-like | Low | High | Hard and grippy |

### 4.2 How a wheel reads the surface
- `IGroundSurface` gains a point lookup: `Sample(collider, point)` returns a surface blend instead of one number. Today's courses keep working: a plain collider just returns its single surface.
- On the **terrain collider**, the point is turned into a splat-map texel and the four layer weights blend the table values. The splat map is copied into an array once at load, so a lookup is a few array reads (12 rays a car, cheap).
- On **Blender meshes** you can drive on (jump ramps, ford bed, berm lips), the surface comes from the collider's tag, set from the asset's material name (for example `MAT_RR_OFR_Dirt` maps to Dirt).
- Each wheel keeps its own surface, so two wheels on ice and two on dirt behave that way: the car rotates toward the ice side.

### 4.3 Arcade handling must use it
The PR 27 arcade path currently ignores surface. For offroad it scales, per axle, from the wheels' surfaces: lateral grip (`ArcadeLateralAcceleration`), yaw response (lower on loose ground, so the drift holds), traction (`ArcadeThrust`) and brake bite. Tarmac courses are unaffected because asphalt is 1.0 on that scale. The handling metrics test gets dirt and ice skidpad runs on the proving ground so this stays guarded.

### 4.4 V-740R handling profile and gravity
- **V-740R profile** on the existing per-vehicle profile system, made to match its model: wide track and long wheelbase (stable at speed, hard to roll), big tyre radius, long travel (about 0.6-0.7 m, final value read from the model's suspension clearance), soft springs, strong rebound damping, a firm bump stop so big landings do not bottom out hard, high ride height, all-wheel drive feel in the arcade path. Wheel mount points and radius come from the model, like the V-720R.
- **Before the model lands:** a grey-box V-740R (same physics body and wheel positions as the agreed dimension table) so PT-O1 can run while the art thread finishes. When the real model arrives, it swaps in with no handling change (the V-720R pattern).
- The two rear **spare tyres** are visual only.
- **Air control:** a small pitch/roll assist in the air (arcade, like the cars are from 2222) so jumps can be levelled; off for anyone who wants it raw later. The V-740R's long travel means it lands bigger jumps cleanly; the jump table in section 2 is sized for it.
- **Gravity:** the course loads Offroad balance (7 m/s²) automatically, with the existing grounded grip top-up, as Mack set it (between Earth and Titan-tuned). The dev-panel gravity switch still works for testing.

---

## 5. Tyre tracks

Two layers, both cheap enough for a full field of rivals.

1. **Fresh tracks (mesh strips).** Each wheel lays a strip mesh (as wide as the V-740R's big tyres, with a tread-block pattern) on the ground at its contact point while it is loaded, wider and darker when sliding. Texture per surface: dirt ruts, scattered gravel lines, white scratches on ice, dark wet trails out of the ford (they fade after a few metres as the tyre dries). Ring buffer per car (about 1,500 segments; rivals use fewer), fading out over about a minute. Built-in render pipeline has no decal projector, so strips are the right tool.
2. **Worn racing line (wear map).** A 2048 x 2048 render texture over the 1 km tile. Every wheel paints a soft dab into it; the terrain shader reads it to darken and smooth the ground along the line. Over a race the line visibly beds in, lap after lap, like a real rally-cross track. Reset at race start.

Ruts are visual in v1. Changing the terrain height at runtime rebuilds its collider and is too slow; the "physical" rut feel comes from baked ruts along the racing line in the heightmap (step 3.2.5), which is where a real track has them anyway.

Dust, gravel spray, frost spray and splash come from the same surface table, plus the surface sound (placeholder) and haptics already in `GroundHaptics`.

---

## 6. Blender asset list

Same workflow as the trackside kit: Mack makes a turnaround and a short description per asset, Codex models it in a script (`tools/blender/rr_offroad_kit.py`, prefix `RR_OFR_`), with sockets, `COL_` collision proxies, shared materials, true-scale previews, FBX into `Assets/BurnWindow/Resources/Ground/Offroad/`. Drivable faces use a surface material (`MAT_RR_OFR_Dirt`, `_Gravel`, `_Ice`, `_Slush`, `_Rock`) so the surface map knows what they are. Each asset also ships a **terrain footprint** (a flat grey-scale mask) for the terrain stamp in 3.2.6.

Priority **A** = needed for the first racing build. **B** = needed before Mack signs the course off. **C** = polish.

### The 10 offroad pieces already proposed

| # | Asset | Variants | Size (approx.) | Collision | Pri | Where on Dunehammer |
|---|---|---|---|---|---|---|
| 1 | **Course marker post** | Left, right, hazard chevron; amber reflector/lamp | 1.6 m tall | Light, knock-over (hinged) | A | Every corner edge, ice pan, whoops |
| 2 | **Rock outcrop set** | 3 boulders (1, 2.5, 5 m), 2 outcrops (8, 15 m), rubble scatter | Up to 15 m | Simple convex proxies | A | Switchbacks, canyon, backdrop |
| 3 | **Jump ramp** | S kicker (10°, 6 m long) and L ramp (15°, 10 m long), reinforced composite/ice-block face, dirt top | 4-12 m wide | Drivable, tagged Dirt | A | Sectors 1, 7, 9 |
| 4 | **Bale barrier** | Straight, curve, 2-high stack; compressed fibre bales with straps | 1.2 m bale | Solid | A | Outside of fast corners, ford exit |
| 5 | **Gate checkpoint arch** | Lightweight offroad arch; start/finish version with display face like `Gate_Standard` | 16-18 m span | Legs only | A | S, 3, 5, 7 |
| 6 | **Methane crossing** | Ford kit: bank edge pieces, ice-slab bed plates, depth posts, liquid surface plane with flow UVs, small footbridge | Ford 14-18 m wide | Bed drivable (Slush), banks solid | A | Sectors 3 and 7 low line |
| 7 | **Tape fencing** | Stake + tape span (socketed like `CatchFence`), sagging and fluttering variants | 3 m pitch, 1 m tall | None (visual) or soft | A | Spectator zones, run-off edges |
| 8 | **Spectator platform** | Small (6 m) and large (12 m) scaffold deck, rails, steps | 3-4 m high deck | Solid | B | Start, hairpin, gully |
| 9 | **Outpost module** | Hab module, airlock end, connector, roof clutter; stackable | 8 x 4 x 3.5 m | Solid | B | Start/finish paddock |
| 10 | **Beacon mast** | Lattice mast with rotating amber/cyan beacon, guy wires | 18-25 m | Base only | B | Paddock, gully target, skyline |

### New hero shapes this course needs

| # | Asset | Variants | Size (approx.) | Collision | Pri | Where |
|---|---|---|---|---|---|---|
| 11 | **Cliff / scarp set** | 3 modular faces (6, 12, 20 m high) that tile side by side, plus a top-cap and toe-rubble | 10-30 m wide | Wall proxies | A | Canyon chicane, gully walls, basin rim |
| 12 | **Berm edge set** | Retaining face for the outside lip of terrain berms: straight and 30° curve, stacked ice blocks or composite planks | 3 m pieces, 1-1.5 m tall | Solid | B | T1, hairpin, final berm |
| 13 | **Ice slab set** | Heaved ice plates and frozen pressure ridges for the ice pan edges | 2-8 m | Low convex proxies | B | Ice pan |
| 14 | **Pebble and rubble detail set** | 6-8 tiny ice pebbles and stones for terrain detail scatter | 5-40 cm | None | C | Everywhere, close to the course |
| 15 | **Gully landing deck** *(optional)* | Constructed landing for the gap jump if the terrain landing reads poorly | 12 m wide | Drivable, tagged Dirt | C | Sector 7 |

### Reused as they are from the trackside kit
`Signage` (sponsor boards), `ImpactStack` (tyre walls where a bale looks wrong), `LightTower` (paddock, night variant later). No remodel needed.

### Not Blender
- Terrain textures: CC0 sets gathered for Mack's review, as per the working rules.
- Tyre-track and dust textures: small textures made in-project.
- The V-740R itself: modeled in its own thread from Mack's art handoff, not part of this kit.

**Total to model: 13 required (10 proposed + cliffs, berm edges, ice slabs), 2 optional.** For the first racing build, the A list is 8: marker post, rock set, jump ramp, bale barrier, checkpoint arch, methane crossing, tape fencing, cliff set.

---

## 7. Build order (when Mack says go)

Grey box first, so feel can be judged before art exists.

| Step | What | Codex fit |
|---|---|---|
| O1 | Surface table + point lookup + arcade surface scaling; dirt/ice skidpad runs in the metrics test | Main thread (needs the feel loop) |
| O2 | Course data file, terrain builder (base, erosion, carve, berms, jumps, whoops, micro-relief), auto-paint, grey-box stand-ins for assets | Terrain builder is a good Codex brief |
| O3 | V-740R handling profile (grey-box body until the model lands) + air assist; course loads Offroad balance gravity | Main thread |
| — | **Playtest PT-O1:** Mack drives the grey-box loop: surfaces, jumps, berms, ford | — |
| O4 | Tyre-track strips, wear map, dust/spray/splash, surface sounds and haptics | Good Codex brief |
| O5 | Blender A list swapped in (Mack's turnarounds -> Codex models) | Codex via `/codex:rescue` |
| O6 | Checkpoints, time trial + ghost, rivals in V-740R liveries using both gully routes, smoke test `-dunehammer-smoke` | Main thread |
| — | **Playtest PT-O2:** full race vs rivals | — |
| O7 | Blender B/C list, terrain hand-paint pass, lighting | Codex + Mack |
| — | **Sign-off:** Mack approves Dunehammer v1 | — |

---

## 8. Defaults chosen (change any)

1. **Name and venue:** Dunehammer, Shangri-La, as already listed in the ground roadmap.
2. **Loop, not point-to-point,** so it works for Arcade, seasons and ghosts. A point-to-point rally stage can reuse the same terrain later.
3. **V-740R** is the course's car. Other Ground cars can enter for fun, but the course, jumps and rival pace are tuned for it.
4. **One alternate route** (the gully). More can come once rivals handle it well.
5. **Ruts are visual,** with baked ruts for feel; no live terrain deformation.

## 9. Risks
- **Seams between terrain and meshes** can kick a raycast wheel. Drivable meshes sit slightly into the terrain at their entry edge, the terrain stamp blends under them, and the smoke test drives every drivable piece.
- **Arcade handling on loose ground** is new; PT-O1 is there to catch it early, and tarmac numbers are guarded by the metrics test.
- **Terrain cost:** a 2049 heightmap and four layers are well inside Unity's comfort zone; the tracks budget is capped per car.
- **Rivals on loose ground** need the racing line from the course data and the surface table to brake earlier; part of O6.
