"""Procedural sound effects for boss patterns, status effects and the Photon Cannon cut-in.
Run:  python gen_boss_sfx.py <project>/Assets/Resources/Audio   (numpy only)"""
import sys, os, wave
import numpy as np

SR = 44100
OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(2026)
t = lambda d: np.arange(int(SR * d)) / SR


def write_wav(name, data, peak=0.9):
    data = data / max(1e-6, np.max(np.abs(data))) * peak
    pcm = (np.clip(data, -1, 1) * 32000).astype('<i2')
    with wave.open(os.path.join(OUT, name), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    print("wav", name)


def lowpass(x, a):
    """one-pole low pass; a may be a scalar or a per-sample array"""
    a = np.broadcast_to(np.asarray(a, dtype=float), x.shape)
    y = np.empty_like(x); acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc); y[i] = acc
    return y


def highpass(x, a):
    return x - lowpass(x, a)


def env(tt, attack, decay):
    return np.minimum(1, tt / max(1e-4, attack)) * np.exp(-tt * decay)


def noise(d):
    return rng.uniform(-1, 1, int(SR * d))


def place(dst, src, at):
    i = int(at * SR); n = min(len(src), len(dst) - i)
    dst[i:i + n] += src[:n]


# ---- heartbeat (1.0 s loop: lub - dub)
def beat(d, f, amp):
    tt = t(d)
    return (np.sin(2 * np.pi * f * tt * (1 - 0.3 * tt / d)) + 0.4 * lowpass(noise(d), 0.03)) * env(tt, 0.008, 18) * amp
hb = np.zeros(int(SR * 1.0))
place(hb, beat(0.25, 52, 1.0), 0.0)
place(hb, beat(0.22, 62, 0.75), 0.27)
write_wav("SFX_Heartbeat.wav", hb)

# ---- panting (1.6 s loop: two breaths)
pant = np.zeros(int(SR * 1.6))
for k, (at, d, amp) in enumerate([(0.0, 0.32, 0.8), (0.4, 0.3, 1.0), (0.8, 0.32, 0.75), (1.2, 0.3, 0.95)]):
    tt = t(d)
    breath = highpass(lowpass(noise(d), 0.25 if k % 2 else 0.18), 0.02)
    voiced = np.sin(2 * np.pi * (180 if k % 2 else 150) * tt) * 0.08
    shape = np.sin(np.pi * np.clip(tt / d, 0, 1)) ** 1.5
    place(pant, (breath + voiced) * shape * amp, at)
write_wav("SFX_Panting.wav", pant, 0.7)

# ---- tidal wave: rising roar of water (3.2 s)
d = 3.2; tt = t(d)
cut = 0.02 + 0.2 * np.clip(tt / 2.2, 0, 1) ** 2
wv = lowpass(noise(d), cut) * (0.3 + 0.7 * np.clip(tt / 2.2, 0, 1)) * np.exp(-np.maximum(0, tt - 2.6) * 6)
wv += 0.5 * lowpass(noise(d), 0.01) * np.clip(tt / 1.5, 0, 1)
write_wav("SFX_WaterWave.wav", wv)

# ---- splash (0.9 s)
d = 0.9; tt = t(d)
sp = highpass(noise(d), 0.05) * env(tt, 0.005, 7)
for k in range(28):
    at = rng.uniform(0.02, 0.6); f0 = rng.uniform(500, 1600); dd = rng.uniform(0.03, 0.08)
    u = t(dd)
    place(sp, np.sin(2 * np.pi * f0 * u * (1 + 3 * u)) * env(u, 0.002, 60) * 0.35, at)
write_wav("SFX_Splash.wav", sp)

# ---- spike launch (whoosh 0.35 s) / impact (0.4 s)
d = 0.35; tt = t(d)
write_wav("SFX_SpikeLaunch.wav", lowpass(noise(d), 0.03 + 0.4 * tt / d) * np.sin(np.pi * tt / d) ** 2, 0.7)
d = 0.4; tt = t(d)
imp = np.sin(2 * np.pi * 70 * tt) * env(tt, 0.002, 18) + highpass(noise(d), 0.3) * env(tt, 0.001, 35) * 0.8
write_wav("SFX_SpikeImpact.wav", imp)

