"""KILLBEAT first-person rifle. Blender 5.x headless.

Build facing Blender +Y (exports to -Z forward in Godot), grip at origin.
Run: blender -b --factory-startup --python blender/gun.py
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "models")
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'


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


M_METAL = mat("M_Metal", (0.070, 0.078, 0.095), 0.92, 0.28)
M_DARK = mat("M_Polymer", (0.016, 0.017, 0.024), 0.25, 0.55)
M_EDGE = mat("M_Edge", (0.13, 0.14, 0.17), 0.95, 0.2)
M_CYAN = mat("M_Neon_Cyan", (0.1, 0.85, 1.0), 0.0, 0.25, (0.1, 0.85, 1.0), 5.0)
M_MAG = mat("M_Neon_Magenta", (1.0, 0.12, 0.45), 0.0, 0.25, (1.0, 0.12, 0.45), 4.0)
M_CORE = mat("M_Core", (1.0, 0.95, 0.9), 0.0, 0.1, (1.0, 0.9, 0.75), 9.0)

parts = []


def add(ob):
    parts.append(ob)
    return ob


def box(name, size, loc, rot=(0, 0, 0), material=M_METAL, bevel=0.008, segments=2):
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


def cyl(name, radius, depth, loc, rot=(0, 0, 0), verts=12, material=M_METAL):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth,
                                        location=loc, rotation=rot)
    ob = bpy.context.object
    ob.name = name
    if material:
        ob.data.materials.append(material)
    return add(ob)


def ball(name, radius, loc, material=M_CORE, subdiv=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc)
    ob = bpy.context.object
    ob.name = name
    if material:
        ob.data.materials.append(material)
    return add(ob)


def torus(name, major, minor, loc, rot=(0, 0, 0), material=M_CYAN, mj=24, mn=6):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=mj, minor_segments=mn,
                                     location=loc, rotation=rot)
    ob = bpy.context.object
    ob.name = name
    if material:
        ob.data.materials.append(material)
    return add(ob)


# ---------------------------------------------------------------- receiver
box("Receiver", (0.125, 0.40, 0.155), (0, 0.10, 0.075))
box("ReceiverTop", (0.105, 0.34, 0.055), (0, 0.12, 0.168), material=M_EDGE, bevel=0.006)
box("Underbody", (0.10, 0.26, 0.07), (0, 0.10, -0.015), material=M_DARK, bevel=0.006)
box("Stock", (0.075, 0.20, 0.115), (0, -0.19, 0.045), (math.radians(-4), 0, 0), M_DARK, 0.01)
box("StockPad", (0.085, 0.035, 0.15), (0, -0.29, 0.035), material=M_METAL, bevel=0.005)
box("Grip", (0.052, 0.085, 0.185), (0, -0.035, -0.085), (math.radians(-17), 0, 0), M_DARK, 0.008)
box("GripBase", (0.06, 0.10, 0.03), (0, -0.055, -0.175), (math.radians(-17), 0, 0), M_METAL, 0.004)
box("TriggerGuard", (0.022, 0.10, 0.02), (0, 0.026, -0.035), material=M_METAL, bevel=0.004)
box("TriggerGuard2", (0.022, 0.02, 0.06), (0, 0.073, -0.02), material=M_METAL, bevel=0.004)
box("Trigger", (0.02, 0.018, 0.05), (0, 0.045, -0.012), (math.radians(12), 0, 0), M_CYAN, 0.002)

# ---------------------------------------------------------------- barrel
cyl("Barrel", 0.040, 0.52, (0, 0.42, 0.092), (math.radians(90), 0, 0), 12, M_METAL)
cyl("BarrelShroud", 0.062, 0.30, (0, 0.32, 0.092), (math.radians(90), 0, 0), 8, M_DARK)
for i, y in enumerate((0.24, 0.315, 0.39)):
    torus(f"BarrelRing{i}", 0.056, 0.011, (0, y, 0.092), (math.radians(90), 0, 0), M_CYAN, 16, 5)
cyl("Muzzle", 0.070, 0.09, (0, 0.665, 0.092), (math.radians(90), 0, 0), 10, M_METAL)
cyl("MuzzleGlow", 0.048, 0.02, (0, 0.712, 0.092), (math.radians(90), 0, 0), 12, M_CORE)
ball("MuzzleCore", 0.030, (0, 0.70, 0.092), M_CYAN, 1)

# heat vents between the rings
for i in range(3):
    box(f"Vent{i}", (0.09, 0.012, 0.012), (0, 0.27 + i * 0.055, 0.145), material=M_CYAN, bevel=0.001)

# ---------------------------------------------------------------- side panels
for s in (-1, 1):
    box(f"SidePanel{s}", (0.016, 0.24, 0.075), (s * 0.072, 0.11, 0.085),
        (0, math.radians(s * 5), 0), M_EDGE, 0.005)
    for i in range(3):
        box(f"SideVent{s}{i}", (0.018, 0.016, 0.045), (s * 0.080, 0.03 + i * 0.045, 0.09),
            material=M_CYAN, bevel=0.001)
    box(f"SideWing{s}", (0.02, 0.16, 0.035), (s * 0.082, 0.35, 0.055),
        (0, math.radians(s * 10), 0), M_METAL, 0.003)
    box(f"SideWingGlow{s}", (0.01, 0.14, 0.008), (s * 0.094, 0.35, 0.055),
        (0, math.radians(s * 10), 0), M_MAG, 0.001)

# ---------------------------------------------------------------- top rail + cell
box("TopRail", (0.045, 0.30, 0.022), (0, 0.10, 0.205), material=M_EDGE, bevel=0.003)
for i in range(5):
    box(f"RailLight{i}", (0.028, 0.026, 0.012), (0, -0.02 + i * 0.06, 0.219), material=M_CYAN, bevel=0.001)
box("RearSight", (0.055, 0.03, 0.035), (0, -0.06, 0.235), material=M_METAL, bevel=0.004)
box("FrontSight", (0.018, 0.02, 0.045), (0, 0.55, 0.16), material=M_METAL, bevel=0.002)

cyl("CellHousing", 0.058, 0.16, (0.082, 0.04, 0.035), (0, math.radians(90), 0), 10, M_DARK)
cyl("CellCore", 0.040, 0.17, (0.086, 0.04, 0.035), (0, math.radians(90), 0), 10, M_CYAN)
for i, x in enumerate((0.145, 0.165)):
    torus(f"CellRing{i}", 0.055, 0.008, (x, 0.04, 0.035), (0, math.radians(90), 0), M_MAG, 14, 4)

# mode crystal, Godot tints this material at runtime
ball("ModeCrystal", 0.038, (0, 0.02, 0.245), M_CYAN, 2)

# underbarrel blade
box("Blade", (0.018, 0.24, 0.055), (0, 0.34, -0.03), (math.radians(4), 0, 0), M_METAL, 0.004)
box("BladeGlow", (0.022, 0.20, 0.008), (0, 0.34, -0.055), (math.radians(4), 0, 0), M_MAG, 0.001)

# ---------------------------------------------------------------- join + clean
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:
    ob.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
gun = bpy.context.object
gun.name = "Gun"
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

me = gun.data
me.validate()
bm = bmesh.new()
bm.from_mesh(me)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
bm.to_mesh(me)
bm.free()
me.calc_loop_triangles()
print(f"[GUN] verts={len(me.vertices)} tris={len(me.loop_triangles)} materials={len(me.materials)}")
print(f"[GUN] dims={tuple(round(v,3) for v in gun.dimensions)}")

# ---------------------------------------------------------------- render
scene.render.engine = 'CYCLES'
scene.cycles.samples = 40
scene.cycles.device = 'CPU'
scene.render.resolution_x = 960
scene.render.resolution_y = 680
scene.render.film_transparent = False

world = bpy.data.worlds.new("W")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.012, 0.006, 0.024, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
scene.world = world

cam_data = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (1.15, 1.30, 0.55)
d = Vector((0, 0.18, 0.06)) - Vector(cam.location)
cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

for loc, energy, color in [((1.4, 0.4, 1.0), 350, (1, 0.25, 0.55)),
                           ((-1.2, 0.8, 0.7), 300, (0.2, 0.8, 1.0)),
                           ((0.0, 2.0, 1.2), 250, (1, 1, 1))]:
    l = bpy.data.lights.new("L", 'AREA')
    l.energy = energy
    l.size = 1.2
    l.color = color
    lo = bpy.data.objects.new("L", l)
    lo.location = loc
    lo.rotation_euler = (Vector((0, 0.1, 0.06)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(lo)

scene.render.filepath = os.path.join(ROOT, "blender", "gun_preview.png")
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action='DESELECT')
gun.select_set(True)
bpy.context.view_layer.objects.active = gun
path = os.path.join(OUT, "gun.glb")
bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True,
                          export_apply=True, export_yup=True, export_cameras=False,
                          export_lights=False)
print("[GUN] exported", path, os.path.getsize(path), "bytes")
