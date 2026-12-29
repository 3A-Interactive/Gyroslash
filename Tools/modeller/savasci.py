"""Düşmanı üretir: humanoid iskelet, üç zırh seviyesi, balta (dışarıdan model yok).

    pip install bpy numpy scikit-image pillow
    python Tools/modeller/savasci.py [önizleme klasörü]

Gövde uzaklık alanından (SDF) çıkar: kaslar yumuşak birleşir, sonra az üçgene indirilir. Zırh aynı alanın dışına
giydirildiği için gövdeye tam oturur. Oyunun aradığı adlar:
  - A1_/A2_/A3_ ile başlayanlar: Savaşçı / Zırhlı Gladyatör / Şampiyon (EnemyCombatTelegraph.ApplyArmorTier)
  - Beard: miğferi kapalı olan A2'de gizlenir
  - Kemik adları Unity'nin Humanoid eşlemesiyle aynı; poz verilen kemikler EnemyVisual, EnemyStance, EnemySteps'te
"""
import math
import os
import sys

import numpy as np

import ortak   # önce: bpy yüklenmeden mathutils bulunmaz
from ortak import Parts
import bpy
from mathutils import Matrix, Quaternion, Vector
from skimage import measure

PREVIEW = sys.argv[1] if len(sys.argv) > 1 else None
SAMPLES = int(os.environ.get("ORNEK", 24))   # hızlı deneme: ORNEK=2, dokuyu yeniden pişirme: ORNEK=0

# ---------- İskelet (sol taraf; sağ taraf x'in tersi) ----------
ARM = Vector((math.cos(math.radians(50)), 0, -math.sin(math.radians(50))))   # kollar 50 derece aşağıda
FORE = (ARM + Vector((0, -0.12, 0))).normalized()
SHOULDER = Vector((0.200, 0.020, 1.455))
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
        bone(side + "Shoulder", f(Vector((0.045, 0.02, 1.455))), f(SHOULDER), "Chest")
        bone(side + "UpperArm", f(SHOULDER), f(ELBOW), side + "Shoulder")
        bone(side + "LowerArm", f(ELBOW), f(WRIST), side + "UpperArm")
        bone(side + "Hand", f(WRIST), f(WRIST + FORE * 0.10), side + "LowerArm")
        bone(side + "UpperLeg", f(HIP), f(KNEE), "Hips")
        bone(side + "LowerLeg", f(KNEE), f(ANKLE), side + "UpperLeg")
        bone(side + "Foot", f(ANKLE), f(TOE), side + "LowerLeg")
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
    d = ell(q, (0, 0.022, 1.330), (0.178, 0.118, 0.185))                       # göğüs kafesi
    d = smin(d, ell(q, (0, 0.012, 1.120), (0.138, 0.096, 0.170)), 0.06)        # karın
    d = smin(d, ell(q, (0, 0.014, 0.980), (0.158, 0.112, 0.110)), 0.06)        # kalça
    d = smin(d, ell(q, (0.082, -0.062, 1.365), (0.092, 0.050, 0.066)), 0.022)  # göğüs kası
    d = smin(d, ell(q, (0.095, 0.060, 1.330), (0.090, 0.070, 0.140)), 0.05)    # sırt
    d = smin(d, cone(q, (0.02, 0.035, 1.545), (0.165, 0.025, 1.475), 0.050, 0.050), 0.05)  # trapez
    for z in (1.205, 1.140, 1.075):                                            # karın kasları
        d = smin(d, ell(q, (0.036, -0.078, z), (0.034, 0.018, 0.029)), 0.012)
    return d


def arm(p):
    q = sym(p)
    s, e, w = SHOULDER, ELBOW, WRIST
    d = ell(q, s + Vector((0.012, 0, 0.004)), (0.074, 0.074, 0.080))
    d = smin(d, cone(q, s, e, 0.056, 0.042), 0.03)
    d = smin(d, ell(q, s.lerp(e, 0.52) + Vector((0, -0.020, 0)), (0.046, 0.040, 0.082), ARM.to_track_quat("Z", "Y").to_matrix()), 0.02)
    d = smin(d, ell(q, s.lerp(e, 0.50) + Vector((0.004, 0.024, 0)), (0.044, 0.038, 0.090), ARM.to_track_quat("Z", "Y").to_matrix()), 0.02)
    d = smin(d, cone(q, e, w, 0.044, 0.031), 0.02)
    d = smin(d, ell(q, e.lerp(w, 0.26), (0.050, 0.046, 0.080), FORE.to_track_quat("Z", "Y").to_matrix()), 0.02)
    return d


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


