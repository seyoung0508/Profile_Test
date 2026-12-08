"""Shared helpers for procedural low-poly asset authoring in Blender (bpy).
Everything is built with bmesh into ONE mesh per model; each part is UV-mapped to a cell of a shared
color palette texture (T_PropPalette.png) so Unity can render all of them with a single material.
Rigged models use rigid skinning (each part 100% weighted to one bone)."""
import bpy, bmesh, math
from mathutils import Matrix, Vector, Euler

# ------------------------------------------------------------------ palette (8x8 cells)
PALETTE = [
    # name, rgb, emissive
    ("gun_dark", (0.07, 0.075, 0.08), False), ("gun_metal", (0.2, 0.21, 0.23), False), ("polymer", (0.04, 0.04, 0.045), False),
    ("tan", (0.52, 0.43, 0.29), False), ("steel_hi", (0.55, 0.57, 0.6), False), ("red_lens", (1.0, 0.08, 0.05), True),
    ("cactus", (0.24, 0.5, 0.2), False), ("cactus_dark", (0.13, 0.3, 0.12), False), ("cactus_light", (0.47, 0.68, 0.3), False),
    ("spine", (0.93, 0.89, 0.7), False), ("flower", (0.95, 0.28, 0.45), False), ("eye_red", (1.0, 0.25, 0.05), True),
    ("black", (0.02, 0.02, 0.02), False), ("teeth", (0.95, 0.93, 0.84), False), ("mouth", (0.3, 0.03, 0.06), False),
    ("tiger", (0.86, 0.44, 0.1), False), ("tiger_white", (0.95, 0.92, 0.85), False), ("stripe", (0.06, 0.05, 0.04), False),
    ("eye_amber", (1.0, 0.72, 0.1), True), ("nose", (0.28, 0.13, 0.13), False), ("claw", (0.9, 0.88, 0.8), False),
    ("alien_body", (0.36, 0.14, 0.46), False), ("alien_dark", (0.14, 0.05, 0.2), False), ("alien_belly", (0.55, 0.76, 0.33), False),
    ("alien_leg", (0.24, 0.11, 0.3), False), ("alien_eye", (0.9, 1.0, 0.2), True), ("alien_glow", (0.15, 1.0, 0.7), True),
    ("flesh", (0.72, 0.34, 0.4), False), ("heart", (0.92, 0.06, 0.16), False), ("heart_hi", (1.0, 0.5, 0.6), True),
    ("crystal_cyan", (0.2, 0.9, 1.0), True), ("crystal_mag", (0.9, 0.2, 1.0), True), ("mush_stem", (0.82, 0.76, 0.92), False),
    ("mush_cap", (0.42, 0.18, 0.72), False), ("bone", (0.88, 0.85, 0.74), False), ("wood", (0.4, 0.27, 0.15), False),
    ("rust", (0.46, 0.25, 0.12), False), ("alien_rock", (0.3, 0.22, 0.4), False), ("gold", (0.95, 0.75, 0.2), True),
    ("white", (0.95, 0.95, 0.95), False), ("ammo_green", (0.25, 0.32, 0.18), False), ("cactus_pad", (0.36, 0.58, 0.25), False),
    # regular monsters per stage + cinematic player bust (appended: existing UVs stay valid)
    ("sand_shell", (0.66, 0.47, 0.24), False), ("shell_dark", (0.33, 0.21, 0.1), False), ("wolf_grey", (0.4, 0.4, 0.42), False),
    ("wolf_dark", (0.16, 0.16, 0.18), False), ("wolf_light", (0.68, 0.66, 0.62), False), ("boar_brown", (0.34, 0.22, 0.13), False),
    ("boar_dark", (0.15, 0.1, 0.06), False), ("crawler_shell", (0.16, 0.3, 0.27), False), ("crawler_dark", (0.06, 0.11, 0.11), False),
    ("eye_white", (1.0, 1.0, 1.0), True), ("skin", (0.76, 0.58, 0.46), False), ("uniform", (0.22, 0.25, 0.2), False),
    ("helmet", (0.28, 0.3, 0.25), False), ("vest", (0.15, 0.16, 0.14), False), ("glove", (0.08, 0.08, 0.08), False),
]
CELL = 16
GRID = 8
INDEX = {n: i for i, (n, _, _) in enumerate(PALETTE)}

def palette_uv(name):
    i = INDEX[name]
    cx, cy = i % GRID, i // GRID
    # Unity/Blender UV origin bottom-left; image row 0 at top -> flip
    return ((cx + 0.5) / GRID, 1.0 - (cy + 0.5) / GRID)

