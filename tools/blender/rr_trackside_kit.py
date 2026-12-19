"""Build the RingRunners Ground trackside kit. Run in Blender after --."""

import argparse
from math import cos, pi, sin
from pathlib import Path
import sys
import traceback

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from rr_trackside_common import (
    LENGTH, RADIUS, beam, bounds, box, collision, contact_sheet, cylinder,
    empty, export_fbx, join, loft, material, mesh, palette, path_point, path_sockets,
    plate, render, render_meshes, socket, studio, sweep, taper,
)

PREFIX = "RR_TRK_"
BARRIER = (
    (-.205, 0), (.205, 0), (.225, .026), (.225, .170), (.213, .196),
    (.098, .475), (.098, .744), (.098, .774), (.098, 1.065), (.076, 1.1),
    (-.076, 1.1), (-.098, 1.065), (-.098, .405), (-.216, .196),
    (-.225, .170), (-.225, .026),
)
KERB = ((-.325, 0), (.325, 0), (.325, .008), (.273, .018),
        (-.176, .080), (-.298, .080), (-.325, .054))


class Asset:
    def __init__(self, name, materials):
        self.root = empty(PREFIX + name)
        self.materials = materials

    def box(self, name, center, size, key="charcoal", cut=0):
        return box(name, center, size, self.materials[key], self.root, cut)

    def beam(self, name, a, b, size, key="charcoal"):
        return beam(name, a, b, size, self.materials[key], self.root)

    def cylinder(self, name, center, radius, depth, key="charcoal", axis=(0,0,1), sides=12):
        return cylinder(name, center, radius, depth, self.materials[key], self.root, axis, sides)

    def taper(self, name, levels, key="charcoal", cut=0):
        return taper(name, levels, self.materials[key], self.root, cut)

    def col_box(self, part, center, size):
        return collision(box(part, center, size, parent=self.root), part)

    def bolt_pattern(self, center, offsets, radius=.034, depth=.035, axis=(0,0,1)):
        return [self.cylinder("Bolt", Vector(center)+Vector(offset), radius, depth, "mesh", axis, 6)
                for offset in offsets]


def barrier(asset, curved):
    m, root = asset.materials, asset.root
    intervals = ((.59, .91), (2.09, 2.41))
    marks = ((0., .44), (LENGTH - .44, LENGTH))
    stations = {s for interval in (*intervals, *marks) for s in interval}
    if curved:
        stations.update(i / 4 for i in range(1, 12)
                        if all(not lo <= i/4 <= hi for lo,hi in (*intervals, *marks)))
    stations = sorted(stations)
    pockets = {}
    for lo, _ in intervals:
        span = stations.index(lo)
        pockets[span, 2] = -1
        pockets[span, 14] = 1

    def paint(_s, edge):
        if edge in (0, 1, 2, 3, 13, 14, 15):
            return 1
        return 0 if edge in (8, 9, 10) else 4

    # Two diagonal stripes at each end on the +X vertical face.
    bands = ({stations.index(lo) for lo, _ in marks}, 5, 8,
             (.09, .25, .39, .55), (.37, .53, .67, .83), 2)
    sweep("Barrier_LOD0", root, BARRIER, stations, curved,
          (m["ivory"], m["charcoal"], m["orange"], m["blank"], m["barrier_ivory"]),
          paint, pockets, bands)
    simple = ((-.225,0),(.225,0),(.225,.18),(.098,.475),(.098,1.1),(-.098,1.1),(-.098,.405),(-.225,.18))
    collision_stations = [i*LENGTH/12 for i in range(13)] if curved else [0,LENGTH]
    collision(sweep("Barrier", root, simple, collision_stations, curved), "Barrier")
    path_sockets(root, curved)
    for name, s in (("L", .085), ("R", LENGTH-.085)):
        angle = s/RADIUS if curved else 0
        socket(root, "Mount_"+name, path_point(s, 0, 1.1, curved), (sin(angle), cos(angle), 0))


def kerb(asset, curved):
    m, root = asset.materials, asset.root
    divisions = 18 if curved else 6
    stations = [i*LENGTH/divisions for i in range(divisions+1)]
    sweep("Kerb_LOD0", root, KERB, stations, curved, (m["burgundy"],m["ivory"]),
          lambda s, _edge: int(s / .5) % 2)
    simple = ((-.325,0),(.325,0),(.325,.008),(-.176,.080),(-.325,.080))
    collision(sweep("Kerb", root, simple, stations if curved else [0,LENGTH], curved), "Kerb")
    path_sockets(root, curved)


def fence_mesh(asset):
    # Diagonal strips clipped in the unbent panel plane, then split at the top fold.
    ymin, ymax, zmin, zmax, fold = .085, 2.915, .15, 2.46, 1.96
    pitch, half_width = .146, .0035
    vertices, faces = [], []
    for sign in (-1, 1):
        for i in range(-19, 38):
            intercept = i * pitch
            a, b = sorted(((zmin-intercept)/sign, (zmax-intercept)/sign))
            start, stop = max(ymin,a), min(ymax,b)
            if stop-start < .009:
                continue
            corner = (fold-intercept)/sign
            stations = [start, corner, stop] if start < corner < stop else [start, stop]
            for y0,y1 in zip(stations, stations[1:]):
                base = len(vertices)
                for y, dz in ((y0,-half_width), (y1,-half_width), (y1,half_width), (y0,half_width)):
                    z = min(zmax,max(zmin,sign*y+intercept+dz))
                    vertices.append((max(0,z-fold)*.65+sign*.006, y, z))
                faces.append(tuple(range(base,base+4)))
                faces.append(tuple(range(base+7,base+3,-1)))
                vertices.extend([(x-sign*.0015,y,z) for x,y,z in vertices[base:base+4]])
    mesh("Diamond_Mesh_LOD0", vertices, faces, (asset.materials["mesh"],),
         parent=asset.root, closed=False)


def catch_fence(asset):
    root = asset.root
    parts = []
    for name, y in (("L", .085), ("R", 2.915)):
        parts.extend((
            asset.box("Mount_Shoe", (0,y,.039), (.146,.16,.078), "ivory", .018),
            asset.box("Post", (0,y,1.02), (.09,.085,1.91), "charcoal"),
            asset.beam("Leaning_Post", (0,y,1.96), (.325,y,2.46), (.085,.085), "charcoal"),
            asset.box("Post_Collar", (0,y,.24), (.095,.09,.055), "orange"),
        ))
        parts.extend(asset.bolt_pattern((0,y,.084), ((-.048,0,0),(.048,0,0)), .013, .013))
        socket(root, "Mount_"+name, (0,y,0))
    for x,z in ((0,.15),(0,1.96),(.325,2.46)):
        parts.append(asset.box("Rail", (x,1.5,z), (.05,2.83,.047)))
    join("Fence_Frame_LOD0", parts)
    fence_mesh(asset)
    path_sockets(root, False)


def diagonal_mark(asset, name, x, y, z, width, height, lean, front=1):
    return mesh(name, [(x-width/2,y,z-height/2), (x+width/2,y,z-height/2),
                       (x+width/2+lean,y,z+height/2), (x-width/2+lean,y,z+height/2)],
                [(3,2,1,0) if front > 0 else (0,1,2,3)],
                (asset.materials["orange"],), parent=asset.root, closed=False)


