"""Level-up / XP gem / critical hit sound effects - procedurally generated (original, no license issues).
Usage: python3 gen_level_sfx.py <unity_project_root>"""
import sys, os, wave
import numpy as np
SR = 44100
out = os.path.join(sys.argv[1], "Assets/Resources/Audio")
rng = np.random.default_rng(321)

def write(name, x, peak=0.85):
    x = x / max(1e-6, np.max(np.abs(x))) * peak
    with wave.open(os.path.join(out, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32000).astype("<i2").tobytes())
    print(name, round(len(x) / SR, 2), "s")

def tone(f, t, decay, partials=((1, 1.0), (2, 0.35), (3, 0.12))):
    return sum(a * np.sin(2 * np.pi * f * k * t) for k, a in partials) * np.exp(-t * decay)

def place(buf, sig, start):
    s = int(start * SR); n = min(len(sig), len(buf) - s)
    buf[s:s + n] += sig[:n]

# 1) Level up: bright rising arpeggio + shimmer tail (1.2 s)
d = 1.2; buf = np.zeros(int(SR * d))
for i, f in enumerate([523.25, 659.25, 783.99, 1046.5, 1318.5]):
    t = np.arange(int(SR * (d - i * 0.07))) / SR
    place(buf, tone(f, t, 3.2) * (0.8 + 0.05 * i), i * 0.07)
t = np.arange(len(buf)) / SR
shimmer = np.sin(2 * np.pi * 2093 * t + 3 * np.sin(2 * np.pi * 7 * t)) * np.exp(-((t - 0.45) ** 2) / 0.05) * 0.25
buf += shimmer
buf *= np.minimum(1, t / 0.005)
write("SFX_LevelUp.wav", buf, 0.8)

# 2) XP gem pickup: tiny glassy blip (0.09 s) - pitch is raised in code for pickup chains
d = 0.09; t = np.arange(int(SR * d)) / SR
f = 1500 + 900 * t / d
x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 45) + 0.4 * np.sin(2 * np.pi * 3 * np.cumsum(f) / SR) * np.exp(-t * 70)
x *= np.minimum(1, t / 0.002)
write("SFX_Gem.wav", x, 0.6)

# 3) Critical hit: sharp metallic "ting" + low punch + noise crack (0.35 s)
d = 0.35; t = np.arange(int(SR * d)) / SR
ting = sum(a * np.sin(2 * np.pi * f * t) for f, a in [(2637, 0.6), (3951, 0.35), (5274, 0.2), (6890, 0.12)]) * np.exp(-t * 14)
punch = np.sin(2 * np.pi * (120 * np.exp(-t * 18) + 55) * t) * np.exp(-t * 22) * 0.9
crack = rng.uniform(-1, 1, len(t)) * np.exp(-t * 90) * 0.7
x = ting + punch + crack
x *= np.minimum(1, t / 0.001)
write("SFX_Crit.wav", x, 0.8)

# 4) Upgrade select: confirm chord + whoosh up (0.7 s)
d = 0.7; t = np.arange(int(SR * d)) / SR
chord = sum(tone(f, t, 5.5, ((1, 1.0), (2, 0.25))) for f in [392.0, 587.33, 783.99]) * 0.5
noise = rng.uniform(-1, 1, len(t))
acc = 0.0; y = np.empty_like(noise)
for i in range(len(noise)):
    a = 0.02 + 0.3 * (i / len(noise))
    acc += a * (noise[i] - acc); y[i] = acc
whoosh = y * np.sin(np.pi * np.clip(t / 0.45, 0, 1)) * 0.6
x = chord + whoosh
x *= np.minimum(1, t / 0.004)
write("SFX_UpgradeSelect.wav", x, 0.8)
