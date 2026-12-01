"""Bake the radio and camera shoulder joints. Run with Python, Pillow, and a Blender executable."""
from pathlib import Path
import math
import subprocess
import sys
import tempfile

TILE = (544, 448)
SPRITE_WIDTH = 136
UNIT = 0.025
PIVOT = 34
PROJECT = Path(__file__).resolve().parents[1]
# Radius in the body's 640-unit drawing space, then radius ratio and horizontal shear of the bore.
BORES = {
    "radio": ((40.40, 12.10 / 40.40, .019), (40.74, 12.20 / 40.74, -.022)),
    "camera": ((42.77, 17.22 / 42.77, .051), (43.04, 17.22 / 43.04, -.043)),
}


def pack(blender):
    from PIL import Image
    with tempfile.TemporaryDirectory(prefix="keybuddy-shoulders-") as directory:
        subprocess.run([blender, "--background", "--factory-startup", "--python-exit-code", "1",
                        "--python", str(Path(__file__).resolve()), "--", directory], check=True)
        atlas = Image.new("RGBA", (TILE[0] * 2, TILE[1] * 8))
        for layer, skin, side, row, column in tiles():
            with Image.open(Path(directory) / f"{skin}-{side}-{layer}.png") as tile:
                rgba = tile.convert("RGBA")
                assert tile.size == TILE and rgba.getchannel("A").getbbox(), (skin, side, layer)
                atlas.paste(rgba, (column * TILE[0], row * TILE[1]))
        path = PROJECT / "docs/art/shoulder-hardware.png"
        atlas.save(path, optimize=True)
        print(path)


def tiles():
    for band, layer in enumerate(("base", "front", "sleeve", "pivot")):
        for index, skin in enumerate(BORES):
            for column, side in enumerate((-1, 1)):
                yield layer, skin, side, 2 * band + index, column


def material(name, rgb, metallic, roughness):
    import bpy
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*rgb, 1)
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    return mat


def surface(name, rings, mat):
    import bpy
    import bmesh
    mesh = bpy.data.meshes.new(name)
    count = len(rings[0])
    faces = []
    for band in range(len(rings)):
        nxt = (band + 1) % len(rings)
        for i in range(count):
            j = (i + 1) % count
            faces.append((band * count + i, band * count + j, nxt * count + j, nxt * count + i))
    mesh.from_pydata([tuple(v * UNIT) for ring in rings for v in ring], [], faces)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    mesh.materials.append(mat)
    for face in mesh.polygons:
        face.use_smooth = True
    return obj


def turned(name, origin, axis, profile, mat):
    from mathutils import Vector
    # Closed radial section, revolved about the axle with a real hollow centre.
    across = axis.cross(Vector((0, 0, 1))).normalized()
    up = across.cross(axis).normalized()
    spokes = [across * math.cos(i * math.tau / 96) + up * math.sin(i * math.tau / 96)
              for i in range(96)]
    return surface(name, [[origin + distance * axis + radius * spoke for spoke in spokes]
                          for distance, radius in profile], mat)


def cheek(name, side, x0, x1, r0, r1, depth, thick, mat):
    from mathutils import Vector
    # Cast yoke lug, broad at the neck and rounded around the pivot.
    outline = []
    for x, radius, start in ((x1, r1, -math.pi / 2), (x0, r0, math.pi / 2)):
        for step in range(33):
            a = start + math.pi * step / 32
            outline.append((x, radius, math.cos(a), math.sin(a)))
    rings = []
    for y, shrink in ((depth, 1.5), (depth - .5, .65), (depth - 1.5, 0),
                      (depth - thick + 1.5, 0), (depth - thick + .5, .65),
                      (depth - thick, 1.5)):
        rings.append([Vector((side * (x + (r - shrink) * c), y, (r - shrink) * s))
                      for x, r, c, s in outline])
    # Face centres retain a small waist internally; planar caps remain flat.
    for y in (depth - thick, depth):
        rings.append([Vector((side * ((x0+x1)/2 + .001*(x-(x0+x1)/2+r*c)), y, .001*r*s))
                      for x, r, c, s in outline])
    return surface(name, rings, mat)


