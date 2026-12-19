"""Build Titan offroad assets in Blender. Pass options after --."""
import argparse
from math import pi, sin, cos, tan, radians
from pathlib import Path
from random import Random
import sys
import traceback

import bpy
import bmesh
from mathutils import Vector, noise

sys.path.insert(0, str(Path(__file__).resolve().parent))
import rr_trackside_common as c
from rr_trackside_kit import Asset as TrackAsset, ArgumentParser, visibility

PREFIX = "RR_OFR_"
SIDES = (-1, 1)
Y = (0, 1, 0)


def palette():
    mats = c.palette()
    for key, color, rough in (
        ("Rock", "766E65", .89), ("RockLight", "BFBDB5", .78),
        ("IceSlab", "99ADBC", .53),
        ("Dirt", "826C59", .96), ("Slush", "514941", .32),
        ("Methane", "635442", .16), ("Bale", "AB916C", .97),
        ("Strap", "393637", .76), ("Tape", "EDAA35", .55),
        ("Composite", "D7CCB5", .71), ("Marker_Face", "FFB22D", .36)
    ):
        mats[key] = c.material("MAT_RR_OFR_" + key, color, rough)
    # Fine relief for the studio only. Unity replaces these slots by name.
    for key, scale, strength in (("Bale",72,.52),("Rock",16,.44),("RockLight",19,.36),("IceSlab",22,.23),
                                 ("Dirt",45,.49),("Slush",14,.32),("Methane",5,.13)):
        tree = mats[key].node_tree
        coords = tree.nodes.new("ShaderNodeTexCoord")
        texture = tree.nodes.new("ShaderNodeTexNoise")
        texture.inputs["Scale"].default_value = scale
        texture.inputs["Detail"].default_value = 4
        bump = tree.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = strength
        bump.inputs["Distance"].default_value = .024
        tree.links.new(coords.outputs["Object"],texture.inputs["Vector"])
        tree.links.new(texture.outputs["Fac"],bump.inputs["Height"])
        tree.links.new(bump.outputs["Normal"],tree.nodes["Principled BSDF"].inputs["Normal"])
    return mats


class Asset(TrackAsset):
    def __init__(self, name, materials):
        self.root = c.empty(PREFIX + name)
        self.materials = materials
        self.rng = Random(name)

    def solid(self, name, rings, key=None):
        obj = c.loft(name, rings, self.materials.get(key), self.root)
        return obj if key else c.collision(obj, name)


def marker(a):
    base = [a.box("Flange",(0,0,-.025),(.56,.39,.13),cut=.05),
            a.cylinder("Axle",(0,0,.12),.073,.43,"mesh",(1,0,0))]
    base += a.bolt_pattern((0,0,.052),[(x,y,0) for x in (-.21,.21)
                                        for y in (-.12,.12)],.024,.03)
    for x in (-.18,.18):
        base.append(a.box("Ear",(x,0,.1),(.05,.19,.18),cut=.02))
    c.join("Base",base)
    # All moving geometry authored in axle space.
    post = a.taper("Post",[(0,0,0,.26,.115),(0,0,1.36,.31,.115),
                          (0,0,1.48,.25,.11)],"ivory",.028)
    post.location.z = .12
    parts = [a.cylinder("Bush",(0,0,0),.09,.30,"rubber",(1,0,0)),
             a.box("Boot",(0,0,.16),(.27,.13,.32),"rubber",.018),
             a.box("Bezel",(0,.052,1.405),(.206,.055,.113),cut=.02),
             a.box("Lamp",(0,.083,1.405),(.168,.034,.076),"amber",.014),
             c.plate("Face",post,(0,.059,1.08),(.248,.43),a.materials["Marker_Face"]),
             a.col_box("Post",(0,0,.74),(.3,.14,1.48))]
    for f in SIDES:
        parts.append(c.mesh("Boot_Diagonal",
            [(-.13,f*.059,.31),(.13,f*.059,.31),(.13,f*.059,.47),(-.13,f*.059,.36)],
            [(0,1,2,3) if f<0 else (3,2,1,0)],(a.materials["rubber"],),
            parent=post,closed=False))
    for x in (-.105,.105):
        for z in (.81,1.32):
            parts.append(a.cylinder("Rivet",(x,.06,z),.011,.012,"mesh",Y,6))
    for obj in parts:
        obj.parent = post


def weather(obj, frost):
    """Bake the smoothing split into mesh edges (also used by FBX)."""
    data = obj.data
    data.materials.append(frost)
    bm = bmesh.new()
    bm.from_mesh(data)
    bm.normal_update()
    for face in bm.faces:
        face.smooth = True
        face.material_index = int(face.normal.z > .6)
    for edge in bm.edges:
        edge.smooth = edge.is_manifold and edge.calc_face_angle() < radians(35)
    bm.to_mesh(data)
    bm.free()
    data.update()


def relief(p):
    # Broad erosion, bedding grain and narrow seams between fracture cells.
    distances, _ = noise.voronoi(p*1.45)
    seam = max(0,1-9*(distances[1]-distances[0]))
    return (.042*noise.fractal(p,.95,2,3) + .009*noise.fractal(p*5,1,2,2)
            - .018*seam)


def simplify(obj, target):
    mod = obj.modifiers.new("Fracture reduction","DECIMATE")
    mod.ratio = min(1, target / len(obj.data.polygons))
    mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def hull(a, obj, name):
    # Inscribed support samples keep Unity convex cooking inexpensive.
    points = [v.co.copy() for v in obj.data.vertices]
    bm = bmesh.new()
    used = set()
    for i in range(10):
        for z in (-2,-.36,.38,2):
            d = Vector((cos(i*pi/5),sin(i*pi/5),z))
            p = max(points,key=d.dot)
            if tuple(p) not in used:
                used.add(tuple(p))
                bm.verts.new(p)
    bmesh.ops.convex_hull(bm,input=list(bm.verts))
    bm.verts.index_update()
    proxy = c.mesh(name,[tuple(v.co) for v in bm.verts],
        [tuple(v.index for v in face.verts) for face in bm.faces],parent=a.root)
    bm.free()
    proxy.location = obj.location
    c.collision(proxy,name)


