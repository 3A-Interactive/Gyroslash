"""Oyunun müziğini ve juice seslerini üretir (dış ses dosyası yok, hepsi sentez).

    python Tools/ses/uret.py            # Assets/Resources/Hud/Audio altına yazar (numpy gerekir)

Müzik katmanları aynı uzunlukta ve aynı tempodadır; oyun hepsini birlikte çalıp seslerini açıp kapatır.
Döngüler dikişsiz: her nota halkaya (modulo) yazılır, yankı da dairesel hesaplanır.
"""
import os
import sys
import wave
import numpy as np

SR = 44100
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Hud", "Audio")
rng = np.random.default_rng(7)

BPM = 120
BEAT = 60.0 / BPM
BARS = 8
LOOP = int(round(BARS * 4 * BEAT * SR))      # 16 sn


def t_(seconds):
    return np.arange(int(seconds * SR)) / SR


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def band(x, lo, hi, soft=0.25):
    """Frekans bandı (kenarları yumuşak)."""
    f = np.fft.rfftfreq(len(x), 1 / SR) + 1e-6
    lf = np.log2(f)
    g = 1 / (1 + np.exp(-(lf - np.log2(lo)) / soft * 4)) if lo > 0 else np.ones_like(f)
    if hi:
        g = g / (1 + np.exp((lf - np.log2(hi)) / soft * 4))
    return np.fft.irfft(np.fft.rfft(x) * g, len(x))


def noise(n):
    return rng.standard_normal(n)


def env(t, attack, decay):
    return np.minimum(1, t / max(attack, 1e-4)) * np.exp(-t / decay)


def fade_tail(x, seconds=0.02):
    n = min(len(x), int(seconds * SR))
    x[-n:] *= np.linspace(1, 0, n)
    return x


# --- Çalgılar (mono) ---------------------------------------------------------
def drum(freq, length, drop=1.6, click=0.25, noise_amount=0.15):
    t = t_(length)
    f = freq * (1 + drop * np.exp(-t / 0.022))
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * env(t, 0.001, length * 0.27)
    body += 0.35 * np.sin(2 * np.pi * np.cumsum(f * 1.59) / SR) * env(t, 0.001, length * 0.12)
    skin = band(noise(len(t)), 300, 2600) * env(t, 0.0005, 0.03)
    stick = band(noise(len(t)), 1800, 7000) * env(t, 0.0003, 0.007)
    return fade_tail(np.tanh(1.4 * (body + noise_amount * skin + click * stick)))


def rim(length=0.09, f=820):
    t = t_(length)
    return fade_tail((np.sin(2 * np.pi * f * t) + 0.6 * np.sin(2 * np.pi * f * 1.51 * t)) * env(t, 0.0005, 0.016)
                     + 0.3 * band(noise(len(t)), 1500, 6000) * env(t, 0.0003, 0.01))


def shaker(length=0.09):
    t = t_(length)
    return fade_tail(band(noise(len(t)), 4500, 11000) * env(t, 0.012, 0.022))


def pluck(midi, length=1.6, bright=0.5):
    """Lir benzeri tel (Karplus-Strong'un harmonik toplamı)."""
    t = t_(length)
    f = hz(midi)
    x = np.zeros_like(t)
    for k in range(1, 14):
        if f * k > 9000:
            break
        a = np.sin(np.pi * k * 0.21) / k ** (1.25 - 0.4 * bright)
        x += a * np.sin(2 * np.pi * f * k * np.sqrt(1 + 0.0002 * k * k) * t) * np.exp(-t * (1.6 + 0.9 * k))
    return fade_tail(x * np.minimum(1, t / 0.002))


def saw(freq, t, harmonics=24, vib=0.0, phase=0.0):
    ph = 2 * np.pi * freq * t + (vib * np.sin(2 * np.pi * 5.2 * t + phase) if vib else 0) + phase
    x = np.zeros_like(t)
    for k in range(1, harmonics + 1):
        if freq * k > 12000:
            break
        x += np.sin(k * ph) / k
    return x