def surface(name, field, lo, hi, step, target, paint):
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
    mesh = obj.data
    names = [paint(q.center, q.normal) for q in mesh.polygons]
    order = sorted(set(names))
    for n in order:
        mesh.materials.append(ortak.material(n))
    mesh.polygons.foreach_set("material_index", [order.index(n) for n in names])
    return obj


def shell(field, thickness, *cuts):
    """Yüzeyin dışına giyilen kabuk. cuts: p -> değer, negatif olan yer kalır."""
    def f(p):
        d = field(p) - thickness
        for c in cuts:
            d = smax(d, c(p), 0.004)
        return d
    return f


# ---------- Gövde ----------

def body():
    def field(p):
        d = smin(torso(p), arm(p), 0.035)
        d = smin(d, leg(p), 0.03)
        return smin(d, neck(p), 0.03)

    def paint(c, n):
        if c.z < 1.03 and abs(c.x) < 0.24 and c.z > 0.70:
            return "kumas_koyu"
        return "ten"
    s = 0.0085
    lo, hi = (-0.60, -0.17, 0.20), (0.60, 0.20, 1.625)
    b = surface("Body", field, lo, hi, s, 4200, paint)
    f = surface("Boots", boot, (-0.24, -0.22, -0.01), (0.24, 0.12, 0.40), 0.007, 1100,
                lambda c, n: "deri_koyu" if c.z < 0.028 else "deri")
    p = Parts()
    for s_ in (1, -1):
        hand(p, s_)
        for z, r in ((0.345, 0.069), (0.215, 0.064)):    # çizme kayışları
            t = (KNEE.z - z) / (KNEE.z - ANKLE.z)
            c = KNEE.lerp(ANKLE, t)
            p.lathe([(r - 0.012, -0.013), (r, -0.010), (r, 0.010), (r - 0.012, 0.013)], 10, "deri_acik", Matrix.Translation((s_ * c.x, c.y + 0.004, z)))
    return [b, f, p.build("Hands")]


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
        q = Parts()
        q.box(c, size, mat, rot, taper, bevel)
        p.add(q.v, q.f, mat, m)
    put((0.000, 0.012, 0.000), (0.052, 0.052, 0.040))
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
    return [h, p.build("Eyes")]


def wave(p, f, k):
    return np.sin(p[..., 0] * f + p[..., 1] * f * 0.6) * np.cos(p[..., 2] * f * 0.9 + p[..., 1] * f * 0.5) * k


def hair():
    def field(p):
        q = sym(p)
        front = q[..., 1]
        line = 1.760 + np.clip(-front - 0.03, 0, 1) * 0.12 - np.clip(front + 0.02, 0, 0.09) * 1.35
        top = np.clip((q[..., 2] - 1.72) / 0.09, 0, 1)
        line = line + 0.010 - 0.016 * np.clip(1 - q[..., 0] / 0.030, 0, 1) * (front < 0)     # alında V
        rise = np.clip((q[..., 2] - line) / 0.030, 0, 1)
        lock = np.abs(np.sin(p[..., 0] * 62 + np.sin(p[..., 1] * 40) * 0.8)) * 0.010                # öne taranmış tutamlar
        d = skull(p) - (0.003 + (0.004 + 0.016 * top + lock * top) * rise)
        return smax(d, line - q[..., 2], 0.004)
    return surface("A1_Hair", field, (-0.125, -0.15, 1.60), (0.125, 0.16, 1.88), 0.0042, 900, lambda c, n: "sac")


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


