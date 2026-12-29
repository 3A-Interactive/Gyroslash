"""Spartalı düşman: OpenGameArt'taki CC0 modele iskelet takar, Quaternius'un CC0 animasyonlarını ona aktarır.

python spartali.py <kaynak klasörü>
Kaynak klasöründe: mesh.obj ve texture.png (opengameart.org/content/achilles-spartan-greek-warrior, gamekorp),
UAL1.glb ve UAL2.glb (opengameart.org/content/universal-animation-library ve -2, Quaternius). Hepsi CC0.
Ortam: BLEND=dosya önizleme için .blend de kaydeder.
"""
import json
import math
import os
import sys

import numpy as np

import ortak
import bpy
from mathutils import Matrix, Quaternion, Vector

SRC = os.path.abspath(sys.argv[1])
OUT = os.path.join(ortak.ART, "Warrior", "Warrior")
FPS = 30
SCALE = 0.0168 * 1.055          # tepeliksiz 1.82 m

# ---------- İskelet: (baş, son), modelin kendi ölçüsünde; y öne doğru eksi ----------
J = {
    "Hips": ((0, .010, .950), (0, .010, 1.050), None),
    "Spine": ((0, .010, 1.050), (0, .010, 1.160), "Hips"),
    "Spine1": ((0, .010, 1.160), (0, .012, 1.280), "Spine"),
    "Chest": ((0, .012, 1.280), (0, .025, 1.465), "Spine1"),
    "Neck": ((0, .025, 1.465), (0, .005, 1.545), "Chest"),
    "Head": ((0, .005, 1.545), (0, .005, 1.720), "Neck"),
}
SIDE = {
    "Shoulder": ((.030, .010, 1.420), (.180, .030, 1.345), "Chest"),
    "UpperArm": ((.180, .030, 1.345), (.355, .026, 1.185), "Shoulder"),
    "LowerArm": ((.355, .026, 1.185), (.520, -.032, 1.072), "UpperArm"),
    "Hand": ((.520, -.032, 1.072), (.580, -.066, 1.026), "LowerArm"),
    "Fingers": ((.580, -.066, 1.026), (.612, -.080, .996), "Hand"),
    "FingerTips": ((.612, -.080, .996), (.640, -.093, .970), "Fingers"),
    "UpperLeg": ((.095, .010, .925), (.150, .004, .480), "Hips"),
    "LowerLeg": ((.150, .004, .480), (.215, .045, .100), "UpperLeg"),
    "Foot": ((.215, .045, .100), (.250, -.075, .030), "LowerLeg"),
    "Toes": ((.250, -.075, .030), (.262, -.150, .025), "Foot"),
}
for n, (a, b, p) in SIDE.items():
    for s, k in (("Left", 1), ("Right", -1)):
        J[s + n] = ((a[0] * k, *a[1:]), (b[0] * k, *b[1:]), s + p if p in SIDE else p)
RADIUS = {"Hips": .15, "Spine": .15, "Spine1": .15, "Chest": .16, "Neck": .06, "Head": .10, "Shoulder": .07, "UpperArm": .062, "LowerArm": .05,
          "Hand": .045, "Fingers": .035, "FingerTips": .03, "UpperLeg": .09, "LowerLeg": .065, "Foot": .06, "Toes": .05}

# Kaynak kemikler
U = {"Hips": "hips", "Spine": "spine.001", "Spine1": "spine.002", "Chest": "spine.003", "Neck": "neck", "Head": "head"}
for s, k in (("Left", "L"), ("Right", "R")):
    U.update({s + "Shoulder": "shoulder." + k, s + "UpperArm": "upper_arm." + k, s + "LowerArm": "forearm." + k, s + "Hand": "hand." + k,
              s + "UpperLeg": "thigh." + k, s + "LowerLeg": "shin." + k, s + "Foot": "foot." + k, s + "Toes": "toe." + k})
