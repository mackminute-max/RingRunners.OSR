"""Build the RingRunners Ground enclosed venue kit. Run in Blender after --."""

import argparse
from math import cos, pi, sin
from pathlib import Path
import sys
import traceback

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from rr_trackside_common import (
    beam, bounds, box, collision, contact_sheet, cylinder,
    empty, export_fbx, loft, mesh, palette,
    plate, render, render_meshes, socket, studio, taper,
)

PREFIX = "RR_ENC_"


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


SIDES = ((-1, "L"), (1, "R"))
Y = (0, 1, 0)
RADIUS = (15**2 + 3.5**2) / 7


def arch():
    # Circular segment through the two spring points and the crown.
    return [(x, 10 + (RADIUS**2 - x*x)**.5 - RADIUS)
            for x in (i*1.25 for i in range(-12, 13))]


def tunnel_rib(a):
    # Continuous I section, with a mitre where each leg meets the arch.
    section = [(0,-.45), (.13,-.45), (.13,-.08), (.57,-.08),
               (.57,-.45), (.7,-.45), (.7,.45), (.57,.45),
               (.57,.08), (.13,.08), (.13,.45), (0,.45)]
    path = [(-15,.18,-1,0)]
    for x,z in arch():
        dx = x/RADIUS
        dz = (1-dx*dx)**.5
        if abs(x) == 15:
            dz /= 1+abs(dx)
            dx = x/15
        path.append((x,z,dx,dz))
    path.append((15,.18,1,0))
    rings = [[(x+d*dx,y,z+d*dz) for d,y in section] for x,z,dx,dz in path]
    # Split existing facets so paint stays flush with the exact bore.
    painted, bands = [rings[0]], []
    for i,(left,right) in enumerate(zip(rings,rings[1:])):
        if i in (2,len(rings)-4):
            bands.append(len(painted))
            for t in (.36,.64):
                painted.append([tuple(u+t*(v-u) for u,v in zip(p,q))
                                for p,q in zip(left,right)])
        painted.append(right)
    rib = loft("Rib_LOD0", painted, a.materials["charcoal"], a.root)
    for key in ("mesh","orange"):
        rib.data.materials.append(a.materials[key])
    for i,face in enumerate(list(rib.data.polygons)[1:-1]):
        span,edge = divmod(i,len(section))
        if edge in (2,8):
            face.material_index = 1
        if span in bands and edge in (0,10,11):
            face.material_index = 2

    for side,_ in SIDES:
        a.box("Crown_Splice", (0,side*.49,10.34), (1.8,.08,.66), "ivory", .035)
        a.bolt_pattern((0,side*.55,10.34),
                       [(u,0,v) for u in (-.73,-.24,.24,.73) for v in (-.21,.21)],
                       .055,.04,Y)
    for s,label in SIDES:
        x = s*15.35
        a.box("Foot", (x,0,.09), (.7,1.36,.18), "ivory", .08)
        a.bolt_pattern((x,0,.2), [(u,v,0) for u in (-.24,.24) for v in (-.55,.55)], .055,.04)
        for y in (-.47,.47):
            a.box("Band", (x,y,2.5), (.7,.04,.32), "orange")
        a.col_box("Leg_"+label, (x,0,3.25), (.7,.9,6.5))
        # Two triangular cheeks meet at the mitre, clear of the bore and tray.
        knee, heel = (15.02,6.52), (15.67,6.92)
        for side,_ in SIDES:
            for tip in ((15.67,6.03),(13.65,7.82)):
                loft("Haunch", [[(s*u,side*y,z) for u,z in (knee,heel,tip)]
                                 for y in (.45,.52)], a.materials["ivory"], a.root)
            a.bolt_pattern((0,side*.54,0),
                           [(s*u,0,z) for u,z in ((15.52,6.26),(15.49,6.84),(14.28,7.39))],
                           .05,.04,Y)
    for z in (1,4,5.8):
        a.box("Clip", (15.35,-.47,z), (.66,.04,.09), "mesh")
    a.box("Tray", (15.35,-.57,3.1), (.62,.16,5.8), "mesh")
    for x in (15.06,15.64):
        a.box("Lip", (x,-.71,3.1), (.04,.12,5.8), "charcoal")
    for i in range(10):
        a.box("Tie", (15.35,-.76,.5+i*.57), (.54,.04,.055), "ivory")
    socket(a.root, "Crown", (0,0,10))


