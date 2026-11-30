"""KILLBEAT enemy: SPITTER - floating gun-drone orb. Blender 5.x headless.

Build facing Blender +Y (exports to -Z forward in Godot). Pivot at the centre of
the floating body (z = 0), 1.1 m across, one big glowing eye at +Y, an orbital
ring and three angular shards.
Run: blender -b --factory-startup --python blender/spitter.py
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "models")
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0


# ---------------------------------------------------------------- materials
def srgb(hexs):
    """#rrggbb (sRGB) -> linear tuple, so the rendered/model colour matches the hex."""
    h = hexs.lstrip('#')
    out = []
    for i in (0, 2, 4):
        v = int(h[i:i + 2], 16) / 255.0
        out.append(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4)
    return tuple(out)


def mat(name, color, metallic=0.7, rough=0.35, emit=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    return m


VIOLET = "#8b5cff"
M_BODY = mat("M_Spitter_Body", srgb("#1a1630"), 0.90, 0.30)
M_PLATE = mat("M_Spitter_Plate", srgb("#2c2450"), 0.95, 0.20)
M_DARK = mat("M_Spitter_Dark", srgb("#060510"), 0.40, 0.50)
M_GLOW = mat("M_Spitter_Glow", srgb(VIOLET), 0.0, 0.30, srgb("#7a3cff"), 4.0)
M_EYE = mat("M_Spitter_Eye", srgb("#4a1fd8"), 0.0, 0.42, srgb("#5a2bff"), 3.0)
M_HOT = mat("M_Spitter_EyeCore", srgb("#f0e4ff"), 0.0, 0.10, srgb("#d8c0ff"), 6.0)

parts = []


def add(ob):
    parts.append(ob)
    return ob


def box(name, size, loc, rot=(0, 0, 0), material=M_BODY, bevel=0.008, segments=2):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    ob = bpy.context.object
    ob.name = name
    ob.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        b = ob.modifiers.new("bev", 'BEVEL')
        b.width = bevel
        b.segments = segments
        b.limit_method = 'ANGLE'
        b.angle_limit = math.radians(30)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=b.name)
    if material:
        ob.data.materials.append(material)
    return add(ob)


def cyl(name, radius, depth, loc, rot=(0, 0, 0), verts=8, material=M_BODY):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth,
                                        location=loc, rotation=rot)
    ob = bpy.context.object
    ob.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if material:
        ob.data.materials.append(material)
    return add(ob)


def ball(name, radius, loc, material=M_EYE, subdiv=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc)
    ob = bpy.context.object
    ob.name = name
    if material:
        ob.data.materials.append(material)
    return add(ob)


