"""Adds Fjalarr's own clips to its AssetForge model (rigged and animated by the forge as a bird, which gives it Idle,
Walk, Fly, Attack and Death) and exports it for AesirLineageUnity.

    blender -b <published Fjalarr.blend> --python animate_fjalarr.py -- <out.blend> <out.fbx>

The forge's bird skeleton faces -Y with Z up, its toes at Z 0; side bones carry _l (+X) or _r. Its rest pose holds the
wings spread high, as the concept drew them, and its clips fold them; so these clips start from a forge pose (Idle's
first frame, or Walk's frame by frame for Run) and open the wings toward the rest pose (`_spread`) or into the forge's
wingbeat (`_flap`, Fly's frame at the same time). Clips are at 30 fps, in place except the leap, whose root travels
forward for the game to take as root motion. Each attack's strike, as a fraction of its clip, is in CLIPS; BossPrefabs
puts the game's OnAttackTrigger there.
"""

import json
import math
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_BLEND, OUT_FBX = argv[0], argv[1]
FPS = 30
AXES = {"X": Vector((1, 0, 0)), "Y": Vector((0, 1, 0)), "Z": Vector((0, 0, 1))}
WINGS = ("wing_l_01", "wing_l_02", "wing_l_03", "wing_l_04", "wing_r_01", "wing_r_02", "wing_r_03", "wing_r_04")
SIDES = ("l", "r")


def turn(steps):
    q = Quaternion()
    for axis, deg in steps:
        q = Quaternion(AXES[axis], math.radians(deg)) @ q
    return q


def mirror(steps):
    return [(a, d if a == "X" else -d) for a, d in steps]


def expand(pose, bones):
    """A `*` in a bone's name means both sides, the right mirrored; `tail_*` every tail bone, each turning alike, a
    turn given per bone of a five-bone tail spread over however many bones the forge fitted. Turns are about the
    armature's axes as the bone's parents carry them: +X pitches a bone's end forward and down, +Z turns a
    forward-pointing end to the bird's left (+X), +Y rolls the left wing down."""
    tail = [name for name in bones if name.startswith("tail_")]
    share = 5 / len(tail) if tail else 1
    out = {}
    for key, value in pose.items():
        if key.startswith("_"):
            out[key] = value
        elif key == "tail_*":
            for name in tail:
                out[name] = out.get(name, []) + [(a, d * share) for a, d in value]
        elif "*" in key:
            out[key.replace("*", "l")] = out.get(key.replace("*", "l"), []) + list(value)
            out[key.replace("*", "r")] = out.get(key.replace("*", "r"), []) + mirror(value)
        else:
            out[key] = out.get(key, []) + list(value)
    return out


def merge(*poses):
    out = {}
    for p in poses:
        for k, v in p.items():
            out[k] = v if k.startswith("_") else out.get(k, []) + list(v)
    return out


# How a move arrives at its key: "in" gathers speed into it (a blow), "out" leaves the last key fast and settles (a
# follow-through), "smooth" eases both ends.
EASE = {
    "smooth": lambda u: u * u * (3 - 2 * u),
    "in": lambda u: u ** 2.2,
    "out": lambda u: 1 - (1 - u) ** 2.2,
}

# Offsets are in hip heights, so the clips fit the model at whatever size the forge made it; "L" marks a share of the
# leap's travel. +Y is backward.
CROUCH = {"thigh_*": [("X", -10)], "_offset": (0, 0.02, -0.1)}
# The crow drawn up to its full height: chest out, neck stretched up, beak to the sky.
TALL = {"pelvis": [("X", -12)], "spine_02": [("X", -6)], "chest": [("X", -6)], "neck_01": [("X", 24)],
        "neck_02": [("X", 10)], "neck_03": [("X", -4)], "head": [("X", -48)], "tail_*": [("X", 5)],
        "_offset": (0, 0.02, 0.06)}

