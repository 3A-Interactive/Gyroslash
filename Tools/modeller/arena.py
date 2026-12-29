"""Arena halkının tarzında low-poly dövüşçüler ve silahları: düz renkli, köşeli yüzler, tek palet.

python arena.py <kaynak klasörü> [Warrior Gladiator ...]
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

import spartali as rigging
import spartali_hareket

J, S = rigging.J, 1.055
ARMS = "Assets/Art/Weapons/Arms"

# ad: (sRGB renk, metal, pürüzsüzlük). İlk 16 renk seyircilerin paletiyle aynı (ArenaAssetBaker.BakeCrowdPalette).
PALETTE = {
    "krem": ((.86, .80, .68), 0, .05), "keten": ((.78, .70, .56), 0, .05), "kirmizi": ((.66, .20, .15), 0, .05), "hardal": ((.76, .52, .20), 0, .05),
    "mavi": ((.28, .40, .52), 0, .05), "zeytin": ((.42, .46, .26), 0, .05), "kiremit": ((.58, .36, .22), 0, .05), "mor": ((.46, .26, .38), 0, .05),
    "beyaz": ((.90, .87, .80), 0, .05), "deri": ((.36, .29, .24), 0, .08), "ten1": ((.88, .67, .50), 0, .05), "ten2": ((.76, .54, .38), 0, .05),
    "ten3": ((.56, .37, .25), 0, .05), "ten4": ((.40, .26, .18), 0, .05), "siyah": ((.13, .09, .07), 0, .05), "kumral": ((.36, .22, .12), 0, .05),
    "kirmizi2": ((.50, .13, .10), 0, .05), "deri2": ((.46, .28, .16), 0, .10), "deri3": ((.25, .16, .11), 0, .10),
    "bronz": ((.80, .55, .25), .25, .45), "bronz2": ((.60, .38, .17), .25, .40), "celik": ((.66, .68, .72), .30, .50), "celik2": ((.42, .44, .50), .30, .42),
    "altin": ((.92, .70, .28), .25, .50), "ahsap": ((.55, .37, .21), 0, .08), "ahsap2": ((.40, .25, .14), 0, .08), "mavi2": ((.17, .26, .38), 0, .05),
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
        f.tube(hip, knee, [(.070 * k, .10), (.082 * k, .45), (.066 * k, 1.03)], 6, skin, s + "UpperLeg")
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
    z, y = at("Head")[2] - .005, -.012
    f.tube(at("Neck") - Vector((0, 0, .04)), (0, y, z + .06), [(.074, 0), (.062, 1)], 7, skin, "Neck")
    f.lathe((0, y, z), [(.062, 0), (.094, .035), (.115, .125), (.106, .20), (.05, .245)], 8, skin, "Head")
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


def warrior():
    """Savaşçı: kırmızı tunik, deri göğüslük, açık yüzlü bronz miğfer, sakal."""
    f = Figure()
    skin, hair = "ten2", "siyah"
    legs(f, skin, "bronz", "bronz2")
    f.lathe((0, .008, 0), [(.262, .615), (.215, .84), (.172, 1.05), (.10, 1.06)], 8, "kirmizi", cloth(1.0, .64), .86)
    f.lathe((0, .008, 0), [(.268, .612), (.262, .655), (.20, .66)], 8, "krem", cloth(1.0, .64), .86)
    f.lathe((0, .010, 0), [(.168, 1.02), (.172, 1.12), (.196, 1.25), (.226, 1.37), (.205, 1.45), (.120, 1.525), (.070, 1.54)], 8, "kirmizi", spine, .76)
    # Deri göğüslük, omuz askıları, kemer
    f.lathe((0, .010, 0), [(.176, 1.075), (.186, 1.13), (.212, 1.26), (.236, 1.355), (.222, 1.405), (.17, 1.41)], 8, "deri2", spine, .78)
    f.lathe((0, .010, 0), [(.190, 1.045), (.192, 1.115), (.15, 1.12)], 8, "deri3", spine, .82)
    f.box((0, -.158, 1.08), (.085, .030, .085), "altin", spine, taper=.85)
    for s in (-1, 1):
        f.slab([(-.176, 1.350), (-.166, 1.420), (-.085, 1.508), (.075, 1.512), (.165, 1.420), (.165, 1.350), (.120, 1.350), (.050, 1.450), (-.060, 1.450), (-.120, 1.350)],
               .062, "deri3", "Chest", (s * .100, 0, 0))
        f.lathe((s * .100, -.170, 1.375), [(.022, 0), (.016, .016)], 6, "altin", "Chest", rot=Quaternion((1, 0, 0), math.pi / 2))
    # Etek kayışları: deri şeritler, ucu bronz
    for i in range(8):
        a = 2 * math.pi * i / 8
        d = Vector((math.sin(a), -math.cos(a) * .86, 0))
        q = Quaternion((0, 0, 1), a) @ Quaternion((1, 0, 0), math.radians(-12))
        f.box(Vector((0, .008, .935)) + d * .206, (.088, .018, .23), "deri2", cloth(1.0, .64), q)
        f.box(Vector((0, .008, .815)) + d * .232, (.088, .024, .040), "bronz", cloth(1.0, .64), q)
    arm(f, "Left", skin, "deri2", sleeve="kirmizi")
    arm(f, "Right", skin, "deri2", sleeve="kirmizi")
    # Silah kolunda bronz omuzluk
    a, b = at("RightUpperArm"), at("RightLowerArm")
    for t, r in ((-.24, .104), (.02, .112), (.26, .106)):
        f.tube(lerp(a, b, t), lerp(a, b, t + .30), [(r * .72, 0), (r, .35), (r * .98, 1)], 6, "bronz" if t != .02 else "bronz2", "RightUpperArm")
    z, y = head(f, skin, hair)
    f.lathe((0, y + .004, z), [(.132, .172), (.134, .225), (.112, .285), (.060, .325), (.01, .335)], 8, "bronz", "Head", 1.04)
    f.lathe((0, y + .002, z), [(.128, .166), (.142, .172), (.142, .200), (.128, .206)], 8, "altin", "Head", 1.05)
    for s in (-1, 1):       # yanaklıklar
        f.slab([(y - .092, .055), (y - .098, .125), (y - .062, .176), (y + .055, .176), (y + .045, .090), (y - .050, .030)], .020, "bronz", "Head", (s * .114, 0, z))
    f.box((0, y + .108, z + .100), (.190, .034, .170), "bronz", "Head", Quaternion((1, 0, 0), math.radians(12)))
    f.box((0, y + .142, z + .018), (.215, .060, .022), "bronz2", "Head", Quaternion((1, 0, 0), math.radians(-25)))
    crest(f, z, y, "kirmizi", "altin")
    return f


def gladiator():
    """Zırhlı Gladyatör: iri, çıplak gövde, çelik kolluk, yüzü tamamen kapalı geniş siperli miğfer."""
    f = Figure()
    skin = "ten3"
    legs(f, skin, "celik", "celik2", 1.22)
    f.lathe((0, .008, 0), [(.300, .640), (.265, .84), (.205, 1.05), (.10, 1.06)], 8, "mavi", cloth(1.0, .66), .88)
    f.box((0, -.252, .790), (.170, .024, .380), "krem", cloth(1.0, .60), Quaternion((1, 0, 0), math.radians(-9)))
    f.box((0, -.288, .610), (.176, .028, .040), "altin", cloth(1.0, .60), Quaternion((1, 0, 0), math.radians(-9)))
    f.lathe((0, .010, 0), [(.195, 1.02), (.200, 1.12), (.246, 1.25), (.296, 1.37), (.262, 1.46), (.150, 1.545), (.085, 1.56)], 8, skin, spine, .78)
    for s in (-1, 1):       # göğüs kasları, karın çizgileri
        f.box((s * .095, -.206, 1.350), (.178, .062, .125), skin, spine, Quaternion((0, 0, 1), math.radians(17 * s)) @ Quaternion((1, 0, 0), math.radians(-8)), .84)
        for k in range(2):
            f.box((s * .045, -.166 - .008 * k, 1.185 + .070 * k), (.076, .034, .058), skin, spine, taper=.84)
    f.lathe((0, .008, 0), [(.206, 1.000), (.222, 1.015), (.222, 1.130), (.200, 1.145)], 8, "bronz", spine, .86)
    f.lathe((0, -.188, 1.072), [(.052, 0), (.040, .022), (.010, .030)], 8, "altin", spine, rot=Quaternion((1, 0, 0), math.pi / 2))
    # Çapraz kayış
    f.lathe((0, .008, 1.300), [(.288, -.030), (.298, 0), (.288, .030)], 8, "deri3", spine, .80, Quaternion((0, 1, 0), math.radians(-33)))
    arm(f, "Left", skin, "deri2", 1.32)
    arm(f, "Right", skin, "celik2", 1.32)
    a, b, c = at("RightUpperArm"), at("RightLowerArm"), at("RightHand")
    for i in range(4):
        t = -.26 + i * .27
        f.tube(lerp(a, b, t), lerp(a, b, t + .30), [(.090, 0), (.126 - .007 * i, .30), (.121 - .007 * i, 1)], 6, "celik" if i % 2 == 0 else "celik2", "RightUpperArm")
    for i in range(3):
        t = .06 + i * .28
        f.tube(lerp(b, c, t), lerp(b, c, t + .30), [(.070, 0), (.089 - .008 * i, .30), (.085 - .008 * i, 1)], 6, "celik" if i % 2 else "celik2", "RightLowerArm")
    # Sol omuzda galerus: dik duran omuz kalkanı
    f.tube(at("LeftUpperArm") + Vector((-.03, 0, .075)), at("LeftUpperArm") + Vector((.115, 0, -.090)), [(.090, 0), (.145, .25), (.132, 1)], 6, "bronz", "LeftUpperArm")
    # Miğfer
    z, y = at("Head")[2] - .005, -.012
    f.tube(at("Neck") - Vector((0, 0, .04)), (0, y, z + .06), [(.088, 0), (.074, 1)], 7, skin, "Neck")
    f.lathe((0, y, z), [(.080, -.020), (.128, .020), (.138, .110), (.136, .200)], 8, "celik", "Head", 1.04)
    f.lathe((0, y, z), [(.140, .195), (.215, .178), (.218, .192), (.142, .226)], 8, "celik2", "Head", 1.10)
    f.lathe((0, y, z), [(.140, .215), (.128, .275), (.075, .325), (.01, .340)], 8, "celik", "Head", 1.04)
    for s in (-1, 1):       # göz ızgarası
        f.box((s * .054, y - .132, z + .130), (.074, .024, .052), "siyah", "Head", Quaternion((0, 0, 1), math.radians(15 * s)))
        for k in range(2):
            f.box((s * (.040 + .030 * k), y - .143 + .006 * k, z + .130), (.009, .018, .054), "altin", "Head")
    f.box((0, y - .142, z + .085), (.026, .034, .200), "altin", "Head", taper=.8)
    for k in range(3):      # nefes delikleri
        for s in (-1, 1):
            f.box((s * .050, y - .131 + .006 * k, z + .070 - .026 * k), (.046, .018, .010), "siyah", "Head", Quaternion((0, 0, 1), math.radians(15 * s)))
    crest(f, z, y, "mavi", "altin", .125, .040)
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


WEAPONS = {"Axe": axe, "Gladius": gladius, "RoundShield": round_shield, "TallShield": tall_shield}
# gövde, tip numarası, silah, kalkan
KINDS = {"Warrior": (warrior, 1, "Axe", "RoundShield"), "Gladiator": (gladiator, 2, "Gladius", "TallShield")}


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
    make, kind, weapon, shield = KINDS[name]
    ortak.reset()
    lib = rigging.Library()
    o = make().build("Body")
    rig = rigging.skeleton()
    o.modifiers.new("Armature", "ARMATURE").object = rig
    o.parent = rig
    path = os.path.join(ortak.ART, name, name)
    paint([o], path)
    table = rigging.bake(rig, lib, spartali_hareket.clips(lib))
    if os.environ.get("BLEND"):
        bpy.ops.file.pack_all()
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.environ["BLEND"], name + ".blend"))
    ortak.export([rig, o], path + ".fbx", animated=True)
    rigging.OUT = path
    rigging.info(rig, table)
    with open(path + ".json") as f:
        data = json.load(f)
    data["kind"] = kind
    for prop, part in zip(data["props"], (weapon, shield)):
        prop.update(path=ARMS, normal=part, boss=part, scale=1.0)
    if shield == "TallShield":
        data["props"][1]["up"] = [0, 1, 0]      # uzun kalkan beklerken dik dursun
    with open(path + ".json", "w") as f:
        json.dump(data, f, indent=1)
    if os.environ.get("BLEND"):
        with open(os.path.join(os.environ["BLEND"], name + ".json"), "w") as f:
            json.dump(data, f)


if __name__ == "__main__":
    weapons()
    for name in sys.argv[2:] or KINDS:
        fighter(name)
