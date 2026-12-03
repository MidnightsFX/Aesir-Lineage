"""Adds Jörmungandr's own clips to its AssetForge model (rigged and animated by the forge as a serpent, which gives it
Idle, Slither, Lunge, Coil, Coiled, Uncoil, Constrict and Death) and exports it for AesirLineageUnity.

    blender -b <published Jormungandr.blend> --python animate_jormungandr.py -- <spit .blend> <out.blend> <out.fbx>

Spit is the forge's Lunge made again with the front raised higher and the strike held high (its animate v006:
frames 45, anticipate_at 0.45, strike_at 0.6, recover_at 0.85, reach 0.4, coil 70, raise 4.5, strike_height 3.5,
jaw 60), taken from that version's animated.blend. TailSlam and Stagger are posed here on Idle's first frame.

The forge's serpent chain runs from the neck (spine_01) to the tail tip, each bone rolled with its local Z up and X
across the body, so a turn about a bone's X lifts everything behind it and a turn about its Z swings it sideways.
Clips are at 30 fps; each attack's strike, as a fraction of its clip, is in STRIKES, which BossPrefabs puts the
game's OnAttackTrigger at.
"""

import json
import math
import sys

import bpy
from mathutils import Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
SPIT_BLEND, OUT_BLEND, OUT_FBX = argv[0], argv[1], argv[2]
FPS = 30

STRIKES = {"Lunge": 13 / 24, "Spit": 0.6, "TailSlam": 0.6}


def ease(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def keyed(keys, t):
    """The value at `t` of (time, value) keys, eased between them."""
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t <= t1:
            return v0 + (v1 - v0) * ease((t - t0) / max(t1 - t0, 1e-9))
    return keys[-1][1]


def chain(arm):
    return sorted((b.name for b in arm.data.bones if b.name.startswith("spine_")), key=lambda n: int(n.split("_")[1]))


def base_pose(arm):
    """Each bone's rotation and location on Idle's first frame, which the hand-posed clips start and end on."""
    idle = bpy.data.actions["Idle"]
    arm.animation_data_create()
    arm.animation_data.action = idle
    if getattr(idle, "slots", None):
        arm.animation_data.action_slot = idle.slots[0]
    bpy.context.scene.frame_set(0)
    pose = {pb.name: (pb.rotation_euler.to_quaternion(), pb.location.copy()) for pb in arm.pose.bones}
    arm.animation_data.action = None
    return pose


def bake(arm, name, frames, turns, base):
    """A clip of `frames` frames: each bone at its base pose turned by `turns(t)`, a {bone: (pitch, yaw)} in degrees
    about its own X and Z."""
    if name in bpy.data.actions:
        bpy.data.actions.remove(bpy.data.actions[name])
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    arm.animation_data.action = action
    last = {}
    for f in range(frames + 1):
        extra = turns(f / frames)
        for pb in arm.pose.bones:
            rot, loc = base[pb.name]
            pitch, yaw = extra.get(pb.name, (0.0, 0.0))
            q = rot @ Quaternion((0, 0, 1), math.radians(yaw)) @ Quaternion((1, 0, 0), math.radians(pitch))
            euler = q.to_euler("XYZ", last[pb.name]) if pb.name in last else q.to_euler("XYZ")
            last[pb.name] = euler
            pb.rotation_euler = euler
            pb.keyframe_insert("rotation_euler", frame=f)
            pb.location = loc
            pb.keyframe_insert("location", frame=f)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, frames
    arm.animation_data.action = None


def tail_slam(spine):
    """The last third of the tail rears up and back to one side, then slams down sweeping across to the other and
    settles. The lift is spread over the bones where the tail begins, so it curves up rather than hinging."""
    n = len(spine)
    lift = spine[round(0.62 * n):round(0.82 * n)]
    swing = spine[round(0.55 * n):round(0.75 * n)]
    # It lands flat on the ground at the strike; any downward turn there would sink the tail into it.
    pitch = [(0, 0), (0.45, 12.0), (0.55, 5.0), (0.6, 0.0), (0.72, 0.8), (1, 0)]
    yaw = [(0, 0), (0.45, 4.0), (0.55, 0.0), (0.6, -4.0), (0.72, -3.0), (1, 0)]

    def turns(t):
        out = {b: (0.0, keyed(yaw, t)) for b in swing}
        for b in lift:
            out[b] = (keyed(pitch, t), out.get(b, (0.0, 0.0))[1])
        return out
    return turns


def stagger(spine):
    """Struck: the head rears back with the jaw falling open, and a shudder runs down the body, each bend undone by
    the next bone's, so the body trembles in place rather than swinging."""
    rear = [(0, 0), (0.2, 22.0), (0.55, 8.0), (1, 0)]
    jaw = [(0, 0), (0.2, -18.0), (0.6, -6.0), (1, 0)]
    fade = [(0, 0), (0.15, 1.0), (0.7, 0.4), (1, 0)]

    def turns(t):
        out = {"head": (keyed(rear, t), 0.0), "jaw": (keyed(jaw, t), 0.0)}
        amp = 3.0 * keyed(fade, t)
        for i, b in enumerate(spine[1:24]):
            out[b] = (0.0, amp * math.sin(2 * math.pi * (3 * t - i / 6.0)) * (1 if i % 2 == 0 else -1))
        return out
    return turns


def main():
    scene = bpy.context.scene
    scene.render.fps = FPS
    arm = next(o for o in scene.objects if o.type == "ARMATURE")
    # BossModelImport finds the root bone by this name.
    arm.name = "Jormungandr"
    lods = sorted([o for o in scene.objects if o.type == "MESH" and "_LOD" in o.name], key=lambda o: o.name)
    for o in list(scene.objects):
        if o not in lods and o != arm:
            bpy.data.objects.remove(o, do_unlink=True)

    with bpy.data.libraries.load(SPIT_BLEND, link=False) as (src, dst):
        dst.actions = ["Lunge"]
    spit = dst.actions[0]
    if "Spit" in bpy.data.actions:
        bpy.data.actions.remove(bpy.data.actions["Spit"])
    spit.name = "Spit"
    spit.use_fake_user = True

    spine = chain(arm)
    base = base_pose(arm)
    bake(arm, "TailSlam", 40, tail_slam(spine), base)
    bake(arm, "Stagger", 18, stagger(spine), base)

    for pb in arm.pose.bones:
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
    for o in lods:
        o.hide_render = False
    report = {"bones": len(spine), "clips": sorted(a.name for a in bpy.data.actions),
              "frames": {a.name: int(a.frame_range[1]) for a in bpy.data.actions}, "strikes": STRIKES}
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
