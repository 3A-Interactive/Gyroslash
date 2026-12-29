"""Dövüşçülerin iskeleti ve hareket aktarımı.

Quaternius'un CC0 animasyonları (UAL1.glb, UAL2.glb; bkz. Assets/Art/KAYNAKLAR.md) okunur, kemiklerin dinlenmeye göre
dönüşü olarak bizim iskelete geçer. Body.hold iki eli silaha oturtur, böylece silahın yolu klipten bağımsız çizilebilir.
Blender koordinatı: +Z yukarı, -Y ileri, +X düşmanın solu (oyuncunun ekranında sağ).
"""
import math
import os

import ortak
import bpy
from mathutils import Matrix, Quaternion, Vector

FPS = 30
S = 1.055                       # J ölçüsünden metreye: tepeliksiz 1.82 m

# ---------- İskelet: (baş, son, üst kemik) ----------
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
# Kaynak kemikler
U = {"Hips": "hips", "Spine": "spine.001", "Spine1": "spine.002", "Chest": "spine.003", "Neck": "neck", "Head": "head"}
for s, k in (("Left", "L"), ("Right", "R")):
    U.update({s + "Shoulder": "shoulder." + k, s + "UpperArm": "upper_arm." + k, s + "LowerArm": "forearm." + k, s + "Hand": "hand." + k,
              s + "UpperLeg": "thigh." + k, s + "LowerLeg": "shin." + k, s + "Foot": "foot." + k, s + "Toes": "toe." + k})
ALIGN = {"UpperArm": "LowerArm", "LowerArm": "Hand", "UpperLeg": "LowerLeg", "LowerLeg": "Foot"}