def gate(asset):
    m, root = asset.materials, asset.root
    parts = []
    for side, x in (("L", -11.35), ("R", 11.35)):
        s = 1 if x > 0 else -1
        parts.append(asset.box("Foot", (x,0,.125), (1.70,2.40,.25), cut=.13))
        parts.append(asset.taper("Foot_Shroud", [(x,0,.24,1.63,2.19),
                                                (x,0,.72,1.51,1.95)], cut=.12))

        def leg_level(face, z):
            t = (z - .58) / (6.43 - .58)
            return (x + s*(.47 - .43*t), face*(.80 - .20*t), z,
                    .71 - .18*t, .50 - .12*t)

        for face in (-1, 1):
            for z0, z1, key in ((.58,1.62,"ivory"), (1.62,2.18,"orange"),
                                (2.18,6.43,"ivory")):
                parts.append(asset.taper("Orange_Guard" if key == "orange" else "Side_Leg",
                                         [leg_level(face, z) for z in (z0,z1)], key, .073))
            parts.append(asset.beam("Inner_Upright", (x-s*.56,face*.80,.59),
                                    (x-s*.48,face*.60,6.46), (.34,.36)))
            for z0, z1 in ((.69,2.47), (2.47,4.26), (4.26,6.36)):
                for a, b in ((z0,z1),(z1,z0)):
                    outer = leg_level(face, a)
                    inner_y = leg_level(face, b)[1]
                    parts.append(asset.beam("Side_Brace", (outer[0],outer[1],a),
                                            (x-s*.54,inner_y,b), (.21,.23)))
        # The deep side lattice remains visible from the approach at an angle.
        for z0, z1 in ((.69,2.47), (2.47,4.26), (4.26,6.36)):
            for face in (-1, 1):
                a, b = leg_level(face,z0), leg_level(-face,z1)
                parts.append(asset.beam("Side_Brace", (a[0],a[1],z0), (b[0],b[1],z1),
                                        (.32,.21)))
            x0, y0, *_ = leg_level(1,z1)
            parts.append(asset.box("Leg_Tie", (x0,0,z1), (.35,2*y0,.21)))
        parts.append(asset.box("Support_Marker_Housing", (x-s*.48,.825,4.05), (.29,.32,2.30), cut=.035))
        for z,key in ((3.63,"cyan"),(4.58,"amber")):
            parts.append(asset.box("Support_Marker", (x-s*.48,.993,z), (.13,.04,.63), key, .025))
        parts.extend(asset.bolt_pattern((x,0,.268),
                     [(dx,dy,0) for dx in (-.65,.65) for dy in (-1.07,1.07)], .060))
        asset.col_box("Support_"+side, (x,0,3.08), (1.70,2.40,6.16))
    for y in (-.70,.70):
        for z in (6.36,7.87):
            parts.append(asset.box("Truss_Chord", (0,y,z), (23.05,.40,.36), "ivory", .035))
        for i in range(10):
            x = -11.25 + i*2.25
            for lo, hi, dy in ((6.45,7.78,-.035),(7.78,6.45,.035)):
                parts.append(asset.beam("Truss_Web", (x,y+dy,lo), (x+2.25,y+dy,hi), (.28,.24),
                                        "orange" if y > 0 else "charcoal"))
            parts.append(asset.box("Truss_Stile", (x,y,7.11), (.21,.27,1.50)))
    for i in range(11):
        x = -11.25 + i*2.25
        for z in (6.36,7.87):
            parts.append(asset.box("Truss_Tie", (x,0,z), (.28,1.40,.25)))
    for x in (-11.3,11.3):
        parts.append(asset.box("Truss_End_Cap", (x,0,7.10), (1.49,1.95,1.89), "ivory", .09))
        for y in (-.977,.977):
            lean = -.52 if x > 0 else .52
            parts.append(diagonal_mark(asset,"End_Accent",x-lean/2,y,7.10,.28,1.55,lean,y))
    for x in (-4.0,0,4.0):
        parts.append(asset.box("Timing_Mount", (x,0,6.28), (.52,1.43,.19)))
        parts.append(asset.box("Timing_Sensor", (x,0,6.105), (.48,.42,.21), cut=.035))
        parts.append(asset.box("Timing_Window", (x,.217,6.10), (.25,.019,.094), "glass"))
    for x in (-8,8):
        parts.append(asset.box("Locator_Mount", (x,0,6.27), (1.76,1.43,.20)))
        parts.append(asset.box("Underside_Locator", (x,0,6.155), (1.65,.18,.035), "amber"))
    parts.append(asset.box("Overhead_Display_Housing", (0,0,7.11), (7.28,2.03,1.41), cut=.08))
    plate("Display_Face",root,(0,1.017,7.11),(6.91,.84),m["blank"])
    for x in (-4.69,4.69):
        parts.append(asset.box("Signal_Housing", (x,.35,7.11), (1.60,1.33,1.41), cut=.06))
    # Each flank gets three signals. IDs 0–2 stay amber, and 3–5 stay cyan.
    lamp_rows = ((-4.99,-4.39,4.69), (-4.69,4.39,4.99))
    for row, (key, xs) in enumerate(zip(("amber","cyan"),lamp_rows,strict=True)):
        for col, x in enumerate(xs):
            z = 7.40-row*.58
            parts.append(asset.cylinder("Lamp_Bezel", (x,1.044,z), .265,.086, "mesh", (0,1,0)))
            asset.cylinder(f"Lamp_{row*3+col}", (x,1.10,z), .208,.040, key, (0,1,0), 16)
    join("Gantry_Frame_LOD0", parts)


def tire(asset, center):
    profile = ((.186,-.097),(.268,-.107),(.306,-.090),(.32,-.067),
               (.32,.067),(.306,.090),(.268,.107),(.186,.097))
    n = 16
    verts = [(center[0]+r*cos(i*2*pi/n), center[1]+r*sin(i*2*pi/n), center[2]+z)
             for r,z in profile for i in range(n)]
    faces = [(j*n+i,j*n+(i+1)%n,((j+1)%len(profile))*n+(i+1)%n,((j+1)%len(profile))*n+i)
             for j in range(len(profile)) for i in range(n)]
    obj = mesh("Tyre", verts, faces, (asset.materials["rubber"],), parent=asset.root)
    for face in obj.data.polygons:
        face.use_smooth = True
    return obj