CLIPS = {
    # name: frames, strike as a fraction of the clip (or None), the forge pose it starts from, keys of
    # (time, pose[, ease]), and the feet held planted (`_plant` fades the hold out and in).
    "Stagger": {"frames": 20, "strike": None, "base": "fold", "plant": SIDES, "keys": [
        (0.0, {}),
        (0.25, {"pelvis": [("X", -12)], "neck_01": [("X", -18)], "neck_02": [("X", -10)], "head": [("X", -22)],
                "jaw": [("X", 18)], "tail_*": [("X", 5)], "_spread": 0.35, "_offset": (0, 0.09, 0)}),
        (1.0, {})]},
    # It beats its wings, draws itself up onto its toes with its chest out, and crows with its beak wide and its wings
    # half open, the crow that wakes the giants; the blow is the crow itself.
    "Crow": {"frames": 96, "strike": 0.42, "base": "fold", "plant": SIDES, "keys": [
        (0.0, {}),
        (0.08, {"pelvis": [("X", 6)], "neck_01": [("X", 10)], "head": [("X", 6)], "_spread": 0.3,
                "_offset": (0, 0, -0.04)}),
        (0.14, {"pelvis": [("X", -6)], "_spread": 0.6, "_flap": 1.0, "_offset": (0, 0.01, 0.01)}),
        (0.28, {"pelvis": [("X", -10)], "_spread": 0.6, "_flap": 1.0, "_offset": (0, 0.01, 0.03)}),
        (0.36, merge(TALL, {"_spread": 0.55})),
        (0.42, merge(TALL, {"head": [("X", -8)], "jaw": [("X", 35)], "_spread": 0.6}), "in"),
        (0.55, merge(TALL, {"head": [("X", -6), ("Z", 7)], "jaw": [("X", 35)], "_spread": 0.6})),
        (0.66, merge(TALL, {"head": [("X", -4), ("Z", -7)], "jaw": [("X", 30)], "_spread": 0.6})),
        (0.76, merge(TALL, {"jaw": [("X", 12)], "_spread": 0.5})),
        (0.9, {"_spread": 0.1}),
        (1.0, {})]},
    # Wings thrown up and back, then a great forward stroke that hurls whoever stands before it off its feet.
    "Buffet": {"frames": 48, "strike": 0.55, "base": "fold", "plant": SIDES, "keys": [
        (0.0, {}),
        (0.2, {"pelvis": [("X", -8)], "neck_01": [("X", -8)], "head": [("X", -8)], "_spread": 0.9,
               "_offset": (0, 0.03, 0.01)}),
        (0.42, {"pelvis": [("X", -14)], "chest": [("X", -6)], "neck_01": [("X", -10)], "head": [("X", -8)],
                "jaw": [("X", 16)], "wing_*_01": [("Y", -25), ("Z", 35)], "wing_*_02": [("Z", 15)], "_spread": 1.0,
                "_offset": (0, 0.06, 0.02)}),
        (0.55, {"pelvis": [("X", 10)], "neck_01": [("X", 16)], "head": [("X", 8)], "jaw": [("X", 10)],
                "wing_*_01": [("Y", 35), ("Z", -55)], "wing_*_02": [("Y", 15), ("Z", -20)], "_spread": 1.0,
                "_offset": (0, -0.06, -0.03)}, "in"),
        (0.66, {"pelvis": [("X", 12)], "neck_01": [("X", 14)], "head": [("X", 6)],
                "wing_*_01": [("Y", 40), ("Z", -60)], "wing_*_02": [("Y", 15), ("Z", -25)], "_spread": 0.9,
                "_offset": (0, -0.07, -0.04)}, "out"),
        (0.85, {"_spread": 0.3}),
        (1.0, {})]},
    # A crouch, then a flapping leap of LEAP hip heights that thrusts its spurs forward at whoever it springs at, its
    # beak stabbing down as it lands.
    "Leap": {"frames": 54, "strike": 0.48, "base": "fold", "plant": SIDES, "keys": [
        (0.0, {}),
        (0.18, merge(CROUCH, {"pelvis": [("X", 12)], "neck_01": [("X", 14)], "head": [("X", 8)], "tail_*": [("X", 4)],
                              "_spread": 0.35})),
        (0.27, {"pelvis": [("X", -4)], "_spread": 0.7, "_flap": 1.0, "_offset": (0, 0, 0.12)}),
        (0.34, {"pelvis": [("X", -10)], "thigh_*": [("X", -20)], "calf_*": [("X", 30)], "foot_*": [("X", -50)],
                "_spread": 0.7, "_flap": 1.0, "_plant": 0.0, "_offset": (0, "-0.25L", 0.42)}),
        (0.48, {"pelvis": [("X", -15)], "thigh_*": [("X", -35)], "toe_*": [("X", 20)], "neck_01": [("X", 18)],
                "head": [("X", 22)], "jaw": [("X", 14)], "_spread": 0.8, "_flap": 1.0, "_plant": 0.0,
                "_offset": (0, "-0.7L", 0.38)}, "in"),
        (0.58, {"pelvis": [("X", 6)], "thigh_*": [("X", -15)], "neck_01": [("X", 22)], "head": [("X", 26)],
                "jaw": [("X", 10)], "_spread": 0.6, "_flap": 0.6, "_plant": 0.0, "_offset": (0, "-1L", 0.12)}, "out"),
        (0.66, merge(CROUCH, {"pelvis": [("X", 12)], "neck_01": [("X", 12)], "head": [("X", 10)], "_spread": 0.4,
                              "_offset": (0, "-1L", -0.08)})),
        (0.85, {"_spread": 0.1, "_offset": (0, "-1L", 0)}),
        (1.0, {"_offset": (0, "-1L", 0)})]},
    # The forge's walk, leaning into it with the neck stretched out and the wings held half open, beating for balance.
    "Run": {"frames": 28, "strike": None, "base": "walk", "keys": [
        (0.0, {"spine_02": [("X", 6)], "chest": [("X", 6)], "neck_01": [("X", 22)], "neck_02": [("X", 6)],
               "head": [("X", -20)], "tail_*": [("X", -2)], "_spread": 0.35, "_flap": 0.35}),
        (1.0, {"spine_02": [("X", 6)], "chest": [("X", 6)], "neck_01": [("X", 22)], "neck_02": [("X", 6)],
               "head": [("X", -20)], "tail_*": [("X", -2)], "_spread": 0.35, "_flap": 0.35})]},
}
# How far the leap carries it, in hip heights.
LEAP = 3.0