def write_palettes(path_base, path_emissive):
    from PIL import Image
    size = CELL * GRID
    base = Image.new("RGB", (size, size), (255, 0, 255))
    emis = Image.new("RGB", (size, size), (0, 0, 0))
    for i, (n, rgb, em) in enumerate(PALETTE):
        cx, cy = i % GRID, i // GRID
        # palette values are authored directly as sRGB colours
        c = tuple(int(max(0, min(1, v)) * 255) for v in rgb)
        for x in range(cx * CELL, cx * CELL + CELL):
            for y in range(cy * CELL, cy * CELL + CELL):
                base.putpixel((x, y), c)
                if em: emis.putpixel((x, y), c)
    base.save(path_base); emis.save(path_emissive)

# ------------------------------------------------------------------ builder
class Builder:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.verify()
        self.dl = self.bm.verts.layers.deform.verify()
        self.groups = []

    def _finish(self, verts, color, bone):
        verts = verts if isinstance(verts, list) else list(verts)
        faces = {f for v in verts for f in v.link_faces}
        u = palette_uv(color)
        for f in faces:
            f.smooth = False
            for l in f.loops:
                l[self.uv].uv = u
        if bone is not None:
            if bone not in self.groups: self.groups.append(bone)
            gi = self.groups.index(bone)
            for v in verts:
                v[self.dl][gi] = 1.0
        return verts

    @staticmethod
    def seg_matrix(p0, p1, r0=1.0):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        rot = d.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
        return Matrix.Translation((p0 + p1) / 2) @ rot, d.length

    def cube(self, center, size, color, bone=None, rot=(0, 0, 0)):
        m = Matrix.Translation(center) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*size, 1))
        r = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)
        return self._finish(r["verts"], color, bone)

    def cyl(self, p0, p1, r0, r1, color, bone=None, seg=10, cap=True):
        m, length = self.seg_matrix(p0, p1)
        r = bmesh.ops.create_cone(self.bm, cap_ends=cap, cap_tris=False, segments=seg, radius1=r0, radius2=r1, depth=length, matrix=m)
        return self._finish(r["verts"], color, bone)

    def sphere(self, center, radius, color, bone=None, scale=(1, 1, 1), seg=12, rings=8, rot=(0, 0, 0)):
        m = Matrix.Translation(center) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*scale, 1))
        r = bmesh.ops.create_uvsphere(self.bm, u_segments=seg, v_segments=rings, radius=radius, matrix=m)
        return self._finish(r["verts"], color, bone)

    def ico(self, center, radius, color, bone=None, scale=(1, 1, 1), subdiv=1, rot=(0, 0, 0)):
        m = Matrix.Translation(center) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*scale, 1))
        r = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=radius, matrix=m)
        return self._finish(r["verts"], color, bone)

    def cone(self, base, tip, radius, color, bone=None, seg=6):
        return self.cyl(base, tip, radius, 0.0, color, bone, seg)

    def to_object(self, collection=None):
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(self.name, me)
        (collection or bpy.context.scene.collection).objects.link(ob)
        for g in self.groups: ob.vertex_groups.new(name=g)
        return ob

