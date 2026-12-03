"""Pose machinery for adding clips to the forge's four-legged creatures (animate_nidhogg.py, animate_fenrir.py,
animate_saehrimnir.py).

The forge's quadruped skeleton faces -Y with Z up, its feet at Z 0; side bones end in _l (+X) and _r. A clip is keyed
poses: each a {bone: [(axis, degrees), ...]} turn about the armature's axes as the bone's parents carry them (+X tips
a forward-pointing bone's end down, +Z turns it to the creature's left), with "_offset" moving the root in hip heights
(+Y is backward; a string "<n>L" is n lunge lengths). Planted paws are held where they stand by two-bone IK.
"""

import math

import bpy
from mathutils import Matrix, Quaternion, Vector

FPS = 30
AXES = {"X": Vector((1, 0, 0)), "Y": Vector((0, 1, 0)), "Z": Vector((0, 0, 1))}

# How a move arrives at its key: "in" gathers speed into it (a blow), "out" leaves the last key fast and settles (a
# follow-through), "smooth" eases both ends. A blow keyed "in" followed by an "out" key carries its speed through the
# contact instead of stopping dead on it.
EASE = {
    "smooth": lambda u: u * u * (3 - 2 * u),
    "in": lambda u: u ** 2.2,
    "out": lambda u: 1 - (1 - u) ** 2.2,
}

# The legs that can hold a paw where it stands while the body moves over it: upper bone, lower bone, paw.
LEGS = {
    "fore_l": ("upperarm_l", "forearm_l", "hand_l"), "fore_r": ("upperarm_r", "forearm_r", "hand_r"),
    "hind_l": ("thigh_l", "calf_l", "foot_l"), "hind_r": ("thigh_r", "calf_r", "foot_r"),
}
ALL_FEET = tuple(LEGS)

# Seconds a bone runs behind the body in a clip with overlap, so a move rolls up the neck to the head and out along
# the tail rather than the whole creature turning as one piece. Each tail bone trails the one before it.
LAG = {"neck_02": 0.01, "head": 0.02, "jaw": 0.03}
TAIL_LAG = (0.03, 0.025)


def turn(steps):
    q = Quaternion()
    for axis, deg in steps:
        q = Quaternion(AXES[axis], math.radians(deg)) @ q
    return q


def mirror(steps):
    return [(a, d if a == "X" else -d) for a, d in steps]


def expand(pose, bones):
    """`upperarm_*` means both sides, the right mirrored; `tail_*` every tail bone, each turning alike, so the turn
    grows along the tail. A tail turn is given per bone of a five-bone tail and spread over however many bones the forge
    fitted, as its own clips do, so the whole tail bends as far either way."""
    tail = [name for name in bones if name.startswith("tail_")]
    share = 5 / len(tail) if tail else 1
    out = {}
    for key, value in pose.items():
        if key.startswith("_"):
            out[key] = value
        elif key == "tail_*":
            for name in tail:
                out[name] = out.get(name, []) + [(a, d * share) for a, d in value]
        elif key.endswith("_*"):
            stem = key[:-1]
            out[stem + "l"] = out.get(stem + "l", []) + list(value)
            out[stem + "r"] = out.get(stem + "r", []) + mirror(value)
        else:
            out[key] = out.get(key, []) + list(value)
    return out


def merge(*poses):
    out = {}
    for p in poses:
        for k, v in p.items():
            out[k] = v if k.startswith("_") else out.get(k, []) + list(v)
    return out


def offset(value, hip, lunge):
    return Vector([hip * (lunge * float(v[:-1]) if isinstance(v, str) else v) for v in value])


def pose_at(keys, t, bones):
    for (t0, p0, *_), (t1, p1, *ease) in zip(keys, keys[1:]):
        if t <= t1:
            u = min(max((t - t0) / max(t1 - t0, 1e-9), 0.0), 1.0)
            return expand(p0, bones), expand(p1, bones), EASE[ease[0] if ease else "smooth"](u)
    return expand(keys[-1][1], bones), expand(keys[-1][1], bones), 0.0


def lag_of(name, tail):
    if name in tail:
        return TAIL_LAG[0] + TAIL_LAG[1] * tail.index(name)
    return LAG.get(name, 0.0)


def planted(spec, leg, t, blend=0.05):
    """How firmly the paw is held where it stands at time t: for a tuple of feet, all through; for {foot: [(from, to),
    ...]}, 1 inside one of its spans, fading over `blend` at their edges so the leg eases off the ground and back."""
    if isinstance(spec, tuple):
        return 1.0 if leg in spec else 0.0
    weight = 0.0
    for start, end in spec.get(leg, ()):
        rise = 1.0 if start <= 0 else min(max((t - start) / blend + 1, 0.0), 1.0)
        fall = 1.0 if end >= 1 else min(max((end - t) / blend + 1, 0.0), 1.0)
        weight = max(weight, min(rise, fall))
    return EASE["smooth"](weight)