def offset(value, hip):
    return Vector([hip * (LEAP * float(v[:-1]) if isinstance(v, str) else v) for v in value])


def pose_at(keys, t, bones):
    for (t0, p0, *_), (t1, p1, *ease) in zip(keys, keys[1:]):
        if t <= t1:
            u = min(max((t - t0) / max(t1 - t0, 1e-9), 0.0), 1.0)
            return expand(p0, bones), expand(p1, bones), EASE[ease[0] if ease else "smooth"](u)
    return expand(keys[-1][1], bones), expand(keys[-1][1], bones), 0.0


def scalar(p0, p1, s, key, default):
    return p0.get(key, default) * (1 - s) + p1.get(key, default) * s


def pose_matrices(arm, local, locs):
    """Each bone's armature-space pose matrix for these local rotations and locations."""
    mats = {}

    def visit(bone):
        basis = Matrix.Translation(locs[bone.name]) @ local[bone.name].to_matrix().to_4x4()
        if bone.parent is None:
            mats[bone.name] = bone.matrix_local @ basis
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


def sample(arm, action, frame):
    """The forge clip's local rotation and location of every bone at a frame."""
    scene = bpy.context.scene
    arm.animation_data.action = action
    if getattr(action, "slots", None):
        arm.animation_data.action_slot = action.slots[0]
    scene.frame_set(frame)
    return {pb.name: (pb.rotation_euler.to_quaternion(), pb.location.copy()) for pb in arm.pose.bones}


def lift(knee, tip, ball, reach, toe):
    """Where the ball of the foot goes when the leg cannot reach it on the ground: up off it, the toe pivoting on its
    tip, just far enough for the leg to reach."""
    span = knee - tip
    along = (toe * toe - reach * reach + span.length_squared) / (2 * span.length)
    up = span.normalized()
    side = (ball - tip) - up * (ball - tip).dot(up)
    if toe * toe <= along * along or side.length < 1e-6:
        return tip + up * toe
    return tip + up * along + side.normalized() * math.sqrt(toe * toe - along * along)