def impact_stack(asset):
    parts = [
        asset.box("Pallet_Deck", (0,0,.136), (2.1,.80,.090), cut=.055),
        asset.box("Front_Fascia", (0,.351,.276), (2.09,.098,.19), "ivory", .045),
        asset.box("Rear_Lower_Retainer", (0,-.350,.276), (2.09,.098,.19), "ivory", .042),
    ]
    tires = []
    for x in (-.65,0,.65):
        for z in (.284,.509,.734,.959):
            tires.append(tire(asset,(x,0,z)))
        parts.append(asset.box("Pallet_Foot", (x,0,.052), (.31,.72,.104), cut=.032))
    for side in (-1,1):
        parts.append(asset.box("Upper_Retainer", (0,side*.349,.927), (2.11,.10,.133), "ivory", .045))
        for x in (-.97,-.34,.34,.97):
            if side < 0:
                parts.append(asset.box("Orange_Strap", (x,-.372,.60), (.085,.052,.78), "orange", .018))
                parts.append(asset.box("Tensioner", (x,-.403,.523), (.117,.033,.084), "mesh", .010))
            else:
                parts.append(asset.box("Orange_Strap", (x,.381,.927), (.12,.066,.158), "orange", .018))
    for x in (-.54,.25):
        parts.append(diagonal_mark(asset,"Fascia_Diagonal",x,.401,.276,.40,.172,.23))
    join("Impact_Hardware_LOD0",parts)
    join("Tyre_Stacks_LOD0",tires)
    asset.col_box("ImpactStack", (0,0,.55), (2.11,.80,1.10))


def garage(asset):
    m, root = asset.materials, asset.root
    # A driver outside the bay sees the front at +Y looking into -Y.
    left, right = .13, 4.87
    parts = [asset.box("Roof_Cap", (2.5,4,3.97), (5,8,.26))]
    for x in (left,right):
        parts.extend((
            asset.box("Side_Wall", (x,4,1.948), (.26,7.68,3.792), "ivory"),
            asset.box("Side_Plinth", (x,4,.085), (.26,7.68,.17)),
            asset.box("Side_Trim", (x,4,3.694), (.26,7.68,.06),"orange"),
        ))
        for y in (2,4,6):
            # Narrow panel joints stay inside the nominal 5 m tiling envelope.
            outside = .002 if x==left else 4.998
            parts.append(asset.box("Side_Joint",(outside,y,1.93),(.004,.023,3.41),"mesh"))
    parts.extend((
        asset.box("Rear_Wall", (2.5,.12,1.93), (4.99,.24,3.86), "ivory"),
        asset.box("Rear_Plinth", (2.5,.08,.084), (5,.16,.168)),
        asset.box("Rear_Trim", (2.5,.030,3.69), (5,.059,.064), "orange"),
        asset.box("Entrance_Header", (2.5,7.78,3.426), (5,.44,.852), "ivory", .10),
        asset.box("Sign_Frame", (2.5,7.974,3.419), (3.74,.052,.61), cut=.024),
    ))
    for x in (.25,4.75):
        parts.append(asset.box("Entrance_Jamb", (x,7.78,1.5), (.5,.44,3)))
        parts.append(asset.box("Entrance_Light", (x,7.993,2.58), (.104,.014,.47), "amber", .013))
        side = 1 if x < 2.5 else -1
        parts.append(diagonal_mark(asset,"Jamb_Accent",x-side*.047,8.001,.49,.13,.60,side*.094))
        parts.append(diagonal_mark(asset,"Header_Accent",x-side*.02,8.001,3.43,.12,.63,side*.33))
    plate("Sign_Face",root,(2.5,8.001,3.419),(3.53,.43),m["blank"])
    door = [asset.box("Sectional_Door_Backing",(2.5,7.72,1.50),(3.996,.11,3.0))]
    for i in range(7):
        z = (i+.5)*3/7
        door.append(asset.box("Door_Slat",(2.5,7.783,z),(3.96,.043,.406),"charcoal",.013))
    door_main = join("Door_Main", door)
    asset.box("Service_Door", (1.28,.043,1.12), (1.02,.087,2.24), cut=.018)
    parts.append(asset.box("Service_Handle", (1.61,-.009,1.04), (.14,.045,.048),"mesh"))
    parts.append(asset.box("Rear_Vent_Frame", (3.68,.02,2.43), (1.15,.041,.60)))
    for i in range(5):
        parts.append(asset.box("Vent_Slat", (3.68,-.009,2.22+.10*i), (1.00,.027,.034),"mesh"))
    for i in range(3):
        parts.append(asset.box("Utility_Port", (3.30+.37*i,.002,.97), (.24,.065,.34),
                               "orange" if i==2 else "mesh",.027))
    for x in (1.1,3.9):
        parts.append(asset.box("Roof_Service_Panel",(x,5.87,4.112),(1.2,2,.024),cut=.05))
    join("Garage_Shell_LOD0",parts)
    asset.col_box("LeftWall",(left,4,1.92),(.26,7.52,3.84))
    asset.col_box("RightWall",(right,4,1.92),(.26,7.52,3.84))
    asset.col_box("RearWall",(2.5,.12,1.92),(5,.24,3.84))
    asset.col_box("Header",(2.5,7.78,3.42),(5,.44,.84))
    asset.col_box("Roof",(2.5,4,3.97),(5,8,.26))
    for key,x in (("L",4.75),("R",.25)):
        asset.col_box("Jamb_"+key,(x,7.78,1.5),(.5,.44,3))
    door_col = asset.col_box("Door_Main",(2.5,7.72,1.5),(4,.15,3))
    door_col.parent = door_main
    door_col.location = (0,0,0)
    bpy.context.view_layer.update()
    # Move the modeled frontage to Y=0, with the bay extending along +Y.
    placement = Matrix.Translation(Vector((5,8,0))) @ Matrix.Rotation(pi,4,"Z")
    for child in root.children:
        child.matrix_basis = placement @ child.matrix_basis
    socket(root,"L",(0,0,0))
    socket(root,"R",(5,0,0))


def signage(asset):
    root = asset.root
    parts = [asset.box("Billboard_Surround",(0,0,1.80),(3.17,.20,1.17),"ivory",.067),
             asset.box("Rear_Backer",(0,-.108,1.80),(3.03,.075,1.03),cut=.055)]
    for x in (-1.035,1.035):
        parts.append(asset.box("Post_Plate",(x,-.06,.042),(.48,.48,.084),cut=.055))
        parts.append(asset.box("Billboard_Post",(x,-.084,.70),(.16,.18,1.30),cut=.018))
        parts.append(asset.beam("Post_Gusset",(x,-.08,.85),(x,-.30,1.28),(.12,.10)))
        parts.append(asset.box("Maintenance_Panel",(x*.70,-.152,1.81),(.69,.032,.62),"mesh",.042))
        parts.extend(asset.bolt_pattern((x,-.06,.054),
                     [(dx,dy,0) for dx in (-.16,.16) for dy in (-.16,.16)],.027))
        asset.col_box("Leg_"+("L" if x<0 else "R"),(x,-.084,.70),(.18,.20,1.40))
    for side in (-1,1):
        for x in (1.35,1.46):
            parts.append(diagonal_mark(asset,"Corner_Accent",side*x,.102,1.253,.062,.065,side*.056))
        for x in (.28,1.15):
            parts.append(asset.box("Rear_Stiffener",(side*x,-.153,1.80),(.064,.043,.94)))
    for z in (1.54,2.06):
        parts.append(asset.box("Rear_Stiffener",(0,-.150,z),(2.85,.023,.052)))
    plate("Sign_Face",root,(0,.102,1.80),(3,1),asset.materials["blank"])
    join("Billboard_Frame_LOD0",parts)