def stone(a, name, xy, size, target, key="Rock", embed=.25, tilt=0, rounded=False):
    rng = a.rng
    bm = bmesh.new()
    level = 5 if target>900 else 4
    bmesh.ops.create_icosphere(bm,subdivisions=level,radius=1)
    offset = Vector([rng.uniform(-20,20) for _ in range(3)])
    # Opposed side cuts and two shallow dipping caps. Vary the strike per stone.
    strike = rng.uniform(0,2*pi)
    planes = []
    for i in range(8):
        angle = strike + i*pi/4 + rng.uniform(-.21,.21)
        normal = Vector((cos(angle),sin(angle),rng.uniform(-.36,.5))).normalized()
        planes.append((normal,rng.uniform(.68,.97)))
    slab = key=="IceSlab"
    for sign in SIDES:
        normal = Vector((rng.uniform(-.17,.17),rng.uniform(-.13,.13),sign)).normalized()
        planes.append((normal,.47 if slab else rng.uniform(.68,.85)))
    pitch = rng.uniform(.32,.48)
    for v in bm.verts:
        p = v.co.copy()
        if not rounded:
            p *= sum(abs(t)**3.3 for t in p)**(-1/3.3)
        for normal,limit in planes:
            excess = normal.dot(p)-(max(.93,limit) if rounded else limit)
            if excess>0:
                p -= normal*excess
        if not rounded:
            # Soft staircase with a narrow recessed band under each shelf.
            phase = ((p.z+.055*p.y)/pitch)%1
            u = max(0,min(1,(phase-.32)/.36))
            weight = max(0,min(1,(.78-abs(p.z))*4))
            p.z += weight*pitch*(u*u*(3-2*u)-phase)*(.31 if slab else .64)
            undercut = weight*.061*max(0,1-abs(phase-.39)*6)
            p.x *= 1-undercut
            p.y *= 1-undercut
        q = p+offset
        p += p.normalized()*relief(q)*(.35 if rounded else .8)
        p.z += tilt*p.x
        v.co = p
    data = bpy.data.meshes.new(name)
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name,data)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = a.root
    data.materials.append(a.materials[key])
    simplify(obj,target)
    verts = obj.data.vertices
    for axis,span in enumerate((size[0],size[1],size[2]+embed)):
        lo = min(v.co[axis] for v in verts)
        hi = max(v.co[axis] for v in verts)
        for v in verts:
            v.co[axis] = (v.co[axis]-lo)*span/(hi-lo) - (embed if axis==2 else span/2)
    obj.data.update()
    weather(obj,a.materials["RockLight"])
    obj.location = (*xy,0)
    return obj


def rocks(a, length):
    if not length:
        for i,d in enumerate((2,1.27,.82,.61,.55,.4,.32,.28,.24,.2)):
            t = i*2.4
            r = 0 if not i else 1.8+.13*(i%4)
            obj = stone(a,f"Fragment_{i:02}",(r*cos(t),r*sin(t)),
                        (d,.77*d,.55*d),1120 if d>=.6 else 195,embed=min(.23,.3*d))
            if d>=.6:
                hull(a,obj,f"Fragment_{i:02}")
    elif length <= 5:
        obj = stone(a,"Bedrock",(0,0),(length,.8*length,.61*length),2420,
                    embed=min(.5,.2*length),tilt=.23)
        hull(a,obj,"Boulder")
    else:
        high = 8 if length==15 else 2.45
        for i,(x,y,w,d,h) in enumerate(((-.30,0,.40,.34,.33),(-.09,.04,.39,.42,.58),
                                       (.17,.05,.39,.40,1),(.37,-.03,.26,.32,.57),
                                       (.06,-.15,.42,.22,.41))):
            obj = stone(a,"Spur",(x*length,y*length),(w*length,d*length,h*high),
                        1560,embed=.5,tilt=.23)
            hull(a,obj,f"Spur_{i}")


def ramp_masonry(a,profile,half):
    end,rise = profile[-1]
    def ceiling(y):
        for (u,h),(v,k) in zip(profile,profile[1:]):
            if y<=v:
                return h+(k-h)*(y-u)/(v-u)-.125
        return rise-.125

    rows = round((rise-.14)/.43)
    pitch = (rise-.14)/rows
    for row in range(rows):
        bottom = row*pitch+.009
        top = (row+1)*pitch-.009
        # Alternating bond and recessed joints across the launch face.
        cuts = [-half]+[i+.5*(row%2) for i in range(-4,4)
                        if -half<i+.5*(row%2)<half]+[half]
        for j,(l,r) in enumerate(zip(cuts,cuts[1:])):
            a.box("Back_Panel",((l+r)/2,end-.054,(bottom+top)/2),
                  (r-l-.023,.17,top-bottom),"Composite" if j%4==1 else "IceSlab",.026)
        for s in SIDES:
            # Clip the upper course against the underside of the actual profile.
            for i in range(int(end)+1):
                start = i-.5*(row%2)+.012
                stop = min(end-.04,start+.976)
                if start>=stop or ceiling(stop)<bottom+.035:
                    continue
                if ceiling(start)<bottom+.035:
                    lo,hi = start,stop
                    for _ in range(12):
                        mid = (lo+hi)/2
                        if ceiling(mid)<bottom+.035:
                            lo = mid
                        else:
                            hi = mid
                    start = hi
                outer = half+a.rng.uniform(.085,.112)
                def course(y,bevel):
                    z = min(top,ceiling(y))
                    return [(s*x,y,h) for x,h in (
                        (half-.065,bottom),(outer-bevel-.014,bottom),
                        (outer-bevel,bottom+.012),(outer-bevel,z-.012),
                        (outer-bevel-.014,z),(half-.065,z))]
                cut = min(.024,(stop-start)/4)
                a.solid("Retainer",[course(start,.024),course(start+cut,0),
                                    course(stop-cut,0),course(stop,.024)],
                        "Composite" if (i+row)%4==0 else "IceSlab")
    for s in SIDES:
        x = s*(half+.061)
        for y in (end*.5,end*.76,end-.13):
            h = ceiling(y)
            a.box("Stanchion",(x,y,h/2),(.16,.125,h),cut=.018)
            a.box("Band",(x,y,h-.088),(.17,.129,.07),"orange")
        for (y,z),(u,h) in zip(profile,profile[1:]):
            if h>.08:
                a.beam("Ramp_Stringer",(x,y,z-.083),(x,u,h-.083),(.139,.105))
    # The edge steel terminates just below the dirt, leaving the corridor clear.
    a.box("Lip_Channel",(0,end+.018,rise-.086),(2*half+.26,.054,.16),cut=.012)
    for x in (-3.84,-2,0,2,3.84):
        a.box("Rear_Frame",(x,end+.035,(rise-.16)/2),(.112,.082,rise-.16))


def road(a, width, profile, landing=False):
    half = width/2
    def section(x, y, z, bottom):
        return [(-x,y,z),(x,y,z),(x,y,bottom),(-x,y,bottom)]
    rings = [section(half,y,z,z-.11) for y,z in profile]
    a.solid("Drive_Top",rings,"Dirt")
    a.solid("Drive",rings).data.materials.append(a.materials["Dirt"])
    if not landing:
        body = [section(half,y,z-.11,-.27) for y,z in profile]
        a.solid("Core",body,"charcoal")
        a.solid("Body",body)
        y,z = profile[-1]
        c.socket(a.root,"Lip",(0,y,z))
        ramp_masonry(a,profile,half)
        return
    for s in SIDES:
        x = s*(half-.055)
        for i,((y,z),(u,h)) in enumerate(zip(profile,profile[1:])):
            def panel(t,k):
                bottom = k-.42
                return [(x+dx,t,b) for dx,b in ((-.07,bottom),(.07,bottom),
                                                 (.07,k-.12),(-.07,k-.12))]
            a.solid("Retainer",[panel(y+.004,z),panel(u-.004,h)],
                    "Composite")
            if i%4==0 and z>.55:
                a.box("Stanchion",(x,y,(z-.13)/2),(.18,.14,z-.13),cut=.02)
                a.box("Band",(x,y,z-.25),(.19,.15,.09),"orange")
                if landing:
                    a.box("Foot",(x,y,.08),(.45,.45,.16),"IceSlab",.05)
                    a.beam("Knee",(x,y,.2),(x,u,h-.3),(.12,.12))