def plant(arm, local, locs, side, stand):
    """Two-bone IK on the shank: bends the calf and foot, in the plane they already bend in, so the ball of the foot
    stays where it stands and the toe lies as it did, or rises onto its tip when the body is too high for the leg.
    The hidden thigh keeps its pose. Returns how far short the leg still fell."""
    upper, lower, toe = f"calf_{side}", f"foot_{side}", f"toe_{side}"
    bones = arm.data.bones
    ball, tip, toe_turn = stand
    mats = pose_matrices(arm, local, locs)
    reach = (bones[upper].length + bones[lower].length) * 0.98
    target = ball.copy()
    if (target - mats[upper].translation).length > reach:
        target = lift(mats[upper].translation, tip, target, reach, bones[toe].length)
        toe_turn = (toe_turn @ Vector((0, 1, 0))).rotation_difference(tip - target) @ toe_turn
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
    mats = pose_matrices(arm, local, locs)
    k = mats[lower].translation
    e = mats[lower] @ Vector((0, bones[lower].length, 0))
    frame = rest_frame(arm, mats, lower)
    local[lower] = frame.inverted() @ (e - k).rotation_difference(target - k) @ frame @ local[lower]
    mats = pose_matrices(arm, local, locs)
    local[toe] = rest_frame(arm, mats, toe).inverted() @ toe_turn
    return short


def bake(arm, name, clip, hip, forge):
    frames, keys = clip["frames"], clip["keys"]
    if name in bpy.data.actions:
        bpy.data.actions.remove(bpy.data.actions[name])
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    arm.animation_data_create()
    arm.animation_data.action = action
    bones = [b.name for b in arm.data.bones]
    root = next(pb for pb in arm.pose.bones if pb.parent is None)
    fold, fly, walk = forge["fold"], forge["fly"], forge["walk"]
    stands = forge["stands"]
    last = {}
    short = {side: 0.0 for side in clip.get("plant", ())}
    track = {"beak": [], "toe": [], "wingtip": [], "root": []}
    for f in range(frames + 1):
        t = f / frames
        p0, p1, s = pose_at(keys, t, bones)
        base = walk[f % (len(walk) - 1)] if clip["base"] == "walk" else fold
        flap_pose = fly[f % (len(fly) - 1)]
        spread = scalar(p0, p1, s, "_spread", 0.0)
        flap = scalar(p0, p1, s, "_flap", 0.0)
        held = scalar(p0, p1, s, "_plant", 1.0) if clip.get("plant") else 0.0
        local, locs = {}, {}
        for pb in arm.pose.bones:
            q, loc = base[pb.name]
            if pb.name in WINGS:
                q = q.slerp(Quaternion(), spread)
                if flap > 0:
                    q = q.slerp(flap_pose[pb.name][0], flap)
            rest = pb.bone.matrix_local.to_quaternion()
            extra = turn(p0.get(pb.name, [])).slerp(turn(p1.get(pb.name, [])), s)
            local[pb.name] = rest.inverted() @ extra @ rest @ q
            locs[pb.name] = loc.copy()
        o = offset(p0.get("_offset", (0, 0, 0)), hip).lerp(offset(p1.get("_offset", (0, 0, 0)), hip), s)
        locs[root.name] = locs[root.name] + root.bone.matrix_local.to_3x3().inverted() @ o
        if held > 0:
            posed = dict(local)
            travel = Vector((o.x, o.y, 0))
            for side in clip["plant"]:
                ball, tip, toe_turn = stands[side]
                short[side] = max(short[side], plant(arm, local, locs, side, (ball + travel, tip + travel, toe_turn)) * held)
            for side in clip["plant"]:
                for bone in (f"calf_{side}", f"foot_{side}", f"toe_{side}"):
                    local[bone] = posed[bone].slerp(local[bone], held)
        mats = pose_matrices(arm, local, locs)
        track["beak"].append(mats["head"] @ Vector((0, arm.data.bones["head"].length, 0)))
        track["toe"].append(max((mats[f"toe_{x}"] @ Vector((0, arm.data.bones[f"toe_{x}"].length, 0)) for x in SIDES), key=lambda v: -v.y))
        track["wingtip"].append(mats["wing_l_04"] @ Vector((0, arm.data.bones["wing_l_04"].length, 0)))
        track["root"].append(o.copy())
        for pb in arm.pose.bones:
            # Each bone is keyed in its own rotation mode, as the forge keys it, so its own clips still play.
            euler = local[pb.name].to_euler(pb.rotation_mode, last[pb.name]) if pb.name in last else local[pb.name].to_euler(pb.rotation_mode)
            last[pb.name] = euler
            pb.rotation_euler = euler
            pb.keyframe_insert("rotation_euler", frame=f)
            pb.location = locs[pb.name]
            pb.keyframe_insert("location", frame=f)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, frames
    arm.animation_data.action = None
    strike = round(clip["strike"] * frames) if clip["strike"] is not None else 0

    def at(series, i):
        v = series[i]
        return {"forward": round(-v.y, 3), "side": round(v.x, 3), "height": round(v.z, 3)}

    return {
        "frames": frames, "seconds": round(frames / FPS, 3), "strike": clip["strike"],
        "beak_at_strike": at(track["beak"], strike), "toe_at_strike": at(track["toe"], strike),
        "wingtip_at_strike": at(track["wingtip"], strike), "root_at_end": at(track["root"], frames),
        "lowest_toe": round(min(v.z for v in track["toe"]), 3),
        "feet_short": {side: round(v, 3) for side, v in short.items()},
    }


