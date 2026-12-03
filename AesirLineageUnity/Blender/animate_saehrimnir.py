"""Adds Sæhrímnir's own clips to its AssetForge model (rigged and animated by the forge as a four-legged creature,
which gives it Idle, Walk, Trot, Run, Bite and Death) and exports it for AesirLineageUnity.

    blender -b <published Saehrimnir.blend> --python animate_saehrimnir.py -- <out.blend> <out.fbx>

Clips are at 30 fps, in place except the charge, whose root travels forward for the game to take as root motion. Each
attack's strike, as a fraction of its clip, is in CLIPS; BossPrefabs puts the game's OnAttackTrigger there. Poses and
keys are as quadruped.py describes them. Reborn is the forge's Death, a while lying still, and the Death played back
slowly as it gets up again: the boar of Valhalla, butchered every night and whole by morning.
"""

import json
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import quadruped as q  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_BLEND, OUT_FBX = argv[0], argv[1]

# Offsets are in hip heights, so the clips fit the model at whatever size the forge made it. +Y is backward.
CROUCH = {"thigh_*": [("X", -12)], "calf_*": [("X", 18)], "upperarm_*": [("X", 14)], "forearm_*": [("X", -20)],
          "_offset": (0, 0.04, -0.06)}

CLIPS = {
    # name: frames, strike as a fraction of the clip (or None), keys of (time, pose[, ease]), and optionally the feet
    # held planted and whether the neck and tail trail the body.
    "Stagger": {"frames": 24, "strike": None, "keys": [
        (0.0, {}),
        (0.25, {"chest": [("X", -12)], "neck_01": [("X", -10)], "head": [("X", -16)], "jaw": [("X", 18)],
                "tail_*": [("X", -4)], "_offset": (0, 0.08, 0.02)}),
        (1.0, {})]},
    # The tusks dropped low and forward, its weight on its forelegs; then the head and neck heave up and back, tossing
    # whatever the tusks caught, and it shakes its head before settling.
    "Gore": {"frames": 42, "strike": 0.55, "plant": q.ALL_FEET, "overlap": True, "keys": [
        (0.0, {}),
        (0.35, {"chest": [("X", 8)], "neck_01": [("X", 18)], "neck_02": [("X", 12)], "head": [("X", 20)],
                "jaw": [("X", 10)], "tail_*": [("X", -4)], "_offset": (0, -0.04, -0.08)}, "out"),
        (0.45, {"chest": [("X", 10)], "neck_01": [("X", 20)], "neck_02": [("X", 14)], "head": [("X", 24)],
                "jaw": [("X", 14)], "tail_*": [("X", -5)], "_offset": (0, -0.05, -0.1)}),
        (0.55, {"chest": [("X", -12)], "spine_03": [("X", -4)], "neck_01": [("X", -26)], "neck_02": [("X", -18)],
                "head": [("X", -34)], "jaw": [("X", 20)], "tail_*": [("X", 3)], "_offset": (0, -0.22, 0.1)}, "in"),
        (0.66, {"chest": [("X", -14)], "neck_01": [("X", -28), ("Z", 10)], "neck_02": [("X", -18), ("Z", 6)],
                "head": [("X", -36), ("Z", 12), ("Y", -10)], "jaw": [("X", 16)], "_offset": (0, -0.22, 0.11)}, "out"),
        (0.76, {"chest": [("X", -6)], "neck_01": [("X", -12), ("Z", -8)], "head": [("X", -14), ("Z", -10), ("Y", 8)],
                "jaw": [("X", 6)], "_offset": (0, -0.1, 0.04)}),
        (1.0, {})]},
    # A scrape of the forefeet and a drop of the head, then it hurls itself forward, tusks first, CHARGE hip heights
    # in a run of bounds, and digs in to stop.
    "Charge": {"frames": 66, "strike": 0.55, "keys": [
        (0.0, {}),
        (0.12, q.merge(CROUCH, {"upperarm_l": [("X", -30)], "forearm_l": [("X", -20)], "neck_01": [("X", 14)],
                              "head": [("X", 16)], "_offset": (0, 0.06, -0.06)})),
        (0.22, q.merge(CROUCH, {"upperarm_l": [("X", 18)], "neck_01": [("X", 16)], "head": [("X", 18)],
                              "_offset": (0, 0.1, -0.08)})),
        (0.32, {"chest": [("X", 10)], "neck_01": [("X", 18)], "head": [("X", 20)], "upperarm_*": [("X", -45)],
                "forearm_*": [("X", -20)], "thigh_*": [("X", 30)], "calf_*": [("X", 12)], "tail_*": [("X", -6)],
                "_offset": (0, "-0.2L", 0.18)}),
        (0.42, {"chest": [("X", 8)], "neck_01": [("X", 18)], "head": [("X", 22)], "upperarm_*": [("X", 30)],
                "thigh_*": [("X", -30)], "calf_*": [("X", 25)], "tail_*": [("X", -6)], "_offset": (0, "-0.45L", 0.02)}),
        (0.5, {"chest": [("X", 10)], "neck_01": [("X", 18)], "head": [("X", 22)], "upperarm_*": [("X", -45)],
               "forearm_*": [("X", -20)], "thigh_*": [("X", 30)], "calf_*": [("X", 12)], "tail_*": [("X", -6)],
               "_offset": (0, "-0.65L", 0.18)}),
        (0.6, {"chest": [("X", 6)], "neck_01": [("X", 20)], "head": [("X", 26)], "jaw": [("X", 12)],
               "upperarm_*": [("X", 30)], "thigh_*": [("X", -30)], "calf_*": [("X", 25)], "tail_*": [("X", -6)],
               "_offset": (0, "-0.88L", 0.02)}, "in"),
        (0.75, q.merge(CROUCH, {"chest": [("X", -6)], "neck_01": [("X", -6)], "upperarm_*": [("X", -20)],
                              "_offset": (0, "-1L", -0.04)}), "out"),
        (1.0, {"_offset": (0, "-1L", 0)})]},
}
# How far the charge carries it, in hip heights.
LUNGE = 6.0