def ramp(a, large):
    length,h,angle = (10,2.679,15) if large else (6,1.058,10)
    slope = tan(radians(angle))
    # Ease in over the first 18%, recover the height deficit across
    # the middle with a low sine-squared slope bump, then hold the lip.
    run = .9*length
    def height(t):
        ease = .2
        if t < ease:
            return run*slope*t*t/(2*ease)
        u = (t-ease)/(1-ease)
        extra = h-length*slope+run*slope*ease/2
        return run*slope*(t-ease/2)+extra*(u-sin(2*pi*u)/(2*pi))
    road(a,8,[(run*i/32,height(i/32)) for i in range(33)]+[(length,h)])


def bales(a, kind):
    curved = kind=="Curve30"
    radius = 3.6/(pi/6)
    def point(t,x,z):
        if curved:
            return radius-(radius-x)*cos(t/radius),(radius-x)*sin(t/radius),z
        return x,t,z
    c.socket(a.root,"Start",(0,0,0))
    c.socket(a.root,"End",point(3.6,0,0),(.5,cos(pi/6),0) if curved else Y)
    for i in range(7 if kind=="Stack" else 3):
        mid = 1.37 if i==6 else .6+1.2*(i%3)
        z = .38+.76*(i//3)
        def ring(t,r):
            # Four quarter-round corners with a crowned midpoint on each side.
            result = []
            for j in range(4):
                theta = j*pi/2
                for x,h in ((r,0),(r-.011,r-.084),(r-.03,r-.03),(r-.084,r-.011)):
                    result.append(point(mid+t,x*cos(theta)-h*sin(theta),
                                        z+x*sin(theta)+h*cos(theta)))
            return result
        stations = [(-.6,.292),(-.585,.332),(-.55,.358),(-.49,.37),
                    (-.39,.343),(-.28,.365),(0,.38),(.28,.365),
                    (.39,.343),(.49,.37),(.55,.358),(.585,.332),(.6,.292)]
        fibre = a.solid("Fibre",[ring(t,r) for t,r in stations],"Bale")
        for face in fibre.data.polygons:
            face.use_smooth = len(face.vertices)==4
        for side in SIDES:
            # Tapered broken strands hug the rounded sides and top.
            for j in range(10):
                h = -.261+j*.057+a.rng.uniform(-.013,.013)
                start = a.rng.uniform(-.33,-.15)
                stop = a.rng.uniform(.13,.33)
                verts = []
                for k in range(4):
                    t = start+(stop-start)*k/3
                    radius = .38-.054*abs(t)-.011*abs(h)/.296
                    level = h+a.rng.uniform(-.009,.009)
                    for dh,dr in ((-.008,-.003),(0,min(.007,.38-radius)),(.008,-.003)):
                        x,b = side*(radius+dr),level+dh
                        if j%3==0:
                            x,b = b,abs(x)
                        verts.append(point(mid+t,x,z+b))
                faces = [(k,k+3,k+4,k+1) for k in (0,1,3,4,6,7)]
                if j%3==0 or side<0:
                    faces = [f[::-1] for f in faces]
                c.mesh("Fibre_Ridge",verts,faces,(a.materials["Bale"],),
                       parent=a.root,closed=False)
        for s in SIDES:
            a.solid("Webbing",[ring(.39*s+t,.366) for t in (-.046,.046)],"Strap")
        yaw = -mid/radius if curved else 0
        a.cylinder("Reflector",point(mid+.39,.36,z+.217),.035,.019,"amber",
                   (cos(yaw),sin(yaw),0),8)
        a.col_box("Bales" if not i else f"Bales_{i}",point(mid,0,z),
                  (.75,1.2,.76)).rotation_euler.z = yaw


def gate(a,start):
    for s in SIDES:
        x = s*9
        a.col_box("Leg_"+("L" if s<0 else "R"),(x,0,4.35),(1,1.36,8.7))
        a.box("Plinth",(x,0,.13),(1,1.65,.26),cut=.09)
        a.taper("Pylon",[(x,0,.26,1,1.3),(x,0,7.6,.81,1.04),
                         (x,0,8.82,1,1.35)],"ivory",.12)
        for f in SIDES:
            a.beam("Raker",(x,f*.32,2.43),(x+1.55*s,1.4*f,.12),(.18,.18))
            a.box("Anchor",(x+1.55*s,1.4*f,.1),(.68,.6,.2),cut=.06)
            a.box("Shin",(x,f*.62,1.1),(.75,.1,1.65),cut=.04)
            for z in (2.3,2.8,5.8):
                for k in SIDES:
                    a.beam("Chevron",(x,f*(.67-.018*z),z+.27),
                           (x+k*.34,f*(.67-.018*z),z),(.105,.16),"orange")
            a.beam("Shoulder",(x,f*.53,7.68),(s*7.5,f*.53,8.78),(.36,.34),"ivory")
            a.beam("Accent",(x,f*.72,7.68),(s*7.5,f*.72,8.78),(.07,.11),"orange")
        a.box("Cap",(x,0,8.85),(1.1,1.37,.25),cut=.1)
        a.cylinder("Whip",(x+s*.31,0,9.62),.035,1.3)
        a.cylinder("Beacon",(x,0,9.18),.14,.44,"amber")
    for y in (-.45,.45):
        for z in (7.61,8.78):
            a.box("Chord",(0,y,z),(18,.21,.22))
        for i in range(24):
            x = -9+.75*i
            a.beam("Truss",(x,y,7.61+1.17*(i%2)),(x+.75,y,8.78-1.17*(i%2)),(.14,.14))
    for i in range(13):
        a.box("Tie",(-9+1.5*i,0,8.78),(.14,.93,.14))
    w = 7.6 if start else 4.7
    z = 8.96 if start else 8.33
    a.box("Display_Case",(0,0,z),(w,1.52,1.64),"ivory",.14)
    a.box("Gasket",(0,-.76,z),(w-.19,.16,1.49),cut=.05)
    c.plate("Display_Face",a.root,(0,-.842,z),(w-.42,1.25),a.materials["blank"],-1)
    for s in SIDES:
        a.box("ID",(s*(w/2-.67),0,z+.875),(.77,.45,.12),"cyan",.05)
    if start:
        a.box("Signal_Bar",(0,-.65,7.855),(3.95,.6,.69),cut=.12)
        for i in range(5):
            x = (i-2)*.755
            a.cylinder("Rim",(x,-.95,7.85),.315,.13,"mesh",Y,20)
            a.cylinder(f"Lamp_{i}",(x,-1.03,7.85),.246,.06,"amber",Y,20)


def bank(a):
    rings = []
    for i in range(49):
        y = i/8
        weight = sin(pi*i/48)
        ring = [(-1.5,y,-.36)]
        for j in range(27):
            t = j/26
            x = 3*t-1.5
            p = Vector((x*1.4,y*.87,.3))
            u = t+weight*.055*sin(2.4*y+2*t)*sin(pi*t)
            z = 1.29*(1-u**1.45)-.09*u
            phase = (z/.37)%1
            step = min(1,max(0,(phase-.3)/.4))
            z += .18*(step*step*(3-2*step)-phase)+weight*relief(p)*2
            ring.append((x,y,z))
        rings.append(ring+[(1.5,y,-.36)])
    weather(a.solid("Cutbank",rings,"Rock"),a.materials["RockLight"])
    a.solid("Bank",[[(x,y,z) for x,z in ((-1.5,-.32),(1.45,-.32),(1.45,0),
                                          (-.85,1.19),(-1.5,1.19))] for y in (0,6)])
    for i in range(9):
        d = a.rng.uniform(.52,1.31)
        y = d/2+(6-d)*i/8
        x = a.rng.uniform(.42,1.12)
        stone(a,"Shelf",(x,y),(d*.95,d,.91-.5*x+a.rng.uniform(0,.14)),
              330,"IceSlab" if i in (1,5,6) else "Rock",tilt=-.51)
    c.socket(a.root,"Start",(0,0,0))
    c.socket(a.root,"End",(0,6,0))


def floes(rng):
    """Clip each plate to the perpendicular bisectors of nearby nuclei."""
    seeds = []
    for _ in range(350):
        x,y = rng.uniform(-7.8,7.8),rng.uniform(-9.8,9.8)
        if all((x-u)**2+(y-v)**2>.91 for u,v in seeds):
            seeds.append((x,y))
        if len(seeds)==106:
            break
    for x,y in seeds:
        poly = [(-8,-10),(8,-10),(8,10),(-8,10)]
        for u,v in seeds:
            if (u,v)==(x,y):
                continue
            dx,dy = u-x,v-y
            def signed(p):
                return (p[0]-(x+u)/2)*dx+(p[1]-(y+v)/2)*dy
            clipped = []
            for a,b in zip(poly,poly[1:]+poly[:1]):
                da,db = signed(a),signed(b)
                if da<=0:
                    clipped.append(a)
                if (da<0<db) or (db<0<da):
                    t = da/(da-db)
                    clipped.append((a[0]+t*(b[0]-a[0]),a[1]+t*(b[1]-a[1])))
            poly = clipped
        yield x,y,poly


def bed(a):
    def depth(y):
        return -.3*(1+cos(y*pi/10))
    rings = []
    for i in range(81):
        y = i/4-10
        z = depth(y)
        rings.append([(-8,y,z),(8,y,z),(8,y,z-.23),(-8,y,z-.23)])
    a.solid("Drive",rings).data.materials.append(a.materials["Slush"])
    a.solid("Drive_Bed",rings,"Slush")
    for x,y,poly in floes(a.rng):
        inset = a.rng.uniform(.85,.97)
        tilt_x,tilt_y = (a.rng.uniform(-.032,.032) for _ in range(2))
        lift = a.rng.uniform(.021,.063)
        rings = []
        for scale,dz in ((inset,-.15),(inset,-.022),(inset*.94,0)):
            ring = []
            for u,v in poly:
                dx,dy = (u-x)*scale,(v-y)*scale
                fade = min(1,(10-abs(y+dy))*1.4)
                z = depth(y+dy)+fade*(lift+tilt_x*dx+tilt_y*dy)
                ring.append((x+dx,y+dy,z+dz))
            rings.append(ring)
        a.solid("Heave",rings,"IceSlab")


def depth_post(a):
    a.cylinder("Pole",(0,0,.73),.076,1.96)
    for i in range(10):
        a.cylinder("Gauge",(0,0,.15+i*.14),.081,.14,"ivory" if i%2 else "orange")
    a.box("Guard",(0,0,1.61),(.235,.2,.38),cut=.04)
    for s in SIDES:
        a.box("Lens",(0,s*.1,1.61),(.15,.04,.28),"amber")


def liquid(a):
    verts = [(18*(x/8-.5),22*(y/8-.5),0) for y in range(9) for x in range(9)]
    faces = [(i,i+1,i+10,i+9) for i in range(72) if i%9!=8]
    obj = c.mesh("Flow",verts,faces,(a.materials["Methane"],),parent=a.root,closed=False)
    uv = obj.data.uv_layers.new(name="UVMap")
    for loop in obj.data.loops:
        i = loop.vertex_index
        uv.data[loop.index].uv = (i%9/8,i//9/8)


def bridge(a):
    a.box("Walkway",(0,0,1.11),(1.2,20,.18),"mesh")
    a.col_box("Deck",(0,0,1.11),(1.2,20,.18))
    for s in SIDES:
        x = s*.56
        for y in (-8,8):
            a.box("Pile",(x,y,.47),(.24,.24,1.46),cut=.03)
        for z in (.56,1.04,1.68,2.18):
            a.box("Rail",(x,0,z),(.08,20,.08),"ivory" if z>1.2 else "charcoal")
        for i in range(11):
            y = -9.95+i*1.99
            a.box("Upright",(x,y,1.39),(.085,.09,1.67),"ivory")
            a.box("Band",(x,y,2.05),(.095,.1,.12),"orange")
            if i<10:
                a.beam("Web",(x,y,.56),(x,y+1.99,1.04),(.07,.07))


def stake(a):
    a.taper("Spike",[(0,0,-.3,.01,.01),(0,0,-.17,.08,.08),(0,0,.49,.08,.08)],cut=.014)
    a.cylinder("Stem",(0,0,.72),.045,.48,"ivory")
    a.cylinder("Cap",(0,0,.96),.05,.08,"amber")
    for s in SIDES:
        a.box("Clip",(s*.033,0,.8),(.05,.12,.14),cut=.01)
    c.socket(a.root,"Tape",(0,0,.8))


def tape(a,kind):
    rings = []
    for i in range(61):
        t = i/60
        wave = sin(8*pi*t)*sin(pi*t) if kind=="Flutter" else 0
        z = 0 if kind=="Taut" else -.48*t*(1-t)
        rings.append([(.085*wave+dx+h*sin(wave),3*t+h*sin(pi*t),z+h*cos(wave))
                      for dx,h in ((-.001,-.04),(.001,-.04),(.001,.04),(-.001,.04))])
    obj = a.solid("Ribbon",rings,"Tape")
    obj.data.materials.append(a.materials["ivory"])
    for face in obj.data.polygons:
        face.material_index = int(face.center.y*5)%2
    c.path_sockets(a.root,False)


def cliff(a, height):
    width = {6:16,12:20,20:24}[height]
    # Continuous stepped courses, interrupted only by widely spaced joints.
    layers = {6:3,12:5,20:8}[height]
    spacing = height/layers
    boundaries = [0]+[j*spacing+a.rng.uniform(-.19,.19)
                       for j in range(1,layers)]+[height]
    offsets = [a.rng.uniform(.13,.26)*(-1)**j for j in range(layers)]
    joints = []
    cursor = -width/2+a.rng.uniform(2.4,4)
    while cursor<width/2-1:
        joints.append((cursor,a.rng.uniform(-.028,.028)))
        cursor += a.rng.uniform(3.5,5.6)
    # Sample extra columns inside cracks, then reduce the quiet spans.
    xs = {width*(i/96-.5) for i in range(97)}
    for joint,_ in joints:
        xs.update(joint+t for t in (-.24,-.1,0,.1,.24))
    rings = []
    for x in sorted(xs):
        blend = min(1,(width/2-abs(x))*1.5)
        top = height-blend*(.17+.11*sin(x*1.3)+.10*abs(sin(x*2.8)))
        def face(z,course):
            cut = max(max(0,1-abs(x-j-slope*z-.075*sin(z*1.7))/.245)
                      for j,slope in joints)
            p = Vector((.52*x,.31*course,.73*z))
            variation = .1*sin(.77*x+course)+relief(p)*1.55+.42*cut
            return max(-.40,min(.72,offsets[course]+blend*variation))
        toe = min(2.7,height*.21)
        ring = [(x,-toe,-1),(x,-toe,0)]
        for k in range(layers):
            low = boundaries[k]
            high = boundaries[k+1] if k<layers-1 else top-.61
            for t in (.035,.16,.55,.88,.975):
                z = low+(high-low)*t
                z += blend*(.064*sin(x*.82+z*.32)+.023*sin(x*2.7))*min(1,z*4)
                y = face(z,k)-toe*max(0,1-z/(toe*.81))**1.38
                ring.append((x,y,z))
        shoulder = face(top-.54,layers-1)
        for j in range(1,6):
            theta = j*pi/10
            ring.append((x,shoulder+.66*(1-cos(theta)),top-.54+.54*sin(theta)))
        for j in range(1,6):
            u = j/5
            ring.append((x,(shoulder+.66)*(1-u)+4*u,
                         top-.12*blend*abs(sin(x*2.6+j))))
        for j in range(1,9):
            z = top-(top+1)*j/8
            ring.append((x,4+blend*(.19*sin(x*1.1+j)+relief(Vector((x,2,z)))),z))
        rings.append(ring)
    # Decimate whole columns with the lowest interpolation error. Unlike
    # unconstrained edge collapse this cannot change either mating boundary.
    while len(rings)>69:
        def error(i):
            left,mid,right = rings[i-1:i+2]
            t = (mid[0][0]-left[0][0])/(right[0][0]-left[0][0])
            return sum((v[1]-u[1]-t*(w[1]-u[1]))**2
                       for u,v,w in zip(left,mid,right))
        rings.pop(min(range(1,len(rings)-1),key=error))
    scarp = a.solid("Scarp",rings,"Rock")
    # Break the long wall into facets without splitting the edge loops.
    bm = bmesh.new()
    bm.from_mesh(scarp.data)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)==4],
                          quad_method="BEAUTY")
    bm.to_mesh(scarp.data)
    bm.free()
    scarp.data.update()
    weather(scarp,a.materials["RockLight"])
    a.col_box("Wall",(0,2.25,(height-2)/2),(width,2.72,height))
    for label,s in zip(("Left","Right"),SIDES):
        c.socket(a.root,label,(s*width/2,0,0))
    for i in range(22):
        d = a.rng.uniform(.52,1.85)
        stone(a,"Talus",((width-2)*(i/21-.5),-toe*(.7+.49*a.rng.random())),
              (d,.88*d,.72*d),154,embed=.22,tilt=.27)