ALIGN = {"UpperArm": "LowerArm", "LowerArm": "Hand", "UpperLeg": "LowerLeg", "LowerLeg": "Foot"}


def build_mesh():
    bpy.ops.wm.obj_import(filepath=os.path.join(SRC, "mesh.obj"))
    o = next(x for x in bpy.data.objects if x.type == "MESH")
    o.data.transform(o.matrix_world)
    o.matrix_world = Matrix()
    co = np.array([v.co for v in o.data.vertices])
    co = (co - [(co[:, 0].min() + co[:, 0].max()) / 2, 0, co[:, 2].min()]) * 0.0168
    o.data.vertices.foreach_set("co", co.ravel())
    o.name = "Body"
    return o, co


def components(mesh, n):
    par = list(range(n))

    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a
    for e in mesh.edges:
        par[find(e.vertices[0])] = find(e.vertices[1])
    groups = {}
    for i in range(n):
        groups.setdefault(find(i), []).append(i)
    return [np.array(g) for g in groups.values()]


def weights(o, co):
    names = list(J)
    W = np.zeros((len(co), len(names)))
    dist = np.zeros_like(W)
    for j, n in enumerate(names):
        a, b = np.array(J[n][0]), np.array(J[n][1])
        t = np.clip(((co - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
        dist[:, j] = np.linalg.norm(co - (a + t[:, None] * (b - a)), axis=1) / RADIUS[n.replace("Left", "").replace("Right", "")]
        if n.startswith("Left"):
            dist[co[:, 0] < -0.005, j] = 99
        if n.startswith("Right"):
            dist[co[:, 0] > 0.005, j] = 99
    W = 1 / np.maximum(dist, 0.05) ** 5
    idx = {n: i for i, n in enumerate(names)}
    arms = [idx[s + n] for s in ("Left", "Right") for n in ("UpperArm", "LowerArm", "Hand", "Fingers", "FingerTips")]
    legs = [idx[s + n] for s in ("Left", "Right") for n in ("UpperLeg", "LowerLeg", "Foot", "Toes")]
    low = co[:, 2] < 0.95
    W[np.ix_(low & (np.abs(co[:, 0]) < 0.33), arms)] = 0        # kollar yanda dururken bacağı çekmesin
    W[np.ix_(co[:, 2] > 1.02, legs)] = 0

    def only(v, **share):
        W[v] = 0
        for n, x in share.items():
            W[v, idx[n]] = x
    for v in components(o.data, len(co)):
        lo, hi = co[v].min(0), co[v].max(0)
        side = "Left" if lo[0] > 0 else "Right"
        if lo[2] > 1.45:
            only(v, Head=1)                                                     # miğfer, tepelik
        elif hi[0] - lo[0] < .20 and lo[2] > 1.04 and hi[2] < 1.22 and abs(lo[0] + hi[0]) > .5:
            only(v, **{side + "LowerArm": 1})                                   # bileklik
        elif lo[2] > .12 and hi[2] < .44:
            only(v, **{side + "LowerLeg": 1})                                   # baldırlık
        elif hi[2] < .10:
            t = np.clip((-.055 - co[v, 1]) / .05, 0, 1)                         # sandalet
            only(v, **{side + "Foot": 1 - t, side + "Toes": t})
        elif lo[1] > .11 and hi[2] > 1.3 and lo[2] < .8:                        # pelerin
            t = np.clip((1.36 - co[v, 2]) / .6, 0, 1)
            only(v, Chest=(1 - t) ** 2, Spine1=2 * t * (1 - t), Hips=t ** 2)
        elif hi[2] < 1.0 and lo[2] > .5:                                        # etek ve kayışlar
            z, x = co[v, 2], co[v, 0]
            t = np.clip((.93 - z) / .36, 0, 1) * .85
            left = np.clip(.5 + x / .16, 0, 1)
            only(v, Hips=1 - t, LeftUpperLeg=t * left, RightUpperLeg=t * (1 - left))
        elif hi[2] - lo[2] < .24 and lo[2] > 1.18 and hi[0] - lo[0] < .25:      # kol kumaşı
            W[np.ix_(v, [idx["Spine"], idx["Spine1"], idx["Hips"]])] = 0
        elif len(v) < 200 and lo[2] > .80 and hi[2] < 1.45:                     # göğüs zırhı, kemer: kolla esnemesin
            W[np.ix_(v, arms)] = 0
            W[np.ix_(v, legs)] = 0
            if lo[2] > 1.15 and hi[0] - lo[0] > .4:                             # omuzluk
                t = np.clip((np.abs(co[v, 0]) - .13) / .10, 0, 1) * .55
                for s, m in (("Left", co[v, 0] > 0), ("Right", co[v, 0] < 0)):
                    W[v] = np.where(m[:, None], W[v] / W[v].sum(1, keepdims=True) * (1 - t)[:, None], W[v])
                    W[v, idx[s + "UpperArm"]] = np.where(m, t, W[v, idx[s + "UpperArm"]])
    drop = np.argsort(-W, axis=1)[:, 4:]
    np.put_along_axis(W, drop, 0, 1)
    W /= W.sum(1, keepdims=True)
    for j, n in enumerate(names):
        g = o.vertex_groups.new(name=n)
        for i in np.nonzero(W[:, j] > .01)[0]:
            g.add([int(i)], float(W[i, j]), "REPLACE")


def skeleton():
    rig = bpy.data.objects.new("Rig", bpy.data.armatures.new("Rig"))
    bpy.context.collection.objects.link(rig)
    ortak.activate([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    for n, (a, b, p) in J.items():
        e = eb.new(n)
        e.head, e.tail = Vector(a) * 1.055, Vector(b) * 1.055
        if p:
            e.parent = eb[p]
    for s in ("Left", "Right"):
        palm = grip_point(s)
        for n in ("WeaponMount",) if s == "Right" else ("ShieldMount",):
            e = eb.new(n)
            at = palm if s == "Right" else (Vector(J[s + "LowerArm"][1]) * 1.055).lerp(palm, .1) + back_of_hand(s) * .075
            e.head, e.tail = at, at + Vector((0, 0, .05))
            e.parent = eb[s + "Hand"]
    e = eb.new("WeaponTip")
    e.head = grip_point("Right") + THUMB["Right"] * .62
    e.tail = e.head + Vector((0, 0, .05))
    e.parent = eb["RightHand"]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def hand_axes(s):
    """Dinlenme pozunda el: parmak yönü, başparmak yönü, elin sırtı."""
    a, b = Vector(J[s + "Hand"][0]), Vector(J[s + "Fingers"][1])
    along = (b - a).normalized()
    thumb = Vector((0, -1, 0))
    thumb = (thumb - along * along.dot(thumb)).normalized()
    back = along.cross(thumb) * (-1 if s == "Left" else 1)
    if back.z < 0:
        back = -back
    return along, thumb, back


THUMB = {s: hand_axes(s)[1] for s in ("Left", "Right")}


def back_of_hand(s):
    return hand_axes(s)[2]


def grip_point(s):
    along, thumb, back = hand_axes(s)
    return Vector(J[s + "Fingers"][0]) * 1.055 - back * .032


# ---------- Hazır animasyonları okuma ----------

class Library:
    """Kaynak klipler: her kare için kemiklerin dinlenmeye göre dönüşü ve kalçanın yeri."""

    def __init__(self):
        self.clips = {}
        for f in ("UAL1.glb", "UAL2.glb"):
            before, acts = set(bpy.data.objects), set(bpy.data.actions)
            bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, f))
            new = [o for o in bpy.data.objects if o not in before]
            rig = next(o for o in new if o.type == "ARMATURE")
            pre = "DEF-" if "DEF-hips" in rig.data.bones else ""
            table = {n: self.name(rig, pre, u) for n, u in U.items()}
            rest = {n: rig.data.bones[b].matrix_local.to_quaternion() for n, b in table.items()}
            head = {n: rig.data.bones[b].head_local.copy() for n, b in table.items()}
            self.dirs = {n: (head[side(n) + ALIGN[bare(n)]] - head[n]).normalized() for n in table if bare(n) in ALIGN}
            self.dirs.update({s + "Hand": Vector((1 if s == "Left" else -1, 0, 0)) for s in ("Left", "Right")})
            self.hip = head["Hips"]
            rig.animation_data_create()
            for a in [a for a in bpy.data.actions if a not in acts]:
                rig.animation_data.action = a
                if a.slots:
                    rig.animation_data.action_slot = a.slots[0]
                frames = []
                for i in range(int(a.frame_range[0]), math.ceil(a.frame_range[1]) + 1):
                    bpy.context.scene.frame_set(i)
                    p = rig.pose.bones
                    frames.append((p[table["Hips"]].matrix.translation - self.hip,
                                   {n: p[b].matrix.to_quaternion() @ rest[n].inverted() for n, b in table.items()}))
                self.clips.setdefault(a.name.split(".")[0], frames)
            for o in new:
                bpy.data.objects.remove(o)
            for a in [a for a in bpy.data.actions if a not in acts]:
                bpy.data.actions.remove(a)
        self.fps = bpy.context.scene.render.fps

    @staticmethod
    def name(rig, pre, u):
        for c in (pre + u, u, "DEF-" + u):
            if c in rig.data.bones:
                return c
        alt = {"hips": "pelvis", "spine.001": "spine_01", "spine.002": "spine_02", "spine.003": "spine_03", "neck": "neck_01", "head": "Head"}
        k = u[-1].lower()
        alt.update({f"shoulder.{u[-1]}": f"clavicle_{k}", f"upper_arm.{u[-1]}": f"upperarm_{k}", f"forearm.{u[-1]}": f"lowerarm_{k}", f"hand.{u[-1]}": f"hand_{k}",
                    f"thigh.{u[-1]}": f"thigh_{k}", f"shin.{u[-1]}": f"calf_{k}", f"foot.{u[-1]}": f"foot_{k}", f"toe.{u[-1]}": f"ball_{k}"})
        return alt[u]

    def at(self, clip, seconds):
        fr = self.clips[clip]
        x = min(max(seconds * self.fps, 0), len(fr) - 1)
        i = min(int(x), len(fr) - 2) if len(fr) > 1 else 0
        a, b = fr[i], fr[min(i + 1, len(fr) - 1)]
        return mix(a, b, x - i)

    def length(self, clip):
        return (len(self.clips[clip]) - 1) / self.fps


def bare(n):
    return n.replace("Left", "").replace("Right", "")


def side(n):
    return "Left" if n.startswith("Left") else "Right" if n.startswith("Right") else ""


def mix(a, b, k):
    return a[0].lerp(b[0], k), {n: a[1][n].slerp(b[1][n], k) for n in a[1]}


def ease(k):
    k = min(max(k, 0), 1)
    return k * k * (3 - 2 * k)


UPPER = {"Spine", "Spine1", "Chest", "Neck", "Head", "Shoulder", "UpperArm", "LowerArm", "Hand"}


def layer(low, high):
    """Bacaklar low'dan, gövdenin üstü high'dan."""
    return low[0], {n: (high if bare(n) in UPPER else low)[1][n] for n in low[1]}


def turn(pose, roll=0.0, yaw=0.0, pitch=0.0, legs=0.0):
    """Gövdenin üstünü döndür: roll düşmanın soluna yatırır, yaw soluna çevirir, pitch öne eğer. Savuruşun düzlemi de döner."""
    hip, rot = pose
    out = dict(rot)
    share = {"Hips": legs, "Spine": .35, "Spine1": .7}
    for n in rot:
        k = share.get(n, 1.0 if bare(n) in UPPER else 0)
        if n in ("Neck", "Head"):
            k = .35
        if k:
            q = Quaternion((0, 0, 1), math.radians(yaw * k)) @ Quaternion((1, 0, 0), math.radians(pitch * k)) @ Quaternion((0, 1, 0), math.radians(roll * k))
            out[n] = q @ rot[n]
    return hip, out


def upright(pose, limit):
    """Gövde dikeyden limit dereceden fazla yatıyorsa fazlasını geri al; kollar ve silah da birlikte doğrulur."""
    hip, rot = pose
    up = rot["Spine1"] @ Vector((0, 0, 1))
    tilt = math.degrees(up.angle(Vector((0, 0, 1))))
    if tilt <= limit:
        return pose
    # sert kesme yerine yumuşak: sınırın üstü beşte bire iner
    back = Quaternion().slerp(up.rotation_difference(Vector((0, 0, 1))), 1 - (limit + (tilt - limit) * .2) / tilt)
    return hip, {n: back @ r if bare(n) in UPPER else r for n, r in rot.items()}


def face(pose, k):
    """Başı oyuncuya çevir."""
    hip, rot = pose
    return hip, {n: r.slerp(Quaternion(), k if n == "Head" else k * .5) if n in ("Head", "Neck") else r for n, r in rot.items()}


def main():
    import spartali_hareket
    ortak.reset()
    lib = Library()
    if "LISTE" in os.environ:
        print({k: round(lib.length(k), 2) for k in lib.clips})
    o, co = build_mesh()
    weights(o, co)
    o.data.transform(Matrix.Scale(1.055, 4))
    rig = skeleton()
    m = o.modifiers.new("Armature", "ARMATURE")
    m.object = rig
    o.parent = rig
    ortak.activate([o])
    bpy.ops.object.shade_auto_smooth(angle=math.radians(50)) if False else o.data.shade_smooth()
    textures(o)
    table = bake(rig, lib, spartali_hareket.clips(lib))
    if os.environ.get("BLEND"):
        bpy.ops.file.pack_all()
        bpy.ops.wm.save_as_mainfile(filepath=os.environ["BLEND"])
    ortak.export([rig, o], OUT + ".fbx", animated=True)
    info(rig, table)


def bake(rig, lib, clips):
    rest = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
    parent = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
    align = {}
    for n in U:
        if n in lib.dirs:
            tail = J[side(n) + ALIGN[bare(n)]][0] if bare(n) in ALIGN else J[n][1]
            align[n] = (Vector(tail) - Vector(J[n][0])).normalized().rotation_difference(lib.dirs[n])
    height = J["Hips"][0][2] * 1.055 / lib.hip.z
    action = bpy.data.actions.new("Hareketler")
    rig.animation_data_create()
    rig.animation_data.action = action
    last, table, start = {}, {}, 0
    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"
    grip = {}
    for s in ("Left", "Right"):
        along, thumb, back = hand_axes(s)
        for n, deg in ((s + "Fingers", 82), (s + "FingerTips", 88)):
            axis = along.cross(-back)
            grip[n] = Quaternion(axis, math.radians(deg))
    for name, length, loop, marks, sample in clips:
        count = round(length * FPS)
        for i in range(count + 1):
            hip, delta = sample(i / FPS)
            world = {}
            for n in J:
                if n in U:
                    world[n] = delta[n] @ align.get(n, Quaternion()) @ rest[n]
                else:
                    p = parent[n]
                    world[n] = world[p] @ rest[p].inverted() @ grip[n] @ rest[n]
                p = parent[n]
                q = rest[n].inverted() @ (rest[p] @ world[p].inverted() @ world[n] if p else world[n])
                if n in last and last[n].dot(q) < 0:
                    q.negate()
                last[n] = q.copy()
                b = rig.pose.bones[n]
                b.rotation_quaternion = q
                b.keyframe_insert("rotation_quaternion", frame=start + i)
                if n == "Hips":
                    b.location = rest[n].inverted() @ (hip * height)
                    b.keyframe_insert("location", frame=start + i)
        table[name] = dict(first=start, last=start + count, loop=loop, **marks)
        start += count + 10
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.frame_start, scene.frame_end = 0, start
    return table


def info(rig, table):
    bpy.context.scene.frame_set(table.get("Idle", next(iter(table.values())))["first"])
    bpy.context.view_layer.update()

    def now(bone, v):
        b = rig.pose.bones[bone]
        d = b.matrix.to_quaternion() @ rig.data.bones[bone].matrix_local.to_quaternion().inverted() @ v
        return [-d.x, d.z, -d.y]                    # Unity: x düşmanın sağı, y yukarı, z ileri
    al, th, bk = hand_axes("Right")
    al2, th2, bk2 = hand_axes("Left")
    data = dict(kind=1, normalOnly=[], bossOnly=[],
                props=[dict(path="Assets/Art/Weapons/Sword", bone="WeaponMount", up=now("RightHand", th), forward=now("RightHand", al), scale=.82, guard=False),
                       dict(path="Assets/Art/Weapons/Shields", bone="ShieldMount", up=now("LeftHand", th2), forward=now("LeftHand", bk2), scale=.92, guard=True,
                            normal="ShieldVariant_1", boss="ShieldVariant_1")],
                clips=[dict(name=n, **t) for n, t in table.items()])
    with open(OUT + ".json", "w") as f:
        json.dump(data, f, indent=1)


def textures(o):
    """Zeytin rengi teni düzelt, tuncu ısıt; metal ve parlaklık haritasını renkten çıkar."""
    from PIL import Image
    im = np.asarray(Image.open(os.path.join(SRC, "texture.png")).convert("RGB")).astype(np.float32) / 255
    h, w, _ = im.shape
    yy, xx = np.mgrid[0:h, 0:w]
    yy, xx = yy / h * 1100, xx / w * 1100
    lum = im @ np.array([.3, .59, .11], np.float32)
    olive = np.clip((im[..., 1] - im[..., 2] - .06) / .10, 0, 1) * np.clip((im[..., 1] - im[..., 0] + .05) / .05, 0, 1)
    skin = (yy < 780) & (xx < 560)
    tan = np.stack([np.clip(lum * 1.62, 0, 1), np.clip(lum * 1.10, 0, 1), np.clip(lum * .80, 0, 1)], -1)
    k = (olive * skin)[..., None]
    im = im * (1 - k) + tan * k
    bronze = ((yy > 750) & (xx < 400) & ~((yy < 890) & (xx > 145))) | ((yy > 800) & (yy < 985) & (xx > 400) & (xx < 650))
    b = bronze[..., None]
    im = np.where(b, np.clip(lum[..., None] * np.array([2.35, 1.62, .82], np.float32), 0, 1), im)
    greave = ((yy > 430) & (yy < 650) & (xx > 515) & (xx < 800)) | ((yy > 195) & (yy < 365) & (xx > 745) & (xx < 890))
    im = np.where(greave[..., None], np.clip(lum[..., None] * np.array([2.0, 1.45, .85], np.float32), 0, 1), im)
    im = np.clip(im, 0, 1) ** .74 * 1.04       # arena ışığı arkadan geliyor, ön yüz karanlıkta kalıyor
    im = np.clip(im, 0, 1)
    metal = np.where(bronze | greave, .55, 0.0)
    smooth = np.where(bronze | greave, .30 + lum * .5, np.where(skin, .28, .12))
    Image.fromarray((im * 255).astype(np.uint8)).save(OUT + "_D.png")
    mask = np.zeros((h, w, 4), np.uint8)
    mask[..., 0] = metal * 255
    mask[..., 3] = np.clip(smooth, 0, 1) * 255
    Image.fromarray(mask).save(OUT + "_M.png")
    o.data.materials.clear()
    ortak.finish([o], "Warrior", OUT)


if __name__ == "__main__":
    main()