def bracer(p, mat, trim, strap, plate=None):
    for s in (1, -1):
        m = limb_frame(ELBOW, WRIST, s)
        L = 0.262
        p.lathe([(0.044, L * 0.26), (0.060, L * 0.27), (0.058, L * 0.55), (0.046, L * 0.92), (0.036, L * 0.95)], 10, mat, m)
        for t, r in ((0.29, 0.064), (0.90, 0.050)):
            p.lathe([(r - 0.012, L * t - 0.010), (r, L * t - 0.007), (r, L * t + 0.007), (r - 0.012, L * t + 0.010)], 10, trim, m)
        for t, r in ((0.48, 0.0615), (0.68, 0.0565)):
            p.lathe([(r - 0.012, L * t - 0.008), (r, L * t - 0.006), (r, L * t + 0.006), (r - 0.012, L * t + 0.008)], 10, strap, m)
        if plate:   # dış yüzde plaka
            rows = []
            for t, r, w in ((0.24, 0.066, 0.030), (0.40, 0.069, 0.036), (0.70, 0.061, 0.030), (0.93, 0.053, 0.020)):
                rows.append([(-s * (r + o), k * w, L * t) for o, k in ((-0.012, -1), (0.002, -0.6), (0.010, 0), (0.002, 0.6), (-0.012, 1))])
            p.loft(rows, plate, m)


def pauldron(p, side, mat, trim, layers=3, size=1.0, stud=None, spike=False):
    """Omuzdan aşağı kat kat inen plakalar. Kol ile döner."""
    m = limb_frame(SHOULDER, ELBOW, side)
    side = -side                             # takımın X ekseni solda içeri, sağda dışarı bakar
    for k in range(layers):
        z = -0.055 + 0.050 * k
        r = (0.105 - 0.009 * k) * size
        rows = []
        for dz, rr in ((-0.040 if k == 0 else -0.012, 0.52 if k == 0 else 0.92), (-0.012, 0.92 if k == 0 else 0.97), (0.030, 1.03), (0.056, 1.08), (0.056, 1.02), (0.0, 0.88 if k else 0.80)):
            ring = []
            for i in range(9):   # dışa bakan 230 derecelik yay
                a = math.radians(-115 + 230 * i / 8)
                ring.append((side * math.cos(a) * r * rr, math.sin(a) * r * rr, z + dz))
            rows.append(ring)
        p.loft(rows, mat, m)
        edge = []
        for rr, dz in ((1.05, 0.048), (1.12, 0.050), (1.12, 0.060), (1.05, 0.062)):
            edge.append([(side * math.cos(a) * r * rr, math.sin(a) * r * rr, z + dz) for a in (math.radians(-117 + 234 * i / 8) for i in range(9))])
        p.loft(edge, trim, m)
    if stud:
        for i in range(5):
            a = math.radians(-80 + 40 * i)
            r = 0.105 * size * 1.0
            d = Vector((side * math.cos(a), math.sin(a), 0))
            p.lathe([(0.011, -0.004), (0.008, 0.006), (0, 0.010 if not spike else 0.034)], 6, stud,
                    m @ Matrix.Translation(d * r + Vector((0, 0, -0.040))) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4())


def greave(p, mat, trim):
    for s in (1, -1):
        m = limb_frame(KNEE, ANKLE, s)
        rows = []
        for z, r, w in ((-0.075, 0.050, 0.020), (-0.035, 0.074, 0.046), (0.02, 0.078, 0.052), (0.07, 0.072, 0.056), (0.20, 0.076, 0.060), (0.34, 0.066, 0.050), (0.385, 0.072, 0.052)):
            rows.append([(-w, -0.012, z), (-w * 0.94, -r * 0.62, z), (-w * 0.42, -r * 0.98, z), (0, -r * 1.16, z), (w * 0.42, -r * 0.98, z), (w * 0.94, -r * 0.62, z), (w, -0.012, z)])
        p.loft(rows, mat, m)
        p.lathe([(0.030, 0), (0.026, 0.010), (0.010, 0.016), (0, 0.022)], 8, trim, m @ Matrix.Translation((0, -0.082, -0.006)) @ Matrix.Rotation(math.pi / 2, 4, "X"))
        for z in (0.105, 0.345):
            p.lathe([(0.050, z - 0.010), (0.070, z - 0.008), (0.070, z + 0.008), (0.050, z + 0.010)], 10, trim, m)