def light_tower(asset):
    root, m = asset.root, asset.materials
    parts = [
        asset.box("Base_Plate",(0,0,.14),(1.86,1.76,.28),cut=.17),
        asset.taper("Base_Pedestal", [(0,0,.26,1.53,1.40),(0,0,.59,1.24,1.07)], cut=.15),
        asset.taper("Tapered_Mast", [(0,0,.44,1.15,.95), (0,0,2.0,.91,.77),
                                    (0,0,13.55,.47,.43), (0,0,14.0,.47,.43)], "ivory", .082),
        asset.box("Control_Cabinet",(0,.49,1.07),(.66,.30,1.30),"charcoal",.052),
        asset.box("Cabinet_Leaf",(0,.654,1.07),(.53,.04,1.15),"ivory",.027),
        asset.box("Cabinet_Handle",(.19,.681,1.30),(.052,.025,.16),"charcoal"),
        asset.beam("Mast_Spine",(0,-.387,2.0),(0,-.216,13.56),(.36,.077)),
    ]
    parts.append(asset.taper("Mast_Band", [(0,0,3.14,.888,.754),
                                           (0,0,3.56,.872,.742)], "orange", .082))
    parts.extend(asset.bolt_pattern((0,0,.303), [(x,y,0) for x in (-.73,.73) for y in (-.67,.67)],.078))
    for i in range(5):
        parts.append(asset.box("Cabinet_Vent",(0,.678,.62+.073*i),(.30,.018,.027)))
    for s in (-1,1):
        for y in (-.29,.29):
            parts.append(asset.beam("Base_Gusset",(s*.79,y,.28),(s*.50,y,1.47),(.23,.21),"orange"))
        parts.append(asset.beam("Head_Yoke",(s*.16,0,13.30),(s*1.22,0,13.98),(.25,.22)))
        parts.append(asset.box("Yoke_End",(s*1.22,0,13.98),(.27,.40,.43),cut=.033))
    join("Mast_LOD0",parts)
    head = empty("LampHead", (0,0,13.99), (-.19,0,0), root)
    # Positive X rotation would point the +Y lamps up; the default aim is downward.
    frame = [
        box("Floodlight_Housing",(0,0,.62),(4.23,.79,1.65),m["ivory"],head,.20),
        box("Lens_Backer",(0,.383,.62),(3.94,.14,1.47),m["charcoal"],head,.10),
        box("Rear_Heat_Sink",(0,-.44,.62),(3.64,.20,1.24),m["charcoal"],head,.06),
    ]
    lenses = []
    for row in range(3):
        z = .15 + row*.47
        for col in range(4):
            x = (col-1.5)*.94
            frame.append(box("Lens_Reveal",(x,.474,z),(.87,.12,.414),m["mesh"],head,.033))
            lenses.append(box("Floodlight_Lens",(x,.545,z),(.78,.032,.344),m["glass"],head,.021))
            lenses.append(box("Floodlight_Emitter",(x,.564,z),(.68,.012,.25),m["cyan"],head,.016))
    for i in range(8):
        frame.append(box("Rear_Vent",(0,-.545,.135+i*.14),(3.28,.036,.046),m["mesh"],head,.015))
    for x in (-2.00,2.00):
        frame.append(box("Head_End_Marker",(x,.14,.55),(.226,.52,.45),m["orange"],head,.084))
    join("Lamp_Housing_LOD0",frame)
    join("Lamp_Lenses_LOD0",lenses)
    cylinder("Beacon_Base",(0,0,1.48),.15,.085,m["charcoal"],head)
    cylinder("Beacon",(0,0,1.60),.11,.16,m["amber"],head)
    asset.col_box("Base",(0,0,.295),(1.86,1.76,.59))
    asset.col_box("Mast",(0,0,7.13),(.69,.68,13.76))


ROWS = 7
ROW_RUN = .76
ROW_RISE = .38
ROOF_Y = 5.58
ROOF_Z = 3.28
ROOF_X = (1.27,6.73)


def grandstand(asset):
    root = asset.root
    frame, seats = [], []
    for i in range(ROWS):
        y, z = .47+i*ROW_RUN, .40+i*ROW_RISE
        frame.append(asset.box("Terrace",(4.46,y,z-.125),(7.07,ROW_RUN,.25),"ivory"))
        frame.append(asset.box("Seat_Runner",(4.44,y+.18,z-.032),(7.02,.12,.09)))
        frame.append(asset.box("Nosing",(4.48,y-.363,z-.028),(6.96,.027,.043),"charcoal"))
        key = ("charcoal","orange","ivory","charcoal","orange","ivory","charcoal")[i]
        for j in range(12):
            x = 1.24+j*.56
            seats.append(asset.box("Seat_Pan",(x,y+.021,z+.085),(.477,.47,.103),key,.065))
            back = asset.box("Seat_Back",(x,y+.244,z+.276),(.476,.110,.382),key,.042)
            back.rotation_euler.x = -.17
            seats.append(back)
        for j in range(2):
            step_y = y-.19+j*.38
            step_top = z-.19+j*.19
            frame.append(asset.box("Stair_Tread",(.453,step_y,step_top-.052),(.85,.376,.104),"charcoal"))
            frame.append(asset.box("Stair_Nosing",(.453,step_y-.173,step_top-.011),(.80,.032,.019),"ivory"))
    for x in (.16,2.72,5.28,7.84):
        for y,z in ((.33,.35),(2.99,1.63),(5.43,2.81)):
            frame.append(asset.box("Frame_Post",(x,y,z/2),(.21,.23,z),cut=.018))
            frame.append(asset.box("Frame_Foot",(x,y,.040),(.30,.36,.080),cut=.025))
        frame.append(asset.beam("Stringer",(x,.17,.18),(x,5.55,2.68),(.23,.25)))
        frame.append(asset.beam("Underbrace",(x,2.95,.18),(x,5.43,2.37),(.135,.16)))
        frame.append(asset.box("Ground_Runner",(x,2.9,.15),(.235,5.3,.168)))
    for i in range(3):
        x0,x1 = (.16,2.72,5.28,7.84)[i:i+2]
        frame.append(asset.beam("Rear_Crossbrace",(x0,5.44,.22),(x1,5.44,2.55),(.14,.12)))
        frame.append(asset.beam("Rear_Crossbrace",(x0,5.59,2.55),(x1,5.59,.22),(.14,.12)))
        frame.append(asset.box("Lower_Orange_Trim",((x0+x1)/2,.123,.264),(1.96,.048,.041),"orange"))
    frame.append(asset.box("Rear_Landing",(4,5.595,2.56),(7.99,.37,.24),"ivory"))
    for x in (.15,2.72,5.28,7.85):
        frame.append(asset.box("Rear_Rail_Post",(x,5.726,3.12),(.083,.083,.925)))
    for z in (3.02,3.52):
        frame.append(asset.box("Rear_Rail",(4,5.726,z),(7.78,.077,.072)))
    for x in (.045,7.955):
        for i in (0,2,4,6):
            y,z=.47+i*ROW_RUN,.40+i*ROW_RISE
            frame.append(asset.box("Edge_Rail_Post",(x,y,z+.408),(.064,.075,.816)))
        frame.append(asset.beam("Edge_Handrail",(x,.20,1.02),(x,5.68,3.57),(.073,.068),"orange"))
    for name,x in zip(("L","R"),ROOF_X,strict=True):
        frame.append(asset.box("Roof_Receiver",(x,ROOF_Y,ROOF_Z-.31),(.39,.35,.62),cut=.047))
        socket(root,"Roof_"+name,(x,ROOF_Y,ROOF_Z))
    join("Grandstand_Frame_LOD0",frame)
    join("Grandstand_Seats_LOD0",seats)
    for i in range(ROWS):
        y,z=.47+i*ROW_RUN,.40+i*ROW_RISE
        asset.col_box(f"Terrace_{i}",(4.46,y,z/2),(7.08,ROW_RUN,z))
    ramp = loft("Stair_Ramp", [[(x,.09,0),(x,5.77,0),(x,5.77,2.68),(x,.09,.21)]
                                 for x in (.02,.9)], None, root)
    collision(ramp,"Stair_Ramp")
    asset.col_box("Rear_Landing",(4,5.595,1.34),(7.99,.37,2.68))
    socket(root,"L",(0,0,0))
    socket(root,"R",(8,0,0))


