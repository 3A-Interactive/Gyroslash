"""Düşmanı üretir: humanoid iskelet, üç zırh seviyesi, balta (dışarıdan model yok).

    pip install bpy numpy scikit-image pillow
    python Tools/modeller/savasci.py [önizleme klasörü]

Gövde uzaklık alanından (SDF) çıkar: kaslar yumuşak birleşir, sonra az üçgene indirilir. Zırh aynı alanın dışına
giydirildiği için gövdeye tam oturur. Oyunun aradığı adlar:
  - A1_/A2_/A3_ ile başlayanlar: Savaşçı / Zırhlı Gladyatör / Şampiyon (EnemyCombatTelegraph.ApplyArmorTier)
  - Beard: miğferi kapalı olan A2'de gizlenir
  - Kemik adları Unity'nin Humanoid eşlemesiyle aynı; poz verilen kemikler EnemyVisual ve EnemyStance'te
"""
import json
import math
import os
import sys

import numpy as np

import ortak   # önce: bpy yüklenmeden mathutils bulunmaz
import hareket
from ortak import Parts
import bpy
from mathutils import Matrix, Quaternion, Vector
from skimage import measure

PREVIEW = sys.argv[1] if len(sys.argv) > 1 else None
SAMPLES = int(os.environ.get("ORNEK", 24))   # hızlı deneme: ORNEK=2, dokuyu yeniden pişirme: ORNEK=0

# ---------- İskelet (sol taraf; sağ taraf x'in tersi) ----------
ARM = Vector((math.cos(math.radians(50)), 0, -math.sin(math.radians(50))))   # kollar 50 derece aşağıda
FORE = (ARM + Vector((0, -0.12, 0))).normalized()
SHOULDER = Vector((0.222, 0.020, 1.462))
ELBOW = SHOULDER + ARM * 0.290
WRIST = ELBOW + FORE * 0.262
HIP, KNEE, ANKLE, TOE = Vector((0.100, 0.010, 0.950)), Vector((0.118, -0.004, 0.520)), Vector((0.128, 0.026, 0.095)), Vector((0.142, -0.110, 0.030))
HAFT = Vector((0, -1, 0))                    # yumruğun kavradığı eksen: ileri
HAFT = (HAFT - FORE * HAFT.dot(FORE)).normalized()


def mirror(v):
    return Vector((-v.x, v.y, v.z))


def skeleton():
    data = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", data)
    bpy.context.collection.objects.link(rig)
    ortak.activate([rig])
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None):
        b = data.edit_bones.new(name)
        b.head, b.tail = head, tail
        b.roll = 0
        if parent:
            b.parent = data.edit_bones[parent]
    bone("Hips", (0, 0.010, 0.990), (0, 0.010, 1.090))
    bone("Spine", (0, 0.010, 1.090), (0, 0.020, 1.240), "Hips")
    bone("Chest", (0, 0.020, 1.240), (0, 0.025, 1.500), "Spine")
    bone("Neck", (0, 0.025, 1.500), (0, 0.005, 1.600), "Chest")
    bone("Head", (0, 0.005, 1.600), (0, 0.005, 1.820), "Neck")
    for side, f in (("Left", lambda v: v), ("Right", mirror)):
        bone(side + "Shoulder", f(Vector((0.050, 0.02, 1.462))), f(SHOULDER), "Chest")
        bone(side + "UpperArm", f(SHOULDER), f(ELBOW), side + "Shoulder")
        bone(side + "LowerArm", f(ELBOW), f(WRIST), side + "UpperArm")
        bone(side + "Hand", f(WRIST), f(WRIST + FORE * 0.10), side + "LowerArm")
        bone(side + "UpperLeg", f(HIP), f(KNEE), "Hips")
        bone(side + "LowerLeg", f(KNEE), f(ANKLE), side + "UpperLeg")
        bone(side + "Foot", f(ANKLE), f(TOE), side + "LowerLeg")
        bone(side + "Toes", f(TOE), f(TOE + Vector((0.004, -0.070, 0))), side + "Foot")
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


# ---------- Uzaklık alanı ----------

def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def ell(p, c, r, rot=None):
    q = p - np.array(c, dtype=np.float32)
    if rot is not None:
        q = q @ np.array(rot.to_3x3(), dtype=np.float32)
    r = np.array(r, dtype=np.float32)
    k0 = np.linalg.norm(q / r, axis=-1)
    k1 = np.linalg.norm(q / (r * r), axis=-1) + 1e-9
    return k0 * (k0 - 1) / k1


def cone(p, a, b, ra, rb):
    a, b = np.array(a, dtype=np.float32), np.array(b, dtype=np.float32)
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - (a + t[..., None] * ab), axis=-1) - (ra + (rb - ra) * t)


def box(p, c, h, r=0.0):
    q = np.abs(p - np.array(c, dtype=np.float32)) - (np.array(h, dtype=np.float32) - r)
    return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - r


def sym(p):
    q = p.copy()
    q[..., 0] = np.abs(q[..., 0])
    return q


def torso(p):
    q = sym(p)
    d = ell(q, (0, 0.022, 1.345), (0.200, 0.130, 0.185))                       # göğüs kafesi
    d = smin(d, ell(q, (0, 0.012, 1.120), (0.140, 0.100, 0.170)), 0.06)        # karın
    d = smin(d, ell(q, (0, 0.014, 0.980), (0.160, 0.116, 0.110)), 0.06)        # kalça
    d = smin(d, ell(q, (0.092, -0.066, 1.385), (0.100, 0.056, 0.070)), 0.022)  # göğüs kası
    d = smin(d, ell(q, (0.105, 0.060, 1.345), (0.100, 0.078, 0.145)), 0.05)    # sırt
    return smin(d, cone(q, (0.02, 0.035, 1.560), (0.180, 0.025, 1.485), 0.058, 0.056), 0.05)  # trapez


def arm(p):
    q = sym(p)
    s, e, w = SHOULDER, ELBOW, WRIST
    up, fo = ARM.to_track_quat("Z", "Y").to_matrix(), FORE.to_track_quat("Z", "Y").to_matrix()
    d = ell(q, s + Vector((0.012, 0, 0.002)), (0.084, 0.084, 0.088))
    d = smin(d, cone(q, s, e, 0.062, 0.048), 0.03)
    d = smin(d, ell(q, s.lerp(e, 0.54) + Vector((0, -0.024, 0)), (0.053, 0.046, 0.084), up), 0.018)
    d = smin(d, ell(q, s.lerp(e, 0.50) + Vector((0.004, 0.028, 0)), (0.050, 0.044, 0.094), up), 0.018)
    d = smin(d, cone(q, e, w, 0.050, 0.036), 0.02)
    return smin(d, ell(q, e.lerp(w, 0.28), (0.060, 0.054, 0.086), fo), 0.02)


def leg(p):
    q = sym(p)
    d = cone(q, HIP + Vector((0, 0, -0.02)), KNEE, 0.092, 0.056)
    d = smin(d, ell(q, HIP.lerp(KNEE, 0.45) + Vector((0.004, -0.026, 0)), (0.074, 0.066, 0.150)), 0.03)
    d = smin(d, ell(q, KNEE + Vector((0, -0.020, 0.004)), (0.046, 0.044, 0.052)), 0.02)
    d = smin(d, cone(q, KNEE, ANKLE, 0.052, 0.038), 0.02)
    d = smin(d, ell(q, KNEE.lerp(ANKLE, 0.32) + Vector((0, 0.030, 0)), (0.054, 0.050, 0.110)), 0.03)
    return d


def boot(p):
    q = sym(p)
    d = cone(q, KNEE.lerp(ANKLE, 0.45), ANKLE, 0.060, 0.048)
    d = smin(d, cone(q, ANKLE + Vector((0, 0.020, -0.045)), TOE + Vector((0, 0, 0.012)), 0.048, 0.044), 0.03)
    d = smin(d, ell(q, TOE + Vector((0.002, -0.022, 0.004)), (0.050, 0.060, 0.038)), 0.02)
    return smax(d, -q[..., 2] + 0.004, 0.006)


def neck(p):
    q = sym(p)
    d = cone(q, (0, 0.035, 1.470), (0, 0.014, 1.640), 0.070, 0.060)
    return smin(d, cone(q, (0.030, -0.040, 1.500), (0.058, 0.020, 1.640), 0.018, 0.018), 0.02)


