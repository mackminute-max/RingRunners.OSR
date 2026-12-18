"""Procedural Vanden V-720R Club Touring for RingRunners OSR."""
import argparse
import math
import os
import sys
import traceback

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import tessellate_polygon

WHEEL_R = 0.420
WHEEL_W = 0.382
HALF_TRACK = 0.889
HALF_BASE = 1.35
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
    mat.use_backface_culling = name.startswith("V720R_")
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if name == "V720R_Paint":
        bsdf.inputs["Specular IOR Level"].default_value = .27
    if name == "V720R_Glass":
        bsdf.inputs["Specular IOR Level"].default_value = .085
    if emit:
        bsdf.inputs["Emission Color"].default_value = emit
        bsdf.inputs["Emission Strength"].default_value = 4.0
    mat.diffuse_color = color
    return mat


def build_materials():
    return {
        "Paint": material("V720R_Paint", srgb(PALETTE["Paint"]), 0.53),
        "Ivory": material("V720R_Livery_Ivory", srgb(PALETTE["Ivory"]), 0.4),
        "LiveryDark": material("V720R_Livery_Burgundy", srgb(PALETTE["Paint"]), 0.46),
        "Charcoal": material("V720R_Charcoal", srgb(PALETTE["Charcoal"]), 0.8),
        "Vent": material("V720R_Vent", srgb("1E2024"), 0.45, 0.7),
        "Glass": material("V720R_Glass", srgb("16191D"), 0.49, 0.0),
        "Tire": material("V720R_Tire", srgb("141516"), 0.95),
        "Cover": material("V720R_WheelCover", srgb("33373C"), 0.55, 0.35),
        "Emblem": material("V720R_Emblem", srgb("C9C3B4"), 0.4, 0.3),
        "LightWhite": material("V720R_Light_White", srgb("F4F6FF"), 0.3, emit=(1, 1, 1, 1)),
        "LightRed": material("V720R_Light_Red", srgb("C0140F"), 0.3, emit=(1, 0.022, 0.012, 1)),
    }


