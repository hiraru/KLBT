"""KILLBEAT enemy: CRAWLER - fast quadruped drone. Blender 5.x headless.

Build facing Blender +Y (exports to -Z forward in Godot), pivot on the ground
between the feet (z = 0). 1.2 m long (Y), 0.85 m wide (X), ~1.0 m tall.
Run: blender -b --factory-startup --python blender/crawler.py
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


ORANGE = "#ff7a1a"
M_BODY = mat("M_Crawler_Body", srgb("#141c30"), 0.90, 0.32)
M_PLATE = mat("M_Crawler_Plate", srgb("#26324f"), 0.95, 0.20)
M_DARK = mat("M_Crawler_Dark", srgb("#07080e"), 0.35, 0.55)
M_GLOW = mat("M_Crawler_Glow", srgb(ORANGE), 0.0, 0.30, srgb(ORANGE), 3.5)
M_EYE = mat("M_Crawler_Eye", srgb(ORANGE), 0.0, 0.15, srgb(ORANGE), 5.0)
M_HOT = mat("M_Crawler_EyeCore", srgb("#ffd9a8"), 0.0, 0.10, srgb("#ffc070"), 6.0)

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


# ---------------------------------------------------------------- thorax + carapace
# Peaked wedge carapace (ridge at z 0.70) over a bulky low thorax.
box("Crawler_Thorax", (0.40, 0.54, 0.20), (0, 0.00, 0.500), material=M_BODY, bevel=0.014)
box("Crawler_Carapace", (0.36, 0.58, 0.170), (0, 0.01, 0.600), material=M_PLATE,
    bevel=0.040, segments=2)
box("Crawler_Ridge", (0.100, 0.470, 0.050), (0, 0.01, 0.700), material=M_PLATE, bevel=0.010, segments=1)
box("Crawler_FrontPlate", (0.38, 0.30, 0.090), (0, 0.300, 0.540),
    (math.radians(-28), 0, 0), M_PLATE, 0.010)

# abdomen: tapered tail wedge pointing -Y, with an emissive stinger
limb("Crawler_Abdomen", (0, -0.24, 0.500), (0, -0.520, 0.475), 0.195, 0.070, 6, M_BODY)
limb("Crawler_Stinger", (0, -0.500, 0.477), (0, -0.545, 0.462), 0.058, 0.015, 4, M_GLOW)

# side armour skirts + shoulder blocks
for s_ in (-1, 1):
    box(f"Crawler_Skirt{s_}", (0.030, 0.44, 0.140), (s_ * 0.215, 0.0, 0.490),
        (0, math.radians(s_ * -6), 0), M_PLATE, 0.0)
    box(f"Crawler_Shoulder{s_}", (0.095, 0.16, 0.095), (s_ * 0.215, 0.150, 0.575),
        (0, math.radians(s_ * 18), 0), M_PLATE, 0.0)

# ---------------------------------------------------------------- head + eyes
box("Crawler_Head", (0.31, 0.26, 0.165), (0, 0.445, 0.435), material=M_BODY, bevel=0.012)
box("Crawler_HeadTop", (0.24, 0.15, 0.048), (0, 0.440, 0.518), material=M_PLATE, bevel=0.008, segments=1)
for s_ in (-1, 1):
    cyl(f"Crawler_EyeBezel{s_}", 0.088, 0.055, (s_ * 0.090, 0.550, 0.445),
        (math.radians(90), 0, 0), 6, M_DARK)
    ball(f"Crawler_Eye{s_}", 0.070, (s_ * 0.090, 0.580, 0.445), M_EYE, 1)
    ball(f"Crawler_EyeCore{s_}", 0.031, (s_ * 0.090, 0.620, 0.445), M_HOT, 1)
    # angular mandible under the eye
    limb(f"Crawler_Mandible{s_}", (s_ * 0.082, 0.552, 0.372), (s_ * 0.128, 0.605, 0.352),
         0.034, 0.010, 4, M_DARK)
# glowing brow slit between the eyes
box("Crawler_Brow", (0.225, 0.030, 0.020), (0, 0.560, 0.500), material=M_GLOW, bevel=0.004, segments=1)
# chest grill under the head
box("Crawler_Chest", (0.26, 0.030, 0.090), (0, 0.278, 0.450), material=M_GLOW, bevel=0.0)

# ---------------------------------------------------------------- emissive seams
box("Crawler_SpineSeam", (0.048, 0.42, 0.020), (0, 0.01, 0.722), material=M_GLOW, bevel=0.0)
for s_ in (-1, 1):
    box(f"Crawler_SideSeam{s_}", (0.014, 0.34, 0.028), (s_ * 0.222, 0.00, 0.505), material=M_GLOW, bevel=0.0)
for s_ in (-1, 1):
    box(f"Crawler_RearVent{s_}", (0.030, 0.020, 0.060), (s_ * 0.100, -0.455, 0.520),
        material=M_GLOW, bevel=0.0)
box("Crawler_BellyVent", (0.22, 0.26, 0.022), (0, -0.05, 0.395), material=M_GLOW, bevel=0.0)

# angular carapace vents
for s_ in (-1, 1):
    box(f"Crawler_CarapaceVent{s_}", (0.020, 0.060, 0.026), (s_ * 0.170, -0.180, 0.640),
        material=M_GLOW, bevel=0.0)

# back horns (silhouette)
for s_ in (-1, 1):
    limb(f"Crawler_Horn{s_}", (s_ * 0.140, -0.200, 0.680), (s_ * 0.215, -0.430, 0.965),
         0.042, 0.006, 4, M_PLATE)

# ---------------------------------------------------------------- 4 insect legs
# hip -> knee (out + up) -> ankle -> foot on the ground: a hard ^ bend.
LEGS = [(-1, 0.185, 0.320, 0.450), (1, 0.185, 0.320, 0.450),
        (-1, -0.185, -0.340, -0.455), (1, -0.185, -0.340, -0.455)]
for i, (s_, hip_y, knee_y, foot_y) in enumerate(LEGS):
    hip = (s_ * 0.185, hip_y, 0.470)
    knee = (s_ * 0.358, knee_y * 1.06, 0.775)
    ankle = (s_ * 0.372, foot_y * 0.94, 0.055)
    box(f"Crawler_Hip{i}", (0.110, 0.110, 0.110), hip, material=M_DARK, bevel=0.006, segments=1)
    box(f"Crawler_HipPad{i}", (0.060, 0.060, 0.032), (s_ * 0.185, hip_y, 0.388),
        material=M_GLOW, bevel=0.0)
    limb(f"Crawler_Thigh{i}", hip, knee, 0.088, 0.064, 6, M_BODY)
    box(f"Crawler_Knee{i}", (0.120, 0.120, 0.110), knee, material=M_PLATE, bevel=0.0)
    box(f"Crawler_KneePad{i}", (0.014, 0.055, 0.040), (s_ * 0.414, knee_y * 1.06, 0.775),
        material=M_GLOW, bevel=0.0)
    limb(f"Crawler_KneeSpike{i}", (s_ * 0.375, knee_y * 1.06, 0.760), (s_ * 0.412, knee_y * 1.26, 0.880),
         0.028, 0.006, 4, M_PLATE)
    limb(f"Crawler_Shin{i}", knee, ankle, 0.064, 0.034, 6, M_BODY)
    box(f"Crawler_Foot{i}", (0.095, 0.175, 0.070), (s_ * 0.372, foot_y + 0.030, 0.035),
        material=M_DARK, bevel=0.005, segments=1)

# ---------------------------------------------------------------- join + clean
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:
    ob.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
crawler = bpy.context.object
crawler.name = "Crawler"
crawler.data.name = "CrawlerMesh"
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
# bake any leftover object offset into the mesh: GLB root node stays identity,
# pivot = world origin
crawler.data.transform(Matrix.Translation(crawler.location))
crawler.location = (0.0, 0.0, 0.0)

me = crawler.data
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

bb = [crawler.matrix_world @ Vector(c) for c in crawler.bound_box]
zmin = min(v.z for v in bb)
print(f"[CRAWLER] verts={len(me.vertices)} tris={len(me.loop_triangles)} materials={len(me.materials)}")
print(f"[CRAWLER] dims={tuple(round(v, 3) for v in crawler.dimensions)} zmin={zmin:.4f}")
print(f"[CRAWLER] bbox x=({min(v.x for v in bb):.3f},{max(v.x for v in bb):.3f}) "
      f"y=({min(v.y for v in bb):.3f},{max(v.y for v in bb):.3f}) "
      f"z=({zmin:.3f},{max(v.z for v in bb):.3f})")
print(f"[CRAWLER] slots={[m.name for m in me.materials]}")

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

# dark floor so the ground pivot / contact is visible in the preview
bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0))
floor = bpy.context.object
floor.name = "PreviewFloor"
floor.data.materials.append(mat("M_PreviewFloor", (0.0015, 0.0015, 0.003), 0.0, 0.85))

LOOK = (0, 0.05, 0.420)
cam_data = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (1.45, 2.55, 1.40)
cam.rotation_euler = (Vector(LOOK) - Vector(cam.location)).to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 45
scene.camera = cam

for loc, energy, color, size in [((2.2, 1.6, 1.5), 560, (1.0, 0.20, 0.55), 1.6),
                                 ((-2.0, 1.4, 1.0), 480, (0.15, 0.85, 1.0), 1.6),
                                 ((0.2, 2.8, 2.0), 360, (1.0, 1.0, 1.0), 1.4)]:
    l = bpy.data.lights.new("L", 'AREA')
    l.energy = energy
    l.size = size
    l.color = color
    lo = bpy.data.objects.new("L", l)
    lo.location = loc
    lo.rotation_euler = (Vector(LOOK) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(lo)

scene.render.filepath = os.path.join(ROOT, "blender", "crawler_preview.png")
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action='DESELECT')
crawler.select_set(True)
bpy.context.view_layer.objects.active = crawler
path = os.path.join(OUT, "crawler.glb")
bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True,
                          export_apply=True, export_yup=True, export_cameras=False,
                          export_lights=False)
size = os.path.getsize(path)
print(f"[CRAWLER] exported {path} {size} bytes ({size/1024:.1f} KB)")
print(f"[CRAWLER] preview {os.path.join(ROOT, 'blender', 'crawler_preview.png')}")