def light(a, hall=False):
    length, drop, width, count = (12,1.5,1.6,4) if hall else (6,.8,.52,1)
    for y in (.45,length-.45):
        a.cylinder("Hanger", (0,y,-(drop-.38)/2), .044, drop-.38, sides=8)
        a.box("Clamp", (0,y,-drop+.34), (.24,.25,.08), "orange", .03)
    a.box("Housing", (0,length/2,-drop+.18), (width,length,.24), "charcoal", .09)
    for s,_ in SIDES:
        a.box("Rail", (s*(width/2+.015),length/2,-drop+.2), (.03,length-.22,.13), "ivory")
    for i in range(count):
        y = (i+.5)*length/count
        a.box(f"Lens_{i}" if hall else "Lens", (0,y,-drop+.03),
              (width-.14,length/count-.24,.06), "cyan", .08)
    if hall:
        for y in (.05,11.95):
            a.box("Marker", (0,y,-1.47), (1.25,.1,.06), "amber")


def tunnel_fan(a):
    a.box("Crossrail", (0,0,-.1), (4,.36,.2), "charcoal", .06)
    for x in (-1.3,1.3):
        a.box("Saddle", (x,0,-.29), (.32,3.4,.18), "mesh")
        # Turn the shell from one recessed dark end cap to the other.
        profile = [(2.08,.53), (2.25,.65), (2.25,.71), (2.04,.6),
                   (1.64,.6), (1.64,.64), (1.47,.64), (1.47,.6)]
        stations = [(-y,r) for y,r in profile] + profile[::-1]
        rings = [[(x+r*cos(i*pi/10),y,-1.1+r*sin(i*pi/10)) for i in range(20)]
                 for y,r in stations]
        shell = loft("Duct", rings, a.materials["ivory"], a.root)
        for key in ("rubber","orange","charcoal"):
            shell.data.materials.append(a.materials[key])
        for i,face in enumerate(shell.data.polygons):
            if i in (0,len(shell.data.polygons)-1):
                face.material_index = 1
            else:
                span = (i-1)//20
                face.material_index = 2 if span in (5,9) else 3 if span in (0,1,13,14) else 0
                face.use_smooth = span not in (1,4,6,8,10,13)
        for s,_ in SIDES:
            for j in range(-4,5):
                d = j*.12
                a.box("Guard", (x+d,s*2.16,-1.1), (.028,.035,2*(.6**2-d*d)**.5), "mesh")
            for d in (-.22,.22):
                a.box("Brace", (x,s*2.19,-1.1+d), (1.12,.025,.035), "mesh")
            a.box("Mount", (x,s*1.55,-.43), (.45,.16,.1), "orange")


def display(a, y, z, w, h):
    a.box("Bezel", (0,y+.16,z), (w+.6,.32,h+.6), "charcoal", .12)
    plate("Sign_Face", a.root, (0,y-.006,z), (w,h), a.materials["blank"], front=-1)
    a.box("Stripe", (0,y-.02,z-h/2-.15), (w,.04,.13), "orange")