def trim(a,cap):
    count = 6 if cap else 20
    for i in range(count):
        d = 2.6 if cap else a.rng.uniform(.55,1.75)
        x = (10-d)*(i/(count-1)-.5)
        y = a.rng.uniform(-.2,.2) if cap else a.rng.uniform(-1.4,.3)
        stone(a,"Ledge" if cap else "Scree",(x,y),(d,d*.82,d*.47),
              1540 if cap else 490,embed=.28,tilt=.24)


def platform(a,bays):
    w = bays*3
    a.box("Deck",(w/2,1.5,3.38),(w,3,.24),"mesh")
    a.col_box("Deck",(w/2,1.5,3.38),(w,3,.24))
    for j in range(1,w*4):
        a.box("Grip",(j/4,1.5,3.502),(.022,2.86,.005))
    for f,y in enumerate((.06,2.94)):
        a.box("Fascia",(w/2,y,3.39),(w,.15,.2),"ivory")
        a.box("Kick",(w/2,y,3.59),(w,.09,.18),"orange")
        for z in (4.06,4.62):
            a.box("Rail",(w/2,y,z),(w,.075,.075),"ivory")
        a.col_box(f"Rail_{f}",(w/2,y,4.08),(w,.08,1.16))
        for i in range(bays+1):
            x = .07+(w-.14)*i/bays
            a.box("Shoe",(x,y,.045),(.42,.42,.09),cut=.05)
            a.box("Leg",(x,y,1.7),(.15,.15,3.4))
            a.col_box(f"Leg_{f}_{i}",(x,y,1.7),(.15,.15,3.4))
            a.box("Rail_Post",(x,y,4.04),(.09,.09,1.22),"ivory")
            a.box("Coupler",(x,y,3.31),(.24,.23,.31),cut=.025)
            if i<bays:
                for s in SIDES:
                    a.beam("Cross",(x,y+s*.04,1.76+s*1.39),
                           (x+3-.14/bays,y+s*.04,1.76-s*1.39),(.085,.075))
    for x,y,length in ((.05,1.5,2.9),(w-.05,.85,1.6)):
        for z in (4.06,4.62):
            a.box("Return",(x,y,z),(.07,length,.07),"ivory")
        a.col_box("Rail_End" if x<1 else "Rail_Short",(x,y,4.08),(.08,length,1.16))
    for i in range(w):
        c.socket(a.root,f"Spectator_{i:02}",(i+.5,.84,3.5),(0,-1,0))
    # Stair climbs in +Y to the side landing.
    a.box("Landing",(w+.6,2.35,3.39),(1.2,1.3,.22),"mesh")
    a.col_box("Landing",(w+.6,2.35,3.39),(1.2,1.3,.22))
    for i in range(20):
        y,z = -3.3+.25*(i+.5),.175*(i+1)
        a.box("Step",(w+.6,y,z-.047),(1.2,.25,.094),"mesh")
        a.box("Nose",(w+.6,y-.12,z-.026),(1.18,.024,.052),"orange")
    for x in (w,w+1.16):
        a.beam("Stringer",(x,-3.3,0),(x,1.7,3.39),(.13,.16))
        a.solid("Rail_Stair" if x==w else "Rail_Stair_Outer",
                [[(u,-3.3,.09),(u,-3.3,1.12),(u,1.7,4.62),(u,1.7,3.5)]
                 for u in (x-.032,x+.032)])
        a.beam("Handrail",(x,-3.3,1.12),(x,1.7,4.62),(.065,.065),"ivory")
        for j in range(5):
            a.box("Baluster",(x,-3.3+1.25*j,.56+.875*j),(.064,.064,1.16),"ivory")
    a.box("Landing_Leg",(w+1.16,2.94,1.69),(.12,.12,3.38))
    a.col_box("Leg_Stair",(w+1.16,2.94,1.69),(.12,.12,3.38))
    a.box("Corner",(w+1.16,2.94,4.04),(.08,.08,1.22),"ivory")
    for name,x,y,dx,dy in (("Back",w+.6,2.94,1.2,.07),("Outer",w+1.16,2.32,.07,1.31)):
        a.box("Guard",(x,y,4.62),(dx,dy,.07),"ivory")
        a.col_box("Rail_"+name,(x,y,4.06),(dx,dy,1.12))
    a.solid("Stair",[[(x,-3.3,-.12),(x,-3.3,.09),(x,1.7,3.5),(x,1.7,3.29)]
                     for x in (w,w+1.2)])


