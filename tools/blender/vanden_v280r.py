"""Procedural Vanden V-280R Enclosed Racing Motorcycle for RingRunners OSR."""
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
    mat.use_backface_culling = name.startswith("V280R_")
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if name == "V280R_Paint":
        bsdf.inputs["Specular IOR Level"].default_value = .27
    if name == "V280R_Glass":
        bsdf.inputs["Specular IOR Level"].default_value = .36
    if emit:
        bsdf.inputs["Emission Color"].default_value = emit
        bsdf.inputs["Emission Strength"].default_value = 4.0
    mat.diffuse_color = color
    return mat


def build_materials():
    mats = {
        "Paint": material("V280R_Paint", srgb(PALETTE["Paint"]), 0.34, .17),
        "Ivory": material("V280R_Livery_Ivory", srgb(PALETTE["Ivory"]), 0.4),
        "LiveryDark": material("V280R_Livery_Burgundy", srgb(PALETTE["Paint"]), 0.46),
        "Charcoal": material("V280R_Charcoal", srgb(PALETTE["Charcoal"]), 0.8),
        "Vent": material("V280R_Vent", srgb("1E2024"), 0.45, 0.7),
        "Glass": material("V280R_Glass", srgb("101721"), 0.49, 0.0),
        "Tire": material("V280R_Rubber", srgb("141516"), 0.95),
        "Cover": material("V280R_WheelDisc", srgb("33373C"), 0.55, 0.35),
        "Gunmetal": material("V280R_Gunmetal", srgb("565962"), .32, .66),
        "Titanium": material("V280R_Titanium", srgb("ACABA6"), .32, .76),
        "Visor": material("V280R_Visor",srgb("0B0E15"),.105,.38),
        "Gold": material("V280R_Spring", srgb("E69B30"), .28, .68),
        "LightWhite": material("V280R_Headlight", srgb("F4F6FF"), 0.3, emit=(1, 1, 1, 1)),
        "LightRed": material("V280R_TailLight", srgb("C0140F"), 0.3, emit=(1, 0.022, 0.012, 1)),
    }
    glass = mats["Glass"]
    glass.surface_render_method = 'BLENDED'
    shader = glass.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Alpha"].default_value = .79
    shader.inputs["Roughness"].default_value = .18
    glass.diffuse_color = (*srgb("101721")[:3], .79)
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
                       and (obj.name == 'Rider' or
                            edge.link_faces[0].material_index == edge.link_faces[1].material_index))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def match_livery_normals(livery, body):
    """Sample the painted shell's split normals on the separate decal mesh."""
    donor = body.data
    donor.calc_loop_triangles()
    verts = [v.co for v in donor.vertices]
    paint_id = donor.materials.find("V280R_Livery_Ivory")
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




BASE = .795
ROAD = Vector((0, 0, BODY_ORIGIN_HEIGHT))
AXIS = Vector((0, -sin(math.radians(12)), cos(math.radians(12))))
AXLES = {'F': (BASE, .36, .15), 'R': (-BASE, .37, .19)}

# Y, beam radius, keel, shoulder, crown. Wheel wells rise into both ends.
SECTIONS = [
    (.665,.014,.774,.781,.788), (.636,.132,.747,.770,.803),
    (.535,.230,.699,.734,.858), (.425,.272,.590,.677,.916),
    (.365,.286,.355,.635,.945), (.31,.302,.204,.613,.967),
    (.20,.336,.134,.612,1.009), (.04,.371,.108,.646,1.058),
    (-.16,.389,.111,.727,1.091), (-.32,.386,.149,.802,1.086),
    (-.385,.379,.281,.830,1.075), (-.44,.367,.551,.852,1.060),
    (-.53,.345,.674,.875,1.033), (-.66,.313,.743,.885,.981),
    (-.80,.269,.767,.860,.915), (-.935,.207,.737,.803,.836),
    (-1.012,.156,.689,.748,.767), (-1.060,.098,.659,.695,.710),
    (-1.078,.013,.653,.661,.668),
]


def roof(y,a,s):
    # Reparameterise length along the roof. The entire aft window edge
    # follows one station, swept back around the shoulders of the pilot.
    # At the shared seam u=0, so displacement must be maximal on BOTH
    # surfaces. The smoothstep falls to zero at either end of the bike.
    u = min(1,abs(y+.16)/(.796 if y>-.16 else .918))
    weight = (1-u)**2*(1+2*u)
    v = y-weight*(.354*sin(a)+.048*sin(2*a)*cos(a))
    w,_,h,t = station_at(SECTIONS,v)
    return (s*.88*w*cos(a),v,h+(t-h)*sin(a))