def skull(p):
    """Yüz: elmacık, kaş kemiği, burun, çene. Merkez z 1.69."""
    q = sym(p)
    d = ell(q, (0, 0.016, 1.728), (0.080, 0.100, 0.090))
    d = smin(d, box(q, (0, -0.022, 1.668), (0.062, 0.062, 0.068), 0.040), 0.035)
    d = smin(d, ell(q, (0, -0.052, 1.606), (0.040, 0.034, 0.026)), 0.022)           # çene ucu
    d = smin(d, cone(q, (0.062, 0.010, 1.650), (0.030, -0.056, 1.608), 0.018, 0.016), 0.02)   # çene hattı
    d = smin(d, ell(q, (0.050, -0.058, 1.672), (0.024, 0.022, 0.016)), 0.018)       # elmacık
    d = smax(d, -ell(q, (0.032, -0.104, 1.697), (0.022, 0.022, 0.014)), 0.012)      # göz çukuru
    d = smin(d, cone(q, (0.008, -0.087, 1.717), (0.052, -0.070, 1.722), 0.010, 0.009), 0.008)  # kaş kemiği
    d = smin(d, cone(q, (0, -0.088, 1.706), (0, -0.112, 1.664), 0.0085, 0.0125), 0.008)        # burun
    d = smin(d, ell(q, (0.011, -0.098, 1.660), (0.0095, 0.012, 0.0085)), 0.006)
    d = smin(d, ell(q, (0, -0.082, 1.637), (0.023, 0.013, 0.0062)), 0.005)          # dudaklar
    d = smin(d, ell(q, (0, -0.080, 1.627), (0.019, 0.013, 0.0065)), 0.004)
    d = smin(d, ell(q, (0.083, 0.012, 1.685), (0.010, 0.020, 0.032)), 0.008)        # kulak
    return d


def head(p):
    return smin(skull(p), neck(p), 0.02)


def surface(name, field, lo, hi, step, target, paint, side=0):
    """Alanın sıfır yüzeyini çıkarır, target üçgene indirir, her yüzü paint(merkez, normal) ile boyar."""
    axes = [np.arange(a, b + step, step, dtype=np.float32) for a, b in zip(lo, hi)]
    if abs(lo[0] + hi[0]) < 1e-6:            # simetrik: x ekseni sıfıra göre dizilsin
        half = np.arange(step / 2, hi[0] + step, step, dtype=np.float32)
        axes[0] = np.concatenate([-half[::-1], half])
    grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
    v, f, _, _ = measure.marching_cubes(field(grid), 0, spacing=(step, step, step))
    v += [a[0] for a in axes]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(v.tolist(), [], f[:, ::-1].tolist())
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    mod = obj.modifiers.new("Azalt", "DECIMATE")
    mod.ratio = min(1, target / len(f))
    mod.use_symmetry = abs(lo[0] + hi[0]) < 1e-6
    mod.symmetry_axis = "X"
    ortak.activate([obj])
    bpy.ops.object.modifier_apply(modifier=mod.name)
    ortak.fix_normals(obj)
    ortak.field_normals(obj, field)
    mesh = obj.data
    names = [paint(q.center, q.normal) if callable(paint) else paint for q in mesh.polygons]
    order = sorted(set(names))
    for n in order:
        mesh.materials.append(ortak.material(n))
    mesh.polygons.foreach_set("material_index", [order.index(n) for n in names])
    return obj


def shell(field, thickness, *cuts):
    """Yüzeyin dışına giyilen kabuk. cuts: p -> değer, negatif olan yer kalır."""
    def f(p):
        d = field(p) - (thickness(p) if callable(thickness) else thickness)
        for c in cuts:
            d = smax(d, c(p), 0.003)
        return d
    return f


def edging(field, thickness, width, *cuts):
    """Kabuğun kesik kenarını dolanan şerit: her kesiğin iç tarafındaki width kadarlık bant."""
    def f(p):
        value = cuts[0](p)
        for c in cuts[1:]:
            value = np.maximum(value, c(p))
        t = thickness(p) if callable(thickness) else thickness
        return smax(smax(field(p) - t, value - 0.0015, 0.003), -value - width, 0.003)
    return f


def saw(u, pitch, height):
    """Üst üste binen plaka basamağı: her pitch'te sıfırdan height'a çıkar, dudağı dik ama kopuksuz iner."""
    t = np.mod(u / pitch, 1.0)
    return np.minimum(t, (1 - t) / 0.17) * height


def union(*fields):
    def f(p):
        d = fields[0](p)
        for g in fields[1:]:
            d = np.minimum(d, g(p))
        return d
    return f


def one_side(field, side):
    """Simetrik alanın tek yanı. side: +1 sol, -1 sağ."""
    return lambda p: np.where(p[..., 0] * side > 0, field(p), np.abs(p[..., 0]) + 0.05)


# ---------- Gövde ----------

def body():
    def skin(p):
        d = smin(smin(torso(p), arm(p), 0.035), neck(p), 0.03)
        return smax(d, 1.06 - p[..., 2], 0.01)

    def trousers(p):
        d = smin(smax(torso(p), p[..., 2] - 1.10, 0.01), leg(p), 0.03) - 0.010
        fold = np.sin(p[..., 2] * 95 + np.abs(p[..., 0]) * 40 + p[..., 1] * 25) * 0.0022
        return d - fold
    b = surface("Body", skin, (-0.62, -0.18, 0.95), (0.62, 0.21, 1.640), 0.0070, 6500, "ten")
    t = surface("Trousers", trousers, (-0.26, -0.18, 0.22), (0.26, 0.20, 1.12), 0.0085, 2200, "pantolon")
    f = surface("Boots", boot, (-0.24, -0.22, -0.01), (0.24, 0.12, 0.40), 0.006, 2200,
                lambda c, n: "deri_koyu" if c.z < 0.026 else "deri")
    p = Parts()
    for s_ in (1, -1):
        hand(p, s_)
        for z, r in ((0.345, 0.072), (0.215, 0.066)):    # çizme kayışları
            t_ = (KNEE.z - z) / (KNEE.z - ANKLE.z)
            c = KNEE.lerp(ANKLE, t_)
            p.lathe([(r - 0.012, -0.013), (r, -0.010), (r, 0.010), (r - 0.012, 0.013)], 14, "deri_acik", Matrix.Translation((s_ * c.x, c.y + 0.004, z)))
    return [b, t, f, hard(p, "Hands")]


def hard(p, name, width=0.0018, angle=38):
    obj = p.build(name)
    ortak.crisp(obj, width, angle)
    return obj


def hand_frame(side):
    """Yumruk ekseni takımı: X sap boyunca (ileri), Y ön kol boyunca (parmak eklemleri), Z avuçtan dışarı (elin sırtı)."""
    w, u, h = WRIST.copy(), FORE.copy(), HAFT.copy()
    if side < 0:
        w, u, h = mirror(w), mirror(u), mirror(h)
    back = Vector((side, 0, 0)) - u * (u.x * side)
    back = (back - h * back.dot(h)).normalized()
    m = Matrix((h, u, back)).transposed().to_4x4()
    m.translation = w
    return m


def hand(p, side):
    m = hand_frame(side)

    def put(c, size, mat="ten", rot=None, bevel=0.006, taper=1.0):
        c, size, bevel = [x * 1.12 for x in c], [x * 1.16 for x in size], bevel * 1.3
        q = Parts()
        q.box(c, size, mat, rot, taper, bevel)
        p.add(q.v, q.f, mat, m)
    put((0.000, 0.010, 0.000), (0.058, 0.060, 0.046), bevel=0.014)
    put((0.002, 0.056, 0.012), (0.082, 0.066, 0.030), bevel=0.009)          # el sırtı
    for i, (x, l) in enumerate(((0.034, 0.96), (0.012, 1.0), (-0.011, 0.97), (-0.033, 0.88))):
        put((x, 0.094, -0.004), (0.0205, 0.026 * l, 0.042), bevel=0.006)    # birinci boğum
        put((x, 0.080, -0.032), (0.0200, 0.040 * l, 0.021), bevel=0.006)    # ikinci boğum
        put((x, 0.052, -0.029), (0.0190, 0.024, 0.020), bevel=0.005)        # avuca kapanan uç
    put((0.046, 0.044, -0.012), (0.022, 0.046, 0.024), rot=Matrix.Rotation(-0.35, 3, "Z"), bevel=0.006)   # başparmak
    put((0.042, 0.070, -0.036), (0.021, 0.036, 0.020), rot=Matrix.Rotation(0.25, 3, "Z"), bevel=0.006)