def pose_matrices(arm, local, root_loc):
    """Each bone's armature-space pose matrix for these local rotations, with the root moved by root_loc."""
    mats = {}

    def visit(bone):
        basis = local[bone.name].to_matrix().to_4x4()
        if bone.parent is None:
            mats[bone.name] = bone.matrix_local @ Matrix.Translation(root_loc) @ basis
        else:
            mats[bone.name] = mats[bone.parent.name] @ bone.parent.matrix_local.inverted() @ bone.matrix_local @ basis
        for child in bone.children:
            visit(child)

    for bone in arm.data.bones:
        if bone.parent is None:
            visit(bone)
    return mats


def rest_frame(arm, mats, name):
    """The armature-space rotation a bone would have with no rotation of its own, under its parent's pose."""
    bone = arm.data.bones[name]
    return (mats[bone.parent.name] @ bone.parent.matrix_local.inverted() @ bone.matrix_local).to_quaternion()


def lift(hip, toes, heel, reach, paw):
    """Where the heel (or wrist) goes when the leg cannot reach it on the ground: up off it, the paw pivoting on its
    toes, just far enough for the leg to reach."""
    span = hip - toes
    along = (paw * paw - reach * reach + span.length_squared) / (2 * span.length)
    up = span.normalized()
    side = (heel - toes) - up * (heel - toes).dot(up)
    if paw * paw <= along * along or side.length < 1e-6:
        return toes + up * paw
    return toes + up * along + side.normalized() * math.sqrt(paw * paw - along * along)


def plant(arm, local, root_loc, leg):
    """Two-bone IK: bends the leg's upper and lower bones, in the plane they already bend in, so the paw stays where
    it stands at rest, turned as the pose had it, or with its heel lifted when the body has moved too far from it.
    Returns how far short the leg still fell."""
    upper, lower, paw = LEGS[leg]
    bones = arm.data.bones
    toes = bones[paw].tail_local.copy()
    mats = pose_matrices(arm, local, root_loc)
    paw_turn = mats[paw].to_quaternion()
    reach = (bones[upper].length + bones[lower].length) * 0.98
    target = bones[paw].head_local.copy()
    if (target - mats[upper].translation).length > reach:
        target = lift(mats[upper].translation, toes, target, reach, bones[paw].length)
        paw_turn = (paw_turn @ Vector((0, 1, 0))).rotation_difference(toes - target) @ paw_turn
    s, k = mats[upper].translation, mats[lower].translation
    e = mats[lower] @ Vector((0, bones[lower].length, 0))
    a, b = (k - s).length, (e - k).length
    to = target - s
    short = max(0.0, to.length - (a + b) * 0.999)
    d = min(max(to.length, abs(a - b) + 1e-4), (a + b) * 0.999)
    normal = (k - s).cross(e - k)
    if normal.length < 1e-6:
        normal = (bones[lower].head_local - bones[upper].head_local).cross(bones[lower].tail_local - bones[lower].head_local)
    normal.normalize()
    bend = math.acos(min(max((a * a + d * d - b * b) / (2 * a * d), -1.0), 1.0))
    knees = [s + (Quaternion(normal, sign * bend) @ to.normalized()) * a for sign in (1, -1)]
    knee = min(knees, key=lambda p: (p - k).length)
    frame = rest_frame(arm, mats, upper)
    local[upper] = frame.inverted() @ (k - s).rotation_difference(knee - s) @ frame @ local[upper]
    mats = pose_matrices(arm, local, root_loc)
    k = mats[lower].translation
    e = mats[lower] @ Vector((0, bones[lower].length, 0))
    frame = rest_frame(arm, mats, lower)
    local[lower] = frame.inverted() @ (e - k).rotation_difference(target - k) @ frame @ local[lower]
    mats = pose_matrices(arm, local, root_loc)
    local[paw] = rest_frame(arm, mats, paw).inverted() @ paw_turn
    return short


