"""Adds Fenrir's attack clips to his AssetForge model (rigged and animated by the forge as a four-legged creature,
which gives it Idle, Walk, Run, its three bites Bite, BiteLunge and BiteShake, and Death) and exports it for
AesirLineageUnity.

    blender -b <published Fenrir.blend> --python animate_fenrir.py -- <out.blend> <out.fbx>

Clips are at 30 fps, in place except the lunge, whose root travels forward for the game to take as root motion. Each
attack's strike, as a fraction of its clip, is in CLIPS; BossPrefabs puts the game's OnAttackTrigger there. The forge's
clips carry their events only in the asset.json published beside the blend, so the report gives each one's frame and
where the jaws are then. Poses and keys are as quadruped.py describes them.
"""

import json
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import quadruped as q  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
OUT_BLEND, OUT_FBX = argv[0], argv[1]

# Offsets are in hip heights, so the clips fit the model at whatever size the forge made it. +Y is backward.
CROUCH = {"thigh_*": [("X", -14)], "calf_*": [("X", 20)], "upperarm_*": [("X", 12)], "forearm_*": [("X", -18)],
          "_offset": (0, 0.04, -0.08)}

# The jaw is keyed in degrees open past shut, as the forge keys its own clips. The model rests in a snarl, its jaws the
# rig's `jaw_close` degrees apart, and the jaw carries the whole lower jaw. A key that leaves the jaw out holds the
# forge's relaxed mouth, MOUTH of that gap, so these clips meet the forge's with the mouth where theirs have it.
MOUTH = 0.35


def shudder(at, pose, amount, count=4, span=0.06):
    """Keys after `at` that shake the neck and head side to side, dying away: straining against something."""
    keys = []
    for i in range(count):
        side = amount * (1 if i % 2 == 0 else -1) * (1 - i / count)
        keys.append((at + span * (i + 1), q.merge(pose, {"neck_01": [("Z", side)], "head": [("Z", side * 0.6)]})))
    return keys


STRAIN = {"chest": [("X", 8)], "spine_03": [("X", 3)], "neck_01": [("X", 22)], "neck_02": [("X", 10)],
          "head": [("X", 12)], "jaw": [("X", 30)], "tail_*": [("X", -4)], "_offset": (0, 0.2, -0.1)}