def face():
    def paint(c, n):
        if abs(c.x) < 0.021 and 1.6205 < c.z < 1.6425 and c.y < -0.079:
            return "dudak"
        if c.y > -0.02 and c.z > 1.70 and skull(np.array([[c.x, c.y, c.z]], dtype=np.float32))[0] < 1:
            return "ten_koyu"
        return "ten"
    h = surface("Face", head, (-0.115, -0.14, 1.555), (0.115, 0.14, 1.835), 0.0034, 2300, paint)
    p = Parts()
    for s in (1, -1):
        eye = Matrix.Translation((s * 0.032, -0.0745, 1.696))
        p.lathe([(0.0, -0.0145), (0.0085, -0.012), (0.0135, -0.005), (0.0135, 0.005), (0.0085, 0.012), (0.0, 0.0145)], 10, "goz_ak", eye)
        look = eye @ Matrix.Rotation(math.pi / 2, 4, "X")
        p.lathe([(0.0060, 0.0118), (0.0060, 0.0138), (0.0, 0.0150)], 8, "goz", look)
        # Çatık kaş ve göz kapağı
        p.loft([[(s * x, y - 0.004, z - h_), (s * x, y + 0.012, z - h_), (s * x, y + 0.012, z + h_), (s * x, y - 0.004, z + h_ * 0.7)]
                for x, y, z, h_ in ((0.009, -0.098, 1.7105, 0.0050), (0.030, -0.096, 1.7170, 0.0062), (0.050, -0.083, 1.7225, 0.0050), (0.064, -0.064, 1.7170, 0.0025))], "sac")
        p.loft([[(s * x, y, z), (s * x, y + 0.012, z), (s * x, y + 0.012, z + 0.010), (s * x, y + 0.001, z + 0.010)]
                for x, y, z in ((0.015, -0.0870, 1.6965), (0.032, -0.0915, 1.6995), (0.049, -0.0835, 1.6990))], "ten_koyu")
    return [h, hard(p, "Eyes", 0.0004, 60)]


def wave(p, f, k):
    return np.sin(p[..., 0] * f + p[..., 1] * f * 0.6) * np.cos(p[..., 2] * f * 0.9 + p[..., 1] * f * 0.5) * k





def beard():
    def field(p):
        q = sym(p)
        chin = np.clip((1.655 - q[..., 2]) / 0.06, 0, 1) * np.clip((-q[..., 1]) / 0.05, 0, 1)
        d = skull(p) - (0.0045 + 0.015 * chin + wave(p, 120, 0.0025) * (0.3 + chin))
        side = 1.634 + np.clip(q[..., 0] - 0.036, 0, 1) * 1.5               # yanaktan favoriye çıkan hat
        d = smax(d, q[..., 2] - np.minimum(side, 1.735), 0.004)
        d = smax(d, q[..., 1] - 0.004 + np.clip(1.64 - q[..., 2], 0, 1) * 0.5, 0.004)
        d = smax(d, 1.572 + np.clip(q[..., 0], 0, 1) * 0.35 - q[..., 2], 0.008)
        mouth = ell(q, (0, -0.092, 1.633), (0.024, 0.030, 0.0085))
        d = smax(d, -mouth, 0.003)
        lip = cone(q, (0.000, -0.104, 1.6475), (0.031, -0.084, 1.634), 0.0068, 0.0055)   # bıyık
        return smin(d, lip, 0.003)
    return surface("Beard", field, (-0.11, -0.15, 1.555), (0.11, 0.03, 1.76), 0.0036, 1000, lambda c, n: "sac")


# ---------- Ortak zırh parçaları ----------

def ring_points(field, z, n, out=0.0, y0=0.012, limit=0.32):
    """Gövdenin z yüksekliğindeki kesiti, dışarı out kadar."""
    t = np.linspace(0.0, limit, 400, dtype=np.float32)
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        d = np.array([math.cos(a), math.sin(a), 0], dtype=np.float32)
        ray = np.array([0, y0, z], dtype=np.float32) + t[:, None] * d
        inside = field(ray) - out < 0
        r = t[np.argmax(~inside)] if (~inside).any() else limit
        pts.append(Vector(np.array([0, y0, z]) + d * r))
    return pts


def belt(p, mat, trim, buckle, z=1.035, h=0.070):
    outline = [ring_points(torso, z + dz, 16, o) for dz, o in ((-h / 2, 0.006), (-h / 2 + 0.004, 0.016), (h / 2 - 0.004, 0.016), (h / 2, 0.006))]
    p.loft([[tuple(q) for q in r] for r in outline], mat)
    for s in (1, -1):
        zz = z + s * (h / 2 - 0.004)
        p.loft([[tuple(q) for q in ring_points(torso, zz + dz, 16, o)] for dz, o in ((-0.007, 0.010), (-0.005, 0.021), (0.005, 0.021), (0.007, 0.010))], trim)
    y = ring_points(torso, z, 16, 0.016)[12].y
    m = Matrix.Translation((0, y - 0.002, z)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    p.lathe([(0.046, 0), (0.046, 0.008), (0.036, 0.013), (0.030, 0.008), (0.020, 0.008), (0.016, 0.016), (0, 0.019)], 8, buckle, m, 0.5)


def skirt(p, mats, stud, z0=1.015, length=0.30, count=18, front=True):
    """Belden sarkan deri şeritler (pteruges)."""
    top = ring_points(torso, z0, count, 0.012)
    for i, q in enumerate(top):
        a = 2 * math.pi * i / count
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-d.y, d.x, 0))
        w = 0.0285
        l = length * (0.94 + 0.06 * math.cos(3 * a))
        rows = []
        for t, flare, ww in ((0, 0.0, 0.8), (0.35, 0.038, 1.0), (0.85, 0.070, 1.12), (1.0, 0.076, 0.55)):
            c = q + d * (flare + 0.004 * (i % 2)) + Vector((0, 0, -l * t))
            rows.append([c + side * w * ww - d * 0.004, c + side * w * ww * 0.9 + d * 0.004, c - side * w * ww * 0.9 + d * 0.004, c - side * w * ww - d * 0.004][::-1])
        p.loft(rows, mats[i % len(mats)])
        for t in (0.45, 0.78):
            flare = 0.045 if t < 0.5 else 0.066
            c = q + d * (flare + 0.004 * (i % 2) + 0.004) + Vector((0, 0, -l * t))
            p.lathe([(0.0085, 0), (0.006, 0.004), (0, 0.006)], 6, stud, Matrix.Translation(c) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4())


def limb_frame(a, b, side, t=0.0):
    """Z ekseni a->b boyunca, Y ekseni arkaya."""
    a, b = (a, b) if side > 0 else (mirror(a), mirror(b))
    z = (b - a).normalized()
    y = (Vector((0, 1, 0)) - z * z.y).normalized()
    m = Matrix((y.cross(z), y, z)).transposed().to_4x4()
    m.translation = a.lerp(b, t)
    return m


def along(a, d):
    """a noktasından d yönünde ne kadar gidildiği (simetrik)."""
    a, d = np.array(a, dtype=np.float32), np.array(d, dtype=np.float32)
    return lambda p: (sym(p) - a) @ d


ARM_AT, FORE_AT = along(SHOULDER, ARM), along(ELBOW, FORE)


def bracer(name, mat, trim, thick=0.010):
    """Ön kolu saran kolluk, iki ucunda kalın bilezik."""
    cuts = (lambda p: FORE_AT(p) - 0.232, lambda p: 0.052 - FORE_AT(p))
    lo, hi = (-0.66, -0.12, 0.95), (0.66, 0.12, 1.30)
    out = [surface(name, shell(arm, lambda p: thick + 0.004 * np.exp(-((FORE_AT(p) - 0.14) / 0.05) ** 2), *cuts), lo, hi, 0.0052, 2550, mat),
           surface(name + "Rim", edging(arm, thick + 0.006, 0.016, *cuts), lo, hi, 0.0045, 2210, trim)]
    p = Parts()
    for s in (1, -1):        # bağcıklar
        m = limb_frame(ELBOW, WRIST, s)
        for t in (0.105, 0.140, 0.175):
            r = 0.0745 - 0.05 * (t - 0.105)
            p.lathe([(r - 0.010, t - 0.006), (r, t - 0.004), (r, t + 0.004), (r - 0.010, t + 0.006)], 16, "deri_koyu", m)
    return out + [hard(p, name + "Lace")]


