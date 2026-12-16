# Reports the motion range and loop length of an animated armature:  Blender -b -Y --python Tools/inspect_anim.py -- file.blend
import bpy, sys
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--") + 1], use_scripts=False)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == "ARMATURE")
names = [b.name for b in arm.pose.bones]
print("BONES", names)
frames = list(range(sc.frame_start, sc.frame_end + 1))
track = {}
for f in frames:
    sc.frame_set(f)
    track[f] = {n: ((arm.matrix_world @ arm.pose.bones[n].head).copy(), (arm.matrix_world @ arm.pose.bones[n].tail).copy()) for n in names}
for n in names[:3]:
    hs = [track[f][n][0] for f in frames]
    print("RANGE", n, [round(max(h[i] for h in hs) - min(h[i] for h in hs), 3) for i in range(3)], "start", [round(v, 2) for v in hs[0]], "end", [round(v, 2) for v in hs[-1]])
def diff(a, b):
    return sum(((track[a][n][1] - track[a][n][0]) - (track[b][n][1] - track[b][n][0])).length for n in names)
best = sorted((sum(diff(f, f + lag) for f in frames[:40]) / 40, lag) for lag in range(6, 150))[:5]
print("PERIOD candidates (error, frames):", [(round(e, 4), l) for e, l in best])
print("FACING tail-head of Head bone at f1:", [round(v, 2) for v in (track[frames[0]]["Head"][1] - track[frames[0]]["Head"][0])] if "Head" in names else None)
