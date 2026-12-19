"""Procedural Vanden V-990X Factory Racing Prototype for RingRunners OSR."""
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

WHEEL_R = 0.38
FRONT_WIDTH, REAR_WIDTH = .30, .40
HALF_TRACK = 0.86
HALF_BASE = 1.50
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
    mat.use_backface_culling = name.startswith("V990X_")
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if name == "V990X_Paint":
        bsdf.inputs["Specular IOR Level"].default_value = .27
    if name == "V990X_Glass":
        bsdf.inputs["Specular IOR Level"].default_value = .36
    if emit:
        bsdf.inputs["Emission Color"].default_value = emit
        bsdf.inputs["Emission Strength"].default_value = 4.0
    mat.diffuse_color = color
    return mat


def build_materials():
    return {
        "Paint": material("V990X_Paint", srgb(PALETTE["Paint"]), 0.34, .17),
        "Ivory": material("V990X_Livery_Ivory", srgb(PALETTE["Ivory"]), 0.4),
        "LiveryDark": material("V990X_Livery_Burgundy", srgb(PALETTE["Paint"]), 0.46),
        "Charcoal": material("V990X_Charcoal", srgb(PALETTE["Charcoal"]), 0.8),
        "Vent": material("V990X_Vent", srgb("1E2024"), 0.45, 0.7),
        "Glass": material("V990X_Glass", srgb("16191D"), 0.19, .3),
        "Tire": material("V990X_Tire", srgb("141516"), 0.95),
        "Cover": material("V990X_WheelCover", srgb("33373C"), 0.55, 0.35),
        "Gunmetal": material("V990X_Gunmetal", srgb("565962"), .32, .66),
        "Titanium": material("V990X_Titanium", srgb("ACABA6"), .32, .76),
        "Gold": material("V990X_Gold", srgb("E7A028"), .28, .68),
        "Emblem": material("V990X_Emblem", srgb("C9C3B4"), 0.4, 0.3),
        "LightWhite": material("V990X_Light_White", srgb("F4F6FF"), 0.3, emit=(1, 1, 1, 1)),
        "LightRed": material("V990X_Light_Red", srgb("C0140F"), 0.3, emit=(1, 0.022, 0.012, 1)),
    }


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


