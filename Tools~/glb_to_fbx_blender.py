# Usage: <blender-python> glb_to_fbx_blender.py <input.glb> <output.fbx>   (pip install bpy)
import bpy,sys,os
src,dst=sys.argv[1],sys.argv[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.context.scene.objects):
    if o.type=="MESH" and o.parent is None: bpy.data.objects.remove(o, do_unlink=True)
mins=[1e9]*3;maxs=[-1e9]*3
for o in bpy.context.scene.objects:
    if o.type=='MESH':
        for c in o.bound_box:
            w=o.matrix_world @ __import__('mathutils').Vector(c)
            for i in range(3): mins[i]=min(mins[i],w[i]); maxs[i]=max(maxs[i],w[i])
print("OBJS",[(o.name,o.type) for o in bpy.context.scene.objects])
print("BOUNDS",mins,maxs)
print("ACTIONS",[(a.name,round(a.frame_range[1]-a.frame_range[0])) for a in bpy.data.actions])
print("MATS",[(m.name) for m in bpy.data.materials],[ (i.name,i.size[:]) for i in bpy.data.images])
for a in bpy.data.actions: a.use_fake_user=True
bpy.ops.export_scene.fbx(filepath=dst, path_mode='COPY', embed_textures=True, apply_scale_options='FBX_SCALE_UNITS',
  axis_forward='-Z', axis_up='Y', bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
  add_leaf_bones=False, bake_anim_force_startend_keying=True, object_types={'ARMATURE','MESH'})