def outpost(a,kind):
    hab = kind=="Hab"
    tube = kind=="Connector"
    length = 8 if hab else (3 if tube else 3.6)
    end = length/2
    w = 4 if hab else (2.55 if tube else 3.65)
    def frame(y,width,low,high):
        r = width/2
        return [(x,y,z) for x,z in ((-r+.33,low),(r-.33,low),(r,low+.33),
                (r,high-.33),(r-.33,high),(-r+.33,high),(-r,high-.33),(-r,low+.33))]
    high = 2.94 if tube else 3.33
    a.solid("Pressure_Hull",[frame(s*(end-.21),w-.24,.17,high) for s in SIDES],"ivory")
    a.col_box("Shell",(0,0,high/2),(w,length,high))
    for i in range(9 if tube else 5):
        y = (length-.64)*(i/(8 if tube else 4)-.5)
        a.solid("Hoop",[frame(y+t,w-.11,.13,high+.05) for t in (-.06,.06)],
                "charcoal" if tube or abs(y)>end-.4 else "Composite")
    for s in SIDES:
        c.socket(a.root,"End_"+("N" if s>0 else "S"),(0,s*end,0),(0,s,0))
        for side in SIDES:
            a.box("Dock_Rail",(side*1.11,s*(end-.056),1.55),(.18,.112,1.94),cut=.025)
        a.solid("Flange",[frame(s*(end-t),2.42,.23,2.88) for t in (.068,.24)],"charcoal")
        a.solid("Seal",[frame(s*(end-t),2.18,.33,2.76) for t in (.048,.081)],"mesh")
        a.box("Door" if kind=="Airlock" else "Hatch",(0,s*(end-.039),1.53),
              (1.52,.052,2.17),"ivory",.02)
        a.box("Port_Rim",(0,s*(end-.012),1.97),(.89,.016,.46),cut=.015)
        a.box("Viewport",(0,s*(end-.004),1.97),(.76,.008,.33),"glass")
        a.box("Latch",(.54,s*(end-.01),1.31),(.09,.02,.32),"orange")
        if tube:
            continue
        x = s*(w/2-.11)
        a.box("Stripe",(x,0,1),(.05,length-.52,.105),"orange")
        for f in SIDES:
            y = f*(end-.34)
            for z in (.23,3.27):
                a.box("Casting",(s*(w/2-.31),y,z),(.62,.61,.46),cut=.085)
                a.box("Lock",(x,y,z),(.23,.25,.14),"orange")
        for y in ((-1.9,0,1.9) if hab else (0,)):
            a.box("Window_Rim",(x,y,2.1),(.15,1.19,.71),cut=.063)
            a.box("Glass",(s*(w/2-.036),y,2.1),(.062,1.02,.54),"glass",.024)
    if hab:
        c.socket(a.root,"StackTop",(0,0,3.5))
        gear = c.empty("Roof_Equipment",parent=a.root)
        parts = [a.box("Radiator",(-.58,1.61,3.64),(1.45,2.22,.62),cut=.1),
                 a.box("Vent",(.7,-1.45,3.53),(1.2,1.25,.41),"Composite",.09),
                 a.cylinder("Aerial",(-1,-2.1,4.19),.036,1.75),
                 a.cylinder("Transmitter",(-1,-2.1,3.59),.22,.54),
                 a.cylinder("Locator",(-1,-2.1,3.99),.135,.29,"cyan")]
        for i in range(12):
            parts.append(a.box("Fin",(-.58,.67+.17*i,3.95),(1.31,.064,.12),"mesh"))
            parts.append(a.box("Louvre",(.7,-1.94+.09*i,3.74),(1,.04,.04)))
        for part in parts:
            part.parent = gear