def shell(body, glass):
    rows = list(stations(SECTIONS, 4))
    for s in (-1, 1):
        grid = []
        for y,w,b,h,t in rows:
            # Roll the keel into a nearly vertical number panel, then
            # tuck the shoulder under the uninterrupted elliptical roof.
            row = []
            for u,f in [(0,0),(.025,.22),(.09,.41),(.20,.56),(.31,.69),
                        (.34,.73),(.39,.79),(.44,.85),(.47,.88),(.53,.93),
                        (.56,.95),(.68,.99),(.79,1),(.90,.98),(.97,.93),(1,.88)]:
                z = b+(h-b)*u
                x = min(w*f, .56*z) - max(0, .032-abs(w*f-.56*z))**2/.128
                # Return the outer skirt down either flank of the wheel well.
                if y < -.44:
                    drop = .077*sin(pi*min(1,(-y-.44)/.638))**2
                    z -= drop*sin(pi*u)**.8 * min(1,(x/.193)**5)
                row.append((s*x,y,z))
            # Converge both ivory bands to a fine point at the nose and
            # tail. Move their shared edges along the existing section.
            end = max(0,(y-.22)/.145,(-y-.54)/.395)
            if 0 < end < 1.35:
                blend = min(1,end)**2 * (1-max(0,end-1)/.35)
                section = row[:]
                for j in range(8,15):
                    pos = j + (11-j)*.96*blend
                    k = int(pos)
                    row[j] = tuple(Vector(section[k]).lerp(Vector(section[k+1]),pos-k))
            # Recess the intake bed behind the two rolled lips.
            if -.04 < y < .27:
                for j in (6,7):
                    x,_,z = row[j]
                    row[j] = (x-s*.025,y,z)
            for k in range(1,15):
                a = k*pi/28
                row.append(roof(y,a,s))
            grid.append(row)
        for i,(a,c) in enumerate(zip(grid,grid[1:])):
            y = (a[0][1]+c[0][1])/2
            for j in range(len(a)-1):
                panel = body
                mat = 'Paint'
                if j < 4:
                    mat = 'Charcoal'
                elif 5 <= j <= 7 and -.04 < y < .27:
                    mat = 'Vent'
                    if j == 6:
                        body.rod(a[j],a[j+1],.0025,'Gunmetal',6)
                elif -.935 < y < .365 and (10 <= j <= 13 or j == 8):
                    mat = 'Ivory'
                elif j >= 15 and -.16 < y < .636:
                    panel,mat = glass,'Glass'
                pts = [Vector(p) for p in (a[j],a[j+1],c[j+1],c[j])]
                normal = (pts[1]-pts[0]).cross(pts[3]-pts[0])*s
                panel.patch(pts,mat,normal,s if mat == 'Ivory' else None)
        for row,d in ((grid[0],1),(grid[-1],-1)):
            body.patch(row,'Paint',(0,d,0))
    # Set a narrow lens in the forward lip below the glazing.
    for y,z,w,d,r,mat in ((.666,.779,.117,-.024,.005,'LightWhite'),
                           (-1.079,.662,.096,.021,.009,'LightRed')):
        body.loft([[(w*u,y+d*u*u+.005*cos(a),z+(.029 if d>0 else -.011)*u*u
                      +r*sin(a)*(1-.46*u*u)) for a in angles(8)]
                   for u in (i/10 for i in range(-10,11))],
                  lambda i,j: mat if d>0 or j in (0,7) else 'Paint')


GLYPHS.update({
    '2': [rect(0,.8,1,1),rect(.78,.42,1,.8),rect(0,.4,.78,.59),
          rect(0,.2,.22,.4),rect(0,0,1,.2)],
    '8': GLYPHS['0']+[rect(.22,.41,.78,.59)],
    '#': [rect(.2,0,.36,1),rect(.64,0,.8,1),rect(0,.25,1,.4),rect(0,.6,1,.75)],
})


def graphics(body):
    decals = Panels()
    for s in (-1,1):
        for word,center,w,h,z in [('#28',.048,.294,.100,.453),
                                  ('VANDEN',-.234,.252,.046,.600),
                                  ('V-280R',-.234,.198,.034,.547)]:
            for stroke in lettering(word,w,h,-w/2,0,.17):
                profile = [(center+s*u,z+v-.29*s*u) for u,v in stroke]
                paint_profile(decals,body,{s},profile,side_projection,(s*.0008,0,0),'LiveryDark')
    return decals


def wheel(radius,half):
    mesh = Panels()
    # The rim stays narrow inside the shoulder. Each entry gives the
    # material of the following annulus, travelling from hub to tread.
    profile = [
        (.032,.031,'Vent'),(.032,.048,'Gunmetal'),(.057,.055,'Titanium'),
        (.062,.060,'Cover'),(.063,.073,'Vent'),(.057,.076,'Vent'),
        (.057,.082,'Gunmetal'),(.071,.088,'Cover'),(.074,.113,'Gunmetal'),
        (.076,.119,'Vent'),(.071,.122,'Cover'),(.081,.154,'Gunmetal'),
        (.084,.161,'Vent'),(.078,.166,'Cover'),(.080,.178,'Titanium'),
        (.085,.182,'Gunmetal'),(.085,.190,'Vent'),(.085,.195,'Tire')]
    # Circular crown with a tangent shoulder fillet. Reach the widest
    # point at a vertical tangent, then roll back to the narrow bead.
    crown = 1.12*half
    fillet = .14*half
    join = math.asin((half-fillet)/(crown-fillet))
    shoulder = radius-crown+(crown-fillet)*cos(join)
    for f,g in ((.28,.06),(.60,.19),(.84,.42),(.96,.68)):
        profile.append((.085+(half-.085)*f,.195+(shoulder-.195)*g,'Tire'))
    for i in range(4):
        a = pi/2+(join-pi/2)*i/4
        profile.append((half-fillet+fillet*sin(a),shoulder+fillet*cos(a),'Tire'))
    for i in range(12):
        a = join*(1-i/11)
        profile.append((crown*sin(a),radius-crown+crown*cos(a),'Tire'))
    rings = [(-x,r) for x,r,_ in profile[:-1]]+[(x,r) for x,r,_ in reversed(profile)]
    bands = [m for _,_,m in profile[:-1]]
    mesh.loft([[(x,r*cos(a),r*sin(a)) for a in angles(64)] for x,r in rings],
              lambda i,j: (bands+bands[::-1])[i])
    for s in (-1,1):
        # Recessed hex drive inside the raised bearing race.
        mesh.rod((s*.030,0,0),(s*.043,0,0),.029,'Gunmetal',24)
        mesh.rod((s*.042,0,0),(s*.046,0,0),.018,'Vent',6)
    return mesh


