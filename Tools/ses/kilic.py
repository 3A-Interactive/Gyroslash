"""Kılıç seslerini üretir: savuruş, isabet, kalkana çarpma (dış ses dosyası yok, hepsi sentez).

    python Tools/ses/kilic.py           # Assets/Audio/Sword altına yazar (numpy gerekir)

Her türden beş çeşit var, CombatAudio rastgele birini çalar. Sesler sıfırdan hemen başlar ki vuruşla aynı anda duyulsun.
"""
import os

import numpy as np

import uret
from uret import SR, band, env, fade_tail, noise, reverb, save, t_

uret.OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Audio", "Sword")
uret.rng = rng = np.random.default_rng(23)


def moving_band(curve, width, size=512):
    """Merkezi curve(u) Hz'de gezen gürültü bandı (width: oktav). Çakışan pencerelerle süzülür."""
    def make(length):
        n = int(length * SR)
        x = noise(n + 2 * size)
        out = np.zeros_like(x)
        win = np.hanning(size + 1)[:-1]
        f = np.fft.rfftfreq(size, 1 / SR) + 1
        for i in range(0, len(x) - size, size // 4):
            u = np.clip((i - size / 2) / n, 0, 1)
            g = np.exp(-0.5 * (np.log2(f / curve(u)) / width) ** 2) * np.sqrt(1000 / curve(u))
            out[i:i + size] += np.fft.irfft(np.fft.rfft(x[i:i + size] * win) * g, size) * win
        return out[size:size + n]
    return make


def swing(length, low, high, peak, edge):
    """Vuuş: bant yükselip alçalır, gövdesi pes hava, üstünde ince çelik hışırtısı."""
    t = t_(length)
    u = t / length

    def curve(v):
        return low + (high - low) * np.exp(-((v - peak) / 0.22) ** 2)
    shape = np.where(u < peak, (u / peak) ** 1.6, np.clip((1 - u) / (1 - peak), 0, 1) ** 1.9)
    air = moving_band(curve, 0.55)(length)
    body = moving_band(lambda v: curve(v) * 0.38, 0.5)(length)
    hiss = moving_band(lambda v: curve(v) * 3.6, 0.35)(length)
    x = (air + 0.8 * body + edge * hiss) * shape
    return fade_tail(np.tanh(x / np.abs(x).max() * 1.6), 0.04)


def ring(partials, decay, length):
    t = t_(length)
    x = np.zeros_like(t)
    for f, a in partials:
        f *= rng.uniform(0.985, 1.015)
        beat = 1 + 0.25 * np.sin(2 * np.pi * rng.uniform(5, 14) * t + rng.uniform(0, 6))
        x += a * beat * np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / (decay * (900 / f) ** 0.55))
    return x


def hit(sub, slice_hz, crunch, length=0.42):
    """İsabet: tok gövde darbesi, deri şaklaması, kısa kesik sesi."""
    t = t_(length)
    thud = np.sin(2 * np.pi * np.cumsum(sub * (1 + 1.8 * np.exp(-t / 0.014))) / SR) * env(t, 0.0008, 0.075)
    slap = band(noise(len(t)), 350, 1700) * env(t, 0.0005, 0.022)
    cut = moving_band(lambda v: slice_hz * (1 - 0.55 * v), 0.5)(length) * env(t, 0.004, 0.055)
    grit = band((rng.random(len(t)) > 0.985) * noise(len(t)) * 3, 500, 4200) * env(t, 0.003, 0.045)
    blade = ring([(2350, .5), (3720, .35), (5480, .22)], 0.05, length)
    return fade_tail(np.tanh(1.7 * thud + 1.1 * slap + 1.0 * cut / cut.std() * 0.28 + crunch * grit + 0.10 * blade))


def block(wood, metal, bright, length=0.95):
    """Blok: önce kalkanın tahtası tok bir "tak" der, sonra çelik çınlar."""
    t = t_(length)
    knock = sum(a * np.sin(2 * np.pi * wood * r * t * (1 + 0.15 * np.exp(-t / 0.01))) * env(t, 0.0006, d)
                for r, a, d in ((1, 1.0, .050), (1.62, .7, .036), (2.35, .45, .026), (3.4, .3, .016)))
    clack = band(noise(len(t)), 900, 7500) * env(t, 0.0003, 0.009)
    steel = ring([(metal, 1), (metal * 1.51, .8), (metal * 2.13, .65), (metal * 2.77, .5), (metal * 3.62, .35 * bright), (metal * 4.71, .25 * bright)], 0.20, length)
    scrape = moving_band(lambda v: 5200 - 2200 * v, 0.4)(length) * env(t, 0.012, 0.05)
    return fade_tail(np.tanh(1.5 * knock + 0.9 * clack + 0.42 * steel * np.minimum(1, t / 0.0015) + 0.5 * bright * scrape), 0.08)


def room(x, wet):
    return reverb(np.stack([x, x], 1), 0.5, wet, circular=False, lowcut=300)


def main():
    os.makedirs(uret.OUT, exist_ok=True)
    for i, a in enumerate(((.36, 420, 1500, .34, .16), (.30, 520, 1900, .32, .22), (.42, 340, 1250, .38, .12), (.33, 460, 1700, .30, .18), (.38, 380, 1400, .40, .20)), 1):
        save(f"sword_swing_{i}", swing(*a), 0.7)
    for i, a in enumerate(((72, 3200, .5), (84, 3800, .35), (62, 2800, .7), (78, 4200, .45), (68, 3400, .6)), 1):
        save(f"sword_hit_{i}", room(hit(*a), 0.08), 0.88)
    for i, a in enumerate(((210, 1180, .8), (185, 1340, 1.0), (240, 1020, .6), (200, 1490, .9), (170, 1110, .7)), 1):
        save(f"sword_block_{i}", room(block(*a), 0.12), 0.85)


if __name__ == "__main__":
    main()
