"""Düşman animasyonları: anahtar pozlar elle yazılır, aradaki her kare bütün iskelet için çözülür.

Pozlar kemik açısı değil, hedef olarak verilir: kalça nerede, gövde ne kadar dönük, eller, ayaklar ve silah nereye bakıyor.
Ayak yere, el silaha kilitli kalsın diye kol ve bacak ters kinematikle çözülür. Kalça önden gider, göğüs ve kol onu
izler; vuruşun ağırlığı oradan gelir.

Karakter ekseni: x düşmanın solu (oyuncunun ekranında sağ), y ileri (oyuncuya), z yukarı. Metre ve derece.
"""
import math

import numpy as np

import ortak  # noqa: F401  (bpy önce)
import bpy
from mathutils import Matrix, Quaternion, Vector

FPS = 30


def W(v):
    """Karakter ekseninden Blender'a (ileri -Y)."""
    return Vector((v[0], -v[1], v[2]))


def frame(a, b):
    """a boyunca Y, b'ye yakın X olan dönüş."""
    y = Vector(a).normalized()
    x = Vector(b) - y * Vector(b).dot(y)
    if x.length < 1e-5:
        x = y.orthogonal()
    x.normalize()
    return Matrix((x, y, x.cross(y))).transposed()


def body_rot(yaw, pitch, roll):
    """yaw: düşmanın soluna dönüş, pitch: öne eğilme, roll: soluna yatma."""
    return Matrix.Rotation(math.radians(yaw), 3, "Z") @ Matrix.Rotation(math.radians(pitch), 3, "X") @ Matrix.Rotation(math.radians(roll), 3, "Y")


# Kanal: (varsayılan, öne alma süresi). Kalça vuruşta önce döner, silahın ucu en son gelir.
CHANNELS = {
    "hip": ((0.0, 0.0, -0.075), 0.05),
    "hip_rot": ((-14.0, 5.0, 0.0), 0.05),
    "chest": ((-8.0, 8.0, 0.0), 0.025),       # kalçaya göre değil, dünyaya göre
    "look": ((0.0, 0.0, 0.0), 0.03),
    "foot_l": ((0.150, 0.200, 0.0), 0.0),
    "foot_r": ((-0.170, -0.200, 0.0), 0.0),
    "foot_l_rot": ((6.0, 0.0), 0.0),            # yaw, burun aşağı
    "foot_r_rot": ((-48.0, 0.0), 0.0),
    "hand_r": ((-0.370, 0.235, 1.120), 0.0),
    "haft": ((-0.34, 0.34, 0.88), -0.02),
    "edge": ((0.35, 0.90, -0.25), -0.02),
    "hand_l": ((0.235, 0.330, 1.110), 0.0),
    "shield": ((0.22, 1.0, 0.05), 0.0),
    "shield_up": ((-0.10, 0.0, 1.0), 0.0),
    "elbow_r": ((-0.8, -0.35, -0.75), 0.0),
    "elbow_l": ((0.8, -0.30, -0.75), 0.0),
}


class Clip:
    def __init__(self, name, length, loop=False, **marks):
        self.name, self.length, self.loop, self.marks = name, length, loop, marks
        self.keys = {c: [] for c in CHANNELS}

    def key(self, t, **pose):
        """Verilmeyen kanal o anda anahtarlanmaz, akmaya devam eder."""
        for c, v in pose.items():
            self.keys[c].append((t, tuple(float(x) for x in v)))
        return self

    def rest(self, t, *skip, **over):
        """Bütün kanalları bekleme duruşuna getir."""
        return self.key(t, **{c: over.get(c, STANCE.get(c, d)) for c, (d, _) in CHANNELS.items() if c not in skip})

    def sample(self, t):
        out = {}
        for c, (default, lead) in CHANNELS.items():
            ks = self.keys[c]
            if not ks:
                out[c] = np.array(STANCE.get(c, default))
                continue
            ts = [k[0] for k in ks]
            u = t + lead
            if self.loop:
                u = u % self.length
            u = min(max(u, ts[0]), ts[-1])
            out[c] = hermite(ts, [np.array(k[1]) for k in ks], u, self.loop)
        return out


