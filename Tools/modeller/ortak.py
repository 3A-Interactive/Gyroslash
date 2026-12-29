"""Model üreticilerinin ortak parçaları: ağ kurma, malzeme paleti, doku pişirme, FBX çıktısı, önizleme.

Blender koordinatı: +Z yukarı, -Y ileri. Unity'ye +Y yukarı, +Z ileri olarak geçer.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Art")

# ad: (sRGB renk, metal, pürüzsüzlük, kenar aşınması, leke)
MATS = {
    "celik":      ((0.66, 0.69, 0.73), 0.90, 0.80, 0.55, 0.10),
    "celik_koyu": ((0.36, 0.39, 0.45), 0.85, 0.66, 0.70, 0.16),
    "demir":      ((0.25, 0.27, 0.31), 0.80, 0.56, 0.75, 0.18),
    "altin":      ((0.86, 0.61, 0.24), 0.90, 0.72, 0.45, 0.12),
    "bronz":      ((0.68, 0.43, 0.20), 0.85, 0.64, 0.55, 0.16),
    "deri":       ((0.36, 0.20, 0.12), 0.00, 0.42, 0.45, 0.20),
    "deri_koyu":  ((0.20, 0.13, 0.10), 0.00, 0.40, 0.55, 0.20),
    "deri_acik":  ((0.55, 0.35, 0.20), 0.00, 0.38, 0.35, 0.20),
    "ahsap":      ((0.52, 0.33, 0.18), 0.00, 0.30, 0.40, 0.30),
    "ahsap_koyu": ((0.35, 0.21, 0.12), 0.00, 0.30, 0.45, 0.30),
    "kirmizi":    ((0.62, 0.12, 0.09), 0.00, 0.34, 0.40, 0.22),
    "krem":       ((0.86, 0.76, 0.58), 0.00, 0.28, 0.25, 0.20),
    "mavi":       ((0.16, 0.30, 0.42), 0.00, 0.32, 0.40, 0.22),
    "kumas":      ((0.44, 0.13, 0.11), 0.00, 0.12, 0.20, 0.20),
    "kumas_koyu": ((0.24, 0.19, 0.18), 0.00, 0.12, 0.25, 0.20),
    "ten":        ((0.88, 0.62, 0.46), 0.00, 0.30, 0.10, 0.10),
    "ten_koyu":   ((0.74, 0.47, 0.34), 0.00, 0.30, 0.10, 0.10),
    "dudak":      ((0.62, 0.32, 0.25), 0.00, 0.40, 0.10, 0.08),
    "sac":        ((0.17, 0.10, 0.07), 0.00, 0.36, 0.45, 0.18),
    "post":       ((0.40, 0.29, 0.20), 0.00, 0.10, 0.60, 0.30),
    "post_koyu":  ((0.17, 0.14, 0.14), 0.00, 0.10, 0.60, 0.30),
    "gece":       ((0.13, 0.14, 0.18), 0.85, 0.66, 0.90, 0.14),
    "tuy":        ((0.72, 0.09, 0.07), 0.00, 0.20, 0.35, 0.25),
    "tuy_mavi":   ((0.13, 0.27, 0.50), 0.00, 0.20, 0.35, 0.25),
    "kemik":      ((0.80, 0.72, 0.56), 0.00, 0.45, 0.25, 0.30),
    "pantolon":   ((0.27, 0.24, 0.22), 0.00, 0.10, 0.20, 0.25),
    "goz_ak":     ((0.90, 0.87, 0.80), 0.00, 0.70, 0.00, 0.02),
    "goz":        ((0.10, 0.06, 0.04), 0.00, 0.85, 0.00, 0.00),
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.scale_length = 1.0
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"


def lin(c):
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def material(name):
    """Pişirme için malzeme: palet rengi + leke + kenar aşınması + gölge (AO), hepsi ışımaya yazılır."""
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    color, metal, smooth, wear, stain = MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    new = nt.nodes.new

    def link(a, b):
        nt.links.new(a, b)

    base = lin(color)
    coord = new("ShaderNodeTexCoord")
    mapping = new("ShaderNodeMapping")
    # Ahşapta damar, kılıçta taşlama izi: lekeyi bir eksende uzat.
    if name.startswith("ahsap") or name == "kirmizi" or name == "mavi":
        mapping.inputs["Scale"].default_value = (9, 9, 1.2)
    noise = new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 7
    noise.inputs["Detail"].default_value = 5
    link(coord.outputs["Object"], mapping.inputs["Vector"])
    link(mapping.outputs["Vector"], noise.inputs["Vector"])
    tone = new("ShaderNodeMapRange")
    tone.inputs["From Min"].default_value = 0.3
    tone.inputs["From Max"].default_value = 0.7
    tone.inputs["To Min"].default_value = 1 - stain * 1.6
    tone.inputs["To Max"].default_value = 1 + stain * 0.9
    link(noise.outputs["Fac"], tone.inputs["Value"])

    ao = new("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.10
    ao.samples = 16
    shade = new("ShaderNodeMapRange")
    shade.inputs["From Min"].default_value = 0.15
    shade.inputs["To Min"].default_value = 0.66 if name.startswith("ten") else 0.42   # tende gölge çamur gibi durmasın
    link(ao.outputs["AO"], shade.inputs["Value"])

    # Kenar: yuvarlatılmış normal gerçek normalden saparsa orası köşedir.
    bevel = new("ShaderNodeBevel")
    bevel.samples = 8
    bevel.inputs["Radius"].default_value = 0.004
    geo = new("ShaderNodeNewGeometry")
    dot = new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    link(bevel.outputs["Normal"], dot.inputs[0])
    link(geo.outputs["Normal"], dot.inputs[1])
    edge = new("ShaderNodeMapRange")
    edge.inputs["From Min"].default_value = 0.995
    edge.inputs["From Max"].default_value = 0.90
    edge.inputs["To Max"].default_value = wear
    link(dot.outputs["Value"], edge.inputs["Value"])

    mul = new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    link(tone.outputs["Result"], mul.inputs[0])
    link(shade.outputs["Result"], mul.inputs[1])
    scaled = new("ShaderNodeVectorMath")
    scaled.operation = "SCALE"
    scaled.inputs[0].default_value = base
    link(mul.outputs["Value"], scaled.inputs["Scale"])
    mix = new("ShaderNodeMix")
    mix.data_type = "RGBA"
    link(edge.outputs["Result"], mix.inputs["Factor"])
    link(scaled.outputs["Vector"], mix.inputs["A"])
    light = tuple(min(1, b * 1.9 + 0.05) for b in base)
    mix.inputs["B"].default_value = (*light, 1)
    emit = new("ShaderNodeEmission")
    emit.name = "RENK"
    link(mix.outputs["Result"], emit.inputs["Color"])

    data = new("ShaderNodeEmission")
    data.name = "METAL"
    data.inputs["Color"].default_value = (metal, smooth, 0, 1)
    out = new("ShaderNodeOutputMaterial")
    out.name = "CIKIS"
    link(emit.outputs[0], out.inputs["Surface"])
    m.diffuse_color = (*base, 1)
    return m


# ---------- Ağ ----------

class Parts:
    """Yüzleri malzeme adıyla toplar, tek objeye çevirir."""

    def __init__(self):
        self.v, self.f, self.m = [], [], []

    def add(self, verts, faces, mat, xform=None):
        base = len(self.v)
        for p in verts:
            p = Vector(p)
            self.v.append(xform @ p if xform is not None else p)
        flip = xform is not None and xform.to_3x3().determinant() < 0
        for i, f in enumerate(faces):
            f = [base + k for k in f]
            self.f.append(f[::-1] if flip else f)
            self.m.append(mat if isinstance(mat, str) else mat[i])

    def loft(self, rings, mat, xform=None, caps=True):
        """rings: aynı sayıda noktalı halkalar (alttan üste, saat yönünün tersine)."""
        n = len(rings[0])
        verts = [p for r in rings for p in r]
        faces = []
        for k in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                faces.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
        if caps:
            faces.append(tuple(range(n))[::-1])
            faces.append(tuple((len(rings) - 1) * n + i for i in range(n)))
        self.add(verts, faces, mat, xform)

    def lathe(self, profile, n, mat, xform=None, phase=0.0, squash=1.0):
        """profile: (yarıçap, z) listesi, +Z ekseninde döner."""
        rings = [[(max(r, 1e-4) * math.cos(a), max(r, 1e-4) * math.sin(a) * squash, z)
                  for a in (2 * math.pi * (i + phase) / n for i in range(n))] for r, z in profile]
        self.loft(rings, mat, xform)

    def box(self, center, size, mat, rot=None, taper=1.0, bevel=0.0):
        """taper: üst yüzün alt yüze oranı. bevel: kenar pahı (metre)."""
        x, y, z = (s / 2 for s in size)
        b = min(bevel, x * 0.45, y * 0.45, z * 0.9)   # daha büyüğü yüzü kendi üstüne katlar
        m = Matrix.Translation(center) @ (rot.to_4x4() if rot is not None else Matrix())

        def ring(sx, sy, zz, t):
            pts = [(sx, sy - b), (sx - b, sy), (-sx + b, sy), (-sx, sy - b), (-sx, -sy + b), (-sx + b, -sy), (sx - b, -sy), (sx, -sy + b)]
            return [(px * t, py * t, zz) for px, py in pts]
        if b <= 0:
            self.loft([[(x, y, -z), (-x, y, -z), (-x, -y, -z), (x, -y, -z)],
                       [(x * taper, y * taper, z), (-x * taper, y * taper, z), (-x * taper, -y * taper, z), (x * taper, -y * taper, z)]], mat, m)
        else:
            self.loft([ring(x - b, y - b, -z, 1), ring(x, y, -z + b, 1), ring(x, y, z - b, taper), ring(x - b, y - b, z, taper)], mat, m)

    def build(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([tuple(p) for p in self.v], [], self.f)
        names = sorted(set(self.m))
        for n in names:
            mesh.materials.append(material(n))
        mesh.polygons.foreach_set("material_index", [names.index(n) for n in self.m])
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        fix_normals(obj)
        return obj


def fix_normals(obj):
    activate([obj])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=1e-5)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.data.polygons.foreach_set("use_smooth", [False] * len(obj.data.polygons))


def crisp(obj, width=0.0018, angle=38):
    """Sert parça: köşelere ince pah, geri kalanı yumuşak gölge. Işık köşede parlar, yüzey kırık görünmez."""
    activate([obj])
    mod = obj.modifiers.new("Pah", "BEVEL")
    mod.width, mod.segments, mod.limit_method, mod.angle_limit = width, 1, "ANGLE", math.radians(angle)
    mod.harden_normals = False
    bpy.ops.object.modifier_apply(modifier=mod.name)
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    obj.data.set_sharp_from_angle(angle=math.radians(angle + 8))


def field_normals(obj, field, nudge=0.22, h=0.0012):
    """Gölgelemeyi üçgenlerden değil alanın kendisinden al: az üçgenle pürüzsüz yüzey, kesik yerler keskin kalır."""
    mesh = obj.data
    mesh.calc_loop_triangles()
    co = np.empty(len(mesh.vertices) * 3, dtype=np.float32)
    mesh.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi = np.empty(len(mesh.loops), dtype=np.int32)
    mesh.loops.foreach_get("vertex_index", vi)
    at = np.empty((len(mesh.loops), 3), dtype=np.float32)
    flat = np.empty_like(at)
    for p in mesh.polygons:
        for k in p.loop_indices:
            at[k] = p.center
            flat[k] = p.normal
    p = co[vi] * (1 - nudge) + at * nudge
    g = np.stack([field(p + np.eye(3, dtype=np.float32)[i] * h) - field(p - np.eye(3, dtype=np.float32)[i] * h) for i in range(3)], -1)
    g /= np.linalg.norm(g, axis=-1, keepdims=True) + 1e-9
    bad = (g * flat).sum(-1) < 0.35
    g[bad] = flat[bad]
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.normals_split_custom_set(g.tolist())


def activate(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


def tris(objs):
    return sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)


# ---------- Doku ----------

def unwrap(objs, margin=0.004):
    activate(objs)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=margin, area_weight=0.3)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


def bake(groups, size, path, samples=24):
    """groups: [(pişen objeler, o sırada görünenler)]. path_D.png (renk) ve path_M.png (R: metal, A: pürüzsüzlük) yazar."""
    if samples == 0:
        return
    scene = bpy.context.scene
    every = [o for o in bpy.data.objects if o.type == "MESH"]
    result = {}
    for kind in ("RENK", "METAL"):
        img = bpy.data.images.new(kind + os.path.basename(path), size, size, alpha=False, float_buffer=True)
        img.colorspace_settings.name = "Non-Color"
        for m in bpy.data.materials:
            nt = m.node_tree
            if nt is None or "CIKIS" not in nt.nodes:
                continue
            nt.links.new(nt.nodes[kind].outputs[0], nt.nodes["CIKIS"].inputs["Surface"])
            tex = nt.nodes.get("HEDEF") or nt.nodes.new("ShaderNodeTexImage")
            tex.name = "HEDEF"
            tex.image = img
            nt.nodes.active = tex
        scene.cycles.samples = samples if kind == "RENK" else 1     # metal/pürüzsüzlük düz değer
        first = True
        for targets, visible in groups:
            for o in every:
                o.hide_render = o not in visible and o not in targets
            activate(targets)
            bpy.ops.object.bake(type="EMIT", margin=8, use_clear=first)
            first = False
        px = np.empty(size * size * 4, dtype=np.float32)
        img.pixels.foreach_get(px)
        result[kind] = px.reshape(size, size, 4)[::-1]
    for o in every:
        o.hide_render = False
    from PIL import Image
    os.makedirs(os.path.dirname(path), exist_ok=True)
    c = np.clip(result["RENK"][..., :3], 0, 1)
    c = np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)
    Image.fromarray((c * 255 + 0.5).astype(np.uint8)).save(path + "_D.png", optimize=True)
    d = np.clip(result["METAL"], 0, 1)
    ms = np.stack([d[..., 0], d[..., 0], d[..., 0], d[..., 1]], -1)
    Image.fromarray((ms * 255 + 0.5).astype(np.uint8), "RGBA").save(path + "_M.png", optimize=True)


def finish(objs, name, path):
    """Pişmiş dokuyu gösteren tek malzemeye geçir."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(path + "_D.png")
    ms = nt.nodes.new("ShaderNodeTexImage")
    ms.image = bpy.data.images.load(path + "_M.png")
    ms.image.colorspace_settings.name = "Non-Color"
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(ms.outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(ms.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(m)
        o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))
    return m