def skeleton(tip=.62):
    """tip: silahın ucu tutma noktasından kaç metre ileride."""
    rig = bpy.data.objects.new("Rig", bpy.data.armatures.new("Rig"))
    bpy.context.collection.objects.link(rig)
    ortak.activate([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    for n, (a, b, p) in J.items():
        e = eb.new(n)
        e.head, e.tail = Vector(a) * S, Vector(b) * S
        if p:
            e.parent = eb[p]
    for s in ("Left", "Right"):
        palm = grip_point(s)
        for n in ("WeaponMount",) if s == "Right" else ("ShieldMount",):
            e = eb.new(n)
            at = palm if s == "Right" else (Vector(J[s + "LowerArm"][1]) * S).lerp(palm, .1) + back_of_hand(s) * .075
            e.head, e.tail = at, at + Vector((0, 0, .05))
            e.parent = eb[s + "Hand"]
    e = eb.new("OffhandMount")
    e.head = grip_point("Left")
    e.tail = e.head + Vector((0, 0, .05))
    e.parent = eb["LeftHand"]
    e = eb.new("WeaponTip")
    e.head = grip_point("Right") + THUMB["Right"] * tip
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
    return Vector(J[s + "Fingers"][0]) * S - back * .032


# ---------- Hazır animasyonları okuma ----------

class Library:
    """Kaynak klipler: her kare için kemiklerin dinlenmeye göre dönüşü ve kalçanın yeri."""

    def __init__(self, folder):
        self.clips = {}
        for f in ("UAL1.glb", "UAL2.glb"):
            before, acts = set(bpy.data.objects), set(bpy.data.actions)
            bpy.ops.import_scene.gltf(filepath=os.path.join(folder, f))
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


def reflect(pose):
    """Pozun aynadaki hali: sağ el sol olur."""
    hip, rot = pose
    swap = {n: n.replace("Left", "Right") if "Left" in n else n.replace("Right", "Left") for n in rot}
    return Vector((-hip.x, hip.y, hip.z)), {n: Quaternion((rot[m].w, rot[m].x, -rot[m].y, -rot[m].z)) for n, m in swap.items()}


class Body:
    """Pozu kemik yerlerine çevirir ve elleri silaha oturtur."""

    def __init__(self, lib):
        self.align = {}
        for n in U:
            q = Quaternion()
            if n in lib.dirs:
                tail = J[side(n) + ALIGN[bare(n)]][0] if bare(n) in ALIGN else J[n][1]
                q = (Vector(tail) - Vector(J[n][0])).normalized().rotation_difference(lib.dirs[n])
            self.align[n] = q
        self.height = J["Hips"][0][2] * S / lib.hip.z
        self.at = {n: Vector(J[n][0]) * S for n in J}

    def solve(self, pose):
        """Kemiklerin dünya dönüşü (dinlenmeye göre) ve başlarının yeri."""
        hip, rot = pose
        turn_, place = {}, {}
        for n in J:
            if n not in U:
                continue
            turn_[n] = rot[n] @ self.align[n]
            p = J[n][2]
            place[n] = place[p] + turn_[p] @ (self.at[n] - self.at[p]) if p else self.at[n] + hip * self.height
        return turn_, place

    def reach(self, s):
        up, low = self.at[s + "LowerArm"] - self.at[s + "UpperArm"], self.at[s + "Hand"] - self.at[s + "LowerArm"]
        return up, low

    def arm(self, s, turn_, place, grip, axis, elbow):
        """Eli grip noktasına, başparmağı axis yönüne getiren üç kemiğin dönüşü. Yetişmezse None."""
        up, low = self.reach(s)
        a, b = up.length, low.length
        root = place[s + "UpperArm"]
        palm = grip_point(s) - self.at[s + "Hand"]
        lower = turn_["Chest"].copy()
        for _ in range(6):
            hand = (lower @ THUMB[s]).rotation_difference(axis) @ lower
            d = grip - hand @ palm - root
            far = d.length
            reachable = far < (a + b) * .995
            c = min(max(far, abs(a - b) + .02), (a + b) * .995)
            d = d.normalized()
            pole = elbow - d * elbow.dot(d)
            pole = pole.normalized() if pole.length > .01 else Vector((0, 0, -1))
            k = (a * a + c * c - b * b) / (2 * a * c)
            bend = d * k + pole * math.sqrt(max(0, 1 - k * k))
            joint = root + bend * a
            fore = (root + d * c - joint).normalized()
            chest = turn_["Chest"]
            upper = (chest @ up).rotation_difference(bend) @ chest
            lower = (upper @ low).rotation_difference(fore) @ upper
        return dict(zip((s + "UpperArm", s + "LowerArm", s + "Hand"), (upper, lower, hand))), reachable

    def hold(self, pose, grip, axis, left=None, k=1.0, kl=None):
        """Sağ el silahın tutma noktasında, sol el (varsa) sapın left metre ilerisinde.

        grip göğüs kemiğine göre, dünya ekseninde. k: 0 klibin kendi kolu, 1 silahın yolu. kl: sol el için ayrı pay."""
        kl = k if kl is None else kl
        if k <= 0 and kl <= 0:
            return pose
        turn_, place = self.solve(pose)
        axis = Vector(axis).normalized()
        g = place["Chest"] + Vector(grip)
        hands = {}
        for i in range(12):         # yetişmiyorsa silahı omza doğru çek
            hands, ok = self.arm("Right", turn_, place, g, axis, Vector((-.75, .15, -.7)))
            if ok:
                break
            g = g.lerp(place["RightUpperArm"], .06)
        share = {n: k for n in hands}
        if left is not None:
            for step in range(24):  # sol el sapın üstünde kayabilir
                shift = (step + 1) // 2 * .025 * (1 if step % 2 else -1)
                if left + shift < .12:
                    continue
                more, ok = self.arm("Left", turn_, place, g + axis * (left + shift), axis, Vector((.75, .15, -.7)))
                if ok:
                    break
            hands.update(more)
            share.update({n: kl for n in more})
        out = dict(pose[1])
        for n, q in hands.items():
            out[n] = out[n].slerp(q @ self.align[n].inverted(), share[n])
        return pose[0], out

    def point(self, pose, axis, k=1.0):
        """Yalnızca sağ bileği çevir: elde sarkan silah bu yöne uzansın."""
        turn_, _ = self.solve(pose)
        q = (turn_["RightHand"] @ THUMB["Right"]).rotation_difference(Vector(axis).normalized()) @ turn_["RightHand"]
        out = dict(pose[1])
        out["RightHand"] = out["RightHand"].slerp(q @ self.align["RightHand"].inverted(), k)
        return pose[0], out

    def tip(self, pose, length, s="Right"):
        turn_, place = self.solve(pose)
        h = s + "Hand"
        return place[h] + turn_[h] @ (grip_point(s) - self.at[h] + THUMB[s] * length)


def bake(rig, body, clips):
    rest = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
    parent = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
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
                    world[n] = delta[n] @ body.align[n] @ rest[n]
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
                    b.location = rest[n].inverted() @ (hip * body.height)
                    b.keyframe_insert("location", frame=start + i)
        table[name] = dict(first=start, last=start + count, loop=loop, **marks)
        start += count + 10
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.frame_start, scene.frame_end = 0, start
    return table


def grips(rig, table):
    """Bekleme duruşunun ilk karesinde ellerin yönü, Unity ekseninde: silah ve kalkan buna göre takılır."""
    bpy.context.scene.frame_set(table["Idle"]["first"])
    bpy.context.view_layer.update()

    def now(bone, v):
        b = rig.pose.bones[bone]
        d = b.matrix.to_quaternion() @ rig.data.bones[bone].matrix_local.to_quaternion().inverted() @ v
        return [-d.x, d.z, -d.y]                    # Unity: x düşmanın sağı, y yukarı, z ileri
    out = {}
    for s in ("Left", "Right"):
        along, thumb, back = hand_axes(s)
        out[s] = dict(up=now(s + "Hand", thumb), forward=now(s + "Hand", along), back=now(s + "Hand", back))
    return out