def shoulder(skin, side, column):
    from mathutils import Vector
    radius, foreshorten, shear = BORES[skin][column]
    opening = Vector((0, 0, 0))
    lateral = math.sqrt(1 - foreshorten ** 2)
    tilt = math.atan(shear)
    axis = Vector((side * lateral * math.cos(tilt), -foreshorten, side * lateral * math.sin(tilt)))
    brass = material("satin champagne", (.59, .43, .26), .68, .34)
    warm = material("aged bronze", (.31, .23, .15), .62, .38)
    rubber = material("seal", (.047, .041, .030), .06, .49)
    face = material("sage ball" if skin == "radio" else "gunmetal",
                    (.27, .31, .22) if skin == "radio" else (.12, .15, .16), .43, .34)
    nickel = material("satin nickel", (.52, .47, .38), .75, .29)
    # Its first surface sits inside the photographed aperture, leaving the original brass rim exposed.
    def sleeve(label, profile, mat):
        return turned(label, opening, axis, profile, mat)
    sleeve("pressed-in seal", [(0,radius*.82),(0,radius*.94),(.8,radius*.974),(2,radius*.956),
                               (2.6,radius*.89),(2.4,radius*.82)], rubber)
    sleeve("bearing seat", [(1.1,radius*.60),(1.1,radius*.89),(2.1,radius*.921),
                            (3.4,radius*.908),(4.6,radius*.855),(4.9,radius*.75),
                            (4.3,radius*.66),(3.5,radius*.60)], warm if skin=="radio" else brass)
    if skin == "radio":
        sleeve("socket liner", [(3.4,19),(3.4,33.1),(4.9,34.4),(6,33.3),(6.4,27),
                                (5.7,25.4),(5.7,19)], rubber)
        sleeve("rounded swivel", [(3,1),(3,29.5),(6.5,30.4),(10,29.4),(14,26.4),
                                  (18,21),(21,14.2),(21,1)], face)
        sleeve("spindle ferrule", [(16,1),(16,17.4),(18,18),(20.5,17.4),(22,16),
                                   (24,13.2),(25,12),(25,1)], brass)
    else:
        sleeve("damped mounting cone", [(3,1),(3,33.6),(4.4,34.2),(6.2,32.9),
                                        (9.6,29.4),(13,22),(15,18.2),(16,1)], face)
        sleeve("mount seal", [(6.2,28),(6.2,31.8),(7.6,32),(8.6,30.8),(8,29.3)], rubber)
        sleeve("machined trunnion", [(10,1),(10,24.2),(11.7,25.2),(13.3,24.8),
                                     (16.5,20.5),(20.3,17.2),(23,15),(23,1)], nickel)
    depth = -PIVOT * foreshorten / lateral
    r = 13.6 if skin=="radio" else 14.6
    # The link rotates between these two cheeks. Only the near cheek covers its root.
    cheek("rear lug", side, 20, PIVOT, r * .8, r, depth + 13, 6.0, warm)
    pin_at = Vector((side*PIVOT, depth + 7, 0))
    toward_camera = Vector((0, -1, 0))
    turned("hinge pin", pin_at, toward_camera,
           [(0,.1),(0,8.3),(1,9),(15,9),(16,8.3),(16,.1)], nickel)
    front = [cheek("front lug", side, 19, PIVOT, r * .8, r, depth - 6, 5.2,
                   brass if skin=="radio" else face)]
    boss = Vector((side*PIVOT, depth - 11, 0))
    front.append(turned("retaining washer", boss, toward_camera,
                        [(0,4),(0,8.7),(.6,9.2),(1.6,9.2),(2.6,8.0),(2.4,4)], warm))
    front.append(turned("recessed pin head", boss, toward_camera,
                        [(1.2,.1),(1.2,6.7),(2.0,7.4),(2.7,7.4),(3.3,6.4),
                         (3.3,3.4),(2.4,2.8),(1.8,2.8),(1.8,.1)], nickel))
    return front