def brass(midi, length, power=1.0):
    t = t_(length)
    f = hz(midi)
    a = np.minimum(1, t / 0.05) * np.minimum(1, np.maximum(0, (length - t)) / 0.12)
    x = np.zeros_like(t)
    for k in range(1, 16):
        if f * k > 9000:
            break
        # Üst harmonikler geç açılır: pirinç üflemenin "vaaa"sı.
        x += np.sin(2 * np.pi * f * k * t + 0.05 * k * np.sin(2 * np.pi * 5 * t)) / k ** 0.9 * a ** (0.6 + 0.22 * k / power)
    return x * (0.85 + 0.15 * np.exp(-t / 0.2))


def strings(midi, length, attack=0.04, release=0.08):
    t = t_(length)
    f = hz(midi)
    x = sum(saw(f * d, t, 14, 0.25, p) for d, p in ((0.996, 0.3), (1.0, 1.9), (1.0045, 4.1)))
    return band(x, 120, 4200) * np.minimum(1, t / attack) * np.minimum(1, np.maximum(0, length - t) / release)


VOWELS = {"o": ((450, 90, 1.0), (800, 110, .5), (2700, 200, .06)),
          "a": ((760, 110, 1.0), (1180, 130, .6), (2700, 220, .14)),
          "e": ((520, 100, 1.0), (1850, 160, .35), (2600, 220, .15))}


def voices(length, count, vowel, base, glide, attack, release, spread=5.0, breath=0.3):
    """Kalabalık: farklı perdede, farklı anda başlayan sesler + nefes gürültüsü, ünlü rezonanslarından geçer. Stereo."""
    n = int(length * SR)
    out = np.zeros((n, 2))
    t = np.arange(n) / SR
    for _ in range(count):
        start = abs(rng.normal(0, attack * 0.6))
        u = np.clip((t - start) / max(0.05, length - start), 0, 1)
        f = hz(base + rng.normal(0, spread) + (12 if rng.random() < 0.35 else 0))
        curve = 2 ** (glide * rng.uniform(0.6, 1.3) * u / 12) * (1 + 0.012 * np.sin(2 * np.pi * rng.uniform(4, 6.5) * t + rng.uniform(0, 6)))
        ph = np.cumsum(f * curve) / SR
        x = 2 * (ph % 1) - 1
        a = np.clip((t - start) / (attack * rng.uniform(0.5, 1.2)), 0, 1) * np.clip((length * rng.uniform(0.7, 1.0) - t) / release, 0, 1)
        pan = rng.uniform(0.15, 0.85)
        out += (x * a)[:, None] * [np.sqrt(1 - pan), np.sqrt(pan)]
    e = np.clip(t / attack, 0, 1) * np.clip((length - t) / release, 0, 1)
    out = out / np.sqrt(count) + breath * np.stack([noise(n), noise(n)], 1) * e[:, None]
    f = np.fft.rfftfreq(n, 1 / SR)
    g = sum(a / (1 + ((f - c) / b) ** 2) for c, b, a in VOWELS[vowel])
    return np.stack([np.fft.irfft(np.fft.rfft(out[:, c]) * g, n) for c in (0, 1)], 1)


# --- Miks --------------------------------------------------------------------
def track():
    return np.zeros((LOOP, 2))


def put(tr, x, beat, gain=1.0, pan=0.5):
    """Notayı halkaya yazar: sondan taşan kuyruk başa sarar."""
    if x.ndim == 1:
        x = x[:, None] * [np.sqrt(1 - pan) * 1.414, np.sqrt(pan) * 1.414]
    idx = (int(round(beat * BEAT * SR)) + np.arange(len(x))) % len(tr)
    np.add.at(tr, idx, x * gain)


def reverb(x, seconds=1.6, wet=0.22, circular=True, lowcut=250):
    n = int(seconds * SR)
    size = len(x) if circular else len(x) + n
    out = np.zeros((size, 2))
    for c in (0, 1):
        ir = noise(n) * np.exp(-np.arange(n) / SR / (seconds / 5.5))
        ir[:int(0.012 * SR)] = 0
        ir = band(ir, lowcut, 5200)
        ir /= np.sqrt((ir ** 2).sum())
        full = np.zeros(size)
        full[:min(n, size)] = ir[:min(n, size)]
        dry = np.zeros(size)
        dry[:len(x)] = x[:, c]
        out[:, c] = dry + wet * np.fft.irfft(np.fft.rfft(x.mean(1) * 0.5 + x[:, c] * 0.5, size) * np.fft.rfft(full), size)
    return out