STANCE = {}


def hermite(ts, vs, u, loop):
    """Anahtarlardan yumuşak geçen eğri. Tepe noktasında durur, taşma yapmaz (monoton)."""
    n = len(ts)
    if n == 1:
        return vs[0]
    i = max(0, min(n - 2, int(np.searchsorted(ts, u, side="right")) - 1))
    h = ts[i + 1] - ts[i]
    s = (u - ts[i]) / h if h > 0 else 0

    def slope(k):
        if loop and k in (0, n - 1):
            a, b, ha, hb = vs[-2], vs[1], ts[-1] - ts[-2], ts[1] - ts[0]
            c = vs[0]
        elif k in (0, n - 1):
            return np.zeros_like(vs[0])
        else:
            a, b, c, ha, hb = vs[k - 1], vs[k + 1], vs[k], ts[k] - ts[k - 1], ts[k + 1] - ts[k]
        da, db = (c - a) / ha, (b - c) / hb
        with np.errstate(divide="ignore", invalid="ignore"):
            m = np.where(da * db > 0, (ha + hb) * 3 * da * db / np.where(da * db > 0, (2 * hb + ha) * db + (hb + 2 * ha) * da, 1), 0)
        return m
    m0, m1 = slope(i), slope(i + 1)
    s2, s3 = s * s, s * s * s
    return (2 * s3 - 3 * s2 + 1) * vs[i] + (s3 - 2 * s2 + s) * h * m0 + (-2 * s3 + 3 * s2) * vs[i + 1] + (s3 - s2) * h * m1


