"""Oyuncunun kılıcını üretir (dışarıdan model yok). Düşmanların silahları arena.py'dedir.

    pip install bpy numpy pillow
    python Tools/modeller/silahlar.py [önizleme klasörü]

Kılıç: tutma noktası (pivot) sıfırda, bıçak yukarı; koruma 0.18 m'nin altında biter, uç 0.94 m'dedir.
Vuruş hesabı (SampleScene'deki "Blade" collider'ı) bu ölçüye dayanır, değiştirme.
"""
import math
import os
import sys

import ortak   # önce: bpy yüklenmeden mathutils bulunmaz
from ortak import Parts
from mathutils import Matrix, Vector

PREVIEW = sys.argv[1] if len(sys.argv) > 1 else None
SAMPLES = int(os.environ.get("ORNEK", 24))   # hızlı deneme: ORNEK=2, dokuyu yeniden pişirme: ORNEK=0


def sword():
    p = Parts()
    # --- Bıçak: altıgen kesit, ortasında kan oluğu, ucu sivri ---
    base, tip = 0.150, 0.940

    def section(z, w, t, groove):
        # Yarım genişlik w, yarım kalınlık t, oluk derinliği groove. Alttan bakınca saat yönünün tersine 12 nokta.
        g = w * 0.30
        flat = w * 0.62
        return [(w, 0, z), (flat, t, z), (g, t, z), (g * 0.55, t - groove, z), (-g * 0.55, t - groove, z), (-g, t, z), (-flat, t, z),
                (-w, 0, z), (-flat, -t, z), (-g, -t, z), (-g * 0.55, -t + groove, z), (g * 0.55, -t + groove, z), (g, -t, z), (flat, -t, z)]
    rings = [section(base, 0.0350, 0.0062, 0.0028), section(0.33, 0.0335, 0.0060, 0.0028), section(0.52, 0.0315, 0.0056, 0.0026),
             section(0.655, 0.0298, 0.0052, 0.0022), section(0.700, 0.0292, 0.0050, 0.0), section(0.835, 0.0255, 0.0044, 0.0),
             section(0.895, 0.0165, 0.0034, 0.0), section(tip, 0.0004, 0.0004, 0.0)]
    n = 14
    verts = [v for r in rings for v in r]
    faces, mats = [], []
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
            groove = i in (2, 3, 4, 9, 10, 11) and k < 3
            mats.append("celik_koyu" if groove else "celik")
    faces += [tuple(range(n))[::-1], tuple((len(rings) - 1) * n + i for i in range(n))]
    mats += ["celik", "celik"]
    p.add(verts, faces, mats)

    # --- Koruma: uçlara doğru açılan ve bıçağa kıvrılan kollar, ortada blok ---
    for s in (1, -1):
        arm = []
        for x, dz, h, d in ((0.020, 0, 0.0135, 0.0135), (0.060, 0.002, 0.0110, 0.0105), (0.095, 0.007, 0.0115, 0.0110), (0.118, 0.013, 0.0160, 0.0145), (0.128, 0.016, 0.0120, 0.0110)):
            z = 0.136 + dz
            c = 0.35
            arm.append([(s * x, d * a, z + h * b) for a, b in ((1, c), (c, 1), (-c, 1), (-1, c), (-1, -c), (-c, -1), (c, -1), (1, -c))])
        p.loft(arm, "celik_koyu")
        p.lathe([(0.0, -0.004), (0.010, -0.002), (0.010, 0.002), (0.0, 0.006)], 6, "altin",
                Matrix.Translation((s * 0.129, 0, 0.152)) @ Matrix.Rotation(s * math.pi / 2, 4, "Y"))
    p.box((0, 0, 0.138), (0.062, 0.036, 0.040), "celik_koyu", bevel=0.007)
    for s in (1, -1):   # ortada küçük altın baklava
        m = Matrix.Translation((0, s * 0.0175, 0.138)) @ Matrix.Rotation(-s * math.pi / 2, 4, "X")
        p.lathe([(0.0115, 0), (0.0085, 0.004), (0.0, 0.0065)], 4, "altin", m)
    # Bıçağın dibindeki yaka
    p.lathe([(0.034, 0.150), (0.040, 0.156), (0.037, 0.167), (0.028, 0.172)], 8, "altin", squash=0.36, phase=0.5)

    # --- Kabza: sarmal deri, iki bilezik ---
    p.lathe([(0.0135, -0.082), (0.0165, -0.03), (0.0165, 0.03), (0.0140, 0.120)], 8, "deri_koyu", squash=0.82)
    turns, steps = 9, 8
    z0, z1 = -0.076, 0.112
    band = []
    total = turns * steps
    for i in range(total + 1):
        a = 2 * math.pi * i / steps
        z = z0 + (z1 - z0) * i / total
        r = 0.0172 + 0.0022 * math.sin(math.pi * i / total)
        w = 0.0068
        out = Vector((math.cos(a), math.sin(a) * 0.84, 0))
        band.append([out * (r - 0.003) + Vector((0, 0, z - w)), out * r + Vector((0, 0, z - w * 0.8)), out * (r + 0.0022) + Vector((0, 0, z)), out * r + Vector((0, 0, z + w * 0.8)), out * (r - 0.003) + Vector((0, 0, z + w))])
    p.loft(band, "deri")
    for z in (-0.084, 0.115):
        p.lathe([(0.0175, z - 0.005), (0.0205, z - 0.002), (0.0205, z + 0.003), (0.0175, z + 0.006)], 8, "altin", squash=0.86)

    # --- Topuz ---
    p.lathe([(0.012, -0.090), (0.023, -0.098), (0.0275, -0.112), (0.0235, -0.128), (0.012, -0.138), (0.0, -0.140)][::-1], 8, "celik_koyu", phase=0.5)
    p.lathe([(0.0, -0.1445), (0.0065, -0.142), (0.0085, -0.136)], 6, "altin")
    return p.build("Sword")


def main():
    ortak.reset()
    blade = sword()
    ortak.unwrap([blade])
    path = os.path.join(ortak.ART, "Weapons", "Sword")
    ortak.bake([([blade], [])], 1024, path, SAMPLES)
    ortak.finish([blade], "Sword", path)
    ortak.export([blade], path + ".fbx")
    if PREVIEW:
        ortak.preview(os.path.join(PREVIEW, "kilic.png"), (0.55, -0.9, 0.55), (0, 0, 0.40), 50)
        ortak.preview(os.path.join(PREVIEW, "kilic_kabza.png"), (0.18, -0.34, 0.02), (0, 0, 0.05), 50)
        # Oyuncunun gözünden
        ortak.preview(os.path.join(PREVIEW, "kilic_oyun.png"), (-0.22, -0.30, -0.42), (-0.10, -0.12, 0.6), 60)


if __name__ == "__main__":
    main()
