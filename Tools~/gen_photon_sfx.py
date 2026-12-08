"""Photon Cannon (EX skill) sound effects - procedurally generated (original, no license issues).
Usage: python3 gen_photon_sfx.py <unity_project_root>"""
import sys, os, wave
import numpy as np
SR = 44100
out = os.path.join(sys.argv[1], "Assets/Resources/Audio")
rng = np.random.default_rng(77)

def write(name, x):
    x = np.clip(x, -1, 1)
    with wave.open(os.path.join(out, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32000).astype("<i2").tobytes())
    print(name, round(len(x) / SR, 2), "s")

def lowpass(x, a):
    y = np.empty_like(x); acc = 0.0
    for i in range(len(x)):
        acc += a * (x[i] - acc); y[i] = acc
    return y

# 1) Charge: rising sweep + shimmer + noise swell (1.0 s)
d = 1.0; t = np.arange(int(SR * d)) / SR
f = 180 + 1400 * (t / d) ** 2
ph = 2 * np.pi * np.cumsum(f) / SR
x = np.sin(ph) * 0.5 + np.sin(ph * 2.01) * 0.25 + np.sin(ph * 3.02) * 0.12
x += lowpass(rng.uniform(-1, 1, len(t)), 0.2) * (t / d) * 0.8
x *= np.minimum(1, t / 0.05) * (0.3 + 0.7 * t / d)
write("SFX_PhotonCharge.wav", x / np.max(np.abs(x)) * 0.85)

# 2) Fire: big low boom + bright zap (1.6 s)
d = 1.6; t = np.arange(int(SR * d)) / SR
boom = np.sin(2 * np.pi * 55 * t * np.exp(-t * 1.5)) * np.exp(-t * 2.2)
zapf = 2400 * np.exp(-t * 5) + 300
zap = np.sign(np.sin(2 * np.pi * np.cumsum(zapf) / SR)) * np.exp(-t * 6) * 0.4
noise = lowpass(rng.uniform(-1, 1, len(t)), 0.25) * np.exp(-t * 3) * 1.5
x = boom * 1.2 + zap + noise
write("SFX_PhotonFire.wav", x / np.max(np.abs(x)) * 0.95)

# 3) Beam loop: seamless 2 s hum (integer number of cycles for every partial)
d = 2.0; n = int(SR * d); t = np.arange(n) / SR
x = np.zeros(n)
for f0, a in [(60, 0.5), (120, 0.35), (241, 0.2), (480, 0.12), (962, 0.06)]:
    x += np.sin(2 * np.pi * f0 * t) * a
x *= 0.75 + 0.25 * np.sin(2 * np.pi * 8 * t)              # 8 Hz wobble (16 cycles in 2 s)
crackle = rng.uniform(-1, 1, n); crackle = crackle - lowpass(np.concatenate([crackle, crackle]), 0.3)[n:]
x += crackle * 0.12
write("SFX_PhotonLoop.wav", x / np.max(np.abs(x)) * 0.7)

# 4) Ready chime (0.9 s)
d = 0.9; t = np.arange(int(SR * d)) / SR; x = np.zeros_like(t)
for k, f0 in enumerate([880, 1320, 1760]):
    s = int(k * 0.08 * SR); tt = t[: len(t) - s]
    x[s:] += np.sin(2 * np.pi * f0 * tt) * np.exp(-tt * 5) + 0.3 * np.sin(2 * np.pi * f0 * 2.5 * tt) * np.exp(-tt * 9)
write("SFX_ExReady.wav", x / np.max(np.abs(x)) * 0.7)
