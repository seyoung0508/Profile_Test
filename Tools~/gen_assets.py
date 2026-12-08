"""Procedural asset generator for profile_test (textures + sound effects).
All output is original (generated), so there are no license issues.
Usage: python3 gen_assets.py <unity_project_root>
"""
import sys, os, wave, struct
import numpy as np
from PIL import Image, ImageFilter

root = sys.argv[1]
tex_dir = os.path.join(root, "Assets/Art/Textures")
aud_dir = os.path.join(root, "Assets/Resources/Audio")
os.makedirs(tex_dir, exist_ok=True); os.makedirs(aud_dir, exist_ok=True)
rng = np.random.default_rng(1234)

def value_noise(size, cells, seed):
    r = np.random.default_rng(seed)
    g = r.random((cells + 1, cells + 1))
    x = np.linspace(0, cells, size, endpoint=False)
    xi = x.astype(int); xf = x - xi
    xf = xf * xf * (3 - 2 * xf)
    a = g[xi][:, xi]; b = g[xi][:, xi + 1]; c = g[xi + 1][:, xi]; d = g[xi + 1][:, xi + 1]
    u = xf[None, :]; v = xf[:, None]
    return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v

def fbm(size, base, octaves, seed):
    out = np.zeros((size, size)); amp = 1; tot = 0
    for o in range(octaves):
        out += value_noise(size, base * (2 ** o), seed + o) * amp; tot += amp; amp *= 0.5
    return out / tot

def save(arr, name):
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img.save(os.path.join(tex_dir, name), optimize=True); print("tex", name, img.size)

# 1) Ground concrete 2048 (deliberately large: memory profiler target)
S = 2048
n = fbm(S, 8, 6, 1)
fine = rng.normal(0, 6, (S, S))
base = 95 + n * 70 + fine
# tile grid lines
grid = np.ones((S, S)); step = 256
grid[::step, :] = 0.55; grid[:, ::step] = 0.55
grid[1::step, :] = 0.7; grid[:, 1::step] = 0.7
g = base * grid
save(np.stack([g * 0.98, g, g * 1.02], -1), "T_Ground_Concrete_2048.png")

