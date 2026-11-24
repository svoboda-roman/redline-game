"""Renders a hero (the game's own rigged 3D model + one of its animation clips) for the menu key art.

Blender, headless:  blender -b --factory-startup -P render_hero.py -- <model.fbx> <anim.fbx> <frame> <materials dir>
                    <out.png> <yaw deg> <height px, or -pixels per metre> [pitch deg]
The palette atlas textures are applied unfiltered; light is the key art's: a strong blood-red rim from the moon
behind, a dim cold fill from the front left and a near-black ambient. Output: RGBA, transparent background, figure
`height px` tall (render it 2x and reduce in make_keyart.py for clean pixels).
"""
import math
import os
import sys
import bpy
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
model, anim, frame, matdir, out = a[0], a[1], float(a[2]), a[3], a[4]
yaw, height = float(a[5]), int(a[6])
pitch = float(a[7]) if len(a) > 7 else 6.0

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=model)
rig = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=anim)
new = [o for o in bpy.data.objects if o not in before]
src = [o for o in new if o.type == "ARMATURE"][0]
# The clip's armature has its own rest pose, so its keys are not copied: the model's bones follow the clip's bones in
# world space (Copy Transforms), which works whatever the rest poses are.
act = src.animation_data.action
for fc in [fc for fc in act.fcurves if not fc.data_path.startswith("pose")]:
    act.fcurves.remove(fc)
src.hide_render = True
for o in new:
    if o is not src:
        bpy.data.objects.remove(o, do_unlink=True)
for pb in rig.pose.bones:
    if pb.name in src.pose.bones:
        con = pb.constraints.new("COPY_TRANSFORMS")
        con.target = src
        con.subtarget = pb.name
src.matrix_world = rig.matrix_world.copy()
src.rotation_euler[2] += math.radians(yaw)
scene = bpy.context.scene
scene.frame_set(int(frame))


def img(name, data=False):
    im = bpy.data.images.load(os.path.join(matdir, name))
    if data:
        im.colorspace_settings.name = "Non-Color"
    return im


base, emit = img("Ronin_Palette_Base.png"), img("Ronin_Palette_Emit.png")
for mat in bpy.data.materials:
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    p = nt.nodes.new("ShaderNodeBsdfPrincipled")
    tb = nt.nodes.new("ShaderNodeTexImage"); tb.image = base; tb.interpolation = "Closest"
    te = nt.nodes.new("ShaderNodeTexImage"); te.image = emit; te.interpolation = "Closest"
    nt.links.new(tb.outputs[0], p.inputs["Base Color"])
    nt.links.new(te.outputs[0], p.inputs["Emission Color"])
    p.inputs["Emission Strength"].default_value = 3.5
    p.inputs["Roughness"].default_value = 0.55 if "Blade" not in mat.name else 0.25
    p.inputs["Metallic"].default_value = 0.0 if "Blade" not in mat.name else 0.8
    nt.links.new(p.outputs[0], o.inputs[0])

# Bounds of the posed meshes (evaluated).
dg = bpy.context.evaluated_depsgraph_get()
pts = []
for m in meshes:
    ev = m.evaluated_get(dg)
    me = ev.to_mesh()
    pts += [ev.matrix_world @ v.co for v in me.vertices]
    ev.to_mesh_clear()
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
c = (lo + hi) / 2

# Orthographic camera from the front (-Y), tilted up a little (a low, heroic angle).
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.type = "ORTHO"
pr = math.radians(pitch)
cam.rotation_euler = (math.radians(90) + pr, 0, 0)
d = 10.0
cam.location = c + Vector((0, -d * math.cos(pr), -d * math.sin(pr)))
scene.camera = cam
size_x, size_z = hi.x - lo.x, hi.z - lo.z
pad = 1.06
ortho = max(size_x, size_z) * pad
cam.data.ortho_scale = ortho
px_per_m = height / size_z if height > 0 else -height   # a negative height = pixels per metre (same scale for both heroes)
scene.render.resolution_x = int(math.ceil(ortho * px_per_m)) if size_x >= size_z else int(math.ceil(size_x * pad * px_per_m))
scene.render.resolution_y = int(math.ceil(size_z * pad * px_per_m)) if size_x < size_z else int(math.ceil(ortho * px_per_m))
if size_x < size_z:
    cam.data.sensor_fit = "VERTICAL"

# Light: blood-red rim from the moon behind and to the right, cold weak fill from the front left.
def sun(name, travel, color, energy):
    """A sun light whose rays travel along `travel` (world direction)."""
    l = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
    l.data.color = color
    l.data.energy = energy
    l.data.angle = math.radians(3)
    l.rotation_euler = Vector(travel).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(l)

# The camera looks along +Y, so light from "behind" travels toward -Y.
if os.environ.get("KEYART_MOOD") == "gothic":
    # Gothic night: a pale rose rim from the blood moon behind, a cold blue-grey fill, a cool ambient.
    sun("rim", (-0.5, -0.78, -0.35), (1.0, 0.62, 0.62), 9.0)
    sun("rim2", (0.7, -0.6, -0.2), (0.75, 0.82, 1.0), 3.5)
    sun("fill", (0.55, 0.75, -0.3), (0.55, 0.65, 0.9), 0.9)
    ambient = (0.03, 0.035, 0.05, 1)
else:
    sun("rim", (-0.55, -0.75, -0.35), (1.0, 0.13, 0.08), 14.0)   # the blood moon: behind, right, above
    sun("rim2", (0.7, -0.6, -0.2), (1.0, 0.22, 0.15), 5.0)       # a thinner edge from behind left
    sun("fill", (0.55, 0.75, -0.3), (0.5, 0.58, 0.85), 0.55)     # cold, weak, front left
    ambient = (0.025, 0.012, 0.018, 1)
w = bpy.data.worlds.new("w"); scene.world = w
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = ambient
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0

scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.render.film_transparent = True
scene.render.filter_size = 0.6
scene.view_settings.view_transform = "Standard"
scene.render.image_settings.color_mode = "RGBA"
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print("HERO", out, scene.render.resolution_x, scene.render.resolution_y)