def grandstand_roof(asset):
    root = asset.root
    parts = [
        asset.taper("Canopy", [(4,2.84,2.32,7.61,5.90),
                               (4,2.84,2.54,7.97,6.08),
                               (4,2.84,2.67,7.87,5.99)], "ivory", .29),
        asset.box("Underpan",(4,2.94,2.298),(7.36,5.30,.105),cut=.17),
    ]
    for y in (.13,1.92,3.65,5.43):
        parts.append(asset.box("Purlin",(4,y,2.219),(7.41,.144,.134)))
    for y in (1.02,3.02):
        for x in (1.27,4,6.73):
            parts.append(asset.box("Canopy_Light_Housing",(x,y,2.218),(.81,.24,.10),cut=.040))
            parts.append(asset.box("Canopy_Light",(x,y,2.155),(.68,.12,.035),"amber",.028))
    for name,x in zip(("L","R"),ROOF_X,strict=True):
        parts.append(asset.taper("Cantilever_Column", [(x,ROOF_Y,.09,.30,.26),
                                                       (x,4.94,2.35,.40,.38)], "ivory", .047))
        parts.append(asset.box("Mounting_Flange",(x,ROOF_Y,.062),(.38,.34,.124),cut=.042))
        parts.extend(asset.bolt_pattern((x,ROOF_Y,.137),
                     [(dx,dy,0) for dx in (-.15,.15) for dy in (-.105,.105)],.021,.026))
        parts.append(asset.beam("Cantilever_Brace",(x,5.40,.68),(x,2.79,2.25),(.28,.34),"ivory"))
        parts.append(asset.beam("Cantilever_Rafter",(x,5.70,2.25),(x,.28,2.25),(.30,.34)))
        socket(root,"Roof_"+name,(x,ROOF_Y,0))
    for x in (.23,7.77):
        parts.append(asset.box("Edge_Safety_Stripe",(x,2.84,2.673),(.139,5.28,.010),"orange"))
    # Track-facing edge tape follows the upper bevel so it reads from below.
    parts.append(mesh("Fascia_Trim", [(7.63,-.197,2.56),(.37,-.197,2.56),
                                     (.41,-.163,2.66),(7.59,-.163,2.66)],
                      [(3,2,1,0)], (asset.materials["orange"],), parent=root, closed=False))
    join("Cantilever_Roof_LOD0",parts)


def pylon(asset):
    parts = [
        asset.taper("Foundation",[(0,0,0,8.40,6.82),(0,0,.62,8.40,6.82),
                                  (0,0,2.85,5.84,4.85)],"charcoal",.96),
        asset.taper("Pier",[(0,0,2.85,5.83,4.84),(0,0,5.32,5.28,4.25),
                            (0,0,27,2.72,2.46),(0,0,35,2.40,2.39)],"ivory",.43),
        asset.taper("Centre_Spine",[(0,0,2.85,2.24,4.89),(0,0,26.93,1.15,2.52),
                                   (0,0,35,1.17,2.45)],"charcoal",.09),
        asset.box("Service_Hatch",(0,2.67,2.12),(1.12,.28,1.77),cut=.15),
        asset.box("Service_Hatch_Insert",(0,2.827,2.12),(.78,.042,1.39),"mesh",.10),
        asset.taper("Pier_Band",[(0,0,6.95,5.10,4.16),(0,0,7.55,5.06,4.11)],"orange",.39),
    ]
    start = Vector((0,0,34.00))
    for side, sign in (("L",-1),("R",1)):
        tip = Vector((sign*7.90,4.05,41.0))
        axis = (tip-start).normalized()
        rotation = axis.to_track_quat("Z","Y")
        parts.append(asset.beam("Arm_Spar", start, tip, (1.73,1.83),"ivory"))
        inset = rotation @ Vector((0,-.97,0))
        parts.append(asset.beam("Arm_Inset", start.lerp(tip,.17)+inset, tip-axis*.75+inset,
                                (.84,.18),"charcoal"))
        parts.append(asset.beam("Arm_Locator",start.lerp(tip,.63)+inset*1.10,
                                start.lerp(tip,.86)+inset*1.10,(.28,.09),"amber"))
        flange = asset.box("Flange_Anchor",tip,(2.25,2.39,.46),cut=.18)
        flange.rotation_euler = rotation.to_euler()
        offsets = [rotation @ Vector((x,y,0)) for x in (-.78,.78) for y in (-.82,0,.82)]
        parts.extend(asset.bolt_pattern(tip+axis*.253,offsets,.16,.091,axis))
        socket(asset.root,"Dome_"+side,tip+axis*.23,axis)
        for z in (3.49,14.7,23.4):
            def edge_x(height):
                return sign * (2.72 - (height-3.49)*.064)

            parts.append(asset.beam("Front_Pier_Brace",(edge_x(z),0,z),
                                    (edge_x(z+4.9),1.22,z+4.9),(.40,.38)))
    join("Dome_Pylon_LOD0",parts)
    asset.col_box("Foundation",(0,0,1.13),(7.85,6.27,2.26))