def boss(mesh,s,y,z,start,end,r):
    # Stepped bearing, bright washer and dark hex socket.
    for a,b,k,m,n in [(start,end-.012,1,'Gunmetal',20),
                      (end-.012,end-.005,.78,'Titanium',20),
                      (end-.005,end,.57,'Cover',12),
                      (end,end+.002,.31,'Vent',6)]:
        mesh.rod((s*a,y,z),(s*b,y,z),r*k,m,n)


def steering():
    mesh = Panels()
    hub = Vector((0,BASE,.36))
    rows = []
    for i in range(29):
        a = -.94+1.66*i/28
        row = []
        for depth,order in ((0,range(-8,9)),(.011,range(8,-9,-1))):
            for k in order:
                t = k*.165
                r = .253+(.147-depth)*cos(t)
                row.append(hub+Vector(((.18-depth)*sin(t),r*sin(a),r*cos(a))))
        rows.append(row)
    # Close the arched lips across their thickness. A triangle fan here
    # would put a flat web straight through the crown of the slick.
    def lip(row,last):
        for j in range(16):
            yield row[j],row[j+1],row[-j-2]
            yield row[j],row[-j-2],row[-j-1]
    mesh.loft(rows,lambda i,j: 'Paint' if j<16 else 'Charcoal',cap_profile=lip)
    mesh.rod((-.15,BASE,.36),(.15,BASE,.36),.059,'Gunmetal',24)
    for s in (-1,1):
        upright(mesh,s)
    return mesh


def machined_plate(mesh,outer,inner,locate,depth):
    # Sweep a bevelled section from the slot wall to the outer edge and
    # back. Both faces share the through-hole, including its inner chamfer.
    profile = [(0,-.77),(0,.77),(.12,1),(.87,1),(1,.75),
               (1,-.75),(.87,-1),(.12,-1)]
    rows = []
    for blend,offset in profile:
        row = []
        for (y,z),(u,v) in zip(outer,inner):
            row.append(locate(u+(y-u)*blend,v+(z-v)*blend,offset*depth))
        rows.append(row)
    bands = ['Vent','Titanium','Gunmetal','Titanium','Gunmetal',
             'Titanium','Gunmetal','Titanium']
    mesh.loft(rows,lambda i,j:bands[i],loop=True)


def upright(mesh,s):
    # Rounded triangular forging with a tommy hole between its three lugs.
    corners = [(.868,.383),(.818,.299),(.628,.347),(.605,.416),
               (.675,.586),(.747,.592),(.790,.477)]
    perimeter = []
    for i,(y,z) in enumerate(corners):
        a,b = corners[i-1],corners[(i+1)%len(corners)]
        for j in range(5):
            t = j/5
            perimeter.append(tuple(m+.5*((1-t)**2*(p-m)+t*t*(q-m))
                                   for p,m,q in zip(a,(y,z),b)))
    hole = [(.712+.44*(y-.712),.426+.44*(z-.426)) for y,z in perimeter]

    def place(y,z,d):
        x = min(.188,.137+.31*(z-.36)+.10*(BASE-y))
        return (s*(min(x,.598*z-.029)+d),y,z)

    machined_plate(mesh,perimeter,hole,place,.029)
    beam(mesh,s,[(.707,.551,.184,.027,.036),(.686,.614,.181,.023,.037),
                 (.667,.642,.162,.022,.026)],'Titanium')
    boss(mesh,s,BASE,.36,.103,.177,.074)
    boss(mesh,s,.707,.554,.156,.238,.048)
    # Mudguard bridge lands on the rolled outer return.
    boss(mesh,s,.674,.637,.157,.207,.030)
    boss(mesh,s,.650,.398,.129,.206,.035)
    if s<0:
        eye(mesh,Vector((-.235,.707,.554)))


def eye(mesh,p):
    mesh.rod(p-Vector((.015,0,0)),p+Vector((.014,0,0)),.033,'Gunmetal',16)
    mesh.rod(p-Vector((.023,0,0)),p-Vector((.014,0,0)),.020,'Titanium',8)
    mesh.rod(p-Vector((.025,0,0)),p-Vector((.023,0,0)),.010,'Vent',6)