def export(objs, path, animated=False):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    activate(objs)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        object_types={"MESH", "ARMATURE", "EMPTY"}, use_mesh_modifiers=True, mesh_smooth_type="FACE",
        add_leaf_bones=False, bake_anim=animated, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
        bake_anim_step=1, bake_anim_simplify_factor=0, path_mode="STRIP", primary_bone_axis="Y", secondary_bone_axis="X")
    print(os.path.relpath(path, ROOT), tris([o for o in objs if o.type == "MESH"]), "üçgen")


# ---------- Önizleme ----------

def preview(path, camera, target, fov=40, size=(900, 900), samples=32, sun=(0.6, -0.8, 1.0), background=(0.42, 0.40, 0.38)):
    scene = bpy.context.scene
    for n in ("_kamera", "_gunes", "_dolgu"):
        if n in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[n])
    cam = bpy.data.objects.new("_kamera", bpy.data.cameras.new("_kamera"))
    cam.data.angle = math.radians(fov)
    cam.data.clip_start = 0.01
    cam.location = camera
    cam.rotation_euler = (Vector(target) - Vector(camera)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(cam)
    for n, direction, power, color in (("_gunes", sun, 3.2, (1, 0.93, 0.82)), ("_dolgu", (-0.8, -0.6, 0.2), 0.8, (1, 0.7, 0.45))):
        light = bpy.data.objects.new(n, bpy.data.lights.new(n, "SUN"))
        light.data.energy = power
        light.data.color = color
        light.data.angle = 0.05
        light.rotation_euler = Vector(direction).to_track_quat("Z", "Y").to_euler()
        bpy.context.collection.objects.link(light)
    world = bpy.data.worlds.get("_dunya") or bpy.data.worlds.new("_dunya")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (*background, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    scene.world = world
    scene.camera = cam
    scene.view_settings.view_transform = "Standard"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