def billboard(asset, width, height):
    mid = 3.2 + height/2
    top = 3.2 + height
    span = width - .4
    frame = (width+.30,.30,height+.30)
    parts = [asset.box("Billboard_Surround",(0,0,mid),frame,"ivory",.095),
             asset.box("Rear_Backer",(0,-.19,mid),(width,.10,height),cut=.045),
             asset.box("Catwalk",(0,-.76,3.04),(span,.86,.10),"mesh",.055)]
    for side in (-1,1):
        x = side*width*.30
        parts.append(asset.box("Footing",(x,-.35,.12),(1.10,1.26,.24),"ivory",.10))
        parts.append(asset.box("Post_Plate",(x,-.35,.29),(.91,1.06,.10),cut=.07))
        parts.extend(asset.bolt_pattern((x,-.35,.35),
                     [(dx,dy,0) for dx in (-.36,.36) for dy in (-.43,.43)],.044,.06))
        parts.append(asset.taper("Post",[(x,-.35,.34,.58,.72),
                                         (x,-.35,3.12,.32,.42)],cut=.045))
        parts.append(asset.box("Post_Band",(x,-.35,.62),(.58,.72,.15),"orange",.05))
        for dx in (-1,1):
            parts.append(asset.beam("Knee_Brace",(x,-.33,1.94),(x+dx*1.2,-.33,3.05),(.15,.16)))
        for inset in (.32,.52):
            parts.append(diagonal_mark(asset,"Corner_Accent",side*(width/2-inset),
                                       .152,3.125,.105,.12,side*.086))
        asset.col_box("Leg_"+("L" if side<0 else "R"),(x,-.35,1.525),(.60,.74,3.05))
    for z in (3.28,mid,top-.08):
        parts.append(asset.box("Rear_Rail",(0,-.29,z),(span,.10,.13)))
    for z,key in ((3.59,"charcoal"),(4.09,"orange")):
        parts.append(asset.box("Handrail",(0,-1.15,z),(span,.052,.052),key))
    for i in range(-3,4):
        x = i*(span-.2)/6
        parts.append(asset.box("Rear_Stiffener",(x,-.38,mid),(.105,.12,height)))
        parts.append(asset.box("Rail_Post",(x,-1.15,3.58),(.055,.055,1.04)))
        parts.append(asset.beam("Walk_Brace",(x,-1.10,3.08),(x,-.39,3.62),(.065,.065)))
        if i % 2:
            parts.append(asset.beam("Lamp_Riser",(x,-.38,top-.13),(x,-.38,top+.45),(.08,.08)))
            parts.append(asset.beam("Lamp_Arm",(x,-.38,top+.41),(x,.89,top+.41),(.08,.08)))
            for name,y,z,size,key in (
                    ("Lamp_Hood",.86,.32,(.78,.32,.13),"charcoal"),
                    ("Lamp_Lens",.825,.25,(.68,.25,.035),"amber")):
                head = asset.box(name,(x,y,top+z),size,key,.035)
                head.rotation_euler.x = -.46
                parts.append(head)
    plate("Board_Face",asset.root,(0,.152,mid),(width,height),asset.materials["blank"])
    asset.col_box("Board",(0,-.14,mid),(frame[0],.58,frame[2]))
    join(asset.root.name+"_LOD0",parts)


def road_patch(asset, outline):
    # Inset the upper perimeter for a shallow bevel along the saw cut.
    rings = [[(x*scale,y*scale,z) for x,y in outline]
             for z,scale in ((0,1),(.004,1),(.006,.997))]
    loft(asset.root.name+"_LOD0",rings,asset.materials["patch"],asset.root)


def road_sealant(asset):
    paths = [
        [(0,0),(.06,.42),(-.03,.67),(.02,.86),(-.11,1.24),(-.08,1.56),
         (.07,1.96),(.04,2.19),(.17,2.50),(.09,2.78),(.12,3.04),(-.06,3.46),
         (-.03,3.75),(-.14,4.08),(-.09,4.36),(.04,4.66),(.01,4.92),
         (.13,5.34),(.08,5.57),(.14,6)],
        [(-.08,1.56),(-.33,1.72),(-.51,1.73),(-.82,2.02)],
        [(-.09,4.36),(.19,4.19),(.34,4.22),(.54,4.12),(.71,4.14)],
    ]
    parts = []
    for index,path in enumerate(paths):
        # Sink the branch tops slightly to avoid coincident faces at forks.
        h = .0028 if index else .003
        rings = []
        for i,(x,y) in enumerate(path):
            a,b = path[max(0,i-1)],path[min(len(path)-1,i+1)]
            normal = Vector((b[1]-a[1],a[0]-b[0])).normalized()
            if not index and i in (0,len(path)-1):
                normal = Vector((1,0))
            dx,dy = normal*(.025+.003*sin(i*2))
            rings.append([(x-dx,y-dy,0),(x+dx,y+dy,0),
                          (x+dx,y+dy,h),(x-dx,y-dy,h)])
        parts.append(loft("Tar",rings,asset.materials["sealant"],asset.root))
    join(asset.root.name+"_LOD0",parts)


def road_seam(asset):
    parts = [asset.box("Joint",(0,side*.025,.0015),(1,.030,.003),"sealant")
             for side in (-1,1)]
    parts.append(asset.box("Joint_Fill",(0,0,.0015),(1,.020,.003),"sealant_fill"))
    join(asset.root.name+"_LOD0",parts)


def drain_grate(asset):
    parts = [asset.box("Drain_Shadow",(0,0,.001),(.52,.52,.002),"charcoal")]
    for side in (-1,1):
        parts.append(asset.box("Concrete_Frame",(side*.28,0,.01),(.04,.60,.02),"ivory",.007))
        parts.append(asset.box("Concrete_Frame",(0,side*.28,.01),(.52,.04,.02),"ivory",.005))
        parts.append(asset.box("Cast_Rim",(side*.24,0,.010),(.04,.52,.016),cut=.005))
        parts.append(asset.box("Cast_Rim",(0,side*.24,.011),(.44,.04,.018),cut=.004))
        parts.extend(asset.bolt_pattern((side*.24,0,.018),[(0,y,0) for y in (-.24,.24)],.011,.004))
    for i in range(-5,6):
        parts.append(asset.box("Grate_Bar",(i*.04,0,.011),(.022,.44,.018),"mesh",.003))
    parts.append(asset.box("Cross_Tie",(0,0,.010),(.44,.022,.014),"mesh"))
    join(asset.root.name+"_LOD0",parts)


ROAD_ASSETS = {"Road_Patch_A","Road_Patch_B","Road_Sealant","Road_Seam","Drain_Grate"}


BUILDERS = {
    "Barrier_Straight": lambda a: barrier(a,False),
    "Barrier_Curve30": lambda a: barrier(a,True),
    "Kerb_Straight": lambda a: kerb(a,False),
    "Kerb_Curve30": lambda a: kerb(a,True),
    "Gate_Standard": gate,
    "CatchFence": catch_fence,
    "ImpactStack": impact_stack,
    "PitGarage": garage,
    "Signage": signage,
    "LightTower": light_tower,
    "Grandstand": grandstand,
    "Grandstand_Roof": grandstand_roof,
    "DomePylon": pylon,
    "Billboard_Large": lambda a: billboard(a,12,3.9),
    "Billboard_Wide": lambda a: billboard(a,10,5),
    "Road_Patch_A": lambda a: road_patch(a,[
        (-1.10,-.48),(-.92,-.70),(.84,-.66),(1.10,-.39),(1.05,.57),
        (.89,.70),(-.77,.65),(-1.06,.42)]),
    "Road_Patch_B": lambda a: road_patch(a,[
        (-2,-.98),(-1.66,-1.22),(1.54,-1.30),(1.96,-1.12),(2,.76),
        (1.61,1.22),(.38,1.30),(-1.78,1.24),(-1.95,1.05)]),
    "Road_Sealant": road_sealant,
    "Road_Seam": road_seam,
    "Drain_Grate": drain_grate,
}
def visibility(root, visible):
    for obj in root.children_recursive:
        if obj.type == "MESH":
            obj.hide_render = not visible or obj.name.startswith("COL_")


