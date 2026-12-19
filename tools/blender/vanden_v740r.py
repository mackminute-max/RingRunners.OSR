"""Procedural Vanden V-740R Terrain Racing Prototype for RingRunners OSR."""
import argparse
import math
import os
import sys
import traceback

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from math import cos, sin, pi, tau

# Design coordinates measure height above the road. Only build() shifts to the game origin.
WHEEL_R = .50
TYRE_HALF_WIDTH = .21
HALF_TRACK = 1.06
HALF_BASE = 1.70
SPARE_X, SPARE_Y, SPARE_Z = .265, -1.88, 1.085
BODY_ORIGIN_HEIGHT = 0.23
PALETTE = {
    "Paint": "8C202B",      # Vanden Burgundy
    "Ivory": "E3D9C2",      # Antique Ivory
    "Charcoal": "292D32",   # Industrial Charcoal
}


def srgb(hexcode):
    def lin(c):
        c /= 255.0
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return tuple(lin(int(hexcode[i:i + 2], 16)) for i in (0, 2, 4)) + (1.0,)


def material(name, color, rough=0.5, metal=0.0, emit=None):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.use_backface_culling = name.startswith("V740R_")
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if name == "V740R_Paint":
        bsdf.inputs["Specular IOR Level"].default_value = .27
    if name == "V740R_Glass":
        bsdf.inputs["Specular IOR Level"].default_value = .36
    if emit:
        bsdf.inputs["Emission Color"].default_value = emit
        bsdf.inputs["Emission Strength"].default_value = 4.0
    mat.diffuse_color = color
    return mat


def build_materials():
    mats = {
        "Paint": material("V740R_Paint", srgb(PALETTE["Paint"]), 0.34, .17),
        "Ivory": material("V740R_Livery_Ivory", srgb(PALETTE["Ivory"]), 0.4),
        "LiveryDark": material("V740R_Livery_Burgundy", srgb(PALETTE["Paint"]), 0.46),
        "Charcoal": material("V740R_Charcoal", srgb(PALETTE["Charcoal"]), 0.8),
        "Vent": material("V740R_Vent", srgb("1E2024"), 0.45, 0.7),
        "Glass": material("V740R_Glass", srgb("16191D"), 0.49, 0.0),
        "Tire": material("V740R_Tire", srgb("141516"), 0.95),
        "Cover": material("V740R_WheelCover", srgb("33373C"), 0.55, 0.35),
        "Gunmetal": material("V740R_Gunmetal", srgb("565962"), .32, .66),
        "Titanium": material("V740R_Titanium", srgb("ACABA6"), .32, .76),
        "Gold": material("V740R_Gold", srgb("B38A56"), .28, .68),
        "Emblem": material("V740R_Emblem", srgb("C9C3B4"), 0.4, 0.3),
        "LightWhite": material("V740R_Light_White", srgb("F4F6FF"), 0.3, emit=(1, 1, 1, 1)),
        "LightRed": material("V740R_Light_Red", srgb("C0140F"), 0.3, emit=(1, 0.022, 0.012, 1)),
    }
    return mats


def box(name, center, size, mat, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = (Matrix.Translation(center) @ Matrix.Rotation(rot[2], 4, "Z") @ Matrix.Rotation(rot[1], 4, "Y")
         @ Matrix.Rotation(rot[0], 4, "X") @ Matrix.Diagonal((*size, 1)))
    bm.transform(m)
    return mesh_object(name, bm, mat)


def station_at(stations, y):
    for index, (a, b) in enumerate(zip(stations, stations[1:])):
        if a[0] >= y >= b[0]:
            step = b[0] - a[0]
            t = (y - a[0]) / step
            prev = stations[index - 1] if index else a
            after = stations[index + 2] if index + 2 < len(stations) else b
            values = []
            for j in range(1, len(a)):
                slope = (b[j] - a[j]) / step
                before = (a[j] - prev[j]) / (a[0] - prev[0]) if prev != a else slope
                following = (after[j] - b[j]) / (after[0] - b[0]) if after != b else slope
                # Harmonic tangents preserve the peaks of the wheel housings and the waist.
                m0 = 2 * before * slope / (before + slope) if before * slope > 0 else 0
                m1 = 2 * slope * following / (slope + following) if slope * following > 0 else 0
                values.append(a[j] + (b[j] - a[j]) * t * t * (3 - 2 * t)
                              + step * t * (1 - t) * ((1 - t) * m0 - t * m1))
            return tuple(values)
    raise ValueError(f"Station {y} outside panel")



STEER_LIMIT = math.radians(30)
FRONT_BUMP = .30
REQUIRED_CLEARANCE = .020


def tyre_support(normal, radius=WHEEL_R, half_width=TYRE_HALF_WIDTH):
    """Support of the continuous swept tyre about its nominal hub."""
    nx, ny, nz = normal
    heading = math.atan2(ny, nx)
    projections = [nx * math.cos(angle) + ny * math.sin(angle) for angle in (-STEER_LIMIT, STEER_LIMIT)]
    for angle in (heading, heading - math.pi, heading + math.pi):
        if -STEER_LIMIT <= angle <= STEER_LIMIT:
            projections.append(nx * math.cos(angle) + ny * math.sin(angle))
    low, high = min(projections), max(projections)
    min_abs = 0 if low <= 0 <= high else min(abs(low), abs(high))
    axial_peak = half_width / math.hypot(half_width, radius)
    axial = min(max(axial_peak, min_abs), max(abs(low), abs(high)))
    return (half_width * axial + radius * math.sqrt(max(0, 1 - axial * axial))
            + FRONT_BUMP * max(0, nz))


def cut_polygon(points, profile, project):
    """Split a facet against a convex 2D profile, returning the inside and outside pieces."""
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(profile, profile[1:] + profile[:1]))
    sign = 1 if area > 0 else -1
    outside = []
    for (ax, ay), (bx, by) in zip(profile, profile[1:] + profile[:1]):
        inner, outer = [], []
        for a, b in zip(points, points[1:] + points[:1]):
            au, av = project(a)
            bu, bv = project(b)
            da = sign * ((bx - ax) * (av - ay) - (by - ay) * (au - ax))
            db = sign * ((bx - ax) * (bv - ay) - (by - ay) * (bu - ax))
            (inner if da >= 0 else outer).append(a)
            if (da >= 0) != (db >= 0):
                crossing = a.lerp(b, da / (da - db))
                inner.append(crossing)
                outer.append(crossing)
        if len(outer) >= 3:
            outside.append(tuple(outer))
        if len(inner) < 3:
            return (), outside
        points = tuple(inner)
    return points, outside


def side_projection(p):
    return p.y, p.z


def top_projection(p):
    return p.x, p.y


def paint_profile(target, source, groups, profile, project, offset, material):
    offset = Vector(offset)
    for _, group, tri in source.faces:
        if group in groups:
            clipped, _ = cut_polygon(tri, profile, project)
            if clipped:
                target.patch(tuple(p + offset for p in clipped), material,
                             (tri[1] - tri[0]).cross(tri[2] - tri[0]))


# Polygon lettering, with an italic baseline for the racing number.
# All strokes are convex, so each can be clipped directly to shell triangles.
def rect(l, b, r, t):
    return ((l,b), (r,b), (r,t), (l,t))