def leading_arm(arm):
    # Arch around the swept tyre shoulder, keeping the lower flange
    # inside the lean envelope. The slot follows the centre of the arch.
    spine = [(.680,.270,.542),(.652,.294,.564),(.612,.302,.558),
             (.565,.297,.525),(.510,.282,.516),(.450,.236,.462),(.415,.219,.448)]

    def place(y,h,d):
        x,z = station_at(spine,y)
        return (min(x,.598*(z+h)-.035)+d,y,z+h)

    def rounded(y,w,h):
        def power(x):
            return math.copysign(abs(x)**.53,x)
        return [(y+w*power(cos(t)),h*power(sin(t))) for t in angles(40)]

    machined_plate(arm,rounded(.545,.122,.063),rounded(.548,.073,.023),
                    place,.035)
    beam(arm,1,[(.628,.570,.299,.033,.060),(.652,.564,.294,.033,.055),
                (.718,.488,.239,.033,.066),(BASE,.36,.140,.037,.071)],'Gunmetal')

    # Steering relay on the opposite side. The outboard ball belongs to
    # Steer_F, the inboard eye and turnbuckle belong to the arm.
    beam(arm,-1,[(.450,.462,.236,.035,.055),(.477,.504,.254,.042,.064),
                 (.504,.572,.294,.038,.068),(.568,.574,.299,.035,.058)],'Gunmetal')
    boss(arm,-1,.568,.618,.262,.338,.047)
    start,end = Vector((-.333,.568,.618)),Vector((-.235,.707,.554))
    eye(arm,start)
    arm.rod(start,end,.019,'Titanium',16)
    arm.rod(start.lerp(end,.23),start.lerp(end,.66),.027,'Cover',10)
    for f in (.20,.65):
        arm.rod(start.lerp(end,f),start.lerp(end,f+.08),.029,'Titanium',6)
    # Exposed pushrod between the chassis pickup and relay.
    base = Vector((-.322,.395,.615))
    boss(arm,-1,base.y,base.z,.296,.345,.032)
    arm.rod(base,start,.018,'Titanium',14)
    arm.rod(base.lerp(start,.32),base.lerp(start,.61),.024,'Gunmetal',10)



def beam(mesh,s,path,mat):
    # Bevelled box sections, clipped inboard at the lower corners to
    # follow the 58 degree lean envelope.
    rows = []
    for y,z,x,w,h in path:
        row = []
        for u,v in [(-1,-.73),(-.68,-1),(.68,-1),(1,-.73),
                    (1,.73),(.68,1),(-.68,1),(-1,.73)]:
            height = z+h*v
            center = min(x,.598*height-w)
            row.append((s*(center+w*u),y,height))
        rows.append(row)
    mesh.loft(rows,lambda i,j: 'Titanium' if j in (2,4) else mat)


def suspension_mounts(body):
    # Fixed lugs belong to Body so they stay seated when the arms swing.
    # Tie the pivot pins back into the sloping wheel-well skins.
    for s in (-1,1):
        body.rod((s*.218,.450,.462),(s*.218,.392,.567),.027,'Gunmetal',8)
        body.rod((s*.218,.450,.462),(s*.218,.414,.528),.030,'Titanium',8)
    body.rod((-.192,-.480,.451),(-.192,-.408,.536),.037,'Gunmetal',8)
    body.rod((-.230,-.543,.593),(-.195,-.466,.655),.031,'Gunmetal',8)
    # Octagonal flank plates with a projecting pin seat and two fasteners.
    for s,y,z in [(1,.377,.670),(-1,.395,.615)]:
        body.rod((s*.236,y,z),(s*.286,y,z),.052,'Gunmetal',8)
        body.rod((s*.285,y,z),(s*.305,y,z),.031,'Titanium',12)
        for dy in (-.041,.041):
            body.rod((s*.285,y+dy,z),(s*.292,y+dy,z),.007,'Titanium',6)


def suspension(front):
    s = 1 if front else -1
    y,r,_ = AXLES['F' if front else 'R']
    pivot = Vector((.236,.450,.462) if front else (-.231,-.480,.451))
    arm = Panels()
    if front:
        leading_arm(arm)
        upper,lower = (.338,.377,.670),(.302,.612,.633)
        boss(arm,1,.612,.633,.261,.343,.040)
    else:
        path = [(pivot.y,pivot.z,-pivot.x,.036,.066),
                (-.552,.517,.240,.034,.067),(-.638,.485,.225,.035,.071),
                (-.738,.403,.176,.041,.080),(-BASE,.37,.142,.038,.074)]
        upper,lower = (-.250,-.543,.593),(-.222,-.706,.491)
        boss(arm,s,lower[1],lower[2],.181,.260,.032)
        beam(arm,s,[(-.480,.466,.263,.005,.014),(-.520,.493,.270,.005,.026),
                    (-.579,.506,.273,.005,.030),(-.614,.472,.270,.005,.014)],'Vent')
        beam(arm,s,path,'Gunmetal')
    boss(arm,s,pivot.y,pivot.z,.168,.253,.046)
    if front:
        boss(arm,-1,pivot.y,pivot.z,.168,.253,.046)
    boss(arm,s,y,r,.041,.178,.073)
    damper = Panels()
    a,b = Vector(upper),Vector(lower)
    d = b-a
    u = d.normalized().cross(Vector((0,0,1))).normalized()
    v = d.normalized().cross(u)
    for p in (a,b):
        damper.rod(p-u*.042,p+u*.042,.030,'Gunmetal',12)
    if front:
        boss(damper,1,a.y,a.z,.300,.378,.035)
        for f in (.065,.205,.745,.90):
            damper.rod(a+d*f,a+d*(f+.032),.039,'Gunmetal',16)
    damper.rod(a,a+d*.65,.032,'Gunmetal',16)
    damper.rod(a+d*.64,b,.020,'Titanium',12)
    for f in (.11,.84):
        damper.rod(a+d*f,a+d*(f+.055),.048,'Titanium',16)
    coils = []
    for i in range(85):
        t = i/84
        radial = u*cos(12*pi*t)+v*sin(12*pi*t)
        p = a+d*(.165+.675*t)+radial*.041
        coils.append([p+.008*(radial*cos(k)+d.normalized()*sin(k)) for k in angles(8)])
    damper.loft(coils,'Gold')
    return [('Arm',pivot,arm),('Damper',a,damper)]


