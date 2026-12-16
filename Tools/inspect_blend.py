# Lists object names of a .blend (debug helper):  Blender -b -Y --python Tools/inspect_blend.py -- file.blend [...]
import bpy, sys
for path in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.open_mainfile(filepath=path, use_scripts=False)
    print("FILE", path.split("/")[-1])
    for o in bpy.context.scene.objects:
        if o.type in {"CAMERA", "LIGHT"}: continue
        w = o.matrix_world.translation
        print(" ", o.name, o.type[:2], "p=" + (o.parent.name if o.parent else "-"), "at", round(w.x, 2), round(w.y, 2), round(w.z, 2), "d", [round(v, 2) for v in o.dimensions])
    print(" ACTIONS", [(a.name, [round(v) for v in a.frame_range]) for a in bpy.data.actions], "frames", bpy.context.scene.frame_start, bpy.context.scene.frame_end, "fps", bpy.context.scene.render.fps)
    for o in bpy.context.scene.objects:
        if o.type == "ARMATURE": print(" ARMATURE", o.name, [b.name for b in o.data.bones][:40])
        if o.animation_data and o.animation_data.action: print(" ANIMATED", o.name, o.animation_data.action.name)
        if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers): print(" SKINNED", o.name)