def shoulder_guard(name, side, mat, trim, size=1.0, layers=3, length=0.150, stud=None, spike=0.0):
    """Omuzu örten, aşağı doğru kat kat binen plakalar. Kol ile döner."""
    c = SHOULDER + ARM * 0.030 + Vector((0.006, 0, 0.010))
    r = (0.108 * size, 0.112 * size, 0.128 * size)
    pitch = length * size / layers
    rot = ARM.to_track_quat("Z", "Y").to_matrix()

    def form(p):
        return ell(sym(p), c, r, rot)

    def thick(p):
        return 0.004 + saw(ARM_AT(p) + 0.055, pitch, 0.013)
    n = (SHOULDER - Vector((0.02, 0.02, 1.30))).normalized()
    inside = along(SHOULDER - n * 0.006, n)
    cuts = (lambda p: -inside(p), lambda p: ARM_AT(p) - (length * size - 0.055), lambda p: -form(p) - 0.006)
    span = ((0.10, -0.17, 1.22), (0.44, 0.20, 1.64)) if side > 0 else ((-0.44, -0.17, 1.22), (-0.10, 0.20, 1.64))
    out = [surface(name, one_side(shell(form, thick, *cuts), side), *span, 0.0046, 2890, mat)]
    rim_ = [one_side(edging(form, lambda p: thick(p) + 0.004, 0.012, *cuts), side)]
    for k in range(1, layers):
        z = k * pitch - 0.055
        rim_.append(one_side(shell(form, lambda p: thick(p) + 0.004, *cuts, lambda p, z=z: np.abs(ARM_AT(p) - z + 0.006) - 0.005), side))
    out.append(surface(name + "Rim", union(*rim_), *span, 0.0040, 3740, trim))
    if stud:
        p = Parts()
        m = limb_frame(SHOULDER, ELBOW, side)
        for k in range(layers):
            for i in range(-2, 3):
                a = math.radians(i * 36)
                z = (k + 0.62) * pitch - 0.055
                base = SHOULDER + ARM * z
                d = Vector((math.cos(a) * ARM.z * -1, math.sin(a), math.cos(a) * ARM.x)).normalized()
                line = np.array(base, dtype=np.float32) + np.linspace(0.04, 0.22, 200, dtype=np.float32)[:, None] * np.array(d, dtype=np.float32)
                hit = np.argmax(form(line) - thick(line) > 0)
                q = Vector(line[hit].tolist())
                q, dd = (q, d) if side > 0 else (mirror(q), mirror(d))
                tall = spike if spike and k == 0 else 0.007
                p.lathe([(0.0095 if tall < 0.01 else 0.015, -0.004), (0.0075 if tall < 0.01 else 0.011, tall * 0.45), (0, tall)], 8, stud,
                        Matrix.Translation(q) @ dd.to_track_quat("Z", "Y").to_matrix().to_4x4())
        out.append(hard(p, name + "Studs", 0.0008))
    return out


def greaves(name, mat, trim):
    at = along(KNEE, (ANKLE - KNEE).normalized())
    cuts = (lambda p: at(p) - 0.360, lambda p: -0.070 - at(p), lambda p: p[..., 1] - (KNEE.y + 0.030))
    lo, hi = (-0.24, -0.16, 0.12), (0.24, 0.10, 0.62)

    def form(p):
        q = sym(p)
        d = smin(leg(p), ell(q, KNEE + Vector((0, -0.030, 0.006)), (0.062, 0.056, 0.066)), 0.012)
        return smin(d, cone(q, KNEE + Vector((0, -0.052, -0.07)), ANKLE + Vector((0, -0.036, 0.05)), 0.016, 0.012), 0.02)
    return [surface(name, shell(form, 0.013, *cuts), lo, hi, 0.0065, 2550, mat),
            surface(name + "Rim", edging(form, 0.018, 0.013, *cuts), lo, hi, 0.0055, 2210, trim)]


def tufts(p, rows, mats, seed=3):
    """Post: birbirine binen sivri tutamlar. rows: (merkez yüksekliği, x yarıçapı, y yarıçapı, uzunluk, adet, dışa açılma)."""
    rng = np.random.default_rng(seed)
    for k, (z, rx, ry, l, count, flare) in enumerate(rows):
        for i in range(count):
            a = 2 * math.pi * (i + 0.5 * (k % 2) + rng.uniform(-0.2, 0.2)) / count
            d = Vector((math.cos(a) * ry, math.sin(a) * rx, 0)).normalized()
            side = Vector((-d.y, d.x, 0))
            c = Vector((math.cos(a) * rx, 0.028 + math.sin(a) * ry, z - 0.035 * abs(math.cos(a)) ** 2 + rng.uniform(-0.006, 0.006)))
            ll = l * rng.uniform(0.8, 1.2)
            lean = side * rng.uniform(-0.014, 0.014)
            w = math.pi * (rx + ry) / count * 1.15
            rows_ = []
            for t, ww, out in ((0, 0.75, 0.0), (0.30, 1.0, 0.022), (0.68, 0.62, 0.026), (1.0, 0.05, 0.012)):
                q = c + d * out * flare + Vector((0, 0, -ll * t)) + lean * t
                rows_.append([q + side * w * ww * 0.5, q + d * 0.011 * ww, q - side * w * ww * 0.5, q - d * 0.008 * ww])
            p.loft(rows_, mats[int(rng.integers(len(mats)))])


def gradient(u, mats):
    return lambda c, n: mats[min(len(mats) - 1, max(0, int(u(c))))]


# ---------- Seviye 1: Savaşçı ----------

def tier1():
    neckline = lambda p: -ell(sym(p), (0, -0.075, 1.560), (0.085, 0.110, 0.150))
    armhole = lambda p: 0.098 - np.linalg.norm(sym(p) - np.array([0.262, 0.02, 1.450], dtype=np.float32), axis=-1)
    low = lambda p: 0.985 - p[..., 2]

    def quilt(p):       # kapitone deri yelek
        u, v = p[..., 0] * 1.0 + p[..., 2] * 0.9, p[..., 0] * -1.0 + p[..., 2] * 0.9
        seam = np.minimum(np.abs(np.mod(u / 0.052, 1) - 0.5), np.abs(np.mod(v / 0.052, 1) - 0.5))
        t = np.clip(seam / 0.30, 0, 1)
        return 0.016 + 0.008 * t * (2 - t)
    lo, hi = (-0.29, -0.22, 0.96), (0.29, 0.22, 1.64)
    out = [surface("A1_Vest", shell(torso, quilt, neckline, armhole, low), lo, hi, 0.0056, 8840, "deri"),
           surface("A1_VestRim", edging(torso, 0.027, 0.016, neckline, armhole), lo, hi, 0.0050, 3740, "deri_acik")]
    out += bracer("A1_Bracer", "deri", "demir")
    out += shoulder_guard("A1_Shoulder", -1, "celik_koyu", "bronz", 0.98, 3, stud="bronz")
    # Çapraz kayış
    n = Vector((0.66, 0, 0.75)).normalized()
    strap = lambda p: np.abs(p[..., 0] * n.x + (p[..., 2] - 1.285) * n.z) - 0.027
    out.append(surface("A1_Strap", shell(torso, 0.031, strap, lambda p: 1.06 - p[..., 2]), lo, hi, 0.0055, 2210, "deri_koyu"))
    p = Parts()
    belt(p, "deri_koyu", "demir", "bronz")
    skirt(p, ["deri", "deri_koyu"], "demir", length=0.27)
    out.append(hard(p, "A1_Belt"))
    p = Parts()
    tufts(p, [(1.505, 0.225, 0.150, 0.120, 26, 1.5), (1.530, 0.190, 0.130, 0.110, 22, 1.3), (1.552, 0.145, 0.112, 0.095, 18, 1.0), (1.572, 0.108, 0.094, 0.075, 14, 0.8)], ["post", "post", "post_koyu"])
    out.append(hard(p, "A1_Fur", 0.0006, 60))
    return out + cap()