class Solver:
    """Hedeflerden bütün kemiklerin dönüşünü bulur."""

    def __init__(self, rig, grip_haft, grip_edge):
        """grip_*: dinlenme pozunda silahın sap ve ağız yönü (Blender ekseni)."""
        self.rig = rig
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.parent = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
        self.order = [b.name for b in rig.data.bones]
        self.grip = frame(grip_haft, grip_edge)
        h = {n: m.translation.copy() for n, m in self.rest.items()}
        self.head = h
        self.fore = {s: (h[s + "Hand"] - h[s + "LowerArm"]).normalized() for s in ("Left", "Right")}
        self.arm = {s: ((h[s + "LowerArm"] - h[s + "UpperArm"]).length, (h[s + "Hand"] - h[s + "LowerArm"]).length) for s in ("Left", "Right")}
        self.leg = {s: ((h[s + "LowerLeg"] - h[s + "UpperLeg"]).length, (h[s + "Foot"] - h[s + "LowerLeg"]).length) for s in ("Left", "Right")}

    def solve(self, p):
        """p: kanal değerleri. Kemik adı -> (basis dönüşü, basis konumu)."""
        pose, basis = {}, {}

        def place(name, delta, shift=None):
            """Kemiğin dinlenme dönüşünün üstüne dünya ekseninde delta."""
            parent = self.parent[name]
            base = pose[parent] @ self.rest[parent].inverted() @ self.rest[name] if parent else self.rest[name].copy()
            if shift is not None:
                base = Matrix.Translation(shift) @ base
            m = (delta @ self.rest[name].to_3x3()).to_4x4()
            m.translation = base.translation
            pose[name] = m
            local = (base.to_3x3().inverted() @ m.to_3x3()).to_quaternion()
            loc = self.rest[name].to_3x3().inverted() @ shift if shift is not None else Vector((0, 0, 0))
            basis[name] = (local, loc)
            return m

        def at(name):      # kemiğin başı, daha yerleşmeden
            parent = self.parent[name]
            return (pose[parent] @ self.rest[parent].inverted() @ self.rest[name]).translation

        hips, chest = body_rot(*p["hip_rot"]), body_rot(*p["chest"])
        look = body_rot(*p["look"])
        place("Hips", hips, W(p["hip"]))
        qh, qc, ql = hips.to_quaternion(), chest.to_quaternion(), look.to_quaternion()
        place("Spine", qh.slerp(qc, 0.5).to_matrix())
        place("Chest", chest)
        place("Neck", qc.slerp(ql, 0.55).to_matrix())
        place("Head", ql.to_matrix())

        for side, s in (("Left", 1), ("Right", -1)):
            target = W(p["hand_l"] if s > 0 else p["hand_r"])
            # Köprücük: omuz ele doğru uzanır.
            c0 = at(side + "Shoulder")
            now = chest @ (self.head[side + "UpperArm"] - self.head[side + "Shoulder"])
            want = target - c0
            swing = now.rotation_difference(want)
            place(side + "Shoulder", Quaternion().slerp(swing, 0.24).to_matrix() @ chest)
            a = at(side + "UpperArm")
            elbow, hand, bend = two_bone(a, target, *self.arm[side], chest @ W(p["elbow_l"] if s > 0 else p["elbow_r"]))
            rest_dir = {"up": self.head[side + "LowerArm"] - self.head[side + "UpperArm"], "lo": self.head[side + "Hand"] - self.head[side + "LowerArm"]}
            back = Vector((0, 1, 0))
            place(side + "UpperArm", frame(elbow - a, bend) @ frame(rest_dir["up"], back).transposed())
            lower = frame(hand - elbow, bend) @ frame(rest_dir["lo"], back).transposed()
            if s > 0:
                normal, up = W(p["shield"]).normalized(), W(p["shield_up"])
                bar = normal.cross(up)          # avuç aşağı: başparmak gövdeye bakar
                fist = self.fist(side)
                hold = frame(normal, bar) @ frame(self.fore[side], fist).transposed()
            else:
                hold = frame(W(p["haft"]), W(p["edge"])) @ self.grip.transposed()
            hold = limit(lower, hold, 78)
            place(side + "LowerArm", twist_share(lower, hold, (hand - elbow).normalized(), 0.55))
            place(side + "Hand", hold)

            foot = p["foot_l"] if s > 0 else p["foot_r"]
            yaw, down = p["foot_l_rot"] if s > 0 else p["foot_r_rot"]
            rot = body_rot(yaw, down, 0)
            rest_ankle = self.head[side + "Foot"]
            # Burun aşağı dönünce topuk kalkar: ayak parmak ucunda dönsün.
            ball = Vector((0, -0.125, -0.075))
            ankle = Vector((foot[0], -foot[1], rest_ankle.z + foot[2])) + body_rot(yaw, 0, 0) @ ball - rot @ ball
            a = at(side + "UpperLeg")
            hint = body_rot(yaw * 0.8, 0, 0) @ Vector((0.10 * s, -1, 0.1)) + hips @ Vector((0, -0.5, 0))
            knee, ankle, bend = two_bone(a, ankle, *self.leg[side], hint)
            front = Vector((0, -1, 0))
            place(side + "UpperLeg", frame(knee - a, bend) @ frame(self.head[side + "LowerLeg"] - self.head[side + "UpperLeg"], front).transposed())
            place(side + "LowerLeg", frame(ankle - knee, bend) @ frame(rest_ankle - self.head[side + "LowerLeg"], front).transposed())
            place(side + "Foot", rot)
            place(side + "Toes", body_rot(yaw, min(0, down) if down < 0 else down * 0.15, 0))
        return basis, pose

    def fist(self, side):
        """Yumruğun kavradığı eksen, dinlenme pozunda: avuç içi aşağı bakan yatay tutamak."""
        f = self.fore[side]
        x = Vector((0, -1, 0))
        return (x - f * f.dot(x)).normalized()


def two_bone(a, target, upper, lower, hint):
    to = target - a
    dist = min(max(to.length, 0.12), (upper + lower) * 0.995)
    d = to.normalized()
    k = (upper * upper - lower * lower + dist * dist) / (2 * dist)
    h = math.sqrt(max(0, upper * upper - k * k))
    bend = hint - d * hint.dot(d)
    bend = bend.normalized() if bend.length > 1e-4 else d.orthogonal()
    return a + d * k + bend * h, a + d * dist, bend