GLYPHS = {

    '7': [rect(0,.79,1,1), ((.69,.79),(1,.79),(.49,0),(.17,0))],
    '4': [rect(.60,0,.86,1), rect(0,.21,1,.41), ((0,.41),(.53,1),(.82,1),(.29,.41))],
    'R': [rect(0,0,.21,1),rect(.21,.8,.84,1),rect(.21,.4,.84,.59),
          ((.8,.4),(1,.54),(1,.87),(.8,1)), ((.45,.4),(.7,.4),(1,0),(.74,0))],
    'V': [((0,1),(.23,1),(.55,0),(.39,0)), ((.45,0),(.61,0),(1,1),(.77,1))],
    'A': [((0,0),(.22,0),(.54,1),(.38,1)), ((.46,1),(.62,1),(1,0),(.78,0)),
          rect(.25,.24,.75,.41)],
    'N': [rect(0,0,.2,1), rect(.8,0,1,1), ((.2,1),(.8,.33),(.8,0),(.2,.67))],
    'D': [rect(0,0,.2,1), rect(.2,.81,.74,1), rect(.2,0,.74,.19),
          ((.74,0),(1,.23),(.80,.30),(.74,.19)), rect(.8,.23,1,.77),
          ((.74,1),(1,.77),(.80,.70),(.74,.81))],
    'E': [rect(0,0,.2,1), rect(.2,.81,1,1), rect(.2,.41,.85,.59), rect(.2,0,1,.19)],
    '-': [rect(.1,.42,.9,.58)],
    '0': [rect(0,0,.22,1),rect(.78,0,1,1),rect(.22,0,.78,.2),rect(.22,.8,.78,1)],
}


def lettering(word, w, h, u, v, italic=0):
    advance = w / (1.16 * len(word) - .16 + italic)
    for i, letter in enumerate(word):
        for outline in GLYPHS[letter]:
            yield [(u + advance * (1.16*i + x + italic*y), v + h*y) for x,y in outline]


def stations(keys, steps=2):
    for a,b in zip(keys, keys[1:]):
        yield a
        for i in range(1, steps):
            y = a[0] + (b[0]-a[0])*i/steps
            yield (y, *station_at(keys, y))
    yield keys[-1]


def angles(n):
    return [i*tau/n for i in range(n)]


class Panels:
    """Closed ring lofts, with per-strip paint masks and shared vertices."""
    def __init__(self):
        self.faces = []

    def patch(self, points, material, normal, group=None):
        points = [Vector(p) for p in points]
        normal = Vector(normal)
        for b,c in zip(points[1:], points[2:]):
            a = points[0]
            cross = (b-a).cross(c-a)
            if cross.length_squared > 1e-16:
                self.faces.append((material, group, (a,b,c) if cross.dot(normal)>0 else (a,c,b)))

    def loft(self, rows, mat='Paint', tag=None, loop=False, cap_profile=None):
        rings = [[Vector(p) for p in row] for row in rows]
        n = len(rings[0])
        faces = []
        for i,a in enumerate(rings if loop else rings[:-1]):
            b = rings[(i+1)%len(rings)]
            assert len(b) == n
            for j in range(n):
                k = (j+1)%n
                key = mat(i,j) if callable(mat) else mat
                group = tag(i,j) if tag else None
                faces.append((key, group, (a[j], a[k], b[k])))
                faces.append((key, group, (a[j], b[k], b[j])))
        if not loop:
            for i,row in ((0,rings[0]),(len(rings)-1,rings[-1])):
                key = mat(max(i-1,0),0) if callable(mat) else mat
                cap = row if i else row[::-1]
                if cap_profile:
                    faces.extend((key,None,tri) for tri in cap_profile(cap, bool(i)))
                    continue
                for j in range(1,n-1):
                    faces.append((key,None,(cap[0],cap[j],cap[j+1])))
        # Signed volume handles reflection, and also the return through the pod tunnel.
        origin = rings[0][0]
        if sum((a-origin).dot((b-origin).cross(c-origin)) for _,_,(a,b,c) in faces) < 0:
            faces = [(m,g,t[::-1]) for m,g,t in faces]
        self.faces.extend(faces)

    def rod(self, a, b, radius, mat='Titanium', count=8, end=None):
        a,b = Vector(a),Vector(b)
        axis = (b-a).normalized()
        u = axis.cross(Vector((0,0,1) if abs(axis.z)<.9 else (0,1,0))).normalized()
        v = axis.cross(u)
        self.loft([[p + (u*cos(t)+v*sin(t))*r for t in angles(count)]
                   for p,r in ((a,radius),(b,end or radius))], mat)

    def object(self, name, materials):
        verts, indices, polys, slots, lookup = [], [], [], {}, {}
        for mat, _, tri in self.faces:
            face = []
            for p in tri:
                key = tuple(round(x,7) for x in p)
                if key not in lookup:
                    lookup[key] = len(verts)
                    verts.append(key)
                face.append(lookup[key])
            if len(set(face)) == 3:
                polys.append(face)
                indices.append(slots.setdefault(mat,len(slots)))
        me = bpy.data.meshes.new(name)
        me.from_pydata(verts, [], polys)
        for mat in slots:
            me.materials.append(materials[mat])
        me.polygons.foreach_set('material_index', indices)
        me.update()
        obj = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def tray(mesh, keys, mat='Charcoal', x=0):
    rings = []
    for y,w,b,t in keys:
        d = min((t-b)*.25,w*.25,.016)
        rings.append([(x+u,y,z) for u,z in
                      ((-w+d,b),(w-d,b),(w,b+d),(w,t-d),(w-d,t),
                       (-w+d,t),(-w,t-d),(-w,b+d))])
    mesh.loft(rings,mat)



def strip(mesh, a, b, mat, normal, tag=None):
    for p,q,r,t in zip(a, a[1:], b[1:], b):
        mesh.patch((p,q,r,t), mat, normal, tag)


def tube(mesh, path, r, mat='Gunmetal', n=8):
    for a,b in zip(path,path[1:]):
        mesh.rod(a,b,r,mat,n)


# Y, inner seam X/Z, outer beam, ridge Z, lower edge Z, shoulder drop.
# The inner seam is successively bonnet shutline, window sill, buttress and cargo rail.
WINGS = [
    (2.39,.348,1.144,.864,1.226,1.023,.119),
    (2.35,.357,1.171,.897,1.262,1.066,.108),
    (2.24,.380,1.235,.965,1.339,1.151,.094),
    (2.08,.417,1.305,1.050,1.423,1.262,.076),
    (1.88,.425,1.360,1.106,1.473,1.332,.064),
    (1.67,.412,1.385,1.128,1.483,1.342,.062),
    (1.46,.398,1.401,1.121,1.462,1.318,.078),
    (1.29,.476,1.393,1.087,1.429,1.211,.116),
    (1.12,.555,1.380,1.026,1.387,.990,.172),
    (.94,.632,1.363,.956,1.349,.811,.179),
    (.80,.672,1.349,.909,1.332,.677,.139),
    (.70,.692,1.342,.896,1.323,.654,.111),
    (.64,.699,1.339,.887,1.318,.669,.100),
    (.48,.719,1.334,.879,1.320,.720,.087),
    (.24,.738,1.335,.860,1.318,.842,.077),
    (0,.747,1.345,.858,1.328,.882,.070),
    (-.27,.744,1.366,.877,1.356,.895,.069),
    (-.43,.726,1.421,.901,1.400,.915,.067),
    (-.55,.691,1.454,.920,1.432,.935,.069),
    (-.76,.636,1.449,.958,1.450,.980,.078),
    (-.98,.585,1.428,1.001,1.457,1.006,.107),
    (-1.12,.561,1.415,1.047,1.468,1.041,.143),
    (-1.28,.548,1.427,1.093,1.495,1.157,.119),
    (-1.49,.543,1.466,1.123,1.526,1.297,.084),
    (-1.71,.544,1.481,1.133,1.539,1.337,.070),
    (-1.92,.547,1.464,1.125,1.524,1.291,.084),
    (-2.11,.550,1.435,1.103,1.488,1.170,.128),
    (-2.26,.555,1.401,1.064,1.426,1.095,.141),
    (-2.36,.559,1.354,1.019,1.356,1.054,.157),
    (-2.405,.564,1.316,.993,1.312,1.022,.183),
]
SECTIONS = list(stations(WINGS, 3))