def tunnel_portal(a):
    # Four perimeter loops chamfer the outside edges only. The bore stays straight.
    vertices, faces = [], []
    for y,d in ((-1.5,.22),(-1.28,0),(1.28,0),(1.5,.22)):
        w,h = 20-d,18-d
        outline = [(-w,17.4-.42*d),(-19.4+.42*d,h),(19.4-.42*d,h),(w,17.4-.42*d),
                   (w,0),(15,0),*reversed(arch()),(-15,0),(-w,0)]
        n = len(outline)
        vertices.extend((x,y,z) for x,z in outline)

    def bridge(start, end, count):
        for i in range(count):
            j = (i+1)%count
            faces.append((start+i,start+j,end+j,end+i))

    for i in range(3):
        bridge(i*n,(i+1)*n,n)
    faces.append(tuple(range(3*n,4*n)))
    # Wrap the front skin around a pocket above the display.
    lip = len(vertices)
    for y,w,b,t in ((-1.5,14.6,16.55,17.49),(-1.26,14.4,16.66,17.38)):
        vertices.extend([(-w,y,b),(-w,y,t),(w,y,t),(w,y,b)])
    for i in range(3):
        faces.append((i,i+1,lip+i+1,lip+i))
    faces.append((*range(3,n),0,lip,lip+3))
    bridge(lip,lip+4,4)
    faces.append(tuple(range(lip+4,lip+8)))
    mesh("Frame_LOD0", vertices, faces, (a.materials["ivory"],a.materials["charcoal"]),
         [0]*(len(faces)-5)+[1]*5, a.root)
    a.box("Name_Strip", (0,-1.3,17.02), (25,.08,.32), "amber", .03)
    for s,label in SIDES:
        x = s*17.5
        a.col_box("Frame_"+label, (x,0,9), (5,3,18))
        a.taper("Buttress", [(x,-1.95,0,3.8,.9),(x,-1.95,4,3.8,.9),
                             (x,-1.68,16.8,2,.36)], "charcoal", .14)
        a.box("Impact", (x,-2.42,2.5), (3.4,.04,.44), "orange")
        a.box("Upright", (s*15.64,-1.6,5.55), (.42,.2,11.1), "orange")
        a.box("Guide", (s*15.64,-1.72,5.55), (.1,.04,11.1), "amber")
    a.box("Band", (0,-1.6,11.3), (31.7,.2,.4), "orange")
    a.box("Light", (0,-1.72,11.3), (31.38,.04,.1), "amber")
    a.box("Gantry", (0,-1.84,10.56), (31.8,.56,.65), "charcoal", .08)
    for i in range(6):
        x = (i-2.5)*4.8
        a.box("Signal", (x,-2.22,10.56), (1,.2,1), "rubber", .08)
        a.cylinder(f"Lamp_{i}", (x,-2.37,10.56), .36,.1,"amber",Y,16)
    display(a,-1.82,14.6,12,3)


def hall_column(a):
    plinth = a.taper("Plinth", [(0,0,z,2.4,2.4) for z in (0,.7,.98,1.2)], "ivory", .2)
    plinth.data.materials.append(a.materials["orange"])
    for face in list(plinth.data.polygons)[9:17]:
        face.material_index = 1
    a.col_box("Plinth", (0,0,.6), (2.4,2.4,1.2))
    a.box("Base", (0,0,1.3), (2.1,2.1,.2), "mesh", .12)
    a.bolt_pattern((0,0,1.45), [(x,y,0) for x in (-.87,.87) for y in (-.87,.87)], .08,.1)
    levels = [(0,0,1.4,1.6,1.6),(0,0,24,1,1)]
    a.taper("Column", levels, cut=.1)
    collision(taper("Core", [(0,0,1.2,1.6,1.6),levels[-1]], None,a.root), "Column")
    a.box("Bracket", (0,-.95,3), (.48,.42,.1), "mesh")
    a.cylinder("Beacon", (0,-.97,3.21), .14,.32,"amber")
    a.box("Head", (0,0,24.44), (5,1,.88), "charcoal", .08)
    for s,_ in SIDES:
        a.box("Arm", (0,s*1.5,24.44), (1,2,.88))
        for x,y in ((s,0),(0,s)):
            a.beam("Gusset", (.47*x,.47*y,22), (2.1*x,2.1*y,24), (.32,.42), "mesh")
            a.box("Seat", (2*x,2*y,24.94), (1,1,.12), "ivory", .06)
    a.box("Crown", (0,0,24.94), (1,1,.12), "mesh", .08)
    socket(a.root,"Top",(0,0,25))