def limit(base, want, degrees):
    """Bilek bu kadardan fazla kırılmasın. Ön kol ekseni etrafında dönüş sayılmaz, onu ön kol paylaşır."""
    q = (base.transposed() @ want).to_quaternion()
    angle = abs(q.angle if q.angle <= math.pi else 2 * math.pi - q.angle)
    if angle <= math.radians(degrees * 1.6):
        return want
    return base @ Quaternion().slerp(q, math.radians(degrees * 1.6) / angle).to_matrix()


def twist_share(base, hold, axis, share):
    q = (hold @ base.transposed()).to_quaternion()
    along = Vector((q.x, q.y, q.z)).dot(axis)
    angle = 2 * math.atan2(along, q.w)
    if angle > math.pi:
        angle -= 2 * math.pi
    if angle < -math.pi:
        angle += 2 * math.pi
    return Quaternion(axis, angle * share).to_matrix() @ base


def bake(rig, solver, clips):
    """Klipleri tek zaman çizgisine arka arkaya yazar. Ad -> (ilk kare, son kare, döngü, işaretler)."""
    action = bpy.data.actions.new("Hareketler")
    rig.animation_data_create()
    rig.animation_data.action = action
    table, start = {}, 0
    last = {}
    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"
    for clip in clips:
        count = round(clip.length * FPS)
        for i in range(count + 1):
            basis, _ = solver.solve(clip.sample(i / FPS))
            for name, (q, loc) in basis.items():
                if name in last and last[name].dot(q) < 0:
                    q.negate()
                last[name] = q.copy()
                b = rig.pose.bones[name]
                b.rotation_quaternion = q
                b.keyframe_insert("rotation_quaternion", frame=start + i)
                if name == "Hips":
                    b.location = loc
                    b.keyframe_insert("location", frame=start + i)
        table[clip.name] = dict(first=start, last=start + count, loop=clip.loop, **clip.marks)
        start += count + 10
    return table


# ---------- Hareketler: baltalı, kalkanlı ----------

SIDES = (0, 35, 90, 145, 180, 215, 270, 325)     # oyuncunun ekranında darbenin geldiği taraf


def axe_and_shield():
    clips = []
    st = STANCE
    st.clear()

    def add(vec, *d):
        return tuple(a + b for a, b in zip(vec, d))
    d = {c: v for c, (v, _) in CHANNELS.items()}

    # Bekleme: nefes, ağırlık bir bacaktan ötekine, balta elde tartılır.
    L = 2.6
    c = Clip("Idle", L, True)
    for t, x, z, a in ((0, 0.018, 0.0, 0.0), (L * 0.25, 0.0, -0.016, 1.0), (L * 0.5, -0.022, 0.0, 0.0), (L * 0.75, 0.0, -0.016, -1.0), (L, 0.018, 0.0, 0.0)):
        c.key(t, hip=add(d["hip"], x, 0.010 * a, z), hip_rot=add(d["hip_rot"], 3.0 * a, 0, x * 90), chest=add(d["chest"], 4 * a, z * 160 + 1, -x * 70),
              hand_r=add(d["hand_r"], x * 0.6, 0.020 * a, z * 1.3 + 0.012 * a), haft=add(d["haft"], 0.05 * a, 0.10 * a, -0.04 * a),
              hand_l=add(d["hand_l"], x * 0.7, -0.012 * a, z * 1.5), look=(0, 0, -x * 40),
              foot_l=d["foot_l"], foot_r=d["foot_r"], foot_l_rot=d["foot_l_rot"], foot_r_rot=d["foot_r_rot"], edge=d["edge"], shield=d["shield"])
    clips.append(c)

    # Yürüyüş: gardı bozmadan üstüne gelir. Omuz ile kalça ters döner.
    L = 1.0
    c = Clip("Walk", L, True, speed=1.15)
    for k in range(9):
        t = L * k / 8
        a = 2 * math.pi * k / 8
        step = 0.29
        c.key(t, hip=(0.022 * math.sin(a), 0.03, -0.070 - 0.022 * math.cos(2 * a)), hip_rot=(-6 + 9 * math.cos(a), 6, 3 * math.sin(a)),
              chest=(-6 - 8 * math.cos(a), 9 + 1.5 * math.cos(2 * a), -2 * math.sin(a)),
              hand_r=(-0.34, 0.20 + 0.07 * math.cos(a), 1.06 + 0.02 * math.cos(2 * a)), hand_l=(0.20, 0.36 - 0.03 * math.cos(a), 1.16 + 0.015 * math.cos(2 * a)),
              haft=(-0.30, 0.34 + 0.12 * math.cos(a), 0.88), look=(0, 0, 0))
        for foot, rot, ph, x, yaw in (("foot_l", "foot_l_rot", 0, 0.115, 4), ("foot_r", "foot_r_rot", math.pi, -0.115, -14)):
            b = a + ph
            up = max(0.0, -math.sin(b))        # öne giderken havada
            c.key(t, **{foot: (x, 0.02 + step * math.cos(b), 0.105 * up ** 1.2), rot: (yaw, 34 * max(0, -math.sin(b + 0.9)) - 16 * max(0, math.cos(b)) ** 3)})
    clips.append(c)

    clips += [axe_strike(side, d, add) for side in SIDES]
    clips += defence(d, add)
    clips += hurt(d, add)
    return clips


