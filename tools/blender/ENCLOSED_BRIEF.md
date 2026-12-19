# Brief: enclosed-venue kit (roofed halls and tunnels)

Write `tools/blender/rr_enclosed_kit.py` and `tools/blender/ENCLOSED.md`. Touch no other file.

The script must follow `tools/blender/rr_trackside_kit.py` exactly in structure, command line (`--out`, `--render`,
`--engine`, `--fbx-dir`, `--only`, `--fbx`), units (1 BU = 1 m), axes (Blender +Z up, +Y along the run, export with the
same 180 degree root rotation and settings), materials (only the shared palette in `rr_trackside_common.py`: Ivory,
Barrier Ivory, Charcoal, Orange, Rubber, Mesh, Glass, Emissive Amber, Emissive Cyan, Display Blank), `COL_` collision
proxies, `Socket_` empties, hero PNG + orthographic sheet per asset, contact sheet, and the `done.txt` / `error.txt`
markers. Import helpers from `rr_trackside_common.py`; do not edit it. Asset prefix `RR_ENC_`. You cannot run Blender in
your sandbox; I will run it and send you the errors and renders. Keep the code tight and readable.

Style: the same clean near-future motorsport language as the trackside kit (ivory panels, charcoal structure, orange
accent bands, cyan/amber light lenses, chamfered edges, bolted flanges). Game assets: keep each under the triangle
budget given, bevel only visible edges, no hidden interior geometry.

The game builds the large surfaces (tunnel lining, roof sheet, hall walls) procedurally; these assets are the repeated
structure and fixtures placed along and over them.

| Asset after `RR_ENC_` | What it is | Origin / dimensions (m) | Sockets / named parts | Tris |
| --- | --- | --- | --- | --- |
| TunnelRib | Structural ring frame of a road tunnel, placed every 12 m. Two wall legs and a segmental arch, I-section with flanges, foot plates, an orange band at 2.5 m, a cable tray on one leg. | Origin at road-level centre. Inner clear half-width 15.0 (legs inner face at X=+-15), legs vertical to Z=6.5, arch to crown Z=10.0. Section 0.9 deep along Y, 0.7 thick. | Socket_Crown at the crown underside. COL_Leg_L, COL_Leg_R | 3000 |
| TunnelLight | Ceiling light fixture: a 6 m linear housing with a cyan emissive lens strip and two hanger rods. | Origin at the top mounting point, runs along +Y from Y=0 to 6, hangs down 0.8. | Lens part named Lens (Emissive Cyan). | 600 |
| TunnelFan | Pair of jet fans hung from the crown (classic road tunnel detail): two 1.2 m diameter, 4.5 m long cylindrical fans side by side 2.6 m apart, with bell mouths, guard grilles (Mesh), mounting frame. | Origin at the top mounting point, centred, along Y. | — | 3000 |
| TunnelPortal | The face of a tunnel entrance: a massive ivory concrete frame around the bore with charcoal buttresses, an orange lit band, a lane-signal gantry bar with six amber lamps, and a 12 x 3 m display (Sign_Face, UV 0-1, Display Blank) above the opening. | Origin at road-level centre of the opening, facing -Y (traffic enters going +Y). Opening matches TunnelRib's inner profile; frame 40 wide x 18 high x 3 deep. | Sign_Face, COL_Frame_L, COL_Frame_R | 6000 |
| HallColumn | Roof column of a huge indoor racing hall: a tapered charcoal steel box column on an ivory concrete plinth with an orange impact band and a small amber beacon, a cruciform head with gussets. | Origin at base centre. Plinth 2.4 x 2.4 x 1.2 high, column to Z=24, head top at Z=25. | Socket_Top at Z=25. COL_Plinth, COL_Column | 1500 |
| HallTruss | Long-span roof truss module (Warren lattice girder): top and bottom chords, diagonal web, gusset plates, a walkway grille on the bottom chord, cable trays. | Origin at the centre of the top chord's start end; runs along +Y from 0 to 24; depth 3.2 (bottom chord at Z=-3.2), 1.2 wide. Ends mate cleanly when placed end to end. | Socket_Start, Socket_End | 2500 |
| HallLight | Hanging high-bay light rig for the hall: a 12 m linear frame with four large cyan lens panels facing down and amber marker lights at each end. | Origin at the top mounting point (hangs from a truss bottom chord), runs along +Y 0 to 12, hangs 1.5. | Lens parts named Lens_0-3 | 1200 |
| HallBillboard | Large overhead screen hung from the roof over the track: 16 x 6 m display, charcoal frame, orange edge band, rear service grille, four hanger cables up 4 m. | Origin at the top of the cables, display faces -Y, centred in X. | Sign_Face (UV 0-1) | 1500 |

Add a true-scale lineup render with a car-size reference box (4.3 x 1.9 x 1.2), and a QA render of three TunnelRib placed
12 m apart with a TunnelLight under each crown and a 16 m road strip, so the envelope can be checked: the 16 m road plus
a 5 m shoulder each side must clear the legs, and at least 9 m of headroom must remain under the hanging lights.

`ENCLOSED.md` documents the build command and the table above as built (same format as TRACKSIDE.md).