# Parameterise the lip by angle, separately from the lengthwise deck loft.
# This keeps samples close together in Y at the nearly vertical ends.
ARCH_ANGLES = [
    (2.39,82),(2.35,68),(2.24,48),(2.08,30),(1.88,14),
    (1.67,-2.5),(1.46,-20),(1.29,-36),(1.12,-53),(.94,-70),(.80,-86),
    (.70,-90),(.48,-90),(-.76,-90),(-.98,-82),(-1.12,-58),
    (-1.28,-38),(-1.49,-18),(-1.71,1),(-1.92,19),(-2.11,36),
    (-2.26,53),(-2.36,70),(-2.405,83)]
# Bend the bottom of the door around to meet the two arch roots at the sill.
# Station, lip Y/Z, fraction of wheel opening section.
SILL = [(.80,1.008,.676,1),(.70,.954,.584,.62),(.64,.821,.593,.20),
        (.48,.48,.720,0),(-.60,-.60,.947,0),(-.76,-.78,.903,.21),
        (-.88,-.931,.778,.62),(-.94,-.998,.694,.91),(-.98,-1.013,.726,1)]


def wing_cap(cap,rear):
    """Bridge the two skins under the lamps, rolling the rear corners over."""
    # Each transverse rib starts on the outer shell and ends on the return.
    # Keep the first and last edges intact where they meet the side triangles.
    ribs = []
    for j in range(len(cap)//2):
        a,b = cap[j],cap[-1-j]
        rib = [a]
        if rear and 5 <= j <= 8:
            depth = (.012,.030,.035,.022)[j-5]
            for k in range(1,6):
                phi = pi*k/6
                rib.append(a.lerp(b,.5-.5*cos(phi)) +
                           Vector((0,-1,-.35))*depth*sin(phi))
        rib.append(b)
        ribs.append(rib)
    for a,b in zip(ribs,ribs[1:]):
        if len(a)==2:
            for p,q in zip(b,b[1:]):
                yield a[0],p,q
            yield a[0],b[-1],a[-1]
        elif len(b)==2:
            yield a[0],b[0],b[1]
            for p,q in zip(a,a[1:]):
                yield p,b[1],q
        else:
            for p,q,r,t in zip(a,b,b[1:],a[1:]):
                yield p,q,r
                yield p,r,t


def wings(body,s):
    rows = []
    for y,x,h,w,t,b,d in SECTIONS:
        sweep = .112*max(0,(y-1.67)/.72)**2
        tail = max(0,(-y-1.92)/.485)**2
        def pt(u,z):
            return (s*(x+(w-x)*u), y-sweep*u+tail*.083*u, z)

        end = 1 if y>0 else -1
        angle = math.radians(station_at(ARCH_ANGLES,y)[0])
        sn,cs = sin(angle),cos(angle)
        # A little extra vertical radius at the crown for suspension travel.
        lip_y = end*(HALF_BASE+.694*sn)
        lip_z = .625+.726*cs
        arch = 1
        if -.98 < y < .80:
            lip_y,lip_z,arch = station_at(SILL,y)
        # Carry the inner wall down gradually into the sill. Keep the high
        # shoulder on the door independent of the steep tangent at the foot.
        root = min(1,max(0,(-sn-.55)/.43))
        root = root*root*(3-2*root)
        if abs(y)>.55:
            b += root*(lip_z-b)
        f = min(1,max(0,(t-d-b)/.35))
        tip = max(0,sn)**4
        # The arch flange has its own rolled outer face and a substantial
        # inboard return. Sweep thickness along the ellipse normal at the ends.
        outer = w+tip*(.158 if end>0 else .076)-.033*root*arch
        # Round over the free ends and broaden the return under each lamp.
        curl = max(0,(angle-math.radians(67))/math.radians(16))**2
        def roll(u,z,dx,r,weight=1,rounding=0):
            a = arch*weight
            px,py,pz = pt(u,z)
            return (px+a*(s*(outer-dx*(1+.28*tip)-curl*.018)-px),
                    py+a*(lip_y+end*sn*(r*(1-.53*root-.17*curl)+.012*curl)-py),
                    pz+a*(lip_z+cs*r+curl*rounding-pz))

        lift = max(0,min(h-.058-b,.86*(t-d-b)+.38*d))*arch
        rows.append([pt(0,h), pt(.14,h+.18*(t-h)), pt(.33,h+.65*(t-h)),
                     pt(.54,h+.94*(t-h)), pt(.66,t), pt(.78,t-.085*d),
                     roll(.89,t-.33*d,.079,.161,.21-.16*root),
                     roll(.965,t-.65*d,.023,.138,.57-.44*root),
                     roll(1,t-d,.004,.106,.89-.55*root,-.006),
                     roll(1-.055*f,.52*(t-d)+.48*b,0,.080,1-.32*root,-.012),
                     roll(.984-.17*f,b+.029,.004,.044,1,-.025),
                     roll(.967-.17*f,b+.011,.014,.014,1,-.021),
                     roll(.938-.17*f,b,.032,.003,1,.003),
                     roll(.878-.17*f,b-.006,.068,.001,1,.021),
                     roll(.79-.15*f,b+.002+.22*lift,.104,.012,.98,.050),
                     roll(.71-.14*f,b+.005+.51*lift,.123,.046,.60-.345*tip),
                     pt(.615-.04*tip,b+.009+.81*lift),
                     pt(.42,b+.013+.91*lift),
                     pt(.18,min(h-.071,b+.029+lift-.14*root*arch)), pt(0,h-.074)])
    def tag(i,j):
        if j <= 10:
            return ('wing' if j<7 else 'door')+str(s)
    def finish(i,j):
        if j>=13 or (j in (11,12) and abs(SECTIONS[i][0])>.97):
            return 'Charcoal'
        return 'Paint'
    body.loft(rows,finish,tag,cap_profile=wing_cap)

    # Recessed lamp masks taper with the leading blade and aft shoulder.
    for front in (True,False):
        def point(u,v,depth):
            if front:
                x = .464+.328*u+.042*v
                y = 2.39-.112*(x-.348)/.516+.052*u
                z = 1.059+.075*u+v*(.099-.034*u)
                return (s*x,y+depth,z)
            x = .564+.329*u+.014*v
            return (s*x,-2.413+.054*(x-.564)/.429-depth,1.171+v*.116-.012*u)
        for mat,u0,u1,v0,v1,back,face in [
                ('Charcoal',0,1,0,1,-.065 if front else -.044,.006),
                ('Vent',.045,.96,.10,.89,.005,.010),
                ('LightWhite' if front else 'LightRed',.102,.89,.405,.646,.009,.015)]:
            body.loft([[point(u,v,r) for u,v in ((u0,v0),(u1,v0),(u1,v1),(u0,v1))]
                       for r in (back,face)],mat)


def cowl(y,u):
    # Bow the scuttle forward. Use the same mapping on both sides of the seam.
    return .255*max(0,1-abs(y-1.46)/.78)*(1-u*u)


def bonnet(body):
    rows = []
    for y,x,h,*_ in SECTIONS:
        if y < 1.46:
            break
        row = []
        for i in range(-14,15):
            u = sin(i*pi/28)
            rake = cowl(y,u)
            row.append((x*u,y+rake,h+.017*(1-u*u)-.089*rake))
        rows.append(row+[(x*.95,y,h-.074),(-x*.95,y,h-.074)])
    body.loft(rows,tag=lambda i,j:'hood' if j<28 else None)
    # Split jaw below the painted leading edge.
    tray(body,[(2.378,.355,.999,1.088),(2.275,.391,1.003,1.174),
               (1.80,.434,1.13,1.307)],'Charcoal')
    tray(body,[(2.385,.308,1.010,1.071),(2.36,.312,1.009,1.078)],'Vent')
    body.rod((-.308,2.386,1.034),(.308,2.386,1.034),.009,'Gunmetal')


# The glazing shares its entire perimeter with the bonnet, sills and rear fairing.
CROWN = [(1.46,1.418),(1.29,1.486),(.94,1.624),(.48,1.760),
         (.14,1.821),(-.13,1.84),(-.43,1.832),(-.55,1.820),(-.76,1.774),(-.98,1.688),(-1.12,1.631),(-1.28,1.553)]


def greenhouse(body,glass):
    grid = []
    for y,x,h,*_ in SECTIONS:
        if not -1.28 <= y <= 1.46:
            continue
        top, = station_at(CROWN,y)
        nose = max(0,(y-.94)/.52)
        row = []
        for i in range(-14,15):
            a = i*pi/28
            u = sin(a)
            blend = (1-nose)*cos(a)**.91 + nose*(1-u*u)
            rake = cowl(y,u)
            # Round off the rear corners in plan and wrap the C pillars inward.
            post = .131*max(0,1-abs(y+.55)/.43)*(1-u**8)
            # Leave open shoulders on either side of the rear spine.
            if y < -.98:
                post -= .089*((-y-.98)/.30)*(1-abs(u)**4)
            row.append((x*u,y+rake-post,h+(top-h)*blend-.089*rake))
        grid.append((y,row))

    panes = []
    for y,row in grid:
        if y < -.55:
            break
        x,_,z = row[-1]
        base = [(x*.987,y,z-.052),(0,y,z-.066),(-x*.987,y,z-.052)]
        panes.append([Vector(p) for p in row+base])
    # End fans originate below the centre of the glass, so the bowed edges
    # close into the cowl and bulkhead instead of cutting across the surface.
    for a,b in zip(panes,panes[1:]):
        for j in range(len(a)):
            k = (j+1)%len(a)
            glass.faces.extend([('Glass',None,(a[j],b[j],b[k])),
                                ('Glass',None,(a[j],b[k],a[k]))])
    for row,sign in ((panes[0],1),(panes[-1],-1)):
        glass.patch([row[-2],row[-1],*row[:-2]],'Glass',(0,sign,0))
    for (y,a),(_,b) in zip(grid,grid[1:]):
        if y<=-.55:
            strip(body,a,b,'Paint',(0,0,1))
    # Rear bulkhead and interior. Keep the front half of the dashboard below the glazing.
    back = grid[-1][1]
    strip(body,back,[(x,y,1.13) for x,y,z in back],'Charcoal',(0,-1,0))
    tray(body,[(1.46,.47,1.14,1.402),(.96,.562,.91,1.345),
               (.61,.614,1.09,1.311),(.46,.628,1.12,1.252)])
    tray(body,[(-.63,.548,.84,1.60),(-.965,.47,.87,1.5)],'Charcoal')
    for s in (-1,1):
        tube(body,[(s*x,y,h-.009) for y,x,h,*_ in SECTIONS if -.55<=y<=1.46],.016,'Vent',6)
        tube(body,[(s*.55,.79,1.253),(s*.46,.43,1.517),(s*.32,.16,1.722),
                   (s*.32,-.455,1.747),(s*.51,-.77,1.37)],.026)
        tube(body,[(s*.656,-.065,1.28),(s*.568,-.119,1.528),
                   (s*.452,-.185,1.650),(s*.32,-.185,1.747)],.023,'Charcoal')
        x = s*.315
        tray(body,[(.09,.167,.924,1.027),(-.215,.187,.90,1.16),
                   (-.32,.173,.969,1.485),(-.435,.149,1.018,1.561)],'Cover',x)
        tray(body,[(-.322,.105,1.404,1.594),(-.452,.105,1.402,1.606)],'Charcoal',x)
        for k in (-1,1):
            tray(body,[(-.143,.024,1.03,1.12),(-.286,.024,1.37,1.474),
                       (-.357,.024,1.442,1.484)],'Paint',x+k*.074)
    body.rod((-.384,-.186,1.704),(.384,-.186,1.704),.021,'Charcoal')
    # A short oval light bar nestled into the front of the roof.
    def capsule(y,w,z,r):
        return [(s*(w-r+r*cos(a)),y,z+s*r*sin(a))
                for s in (1,-1) for a in [pi*(i/8-.5) for i in range(9)]]
    body.loft([capsule(*key) for key in [
        (.317,.278,1.831,.034),(.300,.290,1.831,.045),
        (.256,.288,1.829,.051),(.188,.251,1.825,.046),
        (.117,.187,1.818,.025),(.073,.119,1.810,.013)]],'Charcoal')
    body.loft([capsule(.324,.248,1.832,.012),capsule(.313,.249,1.832,.015)],'LightWhite')

    # Broad roots disappear into the painted rear roof. The central rib
    # then narrows into the opening between the two spare tyres.
    spine = [(-.655,.244,1.702,1.804),(-.728,.271,1.668,1.825),
             (-.853,.267,1.616,1.818),(-.988,.236,1.561,1.782),
             (-1.124,.194,1.512,1.722),(-1.285,.140,1.444,1.625),
             (-1.388,.110,1.386,1.513),(-1.427,.088,1.360,1.446),
             (-1.448,.058,1.334,1.392)]
    body.loft([[(w*cos(a),y,(t+b)/2+(t-b)*sin(a)/2) for a in angles(20)]
               for y,w,b,t in stations(spine,3)],'Paint')


def sidepod(body,s):
    # Stepped, undercut sill, running forward into a swept return at the arch.
    keys = [(.978,.585,.56,1.074),(.86,.751,.529,.928),(.74,.829,.514,.776),
            (.60,.855,.505,.712),(.42,.862,.498,.794),(.22,.858,.498,.875),
            (-.18,.863,.498,.921),(-.60,.889,.5,.967),(-.82,.903,.552,1.012),
            (-1.035,.847,.691,1.096),(-1.15,.662,.899,1.15)]
    rows = []
    for y,w,b,t in stations(keys):
        rows.append([(s*x,y,z) for x,z in [
            (.36,b+.017),(w-.14,b),(w-.056,b+.055),(w-.022,b+.091),
            (w-.006,b+.54*(t-b)),(w,t-.048),(w-.033,t),(.36,t)]])
    body.loft(rows,lambda i,j:'Cover' if j in (1,2,5) else 'Charcoal',
              lambda i,j:'sill'+str(s) if j in (3,4) else None)
    body.loft([[(s*x,y,z) for x,z in ((.43,.80),(w,.73),(w,t),(.43,t))]
               for y,w,t in [(.86,.654,1.296),(.53,.69,1.341),(0,.73,1.329),
                             (-.55,.687,1.373),(-.955,.635,1.386)]],'Charcoal')
    # Canted side radiator. Frame, black core, horizontal fins and stay vanes.
    def vent(u,v,d):
        return (s*(.873+.021*u+.009*v+d),-.245-.463*u-.168*v,.574+.086*u+.278*v)
    def layer(u0,v0,u1,v1,d,thick,mat):
        body.loft([[vent(u,v,r) for u,v in rect(u0,v0,u1,v1)]
                   for r in (d-thick,d)],mat)
    layer(-.043,-.067,1.043,1.062,.008,.048,'Cover')
    layer(0,0,1,1,.012,.01,'Vent')
    for i in range(1,6):
        layer(.01,i/6-.02,.99,i/6+.02,.021,.012,'Charcoal')
    for u in (0,.33,.66,1):
        layer(u-.018,-.015,u+.018,1.015,.032,.025,'Gunmetal')


def graphics(body):
    decals = Panels()
    for s in (-1,1):
        def draw(groups,project,offset,shapes,mat='Ivory'):
            for shape in shapes:
                paint_profile(decals,body,groups,shape,project,offset,mat)
        wings = {'wing'+str(s),'door'+str(s)}
        # Unroll the upper shoulder into the side elevation to carry the roundel
        # over the crown. Each pair of ordinates forms one convex clipping window.
        def side(p):
            return p.y,p.z-.72*(s*p.x-.9)
        band = [(.73,.699),(.58,.811),(.33,.896),(.08,.932),(-.126,.966),
                (-.220,1.004),(-.29,1.064),(-.47,1.342),(-.53,1.405),
                (-.652,1.449),(-.94,1.479),(-1.26,1.49),(-1.56,1.435)]
        lower = [(.73,.60),(.30,.71),(-.8,.82),(-.96,.96),(-1.22,1.292),(-1.56,1.435)]
        curves = sorted(set(y for y,z in band+lower),reverse=True)
        coords = [(y,*station_at(band,y),*station_at(lower,y)) for y in curves]
        draw(wings,side,(s*.002,0,.0016),
             [((y,t),(v,h),(v,k),(y,b)) for (y,t,b),(v,h,k) in zip(coords,coords[1:])])
        draw(wings,lambda p:(s*(p.y+.731),side(p)[1]),(s*.004,0,.0032),
             lettering('74',.488,.246,-.244,1.069,.235),'Vent')
        draw(wings,lambda p:(s*(p.y-.166),p.z+.021*p.y),(s*.0025,0,.0015),
             lettering('VANDEN',.644,.079,-.322,1.136,.29))
        draw({'sill'+str(s)},lambda p:(s*(p.y-.103),p.z),(s*.0027,0,0),
             lettering('V-740R',.334,.047,-.167,.622,.24),'Emblem')
        # Ivory darts, shoulder extractors and split-V nose badge.
        plan = lambda p:(s*p.x,p.y)
        draw(wings,plan,(s*.0006,0,.0022),
             [((.353,2.403),(.487,2.403),(.603,1.614),(.624,1.184),(.517,1.59))])
        draw({'wing'+str(s)},plan,(s*.001,0,.0026),[
            ((.678,1.687),(.806,1.617),(.914,1.341),(.908,1.166),(.779,1.269),(.689,1.472)),
            ((.723,-2.205),(.894,-2.205),(.901,-2.049),(.814,-1.742),(.72,-1.673),(.69,-1.872))
        ],'Vent')
        draw({'hood'},top_projection,(0,.001,.0022),
             [((0,2.331),(s*.087,2.211),(s*.047,2.227),(0,2.308))],'Emblem')
    return decals



def wheel_geometry(s):
    wheel = Panels()
    # Start in the deep inboard bell. The knuckle enters the bell, never the rubber.
    profile = [
        (-.014,.206,'Vent'),(-.185,.219,'Cover'),(-.19,.260,'Cover'),
        (-.206,.328,'Tire'),(-.202,.379,'Tire'),(-.179,.421,'Tire'),
        (-.124,.445,'Tire'),(.124,.445,'Tire'),
        (.179,.421,'Tire'),(.202,.379,'Tire'),(.206,.328,'Tire'),
        (.191,.276,'Tire'),(.18,.259,'Tire'),(.196,.255,'Cover'),
        (.196,.231,'Gold'),(.174,.219,'Gunmetal'),(.056,.210,'Vent')]
    rows = [[(s*x,r*cos(t),r*sin(t)) for t in angles(64)] for x,r,m in profile]
    wheel.loft(rows,lambda i,j:profile[i+1][2])
    # Square centre pads alternate with lugs wrapping down the sidewalls.
    # Bevel the outer shoulder in section and tuck the open roots into the casing.
    for i,t in enumerate(angles(20)):
        for hand in (-1,1):
            split = .100+.013*hand*(-1)**i
            for outer in (False,True):
                if outer:
                    section = [(split,.425), (split+.004,.496), (.168,.489),
                               (.209,.444), (.210,.383), (.187,.374)]
                    phase = t+.142+hand*.032
                else:
                    section = [(.003,.430),(.006,.500),(split-.007,.500),(split-.003,.430)]
                    phase = t-hand*.044
                rows = []
                for side in (-1,1):
                    row = []
                    for x,r in section:
                        rake = (.35 if outer else -.35)*(x-split)
                        a = phase+rake+side*(.094 if r>.44 else .109)
                        row.append((s*hand*x,r*cos(a),r*sin(a)))
                    rows.append(row)
                start = len(wheel.faces)
                wheel.loft(rows,'Tire')
                last = start+2*(len(section)-1)
                del wheel.faces[last:last+2]

    for t in angles(10):
        wheel.loft([[(s*x,r*cos(t)-u*sin(t),r*sin(t)+u*cos(t))
                     for x,u in ((d,-w),(d,w),(d-.047,w),(d-.047,-w))]
                    for r,w,d in ((.049,.013,.101),(.224,.017,.166))],'Cover')
        for offset in (0,pi/10):
            wheel.patch([(s*.197,r*cos(t+offset+a),r*sin(t+offset+a))
                         for r,a in ((.236,-.026),(.236,.026),(.25,.026),(.25,-.026))],
                        'Vent',(s,0,0))
    for a,b,r,mat,n in [(-.096,.095,.077,'Gunmetal',12),(.094,.131,.069,'Cover',16),
                         (.13,.137,.056,'Charcoal',16)]:
        wheel.rod((s*a,0,0),(s*b,0,0),r,mat,n)
    for k in (-1,1):
        wheel.patch([(s*.138,k*y,z) for y,z in ((0,-.036),(.039,.031),(.021,.031))],
                    'Emblem',(s,0,0))
    return wheel


def cradle(frame):
    for s in (-1,1):
        # Webbing follows a complete tyre meridian, retained against the rear crossbar.
        x = s*SPARE_X
        frame.loft([[(x+w,SPARE_Y+r*cos(t),SPARE_Z+r*sin(t))
                     for r,w in ((.488,-.034),(.488,.034),(.507,.034),(.507,-.034))]
                    for t in angles(48)],'Charcoal',loop=True)
        tray(frame,[(-2.357,.044,1.149,1.251),(-2.396,.044,1.149,1.251)],'Gold',x)
        tray(frame,[(-2.39,.032,1.17,1.238),(-2.401,.032,1.17,1.238)],'Gunmetal',x)
        tube(frame,[(s*.45,-.864,1.412),(s*.522,-1.461,1.244),
                    (s*.523,-2.029,1.123),(s*.517,-2.418,.953),
                    (s*.32,-2.437,.938),(s*.225,-2.206,.572),
                    (s*.225,-1.404,.551),(s*.428,-.94,.896)],.029,'Titanium')
        tube(frame,[(s*.626,-2.332,1.306),(s*.517,-2.417,.952),
                    (s*.083,-2.433,.94)],.025,'Gunmetal')
        tube(frame,[(s*.094,-2.43,.94),(s*.089,-2.25,.567),
                    (s*.079,-1.359,.543)],.019)
        tray(frame,[(-2.39,.039,.893,.994),(-2.475,.039,.893,.994)],'Cover',x)
    frame.rod((-.356,-2.435,.939),(.356,-2.435,.939),.027,'Titanium')
    frame.rod((-.551,-1.307,1.268),(.551,-1.307,1.268),.027)
    frame.rod((0,-.932,1.554),(0,-1.307,1.268),.03)


def suspension(frame,s,y):
    parts = []
    # The rear clevises sit on longitudinal rails outside the two spare casings.
    rear = y < 0
    root_x = .535 if rear else .277
    foot = .697 if rear else .61
    elbow = .747 if rear else .69
    for upper in (True,False):
        arm = Panels()
        z,end = (.717,.605) if upper else (.49,.451)
        pivot = (s*root_x,y,z)
        joint = (s*.935,y,end)
        r = .029 if upper else .036
        bridge = []
        for k in (-1,1):
            a = (s*root_x,y+k*.249,z)
            x = elbow if upper else foot
            t = (x-root_x)/(.935-root_x)
            b = (s*x,y+k*(.105 if upper else .068),z+t*(end-z))
            tube(arm,[a,b,joint],r)
            bridge.append(b)
            frame.rod((s*(root_x-.034),a[1],z),(s*(root_x+.012),a[1],z),.048,'Gunmetal',10)
            arm.rod((a[0],a[1]-.044,z),(a[0],a[1]+.044,z),.043,'Titanium')
        if not upper:
            arm.rod(*bridge,r,'Gunmetal')
            arm.rod(joint,(s*.941,y,.568),.033,'Cover')
        arm.rod((s*.935,y-.038,end),(s*.935,y+.038,end),.033,'Titanium')
        if not upper:
            arm.rod((s*root_x,y,.531),(s*.964,y,.5),.021,'Cover')
        parts.append(('Upper' if upper else 'Lower',pivot,arm))

    # The coilover comes in three parts so it can compress in Unity: the body hangs from the top mount
    # (Damper, origin at the top eye), the shaft and its spring perch ride on the lower arm (Rod, origin at
    # the bottom eye) and the coil (Spring, origin at its upper seat) stretches between the two seats.
    damper = Panels()
    rod = Panels()
    coil = Panels()
    top = Vector((s*.558,y,1.37) if rear else (s*.389,y,1.298))
    bottom = Vector((s*foot,y,.49-.039*(foot-root_x)/(.935-root_x)))
    axis = bottom-top
    u = Vector((0,1,0))
    v = axis.normalized().cross(u)
    frame.rod((s*(.625 if rear else .31),y,top.z-.048),top,.056,'Gunmetal')
    for a,b,r,mat,part in [(0,.69,.048,'Titanium',damper),(.68,.96,.027,'Titanium',rod),
                           (.065,.14,.062,'Gunmetal',damper),(.135,.166,.069,'Gold',damper),
                           (.695,.738,.067,'Gunmetal',rod),(.917,1,.04,'Cover',rod)]:
        part.rod(top+a*axis,top+b*axis,r,mat,10)
    rod.rod(bottom-.054*u,bottom+.054*u,.037,'Titanium')
    spring = []
    for i in range(61):
        t = tau*i/10
        radial = u*cos(t)+v*sin(t)
        p = top+axis*(.165+.536*i/60)+.063*radial
        spring.append([p+.012*(radial*cos(a)+axis.normalized()*sin(a)) for a in angles(5)])
    coil.loft(spring,'Paint')
    parts.append(('Damper',top,damper))
    parts.append(('Rod',bottom,rod))
    parts.append(('Spring',top+.165*axis,coil))
    return parts


def chassis(frame):
    tray(frame,[(2.284,.24,.789,1.019),(1.99,.276,.438,1.059),
                (1.28,.28,.421,1.126),(.88,.489,.415,1.126),
                (.59,.637,.412,.968),(-.76,.61,.412,.968),
                (-1.272,.279,.425,.615),(-1.94,.267,.43,.558),
                (-2.084,.218,.53,.581)],'Vent')
    for s in (-1,1):
        for sign in (-1,1):
            y = sign*HALF_BASE
            x = s*(.535 if sign<0 else .26)
            apex = (s*.569,y,1.36) if sign<0 else (s*.426,y,1.274)
            tube(frame,[(x,y+.249,.456),(x,y+.249,.75),apex,
                        (x,y-.249,.75),(x,y-.249,.456)],.034)
            if sign<0:
                for k in (-1,1):
                    frame.rod((s*.23,y+k*.249,.473),(x,y+k*.249,.473),.039,'Gunmetal')
            tube(frame,[(s*.553,sign*.85,.584),(s*.271,sign*1.38,.48),
                        (s*.271,sign*2.03,.46),(s*.204,sign*2.222,.666 if sign>0 else .581)],.032)
            tube(frame,[(s*.793,sign*.875,.883),apex,
                        (s*.688,sign*2.15,1.29)],.025)
        tube(frame,[(s*.25,2.241,1.099),(s*.25,2.389,.997),
                    (s*.244,2.307,.813),(s*.235,2.006,.448)],.035,'Titanium')
        frame.rod((s*.235,2.32,.856),(s*.394,1.856,1.237),.032)
    frame.rod((-.376,2.282,.975),(.376,2.282,.975),.035)
    # Segmented belly armour.
    for a,b,w,h in [(1.955,1.22,.275,.29),(1.21,.83,.29,.465),
                    (.82,-.15,.465,.465),(-.16,-.837,.465,.465),
                    (-.847,-1.32,.465,.265),(-1.33,-2.014,.265,.265)]:
        tray(frame,[(a,w,.39,.448),(b,h,.39,.448)],'Titanium')
    for s in (-1,1):
        # Build the ramps from continuous edges and webs around the through slots.
        n = 4 if s<0 else 3
        def ramp(x,t,d=0):
            return (x,s*(1.95+t*.378+d),.391+t*(.318 if s<0 else .443))
        def plate(l,r,b,t):
            frame.loft([[ramp(x,v,d) for x,v in rect(l,b,r,t)] for d in (-.039,0)],'Titanium')
        plate(-.282,.282,0,.281)
        plate(-.282,.282,.664,1)
        l = -.282
        for i in range(n):
            x = .115*(i-(n-1)/2)
            plate(l,x-.026,.281,.664)
            l = x+.026
            frame.loft([[ramp(u,v,d) for u,v in rect(x-.028,.28,l,.665)]
                        for d in (-.048,-.032)],'Vent')
        plate(l,.282,.281,.664)
        for x in (-.228,.228):
            for t in (.147,.859):
                frame.rod(ramp(x,t,-.005),ramp(x,t,.01),.016,'Gunmetal',6)


def mesh_object(name, bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def wheel_dimensions(wheel):
    points = [v.co for v in wheel.data.vertices]
    return max(math.hypot(p.y, p.z) for p in points), max(abs(p.x) for p in points)


def smooth_mesh(obj, angle=36):
    """Bake smoothing groups into geometry that the FBX exporter can read."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for face in bm.faces:
        face.smooth = True
    limit = math.radians(angle)
    for edge in bm.edges:
        edge.smooth = (edge.is_manifold and edge.calc_face_angle() <= limit
                       and edge.link_faces[0].material_index == edge.link_faces[1].material_index)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def match_livery_normals(livery, body):
    """Sample the painted shell's split normals on the separate decal mesh."""
    donor = body.data
    donor.calc_loop_triangles()
    verts = [v.co for v in donor.vertices]
    paint_id = donor.materials.find("V740R_Paint")
    faces = [t for t in donor.loop_triangles if t.material_index == paint_id]
    tree = BVHTree.FromPolygons(verts, [tuple(t.vertices) for t in faces], all_triangles=True)
    normals = [(0, 0, 0)] * len(livery.data.loops)
    for face in livery.data.polygons:
        for index in face.loop_indices:
            point = livery.data.vertices[livery.data.loops[index].vertex_index].co
            options = [hit for hit in tree.find_nearest_range(point, .012)
                       if hit[1].dot(face.normal) > .94]
            if not options:
                normals[index] = tuple(face.normal)
                continue
            nearest, _, triangle_id, _ = min(options, key=lambda hit: hit[3])
            triangle = faces[triangle_id]
            a, b, c = [verts[v] for v in triangle.vertices]
            ab, ac, delta = b - a, c - a, nearest - a
            aa, bb, cross = ab.length_squared, ac.length_squared, ab.dot(ac)
            den = aa * bb - cross * cross
            if den < 1e-16:
                normals[index] = tuple(face.normal)
                continue
            u = (bb * delta.dot(ab) - cross * delta.dot(ac)) / den
            v = (aa * delta.dot(ac) - cross * delta.dot(ab)) / den
            split = [donor.corner_normals[j].vector for j in triangle.loops]
            normals[index] = tuple((split[0] * (1 - u - v) + split[1] * u + split[2] * v).normalized())
        face.use_smooth = True
    livery.data.normals_split_custom_set(normals)



def tint_canopy(obj, material):
    """Suggest the two headrests in the opaque laminate without alpha dithering."""
    mesh = obj.data
    tint = mesh.color_attributes.new(name="Smoke", type='FLOAT_COLOR', domain='POINT')
    base, seat = srgb("16191D"), srgb("252529")
    for vertex in mesh.vertices:
        x,y,z = vertex.co
        # Broad seat backs under two narrower headrests. Fade into the roof
        # reflections and leave the coaming at the stock Vanden glass colour.
        u = abs(x)-.315
        back = math.exp(-((u/.164)**4 + ((y+.131)/.226)**4))
        head = math.exp(-((u/.100)**4 + ((y+.395)/.102)**4))
        weight = min(1,max(0,(z-1.42)/.19)) * (.52*back+.85*head)
        tint.data[vertex.index].color = tuple(a+(b-a)*weight for a,b in zip(base,seat))
    tree = material.node_tree
    attr = tree.nodes.new("ShaderNodeAttribute")
    attr.attribute_name = tint.name
    bsdf = tree.nodes.get("Principled BSDF")
    attr.location = (bsdf.location.x-230, bsdf.location.y)
    tree.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    m = build_materials()
    root = bpy.data.objects.new("V740R", None)
    bpy.context.scene.collection.objects.link(root)
    objects = []

    def add(name, mesh, origin=(0,0,0), local=False, angle=42):
        obj = mesh.object(name,m)
        if not local:
            obj.data.transform(Matrix.Translation(-Vector(origin)))
        obj.location = Vector(origin)-Vector((0,0,BODY_ORIGIN_HEIGHT))
        obj.parent = root
        smooth_mesh(obj,angle)
        objects.append(obj)
        return obj

    skin, bubble, frame = Panels(), Panels(), Panels()
    bonnet(skin)
    greenhouse(skin,bubble)
    chassis(frame)
    cradle(frame)
    for s in (-1,1):
        wings(skin,s)
        sidepod(skin,s)
    body = add('Body',skin)
    canopy = add('Canopy',bubble,angle=65)
    tint_canopy(canopy,m['Glass'])
    livery = add('Livery',graphics(skin))
    match_livery_normals(livery,body)
    for side,s in [('L',-1),('R',1)]:
        wheel = wheel_geometry(s)
        for axle,y in [('F',HALF_BASE),('R',-HALF_BASE)]:
            corner = axle+side
            add('Wheel_'+corner,wheel,(s*HALF_TRACK,y,WHEEL_R),True)
            for name,pivot,mesh in suspension(frame,s,y):
                add('Susp_'+corner+'_'+name,mesh,pivot,angle=78 if name in ('Damper','Rod','Spring') else 48)
        add('Spare_'+side,wheel,(s*SPARE_X,SPARE_Y,SPARE_Z),True)
    add('Chassis',frame)
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    return root, objects


def dimensions(objects):
    pts = [v.co+obj.location for obj in objects for v in obj.data.vertices]
    spans = [max(p[i] for p in pts)-min(p[i] for p in pts) for i in (1,0,2)]
    return dict(zip(('Length','Width','Height','Wheelbase','Half-track','Wheel radius'),
                    [*spans,2*HALF_BASE,HALF_TRACK,WHEEL_R]))


def clearance_planes(radius, half_width):
    """Tangent half-spaces that together contain the entire swept tyre."""
    normals = [(0, 0, -1), (0, 0, 1)]
    for pitch in range(-75, 76, 15):
        c, z = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
        for yaw in range(0, 360, 15):
            n = (c * math.cos(math.radians(yaw)), c * math.sin(math.radians(yaw)), z)
            normals.append(n)
    return [(Vector(n), tyre_support(n, radius, half_width)) for n in normals]


def triangle_enters_envelope(tri, planes, margin):
    # One separating plane is sufficient to reject an entire triangle. For
    # triangles crossing several planes, clip the face itself, not just its vertices.
    crossing = []
    for n, support in planes:
        d = [n.dot(p) - support - margin for p in tri]
        if min(d) > 0:
            return False
        if max(d) > 0:
            crossing.append((n, support + margin))
    polygon = tri
    for n, bound in crossing:
        clipped = []
        for a, b in zip(polygon, polygon[1:] + polygon[:1]):
            da, db = n.dot(a) - bound, n.dot(b) - bound
            if da <= 0:
                clipped.append(a)
            if (da <= 0) != (db <= 0):
                clipped.append(a.lerp(b, da / (da - db)))
        if not clipped:
            return False
        polygon = clipped
    return True


def check_front_clearance(objects, front_wheels):
    limit = .080
    for obj in objects:
        obj.data.calc_loop_triangles()
    reports = {}
    for wheel in front_wheels:
        origin = wheel.location
        radius, half_width = wheel_dimensions(wheel)
        planes = clearance_planes(radius, half_width)
        extent = tuple(tyre_support(n, radius, half_width) + limit for n in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
        candidates = []
        for obj in objects:
            vertices = [v.co + obj.location - origin for v in obj.data.vertices]
            for tri in obj.data.loop_triangles:
                points = tuple(vertices[i] for i in tri.vertices)
                if all(min(p[i] for p in points) <= bound and max(p[i] for p in points) >= -bound
                       for i, bound in enumerate(extent)):
                    candidates.append((obj.name, points))

        def first_overlap(margin):
            return next(((name, tri) for name, tri in candidates if triangle_enters_envelope(tri, planes, margin)), None)

        conflict = first_overlap(REQUIRED_CLEARANCE)
        if conflict:
            name, tri = conflict
            centre = origin + sum(tri, Vector((0, 0, 0))) / 3
            centre.z += BODY_ORIGIN_HEIGHT
            raise RuntimeError(f"{name} violates front tyre clearance near {tuple(round(x, 4) for x in centre)} m")
        low, high = REQUIRED_CLEARANCE, limit
        for _ in range(10):
            middle = (low + high) / 2
            if first_overlap(middle):
                high = middle
            else:
                low = middle
        reports[wheel.name.removeprefix("Wheel_")] = math.floor(low * 10000) / 10
    return reports


# ---------------------------------------------------------------- previews
def setup_render(out_dir):
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y = 1200, 800
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.62, 0.64, 0.67, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    scene.world = world
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.2
    sun.data.angle = math.radians(8)
    sun.rotation_euler = (math.radians(50), math.radians(-15), math.radians(35))
    scene.collection.objects.link(sun)
    fill = bpy.data.objects.new("Fill", bpy.data.lights.new("Fill", "SUN"))
    fill.data.energy = 1.0
    fill.rotation_euler = (math.radians(65), 0, math.radians(200))
    scene.collection.objects.link(fill)
    floor_mat = material("Floor_preview", (0.55, 0.56, 0.58, 1), 0.9)
    box("Floor_preview", (0, 0, -BODY_ORIGIN_HEIGHT - 0.01), (30, 30, 0.02), floor_mat)


def camera(name, loc, target, ortho=None, lens=50):
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
    bpy.context.scene.collection.objects.link(cam)
    cam.location = loc
    direction = Vector(target) - Vector(loc)
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.lens = lens
    return cam


def render_views(out_dir):
    setup_render(out_dir)
    scene = bpy.context.scene
    zc = .95 - BODY_ORIGIN_HEIGHT
    views = [
        ("three_quarter", (-6.6, 6.85, 2.12), (0, 0, zc), None),
        ("three_quarter_rear", (-6.35, -7.15, 2.48), (0, -.12, zc), None),
        ("left", (-12, 0, zc), (0, 0, zc), 5.50),
        ("front", (0, 12, zc), (0, 0, zc), 3.36),
        ("rear", (0, -12, zc), (0, 0, zc), 3.36),
        ("top", (0, 0, 12), (0, 0, 0), 5.5),
    ]
    paths = []
    for name, loc, target, ortho in views:
        cam = camera("Cam_" + name, loc, target, ortho, lens=55)
        if name == "top":
            cam.rotation_euler = (0, 0, -pi/2)
        scene.camera = cam
        path = os.path.join(out_dir, f"v740r_{name}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        paths.append(path)
    return paths


def contact_sheet(paths, out_path):
    import numpy as np
    imgs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        imgs.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4))
    h, w = imgs[0].shape[:2]
    cols = 2
    rows = (len(imgs) + 1) // cols
    sheet = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for i, im in enumerate(imgs):
        r, c = divmod(i, cols)
        # blender pixel rows start at the bottom
        sheet[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = im
    out = bpy.data.images.new("sheet", cols * w, rows * h, alpha=True)
    out.pixels = sheet.ravel()
    out.filepath_raw = out_path
    out.file_format = "PNG"
    out.save()


def export_fbx(root, path):
    # Unity's FBX import turns Blender +Y (the car's nose) into -Z; Unity cars face +Z, so turn the
    # root around for the export only.
    root.rotation_euler.z += math.pi
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        o.select_set(o == root or o.parent == root)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"EMPTY", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
        axis_forward="Y", axis_up="Z", mesh_smooth_type="EDGE", use_mesh_modifiers=True,
        add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    root.rotation_euler.z -= math.pi
    bpy.context.view_layer.update()




def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", default=os.getcwd())
    parser.add_argument("--render", action="store_true")
    parser.add_argument("--fbx")
    options = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    out = os.path.abspath(options.out)
    os.makedirs(out, exist_ok=True)
    done = os.path.join(out, "done.txt")
    error = os.path.join(out, "error.txt")
    for marker in (done, error):
        if os.path.exists(marker):
            os.remove(marker)
    try:
        root, objects = build()
        fixed = [o for o in objects if not o.name.startswith(('Wheel_', 'Susp_'))]
        fronts = [o for o in objects if o.name.startswith('Wheel_F')]
        clearances = check_front_clearance(fixed, fronts)
        stats = {}
        for obj in objects:
            obj.data.calc_loop_triangles()
            stats[obj.name] = len(obj.data.loop_triangles)
        with open(os.path.join(out, "v740r_stats.txt"), "w", encoding="utf-8") as report:
            report.writelines(f"{name}: {count}\n" for name, count in stats.items())
            report.write(f"Total triangles: {sum(stats.values())}\n")
            for key, value in dimensions(objects).items():
                report.write(f"{key}: {value:.3f} m\n")
            report.write("Fixed body vs 30 degree steer and 0.30 m bump sweep\n")
            for wheel, margin in clearances.items():
                report.write(f"Front tyre {wheel} certified clearance: at least {margin:.1f} mm\n")
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "vanden_v740r.blend"))
        if options.fbx:
            export_fbx(root, os.path.abspath(options.fbx))
        if options.render:
            paths = render_views(out)
            contact_sheet(paths, os.path.join(out, "v740r_sheet.png"))
        with open(done, "w", encoding="utf-8") as marker:
            marker.write("ok\n")
    except Exception:
        with open(error, "w", encoding="utf-8") as report:
            traceback.print_exc(file=report)
        raise


if __name__ == "__main__":
    main()
