"""Arena halkının tarzında low-poly dövüşçüler ve silahları: düz renkli, köşeli yüzler, tek palet.

python arena.py <kaynak klasörü> [Warrior Gladiator Spearman Daggers Hammerer]
Kaynak klasöründe Quaternius'un CC0 animasyonları: UAL1.glb, UAL2.glb (bkz. Assets/Art/KAYNAKLAR.md).
Biçim dili Assets/Scripts/Arena/ArenaCrowd.cs'ten gelir: 7-8 köşeli gövde ve kafa, kutu burun ve göz, parlamayan renk.
Ortam: BLEND=klasör önizleme için .blend de kaydeder.
"""
import json
import math
import os
import sys

import ortak
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

import hareketler
import iskelet as rigging

J, S = rigging.J, rigging.S
ARMS = "Assets/Art/Weapons/Arms"

# ad: (sRGB renk, metal, pürüzsüzlük). İlk 16 renk seyircilerin paletiyle aynı (ArenaAssetBaker.BakeCrowdPalette).
PALETTE = {
    "krem": ((.86, .80, .68), 0, .05), "keten": ((.78, .70, .56), 0, .05), "kirmizi": ((.66, .20, .15), 0, .05), "hardal": ((.76, .52, .20), 0, .05),
    "mavi": ((.28, .40, .52), 0, .05), "zeytin": ((.42, .46, .26), 0, .05), "kiremit": ((.58, .36, .22), 0, .05), "mor": ((.46, .26, .38), 0, .05),
    "beyaz": ((.90, .87, .80), 0, .05), "deri": ((.36, .29, .24), 0, .08), "ten1": ((.88, .67, .50), 0, .05), "ten2": ((.76, .54, .38), 0, .05),
    "ten3": ((.56, .37, .25), 0, .05), "ten4": ((.40, .26, .18), 0, .05), "siyah": ((.13, .09, .07), 0, .05), "kumral": ((.36, .22, .12), 0, .05),
    "kirmizi2": ((.50, .13, .10), 0, .05), "deri2": ((.46, .28, .16), 0, .10), "deri3": ((.25, .16, .11), 0, .10),
    "bronz": ((.80, .55, .25), .25, .45), "bronz2": ((.60, .38, .17), .25, .40), "celik": ((.66, .68, .72), .30, .50), "celik2": ((.42, .44, .50), .30, .42),
    "altin": ((.92, .70, .28), .25, .50), "demir": ((.27, .28, .33), .30, .40), "gri": ((.55, .54, .52), 0, .05), "mor2": ((.33, .16, .36), 0, .05), "ten5": ((.86, .60, .47), 0, .05), "ahsap": ((.55, .37, .21), 0, .08), "ahsap2": ((.40, .25, .14), 0, .08), "mavi2": ((.17, .26, .38), 0, .05),
}
NAMES = list(PALETTE)
GRID = 6


def lerp(a, b, k):
    return a + (b - a) * k