# ------------------------------------------------------------------ armature + animation
def make_armature(name, bones):
    """bones: list of (name, head, tail, parent)"""
    arm = bpy.data.armatures.new(name + "_Armature")
    ob = bpy.data.objects.new("Armature", arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = {}
    for n, h, t, p in bones:
        b = arm.edit_bones.new(n)
        b.head = Vector(h); b.tail = Vector(t)
        if p: b.parent = eb[p]
        eb[n] = b
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in ob.pose.bones: pb.rotation_mode = 'XYZ'
    return ob

def bind(mesh_ob, arm_ob):
    mesh_ob.parent = arm_ob
    mod = mesh_ob.modifiers.new("Armature", 'ARMATURE')
    mod.object = arm_ob

class Anim:
    """Small keyframing helper: Anim(arm, 'Walk', 24).rot('LegL', 0, (20,0,0)) ..."""
    def __init__(self, arm, name, length):
        self.arm = arm
        self.act = bpy.data.actions.new(name)
        self.act.use_fake_user = True
        arm.animation_data_create()
        arm.animation_data.action = self.act
        self.length = length
        bpy.context.scene.frame_start = 1
        bpy.context.scene.frame_end = length + 1
        for pb in arm.pose.bones:          # key every bone at rest so no pose leaks between clips
            pb.rotation_euler = (0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
            pb.keyframe_insert("rotation_euler", frame=1)
            pb.keyframe_insert("location", frame=1)
            pb.keyframe_insert("scale", frame=1)

    def rot(self, bone, frame, deg):
        pb = self.arm.pose.bones[bone]
        pb.rotation_euler = Euler([math.radians(a) for a in deg])
        pb.keyframe_insert("rotation_euler", frame=frame)
        return self

    def loc(self, bone, frame, xyz):
        pb = self.arm.pose.bones[bone]
        pb.location = Vector(xyz)
        pb.keyframe_insert("location", frame=frame)
        return self

    def cycle(self, bone, deg_a, deg_b, phase=0.0, steps=4):
        """Smooth loop between two poses: a at t=0, b at t=0.5 (shifted by phase in 0..1)."""
        for s in range(steps + 1):
            t = s / steps
            w = 0.5 - 0.5 * math.cos(2 * math.pi * (t + phase))
            deg = [a + (b - a) * w for a, b in zip(deg_a, deg_b)]
            self.rot(bone, 1 + t * self.length, deg)
        return self

    def cycle_loc(self, bone, a, b, phase=0.0, steps=4):
        for s in range(steps + 1):
            t = s / steps
            w = 0.5 - 0.5 * math.cos(2 * math.pi * (t + phase))
            self.loc(bone, 1 + t * self.length, [x + (y - x) * w for x, y in zip(a, b)])
        return self

class WAnim(Anim):
    """Keyframes expressed in ARMATURE space (X = right, Y = back, Z = up; models face -Y).
    Rotations are converted into each bone's local rest frame so authoring does not depend on bone roll."""
    def _l(self, bone, deg):
        rest = self.arm.data.bones[bone].matrix_local.to_3x3()
        r = Euler([math.radians(a) for a in deg], 'XYZ').to_matrix()
        return (rest.inverted() @ r @ rest).to_euler('XYZ', self.arm.pose.bones[bone].rotation_euler)

    def at(self, bone, frame, deg):
        pb = self.arm.pose.bones[bone]
        pb.rotation_euler = self._l(bone, deg)
        pb.keyframe_insert("rotation_euler", frame=frame)
        return self

    def at_loc(self, bone, frame, xyz):
        pb = self.arm.pose.bones[bone]
        rest = self.arm.data.bones[bone].matrix_local.to_3x3()
        pb.location = rest.inverted() @ Vector(xyz)
        pb.keyframe_insert("location", frame=frame)
        return self

    def at_scale(self, bone, frame, s):
        pb = self.arm.pose.bones[bone]
        pb.scale = Vector((s, s, s)) if not isinstance(s, (tuple, list)) else Vector(s)
        pb.keyframe_insert("scale", frame=frame)
        return self

    @staticmethod
    def _sample(keys, t):
        keys = sorted(keys)
        ext = keys + [(keys[0][0] + 1.0, keys[0][1])]
        t = t % 1.0
        if t < keys[0][0]: t += 1.0
        for (t0, v0), (t1, v1) in zip(ext, ext[1:]):
            if t0 <= t <= t1:
                w = 0 if t1 == t0 else (t - t0) / (t1 - t0)
                w = w * w * (3 - 2 * w)
                return [a + (b - a) * w for a, b in zip(v0, v1)]
        return list(keys[0][1])

    def loop(self, bone, keys, phase=0.0, steps=8, kind="rot"):
        """keys: [(t in 0..1, value)], looped over the clip length and shifted by phase."""
        for s in range(steps + 1):
            t = s / steps
            v = self._sample(keys, t + phase)
            f = 1 + t * self.length
            if kind == "rot": self.at(bone, f, v)
            elif kind == "loc": self.at_loc(bone, f, v)
            else: self.at_scale(bone, f, v)
        return self

    def swing(self, bone, a, b, phase=0.0, kind="rot", steps=8):
        return self.loop(bone, [(0.0, a), (0.5, b)], phase, steps, kind)

    def seq(self, bone, frames, kind="rot"):
        """frames: [(frame, value)] non-looping keys."""
        for f, v in frames:
            if kind == "rot": self.at(bone, f, v)
            elif kind == "loc": self.at_loc(bone, f, v)
            else: self.at_scale(bone, f, v)
        return self

def export_fbx(path, animated=True, extra_types=()):
    types = {'ARMATURE', 'MESH', *extra_types}
    bpy.ops.export_scene.fbx(filepath=path, path_mode='AUTO', apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', object_types=types, add_leaf_bones=False,
                             bake_anim=animated, bake_anim_use_all_actions=animated, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                             mesh_smooth_type='FACE')

def empty(name, loc, parent=None):
    e = bpy.data.objects.new(name, None)
    e.location = loc
    bpy.context.scene.collection.objects.link(e)
    if parent is not None: e.parent = parent
    return e

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