CLIPS = {
    # name: frames, strike as a fraction of the clip (or None), keys of (time, pose[, ease]), and optionally the feet
    # held planted (all through, or {foot: [(from, to), ...]}) and whether the neck and tail trail the body.
    "Stagger": {"frames": 24, "strike": None, "plant": q.ALL_FEET, "keys": [
        (0.0, {}),
        (0.25, {"chest": [("X", -12)], "neck_01": [("X", -14), ("Z", 8)], "head": [("X", -16), ("Z", 10)],
                "jaw": [("X", 36)], "tail_*": [("X", -4)], "_offset": (0, 0.1, -0.03)}),
        (1.0, {})]},
    # A crouch, a leap forward with the forepaws reaching and the jaws wide, and a snap as it lands, LUNGE hip
    # heights further on.
    "Lunge": {"frames": 39, "strike": 0.6, "keys": [
        (0.0, {}),
        (0.28, q.merge(CROUCH, {"chest": [("X", 8)], "neck_01": [("X", 10)], "head": [("X", -10)], "tail_*": [("X", -2)],
                              "_offset": (0, 0.25, -0.1)})),
        (0.48, {"chest": [("X", -12)], "neck_01": [("X", -6)], "head": [("X", -8)], "jaw": [("X", 48)],
                "upperarm_*": [("X", -60)], "forearm_*": [("X", -10)], "thigh_*": [("X", 40)], "calf_*": [("X", 15)],
                "tail_*": [("X", 3)], "_offset": (0, "-0.55L", 0.4)}),
        (0.6, {"chest": [("X", 8)], "neck_01": [("X", 12)], "head": [("X", 16)], "jaw": [("X", 0)],
               "upperarm_*": [("X", -14)], "thigh_*": [("X", 8)], "_offset": (0, "-1L", -0.05)}),
        (0.78, q.merge(CROUCH, {"head": [("X", 8)], "jaw": [("X", 18)], "_offset": (0, "-1L", -0.06)})),
        (1.0, {"_offset": (0, "-1L", 0)})]},
    # Gleipnir flung from the collar: the head winds round to the right and down, holds, then whips across to the
    # left and up, the jaws flying open as the fetter leaves, and swings on past before coming back.
    "Lash": {"frames": 42, "strike": 0.5, "plant": q.ALL_FEET, "overlap": True, "keys": [
        (0.0, {}),
        (0.3, {"spine_03": [("Z", -6)], "chest": [("X", -4), ("Z", -14)], "neck_01": [("X", 8), ("Z", -26)],
               "neck_02": [("Z", -12)], "head": [("X", 8), ("Z", -14), ("Y", 12)], "tail_*": [("Z", 6)],
               "_offset": (0.04, 0.08, -0.04)}, "out"),
        (0.42, {"spine_03": [("Z", -7)], "chest": [("X", -5), ("Z", -16)], "neck_01": [("X", 10), ("Z", -32)],
                "neck_02": [("Z", -14)], "head": [("X", 10), ("Z", -16), ("Y", 14)], "tail_*": [("Z", 7)],
                "_offset": (0.05, 0.1, -0.05)}),
        (0.5, {"spine_03": [("Z", 6)], "chest": [("X", 2), ("Z", 14)], "neck_01": [("X", -16), ("Z", 28)],
               "neck_02": [("X", -6), ("Z", 12)], "head": [("X", -8), ("Z", 14), ("Y", -14)], "jaw": [("X", 42)],
               "tail_*": [("Z", -8)], "_offset": (-0.04, -0.12, 0)}, "in"),
        (0.62, {"spine_03": [("Z", 8)], "chest": [("X", 3), ("Z", 18)], "neck_01": [("X", -12), ("Z", 36)],
                "neck_02": [("X", -4), ("Z", 16)], "head": [("X", -4), ("Z", 18), ("Y", -16)], "jaw": [("X", 34)],
                "tail_*": [("Z", -10)], "_offset": (-0.05, -0.12, -0.02)}, "out"),
        (0.8, {"chest": [("Z", 6)], "neck_01": [("Z", 10)], "head": [("Z", 4)], "tail_*": [("Z", -3)],
               "_offset": (-0.02, -0.04, -0.01)}),
        (1.0, {})]},
    # It settles back on its haunches, the chest rising, and throws its head back until its muzzle points at the sky,
    # jaws wide; it holds the howl, the jaw trembling, then lowers its head. The pack answers at the strike.
    "Howl": {"frames": 66, "strike": 0.35, "plant": q.ALL_FEET, "overlap": True, "keys": [
        (0.0, {}),
        (0.25, {"spine_02": [("X", -4)], "spine_03": [("X", -6)], "chest": [("X", -12)], "neck_01": [("X", -38)],
                "neck_02": [("X", -20)], "head": [("X", -16)], "jaw": [("X", 34)], "tail_*": [("X", -5)],
                "_offset": (0, 0.14, -0.1)}),
        (0.35, {"spine_02": [("X", -5)], "spine_03": [("X", -7)], "chest": [("X", -14)], "neck_01": [("X", -44)],
                "neck_02": [("X", -22)], "head": [("X", -20)], "jaw": [("X", 42)], "tail_*": [("X", -6)],
                "_offset": (0, 0.16, -0.11)}),
        (0.5, {"spine_02": [("X", -5)], "spine_03": [("X", -7)], "chest": [("X", -14)], "neck_01": [("X", -45)],
               "neck_02": [("X", -22)], "head": [("X", -22)], "jaw": [("X", 37)], "tail_*": [("X", -6)],
               "_offset": (0, 0.16, -0.11)}),
        (0.62, {"spine_02": [("X", -5)], "spine_03": [("X", -7)], "chest": [("X", -14)], "neck_01": [("X", -45)],
                "neck_02": [("X", -22)], "head": [("X", -22)], "jaw": [("X", 42)], "tail_*": [("X", -6)],
                "_offset": (0, 0.16, -0.11)}),
        (0.76, {"spine_02": [("X", -4)], "spine_03": [("X", -6)], "chest": [("X", -12)], "neck_01": [("X", -40)],
                "neck_02": [("X", -20)], "head": [("X", -18)], "jaw": [("X", 36)], "tail_*": [("X", -5)],
                "_offset": (0, 0.14, -0.1)}),
        (1.0, {})]},
    # The fetter breaks: braced on all fours it hauls its head down and back against the collar, shaking with the
    # strain; then it rears onto its hind legs and slams its forepaws down at the strike, head thrown up, roaring.
    "Unbound": {"frames": 84, "strike": 0.62, "overlap": True,
                "plant": {"hind_l": [(0.0, 1.0)], "hind_r": [(0.0, 1.0)],
                          "fore_l": [(0.0, 0.46), (0.62, 1.0)], "fore_r": [(0.0, 0.46), (0.62, 1.0)]},
                "keys": [(0.0, {}), (0.14, STRAIN, "out")] + shudder(0.14, STRAIN, 7) + [
        (0.46, STRAIN),
        (0.55, {"pelvis": [("X", -26)], "chest": [("X", -6)], "neck_01": [("X", -22)], "neck_02": [("X", -8)],
                "head": [("X", -8)], "jaw": [("X", 42)], "upperarm_*": [("X", -55)], "forearm_*": [("X", 75)],
                "hand_*": [("X", 30)], "tail_*": [("X", 8)], "_offset": (0, 0.18, 0)}, "out"),
        (0.62, {"chest": [("X", 6)], "spine_03": [("X", 3)], "neck_01": [("X", -30)], "neck_02": [("X", -12)],
                "head": [("X", -18)], "jaw": [("X", 48)], "tail_*": [("X", -2)], "_offset": (0, 0.02, -0.1)}, "in"),
        (0.78, {"chest": [("X", 2)], "neck_01": [("X", -28)], "neck_02": [("X", -10)], "head": [("X", -16)],
                "jaw": [("X", 48)], "_offset": (0, 0.02, -0.05)}),
        (1.0, {})]},
}
# How far the lunge carries it, in hip heights: 5 m in game at BossPrefabs' scale of 1.5.
LUNGE = 3.3


