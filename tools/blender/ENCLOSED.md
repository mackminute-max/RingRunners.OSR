# RingRunners Ground enclosed venue kit

Build from the workspace root in Git Bash with Blender 5.3.1.

```sh
bash tools/blender/run_blender.sh tools/blender/rr_enclosed_kit.py previews --render --fbx-dir fbx
bash tools/blender/run_blender.sh tools/blender/rr_enclosed_kit.py previews --render --engine workbench --fbx-dir fbx
bash tools/blender/run_blender.sh tools/blender/rr_enclosed_kit.py single --only TunnelRib --fbx fbx/RR_ENC_TunnelRib.fbx
```

The wrapper passes the second path as `--out`. Set `V720R_BLENDER` to a portable executable if the Store launcher is unavailable. Eevee previews retry with Workbench on a render error. The second command selects Workbench directly. Check the output directory for `done.txt` or a traceback in `error.txt`.

Use `--only` with comma-separated names, optionally prefixed with `RR_ENC_`. Use a separate preview directory for subsets to preserve the full sheets. Single-file `--fbx` requires one selected asset.

One Blender unit is 1 m. Blender uses +Z up and +Y along the run. The shared V-720R exporter rotates the root 180 degrees for Unity +Y up and +Z forward at root scale 1. Left is -X looking along +Y. The game supplies the lining, roof sheets and hall walls.

| Asset after `RR_ENC_` | Origin, dimensions in meters, and functional objects | Sockets | Collision proxies | Materials | Visual tris (expected / limit) |
| --- | --- | --- | --- | --- | --- |
| TunnelRib | Road center at grade. Repeat every 12. I-section 0.9 along Y and 0.7 thick. Inner faces at X = +/-15 up to Z = 6.5, crown underside at 10. Bolted feet, bands at 2.5 and right cable tray. | Socket_Crown (0, 0, 10) | COL_Leg_L, COL_Leg_R | Charcoal, Ivory, Orange, Mesh | 1468 / 3000 |
| TunnelLight | Top mount at start. Two rods, housing along Y from 0 to 6, cyan Lens underside at Z = -0.8. | None | None | Charcoal, Ivory, Orange, Cyan | 192 / 600 |
| TunnelFan | Top center of crossrail. Twin Y-axis ducts at X = +/-1.3, Z = -1.1. Each body is 1.2 diameter and 4.5 long including flared mouths with guard grilles. | None | None | Charcoal, Ivory, Orange, Rubber, Mesh | 1900 / 3000 |
| TunnelPortal | Road center at grade, facing -Y. Concrete frame 40 wide, 18 high, 3 deep with the rib opening. Buttresses and lit trim project forward. Lamp_0 through Lamp_5 on gantry. Sign_Face 12 x 3 centered at Z = 14.6. | None | COL_Frame_L, COL_Frame_R | Ivory, Charcoal, Orange, Amber, Rubber, Display Blank | 910 / 6000 |
| HallColumn | Base center. Banded 2.4 x 2.4 x 1.2 plinth, amber beacon, tapered steel shaft to 24 and gusseted cross head to 25. | Socket_Top (0, 0, 25) | COL_Plinth, COL_Column | Ivory, Orange, Charcoal, Mesh, Amber | 492 / 1500 |
| HallTruss | Top chord center at start. Warren girder along Y from 0 to 24, width 1.2. Bottom chord center at Z = -3.2 with grille above and cable trays below. | Socket_Start (0, 0, 0), Socket_End (0, 24, 0) | None | Charcoal, Ivory, Mesh, Orange | 1776 / 2500 |
| HallLight | Top mount at start. Frame along Y from 0 to 12. Downward cyan Lens_0 through Lens_3 at Z = -1.5 with amber end markers. | None | None | Charcoal, Ivory, Orange, Cyan, Amber | 300 / 1200 |
| HallBillboard | Top center of four 4 m cables. Sign_Face 16 x 6 centered at Z = -7.3 facing -Y. Orange lower edge and rear service grille. | None | None | Charcoal, Orange, Mesh, Display Blank | 494 / 1500 |

Both Sign_Face planes use UV 0-1 with the lower left at (0, 0) viewed from -Y. Align consecutive truss end and start sockets with matching tangents. Mount hall lights on the underside of the bottom chord between the trays. The build prints visual triangle counts excluding collision proxies and checks each against its limit.

## Preview checks

Each asset gets a perspective `_hero.png` and a front, side and top `_orthos.png`. The hero views form `contact_sheet.png`. The orthographic `kit_lineup.png` keeps a common scale with an orange 4.3 x 1.9 x 1.2 car reference box.

Include both TunnelRib and TunnelLight to render `tunnel_qa.png`. Ribs stand at Y = 0, 12 and 24 with a light at each crown. The 16 m road and two 5 m shoulders reach X = +/-13, leaving 2 m to each leg. The lowest lens surface is 9.2 m above grade, 0.2 m above the required clearance.
