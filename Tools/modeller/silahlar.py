"""Oyuncunun kılıcını ve düşmanın dört kalkanını üretir (dışarıdan model yok).

    pip install bpy numpy pillow
    python Tools/modeller/silahlar.py [önizleme klasörü]

Kılıç: tutma noktası (pivot) sıfırda, bıçak yukarı; koruma 0.18 m'nin altında biter, uç 0.94 m'dedir.
Vuruş hesabı (SampleScene'deki "Blade" collider'ı) bu ölçüye dayanır, değiştirme.
Kalkanlar: merkez sıfırda, yüzü ileri; ShieldVariant_0..3 adlarını EnemyCombatTelegraph arar.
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


FRONT = Matrix.Rotation(math.pi / 2, 4, "X")   # kalkanlar XY'de çizilir, yüzü -Y'ye (ileri) döner


def grip(p, width=0.13):
    """Arkadaki tutamak ve kol kayışı."""
    p.box((0, 0.045, 0), (width, 0.018, 0.026), "deri_koyu", bevel=0.005)
    for s in (1, -1):
        p.box((s * width / 2, 0.028, 0), (0.022, 0.050, 0.034), "demir", bevel=0.004)


def studs(p, radius, count, mat, z, size=0.010, phase=0.0):
    for i in range(count):
        a = 2 * math.pi * (i + phase) / count
        p.lathe([(size, 0), (size * 0.75, size * 0.55), (0, size * 0.8)], 6, mat, FRONT @ Matrix.Translation((radius * math.cos(a), radius * math.sin(a), z)))


def rim(p, points, mat, depth0, depth1, inner):
    """points: kalkanın dış hattı. Kesiti yamuk bir çember."""
    n = len(points)
    outer = [Vector(q) for q in points]
    inside = [Vector((q[0] * inner, q[1] * inner)) for q in points]
    rows = [[(q.x, q.y, z) for q in ring] for ring, z in ((inside, depth0), (outer, depth0), ([q * 1.012 for q in outer], (depth0 + depth1) / 2), (outer, depth1), (inside, depth1))]
    verts = [v for r in rows for v in r]
    faces = [(k * n + i, k * n + (i + 1) % n, ((k + 1) % 5) * n + (i + 1) % n, ((k + 1) % 5) * n + i) for k in range(5) for i in range(n)]
    p.add(verts, faces, mat, FRONT)


def dome(p, radius, height, mat, z, n=12, collar=None):
    p.lathe([(radius * 1.32, z), (radius * 1.28, z + 0.007), (radius, z + 0.009), (radius * 0.90, z + height * 0.55), (radius * 0.55, z + height * 0.90), (0, z + height)], n,
            mat, FRONT)
    if collar:
        studs(p, radius * 1.16, 6, collar, z + 0.006, 0.007)


def clip_planks(p, outline, widths, mats, z0, z1, crown):
    """Dış hattı dikey tahtalara böler. crown: ortası öne kabarık."""
    x = -sum(widths) / 2
    for i, w in enumerate(widths):
        a, b = x + 0.0012, x + w - 0.0012
        x += w
        xs = [a, b]
        top = [outline(q)[0] for q in xs]
        low = [outline(q)[1] for q in xs]
        if min(t - l for t, l in zip(top, low)) < 0.005:
            continue
        zc = [crown(q) for q in xs]
        steps = 5
        rows = []
        for k in range(steps):
            t = k / (steps - 1)
            ya = low[0] + (top[0] - low[0]) * t
            yb = low[1] + (top[1] - low[1]) * t
            bend = [crown(math.hypot(a, ya)), crown(math.hypot(b, yb))] if crown.__name__ == "radial" else zc
            j = 0.0014 * ((i * 7) % 3 - 1)
            rows.append([(a, ya, z0 + bend[0]), (b, yb, z0 + bend[1]), (b - 0.002, yb, z1 + bend[1] + j), (a + 0.002, ya, z1 + bend[0] + j)])
        p.loft(rows, mats[i % len(mats)], FRONT)


def strip(p, crown, points, w, mat, lift):
    """Kavisli yüzeye oturan ince kabartma."""
    rows = []
    for i, (x, y) in enumerate(points):
        a, b = points[max(0, i - 1)], points[min(len(points) - 1, i + 1)]
        d = Vector((b[0] - a[0], b[1] - a[1])).normalized()
        q = Vector((-d.y, d.x)) * w
        rows.append([(x + q.x * k, y + q.y * k, crown(x + q.x * k) + z) for k, z in ((1, 0.004), (0.7, lift), (-0.7, lift), (-1, 0.004))])
    p.loft(rows, mat, FRONT)


def circle(r, n):
    return [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def round_outline(r):
    return lambda x: (math.sqrt(max(0, r * r - x * x)), -math.sqrt(max(0, r * r - x * x)))


def shield_planks():
    """0: çıplak tahta, demir göbek ve çapraz lama."""
    p = Parts()
    r = 0.300

    def radial(q):
        return 0.030 * (1 - (q / r) ** 2)
    clip_planks(p, round_outline(r - 0.004), [0.072, 0.080, 0.084, 0.088, 0.082, 0.086, 0.076][:7], ["ahsap", "ahsap_koyu", "ahsap", "ahsap", "ahsap_koyu"], -0.008, 0.010, radial)
    rim(p, circle(r + 0.010, 24), "demir", -0.016, 0.018, 0.90)
    for k in range(2):
        rot = Matrix.Rotation(math.pi / 2 * k + math.pi / 4, 4, "Z")
        for s in (1, -1):
            strip = []
            for d in (0.08, 0.15, 0.22, 0.285):
                z = 0.013 + radial(d)
                strip.append([(s * d, -0.017, z - 0.006), (s * d, 0.017, z - 0.006), (s * d, 0.013, z + 0.004), (s * d, -0.013, z + 0.004)])
            p.loft(strip, "demir", FRONT @ rot)
    dome(p, 0.066, 0.062, "celik_koyu", 0.034, collar="demir")
    studs(p, r - 0.012, 12, "celik_koyu", 0.018, phase=0.5)
    grip(p)
    return p.build("ShieldVariant_0")


def shield_red():
    """1: kırmızı-krem dilimli yuvarlak kalkan, bronz göbek."""
    p = Parts()
    r, n = 0.300, 24
    prof = [(0.075, 0.040), (0.15, 0.036), (0.22, 0.026), (r - 0.006, 0.010)]
    for side, dz in ((1, 0.0), (-1, -0.016)):
        verts, faces, mats = [], [], []
        for q, z in prof:
            verts += [(q * math.cos(2 * math.pi * i / n), q * math.sin(2 * math.pi * i / n), z + dz) for i in range(n)]
        for k in range(len(prof) - 1):
            for i in range(n):
                f = (k * n + i, (k + 1) * n + i, (k + 1) * n + (i + 1) % n, k * n + (i + 1) % n)
                faces.append(f if side == 1 else f[::-1])
                mats.append("ahsap_koyu" if side < 0 else "krem" if (i // 3) % 2 else "kirmizi")
        p.add(verts, faces, mats, FRONT)
    rim(p, circle(r + 0.010, 24), "celik_koyu", -0.014, 0.022, 0.89)
    p.lathe([(0.100, 0.030), (0.100, 0.046), (0.086, 0.050), (0.080, 0.036)], 16, "bronz", FRONT)
    dome(p, 0.062, 0.068, "bronz", 0.042, collar="altin")
    studs(p, r - 0.012, 8, "bronz", 0.022, 0.011, 0.5)
    grip(p)
    return p.build("ShieldVariant_1")


def shield_heater():
    """2: üstü düz, altı sivri; mavi zemin, krem haç."""
    p = Parts()
    hw, top, bottom = 0.250, 0.290, -0.350

    def outline(x):
        k = min(1, abs(x) / hw)
        return top - 0.016 * (1 - k), bottom + (0.40) * k ** 2.1

    def crown(x):
        return 0.055 * (1 - (x / hw) ** 2)
    cols, rows = 10, 9
    for side, dz in ((1, 0.010), (-1, -0.008)):
        verts, faces, mats = [], [], []
        for i in range(cols + 1):
            x = -hw + 2 * hw * i / cols
            t, b = outline(x)
            for k in range(rows + 1):
                verts.append((x, b + (t - b) * k / rows, crown(x) + dz))
        for i in range(cols):
            for k in range(rows):
                a = i * (rows + 1) + k
                f = (a, a + rows + 1, a + rows + 2, a + 1)
                faces.append(f if side == 1 else f[::-1])
                mats.append("ahsap_koyu" if side < 0 else "mavi")
        p.add(verts, faces, mats, FRONT)
    strip(p, crown, [(0, 0.27), (0, 0.13), (0, 0.02), (0, -0.14), (0, -0.33)], 0.034, "krem", 0.0135)
    strip(p, crown, [(-hw + 0.012 + (2 * hw - 0.024) * i / 8, 0.075) for i in range(9)], 0.034, "krem", 0.0135)
    # Kenar lamaları: dış hattı izleyen kapalı şerit
    line = [(-hw + 2 * hw * i / 12, outline(-hw + 2 * hw * i / 12)[0]) for i in range(13)]
    line += [(hw - 2 * hw * i / 20, outline(hw - 2 * hw * i / 20)[1]) for i in range(0, 21)]
    m = len(line)
    ring = []
    center = Vector((0, 0.02))
    for x, y in line:
        q = Vector((x, y))
        d = (q - center).normalized()
        o, i_ = q + d * 0.012, q - d * 0.026
        z = crown(x)
        ring.append([(i_.x, i_.y, z - 0.014), (o.x, o.y, z - 0.014), (o.x, o.y, z + 0.012), (i_.x, i_.y, z + 0.018)])
    verts = [v for r_ in ring for v in r_]
    faces = [(k * 4 + a, ((k + 1) % m) * 4 + a, ((k + 1) % m) * 4 + (a + 1) % 4, k * 4 + (a + 1) % 4) for k in range(m) for a in range(4)]
    p.add(verts, faces, "celik_koyu", FRONT)
    dome(p, 0.050, 0.050, "altin", 0.066, 10)
    for k in range(1, m, 3):
        x, y = line[k]
        q = Vector((x, y)) - (Vector((x, y)) - center).normalized() * 0.008
        p.lathe([(0.008, 0), (0.006, 0.0045), (0, 0.0065)], 6, "altin", FRONT @ Matrix.Translation((q.x, q.y, crown(x) + 0.014)))
    grip(p)
    return p.build("ShieldVariant_2")


def shield_scutum():
    """3: kavisli dikdörtgen kalkan (scutum), altın ışın süslü."""
    p = Parts()
    hw, hh = 0.215, 0.300

    def crown(x):
        return 0.085 * (1 - (x / hw) ** 2)
    cols, rows = 10, 8
    for side, dz in ((1, 0.009), (-1, -0.009)):
        verts, faces, mats = [], [], []
        for i in range(cols + 1):
            x = -hw + 2 * hw * i / cols
            verts += [(x, -hh + 2 * hh * k / rows, crown(x) + dz) for k in range(rows + 1)]
        for i in range(cols):
            for k in range(rows):
                a = i * (rows + 1) + k
                f = (a, a + rows + 1, a + rows + 2, a + 1)
                faces.append(f if side == 1 else f[::-1])
                mats.append("kirmizi" if side > 0 else "ahsap_koyu")
        p.add(verts, faces, mats, FRONT)

    for s in (1, -1):
        strip(p, crown, [(-hw + 2 * hw * i / 10, s * (hh - 0.006)) for i in range(11)], 0.017, "bronz", 0.018)
        strip(p, crown, [(s * (hw - 0.006), -hh + 2 * hh * i / 4) for i in range(5)], 0.017, "bronz", 0.018)
        strip(p, crown, [(0, s * 0.09), (0, s * 0.17), (0, s * 0.23)], 0.009, "altin", 0.017)
        for t in (1, -1):   # köşelere giden şimşek
            strip(p, crown, [(t * 0.060, s * 0.075), (t * 0.105, s * 0.155), (t * 0.080, s * 0.163), (t * 0.140, s * 0.245)], 0.0075, "altin", 0.017)
    p.lathe([(0.088, 0.078), (0.088, 0.096), (0.070, 0.100)], 4, "bronz", FRONT @ Matrix.Rotation(math.pi / 4, 4, "Z"))
    dome(p, 0.052, 0.058, "bronz", 0.094, 12)
    grip(p)
    return p.build("ShieldVariant_3")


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

    ortak.reset()
    shields = [shield_planks(), shield_red(), shield_heater(), shield_scutum()]
    ortak.unwrap(shields)
    path = os.path.join(ortak.ART, "Weapons", "Shields")
    ortak.bake([([s], []) for s in shields], 2048, path, SAMPLES)
    ortak.finish(shields, "Shields", path)
    ortak.export(shields, path + ".fbx")
    if PREVIEW:
        for i, s in enumerate(shields):
            s.location.x = (i - 1.5) * 0.68
        ortak.preview(os.path.join(PREVIEW, "kalkanlar.png"), (0.5, -3.0, 0.4), (0, 0, -0.02), 50, (1600, 520))
        ortak.preview(os.path.join(PREVIEW, "kalkanlar_arka.png"), (0.5, 3.0, 0.4), (0, 0, -0.02), 50, (1600, 520))


if __name__ == "__main__":
    main()