# 2) Brick wall 2048
S = 2048
bw, bh = 256, 96
y, x = np.mgrid[0:S, 0:S]
row = y // bh
xo = (x + (row % 2) * (bw // 2)) % bw
yo = y % bh
mortar = (xo < 10) | (yo < 10)
n = fbm(S, 16, 5, 7)
brick_tint = value_noise(S, 21, 99)
r = 140 + 50 * brick_tint + 30 * n + rng.normal(0, 5, (S, S))
gch = 62 + 25 * brick_tint + 20 * n
b = 48 + 15 * n
r[mortar] = 170 + 20 * n[mortar]; gch[mortar] = 165 + 20 * n[mortar]; b[mortar] = 155 + 20 * n[mortar]
save(np.stack([r, gch, b], -1), "T_Wall_Brick_2048.png")

# 3) Wood crate 1024
S = 1024
y, x = np.mgrid[0:S, 0:S]
plank = (y // 128) % 2
grain = np.sin((x / S) * 60 + fbm(S, 4, 4, 3) * 12) * 0.5 + 0.5
r = 120 + 50 * grain + plank * 10; gch = 82 + 35 * grain + plank * 6; b = 45 + 20 * grain
frame = (x < 70) | (x > S - 70) | (y < 70) | (y > S - 70) | (np.abs(x - y) < 45) 
r[frame] *= 0.75; gch[frame] *= 0.75; b[frame] *= 0.75
save(np.stack([r, gch, b], -1), "T_Crate_Wood_1024.png")

# 4) Rusty metal 1024
S = 1024
n = fbm(S, 6, 6, 11); rust = fbm(S, 10, 5, 12) > 0.55
y, x = np.mgrid[0:S, 0:S]
band = ((y % 256) < 16)
r = 70 + 60 * n; gch = 85 + 55 * n; b = 95 + 50 * n
r[rust] = 140 + 40 * n[rust]; gch[rust] = 70 + 25 * n[rust]; b[rust] = 35 + 10 * n[rust]
r[band] *= 0.6; gch[band] *= 0.6; b[band] *= 0.6
save(np.stack([r, gch, b], -1), "T_Metal_Rust_1024.png")

# ---------------- audio -----------------
SR = 44100
def write_wav(name, data, sr=SR, ch=1):
    data = np.clip(data, -1, 1)
    pcm = (data * 32000).astype('<i2')
    with wave.open(os.path.join(aud_dir, name), 'wb') as w:
        w.setnchannels(ch); w.setsampwidth(2); w.setframerate(sr); w.writeframes(pcm.tobytes())
    print("wav", name, round(len(pcm) / sr / ch, 2), "s")

def env(n, attack=0.002, decay=0.15):
    t = np.arange(n) / SR
    e = np.minimum(1, t / attack) * np.exp(-t / decay)
    return e

def lowpass(x, a):
    y = np.zeros_like(x); acc = 0.0
    for i in range(len(x)):
        acc += a * (x[i] - acc); y[i] = acc
    return y

def gunshot(dur, decay, lp, boom_hz, boom_amt, crack=1.0, seed=0):
    n = int(SR * dur); r = np.random.default_rng(seed)
    noise = r.uniform(-1, 1, n)
    body = lowpass(noise, lp) * env(n, 0.001, decay) * 2.2
    t = np.arange(n) / SR
    boom = np.sin(2 * np.pi * boom_hz * t * np.exp(-t * 6)) * env(n, 0.002, decay * 1.4) * boom_amt
    crackn = noise * env(n, 0.0005, 0.012) * crack
    s = body + boom + crackn
    return s / np.max(np.abs(s)) * 0.9

write_wav("SFX_Pistol.wav", gunshot(0.45, 0.07, 0.35, 140, 0.6, seed=1))
write_wav("SFX_SMG.wav", gunshot(0.25, 0.045, 0.45, 180, 0.4, seed=2))
write_wav("SFX_Shotgun.wav", gunshot(0.9, 0.16, 0.22, 90, 1.0, seed=3))
write_wav("SFX_Rifle.wav", gunshot(0.6, 0.09, 0.3, 110, 0.8, seed=4))
write_wav("SFX_LMG.wav", gunshot(0.5, 0.08, 0.28, 100, 0.9, seed=5))
write_wav("SFX_Sniper.wav", gunshot(1.4, 0.25, 0.2, 70, 1.0, crack=1.5, seed=6))

def click(freq, dur, seed):
    n = int(SR * dur); t = np.arange(n) / SR; r = np.random.default_rng(seed)
    return (np.sin(2 * np.pi * freq * t) * 0.5 + r.uniform(-1, 1, n) * 0.5) * env(n, 0.0005, 0.01)

n = int(SR * 1.2); reload = np.zeros(n)
for at, f in [(0.1, 900), (0.45, 600), (0.95, 1200)]:
    c = click(f, 0.08, int(f)); i = int(at * SR); reload[i:i + len(c)] += c
write_wav("SFX_Reload.wav", reload * 0.8)
write_wav("SFX_Empty.wav", click(2000, 0.06, 9))

n = int(SR * 2.0); r = np.random.default_rng(10); t = np.arange(n) / SR
exp_ = lowpass(r.uniform(-1, 1, n), 0.08) * env(n, 0.003, 0.5) * 4 + np.sin(2 * np.pi * 45 * t) * env(n, 0.005, 0.6)
write_wav("SFX_Explosion.wav", exp_ / np.max(np.abs(exp_)) * 0.95)

def growl(f0, dur, seed, down=True):
    n = int(SR * dur); t = np.arange(n) / SR; r = np.random.default_rng(seed)
    f = f0 * (1 - 0.5 * t / dur if down else 1 + 0.3 * t / dur)
    ph = 2 * np.pi * np.cumsum(f) / SR
    s = np.sign(np.sin(ph)) * 0.4 + np.sin(ph * 2.01) * 0.3 + r.uniform(-1, 1, n) * 0.25
    s = lowpass(s, 0.15) * env(n, 0.02, dur * 0.5) * 2.5
    return s / np.max(np.abs(s)) * 0.8
write_wav("SFX_EnemyHurt.wav", growl(220, 0.3, 11))
write_wav("SFX_EnemyDeath.wav", growl(160, 0.9, 12))
write_wav("SFX_EnemyAttack.wav", growl(120, 0.5, 13, down=False))
write_wav("SFX_PlayerHurt.wav", growl(300, 0.25, 14))

def chime(freqs, dur):
    n = int(SR * dur); t = np.arange(n) / SR; s = np.zeros(n)
    for k, f in enumerate(freqs):
        st = int(k * 0.09 * SR); tt = t[: n - st]
        s[st:] += np.sin(2 * np.pi * f * tt) * np.exp(-tt * 4)
    return s / np.max(np.abs(s)) * 0.7
write_wav("SFX_Upgrade.wav", chime([523, 659, 784, 1046], 1.2))
write_wav("SFX_WaveStart.wav", chime([220, 196, 175, 147], 1.6))
write_wav("SFX_HitMarker.wav", click(3000, 0.04, 15) * 0.6)

# Ambient music loop: 90 s stereo PCM (deliberately big: Memory/Audio import target)
dur = 90; n = SR * dur; t = np.arange(n) / SR
notes = [55, 65.4, 73.4, 49]
L = np.zeros(n); R = np.zeros(n)
for i, f in enumerate(notes):
    seg = (t // 11.25).astype(int) % 4 == i
    pad = (np.sin(2 * np.pi * f * t) + 0.5 * np.sin(2 * np.pi * f * 1.5 * t + 0.3) + 0.3 * np.sin(2 * np.pi * f * 2.003 * t))
    L += pad * seg; R += np.roll(pad, 300) * seg
lfo = 0.6 + 0.4 * np.sin(2 * np.pi * t / 7.5)
wind = lowpass(np.random.default_rng(16).uniform(-1, 1, n), 0.01) * 3
L = (L * 0.25 * lfo + wind * 0.4); R = (R * 0.25 * lfo + np.roll(wind, 2000) * 0.4)
fade = np.minimum(1, np.minimum(t, dur - t) / 2.0)
L *= fade; R *= fade
st = np.empty(n * 2); st[0::2] = L; st[1::2] = R
st = st / np.max(np.abs(st)) * 0.6
write_wav("MUS_Ambient_Loop.wav", st, ch=2)
