# Converts every .blend in a source folder to a game-ready FBX for Unity.
# Run:  Blender -b -Y --python Tools/blender_to_fbx.py -- <src_dir> <out_dir>
#   -Y keeps auto-run scripts inside the .blend files disabled.
# What it does per file: drops cameras, lights and backdrop planes, turns curves into
# meshes, flattens procedural base colours to a plain colour, and exports FBX with Y up.
# Meshes are merged into a few named parts so the game can animate them without a skeleton:
#   Character      -> Head, Body, ArmL, ArmR, LegL, LegR
#   toys/monsters  -> Head, Body      (anything near the object called "Head*" joins the head)
#   BrokenClock    -> Clock_Piece_1..4
# A file with an animated armature (CharacterRunning) is exported rigged instead, with one loop of its animation baked in.
import bpy, sys, os, json, glob
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
os.makedirs(out, exist_ok=True)
KEEP_SEPARATE = ("Clock_Piece_",)


def upstream_color(sock, depth=0):
    if depth > 6:
        return None
    if not sock.is_linked:
        v = getattr(sock, "default_value", None)
        try:
            return list(v)[:3] if len(v) >= 3 else None
        except TypeError:
            return None
    n = sock.links[0].from_node
    if n.type == "RGB":
        return list(n.outputs[0].default_value)[:3]
    if n.type == "VALTORGB":
        els = n.color_ramp.elements
        return [sum(e.color[i] for e in els) / len(els) for i in range(3)]
    cols = []
    for inp in n.inputs:
        if inp.type == "RGBA":
            c = upstream_color(inp, depth + 1)
            if c:
                cols.append(c)
    if cols:
        return [sum(c[i] for c in cols) / len(cols) for i in range(3)]
    return None


def flatten_materials():
    for m in bpy.data.materials:
        if not (m.use_nodes and m.node_tree):
            continue
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                bc = n.inputs["Base Color"]
                if bc.is_linked:
                    c = upstream_color(bc)
                    for l in list(bc.links):
                        m.node_tree.links.remove(l)
                    if c:
                        bc.default_value = (c[0], c[1], c[2], 1.0)
                em = n.inputs.get("Emission Color")
                st = n.inputs.get("Emission Strength")
                if em is not None and st is not None and not em.is_linked and st.default_value > 0 and sum(em.default_value[:3]) > 0.05:
                    if "Glow" not in m.name:
                        m.name = m.name + "_Glow"
                break


BACKDROP_WORDS = ("ground", "floor", "wall", "meadow", "backdrop")
TRI_LIMIT = {"Character": 60000, "Clock": 24000, "BrokenClock": 24000}


def is_backdrop(o):
    if o.type not in {"MESH", "CURVE", "FONT", "SURFACE", "META"}:
        return False
    d = sorted(o.dimensions)
    if (d[0] < 0.02 and d[2] > 3.5) or d[2] > 4.5:      # backdrop planes, ground discs
        return True
    if any(w in o.name.lower() for w in BACKDROP_WORDS):
        return True
    mats = [sl.material.name.lower() for sl in o.material_slots if sl.material]
    return bool(mats) and all(any(w in m for w in BACKDROP_WORDS) for m in mats) and d[2] > 3.5


def bbox(o):
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi


def part_of(model, o, head_names, head_c, head_r):
    n = o.name
    if n.startswith(KEEP_SEPARATE):
        return n
    if model == "Character":
        side = "L" if ("_L" in n) else "R" if ("_R" in n) else ""
        if n.startswith(("Leg_", "Foot_")):
            return "Leg" + side
        if n.startswith(("Arm_", "Shoulder_", "Hand_")):
            return "Arm" + side
    if n in head_names:
        return "Head"
    if head_c is not None:
        lo, hi = bbox(o)
        if ((lo + hi) / 2 - head_c).length < head_r:
            return "Head"
    return "Body"


def loop_length(arm, sc):
    """Smallest number of frames after which the pose repeats, or None."""
    names = [b.name for b in arm.pose.bones]
    frames = list(range(sc.frame_start, sc.frame_end + 1))
    if len(frames) < 24:
        return None
    pose = {}
    for f in frames:
        sc.frame_set(f)
        pose[f] = [(arm.pose.bones[n].tail - arm.pose.bones[n].head).copy() for n in names]
    probe = frames[:min(30, len(frames) // 3)]
    best = None
    for lag in range(6, len(frames) - len(probe)):
        err = sum(sum((a - b).length for a, b in zip(pose[f], pose[f + lag])) for f in probe) / len(probe)
        if err < 0.01:
            best = lag
            break
    sc.frame_set(sc.frame_start)
    return best


def export_animated(name, sc, arm, out, info):
    for o in list(sc.objects):
        if o.type not in {"MESH", "ARMATURE", "EMPTY"}:
            bpy.ops.object.select_all(action="DESELECT")
            o.hide_set(False); o.select_set(True)
            bpy.context.view_layer.objects.active = o
            try:
                bpy.ops.object.convert(target="MESH")
            except Exception:
                bpy.data.objects.remove(o, do_unlink=True)
    rigid = [o for o in sc.objects if o.type == "MESH" and not any(m.type == "ARMATURE" for m in o.modifiers)]
    decimate(rigid, TRI_LIMIT.get("Character", 60000))
    n = loop_length(arm, sc)
    if n:
        sc.frame_end = sc.frame_start + n
    info.update(animated=True, loop_frames=n, fps=sc.render.fps, bones=len(arm.data.bones),
                tris=sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in sc.objects if o.type == "MESH"))
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(out, name + ".fbx"), use_selection=False,
        object_types={"ARMATURE", "MESH", "EMPTY"}, use_mesh_modifiers=True, use_armature_deform_only=True, add_leaf_bones=False,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="COPY", embed_textures=True, mesh_smooth_type="FACE")