# ---------- Seviye 1: Savaşçı ----------

def tier1():
    p = Parts()
    belt(p, "deri", "deri_koyu", "demir")
    skirt(p, ["deri", "deri_koyu", "deri_acik"], "demir")
    bracer(p, "deri", "deri_koyu", "deri_acik")
    # Tek omuzda deri omuzluk (balta kolu)
    pauldron(p, -1, "deri", "deri_koyu", 3, 1.0, "demir")
    harness = p.build("A1_Leather")

    def strap(sign):
        # Omuzdan karşı kalçaya inen kayış: gövde kabuğunun eğik düzlemle kesilmiş dilimi
        n = Vector((0.62 * sign, 0, 0.785)).normalized()

        def f(q):
            d = q[..., 0] * n.x + (q[..., 2] - 1.290) * n.z
            return np.abs(d) - 0.026
        return f
    straps = surface("A1_Straps", lambda q: np.minimum(shell(torso, 0.011, strap(1), lambda q: 1.05 - q[..., 2])(q), shell(torso, 0.015, strap(-1), lambda q: 1.05 - q[..., 2])(q)),
                     (-0.26, -0.18, 1.02), (0.26, 0.20, 1.60), 0.006, 1500, lambda c, n: "deri_koyu")
    p = Parts()
    y = ring_points(torso, 1.290, 16, 0.013)[12].y
    m = Matrix.Translation((0, y - 0.004, 1.290)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    p.lathe([(0.050, -0.004), (0.050, 0.008), (0.042, 0.013), (0.034, 0.008), (0.022, 0.006), (0.014, 0.014), (0, 0.017)], 8, "demir", m, 0.5)
    return [harness, straps, p.build("A1_Ring"), hair()]


# ---------- Seviye 2: Zırhlı Gladyatör ----------

def cuirass(name, thickness, paint, low=1.045, target=1500, muscle=False):
    def field(p):
        q = sym(p)
        d = torso(p) - thickness
        if muscle:
            d = smin(d, ell(q, (0.080, -0.082, 1.372), (0.080, 0.052, 0.056)), 0.012)
            for z in (1.215, 1.150):
                d = smin(d, ell(q, (0.034, -0.098, z), (0.030, 0.018, 0.026)), 0.008)
        else:
            d = smin(d, cone(q, (0, -0.128, 1.42), (0, -0.108, 1.10), 0.016, 0.012), 0.02)    # ortada sırt
        neckline = ell(q, (0, -0.030, 1.560), (0.108, 0.130, 0.105))
        d = smax(d, -neckline, 0.006)
        armhole = np.linalg.norm(q - np.array([0.240, 0.02, 1.440], dtype=np.float32), axis=-1) - 0.088
        d = smax(d, -armhole, 0.006)
        return smax(d, low - q[..., 2], 0.004)
    return surface(name, field, (-0.27, -0.21, 1.02), (0.27, 0.20, 1.60), 0.006, target, paint)


def helmet_closed():
    """Kapalı gladyatör miğferi: göz ızgarası, geniş siperlik, tepede madeni ibik."""
    def field(p):
        q = sym(p)
        d = ell(q, (0, 0.012, 1.722), (0.106, 0.128, 0.120))
        d = smin(d, box(q, (0, -0.010, 1.650), (0.092, 0.104, 0.080), 0.055), 0.03)
        d = smin(d, cone(q, (0, -0.118, 1.690), (0, -0.100, 1.590), 0.014, 0.016), 0.02)      # yüz sırtı
        d = smax(d, 1.572 + np.clip(q[..., 1], 0, 1) * 0.25 - q[..., 2], 0.005)
        slit = box(q, (0.042, -0.115, 1.700), (0.032, 0.050, 0.0105), 0.005)                  # göz yarığı
        d = smax(d, -slit, 0.003)
        for k in range(3):                                                                    # nefes yarıkları
            d = smax(d, -box(q, (0.028 + 0.017 * k, -0.110, 1.638 + 0.003 * k), (0.0042, 0.050, 0.024), 0.002), 0.002)
        return d

    def paint(c, n):
        if abs(c.x) < 0.080 and abs(c.z - 1.700) < 0.0125 and c.y > -0.118 and abs(n.z) > 0.6:
            return "demir"
        return "celik_koyu"
    h = surface("A2_Helmet", field, (-0.13, -0.16, 1.555), (0.13, 0.16, 1.86), 0.0040, 1900, paint)
    p = Parts()
    # Yarığın arkası karanlık
    p.box((0, -0.066, 1.670), (0.130, 0.050, 0.100), "goz")
    # Kaş siperliği
    rows = []
    for i in range(13):
        a = math.radians(-105 + 210 * i / 12)
        d = Vector((math.sin(a), -math.cos(a), 0))
        c = Vector((0, 0.012, 1.728))
        e = Vector((d.x * 0.104, d.y * 0.127, 0))
        out = 0.036 * max(0.25, math.cos(a * 0.75))
        rows.append([c + e * 0.95 + Vector((0, 0, -0.004)), c + e + d * out + Vector((0, 0, -0.012)), c + e + d * out + Vector((0, 0, -0.005)), c + e * 0.95 + Vector((0, 0, 0.010))])
    p.loft(rows, "bronz")
    # İbik
    rows = []
    for i in range(12):
        a = math.radians(-62 + 178 * i / 11)
        d = Vector((0, math.sin(a), math.cos(a)))
        c = Vector((0, 0.012 + d.y * 0.124, 1.722 + d.z * 0.116))
        hgt = 0.050 * math.sin(math.pi * min(1, (i + 1.2) / 12.4)) + 0.006
        rows.append([c + Vector((0.013, 0, 0)) - d * 0.010, c + Vector((0.009, 0, 0)) + d * hgt * 0.5, c + d * hgt, c + Vector((-0.009, 0, 0)) + d * hgt * 0.5, c + Vector((-0.013, 0, 0)) - d * 0.010])
    p.loft(rows, "bronz")
    p.lathe([(0.086, 1.566), (0.098, 1.570), (0.098, 1.584), (0.086, 1.588)], 14, "bronz", Matrix.Translation((0, 0.000, 0)), squash=1.08)
    return [h, p.build("A2_HelmetTrim")]


def tier2():
    plate = cuirass("A2_Cuirass", 0.018, lambda c, n: "demir" if c.z < 1.075 else "celik_koyu")
    p = Parts()
    belt(p, "deri_koyu", "demir", "celik_koyu", z=1.030)
    skirt(p, ["deri_koyu", "demir"], "celik_koyu", count=16)
    bracer(p, "deri_koyu", "demir", "deri", "celik_koyu")
    for s in (1, -1):
        pauldron(p, s, "celik_koyu", "bronz", 3, 1.12, "bronz")
    greave(p, "celik_koyu", "bronz")
    gorget(p, "demir", "bronz")
    return [plate, p.build("A2_Plates")] + helmet_closed()


def gorget(p, mat, trim):
    p.lathe([(0.076, 1.470), (0.118, 1.482), (0.106, 1.510), (0.088, 1.540), (0.080, 1.540)], 12, mat, Matrix.Translation((0, 0.026, 0)), squash=0.96)
    p.lathe([(0.080, 1.534), (0.093, 1.536), (0.093, 1.546), (0.080, 1.548)], 12, trim, Matrix.Translation((0, 0.026, 0)), squash=0.96)


# ---------- Seviye 3: Şampiyon ----------

def helmet_open():
    """Yanaklıklı, yüzü açık miğfer ve kırmızı sorguç."""
    def field(p):
        q = sym(p)
        d = smin(skull(p) - 0.017, ell(q, (0, 0.016, 1.735), (0.100, 0.122, 0.112)), 0.02)
        opening = box(q, (0, -0.120, 1.640), (0.050, 0.095, 0.092), 0.030)
        d = smax(d, -opening, 0.004)
        cheek = 1.600 + np.clip(q[..., 1] + 0.005, 0, 1) * 1.6                 # yanaklık ensede yükselir
        d = smax(d, np.minimum(cheek, 1.665) - q[..., 2], 0.004)
        nose = box(q, (0, -0.112, 1.700), (0.0085, 0.012, 0.036), 0.004)       # burunluk
        return smin(d, nose, 0.006)
    h = surface("A3_Helmet", field, (-0.13, -0.16, 1.57), (0.13, 0.16, 1.87), 0.0040, 1700, lambda c, n: "bronz" if c.z < 1.742 else "altin")
    p = Parts()
    rows = []
    for i in range(13):
        a = math.radians(-100 + 200 * i / 12)
        d = Vector((math.sin(a), -math.cos(a), 0))
        c = Vector((0, 0.016, 1.742 + 0.012 * math.cos(a)))
        e = Vector((d.x * 0.100, d.y * 0.122, 0))
        rows.append([c + e * 0.94 + Vector((0, 0, -0.012)), c + e * 1.05 + Vector((0, 0, -0.012)), c + e * 1.07 + Vector((0, 0, 0.003)), c + e * 0.94 + Vector((0, 0, 0.016))])
    p.loft(rows, "altin")
    # Sorguç: yuva ve kabaran tüyler
    base, plume = [], []
    for i in range(15):
        a = math.radians(-50 + 190 * i / 14)
        d = Vector((0, math.sin(a), math.cos(a)))
        c = Vector((0, 0.016 + d.y * 0.119, 1.735 + d.z * 0.109))
        base.append([c + Vector((x, 0, 0)) + d * h_ for x, h_ in ((0.012, -0.008), (0.010, 0.012), (-0.010, 0.012), (-0.012, -0.008))])
        hgt = 0.078 * (0.55 + 0.45 * math.sin(math.pi * (i + 1) / 16)) + (0.008 if i % 2 else 0)
        plume.append([c + Vector((x, 0, 0)) + d * h_ for x, h_ in ((0.008, 0.008), (0.017, hgt * 0.55), (0.012, hgt * 0.92), (0, hgt), (-0.012, hgt * 0.92), (-0.017, hgt * 0.55), (-0.008, 0.008))])
    p.loft(base, "altin")
    p.loft(plume, "kirmizi")
    return [h, p.build("A3_Crest")]


def cape():
    p = Parts()
    cols, rows = 10, 7
    verts = []
    for k in range(rows + 1):
        t = k / rows
        for i in range(cols + 1):
            u = i / cols * 2 - 1
            x = u * (0.185 + 0.095 * t)
            y = 0.176 + 0.085 * math.sqrt(t) - 0.060 * u * u * (1 - 0.6 * t) + 0.016 * math.sin(i * 2.1) * t
            z = 1.520 - 0.035 * u * u - 0.90 * t + 0.012 * (i % 2) * t
            verts.append((x, y, z))
    n = len(verts)
    verts += [(x, y - 0.007, z) for x, y, z in verts]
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
    return p.build("A3_Cape")


def tier3():
    plate = cuirass("A3_Cuirass", 0.017, lambda c, n: "bronz" if c.z < 1.085 else "altin", muscle=True, target=1900)
    p = Parts()
    belt(p, "deri_koyu", "altin", "altin", z=1.030)
    skirt(p, ["kirmizi", "deri_koyu"], "altin", count=18, length=0.32)
    bracer(p, "deri_koyu", "altin", "deri", "bronz")
    for s in (1, -1):
        pauldron(p, s, "bronz", "altin", 3, 1.18, "altin", spike=True)
        # Pelerin tokası
        p.lathe([(0.026, -0.006), (0.026, 0.006), (0.018, 0.012), (0, 0.015)], 8, "altin", Matrix.Translation((s * 0.118, -0.075, 1.468)) @ Matrix.Rotation(math.radians(62), 4, "X"))
    greave(p, "bronz", "altin")
    gorget(p, "deri_koyu", "altin")
    return [plate, p.build("A3_Plates"), cape()] + helmet_open()


# ---------- Balta ----------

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
    return p.build("Axe")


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
    out = step(-0.055, 0.060, along + (q.x - SHOULDER.x) * 0.25) * step(0.150, 0.200, q.x + max(0, q.z - 1.44) * 0.5)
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
    """Kemer ve göğüs gövdeyle, kolluk ve omuzluk kendi kemiğiyle, etek yarı yarıya bacakla döner."""
    q = Vector((abs(v.x), v.y, v.z))
    side = "Left" if v.x >= 0 else "Right"
    if q.z > 1.10 and q.x > 0.125 and (q - SHOULDER).length < 0.24 and (q - ELBOW).length > 0.085 and (q - Vector((0.118, -0.075, 1.468))).length > 0.035:
        return {side + "UpperArm": 1.0}
    if q.x > 0.30 and q.z > 0.80:
        return {side + "LowerArm": 1.0}
    if q.z < 0.62:
        return {side + "LowerLeg": 1.0}
    if q.z < 1.0:
        k = (1 - step(0.72, 1.0, q.z)) * 0.80 * step(0.0, 0.09, q.x)
        return {"Hips": 1 - k, side + "UpperLeg": k}
    if q.z < 1.08:
        return {"Hips": 1.0}
    return {"Chest": 1.0}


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
    if name in ("Face", "Eyes", "Beard", "A1_Hair") or "Helmet" in name or "Crest" in name:
        return "Head"
    if name == "Axe":
        return "RightHand"
    if name == "Hands":
        return lambda v: {("Left" if v.x > 0 else "Right") + ("Hand" if v.z > 0.6 else "LowerLeg"): 1.0}
    if name in ("Body", "Boots"):
        return body_weights
    if name in ("A1_Straps", "A1_Ring", "A2_Cuirass", "A3_Cuirass"):
        return spine_weights
    if name == "A3_Cape":
        return cape_weights
    return plate_weights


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
                o.hide_render = not (t in (0, tier) or (t == "beard" and tier != 2))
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
        "yuz": dict(tier=1, cam=(0.12, -0.75, 1.70), look=(0, 0, 1.67), fov=32, size=(800, 800)),
        "yuz3": dict(tier=3, cam=(-0.15, -0.75, 1.72), look=(0, 0, 1.67), fov=36, size=(800, 800)),
        "boy1": dict(tier=1, cam=(0.9, -2.6, 1.3), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=0),
        "boy2": dict(tier=2, cam=(0.9, -2.6, 1.3), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=1),
        "boy3": dict(tier=3, cam=(0.9, -2.6, 1.3), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=3),
        "arka3": dict(tier=3, cam=(-1.2, 2.4, 1.5), look=(0, 0, 0.95), fov=45, size=(700, 1000), sh=3),
        "vurus": dict(tier=1, right=(0.04, 0.06, 0.68), cam=(0.0, -1.6, 1.6)),
        "ustten": dict(tier=1, right=(0.16, 0.70, -0.06), cam=(0.0, -1.6, 1.6), look=(0, 0, 1.6), fov=70),
        "sagdan": dict(tier=2, right=(-0.48, 0.10, 0.16), cam=(0.0, -1.6, 1.6), fov=60, sh=2),
        "soldan": dict(tier=2, right=(0.58, 0.10, 0.04), cam=(0.0, -1.6, 1.6), fov=70),
        "gard": dict(tier=3, left=(-0.08, 0.35, 0.35), cam=(0.0, -1.6, 1.6), sh=3),
    }.items():
        if todo is None or name in todo:
            shot(name + ".png", **kw)


def main():
    ortak.reset()
    parts = {0: body() + face() + [axe()], "beard": [beard()], 1: tier1(), 2: tier2(), 3: tier3()}
    every = [o for objs in parts.values() for o in objs]
    ortak.unwrap(every, 0.002)
    path = os.path.join(ortak.ART, "Warrior", "Warrior")
    base = parts[0]
    ortak.bake([(base, [])] + [(parts["beard"], base)] + [(parts[k], base) for k in (1, 2, 3)], 2048, path, SAMPLES)
    ortak.finish(every, "Warrior", path)
    rig = skeleton()
    for o in every:
        bind(o, rig, rule_for(o.name))
    ortak.export([rig] + every, path + ".fbx")
    for k, objs in parts.items():
        print(k, ortak.tris(objs), "üçgen")
    if PREVIEW:
        previews(rig, parts, os.path.join(ortak.ART, "Weapons", "Shields.fbx"))


if __name__ == "__main__":
    main()