def forge_poses(arm):
    """The forge poses the clips start from: Idle's first frame (wings folded), every frame of Walk and of Fly, and
    where each foot stands in Idle (ball, toe tip and the toe's turn, in armature space)."""
    actions = bpy.data.actions
    fold = sample(arm, actions["Idle"], 0)
    walk = [sample(arm, actions["Walk"], f) for f in range(int(actions["Walk"].frame_range[1]) + 1)]
    fly = [sample(arm, actions["Fly"], f) for f in range(int(actions["Fly"].frame_range[1]) + 1)]
    local = {n: q for n, (q, _) in fold.items()}
    locs = {n: loc for n, (_, loc) in fold.items()}
    mats = pose_matrices(arm, local, locs)
    stands = {}
    for side in SIDES:
        toe = f"toe_{side}"
        stands[side] = (mats[toe].translation.copy(), mats[toe] @ Vector((0, arm.data.bones[toe].length, 0)), mats[toe].to_quaternion())
    arm.animation_data.action = None
    return {"fold": fold, "walk": walk, "fly": fly, "stands": stands}


def main():
    scene = bpy.context.scene
    scene.render.fps = FPS
    arm = next(o for o in scene.objects if o.type == "ARMATURE")
    # BossModelImport finds the root bone by this name.
    arm.name = "Fjalarr"
    lods = sorted([o for o in scene.objects if o.type == "MESH" and "_LOD" in o.name], key=lambda o: o.name)
    for o in list(scene.objects):
        if o not in lods and o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.animation_data_create()
    hip = arm.data.bones["pelvis"].head_local.z
    forge = forge_poses(arm)
    report = {"hip_height": round(hip, 3), "forge_clips": sorted(a.name for a in bpy.data.actions if a.name not in CLIPS)}
    for name, clip in CLIPS.items():
        report[name] = bake(arm, name, clip, hip, forge)
    report["leap_metres"] = round(LEAP * hip, 3)
    for pb in arm.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
    for o in lods:
        o.hide_render = False
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    for o in scene.objects:
        o.select_set(o in lods or o == arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX, use_selection=True, object_types={"MESH", "ARMATURE"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
        use_mesh_modifiers=False, add_leaf_bones=False, use_armature_deform_only=True,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.0, path_mode="STRIP", embed_textures=False)
    print("REPORT" + json.dumps(report))


main()
