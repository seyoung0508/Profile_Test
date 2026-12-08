"""Builds the stage-themed regular monsters and the cinematic player bust (models face Blender -Y = Unity +Z).
  Scorpion     : giant desert scorpion          (Stage 1, wasteland)
  Wolf         : dire wolf with red eyes        (Stage 2, abandoned forest)
  Boar         : tusked forest boar             (Stage 2, abandoned forest)
  Crawler      : six-legged glowing alien bug   (Stage 3, alien planet)
  PlayerBust   : soldier head/shoulders/arms for the Photon Cannon close-up (static, EyeL/EyeR/GunSocket empties)
Monsters have clips Idle / Walk / Run / Attack / Hit / Death (attack hit frame ~0.35 s at 24 fps).
Run:  python build_monsters.py <out_dir> [scorpion,wolf,boar,crawler,bust]"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from ptlib import Builder, reset, export_fbx, make_armature, bind, WAnim, empty

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)


def quad_gait(a, amp_f, amp_b, knee, phases, bob, spine, tail=("Tail1", "Tail2")):
    for name, ph in phases.items():
        amp = amp_f if name.startswith("F") else amp_b
        a.loop(name + "_U", [(0, (-amp, 0, 0)), (0.5, (amp, 0, 0))], ph)
        a.loop(name + "_L", [(0, (0, 0, 0)), (0.55, (0, 0, 0)), (0.75, (knee if name.startswith("F") else -knee, 0, 0))], ph)
    a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, bob)), (0.5, (0, 0, 0)), (0.75, (0, 0, bob))], kind="loc")
    a.swing("Chest", (-spine, 0, 0), (spine, 0, 0)).swing("Hips", (spine * 0.6, 0, 0), (-spine * 0.6, 0, 0))
    a.swing("Neck", (5, 0, 0), (-5, 0, 0), 0.25)
    for i, t in enumerate(tail):
        a.swing(t, (-10, 0, -15 - i * 5), (-10, 0, 15 + i * 5), i * 0.2)


def quad_clips(arm, tail, run_len=14, walk_len=24, lunge=0.6):
    """Shared Idle/Walk/Run/Attack/Hit/Death set for the wolf and the boar (bone layout of the tiger boss)."""
    a = WAnim(arm, "Idle", 40)
    a.swing("Chest", (0, 0, 0), (-3, 0, 0)).swing("Neck", (0, 0, -8), (4, 0, 8), 0.2).swing("Head", (0, 0, 0), (-6, 0, 0), 0.4)
    a.swing("Jaw", (0, 0, 0), (8, 0, 0), 0.6)
    for i, t in enumerate(tail):
        a.swing(t, (0, 0, -18), (0, 0, 18), i * 0.15)
    a = WAnim(arm, "Walk", walk_len)
    quad_gait(a, 26, 24, 50, {"FLL": 0.0, "BLR": 0.0, "FLR": 0.5, "BLL": 0.5}, 0.05, 3, tail)
    a = WAnim(arm, "Run", run_len)
    quad_gait(a, 42, 40, 75, {"FLL": 0.0, "FLR": 0.1, "BLL": 0.5, "BLR": 0.6}, 0.14, 10, tail)

    a = WAnim(arm, "Attack", 24)       # lunge + bite, hit frame ~8
    a.seq("Root", [(1, (0, 0, 0)), (5, (0, 0.25, 0.05)), (8, (0, -lunge, 0.12)), (12, (0, -lunge * 0.8, 0)), (25, (0, 0, 0))], kind="loc")
    a.seq("Chest", [(1, (0, 0, 0)), (5, (-12, 0, 0)), (8, (8, 0, 0)), (25, (0, 0, 0))])
    a.seq("Neck", [(1, (0, 0, 0)), (5, (-20, 0, 0)), (8, (22, 0, 0)), (12, (15, 0, 0)), (25, (0, 0, 0))])
    a.seq("Jaw", [(1, (0, 0, 0)), (5, (40, 0, 0)), (8, (0, 0, 0)), (11, (25, 0, 0)), (14, (0, 0, 0)), (25, (0, 0, 0))])
    for side in ("L", "R"):
        a.seq("FL%s_U" % side, [(1, (0, 0, 0)), (5, (-30, 0, 0)), (8, (-50, 0, 0)), (14, (0, 0, 0)), (25, (0, 0, 0))])
        a.seq("BL%s_U" % side, [(1, (0, 0, 0)), (5, (15, 0, 0)), (8, (30, 0, 0)), (25, (0, 0, 0))])

    a = WAnim(arm, "Hit", 12)
    a.seq("Neck", [(1, (0, 0, 0)), (4, (-20, 0, 12)), (13, (0, 0, 0))])
    a.seq("Root", [(1, (0, 0, 0)), (4, (0, 0.15, 0)), (13, (0, 0, 0))], kind="loc")

    a = WAnim(arm, "Death", 30)        # topples onto its side
    a.seq("Root", [(1, (0, 0, 0)), (16, (0, 85, 0)), (20, (0, 80, 0)), (31, (0, 88, 0))])
    a.seq("Neck", [(1, (0, 0, 0)), (8, (-25, 0, 0)), (20, (15, 0, -20)), (31, (18, 0, -22))])
    a.seq("Jaw", [(1, (0, 0, 0)), (8, (35, 0, 0)), (31, (20, 0, 0))])
    for side in ("L", "R"):
        a.seq("FL%s_U" % side, [(1, (0, 0, 0)), (20, (-30, 0, 0)), (31, (-35, 0, 0))])
        a.seq("BL%s_U" % side, [(1, (0, 0, 0)), (20, (25, 0, 0)), (31, (30, 0, 0))])


def quad_bones(hips, chest, neck_top, head_tip, jaw, legs, tail):
    bones = [
        ("Root", (0, 0, 0), (0, 0, 0.3), None),
        ("Hips", hips[0], hips[1], "Root"),
        ("Chest", hips[1], chest, "Hips"),
        ("Neck", chest, neck_top, "Chest"),
        ("Head", neck_top, head_tip, "Neck"),
        ("Jaw", jaw[0], jaw[1], "Head"),
    ]
    prev = "Hips"
    for i, (p0, p1) in enumerate(zip(tail, tail[1:])):
        bones.append(("Tail%d" % (i + 1), p0, p1, prev))
        prev = "Tail%d" % (i + 1)
    for name, (hip, knee, foot) in legs.items():
        parent = "Chest" if name.startswith("F") else "Hips"
        bones += [(name + "_U", hip, knee, parent), (name + "_L", knee, foot, name + "_U")]
    return bones


# ===================================================================== WOLF
def wolf():
    reset()
    b = Builder("Wolf")
    G, D, L = "wolf_grey", "wolf_dark", "wolf_light"
    b.sphere((0, 0.42, 0.86), 1.0, G, "Hips", scale=(0.3, 0.42, 0.3), seg=12, rings=8)
    b.sphere((0, -0.22, 0.9), 1.0, G, "Chest", scale=(0.34, 0.48, 0.38), seg=12, rings=8)
    b.sphere((0, -0.38, 0.72), 1.0, L, "Chest", scale=(0.24, 0.32, 0.22), seg=10, rings=6)       # chest fur
    b.sphere((0, 0.05, 1.13), 1.0, D, "Chest", scale=(0.2, 0.55, 0.12), seg=10, rings=6)          # dark back
    for k in range(6):                                                                             # hackles
        y = -0.4 + k * 0.12
        b.cone((0, y, 1.2 - k * 0.02), (0, y + 0.08, 1.38 - k * 0.03), 0.07, D, "Chest", seg=4)
    # neck + head
    b.cyl((0, -0.55, 0.98), (0, -0.82, 1.2), 0.26, 0.2, G, "Neck", seg=10)
    b.sphere((0, -0.6, 1.0), 0.28, L, "Neck", scale=(1.1, 0.9, 0.9), seg=10, rings=6)              # ruff
    b.sphere((0, -0.95, 1.25), 0.25, G, "Head", scale=(0.95, 1.0, 0.85), seg=12, rings=8)
    b.cyl((0, -1.08, 1.2), (0, -1.42, 1.13), 0.13, 0.075, G, "Head", seg=8)                        # snout
    b.sphere((0, -1.43, 1.14), 0.055, "black", "Head", scale=(1.2, 0.8, 0.8), seg=8, rings=5)
    for s in (-1, 1):
        b.cone((s * 0.13, -0.9, 1.4), (s * 0.17, -0.86, 1.62), 0.09, D, "Head", seg=4)            # ears
        b.sphere((s * 0.11, -1.13, 1.31), 0.04, "eye_red", "Head", scale=(1.2, 0.7, 0.8), seg=8, rings=5)
        b.cube((s * 0.12, -1.12, 1.36), (0.11, 0.03, 0.025), D, "Head", rot=(0, s * 18, 0))       # brow
        b.cone((s * 0.05, -1.36, 1.09), (s * 0.05, -1.37, 1.0), 0.018, "teeth", "Head", seg=4)    # fangs
    b.cyl((0, -1.05, 1.06), (0, -1.38, 1.04), 0.08, 0.05, L, "Jaw", seg=8)
    b.sphere((0, -1.2, 1.08), 0.07, "mouth", "Jaw", scale=(0.8, 2.0, 0.4), seg=8, rings=4)
    # legs
    legs = {}
    for s, side in ((1, "L"), (-1, "R")):
        hip, knee, foot = (s * 0.19, -0.38, 0.86), (s * 0.2, -0.42, 0.44), (s * 0.2, -0.4, 0.04)
        b.cyl(hip, knee, 0.11, 0.075, G, "FL%s_U" % side, seg=8)
        b.cyl(knee, foot, 0.07, 0.06, G, "FL%s_L" % side, seg=8)
        b.sphere((foot[0], foot[1] - 0.05, 0.04), 0.07, D, "FL%s_L" % side, scale=(1, 1.4, 0.6), seg=8, rings=4)
        legs["FL" + side] = (hip, knee, foot)
        hip, knee, foot = (s * 0.18, 0.55, 0.86), (s * 0.2, 0.68, 0.46), (s * 0.2, 0.58, 0.04)
        b.sphere((s * 0.17, 0.55, 0.74), 0.2, G, "BL%s_U" % side, scale=(0.6, 1.0, 1.2), seg=8, rings=6)
        b.cyl(knee, foot, 0.07, 0.055, G, "BL%s_L" % side, seg=8)
        b.sphere((foot[0], foot[1] - 0.05, 0.04), 0.07, D, "BL%s_L" % side, scale=(1, 1.4, 0.6), seg=8, rings=4)
        legs["BL" + side] = (hip, knee, foot)
    tail = [(0, 0.8, 0.95), (0, 1.15, 0.82), (0, 1.45, 0.62)]
    b.cyl(tail[0], tail[1], 0.07, 0.12, G, "Tail1", seg=8)
    b.sphere(Vector(tail[1]).lerp(Vector(tail[2]), 0.45), 0.15, D, "Tail2", scale=(0.8, 1.6, 0.8), seg=8, rings=6)
    mesh = b.to_object()
    arm = make_armature("Wolf", quad_bones(((0, 0.75, 0.88), (0, 0.0, 0.9)), (0, -0.6, 0.98), (0, -0.85, 1.2), (0, -1.4, 1.18),
                                           ((0, -0.95, 1.1), (0, -1.38, 1.04)), legs, tail))
    bind(mesh, arm)
    quad_clips(arm, ("Tail1", "Tail2"), run_len=12, walk_len=22, lunge=0.6)
    export_fbx(os.path.join(OUT, "Wolf.fbx"))


# ===================================================================== BOAR
def boar():
    reset()
    b = Builder("Boar")
    B, D = "boar_brown", "boar_dark"
    b.sphere((0, 0.35, 0.72), 1.0, B, "Hips", scale=(0.4, 0.5, 0.42), seg=12, rings=8)
    b.sphere((0, -0.3, 0.8), 1.0, B, "Chest", scale=(0.48, 0.58, 0.52), seg=12, rings=8)
    for k in range(9):                                                                              # bristle ridge
        y = -0.55 + k * 0.13
        z = 1.27 - abs(y + 0.15) * 0.35
        b.cone((0, y, z - 0.08), (0, y + 0.1, z + 0.14), 0.07, D, "Chest" if y < 0.05 else "Hips", seg=4)
    b.cyl((0, -0.7, 0.85), (0, -0.88, 0.78), 0.36, 0.3, B, "Neck", seg=10)
    b.sphere((0, -1.0, 0.72), 1.0, B, "Head", scale=(0.28, 0.36, 0.3), seg=12, rings=8)
    b.cyl((0, -1.2, 0.66), (0, -1.48, 0.56), 0.16, 0.12, B, "Head", seg=10)                         # snout
    b.cyl((0, -1.48, 0.56), (0, -1.52, 0.55), 0.12, 0.12, "nose", "Head", seg=10)                   # disc nose
    for s in (-1, 1):
        b.sphere((s * 0.04, -1.53, 0.56), 0.025, "black", "Head", seg=6, rings=4)
        b.cone((s * 0.19, -0.92, 0.95), (s * 0.27, -0.85, 1.12), 0.08, D, "Head", seg=4)          # ears
        b.sphere((s * 0.17, -1.18, 0.8), 0.035, "eye_red", "Head", seg=8, rings=5)
        b.cyl((s * 0.12, -1.38, 0.52), (s * 0.2, -1.47, 0.68), 0.035, 0.03, "teeth", "Head", seg=5)  # tusks
        b.cone((s * 0.2, -1.47, 0.68), (s * 0.2, -1.4, 0.82), 0.03, "teeth", "Head", seg=5)
    b.cyl((0, -1.1, 0.53), (0, -1.38, 0.47), 0.1, 0.07, D, "Jaw", seg=8)
    legs = {}
    for s, side in ((1, "L"), (-1, "R")):
        hip, knee, foot = (s * 0.27, -0.45, 0.6), (s * 0.28, -0.47, 0.3), (s * 0.28, -0.45, 0.03)
        b.cyl(hip, knee, 0.13, 0.09, B, "FL%s_U" % side, seg=8)
        b.cyl(knee, foot, 0.08, 0.06, D, "FL%s_L" % side, seg=8)
        b.cube((foot[0], foot[1] - 0.03, 0.03), (0.1, 0.12, 0.06), "black", "FL%s_L" % side)
        legs["FL" + side] = (hip, knee, foot)
        hip, knee, foot = (s * 0.26, 0.5, 0.6), (s * 0.27, 0.58, 0.3), (s * 0.27, 0.5, 0.03)
        b.sphere((s * 0.25, 0.5, 0.58), 0.22, B, "BL%s_U" % side, scale=(0.7, 1.0, 1.0), seg=8, rings=6)
        b.cyl(knee, foot, 0.08, 0.06, D, "BL%s_L" % side, seg=8)
        b.cube((foot[0], foot[1] - 0.03, 0.03), (0.1, 0.12, 0.06), "black", "BL%s_L" % side)
        legs["BL" + side] = (hip, knee, foot)
    tail = [(0, 0.82, 0.85), (0, 0.95, 0.68), (0, 1.0, 0.55)]
    b.cyl(tail[0], tail[1], 0.035, 0.03, D, "Tail1", seg=5)
    b.cyl(tail[1], tail[2], 0.03, 0.05, D, "Tail2", seg=5)
    mesh = b.to_object()
    arm = make_armature("Boar", quad_bones(((0, 0.7, 0.72), (0, 0.0, 0.8)), (0, -0.7, 0.85), (0, -0.9, 0.78), (0, -1.5, 0.6),
                                           ((0, -1.05, 0.56), (0, -1.38, 0.47)), legs, tail))
    bind(mesh, arm)
    quad_clips(arm, ("Tail1", "Tail2"), run_len=12, walk_len=20, lunge=0.75)
    export_fbx(os.path.join(OUT, "Boar.fbx"))


# ===================================================================== SCORPION
def scorpion():
    reset()
    b = Builder("Scorpion")
    S, D = "sand_shell", "shell_dark"
    b.sphere((0, -0.3, 0.45), 1.0, S, "Body", scale=(0.38, 0.45, 0.18), seg=12, rings=8)
    b.sphere((0, -0.3, 0.55), 1.0, D, "Body", scale=(0.3, 0.36, 0.1), seg=10, rings=6)
    for i, y in enumerate((0.12, 0.42, 0.7)):
        r = 0.36 - i * 0.05
        b.sphere((0, y, 0.45), 1.0, S if i % 2 == 0 else D, "Body", scale=(r, 0.18, 0.16), seg=12, rings=6)
    for s in (-1, 1):
        b.sphere((s * 0.07, -0.68, 0.56), 0.04, "eye_red", "Body", seg=6, rings=4)
        b.sphere((s * 0.16, -0.62, 0.54), 0.03, "eye_red", "Body", seg=6, rings=4)
        b.cone((s * 0.06, -0.72, 0.42), (s * 0.04, -0.86, 0.36), 0.035, D, "Body", seg=4)          # chelicerae
    tail = [(0, 0.85, 0.45), (0, 1.15, 0.72), (0, 1.25, 1.1), (0, 1.08, 1.45), (0, 0.78, 1.62)]
    for i, (p0, p1) in enumerate(zip(tail, tail[1:])):
        bone = "Tail%d" % (i + 1)
        r = 0.13 - i * 0.015
        b.cyl(p0, p1, r, r * 0.85, S if i % 2 == 0 else D, bone, seg=8)
        b.sphere(p1, r * 0.9, D, bone, seg=8, rings=5)
    b.sphere((0, 0.62, 1.6), 0.13, "eye_red", "Tail4", scale=(0.9, 1.3, 0.9), seg=10, rings=6)   # venom bulb
    b.cone((0, 0.5, 1.6), (0, 0.32, 1.46), 0.05, "black", "Tail4", seg=5)                         # stinger
    legs = []
    for s, side in ((1, "L"), (-1, "R")):
        # pincers
        sh, el, wr = (s * 0.3, -0.55, 0.45), (s * 0.55, -0.85, 0.5), (s * 0.45, -1.2, 0.48)
        b.cyl(sh, el, 0.07, 0.06, S, "Claw%s_U" % side, seg=6)
        b.cyl(el, wr, 0.06, 0.08, S, "Claw%s_L" % side, seg=6)
        b.sphere(wr, 0.14, D, "Claw%s_L" % side, scale=(0.9, 1.3, 0.7), seg=10, rings=6)
        b.cone((wr[0] + s * 0.05, wr[1] - 0.08, wr[2]), (wr[0] + s * 0.02, wr[1] - 0.38, wr[2]), 0.05, D, "Claw%s_L" % side, seg=4)
        b.cone((wr[0] - s * 0.06, wr[1] - 0.08, wr[2]), (wr[0] - s * 0.03, wr[1] - 0.32, wr[2]), 0.04, S, "Claw%s_L" % side, seg=4)
        for i, y in enumerate((-0.4, -0.2, 0.05, 0.3)):
            hip, knee, foot = (s * 0.3, y, 0.42), (s * 0.68, y * 1.15 - 0.05, 0.58), (s * 0.95, y * 1.35, 0.02)
            name = "Leg%s%d" % (side, i + 1)
            b.cyl(hip, knee, 0.05, 0.04, D, name + "_U", seg=5)
            b.cyl(knee, foot, 0.04, 0.015, S, name + "_L", seg=5)
            legs.append((name, hip, knee, foot, s, i))
    mesh = b.to_object()
    bones = [("Root", (0, 0, 0), (0, 0, 0.3), None), ("Body", (0, 0.4, 0.45), (0, -0.6, 0.45), "Root")]
    prev = "Body"
    for i, (p0, p1) in enumerate(zip(tail, tail[1:])):
        bones.append(("Tail%d" % (i + 1), p0, p1, prev)); prev = "Tail%d" % (i + 1)
    for s, side in ((1, "L"), (-1, "R")):
        bones += [("Claw%s_U" % side, (s * 0.3, -0.55, 0.45), (s * 0.55, -0.85, 0.5), "Body"),
                  ("Claw%s_L" % side, (s * 0.55, -0.85, 0.5), (s * 0.45, -1.3, 0.48), "Claw%s_U" % side)]
    for name, hip, knee, foot, s, i in legs:
        bones += [(name + "_U", hip, knee, "Body"), (name + "_L", knee, foot, name + "_U")]
    arm = make_armature("Scorpion", bones)
    bind(mesh, arm)

    def legs_cycle(a, amp, lift):
        for name, hip, knee, foot, s, i in legs:
            ph = 0.5 * ((i + (0 if s > 0 else 1)) % 2)
            a.loop(name + "_U", [(0, (0, 0, -s * amp)), (0.25, (0, -s * lift, 0)), (0.5, (0, 0, s * amp)), (0.75, (0, 0, 0))], ph)

    a = WAnim(arm, "Idle", 40)
    a.swing("Tail1", (0, 0, 0), (-4, 0, 0)).swing("Tail3", (0, 0, -6), (0, 0, 6), 0.2).swing("Tail4", (0, 0, 0), (-10, 0, 0), 0.3)
    for side, s in (("L", 1), ("R", -1)):
        a.swing("Claw%s_L" % side, (0, 0, 0), (0, 0, s * 12), 0.1 if s > 0 else 0.6)
    a = WAnim(arm, "Walk", 16)
    legs_cycle(a, 16, 18)
    a.swing("Body", (0, -3, 0), (0, 3, 0)).swing("Tail2", (0, 0, -5), (0, 0, 5), 0.2)
    a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, 0.03)), (0.5, (0, 0, 0)), (0.75, (0, 0, 0.03))], kind="loc")
    a = WAnim(arm, "Run", 10)
    legs_cycle(a, 24, 26)
    a.swing("Body", (0, -4, 0), (0, 4, 0)).swing("Tail2", (0, 0, -8), (0, 0, 8), 0.2)
    a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, 0.05)), (0.5, (0, 0, 0)), (0.75, (0, 0, 0.05))], kind="loc")
    a = WAnim(arm, "Attack", 24)       # tail strike over the head + pincer snap, hit frame ~8
    a.seq("Tail1", [(1, (0, 0, 0)), (5, (-15, 0, 0)), (8, (25, 0, 0)), (14, (15, 0, 0)), (25, (0, 0, 0))])
    a.seq("Tail2", [(1, (0, 0, 0)), (5, (-20, 0, 0)), (8, (35, 0, 0)), (14, (20, 0, 0)), (25, (0, 0, 0))])
    a.seq("Tail3", [(1, (0, 0, 0)), (5, (-15, 0, 0)), (8, (30, 0, 0)), (25, (0, 0, 0))])
    a.seq("Body", [(1, (0, 0, 0)), (5, (-8, 0, 0)), (8, (6, 0, 0)), (25, (0, 0, 0))])
    for side, s in (("L", 1), ("R", -1)):
        a.seq("Claw%s_U" % side, [(1, (0, 0, 0)), (5, (0, 0, s * 25)), (8, (0, 0, -s * 15)), (25, (0, 0, 0))])
    a = WAnim(arm, "Hit", 12)
    a.seq("Body", [(1, (0, 0, 0)), (4, (-10, 0, 6)), (13, (0, 0, 0))])
    a.seq("Tail2", [(1, (0, 0, 0)), (4, (-15, 0, 0)), (13, (0, 0, 0))])
    a = WAnim(arm, "Death", 30)        # flips over, legs curl
    a.seq("Root", [(1, (0, 0, 0)), (14, (0, 175, 0)), (31, (0, 178, 0))])
    a.seq("Root", [(1, (0, 0, 0)), (8, (0, 0, 0.5)), (14, (0, 0, 0.75)), (31, (0, 0, 0.8))], kind="loc")
    a.seq("Tail1", [(1, (0, 0, 0)), (31, (-35, 0, 0))])
    for name, hip, knee, foot, s, i in legs:
        a.seq(name + "_L", [(1, (0, 0, 0)), (31, (0, s * 70, 0))])
    export_fbx(os.path.join(OUT, "Scorpion.fbx"))


# ===================================================================== ALIEN CRAWLER
def crawler():
    reset()
    rnd = random.Random(7)
    b = Builder("Crawler")
    C, D = "crawler_shell", "crawler_dark"
    b.sphere((0, 0.0, 0.9), 1.0, C, "Body", scale=(0.36, 0.55, 0.3), seg=12, rings=8)
    b.sphere((0, 0.55, 1.05), 1.0, D, "Body", scale=(0.42, 0.5, 0.38), seg=12, rings=8)          # back sac
    for k in range(10):
        a = rnd.uniform(0.3, math.pi - 0.3); yy = rnd.uniform(0.25, 0.85)
        p = Vector((math.cos(a) * 0.4, yy, 1.05 + math.sin(a) * 0.36))
        b.sphere(p, rnd.uniform(0.05, 0.1), "alien_glow", "Body", seg=6, rings=4)
    for k in range(5):
        y = -0.35 + k * 0.17
        b.cone((0, y, 1.15), (0, y + 0.08, 1.38), 0.05, D, "Body", seg=4)
    b.sphere((0, -0.7, 1.0), 1.0, C, "Head", scale=(0.22, 0.42, 0.2), seg=12, rings=8)            # elongated skull
    b.sphere((0, -0.55, 1.12), 1.0, D, "Head", scale=(0.16, 0.42, 0.1), seg=10, rings=6)
    for i, (x, z) in enumerate(((-0.1, 1.05), (0.1, 1.05), (0, 1.12), (-0.06, 0.96), (0.06, 0.96))):
        b.sphere((x, -1.06 + abs(x) * 0.6, z), 0.04 - (i > 2) * 0.012, "alien_eye", "Head", seg=6, rings=4)
    b.sphere((0, -1.05, 0.9), 0.1, "mouth", "Head", scale=(1.0, 0.6, 1.0), seg=8, rings=5)
    for s, side in ((1, "L"), (-1, "R")):
        b.cyl((s * 0.1, -0.95, 0.88), (s * 0.15, -1.22, 0.82), 0.04, 0.03, D, "Mand%s" % side, seg=5)
        b.cone((s * 0.15, -1.22, 0.82), (s * 0.04, -1.32, 0.8), 0.03, "claw", "Mand%s" % side, seg=4)
    tail = [(0, 0.95, 0.95), (0, 1.45, 0.75), (0, 1.9, 0.95)]
    b.cyl(tail[0], tail[1], 0.1, 0.07, C, "Tail1", seg=6)
    b.cyl(tail[1], tail[2], 0.07, 0.03, D, "Tail2", seg=6)
    b.cone(tail[2], (0, 2.05, 1.15), 0.05, "alien_glow", "Tail2", seg=4)
    legs = []
    for s, side in ((1, "L"), (-1, "R")):
        for i, y in enumerate((-0.35, 0.0, 0.35)):
            hip, knee, foot = (s * 0.3, y, 0.85), (s * 0.75, y * 1.4 - 0.1 * (i == 0), 1.25), (s * 1.0, y * 1.8 - 0.2 * (i == 0), 0.02)
            name = "Leg%s%d" % (side, i + 1)
            b.cyl(hip, knee, 0.07, 0.05, D, name + "_U", seg=6)
            b.sphere(knee, 0.06, C, name + "_L", seg=6, rings=4)
            b.cyl(knee, foot, 0.05, 0.015, C if i else "claw", name + "_L", seg=6)
            legs.append((name, hip, knee, foot, s, i))
    mesh = b.to_object()
    bones = [("Root", (0, 0, 0), (0, 0, 0.3), None), ("Body", (0, 0.4, 0.9), (0, -0.4, 0.95), "Root"),
             ("Head", (0, -0.4, 0.95), (0, -1.1, 1.0), "Body"),
             ("MandL", (0.1, -0.95, 0.88), (0.15, -1.22, 0.82), "Head"), ("MandR", (-0.1, -0.95, 0.88), (-0.15, -1.22, 0.82), "Head"),
             ("Tail1", tail[0], tail[1], "Body"), ("Tail2", tail[1], tail[2], "Tail1")]
    for name, hip, knee, foot, s, i in legs:
        bones += [(name + "_U", hip, knee, "Body"), (name + "_L", knee, foot, name + "_U")]
    arm = make_armature("Crawler", bones)
    bind(mesh, arm)

    def legs_cycle(a, amp, lift):
        for name, hip, knee, foot, s, i in legs:
            ph = 0.5 * ((i + (0 if s > 0 else 1)) % 2)
            a.loop(name + "_U", [(0, (0, 0, -s * amp)), (0.25, (0, -s * lift, 0)), (0.5, (0, 0, s * amp)), (0.75, (0, 0, 0))], ph)

    a = WAnim(arm, "Idle", 36)
    a.swing("Body", (1, 1, 1), (1.04, 1.04, 1.06), kind="scale").swing("Head", (0, 0, -8), (5, 0, 8), 0.2)
    a.swing("MandL", (0, 0, 0), (0, 0, 20)).swing("MandR", (0, 0, 0), (0, 0, -20))
    a.swing("Tail1", (0, 0, -12), (0, 0, 12), 0.3)
    a = WAnim(arm, "Walk", 16)
    legs_cycle(a, 18, 22)
    a.swing("Head", (0, -5, 0), (0, 5, 0)).swing("Tail1", (0, 0, -10), (0, 0, 10), 0.25)
    a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, 0.05)), (0.5, (0, 0, 0)), (0.75, (0, 0, 0.05))], kind="loc")
    a = WAnim(arm, "Run", 10)
    legs_cycle(a, 26, 30)
    a.swing("Head", (0, -6, 0), (0, 6, 0)).swing("Tail1", (0, 0, -14), (0, 0, 14), 0.25)
    a.loop("Root", [(0, (0, 0, 0)), (0.25, (0, 0, 0.08)), (0.5, (0, 0, 0)), (0.75, (0, 0, 0.08))], kind="loc")
    a = WAnim(arm, "Attack", 24)       # rears, front legs stab, hit frame ~8
    a.seq("Body", [(1, (0, 0, 0)), (5, (-25, 0, 0)), (8, (12, 0, 0)), (14, (8, 0, 0)), (25, (0, 0, 0))])
    a.seq("Head", [(1, (0, 0, 0)), (5, (-10, 0, 0)), (8, (15, 0, 0)), (25, (0, 0, 0))])
    a.seq("MandL", [(1, (0, 0, 0)), (5, (0, 0, 35)), (8, (0, 0, -10)), (25, (0, 0, 0))])
    a.seq("MandR", [(1, (0, 0, 0)), (5, (0, 0, -35)), (8, (0, 0, 10)), (25, (0, 0, 0))])
    for name, hip, knee, foot, s, i in legs:
        if i == 0:
            a.seq(name + "_U", [(1, (0, 0, 0)), (5, (0, -s * 40, 0)), (8, (0, s * 10, -s * 20)), (25, (0, 0, 0))])
    a = WAnim(arm, "Hit", 12)
    a.seq("Body", [(1, (0, 0, 0)), (4, (-12, 0, 8)), (13, (0, 0, 0))])
    a.seq("Head", [(1, (0, 0, 0)), (4, (-15, 0, -8)), (13, (0, 0, 0))])
    a = WAnim(arm, "Death", 30)
    a.seq("Root", [(1, (0, 0, 0)), (8, (0, 0, 0.2)), (18, (0, 0, -0.55)), (31, (0, 0, -0.6))], kind="loc")
    a.seq("Head", [(1, (0, 0, 0)), (8, (-25, 0, 0)), (18, (25, 0, 10)), (31, (28, 0, 12))])
    a.seq("Body", [(1, (1, 1, 1)), (8, (1.15, 1.15, 1.15)), (18, (0.95, 0.95, 0.9)), (31, (0.95, 0.95, 0.9))], kind="scale")
    for name, hip, knee, foot, s, i in legs:
        a.seq(name + "_U", [(1, (0, 0, 0)), (18, (0, -s * 25, 0)), (31, (0, -s * 28, 0))])
        a.seq(name + "_L", [(1, (0, 0, 0)), (18, (0, s * 90, 0)), (31, (0, s * 95, 0))])
    export_fbx(os.path.join(OUT, "Crawler.fbx"))


# ===================================================================== CINEMATIC PLAYER BUST (static)
def player_bust():
    """Soldier head + shoulders + arms, aiming. The rifle is attached in Unity at GunSocket.
    EyeL/EyeR mark where the glowing eyes go; the visor slit leaves the eyes visible."""
    reset()
    b = Builder("PlayerBust")
    # torso / vest
    b.sphere((0, 0.06, 1.22), 1.0, "uniform", None, scale=(0.27, 0.17, 0.3), seg=14, rings=10)
    b.cube((0, -0.02, 1.2), (0.42, 0.22, 0.36), "vest", None)
    for x in (-0.12, 0.0, 0.12):
        b.cube((x, -0.14, 1.14), (0.1, 0.05, 0.13), "ammo_green", None)                           # mag pouches
    for s in (-1, 1):
        b.sphere((s * 0.22, 0.04, 1.42), 0.11, "uniform", None, scale=(1.1, 1.0, 0.9), seg=10, rings=6)   # shoulders
    # neck + head
    b.cyl((0, 0.02, 1.44), (0, 0.0, 1.56), 0.065, 0.06, "skin", None, seg=10)
    b.sphere((0, 0.0, 1.65), 0.105, "skin", None, scale=(0.9, 1.0, 1.15), seg=14, rings=10)
    b.sphere((0, -0.03, 1.59), 0.1, "vest", None, scale=(0.95, 0.95, 0.6), seg=12, rings=8)        # face mask (lower face)
    b.cube((0, -0.085, 1.66), (0.15, 0.03, 0.035), "black", None)                                 # eye slit (dark)
    # helmet
    b.sphere((0, 0.01, 1.71), 0.13, "helmet", None, scale=(1.0, 1.08, 0.82), seg=16, rings=10)
    b.cube((0, -0.1, 1.73), (0.2, 0.05, 0.025), "helmet", None, rot=(-10, 0, 0))                  # brim
    b.cube((0, -0.04, 1.79), (0.05, 0.08, 0.04), "gun_dark", None)                                # NVG mount
    for s in (-1, 1):
        b.cube((s * 0.115, 0.0, 1.64), (0.025, 0.08, 0.08), "helmet", None)                       # ear guards
    # arms: right hand on the grip, left hand on the handguard
    for s, elbow, hand in ((-1, (-0.27, -0.1, 1.2), (-0.05, -0.3, 1.42)), (1, (0.22, -0.32, 1.25), (0.01, -0.68, 1.47))):
        sh = (s * 0.22, 0.04, 1.4)
        b.cyl(sh, elbow, 0.06, 0.05, "uniform", None, seg=8)
        b.sphere(elbow, 0.05, "uniform", None, seg=8, rings=5)
        b.cyl(elbow, hand, 0.05, 0.04, "uniform", None, seg=8)
        b.sphere(hand, 0.045, "glove", None, scale=(1, 1.3, 1), seg=8, rings=5)
    ob = b.to_object()
    empty("EyeL", (0.034, -0.095, 1.662))
    empty("EyeR", (-0.034, -0.095, 1.662))
    empty("GunSocket", (-0.03, -0.32, 1.52))
    empty("CamFocus", (0.0, -0.1, 1.6))
    export_fbx(os.path.join(OUT, "PlayerBust.fbx"), animated=False, extra_types=("EMPTY",))


if __name__ == "__main__":
    which = sys.argv[2].split(",") if len(sys.argv) > 2 else ["scorpion", "wolf", "boar", "crawler", "bust"]
    if "scorpion" in which: scorpion()
    if "wolf" in which: wolf()
    if "boar" in which: boar()
    if "crawler" in which: crawler()
    if "bust" in which: player_bust()
    print("MONSTERS DONE")