def save(name, x, peak=0.85, rms=None):
    if x.ndim == 1:
        x = np.stack([x, x], 1)
    x = x - x.mean(0)
    if rms:
        x = x * rms / np.sqrt((x ** 2).mean())
        x = np.tanh(x / peak) * peak         # yumuşak sınırlama
    else:
        x = x * peak / np.abs(x).max()
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print(f"{name:18s} {len(x) / SR:5.2f} sn  tepe {np.abs(x).max():.2f}  rms {np.sqrt((x ** 2).mean()):.3f}")


# --- Müzik: re frig dominant (D Eb F# G A Bb C), 120 bpm ---------------------
D = 38   # D2
CHORDS = [0, 0, 1, 0, 0, 5, 1, 0]            # ölçü başına kök (yarım ton): D D Eb D | D G Eb D


def drone(tr, gain, octave=0):
    t = np.arange(LOOP) / SR
    for midi, a in ((D + octave, 1.0), (D + 7 + octave, 0.5), (D + 12 + octave, 0.35)):
        for det in (-1, 0, 1):
            # Döngüye tam sığan frekanslar: dikiş yok.
            f = round(hz(midi) * LOOP / SR + det * 3) * SR / LOOP
            x = band(saw(f, t, 10, 0, det * 1.7), 40, 700)
            swell = 0.75 + 0.25 * np.sin(2 * np.pi * t * SR / LOOP * 2 + det)
            tr += (x * swell * a * gain)[:, None] * [1 - 0.25 * det, 1 + 0.25 * det]


def music_base():
    tr = track()
    drone(tr, 0.05)
    for bar in range(BARS):
        b = bar * 4
        for beat, g in ((0, 1.0), (1.5, 0.45), (2, 0.75), (3.5, 0.4)):
            put(tr, drum(62, 0.9), b + beat, 0.55 * g)
        for beat in (1, 3):
            put(tr, rim(), b + beat, 0.16, 0.65)
        for k in range(8):
            put(tr, shaker(), b + k * 0.5, 0.10 if k % 2 else 0.05, 0.3)
    # Seyrek lir cevabı
    for beat, m in ((6, 57), (6.5, 58), (7, 54), (14, 54), (14.5, 55), (15, 51), (22, 57), (22.5, 58), (23, 60), (23.5, 58), (30, 55), (30.5, 54), (31, 51)):
        put(tr, pluck(m, 1.5), beat, 0.16, 0.4)
    return reverb(tr)


def music_drive():
    tr = track()
    pattern = [1, 0, .35, .6, .9, 0, .5, .35, 1, .3, .45, .7, .9, .4, .6, .75]
    for bar in range(BARS):
        b = bar * 4
        for k, g in enumerate(pattern):
            if g:
                put(tr, drum(88 if k % 4 else 74, 0.42, click=0.4), b + k * 0.25, 0.34 * g, 0.35 + 0.3 * (k % 2))
        root = D + CHORDS[bar]
        for beat, length in ((0, 0.42), (0.75, 0.2), (1.5, 0.42), (2.5, 0.2), (3, 0.42)):
            put(tr, brass(root, length * 1.1), b + beat, 0.10, 0.45)
            put(tr, brass(root + 7, length * 1.1), b + beat, 0.05, 0.6)
    for k in range(4):          # döngü sonunda davul geçişi
        put(tr, drum(110 - 9 * k, 0.4), 31 + k * 0.25, 0.4)
    return reverb(tr, wet=0.18)