def upper_sleeve(skin, side):
    from mathutils import Vector
    # The pin is four body units inside the cell, so even a short stroke can crop the distal end.
    root = Vector((-side * (SPRITE_WIDTH / 2 - 4), 0, 0))
    axis = Vector((side, -.075, 0)).normalized()
    bronze = material("brushed champagne", (.51,.38,.24), .63, .36)
    nickel = material("nickel", (.52,.49,.40), .72, .31)
    rubber = material("dark seals", (.055,.055,.045), .08, .48)
    def piece(label, profile, mat):
        return turned(label, root, axis, profile, mat)
    piece("pivot tongue", [(-.3,.1),(-.3,7),(2,9),(12,9),(18,10),(24,10),(25,.1)], bronze)
    if skin == "radio":
        enamel = material("sage enamel", (.32,.37,.27), .35, .32)
        piece("neck stop", [(12,7),(12,9.6),(13,10.5),(16,10.5),(17,9),(17,7)], rubber)
        piece("sleeve shell", [(16,4),(16,10.5),(17.5,12.7),(21,14.8),(26,15.8),
                               (68,15.8),(74,15.3),(78,13.4),(80,11),(80,4)], enamel)
        piece("neck ferrule", [(18,11),(18,13),(19,14.1),(21,14.8),(23.2,15.3),
                               (23.8,14.9),(22,13)], bronze)
        piece("outer ferrule", [(72,10),(72,15.3),(73,16),(79.5,16),
                                (81,15.5),(82,13),(85,12.7),(85,10)], bronze)
        piece("wiper", [(80,8),(80,12.6),(83,13.1),(86,12.8),(87.4,12),(87.4,8)], rubber)
        piece("slider nose", [(82,7),(82,11.3),(86,11.8),(90.8,11.8),(92,10.8),(92,7)], nickel)
    else:
        blue = material("blue-grey enamel", (.15,.225,.275), .39, .35)
        def housing(label, sections, mat):
            rings = []
            for x, half_z, half_y, front_offset in sections:
                ring = []
                for step in range(64):
                    t = math.tau * step / 64
                    c, s = math.cos(t), math.sin(t)
                    z = math.copysign(abs(s)**.55, s) * half_z
                    y = math.copysign(abs(c)**.55, c) * half_y
                    ring.append(root + Vector((side*x, y - front_offset, z)))
                rings.append(ring)
            return surface(label, rings, mat)
        housing("carriage chassis", [(12,6.5,6,0),(13,8,6.8,0),(19,12,7.9,0),
                (26,15.4,8.9,0),(31,16.2,9.2,0),(61,16.2,9.2,0),(66,15.6,8.8,0),
                (69,13.9,7.9,0),(70.6,12.9,7,0),(70.6,.15,.15,0),(12,.15,.15,0)], nickel)
        housing("inlaid cover", [(25,4.5,1.7,8.4),(27,8.1,2.1,8.6),(31,11.1,2.3,8.6),
                (57,11.1,2.3,8.6),(62,9.8,2.2,8.5),(64,7.1,1.8,8.3),
                (64,.1,.1,8.3),(25,.1,.1,8.4)], blue)
        for z in (-9.7,9.7):
            turned("guide bush", root + Vector((0,0,z)), axis,
                   [(65,.5),(65,5),(67,5.8),(74,5.8),(76,4.8),(76,.5)], bronze)
            turned("rail end", root + Vector((0,0,z)), axis,
                   [(72,.5),(72,3.6),(74,4.1),(79,4.1),(80,3.5),(80,.5)], nickel)