def cap():
    """Bantlı demir başlık, burunluk ve yanaklıklar: yüzün çoğu gölgede kalır."""
    dome_ = lambda p: smin(ell(sym(p), (0, 0.014, 1.735), (0.100, 0.120, 0.112)), cone(sym(p), (0, 0.014, 1.82), (0, 0.014, 1.868), 0.030, 0.006), 0.05)
    brow = lambda p: 1.722 - 0.25 * np.clip(p[..., 1] - 0.0, 0, 1) - p[..., 2]
    lo, hi = (-0.13, -0.16, 1.58), (0.13, 0.17, 1.90)
    out = [surface("A1_Helmet", shell(dome_, 0.004, brow), lo, hi, 0.0042, 2720, "celik_koyu")]

    def bands(p):
        q = sym(p)
        rib = np.minimum(np.abs(q[..., 0]), np.abs(q[..., 1] - 0.014)) - 0.011
        d = smax(dome_(p) - 0.011, np.minimum(rib, np.abs(brow(p) + 0.014) - 0.015), 0.003)
        d = smax(d, brow(p), 0.002)
        nose = smax(box(q, (0, -0.121, 1.697), (0.0125, 0.0065, 0.046), 0.004), -q[..., 2] + 1.652, 0.004)
        return smin(d, nose, 0.006)
    out.append(surface("A1_HelmetBands", bands, lo, hi, 0.0036, 4420, "bronz"))
    cheek = lambda p: smin(skull(p) - 0.012, ell(sym(p), (0.070, -0.020, 1.665), (0.026, 0.052, 0.060)), 0.01)
    region = lambda p: ell(sym(p), (0.088, -0.022, 1.672), (0.050, 0.042, 0.074))
    out.append(surface("A1_HelmetCheek", shell(cheek, 0.002, region, lambda p: 0.052 - np.abs(p[..., 0])), lo, hi, 0.0040, 1700, "celik_koyu"))
    out.append(surface("A1_HelmetCheekRim", edging(cheek, 0.006, 0.008, region, lambda p: 0.052 - np.abs(p[..., 0])), lo, hi, 0.0036, 2040, "bronz"))
    return out


# ---------- Seviye 2: Zırhlı Gladyatör ----------

def tier2():
    neckline = lambda p: -ell(sym(p), (0, -0.030, 1.590), (0.112, 0.135, 0.110))
    armhole = lambda p: 0.096 - np.linalg.norm(sym(p) - np.array([0.262, 0.02, 1.450], dtype=np.float32), axis=-1)
    low = lambda p: 1.045 - p[..., 2]
    plates = lambda p: 0.015 + saw(-p[..., 2] + 1.60 + 0.10 * np.abs(p[..., 0]) * 0.6, 0.066, 0.015)      # yatay çelik bantlar
    seam = lambda p: 0.0035 - np.abs(p[..., 0])
    lo, hi = (-0.29, -0.22, 1.03), (0.29, 0.22, 1.64)
    out = [surface("A2_Cuirass", shell(torso, plates, neckline, armhole, low, seam), lo, hi, 0.0050, 11050, "celik"),
           surface("A2_CuirassRim", edging(torso, 0.033, 0.013, neckline, armhole), lo, hi, 0.0046, 3740, "altin")]
    # Balta kolu baştan sona plaka
    manica = one_side(shell(arm, lambda p: 0.007 + saw(ARM_AT(p) + 0.02, 0.040, 0.012), lambda p: 0.045 - ARM_AT(p), lambda p: FORE_AT(p) - 0.03), -1)
    out.append(surface("A2_Manica", manica, (-0.52, -0.13, 1.14), (-0.16, 0.16, 1.56), 0.0046, 4420, "celik"))
    out += bracer("A2_Bracer", "celik_koyu", "altin", 0.012)
    out += shoulder_guard("A2_ShoulderL", 1, "celik", "altin", 1.06, 3, stud="altin")
    out += shoulder_guard("A2_ShoulderR", -1, "celik", "altin", 1.14, 4, 0.165, stud="altin")
    out += greaves("A2_Greaves", "celik_koyu", "altin")
    p = Parts()
    belt(p, "deri_koyu", "altin", "altin", z=1.030)
    skirt(p, ["mavi", "deri_koyu"], "altin", count=18, length=0.30)
    for x in (0.062,):       # göğüs kopçaları
        for z in (1.36, 1.295, 1.23, 1.165):
            y = ring_points(torso, z, 16, 0.029)[12].y
            p.box((0, y + 0.001, z), (0.052, 0.012, 0.016), "altin", bevel=0.004)
    out.append(hard(p, "A2_Belt"))
    return out + helmet_closed()


def helmet_closed():
    """Murmillo miğferi: geniş siperlik, delikli yüz siperi, yüksek yüzgeç ve mavi tüy."""
    def form(p):
        q = sym(p)
        d = ell(q, (0, 0.012, 1.728), (0.106, 0.128, 0.118))
        d = smin(d, box(q, (0, -0.004, 1.655), (0.090, 0.100, 0.085), 0.060), 0.03)
        return smin(d, cone(q, (0, -0.112, 1.700), (0, -0.098, 1.596), 0.012, 0.018), 0.025)
    bottom = lambda p: 1.572 + np.clip(p[..., 1], 0, 1) * 0.25 - p[..., 2]
    slit = lambda p: -box(sym(p), (0.045, -0.115, 1.705), (0.031, 0.060, 0.0125), 0.006)

    def holes(p):          # yüz siperindeki delikler
        q = sym(p)
        d = np.full(q.shape[:-1], 1.0, dtype=np.float32)
        for k in range(4):
            for j in range(3):
                x = 0.022 + 0.017 * k + 0.0085 * (j % 2)
                d = np.minimum(d, np.hypot(q[..., 0] - x, q[..., 2] - (1.665 - 0.019 * j)) - 0.0050)
        return -np.maximum(d, q[..., 1] + 0.03)
    lo, hi = (-0.17, -0.20, 1.55), (0.17, 0.20, 1.90)
    out = [surface("A2_Helmet", shell(form, 0.0, bottom, slit, holes), lo, hi, 0.0036, 7140, "celik"),
           surface("A2_HelmetRim", union(edging(form, 0.006, 0.013, bottom), edging(form, 0.005, 0.0075, slit),
                                         shell(form, 0.006, lambda p: np.abs(p[..., 0]) - 0.008, lambda p: p[..., 1] + 0.02, lambda p: p[..., 2] - 1.735)), lo, hi, 0.0036, 4420, "altin")]

    def brim(p):           # öne eğik siperlik
        q = sym(p)
        rr = np.hypot(q[..., 0] / 0.94, (q[..., 1] - 0.012) / 1.12)
        z0 = 1.742 + 0.32 * (q[..., 1] - 0.012) * 0.25 - 0.22 * (rr - 0.10)
        d = np.abs(q[..., 2] - z0) - 0.0045
        return smax(smax(d, rr - 0.156, 0.004), 0.092 - rr, 0.003)
    out.append(surface("A2_HelmetBrim", brim, lo, hi, 0.0036, 2550, "altin"))
    p = Parts()
    p.box((0, -0.060, 1.670), (0.150, 0.050, 0.110), "goz")
    crest(p, 1.728, 0.118, 0.128, "celik_koyu", "tuy_mavi", 0.105, 0.012, -58, 150)
    out.append(hard(p, "A2_HelmetCrest", 0.0010, 50))
    return out


def crest(p, zc, rz, ry, base_mat, plume_mat, height, y0=0.014, a0=-50, a1=150, width=0.017):
    """Yuva ve üst üste binen tüyler."""
    base = []
    for i in range(17):
        a = math.radians(a0 + (a1 - a0) * i / 16)
        d = Vector((0, math.sin(a), math.cos(a)))
        c = Vector((0, y0 + d.y * ry, zc + d.z * rz))
        base.append([c + Vector((x, 0, 0)) + d * h_ for x, h_ in ((0.014, -0.010), (0.011, 0.016), (-0.011, 0.016), (-0.014, -0.010))])
    p.loft(base, base_mat)
    n = 30
    for i in range(n):
        t = i / (n - 1)
        a = math.radians(a0 + 4 + (a1 - a0 - 8) * t)
        d = Vector((0, math.sin(a), math.cos(a)))
        back = Vector((0, math.cos(a), -math.sin(a)))
        c = Vector((0, y0 + d.y * ry, zc + d.z * rz))
        h_ = height * (0.62 + 0.38 * math.sin(math.pi * min(1, t * 1.15 + 0.08))) * (1.0 if i % 2 else 0.93)
        w = width * (1.0 if i % 2 else 0.86)
        rows = []
        for k, ww, lean in ((0.08, 0.55, 0), (0.40, 1.0, 0.05), (0.78, 1.0, 0.20), (1.0, 0.45, 0.36)):
            q = c + d * h_ * k + back * h_ * lean
            rows.append([q + Vector((w * ww, 0, 0)), q + back * 0.009, q - Vector((w * ww, 0, 0)), q - back * 0.006])
        p.loft(rows, plume_mat)