def limb(name, p0, p1, r0, r1, sides=6, material=M_BODY):
    """Tapered prism between two points: p0 has radius r0, p1 has radius r1."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=r0, radius2=r1,
                                    depth=d.length, location=(p0 + p1) / 2)
    ob = bpy.context.object
    ob.name = name
    ob.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if material:
        ob.data.materials.append(material)
    return add(ob)


def torus(name, major, minor, loc, rot=(0, 0, 0), material=M_PLATE, mj=16, mn=6):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=mj, minor_segments=mn,
                                     location=loc, rotation=rot)
    ob = bpy.context.object
    ob.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if material:
        ob.data.materials.append(material)
    return add(ob)


# ---------------------------------------------------------------- armoured core
# Faceted shell (slightly squashed), armour cage of four corner blocks, front gimbal.
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.340, location=(0, 0, 0))
shell = bpy.context.object
shell.name = "Spitter_Core"
shell.scale = (1.0, 1.0, 0.92)
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
shell.data.materials.append(M_DARK)
add(shell)

# front gimbal collar around the eye axis
cyl("Spitter_Gimbal", 0.265, 0.115, (0, 0.285, 0.010), (math.radians(90), 0, 0), 10, M_BODY)
torus("Spitter_GimbalRing", 0.272, 0.028, (0, 0.330, 0.010), (math.radians(90), 0, 0), M_PLATE, 12, 4)

# four chunky armour blocks on the diagonals + a top cap and a belly plate
# angular armour fins welded into the shell (start deep inside -> never float)
FIN_DIRS = [(1, 0.16, 1), (-1, 0.16, 1), (1, 0.16, -1), (-1, 0.16, -1)]
for i, d in enumerate(FIN_DIRS):
    dv = Vector(d).normalized()
    p0 = dv * 0.115
    p1 = dv * 0.455
    limb(f"Spitter_Armour{i}", (p0.x, p0.y, p0.z), (p1.x, p1.y, p1.z), 0.105, 0.072, 4, M_PLATE)
    limb(f"Spitter_ArmourTip{i}", (dv * 0.430).to_tuple(), (dv * 0.500).to_tuple(),
         0.055, 0.010, 4, M_BODY)
box("Spitter_TopCap", (0.230, 0.250, 0.100), (0, 0.010, 0.320), material=M_PLATE, bevel=0.018, segments=1)
cyl("Spitter_Turret", 0.130, 0.090, (0, 0.010, 0.395), (0, 0, 0), 6, M_DARK)
box("Spitter_BellyPlate", (0.250, 0.240, 0.090), (0, -0.020, -0.290), material=M_PLATE, bevel=0.016, segments=1)

# ---------------------------------------------------------------- the eye (+Y is front)
cyl("Spitter_EyeHousing", 0.205, 0.110, (0, 0.380, 0.010), (math.radians(90), 0, 0), 10, M_DARK)
torus("Spitter_IrisRim", 0.205, 0.030, (0, 0.400, 0.010), (math.radians(90), 0, 0), M_GLOW, 12, 4)
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.158, location=(0, 0.392, 0.010))
iris = bpy.context.object
iris.name = "Spitter_Iris"
iris.scale = (1.0, 0.55, 1.0)
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
iris.data.materials.append(M_EYE)
add(iris)
ball("Spitter_Pupil", 0.055, (0, 0.460, 0.010), M_HOT, 1)

# ---------------------------------------------------------------- glow belts on the shell
for i, (z, rm) in enumerate(((0.135, 0.310), (-0.150, 0.292))):
    torus(f"Spitter_Belt{i}", rm, 0.016, (0, 0, z), (0, 0, 0), M_GLOW, 12, 4)

# ---------------------------------------------------------------- orbital ring + 3 shards
RING_ROT = (math.radians(0), math.radians(9), 0)
torus("Spitter_OrbitRing", 0.495, 0.046, (0, -0.010, -0.230), RING_ROT, M_PLATE, 16, 6)
rot_m = Euler(RING_ROT, 'XYZ').to_matrix() if False else None
from mathutils import Euler
rot_m = Euler(RING_ROT, 'XYZ').to_matrix()
for i, ang in enumerate((25, 115, 205, 295)):
    a = math.radians(ang)
    loc = rot_m @ Vector((0.495 * math.cos(a), 0.495 * math.sin(a), 0.0))
    box(f"Spitter_RingGlow{i}", (0.080, 0.030, 0.055),
        (loc.x, loc.y - 0.010, loc.z - 0.230), RING_ROT, M_GLOW, 0.0)

# three angular shards swept back off the upper rear of the shell
for i, ang in enumerate((100, 220, 340)):
    a = math.radians(ang)
    c0, s0 = math.cos(a) * 0.300, math.sin(a) * 0.300
    c1, s1 = math.cos(a) * 0.545, math.sin(a) * 0.545
    limb(f"Spitter_Shard{i}", (c0, -0.120, s0 * 0.85 + 0.060), (c1, -0.320, s1 * 0.85 + 0.100),
         0.095, 0.008, 4, M_PLATE)

# ---------------------------------------------------------------- hover jet + fin
cyl("Spitter_JetHousing", 0.150, 0.080, (0, -0.010, -0.330), (0, 0, 0), 10, M_DARK)
cyl("Spitter_JetGlow", 0.115, 0.040, (0, -0.010, -0.375), (0, 0, 0), 10, M_GLOW)
ball("Spitter_JetCore", 0.055, (0, -0.010, -0.390), M_HOT, 1)

# dorsal fin / antenna
box("Spitter_Fin", (0.028, 0.210, 0.130), (0, -0.250, 0.330),
    (math.radians(-30), 0, 0), M_PLATE, 0.008, 1)
box("Spitter_FinGlow", (0.014, 0.140, 0.018), (0, -0.262, 0.390),
    (math.radians(-30), 0, 0), M_GLOW, 0.0)

# ---------------------------------------------------------------- join + clean
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:
    ob.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
spitter = bpy.context.object
spitter.name = "Spitter"
spitter.data.name = "SpitterMesh"
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
# bake any leftover object offset into the mesh: GLB root node stays identity,
# pivot = world origin
spitter.data.transform(Matrix.Translation(spitter.location))
spitter.location = (0.0, 0.0, 0.0)

me = spitter.data
me.validate()
bm = bmesh.new()
bm.from_mesh(me)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(me)
bm.free()
try:
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(34))
except Exception:
    bpy.ops.object.shade_flat()
me.calc_loop_triangles()

bb = [spitter.matrix_world @ Vector(c) for c in spitter.bound_box]
print(f"[SPITTER] verts={len(me.vertices)} tris={len(me.loop_triangles)} materials={len(me.materials)}")
print(f"[SPITTER] dims={tuple(round(v, 3) for v in spitter.dimensions)}")
print(f"[SPITTER] bbox x=({min(v.x for v in bb):.3f},{max(v.x for v in bb):.3f}) "
      f"y=({min(v.y for v in bb):.3f},{max(v.y for v in bb):.3f}) "
      f"z=({min(v.z for v in bb):.3f},{max(v.z for v in bb):.3f})")
print(f"[SPITTER] slots={[m.name for m in me.materials]}")

# ---------------------------------------------------------------- render
scene.render.engine = 'CYCLES'
scene.cycles.samples = 48
scene.cycles.device = 'CPU'
scene.cycles.use_denoising = False
scene.render.resolution_x = 960
scene.render.resolution_y = 680
scene.render.film_transparent = False

world = bpy.data.worlds.new("W")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.012, 0.006, 0.024, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
scene.world = world

# arena floor well below the orb: shows it hovering (pivot is the body centre)
bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, -0.90))
floor = bpy.context.object
floor.name = "PreviewFloor"
floor.data.materials.append(mat("M_PreviewFloor", (0.0015, 0.0015, 0.003), 0.0, 0.85))

LOOK = (0, 0.02, 0.00)
cam_data = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (1.30, 1.78, 0.66)
cam.rotation_euler = (Vector(LOOK) - Vector(cam.location)).to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 50
scene.camera = cam

for loc, energy, color, size in [((1.9, 1.5, 1.3), 420, (1.0, 0.20, 0.55), 1.5),
                                 ((-1.7, 1.2, 0.9), 380, (0.15, 0.85, 1.0), 1.5),
                                 ((0.2, 2.4, 1.8), 280, (1.0, 1.0, 1.0), 1.3)]:
    l = bpy.data.lights.new("L", 'AREA')
    l.energy = energy
    l.size = size
    l.color = color
    lo = bpy.data.objects.new("L", l)
    lo.location = loc
    lo.rotation_euler = (Vector(LOOK) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(lo)

scene.render.filepath = os.path.join(ROOT, "blender", "spitter_preview.png")
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action='DESELECT')
spitter.select_set(True)
bpy.context.view_layer.objects.active = spitter
path = os.path.join(OUT, "spitter.glb")
bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True,
                          export_apply=True, export_yup=True, export_cameras=False,
                          export_lights=False)
size = os.path.getsize(path)
print(f"[SPITTER] exported {path} {size} bytes ({size/1024:.1f} KB)")
print(f"[SPITTER] preview {os.path.join(ROOT, 'blender', 'spitter_preview.png')}")