def hall_truss(a):
    section = [(-.54,-.14),(.54,-.14),(.54,-.09),(.06,-.09),(.06,.09),(.54,.09),
               (.54,.14),(-.54,.14),(-.54,.09),(-.06,.09),(-.06,-.09),(-.54,-.09)]
    for z in (0,-3.2):
        loft("Chord", [[(x,y,z+dz) for x,dz in section] for y in (0,24)],
             a.materials["charcoal"], a.root)
    for s,_ in SIDES:
        x = s*.46
        for i in range(8):
            z1,z2 = (-.14,-3.06) if i%2 == 0 else (-3.06,-.14)
            a.beam("Web", (x,3*i+.09,z1), (x,3*i+2.91,z2), (.16,.16), "charcoal")
        for i in range(9):
            y = min(23.7,max(.3,i*3))
            z = -.15 if i%2 == 0 else -3.05
            a.box("Gusset", (s*.56,y,z), (.04,.6,.58), "orange")
            a.bolt_pattern((s*.59,y,z), [(0,-.18,0),(0,.18,0)], .045,.02,(1,0,0))
        a.box("Tray", (s*.44,12,-3.41), (.32,24,.14), "mesh")
        a.box("Lip", (s*.58,12,-3.54), (.04,24,.12), "orange")
    for i in range(48):
        a.box("Walkway", (0,.25+i*.5,-3.02), (.74,.36,.08), "mesh")
    socket(a.root,"Start",(0,0,0))
    socket(a.root,"End",(0,24,0))


def hall_billboard(a):
    display(a,-.16,-7.3,16,6)
    for x in (-7,-3,3,7):
        a.cylinder("Cable", (x,0,-2), .04,4,sides=8)
        a.box("Anchor", (x,0,-3.94), (.32,.3,.12), "orange", .04)
    for i in range(16):
        a.box("Louvre", (0,.24,-4.6-i*.36), (15.6,.16,.14), "mesh")
    for x in (-6,0,6):
        a.box("Stile", (x,.35,-7.3), (.14,.06,5.8))


BUILDERS = {
    "TunnelRib": tunnel_rib, "TunnelLight": light, "TunnelFan": tunnel_fan,
    "TunnelPortal": tunnel_portal, "HallColumn": hall_column, "HallTruss": hall_truss,
    "HallLight": lambda a: light(a, True), "HallBillboard": hall_billboard,
}
BUDGETS = dict(zip(BUILDERS, (3000,600,3000,6000,1500,2500,1200,1500), strict=True))


def visibility(root, visible):
    for obj in root.children_recursive:
        if obj.type == "MESH":
            obj.hide_render = not visible or obj.name.startswith("COL_")


def find_socket(root, short_name):
    base = "Socket_" + short_name
    return next(obj for obj in root.children if obj.name.split(".")[0] == base)


def check_assets(assembled):
    bpy.context.view_layer.update()
    for name,root in assembled.items():
        triangles = 0
        for obj in render_meshes(root):
            obj.data.calc_loop_triangles()
            triangles += len(obj.data.loop_triangles)
            if name == "TunnelRib":
                for v in obj.data.vertices:
                    p = obj.matrix_world @ v.co
                    if p.z < 6.499 and abs(p.x) < 13:
                        raise AssertionError("Leg hardware enters the shoulder")
        print(f"{name}: {triangles} visual triangles", flush=True)
        if triangles >= BUDGETS[name]:
            raise AssertionError(f"{name} exceeds budget")
    if "TunnelLight" in assembled:
        crown = 10
        if "TunnelRib" in assembled:
            crown = find_socket(assembled["TunnelRib"],"Crown").location.z
        if crown + min(p.z for p in bounds([assembled["TunnelLight"]])) < 9:
            raise AssertionError("Insufficient headroom under light")