def axe_strike(side, d, add):
    """Geril, bekle, adım atıp bütün gövdeyle indir, silahın ağırlığıyla savrul, toparlan."""
    a = math.radians(side)
    s, v = math.cos(a), math.sin(a)
    if abs(s) < 0.01:
        s = 0.0
    up, low = max(0, v), max(0, -v)
    c = Clip(f"Strike_{side}", 2.05, raised=0.46, release=0.84, contact=1.06)
    c.rest(0)
    if s > 0.05:         # soldan sağa, ters elden: kol göğsün önünden karşı omza çekilir
        hand = (0.215, 0.255, 1.44 + 0.30 * up - 0.42 * low)
        haft = (0.55, -0.55, 0.62 - 1.0 * low)
        yaw, hyaw, elbow = 52, 24, (-0.45, 0.9, 0.15)
    elif s < -0.05:      # açık taraftan: kol geriye açılır, göğüs gerilir
        hand = (-0.575, -0.105, 1.50 + 0.30 * up - 0.52 * low)
        haft = (-0.25, -0.62, 0.74 - 1.1 * low)
        yaw, hyaw, elbow = -58, -34, (-0.9, -0.5, -0.25)
    elif v > 0:          # tepeden
        hand = (-0.235, -0.030, 1.985)
        haft = (0.10, -0.86, 0.36)
        yaw, hyaw, elbow = -24, -22, (-0.9, 0.35, 0.1)
    else:                # alttan
        hand = (-0.42, -0.27, 0.86)
        haft = (-0.15, -0.75, -0.55)
        yaw, hyaw, elbow = -44, -30, (-0.8, -0.8, 0.0)
    travel = Vector((-s, 0.25, -v))
    crouch = -0.095 - 0.10 * low
    # Kalkış
    c.key(0.13, hip=add(d["hip"], 0, 0.035, -0.030), hand_r=add(d["hand_r"], 0.02 * s, 0.05, -0.05), chest=add(d["chest"], -yaw * 0.12, 5, 0))   # ters yöne küçük hazırlık
    for t, k in ((0.46, 1.0), (0.84, 1.12)):
        c.key(t, hip=(-0.050, -0.115 * k, crouch - 0.018 * (k - 1) * 8), hip_rot=(hyaw * k, -3 * up + 9 * low, -5),
              chest=(yaw * k, (-13 * up - 2 + 20 * low) * k, -7 * s), look=(0, 3, 4 * s),
              hand_r=add(hand, 0.03 * s * (k - 1) * 8, -0.035 * (k - 1) * 8, 0.02 * v * (k - 1) * 8), haft=haft, edge=tuple(-x for x in (travel.x, -travel.y, travel.z)), elbow_r=elbow,
              hand_l=(0.300, 0.400, 1.03) if s > 0.05 else (0.265, 0.430, 1.17), shield=(0.42 if s > 0.05 else 0.22, 1, 0.10))
    c.key(0.46, foot_l=(0.150, 0.215, 0.0), foot_r=(-0.180, -0.230, 0), foot_l_rot=(4, 0), foot_r_rot=(-52, 0))
    # Adım: ön ayak kalkar, vuruşla birlikte basar
    c.key(0.84, foot_l=(0.150, 0.215, 0.0), foot_l_rot=(4, 0), foot_r=(-0.180, -0.230, 0), foot_r_rot=(-52, 0))
    c.key(0.94, foot_l=(0.140, 0.340, 0.095), foot_l_rot=(2, -14))
    c.key(1.03, foot_l=(0.125, 0.450, 0.0), foot_l_rot=(0, 0), foot_r_rot=(-34, 24))
    # Savuruş
    mid = Vector(hand).lerp(Vector((0.02, 0.60, 1.42)), 0.55) + Vector((0.16 * s, 0.06, 0.10 * v))
    c.key(0.965, hand_r=mid, haft=(0.62 * s, 0.30, 0.62 * v + 0.25), edge=travel, elbow_r=(-0.8, 0.1, -0.5),
          hand_l=(0.300, 0.270, 1.200), shield=(0.45, 1, 0.0))
    c.key(1.06, hip=(0.02, 0.150, -0.130), hip_rot=(-hyaw * 0.55, 13, 3), chest=(-yaw * 0.42, 17 + 7 * up - 12 * low, 5 * s), look=(0, -4, 0),
          hand_r=(-0.05 + 0.05 * s, 0.660, 1.395 + 0.05 * v), haft=(0.16 * s, 0.98, 0.16 + 0.16 * v), edge=travel, elbow_r=(-0.8, 0.1, -0.6),
          hand_l=(0.400, 0.080, 1.130), shield=(0.75, 0.8, 0.0))
    # Ağırlık silahı götürür
    end = (-0.42 * s - 0.10 * (abs(s) < 0.05), 0.36, 1.20 - 0.38 * v)
    if s < -0.05:
        end = (0.20, 0.40, 1.17 - 0.36 * v)
    c.key(1.20, hip=(0.03, 0.175, -0.165 + 0.03 * low), hip_rot=(-hyaw * 0.95, 17 - 10 * low, 5), chest=(-yaw * 0.80, 25 + 8 * up - 30 * low, 9 * s), look=(0, -8, 0),
          hand_r=end, haft=(-0.86 * s, 0.45, -0.75 * v - 0.05), edge=(-0.4 * s, -0.7, -0.5 * v), elbow_r=(-0.8, -0.1, -0.5),
          hand_l=(0.430, -0.010, 1.120), shield=(0.85, 0.6, 0.0))
    c.key(1.38, hip=(0.02, 0.160, -0.160), hip_rot=(-hyaw * 0.90, 16 - 8 * low, 4), chest=(-yaw * 0.76, 25 + 6 * up - 26 * low, 8 * s),
          hand_r=add(end, -0.03 * s, -0.04, -0.03 * v), hand_l=(0.400, 0.060, 1.120))
    # Toparlan: ön ayak geri gelir
    c.key(1.38, foot_l=(0.125, 0.450, 0.0), foot_l_rot=(0, 0), foot_r=(-0.180, -0.230, 0), foot_r_rot=(-34, 20))
    c.key(1.58, foot_l=(0.140, 0.320, 0.050), foot_l_rot=(3, 6))
    c.rest(2.05)
    c.key(1.74, foot_l=d["foot_l"], foot_l_rot=d["foot_l_rot"], foot_r=d["foot_r"], foot_r_rot=d["foot_r_rot"])
    return c


