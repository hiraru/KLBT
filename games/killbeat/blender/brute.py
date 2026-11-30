"""KILLBEAT enemy: BRUTE - heavy punching tank. Blender 5.x headless.

Build facing Blender +Y (exports to -Z forward in Godot). Pivot on the ground
between the feet (z = 0). 2.8 m tall, 1.8 m shoulders, heavy arms, glowing red
chest core and cracks.
Run: blender -b --factory-startup --python blender/brute.py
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


RED = "#ff2a40"
M_BODY = mat("M_Brute_Body", srgb("#171114"), 0.90, 0.34)
M_PLATE = mat("M_Brute_Plate", srgb("#3a2c31"), 0.95, 0.22)
M_DARK = mat("M_Brute_Dark", srgb("#080506"), 0.40, 0.55)
M_GLOW = mat("M_Brute_Glow", srgb(RED), 0.0, 0.30, srgb("#ff1a2e"), 4.0)
M_CORE = mat("M_Brute_Core", srgb("#ff5a66"), 0.0, 0.15, srgb("#ff2a40"), 6.0)

parts = []


def add(ob):
    parts.append(ob)
    return ob


def box(name, size, loc, rot=(0, 0, 0), material=M_BODY, bevel=0.012, segments=2):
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


def ball(name, radius, loc, material=M_CORE, subdiv=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc)
    ob = bpy.context.object
    ob.name = name
    if material:
        ob.data.materials.append(material)
    return add(ob)


def limb(name, p0, p1, r0, r1, sides=4, material=M_PLATE):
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


# ---------------------------------------------------------------- legs
for s in (-1, 1):
    box(f"Brute_Foot{s}", (0.46, 0.66, 0.26), (s * 0.33, 0.08, 0.13), material=M_DARK, bevel=0.018, segments=1)
    box(f"Brute_Toe{s}", (0.40, 0.22, 0.16), (s * 0.33, 0.42, 0.09), material=M_PLATE, bevel=0.014, segments=1)
    box(f"Brute_Shin{s}", (0.34, 0.38, 0.74), (s * 0.32, 0.00, 0.62), material=M_BODY, bevel=0.018, segments=1)
    box(f"Brute_ShinPlate{s}", (0.26, 0.10, 0.46), (s * 0.32, 0.215, 0.60),
        (math.radians(-6), 0, 0), M_PLATE, 0.010, 1)
    box(f"Brute_Knee{s}", (0.40, 0.32, 0.26), (s * 0.32, 0.10, 1.00), material=M_PLATE, bevel=0.014, segments=1)
    box(f"Brute_KneeGlow{s}", (0.13, 0.05, 0.09), (s * 0.32, 0.265, 1.00), material=M_GLOW, bevel=0.0)
    box(f"Brute_Thigh{s}", (0.42, 0.48, 0.64), (s * 0.30, 0.00, 1.32), material=M_BODY, bevel=0.020)

# ---------------------------------------------------------------- pelvis + torso  (narrow waist, V chest)
box("Brute_Pelvis", (0.74, 0.54, 0.34), (0, 0.00, 1.68), material=M_PLATE, bevel=0.016)
box("Brute_Waist", (0.44, 0.42, 0.26), (0, 0.02, 1.90), material=M_BODY, bevel=0.014, segments=1)
box("Brute_Chest", (0.80, 0.62, 0.62), (0, 0.02, 2.24), material=M_BODY, bevel=0.024)
box("Brute_ChestTop", (0.56, 0.46, 0.12), (0, 0.02, 2.50), material=M_PLATE, bevel=0.014, segments=1)
# angled chest plates flanking the core
for s in (-1, 1):
    box(f"Brute_ChestPlate{s}", (0.30, 0.14, 0.46), (s * 0.25, 0.315, 2.24),
        (0, math.radians(s * 12), 0), M_PLATE, 0.012, 1)
    box(f"Brute_Trap{s}", (0.34, 0.44, 0.16), (s * 0.38, 0.04, 2.56),
        (0, math.radians(s * 26), 0), M_PLATE, 0.012, 1)
# back block + exhaust stacks
box("Brute_Back", (0.60, 0.28, 0.52), (0, -0.34, 2.26), material=M_PLATE, bevel=0.016)
for s in (-1, 1):
    cyl(f"Brute_Stack{s}", 0.080, 0.32, (s * 0.20, -0.38, 2.52), (math.radians(8), 0, 0), 8, M_DARK)
    ball(f"Brute_StackTip{s}", 0.068, (s * 0.20, -0.35, 2.67), M_GLOW, 1)
    box(f"Brute_BackVent{s}", (0.15, 0.03, 0.09), (s * 0.18, -0.485, 2.20), material=M_GLOW, bevel=0.0)

# ---------------------------------------------------------------- glowing core + cracks
cyl("Brute_CoreHousing", 0.230, 0.16, (0, 0.295, 2.16), (math.radians(90), 0, 0), 12, M_DARK)
ball("Brute_Core", 0.150, (0, 0.345, 2.16), M_CORE, 2)
for i, ang in enumerate((32, 148, 212, 328)):
    a = math.radians(ang)
    box(f"Brute_Crack{i}", (0.050, 0.045, 0.24),
        (0.225 * math.cos(a), 0.315, 2.18 + 0.225 * math.sin(a)),
        (math.radians(90), 0, a), M_GLOW, 0.0)
box("Brute_SpineSeam", (0.09, 0.030, 0.20), (0, -0.485, 2.06), material=M_GLOW, bevel=0.0)

# ---------------------------------------------------------------- small head, forward and high
box("Brute_Head", (0.34, 0.36, 0.34), (0, 0.20, 2.54), material=M_PLATE, bevel=0.014)
box("Brute_VisorHousing", (0.30, 0.06, 0.14), (0, 0.365, 2.545), material=M_DARK, bevel=0.006, segments=1)
box("Brute_Visor", (0.27, 0.030, 0.075), (0, 0.392, 2.550), material=M_GLOW, bevel=0.0)
box("Brute_VisorBrow", (0.34, 0.14, 0.10), (0, 0.345, 2.645), material=M_BODY, bevel=0.010, segments=1)
box("Brute_Crest", (0.11, 0.30, 0.14), (0, -0.02, 2.70), (math.radians(-14), 0, 0), M_PLATE, 0.010, 1)

# ---------------------------------------------------------------- broad shoulders + heavy arms
for s in (-1, 1):
    box(f"Brute_Pauldron{s}", (0.54, 0.58, 0.44), (s * 0.66, 0.00, 2.34),
        (0, math.radians(s * 8), 0), M_PLATE, 0.022)
    box(f"Brute_PauldronLip{s}", (0.18, 0.50, 0.12), (s * 0.88, 0.00, 2.19),
        (0, math.radians(s * 14), 0), M_BODY, 0.010, 1)
    limb(f"Brute_ShoulderSpike{s}", (s * 0.62, -0.08, 2.50), (s * 0.76, -0.14, 2.80), 0.100, 0.018, 4, M_PLATE)
    box(f"Brute_UpperArm{s}", (0.32, 0.38, 0.54), (s * 0.72, 0.00, 1.99),
        (math.radians(-6), math.radians(s * 4), 0), M_PLATE, 0.018)
    box(f"Brute_Elbow{s}", (0.38, 0.40, 0.24), (s * 0.76, 0.06, 1.69), material=M_DARK, bevel=0.014, segments=1)
    box(f"Brute_ElbowGlow{s}", (0.06, 0.10, 0.14), (s * 0.965, 0.06, 1.69), material=M_GLOW, bevel=0.0)
    box(f"Brute_Forearm{s}", (0.44, 0.46, 0.56), (s * 0.78, 0.15, 1.33),
        (math.radians(-16), 0, 0), M_PLATE, 0.020)
    box(f"Brute_Fist{s}", (0.56, 0.58, 0.52), (s * 0.80, 0.26, 0.86), material=M_PLATE, bevel=0.022)
    box(f"Brute_Wrist{s}", (0.46, 0.48, 0.045), (s * 0.79, 0.19, 1.10),
        (math.radians(-16), 0, 0), M_GLOW, 0.0)
    for k, dz in enumerate((0.15, 0.00, -0.15)):
        box(f"Brute_Knuckle{s}{k}", (0.15, 0.15, 0.12), (s * 0.80, 0.575, 0.86 + dz),
            material=M_DARK, bevel=0.006, segments=1)

# ---------------------------------------------------------------- join + clean
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:
    ob.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
brute = bpy.context.object
brute.name = "Brute"
brute.data.name = "BruteMesh"
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
# bake any leftover object offset into the mesh: GLB root node stays identity,
# pivot = world origin
brute.data.transform(Matrix.Translation(brute.location))
brute.location = (0.0, 0.0, 0.0)

me = brute.data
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

bb = [brute.matrix_world @ Vector(c) for c in brute.bound_box]
print(f"[BRUTE] verts={len(me.vertices)} tris={len(me.loop_triangles)} materials={len(me.materials)}")
print(f"[BRUTE] dims={tuple(round(v, 3) for v in brute.dimensions)}")
print(f"[BRUTE] bbox x=({min(v.x for v in bb):.3f},{max(v.x for v in bb):.3f}) "
      f"y=({min(v.y for v in bb):.3f},{max(v.y for v in bb):.3f}) "
      f"z=({min(v.z for v in bb):.3f},{max(v.z for v in bb):.3f})")
print(f"[BRUTE] slots={[m.name for m in me.materials]}")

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

bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0))
floor = bpy.context.object
floor.name = "PreviewFloor"
floor.data.materials.append(mat("M_PreviewFloor", (0.0015, 0.0015, 0.003), 0.0, 0.85))

LOOK = (0, 0.04, 1.45)
cam_data = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (4.55, 3.35, 2.15)
cam.rotation_euler = (Vector(LOOK) - Vector(cam.location)).to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 45
scene.camera = cam

for loc, energy, color, size in [((4.4, 1.2, 3.4), 3000, (1.0, 0.20, 0.55), 2.0),
                                 ((-4.2, 2.2, 2.4), 2600, (0.15, 0.85, 1.0), 2.0),
                                 ((1.2, 5.2, 4.2), 2200, (1.0, 1.0, 1.0), 1.8)]:
    l = bpy.data.lights.new("L", 'AREA')
    l.energy = energy
    l.size = size
    l.color = color
    lo = bpy.data.objects.new("L", l)
    lo.location = loc
    lo.rotation_euler = (Vector(LOOK) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(lo)

scene.render.filepath = os.path.join(ROOT, "blender", "brute_preview.png")
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action='DESELECT')
brute.select_set(True)
bpy.context.view_layer.objects.active = brute
path = os.path.join(OUT, "brute.glb")
bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True,
                          export_apply=True, export_yup=True, export_cameras=False,
                          export_lights=False)
size = os.path.getsize(path)
print(f"[BRUTE] exported {path} {size} bytes ({size/1024:.1f} KB)")
print(f"[BRUTE] preview {os.path.join(ROOT, 'blender', 'brute_preview.png')}")