def asset_previews(assembled, output, camera):
    heroes = []
    for name,root in assembled.items():
        visibility(root,True)
        points = bounds([root])
        hero = (.65,-1.9,.48)
        if name.endswith("Light"):
            hero = (1,-.85,-.66)
        elif name == "HallTruss":
            hero = (1,-.64,.48)
        elif name == "TunnelFan":
            hero = (.93,-1.45,-.48)
        stem = PREFIX+name
        hero_path = output/(stem+"_hero.png")
        render(hero_path,camera,points,hero,(540,410),perspective=True)
        heroes.append(hero_path)
        front,side = (0,-1,0),(1,0,0)
        paths = [output/(stem+"_"+view+".png") for view in ("front","side","top")]
        for path,direction in zip(paths,(front,side,(0,0,1)),strict=True):
            render(path,camera,points,direction,(330,280),padding=1.13)
        contact_sheet(paths,output/(stem+"_orthos.png"),3)
        for path in paths:
            path.unlink()
        visibility(root,False)
    contact_sheet(heroes,output/"contact_sheet.png", min(4,len(heroes)))


def lineup(assembled, output, camera, mats):
    # (X, Y, Z, yaw) in one orthographic view, with long modules across the page.
    poses = {
        "TunnelPortal": (-19,10,0,0), "TunnelRib": (20,10,0,0),
        "HallColumn": (40,10,0,0), "HallBillboard": (-30,-5,11,0),
        "HallTruss": (-19,-5,4,-pi/2), "HallLight": (8,-5,3,-pi/2),
        "TunnelFan": (25,-5,2.3,0), "TunnelLight": (30,-5,2,-pi/2),
    }
    scale = empty("Scale")
    box("Car", (0,-11,.6), (4.3,1.9,1.2), mats["orange"],scale,.22)
    for name,root in assembled.items():
        x,y,z,yaw = poses[name]
        root.location = (x,y,z)
        root.rotation_euler.z = yaw
        visibility(root,True)
    render(output/"kit_lineup.png",camera,bounds([*assembled.values(),scale]),
           (.08,-1,.41),(1920,900))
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


def tunnel_preview(assembled, output, camera, mats):
    root = empty("Tunnel_QA")
    bpy.context.view_layer.update()
    rib = assembled["TunnelRib"]
    mount = find_socket(rib,"Crown").matrix_local
    for y in (0,12,24):
        pose = Matrix.Translation(Vector((0,y,0)))
        instance_geometry(rib,root,pose)
        instance_geometry(assembled["TunnelLight"],root,pose @ mount)
    box("Road", (0,13,-.05), (16,36,.1), mats["charcoal"],root)
    for s,_ in SIDES:
        box("Shoulder", (10.5*s,13,-.05), (5,36,.1), mats["mesh"],root)
        box("Edge", (7.9*s,13,.005), (.15,36,.01), mats["ivory"],root)
    render(output/"tunnel_qa.png",camera,bounds([root]),(.16,-1,.15),
           (1440,760),perspective=True,padding=1.06)


def make_previews(assembled, output, engine, mats):
    for root in assembled.values():
        visibility(root,False)
    preview_objects_before = set(bpy.context.scene.objects)
    try:
        floor, cam = studio(engine)
        floor.hide_render = True
        asset_previews(assembled,output,cam)
        floor.hide_render = False
        lineup(assembled,output,cam,mats)
        if {"TunnelRib","TunnelLight"} <= assembled.keys():
            tunnel_preview(assembled,output,cam,mats)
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
        parser.add_argument("--only",help="Comma-separated asset names, with or without RR_ENC_.")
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
                # Blender names are scene-wide. Give each exported display its exact name.
                for obj in root.children:
                    if obj.name.startswith("Sign_Face."):
                        bpy.data.objects["Sign_Face"].name = "Exported_Display"
                        obj.name = "Sign_Face"
                export_fbx(root,path)
        if args.render:
            engine = "BLENDER_EEVEE" if args.engine=="eevee" else "BLENDER_WORKBENCH"
            try:
                make_previews(assembled,out,engine,mats)
            except RuntimeError:
                if args.engine=="workbench":
                    raise
                traceback.print_exc()
                print("Eevee failed. Retrying previews with Workbench.",flush=True)
                make_previews(assembled,out,"BLENDER_WORKBENCH",mats)
        done.write_text("ok\n",encoding="utf-8")
    except Exception:
        error.write_text(traceback.format_exc(),encoding="utf-8")
        raise


if __name__ == "__main__":
    main()
