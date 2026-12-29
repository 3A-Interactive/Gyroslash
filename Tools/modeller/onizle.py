"""Animasyonu oyunun içinden bakar gibi kare kare çizer: python onizle.py model.blend çıktı_klasörü klip[:ilk-son] ...

Ortam: KAMERA=oyun|yan|on, BOY=480x270, ADIM=kare atlama, SEVIYE=1..4, ORNEK=ışın sayısı
"""
import math
import os
import sys

import ortak
import bpy
from mathutils import Matrix, Vector

import hareket


def main():
    blend, out, *names = sys.argv[1:]
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(blend))
    os.makedirs(out, exist_ok=True)
    rig = bpy.data.objects["Rig"]
    tier = int(os.environ.get("SEVIYE", 1))
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        n = o.name
        show = n.startswith(f"A{min(tier, 3)}_") or (n.startswith("Boss") and tier == 4) or (n == "Beard" and tier == 1) or not (n[0] == "A" and n[1].isdigit() or n.startswith(("Boss", "Beard")))
        o.hide_render = o.hide_viewport = not show
    import savasci
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ortak.ART, "Weapons", "Shields.fbx"))
    shield = None
    for o in [o for o in bpy.data.objects if o not in before]:
        if o.name.startswith(f"ShieldVariant_{ {1: 0, 2: 2, 3: 3, 4: 1}[tier]}"):
            shield = o
        else:
            bpy.data.objects.remove(o)
    ortak.finish([shield], "Kalkan", os.path.join(ortak.ART, "Weapons", "Shields"))
    base = shield.matrix_world.to_3x3().normalized() * 0.92

    # Zemin: ayağın basıp basmadığı görünsün
    bpy.ops.mesh.primitive_plane_add(size=30)
    ground = bpy.data.materials.new("Kum")
    ground.use_nodes = True
    ground.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.42, 0.28, 0.16, 1)
    ground.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1
    bpy.context.object.data.materials.append(ground)

    solver = hareket.Solver(rig, *savasci.grip_axes())
    clips = {c.name: c for c in hareket.axe_and_shield()}
    w, h = (int(x) for x in os.environ.get("BOY", "480x270").split("x"))
    cam = {"oyun": ((0, -1.72, 1.62), (0, 0, 1.45), 60), "yan": ((-3.2, -0.6, 1.4), (0, -0.2, 0.95), 42), "on": ((0.9, -3.4, 1.5), (0, 0, 0.95), 42)}[os.environ.get("KAMERA", "oyun")]
    vfov = 2 * math.atan(math.tan(math.radians(cam[2]) / 2) * w / h)     # Unity dikey açı verir
    first = True
    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"
    for spec in names:
        name, _, span = spec.partition(":")
        clip = clips[name]
        last = round(clip.length * hareket.FPS)
        a, b = (int(x) for x in span.split("-")) if span else (0, last)
        for i in range(a, b + 1, int(os.environ.get("ADIM", 1))):
            basis, pose = solver.solve(clip.sample(i / hareket.FPS))
            for n, (q, loc) in basis.items():
                rig.pose.bones[n].rotation_quaternion = q
                rig.pose.bones[n].location = loc
            # Yürürken gerçekten yol alsın: ayak kayıyorsa burada belli olur.
            walk = Vector((0, (b - i) / hareket.FPS * clip.marks["speed"], 0)) if "speed" in clip.marks else Vector((0, 0, 0))
            rig.location = walk
            hand = pose["LeftHand"]
            d = hand.to_3x3() @ solver.rest["LeftHand"].to_3x3().inverted()
            normal = d @ solver.fore["Left"]
            thumb = d @ solver.fist("Left")
            r = Matrix((-thumb, -normal, thumb.cross(normal) * 1)).transposed()
            m = (r @ base).to_4x4()
            m.translation = hand.translation + normal * 0.135 + walk
            shield.matrix_world = m
            path = os.path.join(out, f"{name}_{i:03d}.png")
            if os.path.exists(path):
                continue
            if first:
                ortak.preview(path, cam[0], cam[1], math.degrees(vfov), (w, h), int(os.environ.get("ORNEK", 6)), background=(0.50, 0.40, 0.30))
                bpy.context.scene.render.use_persistent_data = True
                bpy.context.scene.cycles.use_denoising = True
                first = False
            else:
                bpy.context.scene.render.filepath = path
                bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