def decimate(objs, limit):
    total = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)
    if total <= limit:
        return
    for o in objs:
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        mod = o.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = limit / total
        bpy.ops.object.modifier_apply(modifier=mod.name)


report = {}
for path in sorted(glob.glob(os.path.join(src, "*.blend"))):
    name = os.path.splitext(os.path.basename(path))[0]
    info = {}
    try:
        bpy.ops.wm.open_mainfile(filepath=path, use_scripts=False)
        sc = bpy.context.scene
        sc.frame_set(sc.frame_end if name == "BrokenClock" else sc.frame_start)
        for o in list(sc.objects):
            if o.type in {"CAMERA", "LIGHT", "LIGHT_PROBE", "SPEAKER"} or is_backdrop(o) or o.hide_render:
                bpy.data.objects.remove(o, do_unlink=True)
        flatten_materials()
        rig = next((o for o in sc.objects if o.type == "ARMATURE" and o.animation_data and o.animation_data.action), None)
        if rig is not None:
            export_animated(name, sc, rig, out, info)
            info["ok"] = True
            report[name] = info
            continue
        head_names = set(o.name for o in sc.objects if o.parent and o.parent.name.startswith("Head"))
        head_names |= set(o.name for o in sc.objects if o.name.startswith("Head") and o.type == "MESH")
        bpy.ops.object.select_all(action="DESELECT")
        geo = [o for o in sc.objects if o.type in {"MESH", "CURVE", "FONT", "SURFACE", "META"}]
        for o in geo:
            o.hide_set(False); o.hide_viewport = False; o.select_set(True)
        bpy.context.view_layer.objects.active = geo[0]
        bpy.ops.object.make_single_user(object=True, obdata=True)
        bpy.ops.object.convert(target="MESH")
        for o in sc.objects:
            o.animation_data_clear()
        meshes = [o for o in sc.objects if o.type == "MESH" and len(o.data.polygons) > 0]
        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        head_c = head_r = None
        anchors = [o for o in meshes if o.name.startswith("Head")]
        if anchors and name != "Character":
            lo, hi = bbox(anchors[0])
            head_c = (lo + hi) / 2; head_r = max(hi - lo) * 0.62
        groups = {}
        for o in meshes:
            groups.setdefault(part_of(name, o, head_names, head_c, head_r), []).append(o)
        if set(groups) == {"Body"}:
            groups = {name: groups["Body"]}
        info["pieces"] = {}
        info["parts"] = {k: len(v) for k, v in groups.items()}
        final = []
        for part, objs in groups.items():
            bpy.ops.object.select_all(action="DESELECT")
            for o in objs:
                o.select_set(True)
            bpy.context.view_layer.objects.active = objs[0]
            if len(objs) > 1:
                bpy.ops.object.join()
            objs[0].name = part
            if objs[0].name != part:          # name was taken by a merged object
                objs[0].name = part
            final.append(objs[0].name)
        sep = []; join = []
        keep = set(final)
        for o in list(sc.objects):
            if o.type != "MESH" or len(o.data.polygons) == 0 or o.name not in keep:
                bpy.data.objects.remove(o, do_unlink=True)
        decimate(list(sc.objects), TRI_LIMIT.get(name, 30000))
        lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3); tris = 0
        for o in sc.objects:
            tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
            for c in o.bound_box:
                lo = Vector(map(min, lo, c)); hi = Vector(map(max, hi, c))
        info.update(objects=len(sc.objects), tris=tris, size_xyz=[round(v, 2) for v in (hi - lo)], min=[round(v, 2) for v in lo],
                    mats={m.name: [round(v, 2) for v in next((n.inputs["Base Color"].default_value for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), (0, 0, 0, 0))][:3]
                          for m in bpy.data.materials if m.users and m.use_nodes and m.node_tree})
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(out, name + ".fbx"), use_selection=False,
            object_types={"MESH"}, use_mesh_modifiers=True,
            apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
            bake_space_transform=True, bake_anim=False, path_mode="COPY", embed_textures=True,
            mesh_smooth_type="FACE")
        info["ok"] = True
    except Exception as e:
        import traceback
        info["ok"] = False; info["error"] = traceback.format_exc()[-600:]
    report[name] = info
with open(os.path.join(out, "..", "..", "..", "Logs", "conversion_report.json"), "w") as f:
    json.dump(report, f, indent=1)
print("DONE")