def music_peak():
    tr = track()
    scale = [0, 1, 4, 5, 7, 8, 10, 12]
    figure = [0, 4, 7, 4, 8, 7, 4, 1]
    for bar in range(BARS):
        b = bar * 4
        for k in range(16):     # yaylı ostinato
            step = figure[k % 8] + (1 if CHORDS[bar] == 1 and figure[k % 8] == 0 else 0)
            put(tr, strings(D + 24 + step, 0.12, 0.008, 0.05), b + k * 0.25, 0.05 if k % 4 else 0.075, 0.7)
    melody = [(0, 12, 1.5), (1.5, 13, .5), (2, 16, 2), (4, 17, 1), (5, 16, 1), (6, 13, 2), (8, 13, 1.5), (9.5, 16, .5), (10, 17, 1), (11, 19, 1),
              (12, 16, 3), (16, 19, 1.5), (17.5, 20, .5), (18, 19, 1), (19, 17, 1), (20, 17, 2), (22, 16, 1), (23, 13, 1), (24, 13, 2), (26, 16, 1), (27, 13, 1), (28, 12, 3.5)]
    for beat, m, length in melody:
        put(tr, brass(D + 12 + m, length * BEAT * 0.98, 1.3), beat, 0.11, 0.42)
        put(tr, strings(D + m, length * BEAT * 0.98), beat, 0.05, 0.55)
    for bar in range(0, BARS, 2):
        put(tr, fade_tail(band(noise(int(1.8 * SR)), 2500, 12000) * np.exp(-t_(1.8) / 0.5)), bar * 4, 0.05, 0.5)
    return reverb(tr, 1.9, 0.26)


def music_tension():
    tr = track()
    for beat in range(BARS * 4):     # kalp atışı + saat
        put(tr, drum(48, 0.45, drop=0.8, click=0), beat, 0.6)
        put(tr, drum(44, 0.4, drop=0.8, click=0), beat + 0.28, 0.42)
        for k in range(4):
            put(tr, rim(0.05, 1500), beat + k * 0.25, 0.11 if k == 0 else 0.05, 0.5 + 0.2 * (-1) ** k)
    t = np.arange(LOOP) / SR
    for midi in (D + 36, D + 37):
        f = round(hz(midi) * LOOP / SR) * SR / LOOP
        tremolo = 0.55 + 0.45 * np.sin(2 * np.pi * 12 * t)
        tr += (band(saw(f, t, 10), 200, 4000) * tremolo * 0.028)[:, None]
    return reverb(tr, 1.2, 0.15)


def music_menu():
    tr = track()
    drone(tr, 0.06)
    lines = [(0, 50), (1, 54), (2, 57), (3, 58), (3.5, 57), (4, 54), (6, 51), (7, 50), (8, 51), (9, 55), (10, 58), (11, 60), (11.5, 58), (12, 57), (14, 54),
             (16, 62), (17, 58), (18, 57), (19, 55), (19.5, 54), (20, 55), (22, 58), (23, 55), (24, 51), (25, 55), (26, 54), (27, 51), (28, 50), (30, 45), (31, 50)]
    for beat, m in lines:
        put(tr, pluck(m, 2.6, 0.6), beat, 0.30, 0.42)
        if beat % 4 == 0:
            put(tr, pluck(m - 12, 3.0, 0.2), beat, 0.26, 0.55)
    for beat in range(0, 32, 4):
        put(tr, drum(58, 1.2, click=0.05), beat, 0.32)
        put(tr, drum(70, 0.7, click=0.05), beat + 2.5, 0.14)
    return reverb(tr, 2.6, 0.45)


# --- Efektler ----------------------------------------------------------------
def crowd_murmur():
    """12 sn'lik dikişsiz tribün uğultusu."""
    n = 12 * SR
    f = np.fft.rfftfreq(n, 1 / SR)
    shape = sum(a / (1 + ((f - c) / b) ** 2) for c, b, a in ((330, 170, 1), (620, 260, .7), (1250, 420, .28), (2500, 900, .07))) * (f > 90)
    out = np.zeros((n, 2))
    t = np.arange(n) / n
    for c in (0, 1):
        for k in range(6):     # farklı hızda kabarıp alçalan öbekler
            x = np.fft.irfft(np.exp(2j * np.pi * rng.random(len(f))) * shape, n)
            x /= x.std()
            lfo = 1 + 0.55 * np.sin(2 * np.pi * (rng.integers(2, 26) * t + rng.random())) * np.sin(2 * np.pi * (rng.integers(1, 9) * t + rng.random()))
            out[:, c] += x * lfo
    return out