def bake(arm, name, clip, hip, lunge):
    """Keys the clip on the armature as an action of its own and reports how far the snout reaches and how far any
    planted paw fell short."""
    frames, keys = clip["frames"], clip["keys"]
    if name in bpy.data.actions:
        bpy.data.actions.remove(bpy.data.actions[name])
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    arm.animation_data_create()
    arm.animation_data.action = action
    bones = [b.name for b in arm.data.bones]
    tail = [n for n in bones if n.startswith("tail_")]
    seconds = frames / FPS
    root = next(pb for pb in arm.pose.bones if pb.parent is None)
    spec = clip.get("plant", ())
    legs = [leg for leg in LEGS if planted(spec, leg, 0.0) > 0 or (isinstance(spec, dict) and leg in spec)]
    last = {}
    short = {leg: 0.0 for leg in legs}
    head_reach = []
    lowest_paw = []
    for f in range(frames + 1):
        t = f / frames
        sampled = {}
        local = {}
        for pb in arm.pose.bones:
            # The lag fades in and out with the clip, so it still starts and ends on the rest pose.
            lag = lag_of(pb.name, tail) / seconds if clip.get("overlap") else 0.0
            tb = t - lag * math.sin(math.pi * t)
            if tb not in sampled:
                sampled[tb] = pose_at(keys, tb, bones)
            p0, p1, s = sampled[tb]
            q0, q1 = turn(p0.get(pb.name, [])), turn(p1.get(pb.name, []))
            rest = pb.bone.matrix_local.to_quaternion()
            local[pb.name] = rest.inverted() @ q0.slerp(q1, s) @ rest
        p0, p1, s = sampled[t] if t in sampled else pose_at(keys, t, bones)
        o0, o1 = offset(p0.get("_offset", (0, 0, 0)), hip, lunge), offset(p1.get("_offset", (0, 0, 0)), hip, lunge)
        root_loc = root.bone.matrix_local.to_3x3().inverted() @ o0.lerp(o1, s)
        for leg in legs:
            weight = planted(spec, leg, t)
            if weight <= 0:
                continue
            free = {n: local[n].copy() for n in LEGS[leg]}
            fell = plant(arm, local, root_loc, leg)
            if weight >= 1:
                short[leg] = max(short[leg], fell)
                continue
            for n in LEGS[leg]:
                local[n] = free[n].slerp(local[n], weight)
        mats = pose_matrices(arm, local, root_loc)
        snout = mats["head"] @ Vector((0, arm.data.bones["head"].length, 0))
        head_reach.append(-snout.y)
        lowest_paw.append(min((mats[LEGS[leg][2]] @ Vector((0, arm.data.bones[LEGS[leg][2]].length, 0))).z for leg in LEGS))
        for pb in arm.pose.bones:
            # Each bone is keyed in its own rotation mode: the forge's turn by Euler angles, and a bone switched to
            # quaternions would no longer play the forge's own clips.
            if pb.rotation_mode == "QUATERNION":
                pb.rotation_quaternion = local[pb.name]
                pb.keyframe_insert("rotation_quaternion", frame=f)
            else:
                euler = local[pb.name].to_euler(pb.rotation_mode, last[pb.name]) if pb.name in last else local[pb.name].to_euler(pb.rotation_mode)
                last[pb.name] = euler
                pb.rotation_euler = euler
                pb.keyframe_insert("rotation_euler", frame=f)
            pb.location = root_loc if pb == root else (0, 0, 0)
            pb.keyframe_insert("location", frame=f)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, frames
    arm.animation_data.action = None
    furthest = max(range(len(head_reach)), key=lambda i: head_reach[i])
    strike = round(clip["strike"] * frames) if clip["strike"] is not None else 0
    return {
        "frames": frames, "seconds": round(seconds, 3), "strike": clip["strike"],
        "snout_reach": round(head_reach[furthest] - head_reach[0], 3), "snout_reach_frame": furthest,
        "snout_reach_at_strike": round(head_reach[strike] - head_reach[0], 3),
        "snout_ahead_at_strike": round(head_reach[strike], 3),
        "lowest_paw": round(min(lowest_paw), 3),
        "feet_short": {leg: round(v, 3) for leg, v in short.items()},
    }


def prepare(name):
    """The published scene down to the armature, renamed `name` (BossModelImport finds the root bone by it), and its
    LOD meshes."""
    scene = bpy.context.scene
    scene.render.fps = FPS
    arm = next(o for o in scene.objects if o.type == "ARMATURE")
    arm.name = name
    lods = sorted([o for o in scene.objects if o.type == "MESH" and "_LOD" in o.name], key=lambda o: o.name)
    for o in list(scene.objects):
        if o not in lods and o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    return arm, lods


def export(arm, lods, out_blend, out_fbx):
    """Saves the .blend and exports the FBX with every action, back on the rest pose."""
    for pb in arm.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
    for o in lods:
        o.hide_render = False
    bpy.ops.wm.save_as_mainfile(filepath=out_blend)
    for o in bpy.context.scene.objects:
        o.select_set(o in lods or o == arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out_fbx, use_selection=True, object_types={"MESH", "ARMATURE"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
        use_mesh_modifiers=False, add_leaf_bones=False, use_armature_deform_only=True,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.0, path_mode="STRIP", embed_textures=False)
