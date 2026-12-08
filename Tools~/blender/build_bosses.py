"""Builds the three rigged, animated stage bosses (models face Blender -Y = Unity +Z).
  Boss_Cactus : giant saguaro monster (Stage 1, wasteland)
  Boss_Tiger  : giant tiger "San-gun" (Stage 2, abandoned forest)
  Boss_Alien  : eight-legged grotesque alien (Stage 3, alien planet)
Each has clips Idle / Walk / (Run) / Attack / Special / Hit / Death (Special = pattern cast pose: roar / leg raise / arms up).
Run:  python build_bosses.py <out_dir>"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from ptlib import Builder, reset, export_fbx, make_armature, bind, WAnim

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)


def spines_on_cyl(b, p0, p1, r, n, bone, length=0.22, color="spine", seed=1, front_only=False):
    rnd = random.Random(seed)
    p0, p1 = Vector(p0), Vector(p1)
    axis = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
    u = axis.cross(ref).normalized(); v = axis.cross(u).normalized()
    for _ in range(n):
        t = rnd.random(); a = rnd.random() * 2 * math.pi
        d = u * math.cos(a) + v * math.sin(a)
        base = p0 + (p1 - p0) * t + d * r * 0.97
        b.cone(base, base + (d * 1.0 + axis * 0.25).normalized() * length, length * 0.12, color, bone, seg=3)


# ===================================================================== CACTUS BOSS
def cactus_boss():
    reset()
    b = Builder("Boss_Cactus")
    R = 1.0
    # trunk
    b.cyl((0, 0, 0.5), (0, 0, 3.6), 1.05, 1.0, "cactus", "Body", seg=14)
    b.cyl((0, 0, 3.6), (0, 0, 5.6), 1.0, 0.9, "cactus", "Top", seg=14)
    b.sphere((0, 0, 5.6), 0.9, "cactus", "Top", scale=(1, 1, 0.8), seg=14, rings=8)
    b.sphere((0, 0, 0.6), 1.05, "cactus_dark", "Body", scale=(1, 1, 0.45), seg=14, rings=6)
    for k in range(14):
        a = k / 14 * 2 * math.pi
        if abs(a - 1.5 * math.pi) < 0.6: continue          # leave the face area clear
        x, y = math.cos(a), math.sin(a)
        b.cube((x * 1.0, y * 1.0, 2.1), (0.11, 0.11, 3.0), "cactus_dark", "Body", rot=(0, 0, math.degrees(a)))
        b.cube((x * 0.93, y * 0.93, 4.6), (0.11, 0.11, 2.0), "cactus_dark", "Top", rot=(0, 0, math.degrees(a)))
    spines_on_cyl(b, (0, 0, 0.8), (0, 0, 3.5), 1.02, 90, "Body", 0.3, seed=2)
    spines_on_cyl(b, (0, 0, 3.7), (0, 0, 5.6), 0.95, 60, "Top", 0.3, seed=3)
    # flower crown
    for k in range(7):
        a = k / 7 * 2 * math.pi
        b.sphere((math.cos(a) * 0.35, math.sin(a) * 0.35, 6.32), 0.3, "flower", "Top", scale=(1.2, 0.7, 0.35), rot=(0, 0, math.degrees(a)), seg=8, rings=5)
    b.sphere((0, 0, 6.38), 0.22, "gold", "Top", scale=(1, 1, 0.6), seg=8, rings=5)
    # angry face (front = -Y)
    for s in (-1, 1):
        b.sphere((s * 0.42, -0.82, 4.55), 0.26, "black", "Top", scale=(1, 0.6, 1), seg=10, rings=6)
        b.sphere((s * 0.42, -0.92, 4.55), 0.2, "eye_red", "Top", scale=(1, 0.5, 1), seg=10, rings=6)
        b.cube((s * 0.42, -1.03, 4.55), (0.06, 0.04, 0.22), "black", "Top")
        b.cube((s * 0.44, -0.98, 4.9), (0.6, 0.18, 0.14), "cactus_dark", "Top", rot=(0, s * -22, 0))
    # mouth: dark cavity + upper teeth on Body, lower lip + teeth on Jaw
    b.sphere((0, -0.88, 3.15), 0.62, "mouth", "Body", scale=(1.15, 0.35, 0.55), seg=12, rings=6)
    for i in range(7):
        x = -0.6 + i * 0.2
        b.cone((x, -1.0, 3.42), (x, -1.08, 3.12 + abs(x) * 0.2), 0.09, "teeth", "Body", seg=4)
    b.sphere((0, -0.86, 2.82), 0.66, "cactus_dark", "Jaw", scale=(1.15, 0.38, 0.32), seg=12, rings=6)
    for i in range(6):
        x = -0.5 + i * 0.2
        b.cone((x, -1.02, 2.86), (x, -1.08, 3.12 - abs(x) * 0.2), 0.08, "teeth", "Jaw", seg=4)
    # arms (+X = "L" side of the rig, -X = "R")
    for s, side in ((1, "L"), (-1, "R")):
        b.cyl((s * 0.85, 0, 2.9), (s * 1.95, 0, 3.0), 0.52, 0.5, "cactus", "Arm%s_1" % side, seg=10)
        b.sphere((s * 1.95, 0, 3.0), 0.5, "cactus", "Arm%s_2" % side, seg=10, rings=6)
        b.cyl((s * 1.95, 0, 3.0), (s * 1.95, 0, 4.9), 0.5, 0.44, "cactus", "Arm%s_2" % side, seg=10)
        b.sphere((s * 1.95, 0, 4.9), 0.44, "cactus", "Arm%s_2" % side, seg=10, rings=6)
        spines_on_cyl(b, (s * 0.9, 0, 2.9), (s * 1.9, 0, 3.0), 0.5, 20, "Arm%s_1" % side, 0.25, seed=4 + s)
        spines_on_cyl(b, (s * 1.95, 0, 3.0), (s * 1.95, 0, 4.9), 0.46, 30, "Arm%s_2" % side, 0.25, seed=6 + s)
        for k in range(5):                                  # big claw spines on the "fist"
            a = k / 5 * 2 * math.pi
            base = Vector((s * 1.95 + math.cos(a) * 0.25, math.sin(a) * 0.25, 5.1))
            b.cone(base, base + Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, 0.6)), 0.08, "spine", "Arm%s_2" % side, seg=4)
        b.sphere((s * 1.95, 0.0, 5.2), 0.14, "flower", "Arm%s_2" % side, seg=6, rings=4)
        # root legs
        b.cyl((s * 0.55, 0, 0.9), (s * 0.65, -0.05, 0.12), 0.48, 0.4, "cactus_dark", "Leg%s" % side, seg=10)
        b.sphere((s * 0.68, -0.2, 0.15), 0.5, "cactus_dark", "Leg%s" % side, scale=(1, 1.4, 0.4), seg=10, rings=6)
        for k in range(3):
            a = math.radians(-90 + (k - 1) * 35)
            base = Vector((s * 0.68, -0.2, 0.1))
            b.cone(base, base + Vector((math.cos(a) * 0.9, math.sin(a) * 0.9, -0.08)), 0.14, "wood", "Leg%s" % side, seg=5)
    # tiny barrel cactus "pet" on the shoulder
    b.sphere((0.55, 0.45, 5.75), 0.28, "cactus_light", "Top", seg=8, rings=6)
    b.sphere((0.55, 0.45, 6.02), 0.08, "flower", "Top", seg=6, rings=4)
    mesh = b.to_object()

    arm = make_armature("Boss_Cactus", [
        ("Root", (0, 0, 0), (0, 0, 0.6), None),
        ("Body", (0, 0, 0.6), (0, 0, 3.6), "Root"),
        ("Top", (0, 0, 3.6), (0, 0, 5.6), "Body"),
        ("Jaw", (0, -0.4, 3.0), (0, -1.1, 3.0), "Body"),
        ("ArmL_1", (0.85, 0, 2.9), (1.95, 0, 3.0), "Body"),
        ("ArmL_2", (1.95, 0, 3.0), (1.95, 0, 4.9), "ArmL_1"),
        ("ArmR_1", (-0.85, 0, 2.9), (-1.95, 0, 3.0), "Body"),
        ("ArmR_2", (-1.95, 0, 3.0), (-1.95, 0, 4.9), "ArmR_1"),
        ("LegL", (0.55, 0, 0.9), (0.65, -0.05, 0.12), "Root"),
        ("LegR", (-0.55, 0, 0.9), (-0.65, -0.05, 0.12), "Root"),
    ])
    bind(mesh, arm)

    a = WAnim(arm, "Idle", 48)
    a.swing("Body", (0, 0, 0), (3, 0, 0)).swing("Top", (0, -3, 0), (0, 3, 0), 0.25)
    a.swing("ArmL_2", (0, -5, 0), (0, 6, 0), 0.1).swing("ArmR_2", (0, 5, 0), (0, -6, 0), 0.35)
    a.swing("Jaw", (0, 0, 0), (8, 0, 0), 0.5).swing("Root", (0, 0, 0), (0, 0, 0.06), kind="loc")

    a = WAnim(arm, "Walk", 32)
    a.swing("Root", (0, -7, 0), (0, 7, 0))
    a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, 0.3)), (0.5, (0, 0, 0)), (0.75, (0, 0, 0.3))], kind="loc")
    a.swing("LegL", (-28, 0, 0), (28, 0, 0)).swing("LegR", (28, 0, 0), (-28, 0, 0))
    a.swing("Body", (6, 0, -6), (6, 0, 6)).swing("Top", (2, 4, 0), (2, -4, 0))
    a.swing("ArmL_1", (0, 0, -15), (0, 0, 15)).swing("ArmR_1", (0, 0, -15), (0, 0, 15))
    a.swing("Jaw", (4, 0, 0), (12, 0, 0), 0.25)

    a = WAnim(arm, "Attack", 30)       # double-arm slam; hit frame ~ 0.35 s
    a.seq("Body", [(1, (0, 0, 0)), (7, (-14, 0, 0)), (11, (28, 0, 0)), (18, (24, 0, 0)), (31, (0, 0, 0))])
    a.seq("Top", [(1, (0, 0, 0)), (7, (-10, 0, 0)), (11, (14, 0, 0)), (31, (0, 0, 0))])
    a.seq("ArmL_1", [(1, (0, 0, 0)), (7, (0, -35, 0)), (11, (0, 10, -35)), (18, (0, 10, -30)), (31, (0, 0, 0))])
    a.seq("ArmR_1", [(1, (0, 0, 0)), (7, (0, 35, 0)), (11, (0, -10, 35)), (18, (0, -10, 30)), (31, (0, 0, 0))])
    a.seq("ArmL_2", [(1, (0, 0, 0)), (7, (-20, 0, 0)), (11, (80, 0, 0)), (18, (75, 0, 0)), (31, (0, 0, 0))])
    a.seq("ArmR_2", [(1, (0, 0, 0)), (7, (-20, 0, 0)), (11, (80, 0, 0)), (18, (75, 0, 0)), (31, (0, 0, 0))])
    a.seq("Jaw", [(1, (0, 0, 0)), (7, (30, 0, 0)), (11, (35, 0, 0)), (20, (10, 0, 0)), (31, (0, 0, 0))])
    a.seq("Root", [(1, (0, 0, 0)), (7, (0, 0, 0.2)), (11, (0, -0.4, 0)), (31, (0, 0, 0))], kind="loc")

    a = WAnim(arm, "Hit", 14)
    a.seq("Body", [(1, (0, 0, 0)), (4, (-12, 0, 0)), (15, (0, 0, 0))])
    a.seq("Top", [(1, (0, 0, 0)), (4, (-10, 0, 5)), (15, (0, 0, 0))])
    a.seq("Jaw", [(1, (0, 0, 0)), (4, (25, 0, 0)), (15, (0, 0, 0))])

    a = WAnim(arm, "Special", 40)      # arms thrown up, body swells: spike bomb / tidal wave / summon cast
    a.seq("Body", [(1, (0, 0, 0)), (10, (-12, 0, 0)), (28, (-14, 0, 0)), (34, (10, 0, 0)), (41, (0, 0, 0))])
    a.seq("Body", [(1, (1, 1, 1)), (10, (1.08, 1.08, 1.04)), (28, (1.12, 1.12, 1.05)), (34, (0.97, 0.97, 1.0)), (41, (1, 1, 1))], kind="scale")
    a.seq("Top", [(1, (0, 0, 0)), (10, (-18, 0, 0)), (28, (-20, 0, 0)), (34, (10, 0, 0)), (41, (0, 0, 0))])
    a.seq("ArmL_1", [(1, (0, 0, 0)), (10, (0, 0, 35)), (28, (0, 0, 40)), (34, (0, 0, -10)), (41, (0, 0, 0))])
    a.seq("ArmR_1", [(1, (0, 0, 0)), (10, (0, 0, -35)), (28, (0, 0, -40)), (34, (0, 0, 10)), (41, (0, 0, 0))])
    a.seq("ArmL_2", [(1, (0, 0, 0)), (10, (0, -25, 0)), (28, (0, -30, 0)), (41, (0, 0, 0))])
    a.seq("ArmR_2", [(1, (0, 0, 0)), (10, (0, 25, 0)), (28, (0, 30, 0)), (41, (0, 0, 0))])
    a.seq("Jaw", [(1, (0, 0, 0)), (10, (40, 0, 0)), (28, (45, 0, 0)), (41, (0, 0, 0))])

    a = WAnim(arm, "Death", 48)        # topples backwards
    a.seq("Root", [(1, (0, 0, 0)), (8, (8, 0, 0)), (30, (-90, 0, 0)), (38, (-82, 0, 0)), (49, (-90, 0, 0))])
    a.seq("Root", [(1, (0, 0, 0)), (30, (0, 0, 0.9)), (49, (0, 0, 0.9))], kind="loc")
    a.seq("Jaw", [(1, (0, 0, 0)), (12, (35, 0, 0)), (49, (30, 0, 0))])
    a.seq("ArmL_1", [(1, (0, 0, 0)), (20, (0, -40, 0)), (34, (0, 20, 0)), (49, (0, 15, 0))])
    a.seq("ArmR_1", [(1, (0, 0, 0)), (20, (0, 40, 0)), (34, (0, -20, 0)), (49, (0, -15, 0))])
    a.seq("Top", [(1, (0, 0, 0)), (30, (-10, 0, 0)), (38, (8, 0, 0)), (49, (0, 0, 0))])
    export_fbx(os.path.join(OUT, "Boss_Cactus.fbx"))


# ===================================================================== TIGER BOSS (San-gun)
def ellipsoid_r(c, rad, y):
    t = (y - c[1]) / rad[1]
    k = math.sqrt(max(0.0, 1 - t * t))
    return rad[0] * k, rad[2] * k


def tiger_boss():
    reset()
    b = Builder("Boss_Tiger")
    HIPS_C, HIPS_R = (0, 1.0, 2.3), (0.9, 1.05, 0.85)
    CH_C, CH_R = (0, -0.6, 2.4), (1.0, 1.2, 0.95)
    b.sphere(HIPS_C, 1.0, "tiger", "Hips", scale=HIPS_R, seg=14, rings=10)
    b.sphere((0, 0.6, 1.85), 1.0, "tiger_white", "Hips", scale=(0.7, 1.1, 0.42), seg=12, rings=8)
    b.sphere(CH_C, 1.0, "tiger", "Chest", scale=CH_R, seg=14, rings=10)
    b.sphere((0, -1.2, 1.95), 1.0, "tiger_white", "Chest", scale=(0.75, 0.8, 0.62), seg=12, rings=8)
    # body stripes (thin bands slightly outside the torso ellipsoids)
    for i, y in enumerate([1.75, 1.42, 1.08, 0.72, 0.36]):
        rx, rz = ellipsoid_r(HIPS_C, HIPS_R, y)
        b.sphere((0, y, HIPS_C[2] + 0.04), 1.0, "stripe", "Hips", scale=(rx * 1.04, 0.07, rz * 1.03), rot=((-1) ** i * 14, 0, 0), seg=14, rings=6)
    for i, y in enumerate([0.15, -0.2, -0.55, -0.9]):
        rx, rz = ellipsoid_r(CH_C, CH_R, y)
        b.sphere((0, y, CH_C[2] + 0.05), 1.0, "stripe", "Chest", scale=(rx * 1.04, 0.075, rz * 1.03), rot=((-1) ** i * -12, 0, 0), seg=14, rings=6)
    # neck + head
    b.cyl((0, -1.3, 2.5), (0, -2.05, 2.9), 0.75, 0.62, "tiger", "Neck", seg=12)
    b.sphere((0, -1.75, 2.25), 0.55, "tiger_white", "Neck", scale=(0.9, 1.0, 0.7), seg=10, rings=6)
    for s in (-1, 1):                                       # neck ruff
        b.sphere((s * 0.55, -1.9, 2.6), 0.45, "tiger_white", "Neck", scale=(0.6, 0.8, 1.0), seg=10, rings=6)
    b.sphere((0, -2.45, 2.95), 0.72, "tiger", "Head", scale=(1.05, 1.0, 0.9), seg=14, rings=10)
    for s in (-1, 1):
        b.sphere((s * 0.48, -2.7, 2.72), 0.4, "tiger_white", "Head", scale=(1.0, 0.9, 0.8), seg=10, rings=6)
        b.sphere((s * 0.3, -3.0, 3.12), 0.13, "eye_amber", "Head", scale=(1.2, 0.6, 0.9), seg=10, rings=6)
        b.cube((s * 0.3, -3.08, 3.12), (0.04, 0.03, 0.17), "black", "Head")
        b.cube((s * 0.33, -3.06, 3.26), (0.3, 0.06, 0.05), "stripe", "Head", rot=(0, s * 15, 0))
        b.cone((s * 0.45, -2.25, 3.4), (s * 0.58, -2.15, 3.85), 0.22, "tiger", "Head", seg=6)
        b.cone((s * 0.45, -2.3, 3.45), (s * 0.56, -2.22, 3.75), 0.12, "tiger_white", "Head", seg=6)
        for k in range(3):                                   # side face stripes
            b.cube((s * 0.72, -2.4 - k * 0.12, 2.95 + k * 0.05), (0.06, 0.06, 0.38), "stripe", "Head", rot=(0, s * 20, 0))
        for k in range(3):                                   # whiskers
            b.cyl((s * 0.35, -3.18, 2.72 - k * 0.06), (s * 1.05, -3.05 - k * 0.05, 2.8 - k * 0.12), 0.012, 0.006, "white", "Head", seg=4)
        b.cone((s * 0.17, -3.17, 2.62), (s * 0.16, -3.22, 2.27), 0.06, "teeth", "Head", seg=5)   # fangs
    b.sphere((0, -2.95, 2.75), 0.4, "tiger_white", "Head", scale=(1.0, 1.0, 0.72), seg=12, rings=8)
    b.sphere((0, -3.3, 2.9), 0.13, "nose", "Head", scale=(1.4, 0.7, 0.8), seg=8, rings=5)
    # the "王" (king) mark on the forehead - the mountain lord
    b.cube((0, -3.06, 3.32), (0.4, 0.06, 0.06), "stripe", "Head")
    b.cube((0, -3.0, 3.46), (0.34, 0.06, 0.06), "stripe", "Head")
    b.cube((0, -2.92, 3.58), (0.28, 0.06, 0.06), "stripe", "Head")
    b.cube((0, -3.0, 3.45), (0.06, 0.06, 0.32), "stripe", "Head", rot=(-30, 0, 0))
    # jaw
    b.sphere((0, -2.88, 2.45), 0.32, "tiger_white", "Jaw", scale=(1.0, 1.3, 0.5), seg=10, rings=6)
    b.sphere((0, -2.92, 2.56), 0.27, "mouth", "Jaw", scale=(0.9, 1.2, 0.3), seg=10, rings=6)
    for s in (-1, 1):
        b.cone((s * 0.14, -3.15, 2.5), (s * 0.14, -3.17, 2.7), 0.05, "teeth", "Jaw", seg=5)
    # legs
    for s, side in ((1, "L"), (-1, "R")):
        b.cyl((s * 0.62, -1.15, 2.15), (s * 0.64, -1.2, 1.0), 0.38, 0.29, "tiger", "FL%s_U" % side, seg=10)
        b.cyl((s * 0.64, -1.2, 1.0), (s * 0.64, -1.18, 0.22), 0.28, 0.25, "tiger", "FL%s_L" % side, seg=10)
        b.sphere((s * 0.64, -1.3, 0.18), 0.32, "tiger_white", "FL%s_L" % side, scale=(1.0, 1.35, 0.55), seg=10, rings=6)
        for k in range(3):
            b.cyl((s * 0.64, -1.18, 0.75 - k * 0.22), (s * 0.64, -1.18, 0.8 - k * 0.22), 0.3 - k * 0.01, 0.3, "stripe", "FL%s_L" % side, seg=10)
            b.cone((s * (0.52 + k * 0.12), -1.65, 0.15), (s * (0.52 + k * 0.12), -1.85, 0.05), 0.05, "claw", "FL%s_L" % side, seg=4)
        b.cyl((s * 0.64, -1.17, 1.55), (s * 0.64, -1.17, 1.62), 0.36, 0.36, "stripe", "FL%s_U" % side, seg=10)
        b.sphere((s * 0.58, 1.15, 1.9), 0.62, "tiger", "BL%s_U" % side, scale=(0.62, 1.0, 1.1), seg=10, rings=8)
        b.cyl((s * 0.64, 1.2, 1.9), (s * 0.66, 1.45, 1.05), 0.4, 0.28, "tiger", "BL%s_U" % side, seg=10)
        b.cyl((s * 0.66, 1.45, 1.05), (s * 0.66, 1.22, 0.22), 0.27, 0.24, "tiger", "BL%s_L" % side, seg=10)
        b.sphere((s * 0.66, 1.12, 0.18), 0.3, "tiger_white", "BL%s_L" % side, scale=(1.0, 1.35, 0.55), seg=10, rings=6)
        for k in range(3):
            b.cyl((s * 0.66, 1.4 - k * 0.06, 0.92 - k * 0.24), (s * 0.66, 1.4 - k * 0.06, 0.97 - k * 0.24), 0.28, 0.28, "stripe", "BL%s_L" % side, seg=10)
            b.cone((s * (0.54 + k * 0.12), 0.75, 0.14), (s * (0.54 + k * 0.12), 0.6, 0.05), 0.045, "claw", "BL%s_L" % side, seg=4)
        for k in range(3):
            b.cube((s * 0.92, 1.1 - k * 0.3, 2.0), (0.06, 0.09, 0.55), "stripe", "BL%s_U" % side, rot=(15, 0, 0))
    # tail
    tail = [(0, 1.95, 2.45), (0, 2.8, 2.15), (0, 3.65, 2.35), (0, 4.35, 2.95)]
    for i, (p0, p1) in enumerate(zip(tail, tail[1:])):
        bone = "Tail%d" % (i + 1)
        b.cyl(p0, p1, 0.2 - i * 0.04, 0.17 - i * 0.04, "tiger", bone, seg=8)
        m = Vector(p0).lerp(Vector(p1), 0.5)
        b.cyl(m, m + (Vector(p1) - Vector(p0)).normalized() * 0.1, 0.2 - i * 0.04, 0.2 - i * 0.04, "stripe", bone, seg=8)
    b.sphere(tail[-1], 0.16, "stripe", "Tail3", seg=8, rings=5)
    mesh = b.to_object()

    bones = [
        ("Root", (0, 0, 0), (0, 0, 0.6), None),
        ("Hips", (0, 1.3, 2.3), (0, 0.1, 2.35), "Root"),
        ("Chest", (0, 0.1, 2.35), (0, -1.3, 2.5), "Hips"),
        ("Neck", (0, -1.3, 2.5), (0, -2.05, 2.9), "Chest"),
        ("Head", (0, -2.05, 2.9), (0, -3.0, 2.85), "Neck"),
        ("Jaw", (0, -2.3, 2.6), (0, -3.15, 2.45), "Head"),
        ("Tail1", tail[0], tail[1], "Hips"), ("Tail2", tail[1], tail[2], "Tail1"), ("Tail3", tail[2], tail[3], "Tail2"),
    ]
    for s, side in ((1, "L"), (-1, "R")):
        bones += [("FL%s_U" % side, (s * 0.62, -1.15, 2.15), (s * 0.64, -1.2, 1.0), "Chest"),
                  ("FL%s_L" % side, (s * 0.64, -1.2, 1.0), (s * 0.64, -1.18, 0.2), "FL%s_U" % side),
                  ("BL%s_U" % side, (s * 0.64, 1.2, 2.1), (s * 0.66, 1.45, 1.05), "Hips"),
                  ("BL%s_L" % side, (s * 0.66, 1.45, 1.05), (s * 0.66, 1.22, 0.2), "BL%s_U" % side)]
    arm = make_armature("Boss_Tiger", bones)
    bind(mesh, arm)

    a = WAnim(arm, "Idle", 48)
    a.swing("Chest", (0, 0, 0), (-2, 0, 0)).swing("Neck", (0, 0, -6), (3, 0, 6), 0.2).swing("Head", (0, 0, 0), (-4, 0, 0), 0.4)
    a.swing("Tail1", (0, 0, -15), (0, 0, 15)).swing("Tail2", (0, 0, -20), (0, 0, 20), 0.15).swing("Tail3", (10, 0, -25), (10, 0, 25), 0.3)
    a.swing("Jaw", (0, 0, 0), (6, 0, 0), 0.6)

    def gait(a, amp_f, amp_b, knee, phases, bob, spine):
        for name, ph in phases.items():
            amp = amp_f if name.startswith("F") else amp_b
            a.loop(name + "_U", [(0, (-amp, 0, 0)), (0.5, (amp, 0, 0))], ph)
            a.loop(name + "_L", [(0, (0, 0, 0)), (0.55, (0, 0, 0)), (0.75, (knee if name.startswith("F") else -knee, 0, 0))], ph)
        a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, bob)), (0.5, (0, 0, 0)), (0.75, (0, 0, bob))], kind="loc")
        a.swing("Chest", (-spine, 0, 0), (spine, 0, 0)).swing("Hips", (spine * 0.6, 0, 0), (-spine * 0.6, 0, 0))
        a.swing("Neck", (4, 0, 0), (-4, 0, 0), 0.25)
        a.swing("Tail1", (-10, 0, -10), (-10, 0, 10)).swing("Tail2", (0, 0, -15), (0, 0, 15), 0.2).swing("Tail3", (10, 0, -20), (10, 0, 20), 0.4)

    a = WAnim(arm, "Walk", 32)
    gait(a, 24, 22, 45, {"FLL": 0.0, "BLR": 0.0, "FLR": 0.5, "BLL": 0.5}, 0.12, 3)
    a = WAnim(arm, "Run", 18)
    gait(a, 40, 38, 70, {"FLL": 0.0, "FLR": 0.1, "BLL": 0.5, "BLR": 0.6}, 0.35, 10)

    a = WAnim(arm, "Attack", 30)       # rear + double paw swipe / bite, hit frame ~ 0.35 s
    a.seq("Root", [(1, (0, 0, 0)), (6, (0, 0.4, 0.3)), (10, (0, -1.6, 0.9)), (14, (0, -1.4, 0.0)), (31, (0, 0, 0))], kind="loc")
    a.seq("Chest", [(1, (0, 0, 0)), (6, (-22, 0, 0)), (10, (-10, 0, 0)), (14, (10, 0, 0)), (31, (0, 0, 0))])
    for side in ("L", "R"):
        a.seq("FL%s_U" % side, [(1, (0, 0, 0)), (6, (-70, 0, 0)), (10, (-95, 0, 0)), (14, (-20, 0, 0)), (31, (0, 0, 0))])
        a.seq("FL%s_L" % side, [(1, (0, 0, 0)), (6, (60, 0, 0)), (10, (10, 0, 0)), (14, (0, 0, 0)), (31, (0, 0, 0))])
        a.seq("BL%s_U" % side, [(1, (0, 0, 0)), (6, (20, 0, 0)), (10, (35, 0, 0)), (14, (-10, 0, 0)), (31, (0, 0, 0))])
    a.seq("Neck", [(1, (0, 0, 0)), (6, (-15, 0, 0)), (10, (15, 0, 0)), (31, (0, 0, 0))])
    a.seq("Jaw", [(1, (0, 0, 0)), (6, (35, 0, 0)), (11, (40, 0, 0)), (14, (5, 0, 0)), (31, (0, 0, 0))])
    a.seq("Tail1", [(1, (0, 0, 0)), (8, (-35, 0, 0)), (31, (0, 0, 0))])

    a = WAnim(arm, "Hit", 14)
    a.seq("Neck", [(1, (0, 0, 0)), (4, (-18, 0, 10)), (15, (0, 0, 0))])
    a.seq("Chest", [(1, (0, 0, 0)), (4, (-6, 0, 0)), (15, (0, 0, 0))])
    a.seq("Jaw", [(1, (0, 0, 0)), (4, (30, 0, 0)), (15, (0, 0, 0))])
    a.seq("Root", [(1, (0, 0, 0)), (4, (0, 0.3, 0)), (15, (0, 0, 0))], kind="loc")

    a = WAnim(arm, "Special", 44)      # the great roar: rears its head to the sky, jaw wide open
    a.seq("Root", [(1, (0, 0, 0)), (8, (0, 0.3, 0.0)), (14, (0, 0.2, 0.35)), (34, (0, 0.2, 0.35)), (45, (0, 0, 0))], kind="loc")
    a.seq("Chest", [(1, (0, 0, 0)), (8, (8, 0, 0)), (14, (-18, 0, 0)), (34, (-16, 0, 0)), (45, (0, 0, 0))])
    a.seq("Neck", [(1, (0, 0, 0)), (8, (15, 0, 0)), (14, (-40, 0, 0)), (24, (-38, 0, 6)), (34, (-40, 0, -6)), (45, (0, 0, 0))])
    a.seq("Head", [(1, (0, 0, 0)), (14, (-15, 0, 0)), (34, (-15, 0, 0)), (45, (0, 0, 0))])
    a.seq("Jaw", [(1, (0, 0, 0)), (8, (10, 0, 0)), (14, (55, 0, 0)), (34, (55, 0, 0)), (45, (0, 0, 0))])
    for side in ("L", "R"):
        a.seq("FL%s_U" % side, [(1, (0, 0, 0)), (14, (-15, 0, 0)), (34, (-15, 0, 0)), (45, (0, 0, 0))])
    a.seq("Tail1", [(1, (0, 0, 0)), (14, (-40, 0, 0)), (34, (-40, 0, 0)), (45, (0, 0, 0))])
    a.seq("Tail2", [(1, (0, 0, 0)), (14, (-20, 0, 15)), (24, (-20, 0, -15)), (34, (-20, 0, 15)), (45, (0, 0, 0))])

    a = WAnim(arm, "Death", 48)        # roars, then rolls onto its side
    a.seq("Root", [(1, (0, 0, 0)), (10, (0, 0, 0)), (30, (0, 88, 0)), (36, (0, 82, 0)), (49, (0, 88, 0))])
    a.seq("Root", [(1, (0, 0, 0)), (30, (0, 0, 0.85)), (49, (0, 0, 0.85))], kind="loc")
    a.seq("Neck", [(1, (0, 0, 0)), (10, (-30, 0, 0)), (30, (10, 0, -20)), (49, (15, 0, -25))])
    a.seq("Jaw", [(1, (0, 0, 0)), (10, (40, 0, 0)), (30, (20, 0, 0)), (49, (25, 0, 0))])
    for side, k in (("L", 1), ("R", -1)):
        a.seq("FL%s_U" % side, [(1, (0, 0, 0)), (30, (-25, 0, 0)), (49, (-30, 0, 0))])
        a.seq("BL%s_U" % side, [(1, (0, 0, 0)), (30, (20, 0, 0)), (49, (25, 0, 0))])
        a.seq("FL%s_L" % side, [(1, (0, 0, 0)), (30, (30, 0, 0)), (49, (35, 0, 0))])
    a.seq("Tail1", [(1, (0, 0, 0)), (30, (-20, 0, 20)), (49, (-10, 0, 30))])
    export_fbx(os.path.join(OUT, "Boss_Tiger.fbx"))


# ===================================================================== ALIEN BOSS
def alien_boss():
    reset()
    rnd = random.Random(42)
    b = Builder("Boss_Alien")
    # thorax
    b.sphere((0, -0.1, 3.1), 1.0, "alien_body", "Body", scale=(1.05, 1.1, 0.8), seg=14, rings=10)
    b.sphere((0, -0.1, 2.72), 1.0, "alien_belly", "Body", scale=(0.8, 0.9, 0.4), seg=12, rings=8)
    for k in range(9):
        a = rnd.random() * 2 * math.pi; r = rnd.uniform(0.2, 0.7)
        b.sphere((math.cos(a) * r, -0.1 + math.sin(a) * r, 3.75), rnd.uniform(0.12, 0.25), "alien_dark", "Body", seg=8, rings=5)
    for k in range(4):
        b.cone((0, -0.6 + k * 0.4, 3.85), (0, -0.4 + k * 0.4, 4.5 - k * 0.1), 0.12, "alien_dark", "Body", seg=5)
    # abdomen sac with glowing pustules
    b.sphere((0, 2.0, 3.65), 1.4, "alien_body", "Abdomen", scale=(1.1, 1.35, 1.0), seg=16, rings=12)
    for k, y in enumerate([1.3, 1.9, 2.5, 3.0]):
        rr = 1.4 * math.sqrt(max(0, 1 - ((y - 2.0) / (1.4 * 1.35)) ** 2))
        b.sphere((0, y, 3.67), 1.0, "alien_dark", "Abdomen", scale=(rr * 1.1 * 1.03, 0.09, rr * 1.02), seg=14, rings=6)
    for k in range(14):
        a = rnd.uniform(0.2, math.pi - 0.2); yy = rnd.uniform(1.1, 3.0)
        rr = 1.4 * math.sqrt(max(0, 1 - ((yy - 2.0) / (1.4 * 1.35)) ** 2))
        p = Vector((math.cos(a) * rr * 1.08, yy, 3.65 + math.sin(a) * rr * 0.98))
        b.sphere(p, rnd.uniform(0.1, 0.22), "alien_glow", "Abdomen", seg=8, rings=5)
    b.sphere((0, 3.85, 3.3), 0.3, "alien_dark", "Abdomen", seg=8, rings=6)
    b.cone((0, 3.9, 3.3), (0, 4.6, 2.9), 0.2, "alien_dark", "Abdomen", seg=6)       # stinger
    # grotesque head: lumpy flesh, cluster of mismatched eyes, vertical toothed maw
    b.sphere((0, -1.3, 3.15), 0.78, "flesh", "Head", scale=(1.1, 0.9, 1.0), seg=14, rings=10)
    for k in range(6):
        a = rnd.random() * 2 * math.pi
        b.sphere((math.cos(a) * 0.6, -1.2 + rnd.uniform(-0.2, 0.3), 3.15 + math.sin(a) * 0.55), rnd.uniform(0.15, 0.28), "alien_body", "Head", seg=8, rings=5)
    eyes = [(-0.36, 3.5, 0.19), (0.32, 3.56, 0.23), (0.0, 3.76, 0.13), (-0.58, 3.2, 0.11), (0.58, 3.22, 0.14), (0.14, 3.32, 0.09),
            (-0.16, 3.68, 0.08), (0.45, 3.85, 0.07), (-0.45, 3.82, 0.09)]
    for x, z, r in eyes:
        yb = -1.3 - 0.7 * math.sqrt(max(0.05, 1 - (x / 0.86) ** 2 - ((z - 3.15) / 0.78) ** 2))
        b.sphere((x, yb - r * 0.3, z), r, "alien_eye", "Head", seg=10, rings=6)
        b.sphere((x, yb - r * 1.1, z), r * 0.42, "black", "Head", scale=(1, 0.5, 1.3), seg=8, rings=5)
        b.sphere((x, yb - r * 0.1, z + r * 0.4), r * 1.05, "flesh", "Head", scale=(1.1, 0.6, 0.45), seg=8, rings=4)   # eyelid
    b.sphere((0, -1.92, 2.85), 0.36, "mouth", "Head", scale=(0.75, 0.35, 1.25), seg=12, rings=8)
    for k in range(10):
        a = k / 10 * 2 * math.pi
        base = Vector((math.cos(a) * 0.26, -2.0, 2.85 + math.sin(a) * 0.44))
        b.cone(base, base + Vector((-math.cos(a) * 0.17, -0.06, -math.sin(a) * 0.2)), 0.05, "teeth", "Head", seg=4)
    # mandibles + face tentacles
    for s, side in ((1, "L"), (-1, "R")):
        b.cyl((s * 0.35, -1.6, 2.7), (s * 0.55, -2.35, 2.45), 0.11, 0.07, "alien_dark", "Mand%s" % side, seg=6)
        b.cone((s * 0.55, -2.35, 2.45), (s * 0.18, -2.65, 2.35), 0.07, "claw", "Mand%s" % side, seg=5)
    for i, x in enumerate((-0.22, 0.0, 0.22)):
        bone = "Tent%d" % (i + 1)
        b.cyl((x, -1.75, 2.5), (x * 1.3, -1.9, 1.6), 0.09, 0.03, "flesh", bone, seg=6)
        b.sphere((x * 1.3, -1.9, 1.6), 0.045, "alien_glow", bone, seg=6, rings=4)
    # eight legs
    legs = []
    for s, side in ((1, "L"), (-1, "R")):
        for i in range(4):
            y = -0.65 + i * 0.45
            hip = Vector((s * 0.8, y, 3.0))
            knee = Vector((s * 2.4, y * 1.9 - (0.35 if i == 0 else 0), 4.7 - i * 0.15))
            foot = Vector((s * 3.5, y * 2.7 - (0.5 if i == 0 else 0), 0.05))
            name = "Leg%s%d" % (side, i + 1)
            legs.append((name, hip, knee, foot, s, i))
            b.cyl(hip, knee, 0.22, 0.16, "alien_leg", name + "_U", seg=8)
            b.sphere(knee, 0.2, "alien_dark", name + "_L", seg=8, rings=5)
            b.cone(knee, knee + Vector((s * 0.2, 0, 0.55)), 0.09, "alien_dark", name + "_L", seg=4)
            b.cyl(knee, foot, 0.16, 0.05, "alien_leg", name + "_L", seg=8)
            for t in (0.3, 0.55):
                p = knee.lerp(foot, t)
                b.cone(p, p + Vector((s * 0.25, 0, 0.12)), 0.05, "alien_dark", name + "_L", seg=4)
    mesh = b.to_object()

    bones = [
        ("Root", (0, 0, 0), (0, 0, 0.6), None),
        ("Body", (0, 0.5, 3.0), (0, -0.7, 3.2), "Root"),
        ("Abdomen", (0, 0.5, 3.0), (0, 2.5, 3.65), "Body"),
        ("Head", (0, -0.7, 3.2), (0, -1.8, 3.15), "Body"),
        ("MandL", (0.35, -1.6, 2.7), (0.55, -2.35, 2.45), "Head"),
        ("MandR", (-0.35, -1.6, 2.7), (-0.55, -2.35, 2.45), "Head"),
        ("Tent1", (-0.22, -1.75, 2.5), (-0.29, -1.9, 1.6), "Head"),
        ("Tent2", (0.0, -1.75, 2.5), (0.0, -1.9, 1.6), "Head"),
        ("Tent3", (0.22, -1.75, 2.5), (0.29, -1.9, 1.6), "Head"),
    ]
    for name, hip, knee, foot, s, i in legs:
        bones += [(name + "_U", hip, knee, "Body"), (name + "_L", knee, foot, name + "_U")]
    arm = make_armature("Boss_Alien", bones)
    bind(mesh, arm)

    a = WAnim(arm, "Idle", 48)
    a.swing("Root", (0, 0, 0), (0, 0, -0.15), kind="loc")
    a.swing("Abdomen", (1.0, 1.0, 1.0), (1.08, 1.06, 1.08), kind="scale").swing("Abdomen", (0, 0, -4), (5, 0, 4), 0.3)
    a.swing("Head", (0, 0, -5), (4, 0, 5), 0.2)
    a.swing("MandL", (0, 0, 0), (0, 0, 22), 0.0).swing("MandR", (0, 0, 0), (0, 0, -22), 0.0)
    for i in range(3):
        a.swing("Tent%d" % (i + 1), (-15, 0, -10), (15, 0, 10), i * 0.3)
    for name, hip, knee, foot, s, i in legs:
        a.swing(name + "_U", (0, 0, 0), (0, -s * 4, 0), i * 0.1)
        a.swing(name + "_L", (0, 0, 0), (0, s * 4, 0), i * 0.1)

    a = WAnim(arm, "Walk", 28)
    a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, 0.12)), (0.5, (0, 0, 0)), (0.75, (0, 0, 0.12))], kind="loc")
    a.swing("Body", (0, -3, 0), (0, 3, 0)).swing("Abdomen", (0, 0, -6), (0, 0, 6), 0.2)
    a.swing("MandL", (0, 0, 0), (0, 0, 18), 0.5).swing("MandR", (0, 0, 0), (0, 0, -18), 0.5)
    for i in range(3):
        a.swing("Tent%d" % (i + 1), (-20, 0, 0), (20, 0, 0), i * 0.25)
    for name, hip, knee, foot, s, i in legs:
        group = (i + (0 if s > 0 else 1)) % 2
        ph = 0.5 * group
        a.loop(name + "_U", [(0, (0, 0, -s * 18)), (0.25, (0, 0, 0)), (0.5, (0, 0, s * 18)), (0.75, (0, -s * 22, 0))], ph)
        a.loop(name + "_L", [(0, (0, 0, 0)), (0.5, (0, 0, 0)), (0.75, (0, s * 18, 0))], ph)

    a = WAnim(arm, "Attack", 30)       # rears up, front legs stab down; hit frame ~ 0.35 s
    a.seq("Body", [(1, (0, 0, 0)), (7, (-28, 0, 0)), (11, (14, 0, 0)), (18, (10, 0, 0)), (31, (0, 0, 0))])
    a.seq("Head", [(1, (0, 0, 0)), (7, (-10, 0, 0)), (11, (15, 0, 0)), (31, (0, 0, 0))])
    a.seq("MandL", [(1, (0, 0, 0)), (7, (0, 0, 40)), (11, (0, 0, -10)), (31, (0, 0, 0))])
    a.seq("MandR", [(1, (0, 0, 0)), (7, (0, 0, -40)), (11, (0, 0, 10)), (31, (0, 0, 0))])
    for name, hip, knee, foot, s, i in legs:
        if i == 0:
            a.seq(name + "_U", [(1, (0, 0, 0)), (7, (0, -s * 45, -s * 10)), (11, (0, s * 5, -s * 25)), (18, (0, s * 5, -s * 22)), (31, (0, 0, 0))])
            a.seq(name + "_L", [(1, (0, 0, 0)), (7, (0, s * 40, 0)), (11, (0, -s * 10, 0)), (31, (0, 0, 0))])
        else:
            a.seq(name + "_U", [(1, (0, 0, 0)), (7, (0, s * 6, 0)), (11, (0, -s * 4, 0)), (31, (0, 0, 0))])
    a.seq("Abdomen", [(1, (0, 0, 0)), (7, (20, 0, 0)), (11, (-8, 0, 0)), (31, (0, 0, 0))])

    a = WAnim(arm, "Hit", 14)
    a.seq("Body", [(1, (0, 0, 0)), (4, (-10, 0, 6)), (15, (0, 0, 0))])
    a.seq("Head", [(1, (0, 0, 0)), (4, (-12, 0, -8)), (15, (0, 0, 0))])
    a.seq("Abdomen", [(1, (1, 1, 1)), (4, (1.12, 1.12, 1.12)), (15, (1, 1, 1))], kind="scale")

    a = WAnim(arm, "Special", 44)      # rears up with both front leg pairs raised high, then slams them down (~frame 30)
    a.seq("Body", [(1, (0, 0, 0)), (12, (-35, 0, 0)), (26, (-38, 0, 0)), (31, (12, 0, 0)), (36, (8, 0, 0)), (45, (0, 0, 0))])
    a.seq("Root", [(1, (0, 0, 0)), (12, (0, 0.6, 0.5)), (26, (0, 0.6, 0.55)), (31, (0, -0.3, 0)), (45, (0, 0, 0))], kind="loc")
    a.seq("Head", [(1, (0, 0, 0)), (12, (-15, 0, 0)), (26, (-20, 0, 0)), (31, (20, 0, 0)), (45, (0, 0, 0))])
    a.seq("MandL", [(1, (0, 0, 0)), (12, (0, 0, 45)), (31, (0, 0, -5)), (45, (0, 0, 0))])
    a.seq("MandR", [(1, (0, 0, 0)), (12, (0, 0, -45)), (31, (0, 0, 5)), (45, (0, 0, 0))])
    a.seq("Abdomen", [(1, (0, 0, 0)), (12, (25, 0, 0)), (31, (-10, 0, 0)), (45, (0, 0, 0))])
    for name, hip, knee, foot, s, i in legs:
        if i <= 1:
            up = 55 if i == 0 else 40
            a.seq(name + "_U", [(1, (0, 0, 0)), (12, (0, -s * up, -s * 10)), (20, (0, -s * (up + 8), -s * 14)), (26, (0, -s * up, -s * 10)),
                                (31, (0, s * 8, -s * 20)), (36, (0, s * 6, -s * 18)), (45, (0, 0, 0))])
            a.seq(name + "_L", [(1, (0, 0, 0)), (12, (0, s * 45, 0)), (26, (0, s * 45, 0)), (31, (0, -s * 10, 0)), (45, (0, 0, 0))])
        else:
            a.seq(name + "_U", [(1, (0, 0, 0)), (12, (0, s * 8, 0)), (31, (0, -s * 6, 0)), (45, (0, 0, 0))])

    a = WAnim(arm, "Death", 50)        # collapses and curls its legs like a dead insect
    a.seq("Root", [(1, (0, 0, 0)), (12, (0, 0, 0.4)), (28, (0, 0, -1.9)), (34, (0, 0, -1.7)), (51, (0, 0, -1.9))], kind="loc")
    a.seq("Body", [(1, (0, 0, 0)), (12, (-15, 0, 0)), (28, (6, 0, 8)), (51, (6, 0, 8))])
    a.seq("Head", [(1, (0, 0, 0)), (12, (-25, 0, 0)), (28, (25, 0, 15)), (51, (30, 0, 15))])
    a.seq("Abdomen", [(1, (1, 1, 1)), (12, (1.15, 1.15, 1.15)), (28, (0.92, 0.92, 0.92)), (51, (0.9, 0.9, 0.9))], kind="scale")
    a.seq("MandL", [(1, (0, 0, 0)), (12, (0, 0, 45)), (51, (0, 0, 30))])
    a.seq("MandR", [(1, (0, 0, 0)), (12, (0, 0, -45)), (51, (0, 0, -30))])
    for name, hip, knee, foot, s, i in legs:
        a.seq(name + "_U", [(1, (0, 0, 0)), (12, (0, -s * 15, 0)), (28, (0, -s * 30, 0)), (51, (0, -s * 32, 0))])
        a.seq(name + "_L", [(1, (0, 0, 0)), (12, (0, s * 10, 0)), (28, (0, s * 95, 0)), (51, (0, s * 100, 0))])
    export_fbx(os.path.join(OUT, "Boss_Alien.fbx"))


if __name__ == "__main__":
    which = sys.argv[2].split(",") if len(sys.argv) > 2 else ["cactus", "tiger", "alien"]
    if "cactus" in which: cactus_boss()
    if "tiger" in which: tiger_boss()
    if "alien" in which: alien_boss()
    print("BOSSES DONE")