def ko_boom():
    t = t_(2.2)
    sub = np.sin(2 * np.pi * np.cumsum(34 + 70 * np.exp(-t / 0.07)) / SR) * env(t, 0.002, 0.55)
    crack = band(noise(len(t)), 150, 2400) * env(t, 0.0008, 0.09)
    dust = band(noise(len(t)), 500, 5000) * env(t, 0.08, 0.35)
    x = np.tanh(1.8 * sub + 1.1 * crack) + 0.10 * dust
    return reverb(np.stack([x, x], 1), 2.0, 0.35, circular=False, lowcut=90)


def impact(sub_f, crunch, length):
    t = t_(length)
    sub = np.sin(2 * np.pi * np.cumsum(sub_f * (1 + 1.5 * np.exp(-t / 0.018))) / SR) * env(t, 0.001, length * 0.25)
    grit = band(noise(len(t)), 250, 1900) * env(t, 0.0005, 0.03)
    snap = band(noise(len(t)), 2500, 8000) * env(t, 0.0003, 0.008)
    return fade_tail(np.tanh(1.6 * sub + crunch * grit + 0.4 * snap))


def horn_start():
    tr = np.zeros((int(2.9 * SR), 2))
    for start, m, length, g in ((0, 50, .24, .8), (.26, 50, .24, .8), (.52, 57, 1.5, 1), (.52, 62, 1.5, .6), (.52, 45, 1.5, .6)):
        x = brass(m, length, 1.5)
        i = int(start * SR)
        tr[i:i + len(x)] += (x * g)[:, None]
    x = drum(56, 1.2)
    tr[int(.52 * SR):int(.52 * SR) + len(x)] += x[:, None] * 2.2
    return reverb(tr, 2.0, 0.4, circular=False)


def gong(length=2.6):
    t = t_(length)
    x = sum(a * np.sin(2 * np.pi * 98 * r * t + p) * np.exp(-t * d) for r, a, d, p in
            ((1, 1, 1.4, 0), (1.48, .7, 1.8, 1), (2.03, .6, 2.2, 2), (2.74, .5, 3, .5), (3.41, .4, 3.8, 1.5), (4.63, .3, 5, 2.5), (6.1, .2, 7, .2)))
    x = x * np.minimum(1, t / 0.004) + 0.4 * band(noise(len(t)), 800, 6000) * env(t, 0.001, 0.05)
    return reverb(np.stack([x, x], 1), 1.6, 0.25, circular=False)


def whoosh_fire(length, up):
    t = t_(length)
    u = t / length
    shape = np.minimum(1, u / 0.25) * (1 - u) ** 1.4 if up else np.minimum(1, u / 0.05) * (1 - u) ** 2.5
    low = band(noise(len(t)), 90, 700)
    high = band(noise(len(t)), 700, 4200)
    crackle = band((rng.random(len(t)) > 0.9994) * noise(len(t)) * 5, 900, 7000)
    return fade_tail((low * 1.3 + high * (u if up else 1 - u) * 0.8 + crackle * 0.8) * shape)


def main():
    os.makedirs(OUT, exist_ok=True)
    save("music_menu", music_menu(), rms=0.11)
    save("music_base", music_base(), rms=0.11)
    save("music_drive", music_drive(), rms=0.11)
    save("music_peak", music_peak(), rms=0.10)
    save("music_tension", music_tension(), rms=0.11)
    save("crowd_murmur", crowd_murmur(), rms=0.12)
    save("crowd_gasp", reverb(voices(1.5, 46, "o", 52, -5, 0.10, 0.8), 1.2, 0.3, False), 0.8)
    save("crowd_ole", reverb(voices(1.15, 54, "e", 55, 3, 0.05, 0.45), 1.2, 0.3, False), 0.8)
    save("crowd_roar", reverb(voices(3.4, 80, "a", 56, -2, 0.35, 1.8, 6, 0.7), 1.6, 0.3, False), 0.85)
    save("impact_light", impact(92, 0.8, 0.32), 0.8)
    save("impact_heavy", impact(58, 1.5, 0.6), 0.9)
    save("ko_boom", ko_boom(), 0.92)
    save("round_horn", horn_start(), 0.8)
    save("gong", gong(), 0.8)
    save("blade_ignite", whoosh_fire(0.9, True), rms=0.13)
    save("blade_douse", whoosh_fire(0.5, False), rms=0.12)


if __name__ == "__main__":
    main()