def reborn(arm):
    """The forge's Death, a long still moment lying where it fell, then the Death played backward and slower as it
    heaves itself up again, sampled frame by frame into one clip so the game plays it as one move."""
    scene = bpy.context.scene
    death = bpy.data.actions["Death"]
    fall = int(death.frame_range[1])
    lie, rise = 75, int(fall * 1.6)
    frames = fall + lie + rise
    poses = []
    arm.animation_data.action = death
    if getattr(death, "slots", None):
        arm.animation_data.action_slot = death.slots[0]
    for f in range(fall + 1):
        scene.frame_set(f)
        poses.append({pb.name: (pb.rotation_euler.copy(), pb.location.copy()) for pb in arm.pose.bones})
    if "Reborn" in bpy.data.actions:
        bpy.data.actions.remove(bpy.data.actions["Reborn"])
    action = bpy.data.actions.new("Reborn")
    action.use_fake_user = True
    arm.animation_data.action = action
    for f in range(frames + 1):
        if f <= fall:
            src = poses[f]
        elif f <= fall + lie:
            src = poses[fall]
        else:
            u = (f - fall - lie) / rise
            src = poses[round(fall * (1 - u * u * (3 - 2 * u)))]
        for pb in arm.pose.bones:
            pb.rotation_euler, pb.location = src[pb.name]
            pb.keyframe_insert("rotation_euler", frame=f)
            pb.keyframe_insert("location", frame=f)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, frames
    arm.animation_data.action = None
    return {"frames": frames, "seconds": round(frames / q.FPS, 3), "lies_from": fall, "rises_from": fall + lie}


def main():
    arm, lods = q.prepare("Saehrimnir")
    hip = arm.data.bones["pelvis"].head_local.z
    report = {"hip_height": round(hip, 3), "forge_clips": sorted(a.name for a in bpy.data.actions if a.name not in CLIPS)}
    for name, clip in CLIPS.items():
        report[name] = q.bake(arm, name, clip, hip, LUNGE)
    report["charge_metres"] = round(LUNGE * hip, 3)
    report["Reborn"] = reborn(arm)
    q.export(arm, lods, OUT_BLEND, OUT_FBX)
    print("REPORT" + json.dumps(report))


main()