STEER_LIMIT = math.radians(36)
FRONT_BUMP = .08
TYRE_HALF_WIDTH = FRONT_WIDTH / 2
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
    '9': [((0,.53),(.11,.42),(.29,.42),(.29,.79),(.12,1),(0,.88)),
          ((.12,1),(.87,1),(.72,.79),(.29,.79)),
          ((.87,1),(1,.88),(1,.12),(.72,.21),(.72,.79)),
          rect(.29,.42,.72,.60),
          ((0,0),(.88,0),(1,.12),(.72,.21),(0,.21))],
    '1': [((.13,.81),(.38,1),(.84,1),(.84,.81)), rect(.41,0,.84,.81)],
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
    'X': [((0,0),(.26,0),(1,1),(.74,1)), ((0,1),(.26,1),(1,0),(.74,0))]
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

    def patch(self, points, material, normal):
        for b,c in zip(points[1:], points[2:]):
            a = points[0]
            cross = (b-a).cross(c-a)
            if cross.length_squared > 1e-16:
                self.faces.append((material, None, (a,b,c) if cross.dot(normal)>0 else (a,c,b)))

    def loft(self, rows, mat='Paint', tag=None, loop=False, paired_caps=False):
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
                if paired_caps:
                    # Bridge the two lips of a concave foil in pairs. A fan
                    # would fill part of the arch beneath the end section.
                    for j in range(n//2-1):
                        a,b,c,d = cap[j],cap[j+1],cap[-j-2],cap[-j-1]
                        faces.extend(((key,None,(a,b,c)),(key,None,(a,c,d))))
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


def oval(y,w,b,t,n=16,x=0):
    return [(x+w*cos(a),y,(b+t)/2+(t-b)*sin(a)/2) for a in angles(n)]


def tray(mesh, keys, mat='Charcoal', x=0):
    rings = []
    for y,w,b,t in keys:
        d = min((t-b)*.25,w*.25,.016)
        rings.append([(x+u,y,z) for u,z in
                      ((-w+d,b),(w-d,b),(w,b+d),(w,t-d),(w-d,t),
                       (-w+d,t),(-w,t-d),(-w,b+d))])
    mesh.loft(rings,mat)


# Monocoque. Lift the keel behind the front axle for a clear lateral air passage.
def coachwork(body, glass):
    # Y, beam radius, keel, crown, depth of shoulder, ivory outer/inner fractions
    keys = [
        (2.55,.014,.143,.167,.006,.42,0),
        (2.52,.036,.134,.204,.017,.64,0),
        (2.38,.079,.159,.318,.039,.72,0),
        (2.15,.142,.216,.459,.067,.77,0),
        (1.90,.202,.289,.568,.092,.77,0),
        (1.62,.265,.365,.642,.106,.76,0),
        (1.602,.269,.37,.645,.106,.76,.165),
        (1.54,.281,.386,.655,.106,.76,.33),
        (1.37,.318,.427,.674,.108,.77,.54),
        (1.07,.363,.487,.700,.117,.79,.70),
        (.75,.377,.501,.731,.133,.80,.795),
        (.41,.369,.490,.772,.148,.79,.78),
        (.12,.35,.335,.830,.18,.76,.72),
        (-.13,.339,.159,.932,.25,.75,.71),
        (-.31,.317,.147,1.010,.284,.75,.7),
        (-.51,.287,.168,.984,.25,.75,.7),
        (-.82,.226,.35,.865,.169,.75,.7),
        (-1.12,.169,.551,.764,.099,.75,.7),
        (-1.40,.096,.593,.676,.033,.75,.7),
        (-1.48,.055,.59,.64,.018,.75,.7)]
    rows = []
    for y,w,b,t,d,f,g in stations(keys):
        # Reserve two edges of the crown for the forked longitudinal stripe.
        h = g or min(.17,.004+.83*abs(y-1.62))
        r = [(w*u,y,t-d*u*u) for u in (0,h,(h+f)/2,f,.91)]
        r += [(w*u,y,t-(t-b)*v) for u,v in
              ((1,.54),(.967,.74),(.78,.91),(.45,.985),(0,1))]
        rows.append(r+[(-x,y,z) for x,y,z in r[-2:0:-1]])
    def mask(i,j):
        j=min(j,17-j)
        if j<=3:
            return 'stripe' if i<20 and (j in (1,2) or (j==0 and i<10)) else 'deck'
    body.loft(rows,tag=mask)
    # Smoked bubble and rolled, body-colour coaming.
    bubble = [(1.175,.018,.661,.701),(1.11,.089,.640,.749),
              (.91,.165,.607,.846),(.65,.215,.581,.956),(.38,.235,.585,1.014),
              (.14,.226,.614,1.035),(-.044,.186,.699,1.031),
              (-.147,.127,.815,1.009),(-.214,.04,.914,.99)]
    glass.loft([oval(y,w,b,t,20) for y,w,b,t in stations(bubble)],'Glass')
    body.loft([oval(y,w*1.135,b-.019,t-.056,14)
               for y,w,b,t in stations(bubble) if t-b>.08])
    # Ram intake, scalloped lip, and long dorsal fillet.
    body.loft([oval(y,w,b,t,12) for y,w,b,t in stations([
        (-.166,.078,.985,1.254),(-.205,.091,.944,1.27),
        (-.332,.087,.927,1.259),(-.415,.075,.907,1.211),
        (-.55,.053,.877,1.053),(-.82,.036,.792,.899),
        (-1.27,.018,.644,.729),(-1.455,.014,.604,.657)])],
        tag=lambda i,j: 'fin' if j in (0,1,10,11) else 'fin_L' if 4<=j<=7 else None)
    body.loft([oval(y,w,b,t,16) for y,w,b,t in
               [(-.17,.071,1.023,1.248),(-.151,.069,1.025,1.246),
                (-.143,.063,1.034,1.238),(-.144,.058,1.04,1.232),
                (-.165,.055,1.044,1.228)]],
              lambda i,j: ('Paint','Paint','Charcoal','Vent')[i])
    for s in (-1,1):
        body.rod((s*.078,-.30,1.13),(s*.092,-.30,1.13),.016,'Gold',8)


def rounded(points):
    """Closed Catmull-Rom curve sampled in thirds between the defining knots."""
    p = [Vector(a) for a in points]
    for i,b in enumerate(p):
        a,c,d = p[i-1],p[(i+1)%len(p)],p[(i+2)%len(p)]
        yield b
        for t in (1/3,2/3):
            yield b+(c-b)*(t*t*(3-2*t))+.5*t*(1-t)*((1-t)*(c-a)-t*(d-b))


def pod(body,s):
    # Concentric contours, clockwise in side elevation. The outer shoulder rolls
    # down into a deep venturi with a smaller, open throat on the inboard wall.
    throat = [
        (.405,.92,.302),(.416,.861,.37),(.425,.742,.415),(.421,.603,.438),
        (.394,.47,.444),(.364,.377,.436),(.342,.314,.413),(.33,.307,.38),
        (.329,.345,.335),(.334,.429,.281),(.359,.627,.23),(.38,.765,.212),
        (.396,.854,.22),(.401,.904,.254)]
    lip = [
        (.912,.983,.28),(.893,.919,.414),(.848,.72,.512),(.793,.425,.591),
        (.747,.158,.617),(.716,-.014,.597),(.704,-.090,.55),(.705,-.084,.467),
        (.727,.045,.34),(.763,.262,.236),(.807,.511,.181),(.87,.79,.166),
        (.9,.947,.169),(.909,.982,.201)]
    edge = [
        (.799,1.041,.286),(.773,1.013,.506),(.696,.802,.626),(.62,.466,.722),
        (.53,.072,.792),(.421,-.32,.815),(.345,-.671,.759),(.315,-.848,.639),
        (.449,-.695,.406),(.539,-.438,.214),(.62,-.103,.15),(.735,.54,.144),
        (.782,.96,.143),(.802,1.026,.184)]
    small, mouth, rim = [list(rounded(k)) for k in (throat,lip,edge)]
    def mix(a,b,t):
        return a*(1-t)+b*t
    def bore(t):
        return [mix(a,b,t)+Vector((.035*sin(pi*t),0,0)) for a,b in zip(small,mouth)]
    # Separate borders taper the ivory ribbon to fine points at both ends.
    stripe_in, stripe_out = [], []
    for i,(a,b) in enumerate(zip(mouth,rim)):
        u = i/3
        k = max(.014,min(1,(u-1.5)/2.5,(10.5-u)/2))
        for arr,t in ((stripe_in,.027), (stripe_out,.027+.84*k)):
            p = mix(a,b,t)
            p.x += .098*sin(pi*t)*min(1,(a-b).length*2.9)
            arr.append(p)
    back = [Vector((.205,p.y*.92+.018,.45+(p.z-.45)*.89)) for p in rim]
    rows = [small,bore(.46),bore(.84),bore(.97),mouth,stripe_in]
    for t in (.25,.5,.75):
        rows.append([mix(a,b,t)+Vector((min(.045,(a-b).length*.111)*sin(pi*t),0,0))
                     for a,b in zip(stripe_in,stripe_out)])
    rows += [stripe_out,rim]
    # Roll the shoulder into the spine. Two lips converge at the ends of
    # the recessed scoop on top of each pod.
    for k in range(5):
        row = []
        for j,(a,b) in enumerate(zip(rim,back)):
            widths = (.014,.014,.014,.014,.014,.135,.23,.304,.337,.327,.29,.218,.123,.052,.014)
            width = widths[min(j,14)]
            f = (.39-width,.39-width*.69,.39,.39+width*.69,.39+width)[k]
            p = mix(a,b,f)
            row.append(p+Vector((0,0,.036*sin(pi*f)-width*(0,.155,.20,.155,0)[k])))
        rows.append(row)
    rows.append(back)
    def finish(i,j):
        if i<3 or i==16 or (11<=i<=14 and 4<=j<14):
            return 'Vent'
        return 'Charcoal' if i>=10 and (23<=j<=39 or j<3) else 'Paint'
    body.loft([[(s*x,y,z) for x,y,z in row] for row in rows],
              finish,lambda i,j: ('pod'+str(s)) if 5<=i<=8 and 4<=j<32 else None, True)

    # Outer buttress behind the wheel, curling back into the sill.
    body.loft([oval(y,w,b,t,14,s*x) for y,x,w,b,t in stations([
        (1.058,.865,.138,.12,.688),(.987,.852,.14,.115,.604),
        (.917,.844,.115,.124,.458),(.87,.84,.082,.141,.261),
        (.811,.842,.035,.149,.175)])])


def front_fairing(body, s):
    """Sweep a cambered shell from the cockpit shoulder over the wheel.

    Each span station specifies the leading lip, arch soffit and trailing
    lip as (Y,Z), then the crown thickness. The long inboard tail dives
    into the sidepod. The outboard chord rolls off to a rounded tip.
    """
    sections = [
        # X    front Y/Z   high Y/Z    rear Y/Z    thickness
        (.232, 1.476,.533, 1.16,.546, .808,.508, .059),
        (.304, 1.423,.546, 1.21,.562, .785,.517, .071),
        (.376, 1.400,.566, 1.26,.591, .758,.538, .083),
        (.433, 1.407,.602, 1.30,.634, .746,.551, .091),
        (.482, 1.445,.663, 1.36,.685, .750,.557, .094),
        (.525, 1.520,.72,  1.42,.738, .766,.56,  .094),
        (.570, 1.615,.774, 1.46,.797, .795,.556, .093),
        (.617, 1.718,.791, 1.48,.839, .841,.545, .092),
        (.666, 1.806,.786, 1.49,.865, .903,.539, .091),
        (.723, 1.865,.768, 1.50,.875, .963,.557, .088),
        (.794, 1.894,.753, 1.50,.88, 1.002,.588, .083),
        (.86,  1.9,  .748, 1.50,.881,1.037,.629, .079),
        (.927, 1.889,.745, 1.50,.878,1.088,.685, .072),
        (.98,  1.851,.739, 1.50,.874,1.145,.744, .06),
        (1.014,1.799,.770, 1.50,.871,1.203,.777, .045),
        (1.035,1.723,.814, 1.50,.866,1.281,.82,  .031),
        (1.044,1.63, .849, 1.50,.865,1.374,.851, .015),
        (1.046,1.552,.864, 1.50,.866,1.449,.865, .006),
    ]
    rows = []
    for x,fy,fz,cy,cz,ry,rz,d in sections:
        def profile(u, upper):
            y,z = (fy,fz) if u>0 else (ry,rz)
            t = abs(u)
            # Hold the arch high over the bumped cylinder, then roll down
            # rapidly behind it. Taper both skins into the rolled lips.
            h = cz + (z-cz)*t**(2.55 if u<0 else 2.5)
            if upper:
                h += d*(.12+.88*math.sqrt(max(0,1-t*t)))
            return (s*x,cy+(y-cy)*t,h)
        samples = (1,.958,.815,.59,.31,0,-.245,-.474,-.681,-.849,-.955,-1)
        row = [profile(u,True) for u in samples]
        row += [profile(u,False) for u in reversed(samples)]
        rows.append(row)
    body.loft(rows,lambda i,j:'Charcoal' if 12<=j<=22 else 'Paint',paired_caps=True)


def front_aero(body):
    tray(body,[(2.558,.048,.066,.085),(2.525,.155,.064,.102),
               (2.425,.378,.065,.111),(2.318,.671,.066,.111),
               (2.225,.829,.067,.109),(2.126,.933,.067,.109),
               (2.027,1.003,.067,.11),(1.949,1.026,.069,.112)])
    # Inner spar under the nose and vertical splitter fences.
    tray(body,[(2.47,.026,.09,.175),(2.16,.051,.094,.29),
               (1.97,.057,.099,.361)],'Vent')
    for s in (-1,1):
        # Inverted foil across the deep channel.
        body.loft([[(s*x,y+c*u,z+c*v) for u,v in
                    ((.5,0),(.46,.05),(.24,.083),(-.13,.066),(-.5,-.01),
                     (-.18,.008),(.23,.015),(.45,-.024))]
                   for x,y,z,c in [(.03,2.26,.218,.301),(.19,2.193,.271,.31),
                                  (.39,2.124,.255,.312),(.58,2.086,.208,.272),
                                  (.827,2.064,.154,.218)]],'Charcoal')
        tray(body,[(2.272,.006,.096,.247),(1.994,.006,.097,.246)],'Gunmetal',s*.389)
        # Swept, rising front end fences. Ivory slash twists up with the surface.
        rings = []
        for y,x,w,t,f,g in stations([
                (2.292,.686,.009,.124,.38,.41),(2.23,.779,.049,.208,.35,.72),
                (2.156,.861,.082,.306,.23,.86),(2.078,.904,.118,.372,.19,.74),
                (2.006,.879,.13,.435,.43,.61),(1.943,.841,.102,.533,.83,.85)]):
            row = [(s*(x+w*cos(a)),y,.101+(t-.101)*sin(a)) for a in
                   (0,.09,f*pi/2,(f+g)*pi/4,g*pi/2,1.49,1.84,2.25,2.75,pi)]
            rings.append(row)
        body.loft(rings,tag=lambda i,j:'fence'+str(s) if j in (2,3) else None)
        # Narrow running lights follow the curved leading shoulders.
        body.loft([oval(row[1][1],.004,row[1][2]-.005,row[1][2]+.005,6,row[1][0])
                   for row in rings[2:6]],'LightWhite')
        front_fairing(body,s)
        # Independent upper and lower links below the open channel.
        for z in (.352,.499):
            for y in (1.23,1.8):
                body.rod((s*.091,y,max(.461,z+.035)),(s*.475,1.50,z),.022,'Titanium',6,.014)
        body.rod((s*.47,1.5,.33),(s*.47,1.5,.541),.024,'Gunmetal',8)
        body.rod((s*.475,1.50,.37),(s*.487,1.50,.37),.058,'Gunmetal',10)


# Flat plank, raised diffuser roof and five vertical vanes.
def floor_and_gearbox(body):
    tray(body,[(1.965,.235,.079,.132),(1.3,.279,.072,.142),
               (1.066,.425,.066,.148),(1.052,.964,.065,.154),
               (.897,.99,.064,.154),(.615,.915,.064,.157),(.21,.825,.064,.159),
               (-.21,.738,.064,.155),(-.64,.665,.064,.143),
               (-1.04,.604,.064,.125),(-1.44,.534,.064,.125),
               (-1.65,.503,.096,.149),(-1.88,.489,.175,.219),(-2.09,.49,.196,.226)])
    for x in (-.48,-.245,0,.245,.48):
        tray(body,[(-1.49,.009,.066,.12),(-1.8,.009,.066,.178),
                   (-2.09,.007,.066,.219)],'Charcoal',x)
    for s in (-1,1):
        body.rod((s*.40,-.57,.147),(s*.182,-1.016,.379),.028,'Titanium',8)
        # Outboard longitudinal casings and bright clamping bands.
        body.loft([oval(y,r,.388-r,.388+r,14,s*.209) for y,r in [
            (-.656,.112),(-.754,.169),(-.88,.177),(-1.024,.154),
            (-1.157,.118),(-1.266,.084),(-1.383,.068)]],'Gunmetal')
        for y,r in ((-.756,.176),(-.883,.18),(-1.047,.155),(-1.216,.109)):
            body.rod((s*.209,y,.388),(s*.209,y-.023,.388),r,'Titanium',14)
    body.loft([oval(y,w,b,t,12) for y,w,b,t in [
        (-.564,.269,.13,.66),(-.844,.255,.135,.639),(-1.016,.239,.152,.594),
        (-1.228,.208,.17,.606),(-1.51,.198,.138,.596),(-1.69,.144,.17,.511),
        (-1.942,.078,.209,.401),(-2.095,.059,.216,.341)]],'Gunmetal')
    # Cast transaxle with stepped collars.
    for s in (-1,1):
        body.loft([[(s*x,-1.50+r*cos(a),.38+r*sin(a)) for a in angles(12)]
                   for x,r in [(.128,.208),(.197,.203),(.242,.162),(.261,.155),
                               (.264,.111),(.297,.105)]],'Gunmetal')
        body.rod((s*.252,-1.5,.38),(s*.273,-1.5,.38),.155,'Titanium',12)
    tray(body,[(-2.05,.066,.216,.351),(-2.107,.066,.216,.351)],'Vent')
    tray(body,[(-2.106,.055,.228,.339),(-2.11,.055,.228,.339)],'LiveryDark')
    for i in (-1,0,1):
        for j in (-1,0,1):
            x,z=.035*i,.283+.035*j
            body.rod((x,-2.109,z),(x,-2.117,z),.012,'LightRed',6)


def suspension(body,s):
    def link(a,b,r,mat='Titanium',n=8,end=None):
        body.rod((s*a[0],*a[1:]),(s*b[0],*b[1:]),r,mat,n,end)
    # Half shaft, upright, double wishbone and track link.
    link((.259,-1.5,.38),(.695,-1.5,.38),.041,'Gunmetal',10)
    link((.583,-1.5,.38),(.674,-1.5,.38),.114,'Gunmetal',12)
    link((.63,-1.5,.38),(.653,-1.5,.38),.121,'Titanium',12)
    link((.613,-1.5,.22),(.614,-1.5,.58),.043,'Gunmetal')
    for z in (.24,.527):
        for y in (-1.087,-1.793):
            link((.124,y,z-.023),(.617,-1.5,z),.021,'Titanium',7,.014)
        link((.56,-1.50,z),(.64,-1.5,z),.034,'Gold')
    link((.115,-1.815,.343),(.60,-1.585,.379),.014)
    link((.185,-1.09,.658),(.6,-1.454,.501),.023,'Titanium')
    # Spring wound around the inclined damper axis.
    a,b = Vector((s*.238,-1.133,.638)),Vector((s*.508,-1.372,.535))
    axis = (b-a).normalized()
    u = axis.cross(Vector((0,0,1))).normalized()
    v = axis.cross(u)
    body.rod(a,b,.034,'Vent')
    body.rod(a,a+axis*.031,.064,'Gold',10)
    body.rod(b,b-axis*.031,.064,'Gold',10)
    coil = []
    for i in range(46):
        f = i/45
        t = tau*5*f
        radial = u*cos(t)+v*sin(t)
        c = a.lerp(b,.09+.82*f)+radial*.05
        coil.append([c+.011*(radial*cos(q)+axis*sin(q)) for q in angles(6)])
    body.loft(coil,'Gold')


def tail(body):
    # Arched main plane with a round leading edge and a thin upswept exit.
    foil = [(-1.836,1.101),(-1.854,1.131),(-1.905,1.148),(-2.011,1.154),
            (-2.112,1.159),(-2.185,1.169),(-2.185,1.151),(-2.094,1.118),
            (-1.98,1.082),(-1.90,1.072),(-1.853,1.081)]
    body.loft([[(x,-2+.78*(y+2)+.045*x*x,z+.016*x*x) for y,z in foil]
               for x in (-.918,-.77,-.491,-.36,0,.36,.491,.77,.918)],
              tag=lambda i,j:'wing' if 1<=j<=4 else None)
    for s in (-1,1):
        # Twin swan-neck pillars rising from the rear uprights.
        rows=[]
        for z,x,y,w,d in [
                (.512,.549,-1.473,.077,.097),(.593,.538,-1.505,.067,.102),
                (.681,.513,-1.573,.05,.087),(.844,.482,-1.692,.039,.079),
                (.981,.481,-1.789,.04,.081),(1.04,.50,-1.847,.049,.105),
                (1.076,.534,-1.927,.068,.119),(1.115,.547,-1.986,.105,.119)]:
            rows.append([(s*(x+w*cos(a)),y+d*sin(a),z) for a in angles(10)])
        body.loft(rows)
        # Rounded endplates. Ivory runs diagonally from the lower front edge.
        rows=[]
        for y,b,t,k in stations([
            (-1.749,1.029,1.059,.04),(-1.77,.967,1.10,.20),
            (-1.827,.897,1.144,.32),(-1.921,.863,1.177,.428),
            (-2.035,.881,1.20,.573),(-2.14,.959,1.212,.72),
            (-2.207,1.074,1.207,.829),(-2.222,1.154,1.191,.93)]):
            rows.append([(s*(.923+dx),y,b+(t-b)*u) for dx,u in
                         ((-.005,0),(.008,0),(.016,.025),(.019,k),
                          (.016,.968),(.008,1),(-.005,1),(-.012,.953),(-.012,.043))])
        body.loft(rows,lambda i,j:'Charcoal' if j in (0,5) else 'Paint',
                  lambda i,j:'plate'+str(s) if j==3 else None)


def wheel_geometry(s,half):
    mesh = Panels()
    # Revolved slick, radiused shoulder, recessed rim and dished brake shadow.
    profile = [(-half,.236),(-half,.333),(-half+.011,.362),(-half+.038,.38),
               (half-.038,.38),(half-.011,.362),(half,.333),(half,.25),
               (half-.004,.234),(half-.004,.215),(half-.064,.202),(half-.068,.08)]
    mats = ['Tire']*7+['Cover','Titanium','Cover','Vent']
    rows = [[(s*x,r*cos(t),r*sin(t)) for t in angles(48)] for x,r in profile]
    # Add centres for the two circular faces; keep tread and rims on shared rings.
    rows.insert(0,[(s*(-half+.001),.066*cos(t),.066*sin(t)) for t in angles(48)])
    mesh.loft(rows,lambda i,j: (['Cover']+mats)[i])
    for t in angles(9):
        mesh.loft([[(s*(half-d),r*cos(t)-w*sin(t),r*sin(t)+w*cos(t))
                    for d,w in ((.016,-a),(.016,a),(.06,a),(.06,-a))]
                   for r,a in ((.051,.016),(.218,.019))],'Gunmetal')
    for start,stop,r,mat,count in [(.075,.014,.084,'Cover',16),(.017,.011,.072,'Titanium',16),
                                    (.012,.002,.054,'Gold',8),(.003,0,.033,'Gunmetal',12)]:
        mesh.rod((s*(half-start),0,0),(s*(half-stop),0,0),r,mat,count)
    return mesh


def livery_geometry(body):
    decals = Panels()
    # Copy the marked strips exactly (including their triangulation).
    for _,group,tri in body.faces:
        if group in (None,'deck','wing','fin','fin_L'):
            continue
        if group=='stripe':
            shift = Vector((0,0,.0011))
        else:
            s = -1 if '-' in group else 1
            shift = Vector((s*.0013,0,.0009 if 'plate' not in group else 0))
        decals.faces.append(('Ivory',None,tuple(p+shift for p in tri)))

    def mark(group, project, offset, outlines, mat='LiveryDark'):
        for shape in outlines:
            paint_profile(decals,body,{group},shape,project,offset,mat)

    # Rotate around the decal centre (0, .533) so digit tops face the nose.
    mark('stripe',lambda p:(p.x,2*.533-p.z),(0,0,.0024),
         lettering('91',.201,.112,-.1005,.477,.24))
    for s in (-1,1):
        mark('stripe',top_projection,(0,0,.0023),
             [[(0,2.253),(s*.078,2.144),(s*.021,2.176)]])
        # Local reading direction reverses on the far side.
        mark('pod'+str(s),lambda p:(s*(p.y+.415),p.z-.43*abs(p.x)+.138*(p.y+.415)),(s*.003,0,.0017),
             lettering('91',.294,.248,-.147,.1,.24))
        mark('plate'+str(s),lambda p:(s*(p.y+1.992),p.z),(s*.0027,0,0),
             lettering('V-990X',.162,.034,-.081,1.076))
        for arm in (-1,1):
            mark('fin' if s==1 else 'fin_L',side_projection,(s*.0016,0,0),
                 [[(-.293,1.058),(-.293+.076*arm,1.112),(-.293+.037*arm,1.11)]],'Emblem')
        mark('deck',top_projection,(0,0,.0016),
             [[(s*.066,-.585),(s*.115,-.565),(s*.025,-.692)]],'Emblem')
    mark('wing',top_projection,(0,0,.0014),
         lettering('VANDEN',.67,.096,-.335,-2.053,.13),'Ivory')
    return decals


def geometry():
    body, glass = Panels(), Panels()
    coachwork(body,glass)
    front_aero(body)
    floor_and_gearbox(body)
    for s in (-1,1):
        pod(body,s)
        suspension(body,s)
    tail(body)
    return body, glass, livery_geometry(body)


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
    paint_id = donor.materials.find("V990X_Paint")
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


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    m = build_materials()

    skin, bubble, graphics = geometry()
    body = skin.object('Body',m)
    canopy = bubble.object('Canopy',m)
    livery = graphics.object('Livery',m)
    wheels = []
    for axle,y,w in [('F', HALF_BASE, FRONT_WIDTH), ('R', -HALF_BASE, REAR_WIDTH)]:
        for side,s in [('L',-1),('R',1)]:
            wheel = wheel_geometry(s,w/2).object('Wheel_'+axle+side,m)
            wheel.location = (s*HALF_TRACK,y,WHEEL_R)
            wheels.append(wheel)
    for mesh_obj in (body, canopy, *wheels):
        smooth_mesh(mesh_obj)
    match_livery_normals(livery, body)
    root = bpy.data.objects.new("V990X", None)
    bpy.context.scene.collection.objects.link(root)
    shift = Matrix.Translation((0, 0, -BODY_ORIGIN_HEIGHT))
    for obj in (body, canopy, livery):
        obj.data.transform(shift)
        obj.parent = root
    for wheel in wheels:
        wheel.location.z -= BODY_ORIGIN_HEIGHT
        wheel.parent = root
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    return root, [body, canopy, livery, *wheels]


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
            vertices = [v.co - origin for v in obj.data.vertices]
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
    floor_mat = material("V990X_Floor", (0.55, 0.56, 0.58, 1), 0.9)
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
    zc = 0.55 - BODY_ORIGIN_HEIGHT
    views = [
        ("front", (0, 12, zc), (0, 0, zc), 3.4),
        ("side", (12, .17, zc), (0, .17, zc), 5.4),
        ("top", (0, .17, 12), (0, .17, 0), 7.95),
        ("rear", (0, -12, zc), (0, 0, zc), 3.4),
        ("three_quarter", (6.2, 6.6, 2.6), (0, 0.15, 0.15), None),
        ("three_quarter_rear", (-5.6, -6.8, 2.4), (0, -0.1, 0.15), None),
    ]
    paths = []
    for name, loc, target, ortho in views:
        cam = camera("Cam_" + name, loc, target, ortho, lens=55)
        if name == "top":
            cam.rotation_euler = (0, 0, 0)  # +Y up, as in the turnaround
        scene.camera = cam
        path = os.path.join(out_dir, f"v990x_{name}.png")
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
        clearances = check_front_clearance(objects[:3], objects[3:5])
        stats = {}
        for obj in objects:
            obj.data.calc_loop_triangles()
            stats[obj.name] = len(obj.data.loop_triangles)
        with open(os.path.join(out, "v990x_stats.txt"), "w", encoding="utf-8") as report:
            report.writelines(f"{name}: {count}\n" for name, count in stats.items())
            report.write(f"Total triangles: {sum(stats.values())}\n")
            for wheel, margin in clearances.items():
                report.write(f"Front tyre {wheel} certified clearance: at least {margin:.1f} mm\n")
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "vanden_v990x.blend"))
        if options.fbx:
            export_fbx(root, os.path.abspath(options.fbx))
        if options.render:
            paths = render_views(out)
            contact_sheet([paths[i] for i in (4, 1, 0, 2)], os.path.join(out, "v990x_sheet.png"))
        with open(done, "w", encoding="utf-8") as marker:
            marker.write("ok\n")
    except Exception:
        with open(error, "w", encoding="utf-8") as report:
            traceback.print_exc(file=report)
        raise


if __name__ == "__main__":
    main()