def oval(mesh,center,scale,mat,n=12):
    x,y,z = center
    w,l,h = scale
    mesh.loft([[(x+w*cos(t)*cos(a),y+l*cos(t)*sin(a),z+h*sin(t))
                for a in angles(n)] for t in (i*1.52/5 for i in range(-5,6))],mat)


HIP = (0,-.104,.342)
HELMET_BASE = .766


def fair_sections(keys,steps=3):
    # Uniform cubic interpolation of centre, radii and section pitch.
    for i,(a,b) in enumerate(zip(keys,keys[1:])):
        p,q = keys[max(i-1,0)],keys[min(i+2,len(keys)-1)]
        for j in range(steps):
            t = j/steps
            yield tuple(x + .5*t*((y-w)+t*((2*w-5*x+4*y-z)+t*(3*(x-y)+z-w)))
                        for w,x,y,z in zip(p,a,b,q))
    yield keys[-1]


def suit_part(mesh,s,keys,material,n=16,tag=None):
    # Elliptical sections swept along the joint line, pitch in degrees.
    rows = []
    for x,y,z,w,d,deg in fair_sections(keys):
        a = math.radians(deg)
        rows.append([(s*(x+w*cos(t)),y-d*sin(t)*sin(a),z+d*sin(t)*cos(a))
                     for t in angles(n)])
    mesh.loft(rows,lambda i,j: material(i*2//3,j) if callable(material) else material,
              tag=(lambda i,j:tag(i*2//3,j)) if tag else None)


def mark(mesh,tag,s,word,y,z,w,h,slope,mat):
    # Clip only against the tagged outward cheek or deltoid.
    donor = Panels()
    donor.faces = [(m,g,t) for m,g,t in mesh.faces if g==tag and
                   s*(t[1]-t[0]).cross(t[2]-t[0]).x>0]
    for stroke in lettering(word,w,h,-w/2,-h/2,.09):
        profile = [(y+s*u,z+v+s*u*slope) for u,v in stroke]
        paint_profile(mesh,donor,{tag},profile,side_projection,(s*.00065,0,0),mat)


def helmet(mesh):
    # Chin guard, visor gasket, panoramic lens and striped crown share rings.
    rows = []
    for z,y,w,d in fair_sections([
            (.766,-.284,.075,.084),(.773,-.278,.094,.114),
            (.785,-.272,.108,.132),(.805,-.273,.117,.139),
            (.828,-.276,.123,.138),(.834,-.276,.124,.139),
            (.860,-.278,.126,.141),(.894,-.280,.127,.142),
            (.921,-.282,.125,.137),(.927,-.283,.124,.135),
            (.953,-.285,.116,.122),(.980,-.286,.096,.101),
            (1.000,-.286,.062,.066),(1.009,-.286,.026,.028),
            (1.010,-.286,.009,.010)],2):
        row = []
        for a in angles(36):
            cheek = max(0,cos(a))**4
            chin = max(0,1-abs(z-.803)/.06)
            row.append((w*sin(a),y+d*cos(a)+.012*cheek*chin,
                        z-.014*cheek*chin))
        rows.append(row)

    def finish(i,j):
        k = min(j,35-j)
        if i==0:
            return 'Charcoal'
        if 4<=i<=8 and k<7:
            return 'Visor' if 5<=i<=7 and k<6 else 'Charcoal'
        if i<3:
            return 'Ivory' if 1<=k<=4 else 'Paint'
        if i<=9 and 6<=k<=14:
            return 'Ivory'
        return 'Ivory' if 3<=min(k,17-k)<=5 else 'Paint'

    mesh.loft(rows,lambda i,j:finish(i//2,j),tag=lambda i,j: 'Helmet' if 6<=i<=21 else None)
    for s in (-1,1):
        mark(mesh,'Helmet',s,'VANDEN',-.303,.881,.103,.019,-.21,'Charcoal')
        mesh.rod((s*.110,-.215,.879),(s*.117,-.215,.879),.014,'Charcoal',14)
        mesh.rod((s*.116,-.215,.879),(s*.119,-.215,.879),.009,'Gunmetal',12)
        # Project the crest onto the forehead, above the visor.
        for stroke in lettering('V',.042,.030,-.021,-.218):
            if s==1:
                top = Panels()
                top.faces = [(m,g,t) for m,g,t in mesh.faces
                             if min(v.z for v in t)>.95]
                paint_profile(mesh,top,{None,'Helmet'},stroke,lambda p:(p.x,p.y),
                              (0,0,.0007),'Ivory')


def torso(mesh):
    rows = []
    for z,y,w,d in fair_sections([
            (.256,-.104,.081,.069),(.282,-.104,.122,.093),
            (.344,-.104,.135,.102),(.408,-.142,.115,.087),
            (.485,-.182,.108,.084),(.545,-.219,.122,.095),
            (.612,-.257,.148,.109),(.659,-.282,.154,.107),
            (.695,-.296,.136,.086),(.718,-.294,.087,.065),
            (.726,-.294,.063,.057)]):
        rows.append([(w*sin(a),y+d*cos(a),z) for a in angles(24)])

    def suit(i,j):
        k = min(j,23-j)
        if i<6:
            return 'Charcoal'
        if min(k,11-k)<(3 if 10<=i<17 else 2):
            return 'Ivory'
        return 'Charcoal' if k in (5,6) else 'Paint'

    mesh.loft(rows,lambda i,j:suit(i*2//3,j),tag=lambda i,j:'Chest' if i>=15 and (j<3 or j>=21) else None)
    for stroke in lettering('V',.042,.030,-.075,.635):
        paint_profile(mesh,mesh,{'Chest'},stroke,lambda p:(p.x,p.z),(0,.0008,0),'Paint')
    suit_part(mesh,1,[(0,-.294,.707,.070,.062,90),(0,-.293,.728,.074,.067,90),
                      (0,-.290,.744,.069,.063,90),(0,-.287,.793,.059,.058,90)],
              lambda i,j:'Ivory' if i==2 else 'Charcoal')


def limbs(mesh,s,body):
    # Hip to patella, then tibia to the boot cuff.
    suit_part(mesh,s,[
        (.067,-.171,.326,.053,.054,0),(.071,-.115,.333,.072,.081,11),
        (.077,-.042,.369,.071,.086,26),(.087,.045,.423,.063,.073,31),
        (.094,.114,.478,.055,.059,24),(.095,.158,.496,.053,.055,2),
        (.095,.189,.491,.041,.041,-30),(.095,.202,.476,.023,.023,-48)],
        lambda i,j:'Charcoal' if i>=9 or 1<=j<=6 else
        ('Ivory' if j in (0,15) and 2<=i<=8 else 'Paint'))
    suit_part(mesh,s,[
        (.095,.122,.496,.032,.035,-44),(.095,.156,.482,.053,.061,-53),
        (.092,.184,.433,.052,.060,-64),(.085,.209,.378,.045,.054,-65),
        (.077,.234,.326,.034,.041,-61),(.073,.248,.294,.032,.036,-62)],
        lambda i,j:'Charcoal' if i<3 or 9<=j<=14 else ('Ivory' if j==0 else 'Paint'))
    suit_part(mesh,s,[
        (.078,.223,.347,.040,.044,-66),(.077,.227,.338,.042,.047,-66),
        (.074,.242,.305,.038,.041,-60),(.071,.249,.275,.040,.044,-38),
        (.071,.264,.262,.043,.042,4),(.071,.290,.280,.045,.036,24),
        (.071,.310,.304,.039,.029,32),(.071,.322,.318,.026,.020,32)],
        lambda i,j:'Charcoal' if i==0 or 9<=j<=14 or i>=13 else
        ('Ivory' if i in (2,3,10,11) else 'Paint'))

    def sleeve(i,j):
        if i>=11:
            return 'Paint'
        if i in (7,8):
            return 'Ivory'
        return 'Charcoal' if 6<=j<=11 else 'Paint'

    suit_part(mesh,s,[
        (.126,-.310,.697,.030,.035,-29),(.152,-.273,.670,.056,.060,-31),
        (.164,-.230,.643,.056,.060,-33),(.174,-.178,.603,.048,.052,-33),
        (.181,-.116,.567,.041,.045,-24),(.180,-.075,.552,.042,.043,-6),
        (.177,-.051,.549,.033,.033,5)],sleeve,
        tag=lambda i,j:'Badge' if s==1 and i<8 else None)
    if s==1:
        mark(mesh,'Badge',1,'28',-.231,.649,.047,.030,-.58,'Ivory')
    suit_part(mesh,s,[
        (.182,-.107,.557,.033,.033,1),(.181,-.071,.553,.042,.044,8),
        (.179,-.017,.569,.044,.048,18),(.173,.044,.590,.036,.038,18),
        (.165,.096,.608,.029,.030,17),(.163,.117,.614,.032,.033,14)],
        lambda i,j:'Ivory' if i==8 or (j in (0,1) and 2<i<8) else
        ('Paint' if j>=10 or i>=8 else 'Charcoal'))
    # Padded gauntlet and curled fingers close around the upright grip.
    suit_part(mesh,s,[
        (.163,.102,.610,.031,.032,12),(.162,.121,.615,.034,.034,8),
        (.159,.146,.620,.036,.041,2),(.159,.170,.620,.031,.036,0),
        (.159,.182,.620,.019,.023,0)],
        lambda i,j:'Paint' if 2<i<6 and j<5 else 'Charcoal',12)
    for i in range(4):
        oval(mesh,(s*.156,.176,.595+i*.016),(.026,.013,.009),'Charcoal',8)
    oval(mesh,(s*.132,.156,.634),(.014,.026,.014),'Paint',8)
    body.rod((s*.161,.153,.565),(s*.161,.153,.672),.015,'Vent',12)
    body.rod((s*.161,.153,.571),(s*.08,.246,.543),.013,'Titanium',10)


def cockpit(body):
    mesh = Panels()
    # Recess the hip into the bolster and sweep the backrest behind the spine.
    oval(body,(0,-.101,.226),(.128,.121,.038),'Charcoal',20)
    suit_part(body,1,[(0,-.185,.251,.108,.036,116),(0,-.225,.352,.125,.033,120),
                      (0,-.303,.496,.132,.034,120),(0,-.397,.658,.142,.033,117),
                      (0,-.414,.732,.098,.023,100)],'Charcoal')
    body.rod((0,.242,.526),(0,.261,.557),.095,'Vent',14)
    torso(mesh)
    helmet(mesh)
    for s in (-1,1):
        limbs(mesh,s,body)
    return mesh



def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    m = build_materials()
    root = bpy.data.objects.new("V280R", None)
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

    skin, bubble = Panels(), Panels()
    shell(skin,bubble)
    add('Rider',cockpit(skin),HIP,angle=65)
    suspension_mounts(skin)
    body = add('Body',skin,ROAD)
    add('Canopy',bubble,ROAD,angle=65)
    match_livery_normals(add('Livery',graphics(skin),ROAD),body)
    steer = add('Steer_F',steering(),(0,BASE,.36))
    steer['steering_axis'] = list(AXIS)
    for end,(y,r,w) in AXLES.items():
        spin = add('Wheel_'+end,wheel(r,w),(0,y,r),True)
        if end == 'F':
            spin.parent = steer
            spin.location = (0,0,0)
        for part,pivot,mesh in suspension(end == 'F'):
            add('Susp_'+end+'_'+part,mesh,pivot)
    bpy.context.view_layer.update()
    return root,objects


def points(obj):
    matrix = obj.matrix_world
    return [matrix @ v.co + ROAD for v in obj.data.vertices]


def dimensions(objects):
    cloud = [p for obj in objects for p in points(obj)]
    for i,key in enumerate(('Width','Length','Height')):
        values = [p[i] for p in cloud]
        yield f"{key}: {max(values)-min(values):.4f} m"
    hubs = []
    for obj in objects:
        if obj.name.startswith('Wheel_'):
            hubs.append(obj.matrix_world.translation)
            r,w = wheel_dimensions(obj)
            yield f"{obj.name} radius {r:.4f} m, tyre width {2*w:.4f} m"
    yield f"Wheelbase: {(hubs[0]-hubs[1]).length:.4f} m"
    yield f"Steer_F design axis: {tuple(round(x,6) for x in AXIS)}"


def check_suspension_outside(objects):
    # Conservative full beam up to the crown, including the open cockpit.
    tolerance = .002
    worst, culprit = 0.0, None
    for obj in objects:
        if not obj.name.startswith(('Susp_F_', 'Susp_R_')):
            continue
        for x,y,z in points(obj):
            if SECTIONS[-1][0] <= y <= SECTIONS[0][0]:
                w,b,_,t = station_at(SECTIONS,y)
                if b < z < t and w-abs(x) > worst:
                    worst = w-abs(x)
                    culprit = f'{obj.name} at ({x:.4f}, {y:.4f}, {z:.4f})'
    result = f'Suspension worst lateral intrusion: {worst*1000:.2f} mm (limit {tolerance*1000:.1f} mm)'
    if culprit:
        result += ' ' + culprit
    if worst > tolerance:
        raise ValueError(result)
    yield result + ' PASS'


def check_front_clearance(objects):
    # A hub-centred bounding sphere is invariant under steering. Nearest
    # triangle distance gives a conservative bound even between sweep samples.
    hub = Vector((0,BASE,.36))
    moving = {'Wheel_F','Steer_F'}
    verts,faces = [],[]
    for obj in objects:
        if obj.name in moving or obj.name.startswith(('Susp_', 'Wheel_')):
            continue
        start = len(verts)
        verts.extend(points(obj))
        faces.extend(tuple(start+i for i in f.vertices) for f in obj.data.polygons)
    tree = BVHTree.FromPolygons(verts,faces,all_triangles=True)
    distance = tree.find_nearest(hub)[3]
    for obj in objects:
        if obj.name not in moving:
            continue
        local = [p-hub for p in points(obj)]
        margin = distance-max(p.length for p in local)
        tris = [tuple(f.vertices) for f in obj.data.polygons]
        hits = []
        for deg in range(-30,31):
            rot = Matrix.Rotation(math.radians(deg),3,AXIS)
            sweep = BVHTree.FromPolygons([hub+rot@p for p in local],tris,all_triangles=True)
            if tree.overlap(sweep):
                hits.append(deg)
        status = f"CONTACT at {hits}" if hits else "no sampled contact"
        yield (f"{obj.name} vs fixed body -30..30 deg, step 1: {status}, "
               f"continuous sphere lower bound {margin*1000:.1f} mm")


def lean_clearance(objects):
    for deg in (-58,58):
        rot = Matrix.Rotation(math.radians(deg),3,'Y')
        heights = {}
        for obj in objects:
            for v,p in zip(obj.data.vertices,points(obj)):
                name = obj.name
                if name == 'Body' and p.z < .42:
                    name = 'Belly'
                if name.startswith('Wheel_'):
                    # Only the tread and sidewall may pass the original
                    # contact plane as the rounded tyre rolls onto its edge.
                    if math.hypot(v.co.y,v.co.z) > .1951:
                        continue
                    name += ' disc'
                heights[name] = min(heights.get(name,math.inf),(rot@p).z)
        yield f"Lean {deg:+} deg about road Y, minimum heights (mm)"
        for name,z in sorted(heights.items()):
            yield f"  {name}: {1000*z:.2f}" + (" CONTACT" if z<=0 else "")


def helmet_clearance(objects):
    # No other part of the pilot rises above the helmet skirt. Work in
    # road coordinates, since Rider's local origin is the hip joint.
    rider = next(o for o in objects if o.name=='Rider')
    canopy = next(o for o in objects if o.name=='Canopy')
    tree = BVHTree.FromPolygons(points(canopy),
                                [tuple(f.vertices) for f in canopy.data.polygons],
                                all_triangles=True)
    verts = points(rider)
    stack = [tuple(verts[i] for i in f.vertices) for f in rider.data.polygons
             if max(verts[i].z for i in f.vertices)>=HELMET_BASE-.001]
    # Distance to a surface changes by at most the distance travelled.
    # Refine only faces whose centroid bound could improve the minimum.
    best = math.inf
    tolerance = .0005
    while stack:
        a,b,c = stack.pop()
        center = (a+b+c)*(1/3)
        distance = tree.find_nearest(center)[3]
        best = min(best,distance)
        reach = max((p-center).length for p in (a,b,c))
        if distance-reach < best-tolerance:
            ab,bc,ca = (a+b)*.5,(b+c)*.5,(c+a)*.5
            stack.extend(((a,ab,ca),(ab,b,bc),(ca,bc,c),(ab,bc,ca)))
    return max(0,best-tolerance)


def report(objects):
    yield from dimensions(objects)
    clearance = helmet_clearance(objects)
    yield (f"Helmet-to-canopy clearance: at least {clearance*1000:.1f} mm "
           + ("PASS" if clearance>=.025 else "BELOW 25 mm"))
    yield from check_suspension_outside(objects)
    yield from check_front_clearance(objects)
    yield from lean_clearance(objects)
    total = 0
    for obj in objects:
        obj.data.calc_loop_triangles()
        count = len(obj.data.loop_triangles)
        total += count
        yield f"{obj.name}: {count} triangles"
    yield f"Total triangles: {total}"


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
    root, steer = bpy.data.objects['V280R'], bpy.data.objects['Steer_F']
    zc = .58-BODY_ORIGIN_HEIGHT
    views = [
        ("three_quarter", (3.1,3.25,1.28), (0,0,zc), None),
        ("left", (-6,0,zc), (0,0,zc), 2.72),
        ("top", (0,0,6), (0,0,0), 2.72),
        ("front", (0,6,zc), (0,0,zc), 2.05),
        ("rear", (0,-6,zc), (0,0,zc), 2.05),
        ("lean", (-3.4,-3.15,1.14), (-.35,0,.23), None),
    ]
    paths = []
    original = root.matrix_world.copy(), steer.matrix_basis.copy()
    for name,loc,target,ortho in views:
        if name == 'lean':
            lean = Matrix.Rotation(-pi/4,4,'Y')
            root.matrix_world = Matrix.Translation(-ROAD) @ lean @ Matrix.Translation(ROAD)
            steer.matrix_basis = original[1] @ Matrix.Rotation(math.radians(20),4,AXIS)
            bpy.context.view_layer.update()
            # Raise the preview onto the shoulder of the crowned slick.
            root.location.z -= min(p.z for key in ('Wheel_F','Wheel_R')
                                   for p in points(bpy.data.objects[key]))
        cam = camera("Cam_" + name, loc, target, ortho, lens=55)
        if name == "top":
            cam.rotation_euler = (0, 0, -pi/2)
        scene.camera = cam
        path = os.path.join(out_dir, f"v280r_{name}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        paths.append(path)
    root.matrix_world, steer.matrix_basis = original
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
    # Unity's FBX import turns Blender +Y (the bike's nose) into -Z; Unity vehicles face +Z, so turn the
    # root around for the export only.
    root.rotation_euler.z += math.pi
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        o.select_set(o == root or o in root.children_recursive)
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
        summary = "\n".join(report(objects))
        print(summary, flush=True)
        with open(os.path.join(out, "v280r_stats.txt"), "w", encoding="utf-8") as stats:
            stats.write(summary+"\n")
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "vanden_v280r.blend"))
        if options.fbx:
            export_fbx(root, os.path.abspath(options.fbx))
        if options.render:
            paths = render_views(out)
            contact_sheet(paths, os.path.join(out, "v280r_sheet.png"))
        with open(done, "w", encoding="utf-8") as marker:
            marker.write("ok\n")
    except Exception:
        with open(error, "w", encoding="utf-8") as failure:
            traceback.print_exc(file=failure)
        raise


if __name__ == "__main__":
    main()