def defence(d, add):
    out = []
    # x: kalkanın gittiği yer, düşmanın kendi solu +
    for name, x, z, yaw, n in (("GuardLeft", 0.330, 1.36, 14, (0.35, 1, 0.05)), ("GuardRight", -0.100, 1.36, -26, (-0.38, 1, 0.05)), ("GuardUp", 0.060, 1.640, -8, (0.0, 0.85, 0.62))):
        c = Clip(name, 0.70)
        c.rest(0)
        high = 1 if name == "GuardUp" else 0
        for t, k in ((0.09, 1.0), (0.22, 0.94), (0.70, 0.98)):
            c.key(t, hip=(0.025 * (1 if x > 0.1 else -1), -0.045, -0.150 - 0.02 * high), hip_rot=(yaw * 0.6 - 10, 8, 0), chest=(yaw * k, 13 - 8 * high, 0), look=(0, 6, 0),
                  hand_l=(x, 0.455 * k, z), shield=n, hand_r=(-0.42, 0.02, 1.02), haft=(-0.15, 0.50, 0.85))
        out.append(c)
    c = Clip("Dodge", 0.55)
    c.rest(0)
    c.key(0.14, hip=(0.0, -0.10, -0.185), hip_rot=(-22, -4, 0), chest=(-26, -16, 0), look=(0, 4, 0), hand_l=(0.17, 0.38, 1.24), hand_r=(-0.46, -0.02, 1.10),
          foot_l=(0.150, 0.10, 0.06), foot_l_rot=(6, -10))
    c.key(0.26, foot_l=(0.150, 0.08, 0.0), foot_l_rot=(6, 0))
    c.rest(0.55)
    out.append(c)
    return out


