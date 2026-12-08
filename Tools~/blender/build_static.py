"""Builds the static (non-rigged) assets: rifle view model, heart pickup and stage props.
Run:  python build_static.py <out_dir>   (bpy pip module, Blender 4.2+/5.x)"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from ptlib import Builder, reset, export_fbx, write_palettes, palette_uv

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)

def empty(name, loc):
    e = bpy.data.objects.new(name, None)
    e.location = loc
    bpy.context.scene.collection.objects.link(e)
    return e

def save(name, extra=()):
    export_fbx(os.path.join(OUT, name + ".fbx"), animated=False, extra_types=extra)

# =========================================================== RIFLE  (barrel points to Blender -Y = Unity +Z)
def rifle():
    reset()
    b = Builder("Rifle")
    D, M, P, T, H = "gun_dark", "gun_metal", "polymer", "tan", "steel_hi"
    # upper / lower receiver
    b.cube((0, -0.04, 0.035), (0.052, 0.30, 0.07), M)
    b.cube((0, 0.0, -0.018), (0.046, 0.22, 0.05), D)
    b.cube((0, -0.12, -0.012), (0.05, 0.08, 0.04), D)             # magwell
    b.cube((0.027, -0.05, 0.045), (0.004, 0.07, 0.025), D)        # ejection port cover
    b.cube((0, 0.11, 0.06), (0.02, 0.03, 0.012), H)                # charging handle
    # top rail (picatinny teeth)
    b.cube((0, -0.2, 0.078), (0.03, 0.62, 0.012), D)
    for i in range(22):
        b.cube((0, 0.08 - i * 0.027, 0.088), (0.034, 0.012, 0.008), M)
    # handguard (tan) with side vents
    b.cube((0, -0.34, 0.035), (0.064, 0.30, 0.072), T)
    for side in (-1, 1):
        for i in range(5):
            b.cube((side * 0.033, -0.24 - i * 0.05, 0.03), (0.004, 0.03, 0.018), D)
    # barrel / gas block / muzzle brake
    b.cyl((0, -0.49, 0.035), (0, -0.68, 0.035), 0.011, 0.011, D, seg=10)
    b.cube((0, -0.52, 0.045), (0.026, 0.03, 0.04), D)
    b.cyl((0, -0.68, 0.035), (0, -0.74, 0.035), 0.017, 0.017, M, seg=8)
    for i in range(3):
        b.cube((0, -0.69 - i * 0.017, 0.052), (0.02, 0.006, 0.01), D)
    # front sight post
    b.cube((0, -0.47, 0.1), (0.01, 0.012, 0.03), D)
    # red dot optic
    b.cube((0, -0.06, 0.098), (0.03, 0.05, 0.016), D)
    b.cyl((0, 0.0, 0.125), (0, -0.12, 0.125), 0.024, 0.026, D, seg=12)
    b.cyl((0, 0.002, 0.125), (0, -0.004, 0.125), 0.019, 0.019, "red_lens", seg=12)
    b.cube((0.03, -0.06, 0.125), (0.012, 0.025, 0.02), M)          # windage knob
    # pistol grip + trigger guard + trigger
    b.cube((0, 0.07, -0.085), (0.04, 0.05, 0.12), P, rot=(-20, 0, 0))
    b.cube((0, 0.0, -0.062), (0.012, 0.11, 0.008), D)
    b.cube((0, 0.02, -0.04), (0.006, 0.01, 0.03), H, rot=(15, 0, 0))
    # curved magazine (3 segments)
    for i, (y, z, a) in enumerate([(-0.115, -0.07, 4), (-0.125, -0.135, 12), (-0.142, -0.195, 22)]):
        b.cube((0, y, z), (0.034, 0.072, 0.07), "ammo_green" if i else P, rot=(a, 0, 0))
    b.cube((0, -0.15, -0.232), (0.04, 0.08, 0.014), P, rot=(26, 0, 0))
    # vertical foregrip
    b.cyl((0, -0.36, -0.005), (0, -0.37, -0.12), 0.017, 0.015, P, seg=10)
    # buffer tube + stock
    b.cyl((0, 0.11, 0.035), (0, 0.27, 0.035), 0.016, 0.016, D, seg=10)
    b.cube((0, 0.27, 0.01), (0.046, 0.13, 0.085), P)
    b.cube((0, 0.255, -0.045), (0.042, 0.09, 0.05), P, rot=(-25, 0, 0))
    b.cube((0, 0.34, 0.0), (0.05, 0.016, 0.12), "black")
    b.cube((0, 0.22, 0.058), (0.044, 0.07, 0.02), T)              # cheek riser
    # sling swivel
    b.cyl((0.03, 0.3, -0.02), (0.035, 0.3, -0.02), 0.008, 0.008, H, seg=6)
    ob = b.to_object()
    empty("Muzzle", (0, -0.76, 0.035))
    empty("SightPoint", (0, -0.02, 0.125))
    save("Rifle", extra=('EMPTY',))

# =========================================================== HEART pickup (puffy heart, faces -Y)
def heart_outline(n=48):
    pts = []
    for i in range(n):
        t = i / n * 2 * math.pi
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((x / 17.0, y / 17.0))
    return pts

def heart():
    reset()
    import bmesh
    b = Builder("Heart")
    bm = b.bm
    outline = heart_outline()
    layers = 9
    thick = 0.32
    rings = []
    for li in range(layers):
        v = -1 + 2 * li / (layers - 1)                    # -1..1 through the thickness
        s = math.sqrt(max(0.0, 1 - v * v)) ** 0.6
        s = max(s, 0.02)
        y = v * thick
        ring = [bm.verts.new((px * s * 0.5, y, (py + 0.1) * s * 0.5 + 0.5)) for px, py in outline]
        rings.append(ring)
    n = len(outline)
    for a, c in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], c[(i + 1) % n], c[i]))
    for ring, rev in ((rings[0], True), (rings[-1], False)):
        bm.faces.new(list(reversed(ring)) if rev else ring)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = True
        for l in f.loops: l[b.uv].uv = palette_uv("heart")
    # glossy highlight blob
    b.sphere((-0.17, -0.13, 0.72), 0.06, "heart_hi", scale=(1.3, 0.5, 1.0), seg=8, rings=6)
    ob = b.to_object()
    # small gold plus-sign base ring so it reads as a "health" pickup
    b2 = Builder("HeartRing")
    b2.cyl((0, 0, 0.0), (0, 0, 0.02), 0.42, 0.42, "gold", seg=24)
    b2.cyl((0, 0, 0.0), (0, 0, 0.021), 0.36, 0.36, "heart", seg=24)
    b2.to_object()
    save("HeartPickup")

# =========================================================== PROPS
def saguaro(name, seed, h=4.2):
    reset(); random.seed(seed)
    b = Builder(name)
    r = 0.38
    b.cyl((0, 0, -0.2), (0, 0, h), r, r * 0.92, "cactus", seg=10)
    b.sphere((0, 0, h), r * 0.92, "cactus", scale=(1, 1, 0.9), seg=10, rings=6)
    for k in range(10):                                  # ribs
        a = k / 10 * 2 * math.pi
        b.cube((math.cos(a) * r * 0.95, math.sin(a) * r * 0.95, h * 0.48), (0.07, 0.07, h * 0.95), "cactus_dark", rot=(0, 0, math.degrees(a)))
    arms = random.choice([[(1, 0.45, 1.3)], [(-1, 0.5, 1.2), (1, 0.35, 1.6)], [(1, 0.55, 1.0), (-1, 0.4, 1.4)]])
    for side, hf, up in arms:
        z = h * hf; out = 0.95
        ar = r * 0.62
        b.cyl((0, 0, z), (side * out, 0, z + 0.15), ar, ar, "cactus", seg=8)
        b.sphere((side * out, 0, z + 0.15), ar, "cactus", seg=8, rings=5)
        b.cyl((side * out, 0, z + 0.15), (side * out, 0, z + 0.15 + up), ar, ar * 0.9, "cactus", seg=8)
        b.sphere((side * out, 0, z + 0.15 + up), ar * 0.9, "cactus", seg=8, rings=5)
    for k in range(40):                                  # spines
        a = random.random() * 2 * math.pi; z = random.uniform(0.2, h)
        p = Vector((math.cos(a) * r, math.sin(a) * r, z))
        b.cone(p, p + Vector((math.cos(a), math.sin(a), 0.2)) * 0.13, 0.012, "spine", seg=3)
    if random.random() < 0.6:
        b.sphere((0, 0, h + r * 0.8), 0.14, "flower", scale=(1, 1, 0.6), seg=8, rings=5)
    b.to_object(); save(name)

def barrel_cactus():
    reset()
    b = Builder("Cactus_Barrel")
    for i, (x, y, s) in enumerate([(0, 0, 1.0), (0.75, 0.3, 0.7), (-0.5, 0.55, 0.55)]):
        b.sphere((x, y, 0.45 * s), 0.55 * s, "cactus_light" if i == 1 else "cactus", scale=(1, 1, 0.95), seg=12, rings=8)
        for k in range(12):
            a = k / 12 * 2 * math.pi
            b.cube((x + math.cos(a) * 0.5 * s, y + math.sin(a) * 0.5 * s, 0.45 * s), (0.05 * s, 0.05 * s, 0.75 * s), "cactus_dark", rot=(0, 0, math.degrees(a)))
        b.sphere((x, y, 0.98 * s), 0.12 * s, "flower", scale=(1, 1, 0.5), seg=8, rings=4)
    b.to_object(); save("Cactus_Barrel")

def prickly_pear():
    reset(); random.seed(5)
    b = Builder("Cactus_Pear")
    def pad(p, rot, s, depth):
        b.sphere(p, 0.42 * s, "cactus_pad", scale=(1, 0.28, 1.25), seg=10, rings=6, rot=rot)
        if depth == 0: return
        for k in range(random.randint(1, 2)):
            a = math.radians(rot[1] + random.uniform(-50, 50))
            q = (p[0] + math.sin(a) * 0.55 * s, p[1] + random.uniform(-0.1, 0.1), p[2] + math.cos(a) * 0.6 * s)
            pad(q, (random.uniform(-20, 20), math.degrees(a), random.uniform(-40, 40)), s * 0.85, depth - 1)
            if depth == 1: b.sphere((q[0], q[1], q[2] + 0.5 * s), 0.08, "flower", seg=6, rings=4)
    pad((0, 0, 0.5), (0, 0, 0), 1.0, 2)
    pad((0.4, 0.4, 0.45), (0, 30, 60), 0.9, 2)
    b.to_object(); save("Cactus_Pear")

def skull_bones():
    reset()
    b = Builder("CattleSkull")
    b.sphere((0, 0, 0.25), 0.3, "bone", scale=(1, 1.3, 0.75))
    b.sphere((0, -0.38, 0.17), 0.17, "bone", scale=(1, 1.4, 0.8))
    for s in (-1, 1):
        b.sphere((s * 0.13, -0.2, 0.33), 0.07, "black", scale=(1, 0.5, 1))
        b.cyl((s * 0.25, 0.05, 0.35), (s * 0.6, 0.0, 0.5), 0.07, 0.05, "bone", seg=8)
        b.cone((s * 0.6, 0.0, 0.5), (s * 0.75, -0.05, 0.85), 0.05, "bone", seg=8)
    for i in range(5):                                   # ribs nearby
        b.cyl((0.6 + i * 0.15, 0.6, 0.0), (0.7 + i * 0.15, 0.9, 0.35), 0.03, 0.03, "bone", seg=6)
    b.cyl((0.55, 0.75, 0.05), (1.4, 0.75, 0.05), 0.05, 0.05, "bone", seg=6)
    b.to_object(); save("CattleSkull")

def crystal_cluster(name, color, seed):
    reset(); random.seed(seed)
    b = Builder(name)
    for k in range(9):
        a = random.random() * 2 * math.pi; d = random.uniform(0, 0.7) if k else 0
        base = Vector((math.cos(a) * d, math.sin(a) * d, -0.1))
        h = random.uniform(1.6, 3.4) if k == 0 else random.uniform(0.6, 2.0)
        tilt = Vector((math.cos(a) * d * 0.7, math.sin(a) * d * 0.7, 1)).normalized()
        r = random.uniform(0.18, 0.32) * (1.3 if k == 0 else 1)
        mid = base + tilt * h * 0.8
        b.cyl(base, mid, r, r * 0.95, color, seg=6)
        b.cone(mid, base + tilt * h, r * 0.95, color, seg=6)
    b.sphere((0, 0, -0.1), 0.9, "alien_rock", scale=(1, 1, 0.35), seg=8, rings=5)
    b.to_object(); save(name)

def alien_mushroom(seed):
    reset(); random.seed(seed)
    b = Builder("AlienMushroom")
    for k in range(4):
        a = k * 1.7; d = 0 if k == 0 else random.uniform(0.7, 1.4)
        x, y = math.cos(a) * d, math.sin(a) * d
        h = (3.6 if k == 0 else random.uniform(1.0, 2.2))
        s = h / 3.6
        b.cyl((x, y, 0), (x + 0.15 * s, y, h), 0.22 * s + 0.06, 0.14 * s + 0.05, "mush_stem", seg=8)
        b.sphere((x + 0.15 * s, y, h), 1.2 * s + 0.25, "mush_cap", scale=(1, 1, 0.42), seg=12, rings=6)
        b.cyl((x + 0.15 * s, y, h - 0.05), (x + 0.15 * s, y, h - 0.1), 1.1 * s + 0.2, 1.1 * s + 0.2, "alien_glow", seg=12)
        for j in range(5):
            aa = j * 1.25 + k
            b.sphere((x + 0.15 * s + math.cos(aa) * 0.7 * s, y + math.sin(aa) * 0.7 * s, h + 0.32 * s), 0.1 * s + 0.04, "alien_eye", seg=6, rings=4)
    b.to_object(); save("AlienMushroom")

def alien_spire(seed):
    reset(); random.seed(seed)
    b = Builder("AlienSpire")
    p = Vector((0, 0, -0.3)); r = 1.1
    for i in range(7):
        q = p + Vector((random.uniform(-0.35, 0.35), random.uniform(-0.35, 0.35), 1.2))
        b.cyl(p, q, r, r * 0.8, "alien_rock" if i % 2 == 0 else "alien_dark", seg=7)
        if i % 2 == 1:
            b.ico(q, r * 0.35, "crystal_cyan", subdiv=1)
        p, r = q, r * 0.8
    b.cone(p, p + Vector((0, 0, 1.0)), r, "alien_rock", seg=7)
    for k in range(5):
        a = k * 1.3
        b.sphere((math.cos(a) * 1.5, math.sin(a) * 1.5, 0.0), random.uniform(0.3, 0.6), "alien_rock", scale=(1, 1, 0.6), seg=6, rings=4)
    b.to_object(); save("AlienSpire")

def stump_log():
    reset()
    b = Builder("Stump")
    b.cyl((0, 0, -0.1), (0, 0, 0.6), 0.55, 0.45, "wood", seg=10)
    b.cyl((0, 0, 0.6), (0, 0, 0.62), 0.42, 0.42, "tan", seg=10)
    for k in range(5):
        a = k / 5 * 2 * math.pi
        b.cyl((0, 0, 0.1), (math.cos(a) * 0.9, math.sin(a) * 0.9, -0.1), 0.15, 0.05, "wood", seg=6)
    b.to_object(); save("Stump")
    reset()
    b = Builder("Log")
    b.cyl((-2.0, 0, 0.35), (2.0, 0.2, 0.35), 0.38, 0.33, "wood", seg=10)
    b.cyl((-2.02, 0, 0.35), (-2.0, 0, 0.35), 0.34, 0.34, "tan", seg=10)
    b.cyl((0.5, 0.1, 0.6), (0.9, 0.6, 1.1), 0.08, 0.03, "wood", seg=6)
    b.to_object(); save("Log")

def fence_cabin():
    reset()
    b = Builder("BrokenFence")
    for i in range(6):
        tilt = (0, (i % 3 - 1) * 8, 0)
        h = 1.3 if i != 3 else 0.7
        b.cube((i * 1.2, 0, h / 2), (0.14, 0.14, h), "wood", rot=tilt)
    for i in range(5):
        if i == 2: continue
        b.cube((i * 1.2 + 0.6, 0, 1.0), (1.3, 0.06, 0.16), "wood", rot=(0, 3 * (i - 2), 0))
        b.cube((i * 1.2 + 0.6, 0, 0.5), (1.3, 0.06, 0.16), "wood", rot=(0, -2 * (i - 2), 0))
    b.to_object(); save("BrokenFence")
    reset()
    b = Builder("RuinedCabin")        # roofless log cabin ruin  (5 x 4 m)
    W, L = 5.0, 4.0
    for z in range(6):
        zz = 0.2 + z * 0.36
        for s in (-1, 1):
            if not (s == 1 and z > 3):
                b.cyl((-W / 2 - 0.2, s * L / 2, zz), (W / 2 + 0.2, s * L / 2, zz), 0.19, 0.19, "wood", seg=8)
            if not (s == -1 and 1 <= z <= 4):
                b.cyl((s * W / 2, -L / 2 - 0.2, zz + 0.18), (s * W / 2, L / 2 + 0.2, zz + 0.18), 0.19, 0.19, "wood", seg=8)
    b.cube((0, 0, 2.5), (W + 0.6, 0.25, 0.25), "wood", rot=(0, 18, 0))
    b.cube((1.2, 1.2, 0.4), (1.0, 0.8, 0.8), "rust")
    b.to_object(); save("RuinedCabin")

def wreck():
    reset()
    b = Builder("CarWreck")   # rusted pickup wreck for the wasteland
    b.cube((0, 0, 0.75), (1.9, 4.4, 0.7), "rust")
    b.cube((0, -0.6, 1.4), (1.8, 1.6, 0.7), "rust")
    b.cube((0, -0.6, 1.42), (1.82, 1.3, 0.45), "black")
    b.cube((0, 1.2, 1.15), (1.9, 1.8, 0.1), "gun_metal")
    for x in (-0.95, 0.95):
        for y in (-1.4, 1.4):
            b.cyl((x * 1.0, y, 0.38), (x * 1.12, y, 0.38), 0.38, 0.38, "black", seg=10)
    b.cube((0, -2.25, 0.7), (1.8, 0.1, 0.3), "steel_hi", rot=(6, 0, 0))
    b.to_object(); save("CarWreck")

if __name__ == "__main__":
    write_palettes(os.path.join(OUT, "T_PropPalette.png"), os.path.join(OUT, "T_PropPalette_Emissive.png"))
    rifle(); heart()
    for i, (s, h) in enumerate([(1, 4.4), (2, 5.6), (3, 3.4)]):
        saguaro("Cactus_Saguaro%d" % (i + 1), s, h)
    barrel_cactus(); prickly_pear(); skull_bones(); wreck()
    crystal_cluster("Crystal_Cyan", "crystal_cyan", 11); crystal_cluster("Crystal_Magenta", "crystal_mag", 17)
    alien_mushroom(3); alien_spire(8)
    stump_log(); fence_cabin()
    print("STATIC DONE")