def mesh_object(name, bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def loft(name, rings, mat):
    """Closed solid through rings of (x, y, z) points, capped at both ends."""
    bm = bmesh.new()
    verts = [[bm.verts.new(p) for p in ring] for ring in rings]
    n = len(rings[0])
    for a, b in zip(verts, verts[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(verts[0])
    bm.faces.new(list(reversed(verts[-1])))
    return mesh_object(name, bm, mat)


def box(name, center, size, mat, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = (Matrix.Translation(center) @ Matrix.Rotation(rot[2], 4, "Z") @ Matrix.Rotation(rot[1], 4, "Y")
         @ Matrix.Rotation(rot[0], 4, "X") @ Matrix.Diagonal((*size, 1)))
    bm.transform(m)
    return mesh_object(name, bm, mat)


def mirror_x(points):
    return [(-x, y, z) for x, y, z in reversed(points)]


def join(name, objs):
    with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs):
        bpy.ops.object.join()
    objs[0].name = name
    objs[0].data.name = name
    return objs[0]





class Panels:
    """Accumulate oriented facets and retain surface groups for projected livery."""

    def __init__(self):
        self.faces = []

    def patch(self, points, material, normal, group=None):
        points = [Vector(p) for p in points]
        normal = Vector(normal)
        for i in range(1, len(points) - 1):
            a, b, c = points[0], points[i], points[i + 1]
            cross = (b - a).cross(c - a)
            if cross.length_squared < 1e-14:
                continue
            self.faces.append((material, group, (a, b, c) if cross.dot(normal) >= 0 else (a, c, b)))

    def mirror(self):
        for material, group, tri in self.faces[:]:
            points = tuple(Vector((-p.x, p.y, p.z)) for p in reversed(tri))
            self.faces.append((material, group + "_L" if group else None, points))

    def object(self, name, materials):
        verts, faces, slots = [], [], {}
        indices, lookup = [], {}
        for material, _, tri in self.faces:
            slot = slots.setdefault(material, len(slots))
            face = []
            for point in tri:
                key = tuple(round(v, 6) for v in point)
                if key not in lookup:
                    lookup[key] = len(verts)
                    verts.append(key)
                face.append(lookup[key])
            faces.append(face)
            indices.append(slot)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(verts, [], faces)
        for material in slots:
            mesh.materials.append(materials[material])
        mesh.polygons.foreach_set("material_index", indices)
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def strip(mesh, first, second, material, normal, group=None):
    for a, b, c, d in zip(first, first[1:], second[1:], second):
        mesh.patch((a, b, c, d), material, normal, group)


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


# Y, rim half-width, rim height, crown height. The first station is the
# windscreen's flush join to the nose. Further stations shape the bubble.
GLASS_SECTIONS = [
    (1.410, .340, .652, .652),
    (.990, .454, .696, .896),
    (.530, .555, .733, 1.070),
    (.070, .623, .774, 1.160),
    (-.380, .630, .810, 1.195),
    (-.733, .504, .863, 1.177),
]
GLASS_ROWS = (1.410, *(1.410 - 2.143 * i / 18 for i in range(1, 18)), -.733)
GLASS_SPINE_FRACTION = .42
GLASS_SPANS = (0, .13, .26, GLASS_SPINE_FRACTION, .55, .67, .78, .87, .94, 1.0)
SPINE_FRONT_WIDTH = .188


def glass_row(y):
    width, base, crown = station_at(GLASS_SECTIONS, y)
    rear_rake = max(0, (.050 - y) / .783) ** 2
    rear_join = max(0, (-y - .520) / .213)
    front_rake = .148 * max(0, (y - .990) / .420) ** 2
    row = []
    for fraction in GLASS_SPANS:
        # The last section includes the exact edge of the painted spine.
        edge_blend = min(fraction / GLASS_SPINE_FRACTION, (1 - fraction) / (1 - GLASS_SPINE_FRACTION))
        x = width * fraction + rear_join * (SPINE_FRONT_WIDTH - width * GLASS_SPINE_FRACTION) * edge_blend
        cross_curve = math.cos(math.pi * fraction / 2) ** .84
        setback = front_rake * fraction ** 2
        flare = min(1, max(0, (fraction - GLASS_SPINE_FRACTION) / (.65 - GLASS_SPINE_FRACTION)))
        outer = max(0, (fraction - .65) / .35)
        taper = .30 * (1 - flare * flare * (3 - 2 * flare)) + .27 * outer * outer
        row.append((x, y + rear_rake * taper - setback,
                    base + (crown - base) * cross_curve + NOSE_SLOPE * setback))
    return row


def glass_rim():
    return [glass_row(y)[-1] for y in GLASS_ROWS]


NOSE_SLOPE = .465


# Y, deck half-width, lower body half-width, lower body height. All deck
# sections ahead of the windscreen sit on the same plane.
NOSE_STATIONS = [
    (2.340, .165, .127, .137),
    (2.245, .190, .165, .123),
    (2.113, .212, .181, .112),
    (1.900, .244, .213, .116),
    (1.690, .278, .247, .124),
    (1.410, .340, .311, .139),
]


def nose_deck_height(y):
    return GLASS_SECTIONS[0][3] + NOSE_SLOPE * (GLASS_SECTIONS[0][0] - y)


def build_core():
    half = Panels()
    rim = glass_rim()
    crown = [(0, y, nose_deck_height(y)) for y, _, _, _ in NOSE_STATIONS]
    deck = [(x, y, z) for (_, x, _, _), (_, y, z) in zip(NOSE_STATIONS, crown)]
    outer = [(x + .041, y - .009, z - .033) for x, y, z in deck[:-1]]
    outer += [(x + .047, y, z - .026) for x, y, z in rim]
    bottom = [(x, y - .014, z) for y, _, x, z in NOSE_STATIONS]
    bottom += [(x - .047, y, .145) for x, y, _ in rim[1:]]
    strip(half, crown[:-1], deck[:-1], "Paint", (0, 0, 1), "nose")
    # Close the flat wedge exactly against the rounded windscreen footprint.
    half.patch((crown[-2], *glass_row(GLASS_ROWS[0]), deck[-2]), "Paint", (0, 0, 1), "nose")
    upper = [*deck[:-1], *rim]
    bevel = [(bx * .53 + ax * .47 + .003, (ay + by) * .5, az * .61 + bz * .39)
             for (ax, ay, az), (bx, by, bz) in zip(upper, outer)]
    strip(half, upper, bevel, "Paint", (0, 0, 1))
    strip(half, bevel, outer, "Paint", (0, 0, 1))
    strip(half, outer, bottom, "Paint", (1, 0, .16))
    half.patch((crown[0], deck[0], outer[0], bottom[0], (0, 2.326, .137)),
               "Paint", (0, 1, .1), "nose_tip")
    half.mirror()
    return half


def build_canopy(materials):
    glass = Panels()
    rows = [glass_row(y) for y in GLASS_ROWS]
    for a, b in zip(rows, rows[1:]):
        strip(glass, a, b, "Glass", (0, 0, 1))
    glass.mirror()
    return glass.object("Canopy", materials)


# Y, inboard edge X/Z, outer shoulder X/Z. The outside face carries one
# constant draft from its shoulder down to the arches and sill.
FRONT_CAP_Y = 2.161
SIDE = [
    (FRONT_CAP_Y, .510, .254, .922, .252),
    (2.025, .490, .390, .988, .401),
    (1.905, .477, .548, 1.032, .571),
    (1.805, .466, .660, 1.057, .690),
    (1.685, .461, .779, 1.075, .805),
    (1.550, .461, .873, 1.080, .900),
    (1.350, .461, .938, 1.080, .955),
    (1.181, .461, .901, 1.079, .932),
    (1.024, .463, .790, 1.061, .837),
    (.858, .474, .690, 1.033, .740),
    (.685, .584, .650, 1.007, .686),
    (.460, .685, .668, .986, .685),
    (.100, .714, .715, .974, .730),
    (-.275, .709, .769, .984, .782),
    (-.620, .725, .845, 1.002, .846),
    (-.885, .763, .929, 1.044, .914),
    (-1.120, .772, .981, 1.069, .969),
    (-1.304, .745, .998, 1.080, .985),
    (-1.455, .728, .976, 1.080, .958),
    (-1.600, .721, .923, 1.070, .900),
    (-1.737, .712, .860, 1.030, .817),
    (-1.857, .693, .794, .973, .731),
    (-1.934, .672, .747, .898, .640),
]


ARCH = .437
STEER_LIMIT = math.radians(34)
FRONT_BUMP = .080
TYRE_HALF_WIDTH = WHEEL_W / 2 + .001  # Also bounds the wheel-cover emblem.
REQUIRED_CLEARANCE = .020
ARCH_ALLOWANCE = .032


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


def front_arch_outline():
    """Upper edge of a circumscribed arch in side elevation."""
    normals = [(0, math.cos(a), math.sin(a)) for a in (math.pi * i / 24 for i in range(25))]
    supports = [tyre_support(n) + ARCH_ALLOWANCE for n in normals]
    outline = []
    for a, b, da, db in zip(normals, normals[1:], supports, supports[1:]):
        det = a[1] * b[2] - a[2] * b[1]
        outline.append((HALF_BASE + (da * b[2] - db * a[2]) / det,
                        WHEEL_R + (a[1] * db - b[1] * da) / det))
    return [(round(y, 6), z) for y, z in outline]


FRONT_ARCH = front_arch_outline()


def housing_stations():
    rear = [round(-HALF_BASE + ARCH * math.cos(math.pi * i / 18), 6) for i in range(19)]
    skin_midpoints = [round((a[0] + b[0]) / 2, 6) for a, b in zip(SIDE, SIDE[1:])]
    return sorted({row[0] for row in SIDE} | {y for y, _ in FRONT_ARCH} | set(rear) | set(skin_midpoints), reverse=True)


def front_arch_height(y):
    for (ay, az), (by, bz) in zip(FRONT_ARCH, FRONT_ARCH[1:]):
        if ay >= y >= by:
            return az + (bz - az) * (y - ay) / (by - ay)
    return None


def housing_section(y):
    xi, zi, xo, zo = station_at(SIDE, y)
    arch_z = front_arch_height(y)
    if arch_z is not None:
        zi = max(zi, arch_z - .012)
        zo = max(zo, arch_z + .010)
    return xi, zi, xo, zo


def housing_inner(y):
    x, z, _, _ = housing_section(y)
    return x, y, z


def build_fenders():
    mesh = Panels()
    inner, crowns, shoulder, lip, returns = [], [], [], [], []
    rear_wheelhouse = []
    for y in housing_stations():
        xi, zi, xo, zo = housing_section(y)
        sill = .125 + .155 * max(0, (-y - 1.737) / .197)
        sill += .027 * max(0, (y - 1.82) / (FRONT_CAP_Y - 1.82))
        if y > 0:
            fore, aft = FRONT_ARCH[0][0], FRONT_ARCH[-1][0]
            at_arch = aft <= y <= fore
            floor = front_arch_height(y) if at_arch else sill
            is_arch_end = y in (fore, aft)
        else:
            distance = abs(y + HALF_BASE)
            at_arch = distance <= ARCH + 1e-6
            floor = min(zo - .023, WHEEL_R + math.sqrt(max(0, ARCH**2 - distance**2))) if at_arch else sill
            is_arch_end = abs(distance - ARCH) < 1e-6
        heights = (sill, floor) if y > math.copysign(HALF_BASE, y) else (floor, sill)
        for z in heights if is_arch_end else (floor,):
            inner.append((xi, y, zi))
            rise = .012 - .006 * min(1, ((y - HALF_BASE) / .18) ** 2) if y > 0 else .020
            crowns.append((xi + .73 * (xo - xi), y, .27 * zi + .73 * zo + rise))
            shoulder.append((xo, y, zo))
            tail = .115 * (max(0, (-y - 1.680) / .254) ** 1.35) * (zo - z) / .28
            x = xo + .119 * (z - zo) - tail * .20
            lip.append((x, y + tail, z))
            return_depth = .007 if y > 0 else .015
            returns.append((x - (.065 if at_arch else .071), y + tail, z - return_depth))
            if at_arch and y < 0:
                rear_wheelhouse.append((.680, y, z - return_depth))

    strip(mesh, rear_wheelhouse, [(x, y, .116) for x, y, _ in rear_wheelhouse], "Vent", (1, 0, 0))

    strip(mesh, inner, crowns, "Paint", (0, 0, 1), "housing")
    strip(mesh, crowns, shoulder, "Paint", (1, 0, 1), "housing")
    strip(mesh, shoulder, lip, "Paint", (1, 0, 0), "flank")
    strip(mesh, lip, returns, "Charcoal", (0, 0, -1))

    for index in (0, -1):
        outline = (inner[index], crowns[index], shoulder[index], lip[index], returns[index])
        mesh.patch(outline, "Paint", (0, 1 if index == 0 else -1, .05),
                   "front_cap" if index == 0 else None)
    return mesh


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


def inset_side_intake(mesh):
    opening = ((.926, .145), (.815, .325), (.249, .384), (.460, .145))
    original = mesh.faces
    mesh.faces = []
    for material, group, tri in original:
        if group != "flank":
            mesh.faces.append((material, group, tri))
            continue
        inner, outside = cut_polygon(tri, opening, side_projection)
        if not inner:
            mesh.faces.append((material, group, tri))
            continue
        for part in outside:
            mesh.patch(part, material, (1, 0, 0), group)
        back = [Vector((.669, p.y, p.z)) for p in inner]
        for a, b, c, d in zip(inner, inner[1:] + inner[:1], back[1:] + back[:1], back):
            # Only the cut perimeter gets a return. Internal facet cuts share the same back plane.
            for start, end in zip(opening, opening[1:] + opening[:1]):
                dy, dz = end[0] - start[0], end[1] - start[1]
                if all(abs(dy * (p.z - start[1]) - dz * (p.y - start[0])) < 1e-6 for p in (a, b)):
                    mesh.patch((a, b, c, d), "Charcoal", (0, -dz, dy))
                    break

    mesh.patch(((.669, .136, .105), (.669, .917, .105),
                (.669, .896, .435), (.669, .136, .435)), "Vent", (1, 0, 0))


def build_ducts(mesh):
    # Use the housing's exact inner edge for the lip. The floor climbs into
    # the waist along the same continuous ramp on both sides.
    floor_stations = [
        (FRONT_CAP_Y, .179, .111), (1.840, .218, .171), (1.500, .258, .154),
        (1.125, .331, .160), (.865, .405, .230), (.625, .519, .392),
        (.433, .638, .501),
    ]
    ys = sorted({y for y in housing_stations() if .433 <= y <= FRONT_CAP_Y}
                | {row[0] for row in floor_stations}, reverse=True)
    top, bevel, outer, inner = [], [], [], []
    for y in ys:
        x, _, z = housing_inner(y)
        floor_x, floor_z = station_at(floor_stations, y)
        top.append((x, y, z))
        bevel.append((x - .029, y, max(floor_z + .018, z - .058)))
        outer.append((x - .047, y, floor_z))
        inner.append((min(floor_x, x - .048), y, floor_z))
    strip(mesh, top, bevel, "Charcoal", (-1, 0, .5))
    strip(mesh, bevel, outer, "Vent", (-1, 0, .12))
    strip(mesh, outer, inner, "Charcoal", (0, 0, 1))
    under = [(0, y, min(.095, z)) for x, y, z in inner]
    strip(mesh, outer, under, "Charcoal", (0, 0, -1))

    splitter = [(0, 2.329, .087), (.255, 2.280, .085), (.595, 2.178, .082), (.921, 2.152, .080)]
    front_floor = [(0, 2.126, .112), inner[0], outer[0], (.904, FRONT_CAP_Y, .151)]
    strip(mesh, splitter, front_floor, "Charcoal", (0, 0, 1))
    strip(mesh, splitter, [(x, y - .010, z - .024) for x, y, z in splitter],
          "Charcoal", (0, 1, 0))


    # Two inclined turning vanes across the duct, below the painted lips.
    for y, xi, xo, z in ((1.708, .270, .429, .188), (1.130, .367, .427, .167)):
        blade = ((xi, y + .069, z), (xo, y - .033, z + .011),
                 (xo, y - .162, z + .071), (xi + .031, y - .087, z + .067))
        mesh.patch(blade, "Charcoal", (0, 0, 1))
        mesh.patch((blade[3], blade[2], (xo, y - .172, z + .015),
                    (xi + .031, y - .092, z)), "Vent", (0, -1, 0))

    # Turn the front cap into a dark inset socket with a fine blade of light.
    socket_y = FRONT_CAP_Y + .009
    blade_y = FRONT_CAP_Y + .011
    lamp = [(.524, socket_y, .183), (.767, socket_y, .149),
            (.788, socket_y, .200), (.541, socket_y, .231)]
    mesh.patch(lamp, "Vent", (0, 1, 0))
    mesh.patch(((.552, blade_y, .192), (.755, blade_y, .165),
                (.760, blade_y, .185), (.556, blade_y, .212)), "LightWhite", (0, 1, 0))


def span(mesh, outline, inset, material, normal):
    for i, p in enumerate(outline):
        j = (i + 1) % len(outline)
        mesh.patch((p, outline[j], inset[j], inset[i]), material, normal)


def rear_from_draft(point):
    x, y, z = point
    y_scale = .72 if y <= -HALF_BASE else (HALF_BASE - .733) / (HALF_BASE - .970)
    return x * 1.047, -HALF_BASE + (y + HALF_BASE) * y_scale, z * 1.115


def rear_to_draft(point):
    x, y, z = point
    y_scale = .72 if y <= -HALF_BASE else (HALF_BASE - .733) / (HALF_BASE - .970)
    return x / 1.047, -HALF_BASE + (y + HALF_BASE) / y_scale, z / 1.115


def build_rear(body):
    mesh = Panels()
    # Each deck opening is an actual cutout in the skin, beside an ivory-topped spine.
    seam = [rear_to_draft(point) for point in glass_row(GLASS_ROWS[-1])]
    seam_index = GLASS_SPANS.index(GLASS_SPINE_FRACTION)
    spine = [seam[0], (0, -1.215, 1.010),
             (0, -1.69, .909), (0, -2.02, .819)]
    spine_edge = [seam[seam_index], (.192, -1.215, 1.001),
                  (.189, -1.69, .901), (.168, -2.02, .810)]
    mesh.patch((*seam[:seam_index + 1], spine_edge[1], spine[1]), "Paint", (0, 0, 1), "spine")
    strip(mesh, spine[1:], spine_edge[1:], "Paint", (0, 0, 1), "spine")
    rim = [(.219, -1.122, 1.009), (.463, -1.176, .959), (.572, -1.343, .919),
           (.567, -2.121, .734), (.230, -2.121, .736)]
    frame = [(.200, -1.091, 1.017), (.487, -1.143, .967), (.607, -1.319, .924),
             (.604, -2.147, .725), (.204, -2.146, .730)]
    wall = [(x + (.014 if x < .3 else -.014), y + (-.022 if y > -1.45 else .024), z - .102)
            for x, y, z in rim]
    span(mesh, frame, rim, "Charcoal", (0, 0, 1))
    centre = sum((Vector(p) for p in rim), Vector((0, 0, 0))) / len(rim)
    for i, start in enumerate(rim):
        j = (i + 1) % len(rim)
        inside = centre - (Vector(start) + Vector(rim[j])) * .5
        mesh.patch((start, rim[j], wall[j], wall[i]), "Vent", (inside.x, inside.y, .25))
    mesh.patch(wall, "Vent", (0, 0, 1))
    # Close the upper throat behind the first louver, including the narrow
    # seam between the vent frame and the rising centre spine.
    mesh.patch((frame[0], frame[1], wall[1], wall[0]), "Vent", (0, -1, .3))
    strip(mesh, spine_edge, [frame[0], (.205, -1.215, .992),
                             (.204, -1.690, .846), frame[-1]], "Paint", (0, 0, 1))
    outer = [seam[-1], (.569, -1.144, .844), (.661, -1.384, .812),
             (.652, -2.170, .698)]
    # One transition strip begins exactly at the glazing edge and follows
    # the outer vent surround down into the rear quarter.
    rear_shoulder = (.385, -1.075, .983)
    mesh.patch((seam[seam_index], seam[seam_index + 1], rear_shoulder, frame[0]), "Paint", (0, 0, 1))
    mesh.patch((rear_shoulder, *seam[seam_index + 1:], outer[1]), "Paint", (1, 0, 1))
    mesh.patch((rear_shoulder, outer[1], frame[1], frame[0]), "Paint", (0, 0, 1))
    strip(mesh, frame[1:4], outer[1:], "Paint", (0, 0, 1))
    channel_outer = [rear_to_draft(housing_inner(max(SIDE[-1][0], rear_from_draft(p)[1])))
                     for p in outer]


    for i in range(7):
        y = -1.292 - i * .117
        x_out = min(.553, .465 + i * .049)
        z = .967 + .248 * (y + 1.292)
        slat = ((.230, y, z + .010), (x_out, y, z - .014),
                (x_out, y - .078, z - .034), (.230, y - .078, z - .010))
        mesh.patch(slat, "Charcoal", (0, 0, 1))
        mesh.patch((slat[2], slat[3], (.230, y - .071, z - .025),
                    (x_out, y - .071, z - .049)), "Vent", (0, -1, 0))

    # Lateral deck gulley between the vents and rear fender.
    bath = [(x + .003, y, z - .185) for x, y, z in outer]
    strip(mesh, outer, bath, "Vent", (1, 0, .35))
    strip(mesh, bath, channel_outer, "Charcoal", (-1, 0, 1))
    mesh.patch((spine_edge[-1], frame[-1], (0, -2.147, .729), spine[-1]), "Vent", (0, 0, 1))
    for i in range(3):
        y = -2.030 - i * .045
        z = .797 - i * .026
        mesh.patch(((0, y, z), (.169, y, z), (.170, y - .026, z - .019),
                    (0, y - .026, z - .019)), "Charcoal", (0, 0, 1))

    # Angular outer corners and a recessed rear fascia, with the diffuser below it.
    brow = [(0, -2.159, .720), (.333, -2.169, .726), (.648, -2.180, .701),
            (.781, -2.166, .628), (.861, -2.146, .552)]
    fascia = [(0, -2.100, .564), (.333, -2.108, .572), (.648, -2.101, .554),
              (.731, -2.088, .514), (.790, -2.075, .432)]
    sill = [(0, -2.181, .331), (.254, -2.180, .331), (.347, -2.184, .418),
            (.697, -2.145, .420), (.831, -2.131, .359)]
    strip(mesh, brow, fascia, "Charcoal", (0, -1, 1))
    strip(mesh, fascia, sill, "Vent", (0, -1, 0))
    mesh.patch(((0, -2.192, .438), (.234, -2.191, .438), (.331, -2.191, .534),
                (.248, -2.186, .603), (0, -2.186, .603)), "Charcoal", (0, -1, 0))
    lamp_bezel = ((.266, -2.152, .602), (.722, -2.128, .581),
                  (.738, -2.128, .511), (.286, -2.152, .516))
    lamp_pocket = ((.282, -2.136, .587), (.708, -2.117, .569),
                   (.715, -2.117, .524), (.299, -2.136, .527))
    span(mesh, lamp_bezel, lamp_pocket, "Vent", (0, -1, 0))
    mesh.patch(lamp_pocket, "Vent", (0, -1, 0))
    for a, b in ((.302, .484), (.504, .695)):
        def blade(x, height):
            t = (x - .302) / .393
            return x, -2.177 + .020 * t, height - .014 * t

        mesh.patch((blade(a, .543), blade(b, .543), blade(b - .006, .566), blade(a - .005, .566)),
                   "LightRed", (0, -1, 0))
    port = ((0, -2.191, .318), (.238, -2.191, .318), (.319, -2.185, .393),
            (.232, -2.195, .458), (0, -2.195, .458))
    throat_port = ((0, -2.167, .336), (.226, -2.167, .336), (.289, -2.167, .392),
                   (.226, -2.167, .443), (0, -2.167, .443))
    span(mesh, port, throat_port, "Charcoal", (0, -1, 0))
    mesh.patch(throat_port, "Vent", (0, -1, 0))
    mesh.patch(((0, -2.172, .352), (.228, -2.172, .352), (.249, -2.170, .371),
                (0, -2.170, .371)), "Charcoal", (0, -1, 0))

    mesh.patch(((.006, -2.193, .514), (.031, -2.193, .575), (.078, -2.193, .575)),
               "Emblem", (0, -1, 0))

    floor = [(0, -2.067, .098), (.254, -2.077, .098), (.347, -2.073, .099),
             (.693, -2.045, .106), (.831, -2.036, .106)]
    throat = [(x * .91, -1.66, .091) for x, y, z in floor]
    roof = [(x * .91, -1.72, .159) for x, y, z in sill]
    strip(mesh, sill, roof, "Charcoal", (0, 0, -1))
    strip(mesh, floor, throat, "Charcoal", (0, 0, 1))
    strip(mesh, roof, throat, "Vent", (0, -1, 0))
    strip(mesh, floor, [(x, y + .023, .073) for x, y, z in floor], "Charcoal", (0, -1, 0))
    for x, y, z in (sill[1], (.531, -2.162, .419), sill[-1]):
        fin = [(x, y, z), (x - .014, y + .106, .100),
               (x - .035, -1.740, .093), (x - .035, -1.740, .166)]
        back = [(a + .021, b, c) for a, b, c in fin]
        mesh.patch(fin, "Charcoal", (-1, 0, 0))
        mesh.patch(back, "Charcoal", (1, 0, 0))
        span(mesh, fin, back, "Charcoal", (0, -1, 0))
    mesh.patch((brow[-2], brow[-1], (.829, -2.079, .369), (.771, -2.123, .425)),
               "Paint", (0, -1, 0))
    mesh.patch((brow[-1], (.877, -2.170, .544), (.810, -2.050, .290), (.829, -2.079, .369)),
               "Paint", (1, -1, 0))

    for material, group, tri in mesh.faces:
        points = tuple(Vector(rear_from_draft(p)) for p in tri)
        body.faces.append((material, group, points))


def paint_profile(target, source, groups, profile, project, offset, material):
    offset = Vector(offset)
    for _, group, tri in source.faces:
        if group in groups:
            clipped, _ = cut_polygon(tri, profile, project)
            if clipped:
                target.patch(tuple(p + offset for p in clipped), material,
                             (tri[1] - tri[0]).cross(tri[2] - tri[0]))


# Polygon lettering, with an italic baseline for the racing number.
GLYPHS = {
    "2": [((0, .99), (.92, .99), (1, .88), (1, .53), (.86, .43), (.28, .35),
           (.23, .21), (1, .21), (1, 0), (0, 0), (0, .34), (.11, .49),
           (.77, .60), (.77, .77), (0, .77))],
    "7": [((0, 1), (1, 1), (1, .80), (.51, 0), (.20, 0), (.70, .78), (0, .78))],
    "V": [((0, 1), (.23, 1), (.50, .23), (.77, 1), (1, 1), (.63, 0), (.37, 0))],
    "A": [((0, 0), (.32, 1), (.52, 1), (.21, 0)),
          ((.48, 1), (.68, 1), (1, 0), (.79, 0)),
          ((.20, .23), (.80, .23), (.74, .41), (.26, .41))],
    "N": [((0, 0), (.21, 0), (.21, 1), (0, 1)),
          ((.20, .99), (.79, .30), (.80, 0), (.20, .68)),
          ((.79, 0), (1, 0), (1, 1), (.79, 1))],
    "D": [((0, 0), (.22, 0), (.22, 1), (0, 1)),
          ((.22, .80), (.68, .80), (.79, .69), (.79, .31), (.68, .20),
           (.22, .20), (.22, 0), (.75, 0), (1, .25), (1, .75), (.75, 1), (.22, 1))],
    "E": [((1, 1), (0, 1), (0, 0), (1, 0), (1, .19), (.23, .19),
           (.23, .42), (.86, .42), (.86, .61), (.23, .61), (.23, .81), (1, .81))],
}


def lettering(text, width, height, origin, italic=0, direction=1):
    spacing = .17 if len(text) > 2 else .13
    advance = width / (len(text) + (len(text) - 1) * spacing + italic)
    u, v = origin
    for i, letter in enumerate(text):
        for outline in GLYPHS[letter]:
            polygon = [Vector((u + direction * advance * (i * (1 + spacing) + x + italic * y),
                               v + height * y, 0)) for x, y in outline]
            for tri in tessellate_polygon([polygon]):
                yield tuple((polygon[i].x, polygon[i].y) for i in tri)


def build_livery(core, sides, materials):
    mesh = Panels()
    paint_profile(mesh, core, {"nose", "nose_L", "nose_tip", "nose_tip_L"},
                  ((-.130, 2.348), (.130, 2.348), (.202, 1.258), (-.202, 1.258)),
                  top_projection, (0, .0013, .0025), "Ivory")
    angle = math.radians(23)
    across = Vector((-math.cos(angle), math.sin(angle)))
    uphill = Vector((-math.sin(angle), -math.cos(angle)))
    centre = Vector((0, 1.945))
    for glyph in lettering("27", .250, .243, (-.125, -.1215), .16):
        upright = tuple(tuple(centre + across * u + uphill * v) for u, v in glyph)
        paint_profile(mesh, core, {"nose", "nose_L"}, upright,
                      top_projection, (0, .0015, .0045), "LiveryDark")


    paint_profile(mesh, sides, {"spine", "spine_L"},
                  ((-.139, -.40), (.139, -.40), (.141, -1.832), (-.141, -1.832)),
                  top_projection, (0, 0, .0025), "Ivory")

    for side in (1, -1):
        suffix = "" if side == 1 else "_L"
        # The band is defined against the flank in the same side elevation
        # used for the body. Its upper and lower edges share the same sweep.
        belt = [(.895, .466, .381), (.760, .494, .400), (.495, .530, .425),
                (.120, .572, .460), (-.300, .629, .513), (-.685, .697, .579),
                (-.958, .775, .653), (-1.160, .863, .822)]
        number = ((-.078, .137), (-.365, .407), (-.911, .467), (-1.027, .137))
        offset = (side * .0025, 0, 0)
        for a, b in zip(belt, belt[1:]):
            y0, top0, low0 = a
            y1, top1, low1 = b
            paint_profile(mesh, sides, {"flank" + suffix},
                          ((y0, top0), (y1, top1), (y1, low1), (y0, low0)),
                          side_projection, offset, "Ivory")


        paint_profile(mesh, sides, {"flank" + suffix}, number, side_projection, offset, "Ivory")
        for glyph in lettering("27", .387, .207, (-.766 if side > 0 else -.379, .163), .23, side):
            paint_profile(mesh, sides, {"flank" + suffix}, glyph,
                          side_projection, (side * .0043, 0, .0012), "LiveryDark")
        for glyph in lettering("VANDEN", .432, .062, (-.388 if side > 0 else .044, .501), .08, side):
            # Follow the rise of the belt line.
            glyph = tuple((u, v - .117 * u) for u, v in glyph)
            paint_profile(mesh, sides, {"flank" + suffix}, glyph,
                          side_projection, (side * .0043, 0, .0012), "LiveryDark")

        # An open, shallow chevron wraps from the shoulder to the front wedge.
        def chevron_projection(p):
            return side * p.x, p.z + 1.34 * (FRONT_CAP_Y - p.y)

        for arm in (
            ((.494, .443), (.700, .281), (.711, .348), (.506, .519)),
            ((.700, .281), (.892, .469), (.894, .547), (.711, .348)),
        ):
            paint_profile(mesh, sides, {"housing" + suffix, "flank" + suffix, "front_cap" + suffix},
                          arm, chevron_projection, (side * .0011, .0014, .0020), "Ivory")
    return mesh.object("Livery", materials)


def build_wheel(materials, name, x, y):
    mesh = Panels()
    direction = 1 if x > 0 else -1
    profile = [
        (-.150, .292, "Tire"), (-.150, .330, "Tire"), (-.129, .354, "Tire"),
        (-.098, WHEEL_R, "Tire"), (.098, WHEEL_R, "Tire"), (.129, .354, "Tire"),
        (.150, .330, "Tire"), (.150, .299, "Cover"), (.148, .291, "Cover"),
        (.147, .268, "Cover"), (.148, .114, "Cover"), (.150, .091, "Cover"),
        (.150, 0, "Cover"),
    ]
    count = 48
    angles = [math.tau * i / count for i in range(count)]

    def ring(axial, radius):
        r = radius if radius == WHEEL_R else radius * WHEEL_R / .36
        return [(direction * axial * WHEEL_W / .3, r * math.cos(a), r * math.sin(a)) for a in angles]

    for (ax, ar, _), (bx, br, key) in zip(profile, profile[1:]):
        a, b = ring(ax, ar), ring(bx, br)
        for i, angle in enumerate(angles):
            j = (i + 1) % count
            radial = (direction * (ar - br), (bx - ax) * math.cos(angle), (bx - ax) * math.sin(angle))
            mesh.patch((a[i], a[j], b[j], b[i]), key, radial)
    mesh.patch(ring(-.150, .292), "Cover", (-direction, 0, 0))
    # Broad flattened cover, with a split V matching the graphic on the rear fascia.
    for arm in (-1, 1):
        mesh.patch(((direction * (WHEEL_W / 2 + .0006), arm * .006, -.056),
                    (direction * (WHEEL_W / 2 + .0006), arm * .031, .055),
                    (direction * (WHEEL_W / 2 + .0006), arm * .087, .055)), "Emblem", (direction, 0, 0))
    for i in range(8):
        angle = math.tau * (i + .5) / 8
        corners = [(direction * (WHEEL_W * .149 / .30), r * WHEEL_R / .36 * math.cos(angle + a), r * WHEEL_R / .36 * math.sin(angle + a))
                   for r, a in ((.272, -.029), (.291, -.026), (.291, .026), (.272, .029))]
        mesh.patch(corners, "Charcoal", (direction, 0, 0))
    obj = mesh.object(name, materials)
    obj.location = (x, y, WHEEL_R)
    return obj


def build_undertray_details(materials):
    metal = materials["Charcoal"]
    dark = materials["Vent"]
    pieces = []
    # The fixed mock links stay on the rear axle. The front wheels need
    # the space occupied by those details to steer and move on suspension.
    axle = -HALF_BASE
    for side in (-1, 1):
        for leg in (-1, 1):
            start = Vector((side * .518, axle + leg * .195, .139))
            end = Vector((side * .707, axle + leg * .019, .238))
            beam = end - start
            pieces.append(box("LowerLink", (start + end) * .5,
                              (.045, .043, beam.length), metal,
                              beam.to_track_quat("Z", "Y").to_euler()))
        pieces.append(box("HubMount", (side * .697, axle, .253), (.049, .143, .100), dark))
    for y, width in ((.93, .61), (-.30, .91), (-1.35, .67)):
        pieces.append(box("SkidPanel", (0, y, .072), (width, .34, .021), metal))
    return pieces

def wheel_dimensions(wheel):
    points = [v.co for v in wheel.data.vertices]
    return max(math.hypot(p.y, p.z) for p in points), max(abs(p.x) for p in points)


def add_well_liners(body, m, wheels):
    """Back faces are culled in Unity, so looking into a wheel well showed straight through the
    bodywork. Copy the faces around each wheel with flipped normals in charcoal to line the wells."""
    mats = body.data.materials
    if m["Charcoal"].name not in mats:
        mats.append(m["Charcoal"])
    charcoal = list(mats).index(m["Charcoal"])
    bm = bmesh.new()
    bm.from_mesh(body.data)
    wells = [(w.location, *wheel_dimensions(w)) for w in wheels]
    picked = []
    for face in bm.faces:
        c = face.calc_center_median()
        if c.z < .1:
            continue
        if any(abs(c.x - hub.x) < half_width + .29 and
               math.hypot(c.y - hub.y, c.z - hub.z) < radius + .30
               for hub, radius, half_width in wells):
            picked.append(face)
    copied = bmesh.ops.duplicate(bm, geom=picked)["geom"]
    faces = [f for f in copied if isinstance(f, bmesh.types.BMFace)]
    bmesh.ops.reverse_faces(bm, faces=faces)
    for face in faces:
        face.material_index = charcoal
    bm.to_mesh(body.data)
    bm.free()
    return len(faces)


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
    paint_id = donor.materials.find("V720R_Paint")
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
    core = build_core()
    sides = build_fenders()
    inset_side_intake(sides)
    build_ducts(sides)
    build_rear(sides)
    sides.mirror()

    livery = build_livery(core, sides, m)
    canopy = build_canopy(m)
    core.faces.extend(sides.faces)
    skin = core.object("Coachwork", m)
    floor_sections = [
        ((-.180, 2.15, .077), (.180, 2.15, .077), (.180, 2.15, .104), (-.180, 2.15, .104)),
        ((-.485, 1.01, .073), (.485, 1.01, .073), (.485, 1.01, .126), (-.485, 1.01, .126)),
        ((-.708, .53, .075), (.708, .53, .075), (.708, .53, .147), (-.708, .53, .147)),
        ((-.769, -.811, .076), (.769, -.811, .076), (.769, -.811, .141), (-.769, -.811, .141)),
        ((-.733, -1.622, .080), (.733, -1.622, .080), (.733, -1.622, .150), (-.733, -1.622, .150)),
    ]
    tray = loft("Undertray", floor_sections, m["Charcoal"])
    body = join("Body", [skin, tray, *build_undertray_details(m)])
    wheels = [
        build_wheel(m, "Wheel_" + axle + side, x, y)
        for axle, y in (("F", HALF_BASE), ("R", -HALF_BASE))
        for side, x in (("L", -HALF_TRACK), ("R", HALF_TRACK))
    ]
    add_well_liners(body, m, wheels)
    for mesh_obj in (body, canopy, *wheels):
        smooth_mesh(mesh_obj)
    match_livery_normals(livery, body)
    root = bpy.data.objects.new("V720R", None)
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
    floor_mat = material("Floor", (0.55, 0.56, 0.58, 1), 0.9)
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
        ("side", (12, 0, zc), (0, 0, zc), 5.4),
        ("top", (0, 0, 12), (0, 0, 0), 5.4),
        ("rear", (0, -12, zc), (0, 0, zc), 3.4),
        ("three_quarter", (6.2, 6.6, 2.6), (0, 0.15, 0.15), None),
        ("three_quarter_rear", (-5.6, -6.8, 2.4), (0, -0.1, 0.15), None),
    ]
    paths = []
    for name, loc, target, ortho in views:
        cam = camera("Cam_" + name, loc, target, ortho, lens=55)
        if name == "top":
            cam.rotation_euler = (0, 0, math.radians(-90))
        scene.camera = cam
        path = os.path.join(out_dir, f"v720r_{name}.png")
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
        with open(os.path.join(out, "v720r_stats.txt"), "w", encoding="utf-8") as report:
            report.writelines(f"{name}: {count}\n" for name, count in stats.items())
            report.write(f"Total triangles: {sum(stats.values())}\n")
            for wheel, margin in clearances.items():
                report.write(f"Front tyre {wheel} certified clearance: at least {margin:.1f} mm\n")
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "vanden_v720r.blend"))
        if options.fbx:
            export_fbx(root, os.path.abspath(options.fbx))
        if options.render:
            paths = render_views(out)
            contact_sheet([paths[i] for i in (4, 1, 0, 2)], os.path.join(out, "v720r_sheet.png"))
        with open(done, "w", encoding="utf-8") as marker:
            marker.write("ok\n")
    except Exception:
        with open(error, "w", encoding="utf-8") as report:
            traceback.print_exc(file=report)
        raise


if __name__ == "__main__":
    main()