def find_socket(root, short_name):
    base = "Socket_" + short_name
    return next(obj for obj in root.children if obj.name.split(".")[0] == base)


def check_snap(assembled, straight, profile, curved):
    """Check visible endpoint vertices and socket yaw at each actual splice."""
    curves = [curved] * 12
    for pieces in ([straight] * 10 + [curved], curves):
        pose = Matrix.Identity(4)
        last = None
        for kind in pieces:
            root = assembled[kind]
            start = find_socket(root,"Start").matrix_local
            end = find_socket(root,"End").matrix_local
            placement = pose @ start.inverted()
            body = next(obj for obj in root.children if obj.name.split(".")[0].endswith("_LOD0"))
            vertices = body.data.vertices
            head = [placement @ v.co for v in list(vertices)[:len(profile)]]
            last_profile_point = Vector(path_point(LENGTH,*profile[-1],kind==curved))
            end_index = max(
                i for i,v in enumerate(vertices)
                if (v.co-last_profile_point).length < 1e-5
            )
            tail = [placement @ vertices[end_index-len(profile)+1+i].co for i in range(len(profile))]
            if last:
                if max((a-b).length for a,b in zip(last,head,strict=True)) > 1e-4:
                    raise AssertionError(f"Endpoint profile mismatch on {kind}")
            last = tail
            pose = placement @ end
        if pieces is curves:
            if max(abs(pose[row][col] - float(row==col)) for row in range(4) for col in range(4)) > 1e-4:
                raise AssertionError(f"12 curved pieces did not close on {curved}")


def check_assets(assembled):
    bpy.context.view_layer.update()
    for name in ("Billboard_Large","Billboard_Wide"):
        if name in assembled and not any(obj.name.split(".")[0] == "Board_Face"
                                         for obj in render_meshes(assembled[name])):
            raise AssertionError(f"{name} missing Board_Face")
    for name in ROAD_ASSETS.intersection(assembled):
        for obj in render_meshes(assembled[name]):
            if any((obj.matrix_world @ v.co).z > .02+1e-7 for v in obj.data.vertices):
                raise AssertionError(f"{name} exceeds 20 mm above the road")
    if "Barrier_Straight" in assembled:
        body, = render_meshes(assembled["Barrier_Straight"])
        body.data.calc_loop_triangles()
        if len(body.data.loop_triangles) >= 500:
            raise AssertionError("Straight barrier exceeded the triangle budget")
        print(f"Straight barrier: {len(body.data.loop_triangles)} visual triangles", flush=True)
    if "Gate_Standard" in assembled:
        span_edge = 10.5 - 1e-5
        for col in (obj for obj in assembled["Gate_Standard"].children if obj.name.startswith("COL_")):
            if any(abs((col.matrix_world @ Vector(v)).x) < span_edge for v in col.bound_box):
                raise AssertionError("Gantry support collider enters the clear span")
        low = float("inf")
        for obj in render_meshes(assembled["Gate_Standard"]):
            vertices = [obj.matrix_world @ v.co for v in obj.data.vertices]
            for v in vertices:
                if abs(v.x) < span_edge:
                    low = min(low,v.z)
            # A long chord can cross the opening with both endpoints outside it.
            for edge in obj.data.edges:
                a, b = (vertices[i] for i in edge.vertices)
                for x in (-span_edge,span_edge):
                    if min(a.x,b.x) < x < max(a.x,b.x):
                        low = min(low,a.z + (b.z-a.z)*(x-a.x)/(b.x-a.x))
        if low < 6.0-1e-5:
            raise AssertionError("Gantry overhead hardware enters the clear height")
    for straight,profile,curved in (("Barrier_Straight",BARRIER,"Barrier_Curve30"),
                                    ("Kerb_Straight",KERB,"Kerb_Curve30")):
        if straight in assembled and curved in assembled:
            check_snap(assembled,straight,profile,curved)


PATH_ASSETS = {"Barrier_Straight","Barrier_Curve30","Kerb_Straight","Kerb_Curve30","CatchFence"}


def asset_previews(assembled, output, camera):
    heroes = []
    for name, root in assembled.items():
        visibility(root,True)
        points = bounds([root])
        if name in PATH_ASSETS:
            front, side, hero = (1,0,0), (0,-1,0), (1.25,-1,.73)
        elif name in ("PitGarage","Grandstand","Grandstand_Roof"):
            front, side, hero = (0,-1,0), (1,0,0), (1,-1.55,.87)
        else:
            front, side, hero = (0,1,0), (1,0,0), (1,1.78,.67)
        if name.startswith("Kerb"):
            hero = (1.04,-.87,1.10)
        if name in ROAD_ASSETS:
            hero = (.42,-.72,1.65)
        if name == "Grandstand_Roof":
            hero = (1,-1.42,.34)
        stem = PREFIX+name
        hero_path = output/(stem+"_hero.png")
        stand = assembled.get("Grandstand") if name == "Grandstand_Roof" else None
        if stand is None:
            render(hero_path,camera,points,hero,(540,410),perspective=True)
        else:
            # Show the optional roof in use. Its orthos still show the separate prefab.
            mount = find_socket(stand,"Roof_L")
            foot = find_socket(root,"Roof_L")
            root.matrix_world = mount.matrix_world @ foot.matrix_local.inverted()
            visibility(stand,True)
            try:
                render(hero_path,camera,bounds([stand,root]),hero,(540,410),perspective=True)
            finally:
                root.location = (0,0,0)
                root.rotation_euler = (0,0,0)
                visibility(stand,False)
        heroes.append(hero_path)
        paths = [output/(stem+"_"+view+".png") for view in ("front","side","top")]
        for path,direction in zip(paths,(front,side,(0,0,1)),strict=True):
            render(path,camera,points,direction,(330,280),padding=1.13)
        contact_sheet(paths,output/(stem+"_orthos.png"),3)
        for path in paths:
            path.unlink()
        visibility(root,False)
    contact_sheet(heroes,output/"contact_sheet.png", min(4,len(heroes)))