class Figure:
    """Düz renkli kapalı parçalar. Her köşenin kemik payı parçayı eklerken verilir."""

    def __init__(self):
        self.v, self.f, self.c, self.w = [], [], [], []

    def add(self, verts, faces, color, bone):
        """color: ad ya da yüz başına ad listesi; bone: ad ya da nokta -> {kemik: pay}."""
        base = len(self.v)
        for p in verts:
            p = Vector(p)
            self.v.append(p)
            self.w.append(bone(p) if callable(bone) else {bone: 1.0})
        for i, f in enumerate(faces):
            self.f.append([base + k for k in f])
            self.c.append(color if isinstance(color, str) else color[i])

    def loft(self, rings, color, bone):
        n = len(rings[0])
        faces, colors = [], []
        for k in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                faces.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
                colors.append(color if isinstance(color, str) else color(k, i))
        for cap, k in ((tuple(range(n))[::-1], 0), (tuple((len(rings) - 1) * n + i for i in range(n)), len(rings) - 2)):
            faces.append(cap)
            colors.append(color if isinstance(color, str) else color(k, 0))
        self.add([p for r in rings for p in r], faces, colors, bone)

    def lathe(self, at, profile, n, color, bone, squash=1.0, rot=None, phase=.5):
        """profile: (yarıçap, yükseklik); at'ten yukarı."""
        q = rot or Quaternion()
        self.loft([[Vector(at) + q @ Vector((max(r, .001) * math.sin(a), -max(r, .001) * math.cos(a) * squash, z))
                    for a in (2 * math.pi * (i + phase) / n for i in range(n))] for r, z in profile], color, bone)

    def tube(self, a, b, profile, n, color, bone, squash=1.0):
        """profile: (yarıçap, a'dan b'ye oran)."""
        a, b = Vector(a), Vector(b)
        d = b - a
        self.lathe(a, [(r, t * d.length) for r, t in profile], n, color, bone, squash, Vector((0, 0, 1)).rotation_difference(d))

    def box(self, center, size, color, bone, rot=None, taper=1.0):
        x, y, z = (s / 2 for s in size)
        q = rot or Quaternion()
        ring = [(-x, -y), (x, -y), (x, y), (-x, y)]
        self.loft([[Vector(center) + q @ Vector((px * k, py * k, h)) for px, py in ring] for h, k in ((-z, 1), (z, taper))], color, bone)

    def slab(self, outline, width, color, bone, at=(0, 0, 0), axis="X"):
        """outline: yandan görünüş (y, z) noktaları; x yönünde width kalınlıkta."""
        o = Vector(at)

        def ring(x):
            return [o + (Vector((x, y, z)) if axis == "X" else Vector((y, x, z))) for y, z in outline]
        self.loft([ring(-width / 2), ring(width / 2)], color, bone)

    def build(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([tuple(p) for p in self.v], [], self.f)
        uv = mesh.uv_layers.new(name="UV")
        for poly, color in zip(mesh.polygons, self.c):
            i = NAMES.index(color)
            for k in poly.loop_indices:
                uv.data[k].uv = ((i % GRID + .5) / GRID, 1 - (i // GRID + .5) / GRID)
        o = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(o)
        for bone in sorted({b for w in self.w for b in w}):
            g = o.vertex_groups.new(name=bone)
            for i, w in enumerate(self.w):
                if w.get(bone, 0) > .01:
                    g.add([i], w[bone], "REPLACE")
        ortak.activate([o])
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        mesh.polygons.foreach_set("use_smooth", [False] * len(mesh.polygons))
        return o


def paint(objs, path):
    """Palet dokusu: her renk düz bir kare."""
    from PIL import Image
    cell = 16
    color = np.zeros((GRID * cell, GRID * cell, 3), np.uint8)
    mask = np.zeros((GRID * cell, GRID * cell, 4), np.uint8)
    for i, (c, metal, smooth) in enumerate(PALETTE.values()):
        y, x = i // GRID * cell, i % GRID * cell
        color[y:y + cell, x:x + cell] = [round(k * 255) for k in c]
        mask[y:y + cell, x:x + cell] = [round(metal * 255)] * 3 + [round(smooth * 255)]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(color).save(path + "_D.png")
    Image.fromarray(mask).save(path + "_M.png")
    ortak.finish(objs, os.path.basename(path), path)


# ---------- Gövde ----------

def at(bone, end=0):
    return Vector(J[bone][end]) * S


def spine(p):
    """Gövde yükseldikçe kemikten kemiğe geçer."""
    order = ["Hips", "Spine", "Spine1", "Chest"]
    zs = [at(b)[2] + .05 for b in order]
    for i in range(3, 0, -1):
        if p.z >= zs[i]:
            return {order[i]: 1.0}
        if p.z >= zs[i - 1]:
            k = (p.z - zs[i - 1]) / (zs[i] - zs[i - 1])
            return {order[i - 1]: 1 - k, order[i]: k}
    return {"Hips": 1.0}


def cloth(top, bottom):
    def share(p):
        t = min(max((top - p.z) / (top - bottom), 0), 1) * .96
        left = min(max(.5 + p.x / .16, 0), 1)
        return {"Hips": 1 - t, "LeftUpperLeg": t * left, "RightUpperLeg": t * (1 - left)}
    return share


def legs(f, skin, greave, trim, k=1.0):
    for s in ("Left", "Right"):
        hip, knee, ankle, ball, toe = at(s + "UpperLeg"), at(s + "LowerLeg"), at(s + "Foot"), at(s + "Toes"), at(s + "Toes", 1)
        f.tube(hip, knee, [(.050 * k, .22), (.080 * k, .52), (.066 * k, 1.03)], 6, skin, s + "UpperLeg")
        f.tube(knee + Vector((0, 0, .03)), ankle, [(.060 * k, 0), (.070 * k, .30), (.045 * k, .95)], 6, skin, s + "LowerLeg")
        f.tube(lerp(knee, ankle, .02), lerp(knee, ankle, .90), [(.073 * k, 0), (.082 * k, .32), (.057 * k, 1)], 6, greave, s + "LowerLeg")
        f.lathe(knee + Vector((0, -.052 * k, -.015)), [(.030, -.045), (.052 * k, 0), (.028, .05)], 6, trim, s + "LowerLeg", .6)
        yaw = Vector((0, -1, 0)).rotation_difference(Vector((toe.x - ankle.x, toe.y - ankle.y, 0)).normalized())
        f.box((lerp(ankle, ball, .45).x, lerp(ankle, ball, .45).y + .005, .048), (.088, .17, .085), "deri3", s + "Foot", yaw, .82)
        f.box((lerp(ball, toe, .45).x, lerp(ball, toe, .45).y, .032), (.092, .10, .055), "deri3", s + "Toes", yaw, .85)


def arm(f, s, skin, bracer, k=1.0, sleeve=None):
    a, b, c = at(s + "UpperArm"), at(s + "LowerArm"), at(s + "Hand")
    f.tube(lerp(a, b, -.16), b, [(.050 * k, 0), (.078 * k, .20), (.068 * k, .55), (.050 * k, 1.03)], 6, skin, s + "UpperArm")
    f.tube(b, c, [(.049 * k, -.05), (.056 * k, .25), (.036 * k, 1.05)], 6, skin, s + "LowerArm")
    f.tube(b, c, [(.058 * k, .30), (.062 * k, .36), (.047 * k, .92), (.050 * k, .97)], 6, bracer, s + "LowerArm")
    if sleeve:
        f.tube(lerp(a, b, -.20), b, [(.060 * k, 0), (.090 * k, .20), (.092 * k, .52)], 6, sleeve, s + "UpperArm")
    along, thumb, back = rigging.hand_axes(s)
    frame = Matrix((along, back.cross(along) if back.cross(along).dot(thumb) > 0 else along.cross(back), back)).transposed()
    if frame.determinant() < 0:
        frame = Matrix((along, thumb, along.cross(thumb))).transposed()
    q = frame.to_quaternion()
    palm = rigging.grip_point(s)
    f.tube(c, palm, [(.036, -.1), (.040, .6)], 6, skin, s + "Hand")
    f.box(palm, (.088, .098, .082), skin, s + "Hand", q, .9)


def head(f, skin, hair, beard=True):
    z, y = at("Head")[2] - .030, -.018
    f.tube(at("Neck") - Vector((0, 0, .06)), (0, y, z + .07), [(.098, 0), (.076, .5), (.072, 1)], 7, skin, "Neck")
    f.lathe((0, y, z), [(.066, 0), (.094, .035), (.113, .125), (.106, .20), (.05, .245)], 8, skin, "Head")
    f.box((0, y - .118, z + .112), (.032, .040, .060), skin, "Head", taper=.6)
    for s in (-1, 1):
        f.box((s * .044, y - .104, z + .142), (.034, .020, .018), "beyaz", "Head")
        f.box((s * .042, y - .111, z + .142), (.016, .014, .018), "siyah", "Head")
        f.box((s * .046, y - .110, z + .164), (.056, .024, .014), hair, "Head", Quaternion((0, 1, 0), math.radians(-14 * s)))
    if beard:
        f.lathe((0, y - .012, z - .045), [(.030, 0), (.078, .035), (.112, .110)], 8, hair, "Head")
        f.box((0, y - .114, z + .076), (.082, .026, .020), hair, "Head", taper=.7)
    return z, y


def crest(f, z, y, color, holder, height=.10, width=.034):
    """Önden arkaya tepelik: düz dilimler."""
    cy, cz, r = y + .012, z + .165, .160

    def arc(radius, first, last, n=9):
        return [(cy + math.sin(a) * radius, cz + math.cos(a) * radius) for a in (math.radians(lerp(first, last, i / (n - 1))) for i in range(n))]
    f.slab(arc(r + .012, -58, 128) + arc(r + height, -50, 118)[::-1], width, color, "Head")
    f.slab(arc(r - .02, -62, 132) + arc(r + .022, -62, 132)[::-1], width * 1.6, holder, "Head")


def skirt(f, color, hem=None, wide=.262, low=.615, squash=.86):
    f.lathe((0, .008, 0), [(wide, low), (lerp(wide, .172, .55), .84), (.172, 1.05), (.10, 1.06)], 8, color, cloth(1.0, low + .02), squash)
    if hem:
        f.lathe((0, .008, 0), [(wide + .006, low - .003), (wide, low + .040), (wide - .06, low + .045)], 8, hem, cloth(1.0, low + .02), squash)


def torso(f, color, k=1.0, belly=0.0):
    f.lathe((0, .010 - belly * .3, 0), [(.165 * k + belly * .6, 1.00), (.172 * k + belly, 1.12), (.196 * k + belly * .7, 1.25), (.226 * k, 1.37), (.205 * k, 1.45),
                          (.120 * k, 1.525), (.075 * k, 1.545)], 8, color, spine, .78)


def belt(f, color, buckle, k=1.0, belly=0.0):
    f.lathe((0, .010 - belly * .3, 0), [(.190 * k + belly * .7, 1.035), (.194 * k + belly * .8, 1.115), (.15 * k, 1.12)], 8, color, spine, .82)
    f.box((0, -.158 * k - belly * .95, 1.075), (.085, .032, .080), buckle, spine, taper=.85)


def strap(f, color, k=1.0, tilt=-33):
    f.lathe((0, .008, 1.300), [(.222 * k, -.030), (.232 * k, 0), (.222 * k, .030)], 8, color, spine, .82, Quaternion((0, 1, 0), math.radians(tilt)))


def pauldron(f, s, color, trim, k=1.0, count=3):
    a, b = at(s + "UpperArm"), at(s + "LowerArm")
    for i in range(count):
        t = -.24 + i * .26
        radius = (.112 - .004 * abs(i - 1)) * k
        f.tube(lerp(a, b, t), lerp(a, b, t + .30), [(radius * .72, 0), (radius, .35), (radius * .98, 1)], 6, trim if i % 2 else color, s + "UpperArm")


def hood(f, z, y, color, inner=None):
    """Yüzü açıkta bırakan kukuleta ve omuzlara inen etek."""
    f.lathe((0, .012, 0), [(.232, 1.395), (.205, 1.475), (.120, 1.565), (.09, 1.575)], 8, color, "Chest", .84)
    back = [(y + .02, -.06), (y + .125, -.02), (y + .152, .13), (y + .120, .25), (y + .020, .318), (y - .090, .275), (y - .142, .215), (y - .118, .190), (y - .02, .215), (y + .03, .10), (y + .01, .0)]
    f.slab(back, .10, color, "Head", (0, 0, z))
    for s in (-1, 1):
        f.loft([[Vector((s * x, yy * k + y * (1 - k), z + zz * k2)) for yy, zz in back] for x, k, k2 in ((.05, 1, 1), (.105, .97, .95), (.142, .72, .80))], color, "Head")


def cape(f, color, trim):
    def share(p):
        t = min(max((1.45 - p.z) / 1.05, 0), 1)
        left = min(max(.5 + p.x / .4, 0), 1)
        low = max(0, t - .45) * .9
        return {"Chest": (1 - t) ** 2, "Spine1": 2 * t * (1 - t), "Hips": t * t * (1 - low), "LeftUpperLeg": t * t * low * left, "RightUpperLeg": t * t * low * (1 - left)}
    rows = [(1.50, .17, .10), (1.38, .24, .19), (1.10, .27, .235), (.75, .33, .30), (.36, .38, .37)]
    f.loft([[(-w, y - .05, z), (-w * .4, y, z), (w * .4, y, z), (w, y - .05, z), (w, y - .025, z), (w * .4, y + .025, z), (-w * .4, y + .025, z), (-w, y - .025, z)]
            for z, w, y in rows], color, share)
    z, w, y = rows[-1]
    f.box((0, y + .004, z + .02), (w * 1.7, .052, .045), trim, share)


def warrior(boss=False):
    """Savaşçı: kırmızı tunik, deri göğüslük, açık yüzlü bronz miğfer, sakal. Patron Brutus: altın zırh, mor pelerin."""
    f = Figure()
    skin, hair = "ten2", "gri" if boss else "siyah"
    cloth1, plate, plate2, metal, metal2 = ("mor2", "altin", "bronz2", "altin", "bronz") if boss else ("kirmizi", "deri2", "deri3", "bronz", "bronz2")
    legs(f, skin, metal, metal2, 1.12 if boss else 1.0)
    f.lathe((0, .008, 0), [(.262, .615), (.215, .84), (.172, 1.05), (.10, 1.06)], 8, cloth1, cloth(1.0, .64), .86)
    f.lathe((0, .008, 0), [(.268, .612), (.262, .655), (.20, .66)], 8, "krem", cloth(1.0, .64), .86)
    f.lathe((0, .010, 0), [(.168, 1.02), (.172, 1.12), (.196, 1.25), (.226, 1.37), (.205, 1.45), (.120, 1.525), (.070, 1.54)], 8, cloth1, spine, .76)
    # Deri göğüslük, omuz askıları, kemer
    f.lathe((0, .010, 0), [(.176, 1.075), (.186, 1.13), (.212, 1.26), (.236, 1.355), (.222, 1.405), (.17, 1.41)], 8, plate, spine, .78)
    f.lathe((0, .010, 0), [(.190, 1.045), (.192, 1.115), (.15, 1.12)], 8, plate2, spine, .82)
    f.box((0, -.158, 1.08), (.085, .030, .085), "altin", spine, taper=.85)
    for s in (-1, 1):
        f.slab([(-.176, 1.350), (-.166, 1.420), (-.085, 1.508), (.075, 1.512), (.165, 1.420), (.165, 1.350), (.120, 1.350), (.050, 1.450), (-.060, 1.450), (-.120, 1.350)],
               .062, plate2, "Chest", (s * .100, 0, 0))
        f.lathe((s * .100, -.170, 1.375), [(.022, 0), (.016, .016)], 6, "altin", "Chest", rot=Quaternion((1, 0, 0), math.pi / 2))
    # Etek kayışları: deri şeritler, ucu bronz
    for i in range(8):
        a = 2 * math.pi * i / 8
        d = Vector((math.sin(a), -math.cos(a) * .86, 0))
        q = Quaternion((0, 0, 1), a) @ Quaternion((1, 0, 0), math.radians(-12))
        f.box(Vector((0, .008, .935)) + d * .206, (.088, .018, .23), plate, cloth(1.0, .64), q)
        f.box(Vector((0, .008, .815)) + d * .232, (.088, .024, .040), metal, cloth(1.0, .64), q)
    k = 1.22 if boss else 1.0
    arm(f, "Left", skin, plate, k, sleeve=cloth1)
    arm(f, "Right", skin, plate, k, sleeve=cloth1)
    if boss:
        cape(f, "mor2", "altin")
        pauldron(f, "Left", "altin", "bronz", 1.18)
    # Silah kolunda omuzluk
    a, b = at("RightUpperArm"), at("RightLowerArm")
    for t, r in ((-.24, .104 * k), (.02, .112 * k), (.26, .106 * k)):
        f.tube(lerp(a, b, t), lerp(a, b, t + .30), [(r * .72, 0), (r, .35), (r * .98, 1)], 6, metal if t != .02 else metal2, "RightUpperArm")
    z, y = head(f, skin, hair)
    f.lathe((0, y + .004, z), [(.132, .172), (.134, .225), (.112, .285), (.060, .325), (.01, .335)], 8, metal, "Head", 1.04)
    f.lathe((0, y + .002, z), [(.128, .166), (.142, .172), (.142, .200), (.128, .206)], 8, "altin", "Head", 1.05)
    for s in (-1, 1):       # yanaklıklar
        f.slab([(y - .092, .055), (y - .098, .125), (y - .062, .176), (y + .055, .176), (y + .045, .090), (y - .050, .030)], .020, metal, "Head", (s * .114, 0, z))
    f.box((0, y + .108, z + .100), (.190, .034, .170), metal, "Head", Quaternion((1, 0, 0), math.radians(12)))
    f.box((0, y + .142, z + .018), (.215, .060, .022), metal2, "Head", Quaternion((1, 0, 0), math.radians(-25)))
    crest(f, z, y, "mor" if boss else "kirmizi", "bronz2" if boss else "altin", .17 if boss else .10, .046 if boss else .034)
    return f


def gladiator(boss=False):
    """Zırhlı Gladyatör: iri, çıplak gövde, çelik kolluk, yüzü tamamen kapalı geniş siperli miğfer. Patron Drusus: baştan aşağı demir."""
    f = Figure()
    skin = "ten3"
    metal, metal2, cloth1, cloth2, gold = ("demir", "celik2", "kirmizi2", "deri3", "bronz") if boss else ("celik", "celik2", "mavi", "krem", "altin")
    legs(f, skin, metal, metal2, 1.22)
    f.lathe((0, .008, 0), [(.300, .640), (.265, .84), (.205, 1.05), (.10, 1.06)], 8, cloth1, cloth(1.0, .66), .88)
    f.box((0, -.252, .790), (.170, .024, .380), cloth2, cloth(1.0, .60), Quaternion((1, 0, 0), math.radians(-9)))
    f.box((0, -.288, .610), (.176, .028, .040), gold, cloth(1.0, .60), Quaternion((1, 0, 0), math.radians(-9)))
    f.lathe((0, .010, 0), [(.195, 1.02), (.200, 1.12), (.246, 1.25), (.296, 1.37), (.262, 1.46), (.150, 1.545), (.085, 1.56)], 8, skin, spine, .78)
    for s in (-1, 1):       # göğüs kasları, karın çizgileri
        f.box((s * .095, -.206, 1.350), (.178, .062, .125), skin, spine, Quaternion((0, 0, 1), math.radians(17 * s)) @ Quaternion((1, 0, 0), math.radians(-8)), .84)
        for k in range(2):
            f.box((s * .045, -.166 - .008 * k, 1.185 + .070 * k), (.076, .034, .058), skin, spine, taper=.84)
    f.lathe((0, .008, 0), [(.206, 1.000), (.222, 1.015), (.222, 1.130), (.200, 1.145)], 8, "bronz", spine, .86)
    f.lathe((0, -.188, 1.072), [(.052, 0), (.040, .022), (.010, .030)], 8, gold, spine, rot=Quaternion((1, 0, 0), math.pi / 2))
    if boss:                # perçinli demir göğüslük
        f.lathe((0, .008, 0), [(.232, 1.110), (.262, 1.24), (.312, 1.36), (.288, 1.455), (.17, 1.535), (.10, 1.545)], 8, "demir", spine, .82)
        f.box((0, -.262, 1.330), (.040, .030, .250), "celik2", spine)
        for s in (-1, 1):
            for z in (1.22, 1.32, 1.42):
                f.lathe((s * .085, -.236 - .012 * (z < 1.4), z), [(.016, 0), (.011, .014)], 6, "bronz", spine, rot=Quaternion((1, 0, 0), math.pi / 2))
        pauldron(f, "Left", "demir", "celik2", 1.42)
    # Çapraz kayış
    if not boss:
        f.lathe((0, .008, 1.300), [(.288, -.030), (.298, 0), (.288, .030)], 8, "deri3", spine, .80, Quaternion((0, 1, 0), math.radians(-33)))
    arm(f, "Left", skin, "deri2", 1.32)
    arm(f, "Right", skin, metal2, 1.32)
    a, b, c = at("RightUpperArm"), at("RightLowerArm"), at("RightHand")
    for i in range(4):
        t = -.26 + i * .27
        f.tube(lerp(a, b, t), lerp(a, b, t + .30), [(.090, 0), (.126 - .007 * i, .30), (.121 - .007 * i, 1)], 6, metal if i % 2 == 0 else metal2, "RightUpperArm")
    for i in range(3):
        t = .06 + i * .28
        f.tube(lerp(b, c, t), lerp(b, c, t + .30), [(.070, 0), (.089 - .008 * i, .30), (.085 - .008 * i, 1)], 6, metal if i % 2 else metal2, "RightLowerArm")
    # Sol omuzda galerus: dik duran omuz kalkanı
    if not boss:
        f.tube(at("LeftUpperArm") + Vector((-.03, 0, .075)), at("LeftUpperArm") + Vector((.115, 0, -.090)), [(.090, 0), (.145, .25), (.132, 1)], 6, "bronz", "LeftUpperArm")
    # Miğfer
    z, y = at("Head")[2] - .005, -.012
    f.tube(at("Neck") - Vector((0, 0, .04)), (0, y, z + .06), [(.088, 0), (.074, 1)], 7, skin, "Neck")
    f.lathe((0, y, z), [(.080, -.020), (.128, .020), (.138, .110), (.136, .200)], 8, metal, "Head", 1.04)
    f.lathe((0, y, z), [(.140, .195), (.215, .178), (.218, .192), (.142, .226)], 8, metal2, "Head", 1.10)
    f.lathe((0, y, z), [(.140, .215), (.128, .275), (.075, .325), (.01, .340)], 8, metal, "Head", 1.04)
    for s in (-1, 1):       # göz ızgarası
        f.box((s * .054, y - .132, z + .130), (.074, .024, .052), "siyah", "Head", Quaternion((0, 0, 1), math.radians(15 * s)))
        for k in range(2):
            f.box((s * (.040 + .030 * k), y - .143 + .006 * k, z + .130), (.009, .018, .054), gold, "Head")
    f.box((0, y - .142, z + .085), (.026, .034, .200), gold, "Head", taper=.8)
    for k in range(3):      # nefes delikleri
        for s in (-1, 1):
            f.box((s * .050, y - .131 + .006 * k, z + .070 - .026 * k), (.046, .018, .010), "siyah", "Head", Quaternion((0, 0, 1), math.radians(15 * s)))
    if boss:                # tepelik yerine örs gibi demir boynuzlar
        for s in (-1, 1):
            f.tube((s * .11, y, z + .25), (s * .27, y - .05, z + .40), [(.040, 0), (.030, .5), (.004, 1)], 6, "bronz", "Head")
    else:
        crest(f, z, y, cloth1, gold, .125, .040)
    return f


def spearman(boss=False):
    """Mızrakçı: ince uzun, yeşil kısa tunik, tek omuzda yüksek bronz siper. Patron Cellat: demir maske, kara kukuleta."""
    f = Figure()
    skin = "ten2" if boss else "ten1"
    main, second = ("siyah", "deri3") if boss else ("zeytin", "hardal")
    legs(f, skin, "deri3" if boss else "deri2", "demir" if boss else "bronz2", 1.0 if boss else .90)
    skirt(f, main, second, .270 if boss else .240, .52 if boss else .70)
    torso(f, main, 1.04 if boss else .92)
    belt(f, "deri3", "demir" if boss else "bronz", 1.04 if boss else .94)
    f.box((.02, -.185, .90), (.10, .022, .30), "kirmizi2" if boss else second, cloth(1.0, .60), Quaternion((1, 0, 0), math.radians(-10)))
    strap(f, "deri3" if boss else "deri2", 1.04 if boss else .94)
    arm(f, "Left", skin, "deri3" if boss else "deri2", 1.05 if boss else .90)
    arm(f, "Right", skin, "deri3" if boss else "deri2", 1.05 if boss else .90)
    if boss:
        pauldron(f, "Left", "demir", "celik2", 1.05)
        pauldron(f, "Right", "demir", "celik2", 1.05)
        z, y = head(f, skin, "gri", beard=False)
        hood(f, z, y, "siyah")
        f.lathe((0, y - .008, z - .035), [(.050, 0), (.112, .055), (.128, .150), (.120, .235), (.06, .250)], 8, "demir", "Head")
        for s in (-1, 1):
            f.box((s * .046, y - .124, z + .140), (.052, .024, .018), "kirmizi", "Head", Quaternion((0, 1, 0), math.radians(-16 * s)))
            f.box((s * .046, y - .127, z + .164), (.070, .022, .018), "celik2", "Head", Quaternion((0, 1, 0), math.radians(-16 * s)))
        f.box((0, y - .130, z + .075), (.022, .022, .170), "celik2", "Head")
    else:
        # galerus: omuzdan yukarı kalkan siper
        f.tube(at("LeftUpperArm") + Vector((-.02, 0, .06)), at("LeftUpperArm") + Vector((.11, 0, -.10)), [(.070, 0), (.108, .25), (.098, 1)], 6, "bronz", "LeftUpperArm")
        f.slab([(-.105, 1.40), (-.085, 1.56), (0, 1.61), (.085, 1.56), (.105, 1.40)], .022, "bronz", "Chest", (.205, .01, 0))
        z, y = head(f, skin, "kumral")
        f.lathe((0, y + .006, z), [(.126, .172), (.134, .200), (.110, .290), (.050, .385), (.008, .425)], 8, "bronz", "Head", 1.04)
        f.lathe((0, y + .004, z), [(.128, .166), (.146, .170), (.142, .196), (.120, .202)], 8, "bronz2", "Head", 1.05)
        f.box((0, y + .098, z + .10), (.19, .05, .19), "kumral", "Head", taper=1.1)
    return f


def daggers(boss=False):
    """Hançerci: ince, mor kukuleta, yüzü peçeli. Patron Kızıl Nerva: kızıl kukuleta, altın peçe, uçuşan kuşak."""
    f = Figure()
    skin = "ten1" if boss else "ten2"
    main, dark, trim = ("kirmizi", "kirmizi2", "altin") if boss else ("mor", "mor2", "bronz2")
    legs(f, "deri3", dark if boss else "deri", trim, .86)
    skirt(f, dark, trim if boss else None, .222, .745)
    torso(f, "deri3", .90)
    f.lathe((0, .010, 0), [(.160, 1.07), (.170, 1.15), (.186, 1.26), (.214, 1.36), (.20, 1.41), (.15, 1.415)], 8, dark if boss else "deri", spine, .80)
    belt(f, main, trim, .90)
    for s in (-1, 1):       # belden sarkan kuşak uçları
        f.box((s * .10, .175, .86), (.075, .018, .46 if boss else .36), main, cloth(1.0, .55), Quaternion((1, 0, 0), math.radians(9)))
        f.lathe((s * .070, -.150, 1.18), [(.012, -.075), (.012, .075)], 6, "celik", spine, rot=Quaternion((0, 1, 0), math.radians(24 * s)))
    for s in ("Left", "Right"):
        arm(f, s, skin, "keten" if not boss else "altin", .84, sleeve=main)
    z, y = head(f, skin, "siyah", beard=False)
    f.lathe((0, y - .008, z - .020), [(.055, 0), (.104, .040), (.124, .120), (.110, .128)], 8, "altin" if boss else "deri3", "Head")
    hood(f, z, y, main)
    f.lathe((0, y - .02, 1.560), [(.115, -.03), (.135, 0), (.115, .035)], 8, dark, "Neck", 1.0)
    return f


def hammerer(boss=False):
    """Balyozcu: dev, göbekli, kel ve sakallı, tek omuzda demir. Patron Kasap Varro: kanlı önlük, pala bıyık."""
    f = Figure()
    skin = "ten5" if boss else "ten2"
    legs(f, "deri" if boss else "deri2", "deri3", "demir", 1.34)
    skirt(f, "deri3" if boss else "kiremit", "deri2" if not boss else None, .300, .72, .90)
    torso(f, skin, 1.34, .075)
    for s in (-1, 1):
        f.box((s * .108, -.222, 1.345), (.200, .070, .125), skin, spine, Quaternion((0, 0, 1), math.radians(16 * s)) @ Quaternion((1, 0, 0), math.radians(-6)), .84)
    belt(f, "deri3", "demir", 1.32, .080)
    for s in ("Left", "Right"):
        arm(f, s, skin, "deri3" if not boss else "keten", 1.56)
    if boss:                # önlük: göğüsten dize
        f.slab([(-.262, 1.42), (-.282, 1.30), (-.325, 1.12), (-.325, .95), (-.330, .60), (-.306, .60), (-.300, .95), (-.300, 1.12), (-.255, 1.30), (-.236, 1.42)],
               .30, "krem", lambda p: spine(p) if p.z > 1.0 else cloth(1.0, .60)(p))
        for x, z, w, h in ((-.06, 1.02, .10, .07), (.07, .84, .07, .12), (.02, 1.22, .06, .05), (-.08, .72, .08, .05)):
            f.box((x, -.334 if z < 1.2 else -.312, z), (w, .012, h), "kirmizi2", spine if z > 1.0 else cloth(1.0, .60), Quaternion((0, 1, 0), .5))
        for s in (-1, 1):
            f.slab([(-.262, 1.400), (-.150, 1.535), (.120, 1.545), (.255, 1.36), (.230, 1.36), (.110, 1.515), (-.140, 1.505), (-.236, 1.390)], .045, "deri3", "Chest", (s * .115, 0, 0))
    else:
        strap(f, "deri3", 1.36, 33)
        pauldron(f, "Right", "demir", "celik2", 1.55)
        for i in range(3):
            a = lerp(at("RightUpperArm"), at("RightLowerArm"), -.05 + i * .16) + Vector((-.06, -.02 + .02 * i, .13 - .03 * i))
            f.tube(a, a + Vector((-.06, -.01, .10)), [(.028, 0), (.002, 1)], 5, "celik", "RightUpperArm")
    z, y = head(f, skin, "siyah" if not boss else "kumral", beard=not boss)
    f.tube(at("Neck") - Vector((0, -.01, .07)), (0, y + .01, z + .08), [(.135, 0), (.108, 1)], 8, skin, "Neck")
    f.lathe((0, y - .006, z - .012), [(.085, 0), (.120, .05), (.122, .12), (.10, .13)], 8, skin if boss else "siyah", "Head")
    if boss:
        for s in (-1, 1):   # pala bıyık
            f.tube((s * .004, y - .132, z + .078), (s * .105, y - .108, z + .062), [(.020, 0), (.022, .4), (.004, 1)], 5, "kumral", "Head")
        f.lathe((0, y + .004, z), [(.112, .190), (.128, .200), (.126, .235), (.090, .262), (.01, .268)], 8, "kirmizi2", "Head")
    else:
        f.box((0, y - .100, z - .085), (.130, .070, .15), "siyah", "Head", taper=1.35)
        f.lathe((0, y - .104, z - .150), [(.018, -.012), (.022, .012)], 6, "altin", "Head")
    return f




# ---------- Silahlar: tutma noktası sıfırda, +Z yukarı, keskin yüz -Y ----------

def axe():
    f = Figure()
    f.lathe((0, 0, 0), [(.017, -.26), (.021, -.22), (.016, -.15), (.017, .20), (.019, .50)], 6, "ahsap", "x")
    f.lathe((0, 0, 0), [(.022, -.28), (.026, -.255), (.020, -.235)], 6, "bronz", "x")
    f.lathe((0, 0, 0), [(.0215, -.09), (.0215, .09)], 6, "deri3", "x")
    f.box((0, .002, .425), (.050, .075, .105), "celik2", "x")
    body = [(-.030, .375), (-.030, .475), (-.120, .520), (-.150, .545), (-.150, .290), (-.120, .325)]
    f.slab(body, .030, "celik2", "x")
    edge = [(-.140, .552), (-.185, .500), (-.200, .420), (-.185, .335), (-.140, .280)]
    f.loft([[(-.014, -.140, .552), (.014, -.140, .552), (0, -.150, .560)]] +
           [[(-.014, -.140, z), (.014, -.140, z), (0, y, z)] for y, z in edge[1:-1]] + [[(-.014, -.140, .280), (.014, -.140, .280), (0, -.150, .272)]], "celik", "x")
    f.box((0, .070, .425), (.026, .075, .045), "celik", "x", Quaternion((1, 0, 0), math.radians(-90)), .3)
    f.lathe((0, 0, .50), [(.020, 0), (.022, .012), (.004, .055)], 6, "bronz", "x")
    return f


def gladius():
    f = Figure()
    f.loft([[(-.007, 0, z), (0, -w, z), (.007, 0, z), (0, w, z)] for w, z in ((.030, .075), (.027, .30), (.034, .47), (.001, .60))],
           lambda k, i: "celik" if i in (0, 1) else "celik2", "x")
    f.box((0, 0, .066), (.046, .118, .030), "altin", "x", taper=.8)
    f.lathe((0, 0, 0), [(.017, -.062), (.020, -.02), (.017, .055)], 6, "deri2", "x")
    f.lathe((0, 0, -.085), [(.010, -.024), (.029, -.008), (.029, .010), (.014, .026)], 6, "altin", "x")
    return f


FRONT = Quaternion((1, 0, 0), math.pi / 2)      # +Z'ye çizilen kabartma -Y'ye bakar


def round_shield():
    f = Figure()
    n = 16
    f.lathe((0, 0, 0), [(.285, -.012), (.292, .008), (.20, .030), (.06, .042)], n, lambda k, i: "kirmizi" if (i // 2) % 2 else "krem", "x", rot=FRONT)
    ring = [(.268, -.018), (.312, -.018), (.316, .006), (.306, .024), (.274, .024)]
    verts = [FRONT @ Vector((r * math.sin(2 * math.pi * (i + .5) / n), -r * math.cos(2 * math.pi * (i + .5) / n), z)) for i in range(n) for r, z in ring]
    m = len(ring)
    f.add(verts, [(i * m + k, i * m + (k + 1) % m, ((i + 1) % n) * m + (k + 1) % m, ((i + 1) % n) * m + k) for i in range(n) for k in range(m)], "bronz2", "x")
    f.lathe((0, 0, 0), [(.092, .034), (.092, .050), (.070, .056), (.058, .088), (.012, .106)], 8, "bronz", "x", rot=FRONT)
    f.box((0, .040, 0), (.13, .018, .028), "deri3", "x")
    return f


def tall_shield():
    f = Figure()
    hw, hh, cols = .235, .36, 6

    def bend(x):
        return -.095 * (1 - (x / hw) ** 2)

    def sheet(x0, x1, z0, z1, front, back, color):
        xs = [lerp(x0, x1, i / cols) for i in range(cols + 1)]
        f.loft([[(x, bend(x) + front, z0), (x, bend(x) + back, z0), (x, bend(x) + back, z1), (x, bend(x) + front, z1)] for x in xs], color, "x")
    sheet(-hw, hw, -hh, hh, -.008, .012, "mavi")
    for z in (-hh, hh - .032):
        sheet(-hw - .006, hw + .006, z, z + .032, -.020, .016, "altin")
    for s in (-1, 1):
        f.box((s * hw, -.004, 0), (.034, .040, 2 * hh), "altin", "x")
    sheet(-.022, .022, -hh + .03, hh - .03, -.016, 0, "altin")
    for s in (-1, 1):       # kabartma çubuklar
        for z in (.205, -.205):
            sheet(*sorted((s * .055, s * .185)), z - .016, z + .016, -.016, 0, "krem")
        sheet(*sorted((s * .105, s * .135)), -.10, .10, -.016, 0, "krem")
    f.box((0, -.108, 0), (.150, .030, .170), "celik2", "x", taper=1)
    f.lathe((0, -.115, 0), [(.066, 0), (.056, .034), (.014, .054)], 8, "celik", "x", rot=FRONT)
    f.box((0, .040, 0), (.13, .018, .028), "deri3", "x")
    return f


def spear():
    f = Figure()
    f.lathe((0, 0, 0), [(.013, -.56), (.017, -.45), (.017, .84), (.014, .92)], 6, "ahsap", "x")
    f.lathe((0, 0, 0), [(.004, -.66), (.020, -.58), (.020, -.53)], 6, "bronz2", "x")
    f.lathe((0, 0, 0), [(.024, .84), (.026, .90), (.016, .95)], 6, "bronz", "x")
    f.loft([[(-.010, 0, z), (0, -w, z), (.010, 0, z), (0, w, z)] for w, z in ((.014, .92), (.052, .99), (.040, 1.06), (.001, 1.22))], lambda k, i: "celik" if i in (0, 1) else "celik2", "x")
    for z in (-.05, .40):
        f.lathe((0, 0, z), [(.021, -.05), (.021, .05)], 6, "deri3", "x")
    f.box((0, 0, .80), (.050, .050, .07), "kirmizi", "x", taper=.6)
    return f


def glaive():
    """Cellat'ın uzun saplı palası."""
    f = Figure()
    f.lathe((0, 0, 0), [(.016, -.56), (.020, -.45), (.020, .80), (.018, .86)], 6, "deri3", "x")
    f.lathe((0, 0, 0), [(.004, -.68), (.026, -.58), (.024, -.53)], 6, "demir", "x")
    f.lathe((0, 0, 0), [(.030, .74), (.034, .80), (.024, .86)], 6, "demir", "x")
    f.slab([(.022, .80), (.030, 1.00), (.012, 1.16), (-.040, 1.28), (-.060, 1.20), (-.050, 1.02), (-.034, .84)], .022, "demir", "x")
    f.slab([(-.030, .84), (-.046, 1.02), (-.056, 1.20), (-.038, 1.285), (-.088, 1.17), (-.100, 1.02), (-.078, .88)], .010, "celik", "x")
    f.slab([(.022, .90), (.105, .97), (.028, .99)], .018, "demir", "x")
    return f


def dagger(metal="celik", trim="bronz"):
    f = Figure()
    f.loft([[(-.006, 0, z), (0, -a, z), (.006, 0, z), (0, b, z)] for a, b, z in ((.020, .020, .055), (.026, .018, .16), (.018, .012, .27), (.001, .001, .37))],
           lambda k, i: metal if i in (0, 1) else "celik2", "x")
    f.box((0, 0, .050), (.030, .092, .020), trim, "x", taper=.8)
    f.lathe((0, 0, 0), [(.014, -.055), (.017, -.01), (.014, .045)], 6, "deri3", "x")
    f.lathe((0, 0, -.066), [(.008, -.016), (.021, 0), (.012, .016)], 6, trim, "x")
    return f


def hammer():
    f = Figure()
    f.lathe((0, 0, 0), [(.024, -.20), (.024, .82)], 6, "ahsap2", "x")
    f.lathe((0, 0, 0), [(.018, -.24), (.034, -.21), (.030, -.17)], 6, "demir", "x")
    for z in (0, .34):
        f.lathe((0, 0, z), [(.029, -.07), (.029, .07)], 6, "deri3", "x")
    q = Quaternion((1, 0, 0), math.pi / 2)
    f.lathe((0, 0, .74), [(.090, -.17), (.112, -.15), (.112, -.10), (.088, -.08), (.088, .08), (.112, .10), (.112, .15), (.090, .17)], 8,
            lambda k, i: "celik2" if k in (0, 1, 2, 4, 5, 6) else "demir", "x", rot=q)
    f.box((0, 0, .74), (.075, .11, .215), "bronz2", "x")
    f.lathe((0, 0, .84), [(.036, 0), (.030, .03), (.004, .085)], 6, "celik2", "x")
    return f


def cleaver():
    """Varro'nun iki elli satırı."""
    f = Figure()
    f.lathe((0, 0, 0), [(.026, -.20), (.026, .44)], 6, "ahsap2", "x")
    f.lathe((0, 0, 0), [(.018, -.25), (.036, -.21), (.030, -.17)], 6, "bronz2", "x")
    for z in (0, .34):
        f.lathe((0, 0, z), [(.031, -.07), (.031, .07)], 6, "deri3", "x")
    f.slab([(.055, .40), (.060, .90), (-.150, .92), (-.160, .47), (-.050, .40)], .030, "celik2", "x")
    f.slab([(-.140, .922), (-.205, .900), (-.215, .49), (-.150, .465)], .014, "celik", "x")
    f.slab([(-.205, .74), (-.120, .72), (-.110, .60), (-.170, .55), (-.212, .60)], .036, "kirmizi2", "x")
    f.lathe((0, .005, .84), [(.024, -.019), (.024, .019)], 8, "siyah", "x", rot=Quaternion((0, 1, 0), math.pi / 2))
    return f


def great_axe():
    """Brutus'un çift ağızlı altın baltası."""
    f = Figure()
    f.lathe((0, 0, 0), [(.018, -.28), (.022, -.22), (.018, -.15), (.019, .56)], 6, "deri3", "x")
    f.lathe((0, 0, 0), [(.024, -.31), (.032, -.28), (.022, -.25)], 6, "altin", "x")
    f.lathe((0, 0, .46), [(.034, -.08), (.040, 0), (.034, .08)], 6, "altin", "x")
    for s in (-1, 1):
        f.slab([(s * .030, .415), (s * .030, .505), (s * .115, .575), (s * .145, .600), (s * .145, .320), (s * .115, .345)], .030, "altin", "x")
        f.slab([(s * .140, .610), (s * .185, .550), (s * .200, .460), (s * .185, .370), (s * .140, .310)], .014, "celik", "x")
    f.lathe((0, 0, .55), [(.026, 0), (.030, .02), (.004, .11)], 6, "altin", "x")
    return f


def iron_shield():
    """Drusus'un perçinli demir kapısı."""
    f = Figure()
    f.box((0, 0, 0), (.50, .040, .78), "demir", "x")
    for x in (-.235, .235):
        f.box((x, -.012, 0), (.050, .050, .80), "celik2", "x")
    for z in (-.375, 0, .375):
        f.box((0, -.014, z), (.50, .050, .055), "celik2", "x")
    f.box((0, -.016, 0), (.050, .046, .78), "celik2", "x")
    for x in (-.235, 0, .235):
        for z in (-.375, -.19, .19, .375):
            f.lathe((x, -.036, z), [(.019, 0), (.013, .016)], 6, "bronz", "x", rot=FRONT)
    f.lathe((0, -.035, 0), [(.100, 0), (.086, .035), (.030, .075), (.004, .150)], 8, "bronz2", "x", rot=FRONT)
    f.box((0, .045, 0), (.13, .018, .028), "deri3", "x")
    return f


def gold_shield():
    """Brutus'un güneş kalkanı."""
    f = Figure()
    n = 16
    f.lathe((0, 0, 0), [(.310, -.014), (.318, .010), (.22, .034), (.07, .048)], n, "mor2", "x", rot=FRONT)
    f.lathe((0, 0, 0), [(.345, -.020), (.350, .010), (.318, .026), (.30, -.018)], n, "altin", "x", rot=FRONT)
    for i in range(8):
        a = 2 * math.pi * i / 8
        d, e = Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))
        out = Vector((0, -1, 0))
        tri = [d * .09 + e * .045, d * .275, d * .09 - e * .045]
        f.loft([[p + out * .026 for p in tri], [p + out * (.058 - .020 * (i_ == 1)) for i_, p in enumerate(tri)]], "altin", "x")
    f.lathe((0, 0, 0), [(.105, .040), (.105, .062), (.078, .070), (.060, .104), (.012, .125)], 8, "altin", "x", rot=FRONT)
    f.box((0, .040, 0), (.13, .018, .028), "deri3", "x")
    return f


WEAPONS = {"Axe": axe, "Gladius": gladius, "RoundShield": round_shield, "TallShield": tall_shield, "Spear": spear, "Dagger": dagger, "Hammer": hammer,
           "GreatAxe": great_axe, "GoldShield": gold_shield, "IronShield": iron_shield, "Glaive": glaive, "GoldDagger": lambda: dagger("celik", "altin"), "Cleaver": cleaver}
RIGHT, SHIELD, OFFHAND = ("WeaponMount", "Right", "forward"), ("ShieldMount", "Left", "back"), ("OffhandMount", "Left", "forward")
# gövde, tip numarası, hareket tarzı, silah ucunun uzaklığı, boy, [(takıldığı yer, normal, patron)]; savunan hep sonuncudur
KINDS = {
    "Warrior": (warrior, 1, hareketler.OneHand, .50, 1.0, [(RIGHT, "Axe", "GreatAxe"), (SHIELD, "RoundShield", "GoldShield")]),
    "Gladiator": (gladiator, 2, hareketler.OneHand, .58, 1.03, [(RIGHT, "Gladius", "Gladius"), (SHIELD, "TallShield", "IronShield")]),
    "Spearman": (spearman, 3, hareketler.Spear, 1.18, 1.05, [(RIGHT, "Spear", "Glaive")]),
    "Daggers": (daggers, 4, hareketler.Daggers, .36, .95, [(OFFHAND, "Dagger", "GoldDagger"), (RIGHT, "Dagger", "GoldDagger")]),
    "Hammerer": (hammerer, 5, hareketler.Hammer, .76, 1.12, [(RIGHT, "Hammer", "Cleaver")]),
}


def weapons():
    ortak.reset()
    objs = []
    for name, make in WEAPONS.items():
        o = make().build(name)
        o.vertex_groups.clear()
        objs.append(o)
    path = os.path.join(ortak.ROOT, ARMS)
    paint(objs, path)
    ortak.export(objs, path + ".fbx")


def fighter(name):
    make, kind, style, reach, size, held = KINDS[name]
    ortak.reset()
    lib = rigging.Library(SRC)
    body = rigging.Body(lib)
    figures = [make().build("Body"), make(True).build("Boss")]
    rig = rigging.skeleton(reach)
    for o in figures:
        o.modifiers.new("Armature", "ARMATURE").object = rig
        o.parent = rig
    path = os.path.join(ortak.ART, name, name)
    paint(figures, path)
    table = rigging.bake(rig, body, hareketler.clips(lib, body, style()))
    hands = rigging.grips(rig, table)
    props = []
    for i, ((bone, hand, facing), part, boss) in enumerate(held):
        up = [0, 1, 0] if part == "TallShield" else hands[hand]["up"]       # uzun kalkan beklerken dik dursun
        props.append(dict(path=ARMS, bone=bone, up=up, forward=hands[hand][facing], scale=1.0, guard=i == len(held) - 1, normal=part, boss=boss))
    data = dict(kind=kind, size=size, normalOnly=["Body"], bossOnly=["Boss"], props=props, clips=[dict(name=n, **t) for n, t in table.items()])
    targets = [path + ".json"]
    if os.environ.get("BLEND"):
        bpy.ops.file.pack_all()
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.environ["BLEND"], name + ".blend"))
        targets.append(os.path.join(os.environ["BLEND"], name + ".json"))
    ortak.export([rig] + figures, path + ".fbx", animated=True)
    for target in targets:
        with open(target, "w") as f:
            json.dump(data, f, indent=1)


if __name__ == "__main__":
    SRC = os.path.abspath(sys.argv[1])
    weapons()
    for name in sys.argv[2:] or KINDS:
        fighter(name)
