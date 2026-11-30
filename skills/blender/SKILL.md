---
name: blender-assets
description: Model low-poly game assets in Blender headlessly and export them as glTF/GLB for Godot (or any engine). Use when a task needs real 3D models — weapons, characters, props, environment kits — rather than engine primitives, and when Blender must run from the command line without a GUI.
whenToUse: A game or scene needs real models and Blender is available from the command line, or an exported GLB is invisible, wrongly oriented or wrongly scaled in Godot and the authoring pipeline needs fixing.
metadata:
  version: "1.0.0"
  verified: "2026-11-30, Blender 5.3 headless, Godot 4.7 Mono, Cycles CPU previews"
---

# Blender assets for games (headless pipeline)

Blender is scriptable end to end: build the mesh with `bpy`, export a `.glb`, render a
preview, and look at the render before claiming anything. No GUI, no manual saving.

## 1. Environment

```bash
blender --version          # this machine: 5.3
which blender
blender -b --factory-startup --python script.py 2>&1 | tail -20
```

- `-b` batch, `--factory-startup` ignores user prefs/addons (reproducible).
- Always finish the script with an explicit export and `print` of the output path.
- If the export throws, read the Python traceback; Blender keeps running after a
  failed operator, so a silent "done" means nothing.
- Render with Cycles CPU (reliable headless) or Workbench (fast, no emission).
  EEVEE may need a GPU context and can fail with `-b`.

## 2. Script skeleton

```python
import bpy, bmesh, math
from mathutils import Vector

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

# ... build meshes ...

bpy.ops.export_scene.gltf(
    filepath="/abs/path/model.glb",
    export_format='GLB',
    use_selection=True,
    export_apply=True,
    export_yup=True,
)
```

## 3. Modeling rules that keep assets engine-ready

- **Scale**: 1 Blender unit = 1 metre. A rifle is 0.8–1.0 m long, a humanoid 1.8–2.2 m.
- **Forward**: build toward Blender `+Y`. With `export_yup=True` the exporter maps
  Blender `(x, y, z)` to glTF `(x, z, -y)`, so `+Y` becomes `-Z` — the direction Godot
  considers forward. This was verified on the exported KILLBEAT models by
  reading the GLB bounding boxes (front at `-Z`). If a model still faces the wrong way, rotate it
  180° around Blender Z and apply, then re-export. Never patch it with a magic Node3D
  rotation in the engine.
- **Pivot**: origin at the logical anchor — feet on the floor for characters, grip
  centre for weapons, base for props. Apply all transforms before export
  (`transform_apply(location=False, rotation=True, scale=True)`) so the pivot is honest.
- **Naming**: `Gun_Body`, `Gun_Barrel`, `Enemy_Core`; material names `M_Metal`,
  `M_Neon_Cyan`. Godot keeps these names, and code can find parts by name.
- **Topology**: hard-surface low poly, 300–4000 tris per asset. Bevel every hard edge
  (modifier, 1–2 segments, apply) — it catches neon light and reads far better than raw
  cubes. Triangulate at the end, recalculate normals outside.
- **Shading**: flat faces for armour panels, smooth for tubes/cores. Use
  `shade_smooth_by_angle` (or set `use_auto_smooth` in older versions) instead of
  smoothing everything.
- **Textures**: prefer procedural materials with flat colours. glTF exports base colour,
  metallic/roughness and emission; procedural noise nodes do **not** export. If a texture
  is truly needed, bake it first.
- **Emission**: Principled BSDF → Emission Color + Emission Strength 1–8. The exporter
  writes `KHR_materials_emissive_strength`; Godot imports it as emission energy. Keep
  emissive surfaces separate material slots — gameplay code tints them per state.
- **Clean-up before export**: merge by distance, remove doubles, apply modifiers,
  verify no non-manifold junk, `bpy.ops.object.select_all(action='DESELECT')` then select
  only the asset hierarchy.

## 4. Reusable helpers

```python
def mat(name, color, metallic=0.6, rough=0.4, emit=None, emit_strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    if emit:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1)
        bsdf.inputs["Emission Strength"].default_value = emit_strength
    return m

def box(name, size, loc, rot=(0, 0, 0), material=None, bevel=0.01, segments=2):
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
        b.angle_limit = math.radians(35)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=b.name)
    if material:
        ob.data.materials.append(material)
    return ob

def cyl(name, radius, depth, loc, rot=(0, 0, 0), verts=12, material=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth,
                                        location=loc, rotation=rot)
    ob = bpy.context.object
    ob.name = name
    if material:
        ob.data.materials.append(material)
    return ob

def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = name
    return ob
```

## 5. Verify: render, then look

```python
def render(path, cam_loc=(1.4, -1.6, 0.9), look=(0, 0, 0), size=(900, 650)):
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 48
    scene.cycles.device = 'CPU'
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.01, 0.04, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    scene.world = world
    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = cam_loc
    d = Vector(look) - Vector(cam_loc)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    for loc, energy, color in [((2, -2, 3), 600, (1, 0.4, 0.7)),
                               ((-3, -1, 1), 400, (0.2, 0.8, 1)),
                               ((0, 2, 2), 250, (1, 1, 1))]:
        l = bpy.data.lights.new("L", 'POINT')
        l.energy = energy
        l.color = color
        lo = bpy.data.objects.new("L", l)
        lo.location = loc
        scene.collection.objects.link(lo)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
```

Read the PNG back (an image tool or `read_image`) and check: silhouette readable, no
inside-out faces, emissive parts visible, pivot/orientation correct. A render that was
not looked at proves nothing.

## 6. Export and Godot import

- Put the `.glb` in the Godot project (`assets/models/`), then run the engine build/import
  step (`godot_build`) before loading it. Godot imports it next to the source as `.scn`.
- Instantiate: `GD.Load<PackedScene>("res://assets/models/x.glb").Instantiate<Node3D>()`.
- glTF is Y-up; the importer handles the conversion. Build facing Blender `+Y` (see
  above) and verify the exported bounds; do not fix orientation with a Node3D rotation.
- Materials arrive as `StandardMaterial3D`. Duplicate a material before tinting it, or
  every instance changes colour.
- Keep a procedural fallback in code. If the model fails to import, the game still runs.

## 7. Pitfalls

- `bpy.ops` needs a valid context: set the active object and selection after every join.
- Joining objects with different materials keeps all slots; verify slot names.
- `transform_apply` after parenting bakes the parent's transform into the child — apply
  before parenting.
- A model with an unapplied scale imports at the wrong size and its collision shape
  disagrees with the visual.
- Emission strength below ~1 does not bloom in Godot; engine glow threshold decides.
- Cycles denoising on CPU can be very slow on this box; use 32–64 samples, no denoise.
- Headless Blender writes renders only to absolute paths.
