"""Adds Níðhöggr's attack clips to its AssetForge model (rigged and animated by the forge as a four-legged creature,
which gives it Idle, Walk, Run, Bite, TailSwipe and Death) and exports it for AesirLineageUnity. The forge's Bite, a
half-second snap with nothing to read, is replaced by one of its own here.

    blender -b <published Nidhogg.blend> --python animate_nidhogg.py -- <out.blend> <out.fbx>

Clips are at 30 fps, in place except the lunge, whose root travels forward for the game to take as root motion. Each
attack's strike, as a fraction of its clip, is in CLIPS; BossPrefabs puts the game's OnAttackTrigger there. Poses and
keys are as quadruped.py describes them.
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
        (0.25, {"chest": [("X", -14)], "neck_01": [("X", -12)], "head": [("X", -18)], "jaw": [("X", 22)],
                "tail_*": [("X", -3)], "_offset": (0, 0.08, 0.02)}),
        (1.0, {})]},
    # A tell first: it draws its head up and back with its jaws gaping, weight on its haunches, and holds there a
    # moment. Then the neck uncoils and the body surges after it, pitching down over its forelegs (paws kept flat) as
    # the neck arches down, so the jaws slam shut at the waist of a man standing in front of it; it worries what it
    # caught side to side, still low, before drawing back up.
    "Bite": {"frames": 45, "strike": 0.5, "plant": q.ALL_FEET, "overlap": True, "keys": [
        (0.0, {}),
        (0.28, {"chest": [("X", -16)], "spine_03": [("X", -4)], "neck_01": [("X", -26)], "neck_02": [("X", -14)],
                "head": [("X", 22)], "jaw": [("X", 34)], "tail_*": [("X", -2), ("Z", 3)],
                "_offset": (0, 0.12, -0.02)}, "out"),
        (0.4, {"chest": [("X", -18)], "spine_03": [("X", -5)], "neck_01": [("X", -30)], "neck_02": [("X", -16)],
               "head": [("X", 26)], "jaw": [("X", 40)], "tail_*": [("X", -3), ("Z", 4)],
               "_offset": (0, 0.15, -0.03)}),
        (0.5, {"spine_01": [("X", 15)], "spine_02": [("X", 6)], "spine_03": [("X", 4)], "chest": [("X", 8)],
               "neck_01": [("X", 34)], "neck_02": [("X", 14)], "head": [("X", -65)], "jaw": [("X", -2)],
               "hand_*": [("X", -33)], "tail_*": [("X", 6), ("Z", -2)], "_offset": (0, -0.46, -0.05)}, "in"),
        (0.58, {"spine_01": [("X", 15)], "spine_02": [("X", 6)], "spine_03": [("X", 4)], "chest": [("X", 9)],
                "neck_01": [("X", 34), ("Z", 9)], "neck_02": [("X", 14), ("Z", 6)],
                "head": [("X", -65), ("Z", 12), ("Y", -10)], "jaw": [("X", -2)],
                "hand_*": [("X", -34)], "tail_*": [("X", 6), ("Z", -4)], "_offset": (0, -0.46, -0.06)}, "out"),
        (0.67, {"spine_01": [("X", 15)], "spine_02": [("X", 5)], "spine_03": [("X", 3)], "chest": [("X", 8)],
                "neck_01": [("X", 34), ("Z", -9)], "neck_02": [("X", 13), ("Z", -6)],
                "head": [("X", -58), ("Z", -12), ("Y", 10)], "jaw": [("X", 4)],
                "hand_*": [("X", -31)], "tail_*": [("X", 5), ("Z", 4)], "_offset": (0, -0.43, -0.06)}),
        (0.8, {"spine_01": [("X", 5)], "chest": [("X", 4)], "neck_01": [("X", 14)], "neck_02": [("X", 4)],
               "head": [("X", -24)], "jaw": [("X", 10)], "hand_*": [("X", -9)], "_offset": (0, -0.24, -0.05)}),
        (1.0, {})]},
    # The right fore claw: it rears back onto its haunches, its chest twisting away to the right, and draws the paw
    # up high and out to the side, holding it there a moment. Then it rakes the paw down and across to the left, the
    # chest turning into the blow and carrying on past it before the paw comes back to the ground.
    "Claw": {"frames": 48, "strike": 0.5, "plant": ("fore_l", "hind_l", "hind_r"), "overlap": True, "keys": [
        (0.0, {}),
        (0.3, {"spine_02": [("X", -4)], "spine_03": [("X", -5), ("Z", -6)], "chest": [("X", -12), ("Z", -12)],
               "neck_01": [("X", 6), ("Z", 8)], "head": [("X", 10), ("Z", 8)], "jaw": [("X", 14)],
               "upperarm_r": [("X", -128), ("Z", -32)], "forearm_r": [("X", -28)], "hand_r": [("X", 50)],
               "tail_*": [("X", 1), ("Z", 6)], "_offset": (0.06, 0.1, -0.01)}, "out"),
        (0.42, {"spine_02": [("X", -5)], "spine_03": [("X", -6), ("Z", -7)], "chest": [("X", -14), ("Z", -14)],
                "neck_01": [("X", 6), ("Z", 9)], "head": [("X", 10), ("Z", 9)], "jaw": [("X", 18)],
                "upperarm_r": [("X", -136), ("Z", -38)], "forearm_r": [("X", -34)], "hand_r": [("X", 56)],
                "tail_*": [("X", 1), ("Z", 7)], "_offset": (0.07, 0.12, -0.01)}),
        (0.5, {"spine_03": [("X", 2), ("Z", 7)], "chest": [("X", 6), ("Z", 18)],
               "neck_01": [("Z", -4)], "head": [("X", 10), ("Z", -4)], "jaw": [("X", 26)],
               "upperarm_r": [("X", -42), ("Z", 48)], "forearm_r": [("X", -8)], "hand_r": [("X", -30)],
               "tail_*": [("Z", -7)], "_offset": (-0.03, -0.12, -0.05)}, "in"),
        (0.62, {"spine_03": [("X", 2), ("Z", 9)], "chest": [("X", 7), ("Z", 24)],
                "neck_01": [("Z", -6)], "head": [("X", 8), ("Z", -6)], "jaw": [("X", 14)],
                "upperarm_r": [("X", -18), ("Z", 66)], "forearm_r": [("X", -14)], "hand_r": [("X", -22)],
                "tail_*": [("Z", -10)], "_offset": (-0.04, -0.13, -0.06)}, "out"),
        (0.78, {"spine_03": [("Z", 3)], "chest": [("X", 2), ("Z", 9)], "head": [("X", 4)], "jaw": [("X", 4)],
                "upperarm_r": [("X", -14), ("Z", 22)], "hand_r": [("X", -8)],
                "tail_*": [("Z", -4)], "_offset": (0, -0.05, -0.02)}),
        (1.0, {})]},
    # A crouch, a leap forward with the jaws open, and a snap as it lands, LUNGE hip heights further on.
    "Lunge": {"frames": 39, "strike": 0.6, "keys": [
        (0.0, {}),
        (0.28, q.merge(CROUCH, {"chest": [("X", 10)], "neck_01": [("X", 8)], "head": [("X", -14)], "tail_*": [("X", -2)],
                              "_offset": (0, 0.25, -0.08)})),
        (0.48, {"chest": [("X", -14)], "neck_01": [("X", -8)], "head": [("X", -12)], "jaw": [("X", 38)],
                "upperarm_*": [("X", -55)], "forearm_*": [("X", -15)], "thigh_*": [("X", 35)], "calf_*": [("X", 15)],
                "tail_*": [("X", -3)], "_offset": (0, "-0.55L", 0.35)}),
        (0.6, {"chest": [("X", 10)], "neck_01": [("X", 10)], "head": [("X", 22)], "jaw": [("X", 2)],
               "upperarm_*": [("X", -10)], "thigh_*": [("X", 8)], "_offset": (0, "-1L", -0.04)}),
        (0.78, q.merge(CROUCH, {"head": [("X", 10)], "_offset": (0, "-1L", -0.05)})),
        (1.0, {"_offset": (0, "-1L", 0)})]},
    # Reared back, then three fireballs spat in turn; the game fires the first at the strike and the others a
    # burst interval apart (see Nidhogg.cs).
    "Fireballs": {"frames": 48, "strike": 0.33, "keys": [
        (0.0, {}),
        (0.2, {"chest": [("X", -20)], "neck_01": [("X", -18)], "neck_02": [("X", -10)], "head": [("X", -15)],
               "jaw": [("X", 22)], "upperarm_*": [("X", -12)], "_offset": (0, 0.06, 0.04)}),
        (0.33, {"chest": [("X", -4)], "neck_01": [("X", 6)], "neck_02": [("X", 10)], "head": [("X", 14)], "jaw": [("X", 45)]}),
        (0.45, {"chest": [("X", -12)], "neck_01": [("X", -10)], "head": [("X", -6)], "jaw": [("X", 16)]}),
        (0.56, {"chest": [("X", -4)], "neck_01": [("X", 6), ("Z", 8)], "neck_02": [("X", 10)], "head": [("X", 14)], "jaw": [("X", 45)]}),
        (0.67, {"chest": [("X", -12)], "neck_01": [("X", -10)], "head": [("X", -6)], "jaw": [("X", 16)]}),
        (0.78, {"chest": [("X", -4)], "neck_01": [("X", 6), ("Z", -8)], "neck_02": [("X", 10)], "head": [("X", 14)], "jaw": [("X", 45)]}),
        (1.0, {})]},
}
# How far the lunge carries it, in hip heights.
LUNGE = 3.2


def main():
    arm, lods = q.prepare("Nidhogg")
    hip = arm.data.bones["pelvis"].head_local.z
    report = {"hip_height": round(hip, 3), "forge_clips": sorted(a.name for a in bpy.data.actions if a.name not in CLIPS)}
    for name, clip in CLIPS.items():
        report[name] = q.bake(arm, name, clip, hip, LUNGE)
    report["lunge_metres"] = round(LUNGE * hip, 3)
    q.export(arm, lods, OUT_BLEND, OUT_FBX)
    print("REPORT" + json.dumps(report))


main()