# ---- bite crunch (0.45 s)
d = 0.45; bite = np.zeros(int(SR * d))
for at in (0.0, 0.05, 0.11, 0.16):
    u = t(0.08)
    place(bite, highpass(noise(0.08), 0.15) * env(u, 0.001, 40), at)
u = t(0.3)
place(bite, np.sin(2 * np.pi * 90 * u) * env(u, 0.002, 14) * 0.8, 0.0)
write_wav("SFX_Bite.wav", bite)

# ---- paw swipe whoosh (0.5 s)
d = 0.5; tt = t(d)
write_wav("SFX_PawSwipe.wav", lowpass(noise(d), 0.05 + 0.25 * np.sin(np.pi * tt / d)) * np.sin(np.pi * tt / d) ** 3, 0.8)

# ---- tiger roar (2.4 s): growling saw with formant sweep
d = 2.4; tt = t(d)
f = 95 + 55 * np.sin(np.pi * np.clip(tt / 1.6, 0, 1)) - 25 * np.clip((tt - 1.6) / 0.8, 0, 1)
ph = 2 * np.pi * np.cumsum(f) / SR
saw = 2 * ((ph / (2 * np.pi)) % 1) - 1
growl = 1 + 0.5 * np.sin(2 * np.pi * 28 * tt)
roar = lowpass(saw * growl + noise(d) * 0.5, 0.07 + 0.05 * np.sin(np.pi * tt / d)) * np.minimum(1, tt / 0.18) * np.exp(-np.maximum(0, tt - 1.7) * 4)
write_wav("SFX_TigerRoar.wav", roar)

# ---- stun ring (1.0 s): thump + tinnitus
d = 1.0; tt = t(d)
stun = np.sin(2 * np.pi * 60 * tt) * env(tt, 0.003, 10) + np.sin(2 * np.pi * 3400 * tt) * 0.25 * np.exp(-tt * 2.5)
write_wav("SFX_Stun.wav", stun, 0.8)

# ---- spider self-destruct pop (0.45 s)
d = 0.45; tt = t(d)
pop = np.sin(2 * np.pi * (220 * np.exp(-tt * 9) + 40) * tt) * env(tt, 0.002, 9) + lowpass(noise(d), 0.25) * env(tt, 0.001, 16)
write_wav("SFX_SpiderPop.wav", pop)

# ---- web cast (0.7 s): stretchy twang + hiss
d = 0.7; tt = t(d)
web = np.sin(2 * np.pi * (300 + 500 * tt) * tt) * env(tt, 0.01, 5) * 0.5 + highpass(noise(d), 0.4) * np.sin(np.pi * tt / d) * 0.4
write_wav("SFX_WebCast.wav", web, 0.7)

# ---- poison bubbles (1.4 s)
d = 1.4; bub = lowpass(noise(d), 0.02) * 0.4
for k in range(40):
    at = rng.uniform(0, 1.3); f0 = rng.uniform(250, 700); u = t(0.06)
    place(bub, np.sin(2 * np.pi * f0 * u * (1 + 6 * u)) * env(u, 0.003, 45) * 0.6, at)
write_wav("SFX_PoisonBubble.wav", bub, 0.7)

# ---- warning alarm (1.1 s): two-tone
d = 1.1; tt = t(d)
tone = np.where((tt * 4).astype(int) % 2 == 0, 740, 554)
alarm = np.sign(np.sin(2 * np.pi * np.cumsum(tone) / SR)) * 0.3 * np.exp(-np.maximum(0, tt - 0.8) * 10)
write_wav("SFX_Warning.wav", lowpass(alarm, 0.2), 0.6)

# ---- cinematic cut-in (1.4 s): impact + metallic shimmer rising
d = 1.4; tt = t(d)
hit = np.sin(2 * np.pi * 48 * tt) * env(tt, 0.002, 5) + lowpass(noise(d), 0.2) * env(tt, 0.001, 12)
shimmer = sum(np.sin(2 * np.pi * f * tt * (1 + 0.15 * tt)) / (i + 1) for i, f in enumerate([1320, 1980, 2640, 3520, 4400]))
shimmer = shimmer * np.clip(tt / 1.0, 0, 1) ** 2 * np.exp(-np.maximum(0, tt - 1.1) * 12) * 0.35
write_wav("SFX_CinematicHit.wav", hit + shimmer)
print("BOSS SFX DONE")
