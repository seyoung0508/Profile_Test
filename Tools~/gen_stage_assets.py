"""Stage-specific procedural assets: 3 ground textures (2048, memory profiler targets) and extra SFX.
Usage: python gen_stage_assets.py <unity_project_root>"""
import sys, os, wave
import numpy as np
from PIL import Image

root = sys.argv[1]
tex_dir = os.path.join(root, "Assets/Art/Textures"); aud_dir = os.path.join(root, "Assets/Resources/Audio")
SR = 44100

def value_noise(size, cells, seed):
    r = np.random.default_rng(seed)
    g = r.random((cells + 1, cells + 1)); g[-1, :] = g[0, :]; g[:, -1] = g[:, 0]      # tileable
    x = np.linspace(0, cells, size, endpoint=False); xi = x.astype(int); xf = x - xi; xf = xf * xf * (3 - 2 * xf)
    a = g[xi][:, xi]; b = g[xi][:, xi + 1]; c = g[xi + 1][:, xi]; d = g[xi + 1][:, xi + 1]
    u = xf[None, :]; v = xf[:, None]
    return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v

def fbm(size, base, octaves, seed):
    out = np.zeros((size, size)); amp = 1; tot = 0
    for o in range(octaves):
        out += value_noise(size, base * 2 ** o, seed + o) * amp; tot += amp; amp *= 0.5
    return out / tot

def voronoi_edges(size, cells, seed):
    """distance to the nearest cell border (tileable F2-F1)"""
    r = np.random.default_rng(seed)
    pts = (np.arange(cells)[:, None, None] + r.random((cells, cells, 2)) * 0 ) # placeholder for shape
    jit = r.random((cells, cells, 2))
    ys, xs = np.mgrid[0:size, 0:size] / size * cells
    f1 = np.full((size, size), 9.0); f2 = np.full((size, size), 9.0)
    for dy in range(-1, 2):
        for dx in range(-1, 2):
            cy = (np.floor(ys).astype(int) + dy); cx = (np.floor(xs).astype(int) + dx)
            p = jit[cy % cells, cx % cells]
            d = np.hypot(cx + p[..., 1] - xs, cy + p[..., 0] - ys)
            f2 = np.where(d < f1, f1, np.minimum(f2, d)); f1 = np.minimum(f1, d)
    return f2 - f1

def save(rgb, name):
    Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).save(os.path.join(tex_dir, name), optimize=True)
    print("tex", name)

S = 2048
# --- Stage 1: cracked desert earth
n = fbm(S, 6, 6, 21); e = voronoi_edges(S, 14, 22); fine = np.random.default_rng(23).normal(0, 5, (S, S))
crack = np.clip(1 - e / 0.06, 0, 1) ** 2
base = np.stack([196 + n * 40, 150 + n * 34, 98 + n * 26], -1) + fine[..., None]
base *= (1 - crack[..., None] * 0.55)
save(base, "T_Ground_Desert_2048.png")
# --- Stage 2: dark forest floor (soil + moss + leaf litter)
n = fbm(S, 8, 6, 31); m = fbm(S, 5, 4, 32); leaves = fbm(S, 64, 2, 33)
moss = np.clip((m - 0.48) * 4, 0, 1)
soil = np.stack([62 + n * 30, 48 + n * 24, 34 + n * 16], -1)
mossc = np.stack([52 + n * 30, 74 + n * 36, 34 + n * 14], -1)
col = soil * (1 - moss[..., None]) + mossc * moss[..., None]
leaf = np.clip((leaves - 0.66) * 12, 0, 1)[..., None] * np.array([70, 34, 2]) * (0.5 + n[..., None])
save(col + leaf + np.random.default_rng(34).normal(0, 6, (S, S))[..., None], "T_Ground_Forest_2048.png")
# --- Stage 3: alien ground (purple rock + glowing cyan veins)
n = fbm(S, 7, 6, 41); e = voronoi_edges(S, 9, 42)
vein = np.clip(1 - e / 0.035, 0, 1) ** 3
col = np.stack([70 + n * 50, 40 + n * 30, 92 + n * 56], -1) * (1 - vein[..., None] * 0.3)
col = col + vein[..., None] * np.array([20, 190, 170])
save(col + np.random.default_rng(43).normal(0, 5, (S, S))[..., None], "T_Ground_Alien_2048.png")
glow = vein[..., None] * np.array([40, 255, 220])
save(glow[::2, ::2], "T_Ground_Alien_Emissive_1024.png")

# ------------------------------------------------------------------ audio
def write_wav(name, data):
    data = np.clip(data, -1, 1); pcm = (data * 32000).astype('<i2')
    with wave.open(os.path.join(aud_dir, name), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    print("wav", name)

def lowpass(x, a):
    from itertools import accumulate
    y = np.empty_like(x); acc = 0.0
    for i, v in enumerate(x): acc += a * (v - acc); y[i] = acc
    return y

t = lambda d: np.arange(int(SR * d)) / SR
def chime(freqs, dur, step=0.07, decay=5):
    tt = t(dur); s = np.zeros(len(tt))
    for k, f in enumerate(freqs):
        st = int(k * step * SR); u = tt[: len(tt) - st]
        s[st:] += (np.sin(2 * np.pi * f * u) + 0.3 * np.sin(4 * np.pi * f * u)) * np.exp(-u * decay)
    return s / np.max(np.abs(s)) * 0.7

write_wav("SFX_Pickup.wav", chime([880, 1175, 1568, 2093], 0.7, 0.05, 7))
write_wav("SFX_ComboUp.wav", chime([392, 523, 659, 784, 1046, 1318], 1.2, 0.06, 4))
write_wav("SFX_ComboBreak.wav", chime([440, 330, 247], 0.6, 0.08, 7) * 0.8)
write_wav("SFX_StageClear.wav", chime([523, 659, 784, 1046, 784, 1046, 1318], 2.4, 0.12, 2.5))
tt = t(2.6); r = np.random.default_rng(51)
f = 70 + 40 * np.sin(np.pi * tt / 2.6)
ph = 2 * np.pi * np.cumsum(f) / SR
roar = (np.sign(np.sin(ph)) * 0.5 + np.sin(ph * 1.5) * 0.4 + r.uniform(-1, 1, len(tt)) * 0.6)
roar = lowpass(roar, 0.08) * np.minimum(1, tt / 0.25) * np.exp(-np.maximum(0, tt - 1.6) * 3)
write_wav("SFX_BossRoar.wav", roar / np.max(np.abs(roar)) * 0.9)