def lineup(assembled, output, camera):
    placements = {
        "DomePylon": ((1,12,0),pi),
        "Gate_Standard": ((-15,3,0),pi),
        "LightTower": ((22,5,0),pi),
        "Grandstand": ((5,-1,0),0),
        "Grandstand_Roof": ((5,-1,ROOF_Z),0),
        "PitGarage": ((15,-6,0),0),
        "Signage": ((-7,-7,0),pi),
        "ImpactStack": ((-9,-12,0),pi),
        "Barrier_Straight": ((-17,-10,0),-pi/2),
        "Barrier_Curve30": ((-14,-10,0),-pi/2),
        "Kerb_Straight": ((-17,-10.72,0),-pi/2),
        "Kerb_Curve30": ((-13.98,-10.72,0),-pi/2),
        "CatchFence": ((-17,-10,1.1),-pi/2),
        "Billboard_Large": ((-16,13,0),pi),
        "Billboard_Wide": ((13,13,0),pi),
        "Road_Patch_A": ((-5,-13,0),0),
        "Road_Patch_B": ((6,-13,0),0),
        "Road_Sealant": ((-3,-14,0),-pi/2),
        "Road_Seam": ((1,-12,0),0),
        "Drain_Grate": ((3,-12,0),0),
    }
    for name, root in assembled.items():
        root.location, root.rotation_euler.z = placements[name]
        visibility(root,True)
    if "Grandstand_Roof" in assembled and "Grandstand" not in assembled:
        assembled["Grandstand_Roof"].location.z = 0
    if "CatchFence" in assembled and "Barrier_Straight" not in assembled:
        assembled["CatchFence"].location.z = 0
    scale = empty("Scale_References")
    scale_mat = material("Preview_Scale", "729AAB", .65)
    box("Car_1p8_by_4p4",(-1,-8.4,.575),(1.8,4.4,1.15),scale_mat,scale)
    capsule = []
    r = .23
    for i in range(1,8):
        a = -pi/2 + i*pi/16
        capsule.append((r*cos(a),r+r*sin(a)))
    capsule.extend(((r,r),(r,1.8-r)))
    for i in range(1,8):
        a = i*pi/16
        capsule.append((r*cos(a),1.8-r+r*sin(a)))
    rings = [[(1.06+radius*cos(j*pi/8),-9.88+radius*sin(j*pi/8),z)
              for j in range(16)] for radius,z in [(0.001,0),*capsule,(.001,1.8)]]
    obj = loft("Human_1p8",rings,scale_mat,scale)
    for face in obj.data.polygons:
        face.use_smooth = True
    points = bounds([*assembled.values(),scale])
    render(output/"kit_lineup.png",camera,points,(.23,-1.4,.91),(1430,1050))
    visibility(scale,False)
    for root in assembled.values():
        root.location = (0,0,0)
        root.rotation_euler.z = 0
        visibility(root,False)


def instance_geometry(root, target, transform):
    for member in render_meshes(root):
        obj = member.copy()
        bpy.context.scene.collection.objects.link(obj)
        obj.parent = target
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_basis = transform @ root.matrix_world.inverted() @ member.matrix_world
        obj.hide_render = False


def snap_preview(assembled, output, camera):
    root = empty("Socket_QA")
    bpy.context.view_layer.update()
    for family,y in (("Barrier",-2.5),("Kerb",-3.4)):
        straight, curved = (assembled[family + suffix] for suffix in ("_Straight","_Curve30"))
        groups = (
            ([straight]*10+[curved],Matrix.Translation(Vector((-17,y,0))) @ Matrix.Rotation(-pi/2,4,"Z")),
            ([curved]*12,Matrix.Translation(Vector((2.4,5.9 if family=="Barrier" else 18.1,0)))),
        )
        for pieces,pose in groups:
            for piece in pieces:
                placement = pose @ find_socket(piece,"Start").matrix_local.inverted()
                instance_geometry(piece,root,placement)
                pose = placement @ find_socket(piece,"End").matrix_local
    render(output/"snap_test.png",camera,bounds([root]),(.06,-.60,1.34),(1320,930),padding=1.10)
    for obj in [*root.children, root]:
        bpy.data.objects.remove(obj,do_unlink=True)


def make_previews(assembled, output, engine):
    for root in assembled.values():
        visibility(root,False)
    preview_objects_before = set(bpy.context.scene.objects)
    try:
        _, cam = studio(engine)
        asset_previews(assembled,output,cam)
        lineup(assembled,output,cam)
        if all(family+"_"+section in assembled for family in ("Barrier","Kerb") for section in ("Straight","Curve30")):
            snap_preview(assembled,output,cam)
    finally:
        for obj in list(set(bpy.context.scene.objects)-preview_objects_before):
            bpy.data.objects.remove(obj,do_unlink=True)
        for root in assembled.values():
            root.location = (0,0,0)
            root.rotation_euler.z = 0
            visibility(root,True)


class ArgumentParser(argparse.ArgumentParser):
    def error(self, message):
        raise ValueError(message)


def main():
    argv = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    location = argparse.ArgumentParser(add_help=False)
    location.add_argument("--out",default=".")
    out = Path(location.parse_known_args(argv)[0].out).resolve()
    out.mkdir(parents=True,exist_ok=True)
    done, error = out/"done.txt", out/"error.txt"
    done.unlink(missing_ok=True)
    error.unlink(missing_ok=True)
    try:
        parser = ArgumentParser(description=__doc__, parents=[location])
        exports = parser.add_mutually_exclusive_group()
        exports.add_argument("--fbx-dir",type=Path)
        exports.add_argument("--fbx",type=Path,help="Export one asset selected with --only.")
        parser.add_argument("--only",help="Comma-separated asset names, with or without RR_TRK_.")
        parser.add_argument("--render",action="store_true")
        parser.add_argument("--engine",choices=("eevee","workbench"),default="eevee")
        args = parser.parse_args(argv)
        selected = list(BUILDERS)
        if args.only is not None:
            requested = {name.strip().removeprefix(PREFIX) for name in args.only.split(",")}
            unknown = requested - BUILDERS.keys()
            if unknown:
                parser.error("Unknown assets: "+", ".join(sorted(unknown)))
            selected = [name for name in BUILDERS if name in requested]
        if args.fbx and len(selected)!=1:
            parser.error("--fbx requires exactly one asset in --only")
        bpy.ops.object.select_all(action="SELECT")
        bpy.ops.object.delete(use_global=False)
        scene = bpy.context.scene
        scene.unit_settings.system = "METRIC"
        mats = palette()
        if ROAD_ASSETS.intersection(selected):
            mats["patch"] = material("MAT_RR_Road_Patch","1E2022",.80,.0)
            mats["sealant"] = material("MAT_RR_Road_Sealant","111214",.35,.0)
            mats["sealant_fill"] = material("MAT_RR_Road_Sealant_Fill","0B0C0D",.35,.0)
        assembled = {}
        for name in selected:
            print(f"Building {PREFIX}{name}", flush=True)
            asset = Asset(name,mats)
            BUILDERS[name](asset)
            assembled[name] = asset.root
        check_assets(assembled)
        for name, root in assembled.items():
            if args.fbx_dir or args.fbx:
                path = args.fbx or args.fbx_dir/(PREFIX+name+".fbx")
                export_fbx(root,path)
        if args.render:
            engine = "BLENDER_EEVEE" if args.engine=="eevee" else "BLENDER_WORKBENCH"
            try:
                make_previews(assembled,out,engine)
            except RuntimeError:
                if args.engine=="workbench":
                    raise
                traceback.print_exc()
                print("Eevee failed. Retrying previews with Workbench.",flush=True)
                make_previews(assembled,out,"BLENDER_WORKBENCH")
        done.write_text("ok\n",encoding="utf-8")
    except Exception:
        error.write_text(traceback.format_exc(),encoding="utf-8")
        raise


if __name__ == "__main__":
    main()
