"""Geometry, export and review helpers for the scripted RingRunners track kit."""

from math import cos, pi, sin
from pathlib import Path
import struct
import zlib

import bmesh
import bpy
import numpy as np
from mathutils import Vector

LENGTH = 3.0
TURN = pi / 6
RADIUS = LENGTH / TURN


def srgb(hexcode):
    def linear(channel):
        return channel / 12.92 if channel < 0.04045 else ((channel + 0.055) / 1.055) ** 2.4

    return tuple(linear(int(hexcode[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1,)


def material(name, color, rough=0.65, metal=0.0, emission=0.0):
    existing = bpy.data.materials.get(name)
    if existing:
        return existing
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = srgb(color)
    mat.roughness, mat.metallic = rough, metal
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = mat.diffuse_color
    shader.inputs["Roughness"].default_value = rough
    shader.inputs["Metallic"].default_value = metal
    if emission:
        shader.inputs["Emission Color"].default_value = mat.diffuse_color
        shader.inputs["Emission Strength"].default_value = emission
    return mat


def palette():
    entries = {
        "ivory": ("Track_Ivory", "E3D9C2", .73, .0),
        "barrier_ivory": ("Track_Barrier_Ivory", "EBE6D9", .73, .0),
        "charcoal": ("Track_Charcoal", "34383E", .58, .26),
        "orange": ("Track_Orange", "EC782C", .53, .08),
        "rubber": ("Rubber", "252529", .88, .0),
        "mesh": ("Mesh", "586064", .63, .33),
        "amber": ("Emissive_Amber", "FFB947", .37, .0, 2.0),
        "cyan": ("Emissive_Cyan", "55DDE6", .33, .0, 1.6),
        "burgundy": ("Kerb_Burgundy", "8C202B", .67, .0),
        "blank": ("Display_Blank", "20292F", .62, .10),
        "glass": ("Glass", "ABBABE", .27, .15),
    }
    return {key: material("MAT_RR_" + args[0], *args[1:]) for key, args in entries.items()}


def empty(name, location=(0, 0, 0), rotation=None, parent=None):
    obj = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = location
    obj.empty_display_type = "ARROWS"
    obj.empty_display_size = .22
    if rotation is not None:
        obj.rotation_euler = rotation
    return obj


def socket(root, name, location, tangent=(0, 1, 0)):
    rotation = Vector(tangent).to_track_quat("Y", "Z").to_euler()
    return empty("Socket_" + name, location, rotation, root)


def mesh(name, vertices, faces, materials=(), indices=None, parent=None, closed=True):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    if closed:
        bm = bmesh.new()
        bm.from_mesh(data)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(data)
        bm.free()
    data.update()
    for mat in materials:
        data.materials.append(mat)
    if indices is not None:
        for face, index in zip(data.polygons, indices, strict=True):
            face.material_index = index
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    return obj


def loft(name, rings, mat, parent=None):
    n = len(rings[0])
    faces = [tuple(reversed(range(n)))]
    for start in range(0, (len(rings) - 1) * n, n):
        for i in range(n):
            j = (i + 1) % n
            faces.append((start + i, start + j, start + n + j, start + n + i))
    faces.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
    return mesh(name, [v for ring in rings for v in ring], faces, (mat,) if mat else (), parent=parent)


def taper(name, levels, mat, parent=None, cut=0):
    """Levels contain (centre X, centre Y, Z, width, depth)."""
    rings = []
    for x, y, z, width, depth in levels:
        a, b = width / 2, depth / 2
        c = min(cut, a * .45, b * .45)
        perimeter = [(-a, -b), (a, -b), (a, b), (-a, b)]
        if c:
            perimeter = [(-a+c,-b), (a-c,-b), (a,-b+c), (a,b-c),
                         (a-c,b), (-a+c,b), (-a,b-c), (-a,-b+c)]
        rings.append([(x+dx, y+dy, z) for dx, dy in perimeter])
    return loft(name, rings, mat, parent)


def box(name, center, size, mat=None, parent=None, cut=0):
    x, y, z = size
    obj = taper(name, [(0, 0, -z/2, x, y), (0, 0, z/2, x, y)], mat, parent, cut)
    obj.location = center
    return obj


def beam(name, a, b, size, mat, parent):
    start, end = Vector(a), Vector(b)
    delta = end - start
    obj = box(name, (start + end) / 2, (*size, delta.length), mat, parent)
    obj.rotation_euler = delta.to_track_quat("Z", "Y").to_euler()
    return obj


def cylinder(name, center, radius, depth, mat, parent, axis=(0, 0, 1), sides=12):
    rings = [[(radius*cos(2*pi*i/sides), radius*sin(2*pi*i/sides), z)
              for i in range(sides)] for z in (-depth/2, depth/2)]
    obj = loft(name, rings, mat, parent)
    obj.location = center
    obj.rotation_euler = Vector(axis).to_track_quat("Z", "Y").to_euler()
    for face in list(obj.data.polygons)[1:-1]:
        face.use_smooth = True
    return obj


def plate(name, parent, center, size, mat, front=1):
    x, y, z = center
    w, h = (v / 2 for v in size)
    points = [(x+front*w, y, z-h), (x-front*w, y, z-h),
              (x-front*w, y, z+h), (x+front*w, y, z+h)]
    obj = mesh(name, [(a-x, b-y, c-z) for a,b,c in points], [(0,1,2,3)],
               (mat,), parent=parent, closed=False)
    obj.location = center
    uv = obj.data.uv_layers.new(name="UVMap")
    for loop, coord in zip(uv.data, ((0,0),(1,0),(1,1),(0,1)), strict=True):
        loop.uv = coord
    return obj


def join(name, objects):
    if len(objects) == 1:
        objects[0].name = name
        return objects[0]
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    objects[0].name = name
    return objects[0]


def collision(obj, part):
    obj.name = "COL_" + part
    obj.hide_render = True
    obj.display_type = "WIRE"
    return obj


def render_meshes(root):
    return [obj for obj in root.children_recursive
            if obj.type == "MESH" and not obj.name.startswith("COL_")]


def path_point(s, x, z, curved):
    if not curved:
        return x, s, z
    angle = s / RADIUS
    return RADIUS * (1 - cos(angle)) + x*cos(angle), (RADIUS-x)*sin(angle), z


def path_sockets(root, curved):
    socket(root, "Start", (0, 0, 0))
    angle = TURN if curved else 0
    socket(root, "End", path_point(LENGTH, 0, 0, curved), (sin(angle), cos(angle), 0))


def sweep(name, parent, profile, stations, curved, materials=(), paint=None, pockets=None,
          bands=None):
    """Sweep (X,Z) coordinates, with optional paint bands between two profile vertices.

    Bands specify the spans, first and last profile vertices, fractional cuts along
    each of those vertices' sweep lines, and the material for alternating faces.
    """
    points = [path_point(s, x, z, curved) for s in stations for x, z in profile]
    n = len(profile)
    faces = [tuple(reversed(range(n)))]
    indices = [0]
    for span, (s0, s1) in enumerate(zip(stations, stations[1:])):
        cuts = {}
        if bands and span in bands[0]:
            _, first, last, bottom, top, band_material = bands
            z0, z1 = profile[first][1], profile[last][1]
            for edge in range(first, last + 1):
                start, end = span * n + edge, (span + 1) * n + edge
                height = (profile[edge][1] - z0) / (z1 - z0)
                cuts[edge] = [start]
                for lo, hi in zip(bottom, top, strict=True):
                    along = lo + (hi - lo) * height
                    cuts[edge].append(len(points))
                    # Follow the sweep facet's chord, including on curved pieces.
                    points.append(tuple(a + (b - a) * along
                                        for a, b in zip(points[start], points[end], strict=True)))
                cuts[edge].append(end)
        for edge in range(n):
            following = (edge + 1) % n
            face = [span*n+edge, span*n+following, (span+1)*n+following, (span+1)*n+edge]
            index = paint((s0+s1)/2, edge) if paint else 0
            if edge in cuts and following in cuts:
                lower, upper = cuts[edge], cuts[following]
                for i in range(len(lower) - 1):
                    faces.append((lower[i], upper[i], upper[i+1], lower[i+1]))
                    indices.append(band_material if i % 2 else index)
                continue
            if following in cuts:
                a, _, c, d = face
                row = cuts[following]
                faces.extend((a, u, v) for u, v in zip(row,row[1:]))
                faces.append((a,c,d))
                indices.extend([index] * len(row))
                continue
            if edge in cuts:
                _, b, c, d = face
                row = cuts[edge]
                faces.extend((u, b, v) for u, v in zip(row,row[1:]))
                faces.append((b,c,d))
                indices.extend([index] * len(row))
                continue
            inset_sign = (pockets or {}).get((span, edge))
            if inset_sign is None:
                faces.append(face)
                indices.append(index)
                continue
            x0, z0 = profile[edge]
            x1, z1 = profile[following]
            rim = []
            floor = []
            for offset, ring in ((0, rim), (.042 * inset_sign, floor)):
                for along, height in ((.11,.22), (.11,.78), (.89,.78), (.89,.22)):
                    ring.append(len(points))
                    points.append(path_point(s0 + (s1-s0)*along, x0+(x1-x0)*height+offset,
                                             z0+(z1-z0)*height, curved))
            for outer, inner in ((face, rim), (rim, floor)):
                for i in range(4):
                    j = (i + 1) % 4
                    faces.append((outer[i], outer[j], inner[j], inner[i]))
                    indices.append(index)
            faces.append(tuple(floor))
            indices.append(3)
    faces.append(tuple(range(len(stations)*n-n, len(stations)*n)))
    indices.append(0)
    return mesh(name, points, faces, materials, indices if materials else None, parent)


def export_fbx(root, path):
    """Use the V-720R Unity preset and spin only during export."""
    path = Path(path).resolve()
    path.parent.mkdir(parents=True, exist_ok=True)
    saved = root.rotation_euler.z
    root.rotation_euler.z += pi
    try:
        bpy.context.view_layer.update()
        members = set(root.children_recursive)
        members.add(root)
        for obj in bpy.context.scene.objects:
            obj.select_set(obj in members)
        result = bpy.ops.export_scene.fbx(
            filepath=str(path), use_selection=True, object_types={"EMPTY", "MESH"},
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
            bake_space_transform=True, axis_forward="Y", axis_up="Z",
            mesh_smooth_type="FACE", use_mesh_modifiers=True, add_leaf_bones=False,
            bake_anim=False, path_mode="AUTO")
        if "FINISHED" not in result or not path.is_file() or path.stat().st_size == 0:
            raise RuntimeError(f"FBX export did not finish for {path}")
    finally:
        root.rotation_euler.z = saved
        bpy.context.view_layer.update()


def studio(engine):
    scene = bpy.context.scene
    try:
        scene.render.engine = engine
    except TypeError as exc:
        raise RuntimeError(f"Render engine unavailable: {engine}") from exc
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "AgX"
    scene.world.color = (.30, .30, .30)
    scene.render.resolution_percentage = 100
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "MATERIAL"
    shading.show_shadows = True
    shading.show_cavity = True
    shading.cavity_type = "BOTH"
    shading.show_object_outline = False
    if engine == "BLENDER_EEVEE" and hasattr(getattr(scene, "eevee", None), "taa_render_samples"):
        scene.eevee.taa_render_samples = 16
    floor = box("Preview_Ground", (0, 0, -.061), (500, 500, .12),
                material("Preview_Ground", "77797D", .94))
    for name, rotation, energy in (
        ("Key", (.57, -.47, -.32), 2.7),
        ("Fill", (.73, .46, 2.35), .85),
    ):
        data = bpy.data.lights.new(name, "SUN")
        data.energy, data.angle = energy, .17
        lamp = bpy.data.objects.new(name, data)
        scene.collection.objects.link(lamp)
        lamp.rotation_euler = rotation
    cam = bpy.data.objects.new("Preview_Camera", bpy.data.cameras.new("Preview_Camera"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    return floor, cam


def bounds(roots):
    bpy.context.view_layer.update()
    return [obj.matrix_world @ Vector(corner)
            for root in roots for obj in render_meshes(root)
            for corner in obj.bound_box]


def render(path, cam, points, direction, size, perspective=False, padding=1.16):
    width, height = size
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = size
    rotation = Vector(direction).to_track_quat("Z", "Y")
    matrix = rotation.to_matrix()
    coords = [matrix.transposed() @ p for p in points]
    low = Vector(tuple(min(p[i] for p in coords) for i in range(3)))
    high = Vector(tuple(max(p[i] for p in coords) for i in range(3)))
    aim = (low + high) / 2
    aspect = width / height
    span = max(high.x-low.x, (high.y-low.y)*aspect, .1) * padding
    cam.rotation_euler = rotation.to_euler()
    cam.data.clip_end = 1000
    if perspective:
        cam.data.type = "PERSP"
        cam.data.lens = 57
        dist = max(
            p.z - aim.z + padding * 2 * cam.data.lens / cam.data.sensor_width
            * max(abs(p.x-aim.x), abs(p.y-aim.y)*aspect)
            for p in coords)
    else:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = span
        dist = high.z-low.z+max(span, 2)
    cam.location = matrix @ (aim + Vector((0, 0, dist)))
    scene.render.filepath = str(Path(path).resolve())
    result = bpy.ops.render.render(write_still=True)
    if "FINISHED" not in result or not Path(path).is_file() or Path(path).stat().st_size == 0:
        raise RuntimeError(f"Render missing: {path}")


def _png_chunk(tag, payload):
    return struct.pack(">I", len(payload)) + tag + payload + struct.pack(">I", zlib.crc32(tag + payload))


def contact_sheet(paths, output, columns, gutter=12):
    """Pack equal-sized rendered tiles into an RGB PNG without a Pillow dependency."""
    tiles = []
    for path in paths:
        image = bpy.data.images.load(str(Path(path).resolve()), check_existing=False)
        width, height = image.size[:]
        pixels = np.empty(width*height*4, dtype=np.float32)
        image.pixels.foreach_get(pixels)
        tiles.append(np.rint(np.clip(pixels.reshape(height,width,4)[::-1,:,:3], 0, 1)*255).astype("uint8"))
        bpy.data.images.remove(image)
    rows = (len(tiles) + columns - 1) // columns
    sheet = np.full((rows*(height+gutter)+gutter, columns*(width+gutter)+gutter, 3), 41, dtype=np.uint8)
    for i, tile in enumerate(tiles):
        row, col = divmod(i, columns)
        y, x = gutter + row*(height+gutter), gutter + col*(width+gutter)
        sheet[y:y+height, x:x+width] = tile
    h, w = sheet.shape[:2]
    header = struct.pack(">2I5B", w, h, 8, 2, 0, 0, 0)
    scanlines = b"".join(b"\0" + row.tobytes() for row in sheet)
    Path(output).write_bytes(b"\x89PNG\r\n\x1a\n" + _png_chunk(b"IHDR", header)
                             + _png_chunk(b"IDAT", zlib.compress(scanlines)) + _png_chunk(b"IEND", b""))