def hinge_cap(skin, wrist):
    from mathutils import Vector
    radius = 14.0 if wrist else 19.0
    axis = Vector((-.105, -.982, .14)).normalized()
    origin = Vector((0, 0, 0))
    metal = material("pin flange", (.49,.37,.24) if skin=="radio" else (.34,.36,.35), .73, .32)
    rim = material("pivot housing", (.24,.28,.21) if skin=="radio" else (.135,.18,.20), .48, .38)
    oil = material("bearing seal", (.038,.04,.035), .09, .51)
    def ring(label, section, finish):
        return turned(label, origin, axis, [(z*radius, r*radius) for z,r in section], finish)
    ring("radiused pivot housing", [(-.32,.04),(-.32,.79),(-.24,.92),(-.13,.99),
                                    (.02,1),(.12,.96),(.16,.87),(.16,.06)], rim)
    ring("bearing seal", [(.14,.53),(.14,.84),(.18,.85),(.23,.77),(.23,.56)], oil)
    ring("retaining flange", [(.16,.17),(.16,.72),(.22,.75),(.32,.69),(.37,.52),
                               (.37,.36),(.32,.30),(.29,.17)], metal)
    across = axis.cross(Vector((0,0,1))).normalized()
    up = across.cross(axis).normalized()
    directions = [math.cos(i*math.tau/6+.29)*across + math.sin(i*math.tau/6+.29)*up for i in range(6)]
    section = [(.27,.09),(.27,.33),(.31,.38),(.37,.365),(.42,.30),(.42,.20),(.39,.16),(.28,.16)]
    surface("recessed hex pivot", [[origin+radius*(axis*z+spoke*r) for spoke in directions]
                                   for z,r in section], metal)
    ring("pin recess", [(.26,.012),(.26,.183),(.285,.183),(.285,.012)], oil)


def studio():
    import bpy
    from mathutils import Vector
    scene = bpy.context.scene
    bpy.ops.object.camera_add(location=(0,-9,0))
    camera = bpy.context.object
    camera.rotation_euler = Vector((0,1,0)).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = SPRITE_WIDTH * UNIT
    scene.camera = camera
    scene.world.color = (.34,.31,.28)
    def panel(name, at, power, size):
        bpy.ops.object.light_add(type="AREA", location=at)
        obj = bpy.context.object
        obj.name = name
        obj.rotation_euler = (-obj.location).to_track_quat("-Z","Y").to_euler()
        obj.data.energy, obj.data.shape, obj.data.size = power, "DISK", size
    panel("large overhead window", (-3.4,-3.4,4.8), 470, 4.4)
    panel("front bounce", (2.8,-4,1.3), 180, 4.0)
    panel("top edge", (.8,1.5,4.4), 260, 3.7)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.seed = 23
    scene.cycles.use_denoising = True
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = TILE
    scene.render.resolution_percentage = 100
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"
    return scene


def render(directory):
    import bpy
    for skin in BORES:
        for column, side in enumerate((-1,1)):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.context.scene.world = bpy.data.worlds.new("studio")
            scene = studio()
            fore = shoulder(skin, side, column)
            rear = [obj for obj in scene.objects if obj.type=="MESH" and obj not in fore]
            for layer in ("base", "front"):
                for obj in fore:
                    obj.visible_camera = layer=="front"
                for obj in rear:
                    obj.is_holdout = layer=="front"
                scene.render.filepath = str(directory / f"{skin}-{side}-{layer}.png")
                bpy.ops.render.render(write_still=True)
            for obj in fore + rear:
                bpy.data.objects.remove(obj, do_unlink=True)
            upper_sleeve(skin, side)
            scene.render.filepath = str(directory / f"{skin}-{side}-sleeve.png")
            bpy.ops.render.render(write_still=True)
            for obj in list(scene.objects):
                if obj.type == "MESH":
                    bpy.data.objects.remove(obj, do_unlink=True)
            hinge_cap(skin, wrist=column == 1)
            scene.render.filepath = str(directory / f"{skin}-{side}-pivot.png")
            bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    if "--" in sys.argv:
        render(Path(sys.argv[-1]))
    else:
        pack(sys.argv[1])