def with_mouth(keys, close):
    """The keys with each jaw turn, given in degrees open past shut, made a turn from the rest pose's snarl, and the
    relaxed mouth where a key gives none."""
    out = []
    for t, pose, *ease in keys:
        opened = sum(d for _, d in pose["jaw"]) if "jaw" in pose else MOUTH * close
        out.append((t, {**pose, "jaw": [("X", opened - close)]}, *ease))
    return out


def forge_events(arm):
    """Each forge clip's events from its asset.json, with how far ahead of the creature's middle and how high the snout
    and chin are at each, in the model's metres."""
    with open(os.path.join(os.path.dirname(bpy.data.filepath), "asset.json"), encoding="utf-8") as f:
        clips = [c for c in json.load(f)["clips"] if c.get("events")]
    scene = bpy.context.scene
    arm.animation_data_create()
    out = {}
    for clip in clips:
        arm.animation_data.action = bpy.data.actions[clip["name"]]
        out[clip["name"]] = {}
        for event in clip["events"]:
            scene.frame_set(event["frame"])
            head, jaw = arm.pose.bones["head"], arm.pose.bones["jaw"]
            snout = head.matrix @ Vector((0, head.length, 0))
            chin = jaw.matrix @ Vector((0, jaw.length, 0))
            out[clip["name"]][event["name"]] = {
                "frame": event["frame"], "of": clip["frames"], "snout_ahead": round(-snout.y, 3),
                "snout_height": round(snout.z, 3), "chin_ahead": round(-chin.y, 3), "chin_height": round(chin.z, 3)}
    arm.animation_data.action = None
    return out


def main():
    arm, lods = q.prepare("Fenrir")
    bones = arm.data.bones
    hip = bones["pelvis"].head_local.z
    snout = bones["head"].tail_local
    close = arm.get("jaw_close", 0.0)
    report = {"hip_height": round(hip, 3), "head_height": round(bones["head"].head_local.z, 3),
              "snout_ahead": round(-snout.y, 3), "snout_height": round(snout.z, 3),
              "jaw_height": round(bones["jaw"].tail_local.z, 3), "jaw_close": close,
              "forge_clips": sorted(a.name for a in bpy.data.actions if a.name not in CLIPS),
              "forge_events": forge_events(arm)}
    for name, clip in CLIPS.items():
        report[name] = q.bake(arm, name, {**clip, "keys": with_mouth(clip["keys"], close)}, hip, LUNGE)
    report["lunge_metres"] = round(LUNGE * hip, 3)
    q.export(arm, lods, OUT_BLEND, OUT_FBX)
    print("REPORT" + json.dumps(report))


main()