def hurt(d, add):
    out = []
    # Dengesi bozuldu: geri sendeler, kolları açılır, başı düşer, sonra toparlanır.
    c = Clip("Stagger", 1.5)
    c.rest(0)
    c.key(0.10, hip=(-0.02, -0.10, -0.060), hip_rot=(-24, -10, 0), chest=(-34, -24, 6), look=(-12, -22, 8), hand_r=(-0.66, 0.10, 1.40), haft=(-0.65, 0.15, 0.75), hand_l=(0.62, 0.16, 1.28), shield=(0.9, 0.55, 0.15), elbow_l=(0.6, -0.8, -0.3),
          foot_r=(-0.200, -0.300, 0.05), foot_r_rot=(-54, 14))
    c.key(0.24, foot_r=(-0.215, -0.360, 0.0), foot_r_rot=(-58, 0), foot_l=d["foot_l"], foot_l_rot=(6, -8))
    c.key(0.38, hip=(-0.05, -0.080, -0.150), hip_rot=(-18, 6, -4), chest=(-14, 22, -10), look=(10, 26, -12), hand_r=(-0.60, 0.16, 0.92), haft=(-0.35, 0.60, -0.55), hand_l=(0.55, 0.12, 0.98), shield=(0.95, 0.35, -0.1), foot_l_rot=(6, 0))
    c.key(0.72, hip=(0.02, -0.060, -0.165), hip_rot=(-10, 9, 5), chest=(-2, 27, 10), look=(-8, 28, 12), hand_r=(-0.52, 0.22, 0.86), haft=(-0.25, 0.70, -0.60), hand_l=(0.50, 0.16, 0.94), shield=(0.9, 0.45, -0.1))
    c.key(1.05, hip=(-0.02, -0.040, -0.140), hip_rot=(-14, 7, -2), chest=(-10, 20, -5), look=(4, 14, -5), hand_r=(-0.48, 0.24, 0.92), haft=(-0.15, 0.75, -0.10), hand_l=(0.42, 0.24, 1.00), shield=(0.6, 0.8, 0),
          foot_r=(-0.215, -0.360, 0), foot_r_rot=(-58, 0))
    c.key(1.24, foot_r=(-0.190, -0.270, 0.05), foot_r_rot=(-52, 10))
    c.rest(1.5)
    out.append(c)

    # Diz üstünde: kılıç yemeyi bekleyen, baltasına yaslanmış yenik adam. Döngü.
    L = 2.2
    c = Clip("Daze", L, True)
    for t, a in ((0, 0), (L * 0.25, 1), (L * 0.5, 0), (L * 0.75, -1), (L, 0)):
        c.key(t, hip=(0.02 + 0.012 * a, -0.02, -0.400 - 0.010 * abs(a)), hip_rot=(-12, 10, 3 * a), chest=(-8 + 4 * a, 17 + 3 * abs(a), 6 * a), look=(7 * a, 16 + 4 * abs(a), 8 * a),
              hand_r=(-0.46, 0.250, 0.68), haft=(-0.12, 0.35, -0.93), edge=(-0.3, 0.9, 0.3), elbow_r=(-0.9, -0.5, -0.1),
              hand_l=(0.47 + 0.01 * a, 0.18, 0.80 + 0.012 * a), shield=(0.92, 0.42, 0.05), elbow_l=(0.8, -0.6, -0.4),
              foot_l=(0.170, 0.300, 0), foot_l_rot=(8, 0), foot_r=(-0.150, -0.330, 0.02), foot_r_rot=(-14, 62))
    out.append(c)

    # Yığılma: dizleri boşalır, dizüstü kalır, yüzüstü yana devrilir.
    c = Clip("KnockOut", 1.5)
    c.rest(0)
    c.key(0.14, hip=(0.0, -0.09, -0.10), hip_rot=(-16, -12, 0), chest=(-22, -26, 5), look=(-10, -26, 10), hand_r=(-0.62, 0.02, 1.30), haft=(-0.6, 0.0, 0.8), hand_l=(0.60, 0.08, 1.20), shield=(0.95, 0.3, 0.1))
    c.key(0.50, hip=(0.0, 0.02, -0.440), hip_rot=(-10, 6, 0), chest=(-6, 14, -6), look=(6, 30, -10), hand_r=(-0.50, 0.20, 0.74), haft=(-0.4, 0.7, -0.4), hand_l=(0.50, 0.18, 0.72), shield=(0.95, 0.3, 0),
          foot_l=(0.165, -0.10, 0.02), foot_l_rot=(8, 62), foot_r=(-0.165, -0.330, 0.02), foot_r_rot=(-16, 62))
    c.key(0.72, hip=(0.01, 0.03, -0.455), hip_rot=(-8, 10, 4), chest=(-4, 24, 8), look=(4, 38, 12), hand_r=(-0.48, 0.24, 0.66), hand_l=(0.48, 0.22, 0.66))
    c.key(1.10, hip=(0.08, 0.02, -0.800), hip_rot=(-4, 74, 24), chest=(0, 82, 30), look=(24, 84, 26), hand_r=(-0.42, 0.62, 0.16), haft=(-0.7, 0.7, 0.02), edge=(0.7, 0.7, 0), elbow_r=(-0.9, 0, 0.3), hand_l=(0.52, 0.46, 0.18), shield=(0.3, 0.2, 1), elbow_l=(0.9, 0, 0.3),
          foot_l=(0.165, -0.42, 0.03), foot_l_rot=(10, 72), foot_r=(-0.150, -0.56, 0.03), foot_r_rot=(-16, 72))
    c.key(1.24, hip=(0.08, 0.02, -0.785), chest=(0, 80, 30), look=(24, 80, 26))
    c.key(1.50, hip=(0.08, 0.02, -0.800), hip_rot=(-4, 76, 24), chest=(0, 84, 30), look=(24, 86, 26), hand_r=(-0.42, 0.62, 0.15), hand_l=(0.52, 0.46, 0.17), foot_l=(0.165, -0.42, 0.03), foot_l_rot=(10, 72), foot_r=(-0.150, -0.56, 0.03), foot_r_rot=(-16, 72))
    out.append(c)
    return out