def mast(a):
    a.taper("Plinth",[(0,0,0,3,3),(0,0,.25,3,3),(0,0,2.25,1.86,1.86)],"ivory",.31)
    a.col_box("Base",(0,0,1.12),(2.61,2.61,2.24))
    a.cylinder("Seat",(0,0,2.25),1.13,.26)
    def node(i,j):
        angle = 2*pi*i/3
        r = 1-.053*j
        return r*cos(angle),r*sin(angle),2.36+1.52*j
    for i in range(3):
        a.beam("Spar",node(i,0),node(i,12),(.11,.11))
        for j in range(12):
            a.beam("Web",node(i,j+j%2),node(i+1,j+1-j%2),(.074,.074),"mesh")
            a.beam("Tie",node(i,j),node(i+1,j),(.072,.072))
            if j%3==0:
                a.cylinder("Coupling",node(i,j),.102,.21,"orange")
        x,y,_ = node(i,0)
        anchor = (7*x,7*y,.14)
        a.box("Anchor",anchor,(.88,.88,.28),cut=.11)
        a.cylinder("Eye",(7*x,7*y,.35),.13,.26,"orange")
        a.beam("Guy",node(i,11),(7*x,7*y,.46),(.028,.028))
    head = c.empty("Head",(0,0,20.6),parent=a.root)
    m = a.materials
    c.cylinder("Bearing",(0,0,.14),.67,.32,m["charcoal"],head)
    rotor = c.empty("Rotor",(0,0,.3),parent=head)
    for z in (.08,1):
        c.cylinder("Cap",(0,0,z),.77,.16,m["ivory"],rotor,sides=24)
    c.cylinder("Drum",(0,0,.54),.66,.8,m["charcoal"],rotor,sides=24)
    for i in range(12):
        t = i*pi/6
        lens = c.box("Lens",(.665*cos(t),.665*sin(t),.54),(.084,.32,.69),
                     m["amber" if i//3%2 else "cyan"],rotor,.02)
        lens.rotation_euler.z = t


def berm(a,ice,curved):
    lean = tan(radians(12))
    def section(t,lo,hi,r,rough=False):
        profile = [(-r+.024,lo),(r-.024,lo),(r,lo+.026),(r,hi-.026),
                   (r-.024,hi),(-r+.024,hi),(-r,hi-.026),(-r,lo+.026)]
        points = []
        for x,z in profile:
            if rough and t not in (0,3):
                x += a.rng.uniform(-.017,.017)
            points.append(c.path_point(t,x+z*lean,z,curved))
        return points
    for row in range(3 if ice else 5):
        height = .4 if ice else .24
        cuts = ([0,.5,1.5,2.5,3] if row%2 else [0,1,2,3]) if ice else [0,3]
        for u,v in zip(cuts,cuts[1:]):
            if not ice:
                a.solid("Plank",[section(3*i/18,row*height,(row+1)*height,.35)
                                 for i in range(19)],"Composite")
                continue
            # Recess both broken ends, exposing individual staggered joints.
            start,stop = u+.009,v-.009
            rings = []
            for j in range(9):
                t = start+(stop-start)*j/8
                chip = a.rng.uniform(.036,.068) if j in (0,8) else 0
                lo = row*height+.006+chip*.47
                hi = (row+1)*height-.006-chip*.47
                profile = section(t,lo,hi,.382-chip,True)
                ring = []
                for k,p in enumerate(profile):
                    q = profile[(k+1)%len(profile)]
                    ring.append(p)
                    if k in (2,6):
                        for f in (.32,.67):
                            dx = a.rng.uniform(-.029,.029)
                            ring.append((p[0]+f*(q[0]-p[0])+dx,
                                         p[1]+f*(q[1]-p[1]),p[2]+f*(q[2]-p[2])))
                rings.append(ring)
            weather(a.solid("Block",rings,"IceSlab"),a.materials["RockLight"])
    for y in (.09,2.91):
        a.solid("Keeper",[section(y+t,0,1.2,.4) for t in (-.075,.075)],"charcoal")
        angle = y/c.RADIUS if curved else 0
        for z in (.15,.65,1.09):
            a.cylinder("Stud",c.path_point(y,-.4+z*lean,z,curved),.041,.03,
                       "orange" if z>1 else "mesh",(cos(angle),-sin(angle),-lean),8)
    a.solid("Berm",[section(i/4,0,1.2,.375 if ice else .35) for i in range(13)])
    c.path_sockets(a.root,curved)


def ice_field(a,length):
    n = {2:1,4:2,6:4,8:5}[length]
    d = length if n==1 else length/(1+.64*(n-1))
    for i in range(n):
        x = (i-(n-1)/2)*.64*d
        h = (.49 if n==1 else .6) if length<=4 else (1.37 if i==n//2 else a.rng.uniform(.61,1.16))
        obj = stone(a,"Thrust",(x,0 if n==1 else .23*(-1)**i),(d,.83*d,h),
                    1960//n,"IceSlab",.24,.62*(-1)**i)
        hull(a,obj,f"Ice_{i}")


def pebbles(a):
    for i,cm in enumerate((5,8,12,15,20,25,30,40)):
        d = cm/100
        stone(a,f"Pebble_{cm:02}",((i-3.5)*.6,0),
              (d,d*(.95 if i in (0,4) else .72),d*(.31 if i in (1,6) else .58)),
              194,"IceSlab" if i in (1,3,6) else "Rock",0,
              .42 if i in (2,3) else .04,i in (0,1,4))


def landing(a):
    # 14 m at 1:6 then a quadratic tangent blend to the flat runoff.
    road(a,12,[(y,2.5-y/6 if y<=14 else (16-y)**2/24)
               for y in (i*.5 for i in range(33))],True)
    for x in (-5.8,0,5.8):
        a.box("Pier",(x,.23,1.12),(.34,.45,2.24),cut=.06)
        a.box("Shoe",(x,.23,.12),(.74,.76,.24),"IceSlab",.07)
        a.beam("Girder",(x,.12,2.28),(x,14,-.05),(.26,.17))
    a.box("Header",(0,.19,2.16),(12,.38,.45),cut=.05)
    for i in range(28):
        a.box("Rib",(-5.67+i*.42,.017,2.16),(.1,.07,.38),"mesh")


BUILDERS = {
    "MarkerPost": marker,
    **{name:lambda a,d=d: rocks(a,d) for name,d in
       zip(("Boulder_1","Boulder_2_5","Boulder_5","Outcrop_8","Outcrop_15","Rubble"),
           (1,2.5,5,8,15,0))},
    "JumpRamp_S":lambda a:ramp(a,False),
    "JumpRamp_L":lambda a:ramp(a,True),
    **{"Bale_"+k:lambda a,k=k:bales(a,k) for k in ("Straight","Curve30","Stack")},
    "Gate_Checkpoint":lambda a:gate(a,False),
    "Gate_Start":lambda a:gate(a,True),
    "Ford_Bank":bank, "Ford_Bed":bed, "Ford_DepthPost":depth_post,
    "Ford_Liquid":liquid, "Ford_Footbridge":bridge,
    "TapeStake":stake,
    **{"Tape_"+k:lambda a,k=k:tape(a,k) for k in ("Taut","Sag","Flutter")},
    **{f"Cliff_{h}":lambda a,h=h:cliff(a,h) for h in (6,12,20)},
    "Cliff_Cap":lambda a:trim(a,True), "Cliff_Toe":lambda a:trim(a,False),
    "Platform_S":lambda a:platform(a,2), "Platform_L":lambda a:platform(a,4),
    **{"Outpost_"+k:lambda a,k=k:outpost(a,k) for k in ("Hab","Airlock","Connector")},
    "BeaconMast":mast,
    **{f"Berm_{m}_{k}":lambda a,m=m,k=k:berm(a,m=="Ice",k=="Curve30")
       for m in ("Ice","Plank") for k in ("Straight","Curve30")},
    **{("IceSlab_" if d<6 else "IceRidge_")+str(d):lambda a,d=d:ice_field(a,d)
       for d in (2,4,6,8)},
    "Pebbles":pebbles, "LandingDeck":landing,
}


def footprint(root,out):
    """Rasterize the projected silhouette. Row zero is north (+Y)."""
    import struct
    import zlib
    bpy.context.view_layer.update()
    meshes = c.render_meshes(root)
    coords = [[obj.matrix_world @ v.co for v in obj.data.vertices] for obj in meshes]
    n = 256
    left,bottom = [min(p[k] for group in coords for p in group) for k in (0,1)]
    right,top = [max(p[k] for group in coords for p in group) for k in (0,1)]
    scale = (n-4)/max(right-left,top-bottom)
    rows = [bytearray(n+1) for _ in range(n)]
    for obj,group in zip(meshes,coords):
        points = [(2+(p.x-left)*scale,2+(top-p.y)*scale) for p in group]
        obj.data.calc_loop_triangles()
        for face in obj.data.loop_triangles:
            tri = [points[i] for i in face.vertices]
            ys = [p[1] for p in tri]
            for j in range(int(min(ys)),int(max(ys))+1):
                hits = [x+(u-x)*(j+.5-y)/(v-y)
                        for (x,y),(u,v) in zip(tri,tri[1:]+tri[:1])
                        if min(y,v)<=j+.5<max(y,v)]
                if hits:
                    lo,hi = int(min(hits))+1,int(max(hits))+2
                    rows[j][lo:hi] = bytes([255])*(hi-lo)
    chunk = c._png_chunk
    header = struct.pack(">2I5B",n,n,8,0,0,0,0)
    mapping = f"World\0left={left-2/scale} top={top+2/scale} metresPerPixel={1/scale}"
    (out/(root.name+"_footprint.png")).write_bytes(
        b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",header)+chunk(b"tEXt",mapping.encode())
        +chunk(b"IDAT",zlib.compress(b"".join(rows)))+chunk(b"IEND",b""))


def lineup(assembled,out,cam):
    car = c.empty("Vanden_V740R")
    c.box("Envelope",(0,0,1),(2.6,5.2,2),c.material("Preview_Car","527E96"),car)
    for s in SIDES:
        for y in (-1.64,1.64):
            c.cylinder("Tyre",(1.23*s,y,.5),.5,.18,c.palette()["rubber"],car,(1,0,0),24)
    entries = []
    for name,root in assembled.items():
        if name.startswith(("Tape_","Bale","Berm")):
            root.rotation_euler.z = pi/2
        pts = c.bounds([root])
        low,high = [Vector([func(p[i] for p in pts) for i in range(3)]) for func in (min,max)]
        entries.append((high.z,root,low,high))
    x,y,depth = 5,-2,6
    for h,root,lo,hi in sorted(entries,key=lambda row:row[0]):
        if x+hi.x-lo.x>65:
            x,y,depth = -3,y+depth+3,0
        root.location = (x-lo.x,y-lo.y,.83 if root.name.startswith(PREFIX+"Tape_") else 0)
        x += hi.x-lo.x+1.3
        depth = max(depth,hi.y-lo.y)
        visibility(root,True)
    c.render(out/"kit_lineup.png",cam,c.bounds([car,*assembled.values()]),
             (.12,-1,1.04),(3000,2200))


def make_previews(assembled,out,engine):
    before = set(bpy.context.scene.objects)
    for root in assembled.values():
        visibility(root,False)
    try:
        floor,cam = c.studio(engine)
        heroes = []
        for name,root in assembled.items():
            visibility(root,True)
            floor.location.z = -.061 - (.91 if name=="Ford_Bed" else
                .4 if name.startswith("Tape") else .03 if name=="Ford_Liquid" else 0)
            pts = c.bounds([root])
            front,side,hero = (0,-1,0),(1,0,0),(1,-1.75,.84)
            if name=="MarkerPost":
                front,hero = Y,(1,2,.61)
            elif name.startswith(("Bale","Berm","Tape_","Ford_Bank","Ford_Footbridge")):
                s = -1 if name.startswith("Berm") else 1
                front,side,hero = (s,0,0),(0,-1,0),(s*1.7,-1,.72)
            elif name.startswith("Jump"):
                # Show the launch channel and the stepped side courses together.
                hero = (1.85,1.04,.74)
            elif name.startswith(("Landing","Ford_Bed","Ford_Liquid")):
                hero = (1.42,-1,1.25)
            hero_path = out/(root.name+"_hero.png")
            c.render(hero_path,cam,pts,hero,(660,500),perspective=True)
            heroes.append(hero_path)
            paths = []
            for view,direction in zip(("front","side","top"),(front,side,(0,0,1))):
                path = out/(root.name+"_"+view+".png")
                c.render(path,cam,pts,direction,(440,360))
                paths.append(path)
            c.contact_sheet(paths,out/(root.name+"_orthos.png"),3)
            for path in paths:
                path.unlink()
            visibility(root,False)
        c.contact_sheet(heroes,out/"contact_sheet.png",min(5,len(heroes)))
        floor.location.z = -1.01
        lineup(assembled,out,cam)
    finally:
        for obj in set(bpy.context.scene.objects)-before:
            bpy.data.objects.remove(obj,do_unlink=True)
        for root in assembled.values():
            root.location = (0,0,0)
            root.rotation_euler.z = 0
            visibility(root,True)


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
        parser.add_argument("--only",help="Comma-separated asset names, with or without RR_OFR_.")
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
        scene.unit_settings.scale_length = 1
        noise.seed_set(740)
        mats = palette()
        assembled = {}
        for name in selected:
            print(f"Building {PREFIX}{name}", flush=True)
            asset = Asset(name,mats)
            BUILDERS[name](asset)
            assembled[name] = asset.root
            root = asset.root
            # Batch repeated static detail, retaining gameplay objects and pivots.
            groups = {}
            for obj in c.render_meshes(root):
                key = obj.name.split(".")[0]
                if obj.parent == root and key in {
                    "Retainer","Back_Panel","Ramp_Stringer","Heave","Fibre_Ridge","Webbing","Truss","Talus",
                    "Grip","Cross","Step","Tie","Rib","Web","Baluster","Hoop",
                    "Gauge","Nose","Scree","Ledge","Rail","Chevron","Shelf"
                }:
                    groups.setdefault(key,[]).append(obj)
            bpy.context.view_layer.update()
            for key,objects in groups.items():
                c.join(key+"_LOD0",objects)
            count = sum(sum(len(f.vertices)-2 for f in obj.data.polygons)
                        for obj in c.render_meshes(root))
            print(f"{root.name}: {count} visual triangles",flush=True)
            footprint(root,out)
            if args.fbx_dir or args.fbx:
                path = args.fbx or args.fbx_dir/(PREFIX+name+".fbx")
                c.export_fbx(root,path)
            # Blender object IDs are scene-global. Free each exported set of
            # socket and collider names before building the next hierarchy.
            if name != selected[-1]:
                for obj in root.children_recursive:
                    obj.name = obj.name+"__"+name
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