# ---------- Seviye 3: Şampiyon ----------

def muscle(p):
    q = sym(p)
    d = torso(p) - 0.012
    d = smin(d, ell(q, (0.086, -0.088, 1.392), (0.088, 0.054, 0.060)), 0.010)
    for z in (1.250, 1.180, 1.110):
        d = smin(d, ell(q, (0.040, -0.098, z), (0.036, 0.022, 0.030)), 0.007)
    return smin(d, cone(q, (0.115, -0.070, 1.27), (0.075, -0.085, 1.10), 0.020, 0.014), 0.015)


def tier3():
    neckline = lambda p: -ell(sym(p), (0, -0.030, 1.585), (0.112, 0.135, 0.115))
    armhole = lambda p: 0.094 - np.linalg.norm(sym(p) - np.array([0.262, 0.02, 1.450], dtype=np.float32), axis=-1)
    low = lambda p: 1.040 + 0.35 * np.clip(np.abs(p[..., 0]) - 0.02, 0, 0.16) * 0.4 - p[..., 2]
    lo, hi = (-0.29, -0.22, 1.02), (0.29, 0.22, 1.64)
    out = [surface("A3_Cuirass", shell(muscle, 0.004, neckline, armhole, low), lo, hi, 0.0050, 10200, "gece"),
           surface("A3_CuirassRim", edging(muscle, 0.010, 0.017, neckline, armhole, low), lo, hi, 0.0046, 5100, "altin")]
    out += bracer("A3_Bracer", "gece", "altin", 0.013)
    for name, s in (("A3_ShoulderL", 1), ("A3_ShoulderR", -1)):
        out += shoulder_guard(name, s, "gece", "altin", 1.16, 3, 0.150, stud="altin", spike=0.030)
    out += greaves("A3_Greaves", "gece", "altin")
    p = Parts()
    belt(p, "deri_koyu", "altin", "altin", z=1.030)
    skirt(p, ["kirmizi", "deri_koyu"], "altin", count=20, length=0.33)
    # Göğüste güneş madalyonu
    y = ring_points(muscle, 1.405, 16, 0.004)[12].y
    m = Matrix.Translation((0, y - 0.010, 1.405)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    p.lathe([(0.044, -0.014), (0.044, 0.006), (0.036, 0.011), (0.030, 0.006), (0.016, 0.008), (0.010, 0.015), (0, 0.017)], 16, "altin", m)
    for s in (1, -1):        # pelerin tokası
        p.lathe([(0.032, -0.008), (0.032, 0.006), (0.022, 0.014), (0, 0.017)], 12, "altin", Matrix.Translation((s * 0.128, -0.078, 1.492)) @ Matrix.Rotation(math.radians(62), 4, "X"))
    out.append(hard(p, "A3_Belt"))
    return out + [cape()] + helmet_corinth() + boss()


def helmet_corinth():
    """T yarıklı kapalı miğfer, altın kaş hattı, kırmızı sorguç."""
    def form(p):
        q = sym(p)
        d = ell(q, (0, 0.016, 1.732), (0.104, 0.128, 0.118))
        d = smin(d, box(q, (0, -0.010, 1.650), (0.086, 0.098, 0.090), 0.058), 0.035)
        d = smin(d, cone(q, (0, -0.118, 1.735), (0, -0.124, 1.640), 0.010, 0.014), 0.018)          # burun hattı
        return smin(d, cone(q, (0.006, -0.112, 1.728), (0.078, -0.082, 1.744), 0.011, 0.009), 0.012)   # kaş
    bottom = lambda p: 1.566 + 0.34 * np.clip(p[..., 1] + 0.05, 0, 1) - 0.22 * np.clip(-p[..., 1] - 0.05, 0, 1) - p[..., 2]

    def opening(p):
        q = sym(p)
        tilt = q[..., 2] - 1.706 - (q[..., 0] - 0.042) * 0.28
        eye = np.sqrt(((q[..., 0] - 0.043) / 1.0) ** 2 + (tilt * 2.35) ** 2) - 0.0275
        mouth = box(q, (0.0, -0.12, 1.600), (0.0150, 0.090, 0.074), 0.004)
        nose = 0.0105 - q[..., 0]
        mouth = np.maximum(mouth, np.where(q[..., 2] > 1.640, nose, -1))
        return -np.maximum(np.minimum(eye, mouth), q[..., 1] + 0.02)
    lo, hi = (-0.14, -0.18, 1.53), (0.14, 0.17, 1.88)
    out = [surface("A3_Helmet", shell(form, 0.0, bottom, opening), lo, hi, 0.0034, 8840, "gece"),
           surface("A3_HelmetRim", union(edging(form, 0.0055, 0.0085, bottom, opening),
                                         shell(form, 0.006, lambda p: np.abs(p[..., 2] - 1.757 - 0.10 * np.abs(p[..., 0]) * (p[..., 1] < 0)) - 0.0075)), lo, hi, 0.0034, 7140, "altin")]
    p = Parts()
    p.box((0, -0.052, 1.665), (0.140, 0.040, 0.130), "goz")
    crest(p, 1.732, 0.118, 0.128, "altin", "tuy", 0.120, 0.016, -52, 158, 0.019)
    out.append(hard(p, "A3_HelmetCrest", 0.0010, 50))
    return out


def boss():
    """Patron: boynuzlar ve koyu post. Şampiyon zırhının üstüne giyilir."""
    p = Parts()
    for s in (1, -1):
        rows = []
        for i in range(9):
            t = i / 8
            a = math.radians(-8 + 100 * t)
            c = Vector((s * (0.094 + 0.120 * math.sin(a)), 0.004 - 0.050 * t * t, 1.772 + 0.135 * (1 - math.cos(a)) + 0.012 * t))
            tangent = Vector((s * math.cos(a), -0.05, math.sin(a))).normalized()
            m = Matrix.Translation(c) @ tangent.to_track_quat("Z", "Y").to_matrix().to_4x4()
            r = 0.029 * (1 - t) ** 0.75 + 0.002
            r *= 1.07 if i % 2 else 1.0
            rows.append([tuple(m @ Vector((r * math.cos(b), r * math.sin(b), 0))) for b in (2 * math.pi * j / 10 for j in range(10))])
        p.loft(rows, "kemik")
        p.lathe([(0.036, -0.012), (0.036, 0.010), (0.028, 0.014), (0.028, -0.012)], 12, "altin", Matrix.Translation((s * 0.100, 0.004, 1.772)) @ Vector((s, -0.05, -0.1)).to_track_quat("Z", "Y").to_matrix().to_4x4())
    horns = hard(p, "Boss_Horns", 0.0008, 50)
    p = Parts()
    tufts(p, [(1.520, 0.235, 0.160, 0.130, 26, 1.6), (1.545, 0.195, 0.140, 0.120, 22, 1.4), (1.565, 0.150, 0.118, 0.100, 18, 1.0)], ["post_koyu"], 8)
    return [horns, hard(p, "Boss_Fur", 0.0006, 60)]


def cape():
    p = Parts()
    cols, rows = 20, 14
    verts = []
    for k in range(rows + 1):
        t = k / rows
        for i in range(cols + 1):
            u = i / cols * 2 - 1
            x = u * (0.205 + 0.115 * t)
            fold = math.sin(u * 13.0) * 0.022 * t ** 0.7
            y = 0.190 + 0.095 * math.sqrt(t) - 0.070 * u * u * (1 - 0.6 * t) + fold
            z = 1.545 - 0.045 * u * u - 1.05 * t
            verts.append((x, y, z))
    n = len(verts)
    verts += [(x, y - 0.008, z) for x, y, z in verts]
    w = cols + 1
    faces, mats = [], []
    for k in range(rows):
        for i in range(cols):
            a = k * w + i
            for f, m in (((a, a + 1, a + w + 1, a + w), "kumas" if k < rows - 1 else "altin"), ((n + a, n + a + w, n + a + w + 1, n + a + 1), "kumas")):
                faces.append(f)
                mats.append(m)
    edge = [i for i in range(w)] + [k * w + cols for k in range(1, rows + 1)] + [rows * w + i for i in range(cols - 1, -1, -1)] + [k * w for k in range(rows - 1, 0, -1)]
    for a, b in zip(edge, edge[1:] + edge[:1]):
        faces.append((a, n + a, n + b, b))
        mats.append("kumas")
    p.add(verts, faces, mats)
    return hard(p, "A3_Cape", 0.001, 60)


# ---------- Balta ----------

def grip_axes():
    """Dinlenme pozunda baltanın sap ve ağız yönü."""
    m = hand_frame(-1).to_3x3() @ Matrix.Rotation(math.radians(22), 3, "Z") @ Matrix.Rotation(math.pi / 2, 3, "Y")
    return m @ Vector((0, 0, 1)), m @ Vector((0, 1, 0))


def axe():
    p = Parts()
    m = hand_frame(-1) @ Matrix.Translation((0, 0.058, -0.012))
    tilt = Matrix.Rotation(math.radians(22), 4, "Z")              # sap ön kola tam dik değil, ucu ileri uzanır
    m = m @ tilt @ Matrix.Rotation(math.pi / 2, 4, "Y")           # yerel Z sap boyunca, Y kesen ağız
    p.lathe([(0.0135, -0.165), (0.0165, -0.155), (0.0145, -0.12), (0.0135, 0.10), (0.0145, 0.30), (0.0135, 0.475)], 8, "ahsap_koyu", m, squash=1.2)
    p.lathe([(0.012, -0.180), (0.021, -0.172), (0.021, -0.152), (0.014, -0.146)], 8, "demir", m)
    for z in (-0.07, -0.045, -0.02, 0.005, 0.03, 0.055):
        p.lathe([(0.013, z - 0.012), (0.0180, z - 0.007), (0.0180, z + 0.007), (0.013, z + 0.012)], 8, "deri", m, squash=1.2)
    p.lathe([(0.016, 0.318), (0.024, 0.326), (0.026, 0.410), (0.022, 0.440), (0.014, 0.446)], 8, "demir", m, squash=1.25)
    # Ağız: sakallı balta. (y, alt z, üst z, yarım kalınlık)
    rows = [[(t, y, lo), (t, y, hi), (-t, y, hi), (-t, y, lo)] for y, lo, hi, t in
            ((0.018, 0.340, 0.412, 0.0170), (0.060, 0.334, 0.420, 0.0115), (0.110, 0.292, 0.452, 0.0085), (0.142, 0.262, 0.478, 0.0062))]
    p.loft(rows, "celik_koyu", m)
    rows = [[(0.0062, 0.142, 0.262), (0.0062, 0.142, 0.478), (-0.0062, 0.142, 0.478), (-0.0062, 0.142, 0.262)],
            [(0.0050, 0.150, 0.256), (0.0050, 0.152, 0.484), (-0.0050, 0.152, 0.484), (-0.0050, 0.150, 0.256)],
            [(0.0006, 0.168, 0.250), (0.0006, 0.172, 0.492), (-0.0006, 0.172, 0.492), (-0.0006, 0.168, 0.250)]]
    p.loft(rows, "celik", m)
    p.loft([[(t, -y, lo), (-t, -y, lo), (-t, -y, hi), (t, -y, hi)] for y, lo, hi, t in ((0.018, 0.350, 0.402, 0.015), (0.060, 0.358, 0.394, 0.010), (0.105, 0.374, 0.380, 0.002))], "celik_koyu", m)
    p.lathe([(0.013, 0.445), (0.012, 0.460), (0.0, 0.520)], 6, "celik", m)
    return hard(p, "Axe", 0.0012, 30)


# ---------- Ağırlıklar ----------

def step(a, b, x):
    t = min(1, max(0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def spine_weights(v):
    w = {}
    a, b, c = step(1.00, 1.14, v.z), step(1.18, 1.32, v.z), step(1.48, 1.56, v.z)
    w["Hips"], w["Spine"], w["Chest"], w["Neck"] = 1 - a, a * (1 - b), a * b * (1 - c), a * b * c
    h = step(1.575, 1.625, v.z)
    w["Head"] = w["Neck"] * h
    w["Neck"] *= 1 - h
    return w


def body_weights(v):
    side = "Left" if v.x >= 0 else "Right"
    q = Vector((abs(v.x), v.y, v.z))
    along = (q - SHOULDER).dot(ARM)
    # Kol: omuz ekleminin dışında kalan her şey. Koltuk altı yumuşak geçer.
    out = step(-0.055, 0.060, along + (q.x - SHOULDER.x) * 0.25) * step(0.165, 0.215, q.x + max(0, q.z - 1.44) * 0.5)
    if q.z < 1.02 and q.x < 0.26:
        out = 0
    if out > 0:
        e = step(-0.040, 0.040, (q - ELBOW).dot((ARM + FORE).normalized()))
        h = step(-0.012, 0.012, (q - WRIST).dot(FORE))
        w = {k: x * (1 - out) for k, x in spine_weights(v).items()}
        w[side + "UpperArm"] = out * (1 - e)
        w[side + "LowerArm"] = out * e * (1 - h)
        w[side + "Hand"] = out * e * h
        return w
    down = 1 - step(0.86, 1.00, q.z)
    if down <= 0:
        return spine_weights(v)
    mid = step(0.0, 0.05, q.x)
    k, a = 1 - step(0.47, 0.57, q.z), 1 - step(0.075, 0.125, q.z)
    w = {"Hips": 1 - down}
    other = "Right" if side == "Left" else "Left"
    w[other + "UpperLeg"] = down * (1 - mid) * 0.5
    leg_ = down * (1 - (1 - mid) * 0.5)
    w[side + "UpperLeg"] = leg_ * (1 - k)
    w[side + "LowerLeg"] = leg_ * k * (1 - a)
    w[side + "Foot"] = leg_ * k * a
    return w


def plate_weights(v):
    """Kemer gövdeyle, etek yarı yarıya bacakla döner."""
    q = Vector((abs(v.x), v.y, v.z))
    side = "Left" if v.x >= 0 else "Right"
    if q.z < 1.0:
        k = (1 - step(0.72, 1.0, q.z)) * 0.80 * step(0.0, 0.09, q.x)
        return {"Hips": 1 - k, side + "UpperLeg": k}
    if q.z < 1.08:
        return {"Hips": 1.0}
    return spine_weights(v)


def fur_weights(v):
    side = "Left" if v.x >= 0 else "Right"
    k = 0.45 * step(0.13, 0.24, abs(v.x))
    return {"Chest": 1 - k, side + "UpperArm": k}


def cape_weights(v):
    k = step(0.85, 1.35, v.z)
    return {"Chest": k, "Hips": 1 - k}


def bind(obj, rig, rule):
    for v in obj.data.vertices:
        w = rule(v.co) if callable(rule) else {rule: 1.0}
        total = sum(w.values())
        for name, x in w.items():
            if x / total > 0.01:
                g = obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)
                g.add([v.index], x / total, "REPLACE")
    obj.parent = rig
    mod = obj.modifiers.new("Rig", "ARMATURE")
    mod.object = rig


def rule_for(name):
    def sided(bone, share=1.0, other=None):
        def rule(v):
            side = "Left" if v.x > 0 else "Right"
            w = {side + bone: share}
            if other:
                w[side + other] = 1 - share
            return w
        return rule
    if name in ("Face", "Eyes", "Beard") or "Helmet" in name or "Horns" in name:
        return "Head"
    if name == "Axe":
        return "RightHand"
    if name == "Hands":
        return lambda v: {("Left" if v.x > 0 else "Right") + ("Hand" if v.z > 0.6 else "LowerLeg"): 1.0}
    if "Shoulder" in name:
        return sided("UpperArm", 0.62, "Shoulder")
    if "Bracer" in name:
        return sided("LowerArm")
    if "Greaves" in name:
        return sided("LowerLeg")
    if "Fur" in name:
        return fur_weights
    if name in ("Body", "Trousers", "Boots", "A2_Manica"):
        return body_weights
    if name == "A3_Cape":
        return cape_weights
    if "Belt" in name:
        return plate_weights
    return spine_weights


# ---------- Oyundaki pozun aynısı (EnemyStance, EnemyVisual, EnemyCombatTelegraph) ----------

def unity(x, y, z):
    return Vector((-x, -z, y))


def turn(rig, name, rotation):
    """Kemiği başından, dünya ekseninde döndürür."""
    b = rig.pose.bones[name]
    h = b.head.copy()
    b.matrix = Matrix.Translation(h) @ rotation.to_matrix().to_4x4() @ Matrix.Translation(-h) @ b.matrix
    bpy.context.view_layer.update()


def pose_arm(rig, side, hand_at):
    bones = rig.pose.bones
    s = 1 if side == "Right" else -1
    chest = (bones["LeftUpperArm"].head + bones["RightUpperArm"].head) / 2
    a, b, c = (bones[side + n].head.copy() for n in ("UpperArm", "LowerArm", "Hand"))
    lu, ll = (b - a).length, (c - b).length
    to = chest + unity(*hand_at) - a
    dist = min(max(to.length, 0.05), lu + ll - 0.001)
    d = to.normalized()
    k = (lu * lu - ll * ll + dist * dist) / (2 * dist)
    h = math.sqrt(max(0, lu * lu - k * k))
    hint = unity(s * 0.7, -1, -0.3)
    bend = (hint - d * hint.dot(d)).normalized()
    elbow = a + d * k + bend * h
    turn(rig, side + "UpperArm", (b - a).rotation_difference(elbow - a))
    b, c = bones[side + "LowerArm"].head.copy(), bones[side + "Hand"].head.copy()
    turn(rig, side + "LowerArm", (c - b).rotation_difference(a + d * dist - b))


def stance(rig, left, right):
    for b in rig.pose.bones:
        b.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    R = unity(1, 0, 0)
    F = unity(0, 0, 1)

    def q(axis, deg):   # Unity sol elli: açı ters
        return Quaternion(axis, -math.radians(deg))
    for side, swing, knee, spread in (("Left", 24, 16, -7), ("Right", -6, 20, 9)):
        foot = rig.pose.bones[side + "Foot"].matrix.to_quaternion()
        turn(rig, side + "UpperLeg", q(R, -swing) @ q(F, spread))
        turn(rig, side + "LowerLeg", q(R, knee))
        now = rig.pose.bones[side + "Foot"].matrix.to_quaternion()
        turn(rig, side + "Foot", (q(Vector((0, 0, 1)), -spread * 1.5) @ foot) @ now.inverted())
    pose_arm(rig, "Left", left)
    pose_arm(rig, "Right", right)


LOW_LEFT, LOW_RIGHT = (-0.22, -0.45, 0.28), (0.3, -0.5, 0.2)


def previews(rig, parts, shields):
    shield = None
    if os.path.exists(shields):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=shields)
        new = [o for o in bpy.data.objects if o not in before]
        for i, o in enumerate(sorted(new, key=lambda o: o.name)):
            o.hide_render = i != 1
        ortak.finish(new, "Kalkan", shields[:-4])
        shield = sorted(new, key=lambda o: o.name)

    def shot(name, tier, left=LOW_LEFT, right=LOW_RIGHT, cam=(0, -1.6, 1.6), look=(0, 0, 1.45), fov=60, size=(1000, 750), rest=False, sh=0):
        for t, objs in parts.items():
            for o in objs:
                o.hide_render = not (t in (0, min(tier, 3)) or (t == "beard" and tier == 1) or (t == "boss" and tier == 4))
        if rest:
            for b in rig.pose.bones:
                b.matrix_basis = Matrix()
        else:
            stance(rig, left, right)
        if shield:
            for i, o in enumerate(shield):
                o.hide_render = rest or i != sh
                o.scale = [x / abs(x) * 0.9 for x in o.scale]
                o.location = rig.pose.bones["LeftHand"].head + unity(0, -0.02, 0.17)
        ortak.preview(os.path.join(PREVIEW, name), cam, look, fov, size, 12)
    todo = os.environ.get("KARE", "").split(",") if os.environ.get("KARE") else None
    for name, kw in {
        "yuz": dict(tier=1, cam=(0.25, -1.1, 1.62), look=(0, 0, 1.52), fov=42, size=(800, 800)),
        "yuz3": dict(tier=3, cam=(-0.25, -1.1, 1.62), look=(0, 0, 1.52), fov=42, size=(800, 800)),
        "boy1": dict(tier=1, cam=(0.9, -2.6, 1.3), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=0),
        "boy2": dict(tier=2, cam=(0.9, -2.6, 1.3), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=1),
        "boy3": dict(tier=3, cam=(0.9, -2.6, 1.3), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=3),
        "boy4": dict(tier=4, cam=(0.9, -2.6, 1.3), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=1),
        "yuz2": dict(tier=2, cam=(-0.25, -1.1, 1.62), look=(0, 0, 1.52), fov=42, size=(800, 800)),
        "arka3": dict(tier=3, cam=(-1.2, 2.4, 1.5), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=3),
        "vurus": dict(tier=1, right=(0.04, 0.06, 0.68), cam=(0.0, -1.6, 1.6)),
        "ustten": dict(tier=1, right=(0.16, 0.70, -0.06), cam=(0.0, -1.6, 1.6), look=(0, 0, 1.6), fov=70),
        "sagdan": dict(tier=2, right=(-0.48, 0.10, 0.16), cam=(0.0, -1.6, 1.6), fov=60, sh=2),
        "soldan": dict(tier=2, right=(0.58, 0.10, 0.04), cam=(0.0, -1.6, 1.6), fov=70),
        "gard": dict(tier=3, left=(-0.08, 0.35, 0.35), cam=(0.0, -1.6, 1.6), sh=3),
    }.items():
        if todo is None or name in todo:
            shot(name + ".png", **kw)


def animate_and_export(rig, meshes, path):
    """Bağlantı noktalarını ve klipleri ekle, FBX ile Unity'nin okuyacağı klip listesini yaz."""
    haft, edge = grip_axes()
    grip = hand_frame(-1) @ Vector((0, 0.058, -0.012))
    ortak.activate([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    for name, at, parent in (("WeaponTip", grip + haft * 0.38 + edge * 0.10, "RightHand"), ("WeaponGuard", grip + haft * 0.22, "RightHand"),
                             ("ShieldMount", WRIST + FORE * 0.135, "LeftHand")):
        b = rig.data.edit_bones.new(name)
        b.head, b.tail = at, at + Vector((0, 0, 0.05))
        b.parent = rig.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    clips = hareket.axe_and_shield()
    table = hareket.bake(rig, hareket.Solver(rig, haft, edge), clips)
    scene = bpy.context.scene
    scene.render.fps = hareket.FPS
    scene.frame_start, scene.frame_end = 0, max(t["last"] for t in table.values())
    ortak.export([rig] + meshes, path + ".fbx", animated=True)
    idle = clips[0].sample(0)
    info = dict(kind=1, normalOnly=["A1_", "Beard"], bossOnly=["A3_", "Boss"], shield="ShieldVariant_0", bossShield="ShieldVariant_1",
                # Unity ekseni: x düşmanın sağı, y yukarı, z ileri
                shieldForward=[-idle["shield"][0], idle["shield"][2], idle["shield"][1]],
                shieldUp=[-idle["shield_up"][0], idle["shield_up"][2], idle["shield_up"][1]],
                clips=[dict(name=n, **t) for n, t in table.items()])
    with open(path + ".json", "w") as f:
        json.dump(info, f, indent=1)


def main():
    ortak.reset()
    parts = {0: body() + face() + [axe()], "beard": [beard()], 1: tier1(), 2: tier2(), 3: tier3()}
    every = [o for objs in parts.values() for o in objs]
    ortak.unwrap(every, 0.002)
    path = os.path.join(ortak.ART, "Warrior", "Warrior")
    base = parts[0]
    boss_ = [o for o in parts[3] if o.name.startswith("Boss")]
    parts[3] = [o for o in parts[3] if o not in boss_]
    parts["boss"] = boss_
    ortak.bake([(base, [])] + [(parts["beard"], base)] + [(parts[k], base) for k in (1, 2, 3)] + [(boss_, base + parts[3])], 2048, path, SAMPLES)
    ortak.finish(every, "Warrior", path)
    rig = skeleton()
    for o in every:
        bind(o, rig, rule_for(o.name))
    if os.environ.get("BLEND"):      # animasyon denemeleri için ara kayıt
        bpy.ops.file.pack_all()
        bpy.ops.wm.save_as_mainfile(filepath=os.environ["BLEND"])
    animate_and_export(rig, every, path)
    for k, objs in parts.items():
        print(k, ortak.tris(objs), "üçgen")
    if PREVIEW:
        previews(rig, parts, os.path.join(ortak.ART, "Weapons", "Shields.fbx"))


if __name__ == "__main__":
    main()
