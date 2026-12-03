"""Rigs and animates Hraesvelgr's AssetForge model (a static prop, since AssetForge rigs no fliers) and exports it
for AesirLineageUnity.

    blender -b <AssetForge work>/hraesvelgr/04_paint/v001/painted.blend --python rig_hraesvelgr.py -- <out.blend> <out.fbx> [bones.json]

The model faces -Y with Z up, its feet at Z 0: a gargoyle-like bat hanging upright with its wings raised in a V, a
pair of clawed arms in front, legs with backward knees and a spiked tail. Bones were placed from plots of the mesh.
The forge made the tail a short stub; it is drawn out here (see lengthen_tail). Clips are in place (the root never
travels), at 30 fps; each attack's strike frame is listed in CLIPS for the Unity side to put the game's
OnAttackTrigger event on. It fights both in the air and landed, so there are clips for each, and for landing and
taking off between them.
"""

import json
import math
import sys

import bpy
from mathutils import Quaternion, Vector

NAME = "Hraesvelgr"
FPS = 30

# name: (head, tail, parent). L is the creature's left, +X.
CENTRE = {
    "Root": ((0, 0, 0), (0, 0, 0.1), None),
    "Hips": ((0, 0.01, 0.29), (0, 0.0, 0.40), "Root"),
    "Spine": ((0, 0.0, 0.40), (0, -0.03, 0.50), "Hips"),
    "Chest": ((0, -0.03, 0.50), (0, -0.07, 0.58), "Spine"),
    "Neck": ((0, -0.07, 0.58), (0, -0.12, 0.61), "Chest"),
    "Head": ((0, -0.12, 0.61), (0, -0.27, 0.55), "Neck"),
    "Jaw": ((0, -0.12, 0.55), (0, -0.24, 0.48), "Head"),
    "Tail1": ((0, 0.04, 0.36), (0, 0.15, 0.30), "Hips"),
    "Tail2": ((0, 0.15, 0.30), (0, 0.27, 0.20), "Tail1"),
}
SIDE = {
    "UpperArm": ((0.12, -0.04, 0.47), (0.16, -0.06, 0.36), "Chest"),
    "Forearm": ((0.16, -0.06, 0.36), (0.17, -0.07, 0.26), "UpperArm"),
    "Hand": ((0.17, -0.07, 0.26), (0.16, -0.08, 0.19), "Forearm"),
    "Thigh": ((0.07, -0.02, 0.28), (0.09, 0.07, 0.18), "Hips"),
    "Shin": ((0.09, 0.07, 0.18), (0.10, 0.0, 0.05), "Thigh"),
    "Foot": ((0.10, 0.0, 0.05), (0.10, 0.07, 0.01), "Shin"),
    "Wing1": ((0.10, 0.03, 0.62), (0.20, -0.08, 0.76), "Chest"),
    "Wing2": ((0.20, -0.08, 0.76), (0.32, -0.15, 0.87), "Wing1"),
    "Finger1": ((0.32, -0.15, 0.87), (0.52, -0.11, 0.89), "Wing2"),
    "Finger1b": ((0.52, -0.11, 0.89), (0.70, -0.08, 0.86), "Finger1"),
    "Finger2": ((0.32, -0.15, 0.87), (0.46, -0.05, 0.80), "Wing2"),
    "Finger2b": ((0.46, -0.05, 0.80), (0.58, 0.01, 0.71), "Finger2"),
    "Finger3": ((0.32, -0.15, 0.87), (0.37, -0.01, 0.74), "Wing2"),
    "Finger3b": ((0.37, -0.01, 0.74), (0.41, 0.03, 0.60), "Finger3"),
}
WING = {"Wing1", "Wing2", "Finger1", "Finger1b", "Finger2", "Finger2b", "Finger3", "Finger3b"}


def all_bones():
    bones = dict(CENTRE)
    for side, sx in (("L", 1), ("R", -1)):
        for n, (h, t, p) in SIDE.items():
            parent = p if p in CENTRE else f"{side}.{p}"
            bones[f"{side}.{n}"] = ((h[0] * sx, h[1], h[2]), (t[0] * sx, t[1], t[2]), parent)
    return bones


def build_armature():
    data = bpy.data.armatures.new(NAME)
    arm = bpy.data.objects.new(NAME, data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = data.edit_bones
    bones = all_bones()
    for name, (h, t, _) in bones.items():
        b = eb.new(name)
        b.head, b.tail = Vector(h), Vector(t)
        b.align_roll(Vector((0, 0, 1)) if abs((b.tail - b.head).normalized().z) < 0.9 else Vector((0, -1, 0)))
    for name, (_, _, p) in bones.items():
        if p:
            eb[name].parent = eb[p]
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
    return (a + ab * t - p).length


def skin(mesh, arm):
    """Bone heat for the body, then distance weights over the wing bones for the wing membranes, whose bones lie
    in the membrane's own plane, where bone heat finds them poorly."""
    for o in bpy.context.scene.objects:
        o.select_set(False)
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    # Bone heat fails on small meshes; solve at about twice the size.
    for o in (mesh, arm):
        o.scale = (2, 2, 2)
    bpy.context.view_layer.update()
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    for o in (mesh, arm):
        o.scale = (1, 1, 1)
    # Parenting stored the doubled armature's inverse; at scale 1 that would halve the mesh.
    mesh.matrix_parent_inverse.identity()
    bpy.context.view_layer.update()
    groups = {g.name: g for g in mesh.vertex_groups}
    for b in arm.data.bones:
        if b.name not in groups:
            groups[b.name] = mesh.vertex_groups.new(name=b.name)
    segs = {b.name: (b.head_local, b.tail_local) for b in arm.data.bones}
    wing_bones = {s: [f"{s}.{n}" for n in WING] + ["Chest"] for s in ("L", "R")}
    for v in mesh.data.vertices:
        p = v.co
        wing = abs(p.x) > 0.21 and p.z > 0.56
        weighted = any(g.weight > 0 for g in v.groups)
        if wing or not weighted:
            names = wing_bones["L" if p.x > 0 else "R"] if wing else list(segs)
            ds = sorted((seg_dist(p, *segs[n]), n) for n in names)[:3]
            ws = [(n, 1.0 / (d + 0.01) ** 3) for d, n in ds]
            total = sum(w for _, w in ws)
            for g in list(v.groups):
                mesh.vertex_groups[g.group].remove([v.index])
            for n, w in ws:
                groups[n].add([v.index], w / total, "REPLACE")
    limit_and_normalise(mesh)


def limit_and_normalise(obj, limit=4):
    names = {g.index: g.name for g in obj.vertex_groups}
    for v in obj.data.vertices:
        ws = sorted(((g.group, g.weight) for g in v.groups if g.weight > 0), key=lambda t: -t[1])
        keep, drop = ws[:limit], ws[limit:]
        total = sum(w for _, w in keep) or 1.0
        for gi, _ in drop:
            obj.vertex_groups[names[gi]].remove([v.index])
        for gi, w in keep:
            obj.vertex_groups[names[gi]].add([v.index], w / total, "REPLACE")


def transfer_weights(src, dst, arm):
    """A lower LOD takes the weights of the nearest surface of LOD0, so every LOD bends alike."""
    for g in src.vertex_groups:
        dst.vertex_groups.new(name=g.name)
    m = dst.modifiers.new("weights", "DATA_TRANSFER")
    m.object = src
    m.use_vert_data = True
    m.data_types_verts = {"VGROUP_WEIGHTS"}
    m.vert_mapping = "POLYINTERP_NEAREST"
    m.layers_vgroup_select_src = "ALL"
    m.layers_vgroup_select_dst = "NAME"
    bpy.context.view_layer.objects.active = dst
    bpy.ops.object.modifier_apply(modifier=m.name)
    limit_and_normalise(dst)
    dst.parent = arm
    mod = dst.modifiers.new("Armature", "ARMATURE")
    mod.object = arm


# ---------------------------------------------------------------------------------------------------------------
# The tail: past its first quarter the stub is drawn out to TAIL_STRETCH times its length, thinning, and bending up
# from its own slope to a little above level so the tip clears the ground when it stands. Its two bones become four.
# The skin weights of the first two pick out what is tail, so the legs beside it stay put.
# ---------------------------------------------------------------------------------------------------------------

TAIL_ROOT = Vector(CENTRE["Tail1"][0])
TAIL_STUB_TIP = Vector(CENTRE["Tail2"][1])
TAIL_KEEP = 0.25
TAIL_STRETCH = 2.8
TAIL_END_PITCH = math.radians(-8)
TAIL_THIN = 0.6
TAIL_BONES = 4


def tail_shape():
    stub = TAIL_STUB_TIP - TAIL_ROOT
    pitch = math.atan2(-stub.z, stub.y)
    keep = stub.length * TAIL_KEEP
    drawn = (stub.length - keep) * TAIL_STRETCH
    return pitch, keep, drawn


def tail_point(arc):
    """The drawn-out tail's centre line `arc` from Tail1's head, and its downward pitch there. The pitch turns evenly
    along the drawn part, which makes the line an arc of a circle."""
    p0, keep, drawn = tail_shape()
    start = TAIL_ROOT + Vector((0, math.cos(p0), -math.sin(p0))) * min(arc, keep)
    if arc <= keep:
        return start, p0
    turn = (TAIL_END_PITCH - p0) / drawn
    along = min(arc - keep, drawn)
    pitch = p0 + turn * along
    point = start + Vector((0, (math.sin(pitch) - math.sin(p0)) / turn, (math.cos(pitch) - math.cos(p0)) / turn))
    return point + Vector((0, math.cos(pitch), -math.sin(pitch))) * (arc - keep - along), pitch


def lengthen_tail(arm, meshes):
    p0, keep, drawn = tail_shape()
    along0 = Vector((0, math.cos(p0), -math.sin(p0)))
    up0 = Vector((0, math.sin(p0), math.cos(p0)))
    seg = (keep + drawn) / TAIL_BONES
    for obj in meshes:
        names = {g.index: g.name for g in obj.vertex_groups}
        for n in range(1, TAIL_BONES + 1):
            if f"Tail{n}" not in obj.vertex_groups:
                obj.vertex_groups.new(name=f"Tail{n}")
        for v in obj.data.vertices:
            tail = [(g.group, g.weight) for g in v.groups if names[g.group].startswith("Tail")]
            w = sum(wt for _, wt in tail)
            if w <= 0:
                continue
            rel = v.co - TAIL_ROOT
            s = rel.dot(along0)
            arc = s if s <= keep else keep + (s - keep) * TAIL_STRETCH
            point, pitch = tail_point(arc)
            thin = 1 - (1 - TAIL_THIN) * min(max((arc - keep) / drawn, 0.0), 1.0)
            up = Vector((0, math.sin(pitch), math.cos(pitch)))
            moved = point + (Vector((rel.x, 0, 0)) + up * rel.dot(up0)) * thin
            v.co = v.co.lerp(moved, w)
            # Shared between the two nearest bones by where along the tail it now lies, so it bends smoothly.
            for gi, _ in tail:
                obj.vertex_groups[names[gi]].remove([v.index])
            x = min(max(arc / seg - 0.5, 0.0), TAIL_BONES - 1.0)
            i = min(int(x), TAIL_BONES - 2)
            f = x - i
            for n, share in ((i + 1, 1 - f), (i + 2, f)):
                if share > 0:
                    obj.vertex_groups[f"Tail{n}"].add([v.index], w * share, "ADD")
        limit_and_normalise(obj)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    parent = eb["Hips"]
    for n in range(1, TAIL_BONES + 1):
        b = eb.get(f"Tail{n}") or eb.new(f"Tail{n}")
        b.head, b.tail = tail_point(seg * (n - 1))[0], tail_point(seg * n)[0]
        b.align_roll(Vector((0, 0, 1)))
        b.parent = parent
        b.use_connect = n > 1
        parent = b
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------------------------------------------------------
# Clips: keys of poses at normalised times, smoothstepped between. A pose turns bones about the armature's axes
# (as their parents carry them) and may offset and turn the root. L turns are mirrored onto R.
# ---------------------------------------------------------------------------------------------------------------

AXES = {"X": Vector((1, 0, 0)), "Y": Vector((0, 1, 0)), "Z": Vector((0, 0, 1))}


def turn(steps):
    q = Quaternion()
    for axis, deg in steps:
        q = Quaternion(AXES[axis], math.radians(deg)) @ q
    return q


def mirror(steps):
    return [(a, d if a == "X" else -d) for a, d in steps]


def expand(pose):
    """`W.Wing1` style keys mean both sides: L as given, R mirrored. A side's own key adds to them."""
    out = {}
    for k, v in pose.items():
        if k.startswith("_"):
            out[k] = v
        elif k.startswith("W."):
            for side, steps in (("L.", v), ("R.", mirror(v))):
                out[side + k[2:]] = out.get(side + k[2:], []) + steps
        else:
            out[k] = out.get(k, []) + list(v)
    return out


def smooth(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def wings(up):
    """Wing beat position: 0 is the rest V, 1 fully down, negative higher still."""
    return {
        "W.Wing1": [("Y", 70 * up)],
        "W.Wing2": [("Y", 28 * up)],
        "W.Finger1": [("Y", 8 * up)],
        "W.Finger2": [("Y", 12 * up)],
        "W.Finger3": [("Y", 14 * up)],
        "W.Finger1b": [("Y", 6 * up)],
        "W.Finger2b": [("Y", 8 * up)],
        "W.Finger3b": [("Y", 10 * up)],
    }


def folded(f=1.0):
    """Wings folded as it stands, wrists up by its head and the fingers down its back: 1 folded, 0 the rest V."""
    return {
        "W.Wing1": [("Z", 40 * f), ("Y", 10 * f)],
        "W.Wing2": [("Y", -10 * f), ("Z", 10 * f)],
        "W.Finger1": [("Y", 95 * f), ("Z", 25 * f)],
        "W.Finger2": [("Y", 60 * f), ("Z", 20 * f)],
        "W.Finger3": [("Y", 25 * f), ("Z", 15 * f)],
        "W.Finger1b": [("Y", 15 * f)],
        "W.Finger2b": [("Y", 10 * f)],
        "W.Finger3b": [("Y", 5 * f)],
    }


def tail(*bends, axis="X"):
    """Turns for Tail1 onwards; +X lifts, Z swings it to its left."""
    return {f"Tail{i + 1}": [(axis, d)] for i, d in enumerate(bends) if d}


def merge(*poses):
    out = {}
    for p in poses:
        for k, v in p.items():
            out[k] = out.get(k, []) + list(v) if not k.startswith("_") else v
    return out


def legs(l_thigh, l_shin, l_foot, r_thigh, r_shin, r_foot):
    return {"L.Thigh": [("X", l_thigh)], "L.Shin": [("X", l_shin)], "L.Foot": [("X", l_foot)],
            "R.Thigh": [("X", r_thigh)], "R.Shin": [("X", r_shin)], "R.Foot": [("X", r_foot)]}


HOVER_UP = merge(wings(-0.15), tail(8, 0, -6, -8), {"W.Thigh": [("X", -8)], "_offset": (0, 0, -0.01)})
HOVER_DOWN = merge(wings(0.95), tail(-8, 0, 6, 8), {"Chest": [("X", 6)], "W.Thigh": [("X", 6)], "_offset": (0, 0, 0.03)})
FLY_BASE = merge(tail(-20, 0, -8, -10), {"_turn": [("X", 55)], "_offset": (0, 0.12, 0.28), "Neck": [("X", -25)], "Head": [("X", -20)],
                                         "W.Thigh": [("X", -45)], "W.Shin": [("X", 20)], "W.UpperArm": [("X", -30)]})
NEUTRAL = wings(0.3)

# On the ground: hunched forward a little, arms raised to claw, the tail's end lowered toward the ground.
STAND = merge(folded(), tail(0, 0, -6, -8), {"Chest": [("X", 8)], "Neck": [("X", -6)], "W.UpperArm": [("X", -15)],
                                             "W.Forearm": [("X", -20)]})


def stand(*poses):
    return merge(STAND, *poses)


# A step: the leading leg reaching forward, the trailing one pushing off; the arms swing against the legs, the tail
# against the hips. `lead` is "L" or "R".
def step(lead, reach, push, sway):
    sign = 1 if lead == "L" else -1
    other = "R" if lead == "L" else "L"
    return merge(
        {f"{lead}.Thigh": [("X", -reach)], f"{lead}.Shin": [("X", 6)], f"{lead}.Foot": [("X", -12)],
         f"{other}.Thigh": [("X", push)], f"{other}.Shin": [("X", 8)], f"{other}.Foot": [("X", 25)],
         f"{lead}.UpperArm": [("X", 10)], f"{other}.UpperArm": [("X", -20)],
         "Hips": [("Z", 5 * sign)], "Chest": [("Z", -5 * sign)]},
        tail(0, -3 * sign * sway, -6 * sign * sway, -8 * sign * sway, axis="Z"))


def passing(lifted, lift):
    planted = "R" if lifted == "L" else "L"
    return {f"{lifted}.Thigh": [("X", -8)], f"{lifted}.Shin": [("X", -lift)], f"{lifted}.Foot": [("X", -10)],
            f"{planted}.Thigh": [("X", 2)], "Chest": [("X", 2)]}


RUN_LEAN = merge(folded(0.55), wings(0.15), {"_turn": [("X", 12)], "Chest": [("X", 10)], "Neck": [("X", -14)], "Head": [("X", -6)],
                                             "W.UpperArm": [("X", 15)]}, tail(10, 0, 4, 4))

CLIPS = {
    # name: (frames, loop, strike time (normalised) or None, keys)
    "Hover": (30, True, None, [(0.0, HOVER_UP), (0.42, HOVER_DOWN), (1.0, HOVER_UP)]),
    "Fly": (22, True, None, [(0.0, merge(FLY_BASE, wings(-0.25), tail(0, 4))), (0.45, merge(FLY_BASE, wings(1.1), tail(0, -4), {"Chest": [("X", 6)]})),
                             (1.0, merge(FLY_BASE, wings(-0.25), tail(0, 4)))]),
    "Gale": (42, False, 0.55, [
        (0.0, NEUTRAL),
        (0.4, merge(wings(-0.45), tail(15, 0, 6, 6), {"W.Wing1": [("Z", 28)], "Chest": [("X", -16)], "Head": [("X", -12)],
                                                      "_offset": (0, 0.04, 0.04)})),
        (0.55, merge(wings(1.25), tail(-12, 0, -6, -8), {"W.Wing1": [("Z", -38)], "W.Wing2": [("Z", -12)], "Chest": [("X", 22)],
                                                         "Head": [("X", 10)], "_offset": (0, -0.03, -0.03)})),
        (0.75, merge(wings(1.0), {"W.Wing1": [("Z", -25)], "Chest": [("X", 15)]})),
        (1.0, NEUTRAL)]),
    "Call": (48, False, 0.45, [
        (0.0, NEUTRAL),
        (0.3, merge(wings(0.05), {"W.Wing1": [("Z", -8)], "Neck": [("X", -28)], "Head": [("X", -35)], "Jaw": [("X", 48)],
                                  "Chest": [("X", -16)], "W.UpperArm": [("X", -60), ("Y", -25)], "W.Forearm": [("X", -25)]})),
        (0.45, merge(wings(0.12), {"W.Wing1": [("Z", -10)], "Neck": [("X", -32)], "Head": [("X", -38)], "Jaw": [("X", 52)],
                                   "Chest": [("X", -18)], "W.UpperArm": [("X", -65), ("Y", -30)], "W.Forearm": [("X", -25)]})),
        (0.6, merge(wings(0.0), {"W.Wing1": [("Z", -6)], "Neck": [("X", -28)], "Head": [("X", -34)], "Jaw": [("X", 48)],
                                 "Chest": [("X", -15)], "W.UpperArm": [("X", -60), ("Y", -25)], "W.Forearm": [("X", -25)]})),
        (0.8, merge(wings(0.1), {"W.Wing1": [("Z", -10)], "Neck": [("X", -30)], "Head": [("X", -36)], "Jaw": [("X", 50)],
                                 "Chest": [("X", -17)], "W.UpperArm": [("X", -62), ("Y", -28)], "W.Forearm": [("X", -25)]})),
        (1.0, NEUTRAL)]),
    "Stagger": (24, False, None, [
        (0.0, NEUTRAL),
        (0.25, merge(wings(0.9), {"W.Wing2": [("Y", 25), ("Z", 15)], "Chest": [("X", -24)], "Head": [("X", -22)],
                                  "Jaw": [("X", 25)], "_offset": (0, 0.08, -0.03)})),
        (1.0, NEUTRAL)]),
    "Death": (45, False, None, [
        (0.0, NEUTRAL),
        (0.2, merge(wings(-0.2), {"Chest": [("X", -22)], "Head": [("X", -30)], "Jaw": [("X", 40)], "_offset": (0, 0.05, 0.02)})),
        (1.0, merge(wings(1.0), tail(25, 10, 10), {"W.Wing1": [("Z", 40)], "W.Wing2": [("Y", 70)], "W.Finger1": [("Y", 35)],
                                                   "W.Finger2": [("Y", 40)], "W.Finger3": [("Y", 45)], "W.Thigh": [("X", 45)],
                                                   "W.Shin": [("X", -40)], "Head": [("X", 25)], "Jaw": [("X", 20)],
                                                   "_turn": [("X", 75)], "_offset": (0, -0.05, 0.12)}))]),

    "Idle": (60, True, None, [
        (0.0, stand(tail(0, -3, -6, -8, axis="Z"))),
        (0.5, stand(folded(-0.06), tail(0, 3, 6, 8, axis="Z"), {"Chest": [("X", -3)], "Neck": [("Z", 10)], "Head": [("X", -4)]})),
        (1.0, stand(tail(0, -3, -6, -8, axis="Z")))]),
    "Walk": (26, True, None, [
        (0.0, stand(step("L", 28, 24, 1))),
        (0.25, stand(passing("R", 45))),
        (0.5, stand(step("R", 28, 24, 1))),
        (0.75, stand(passing("L", 45))),
        (1.0, stand(step("L", 28, 24, 1)))]),
    "Run": (14, True, None, [
        (0.0, merge(RUN_LEAN, step("L", 42, 38, 1.5), wings(0.25))),
        (0.25, merge(RUN_LEAN, passing("R", 65), wings(-0.1))),
        (0.5, merge(RUN_LEAN, step("R", 42, 38, 1.5), wings(0.25))),
        (0.75, merge(RUN_LEAN, passing("L", 65), wings(-0.1))),
        (1.0, merge(RUN_LEAN, step("L", 42, 38, 1.5), wings(0.25)))]),
    # From the air: wings flared back to brake, legs reaching down, then a crouch as it comes down and stands.
    "Land": (30, False, None, [
        (0.0, merge(wings(-0.1), tail(5), {"W.Thigh": [("X", -15)], "W.Shin": [("X", 10)]})),
        (0.3, merge(wings(-0.45), tail(12, 0, 6, 6), {"W.Wing1": [("Z", 25)], "Chest": [("X", -10)], "W.Thigh": [("X", -25)],
                                                      "W.Shin": [("X", 15)]})),
        (0.5, merge(folded(0.4), wings(0.5), tail(10, 0, -4, -6), {"Chest": [("X", 22)], "Neck": [("X", -10)],
                                                                   "W.Thigh": [("X", 15)], "W.Shin": [("X", -30)], "W.Foot": [("X", 15)]})),
        (0.75, stand(folded(-0.2), {"Chest": [("X", 4)]})),
        (1.0, STAND)]),
    # A crouch, a leap on one great downbeat, and into the hover.
    "TakeOff": (27, False, None, [
        (0.0, STAND),
        (0.3, merge(wings(-0.45), tail(10, 0, 4, 4), {"Chest": [("X", 22)], "Neck": [("X", -12)], "W.Thigh": [("X", 18)],
                                                      "W.Shin": [("X", -35)], "W.Foot": [("X", 15)]})),
        (0.5, merge(wings(1.15), tail(-10, 0, -6, -6), {"Chest": [("X", -4)], "W.Thigh": [("X", -5)], "W.Shin": [("X", 10)],
                                                        "W.Foot": [("X", 30)], "_offset": (0, 0, 0.03)})),
        (0.75, merge(wings(-0.2), tail(6), {"W.Thigh": [("X", -10)], "_offset": (0, 0, 0.015)})),
        (1.0, HOVER_UP)]),
    "Bite": (30, False, 0.5, [
        (0.0, STAND),
        (0.35, stand(folded(-0.4), tail(10, 0, 4, 4), {"Neck": [("X", -20)], "Head": [("X", -25)], "Jaw": [("X", 40)], "Chest": [("X", -14)],
                                                       "W.UpperArm": [("X", -25)], "_offset": (0, 0.03, 0)})),
        # The chest pitches it forward; neck and head stay near level so the jaws thrust out rather than down.
        (0.5, stand(tail(-6, 0, -4, -4), {"Neck": [("X", 4)], "Head": [("X", -6)], "Jaw": [("X", 3)], "Chest": [("X", 20)],
                                          "W.UpperArm": [("X", -40)], "W.Thigh": [("X", -10)], "_offset": (0, -0.08, 0)})),
        (0.7, stand({"Neck": [("X", 2)], "Head": [("X", -2)], "Jaw": [("X", 10)], "Chest": [("X", 12)], "_offset": (0, -0.04, 0)})),
        (1.0, STAND)]),
    # The right arm raised high and out with the shoulders turned back, then raked across in front. Turns apply in
    # order, so the arm is swung out (Y) before it is swung forward (X).
    "Claw": (36, False, 0.5, [
        (0.0, STAND),
        (0.38, stand(folded(-0.3), tail(0, 6, 10, 12, axis="Z"), {"Chest": [("Z", -25), ("X", -8)], "Neck": [("Z", 12)],
                                                                   "R.UpperArm": [("Y", 120), ("X", 15)], "R.Forearm": [("X", -40)],
                                                                   "_offset": (0, 0.02, 0)})),
        (0.5, stand(tail(0, -6, -10, -12, axis="Z"), {"Chest": [("Z", 25), ("X", 18)], "Neck": [("Z", -6)],
                                                      "R.UpperArm": [("X", -70), ("Z", 20)], "R.Forearm": [("X", -10)],
                                                      "_offset": (0, -0.04, 0)})),
        (0.7, stand({"Chest": [("Z", 30), ("X", 12)], "R.UpperArm": [("X", -40), ("Z", 50)], "_offset": (0, -0.03, 0)})),
        (1.0, STAND)]),
}

# Clips (or the part of one, in normalised time) that stand on the ground: each frame the root is moved so that the
# lower foot is where the feet are at rest, which keeps the feet on the ground through steps and crouches. Landing
# and taking off ease it in and out.
GROUNDED = {"Idle": (0.0, 1.0), "Walk": (0.0, 1.0), "Run": (0.0, 1.0), "Bite": (0.0, 1.0), "Claw": (0.0, 1.0),
            "Land": (0.45, 1.0), "TakeOff": (0.0, 0.4)}
FEET = ("L.Foot", "R.Foot")
EASE = 0.1


def pose_at(keys, t):
    for (t0, p0), (t1, p1) in zip(keys, keys[1:]):
        if t <= t1:
            return expand(p0), expand(p1), smooth((t - t0) / max(t1 - t0, 1e-9))
    return expand(keys[-1][1]), expand(keys[-1][1]), 0.0


def lowest_foot(arm):
    return min(min(arm.pose.bones[f].head.z, arm.pose.bones[f].tail.z) for f in FEET)


def bake(arm, name, frames, keys, report):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    arm.animation_data_create()
    arm.animation_data.action = action
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    bpy.context.view_layer.update()
    rest_foot = lowest_foot(arm)
    root = arm.pose.bones["Root"]
    ground = GROUNDED.get(name)
    planted = []
    for f in range(frames + 1):
        t = f / frames
        p0, p1, s = pose_at(keys, t)
        for pb in arm.pose.bones:
            q0, q1 = turn(p0.get(pb.name, [])), turn(p1.get(pb.name, []))
            if pb.name == "Root":
                q0, q1 = turn(p0.get("_turn", [])), turn(p1.get("_turn", []))
            q = q0.slerp(q1, s)
            rest = pb.bone.matrix_local.to_quaternion()
            pb.rotation_quaternion = rest.inverted() @ q @ rest
            pb.location = (0, 0, 0)
        offset = Vector(p0.get("_offset", (0, 0, 0))).lerp(Vector(p1.get("_offset", (0, 0, 0))), s)
        to_root = root.bone.matrix_local.to_3x3().inverted()
        root.location = to_root @ offset
        if ground:
            bpy.context.view_layer.update()
            lo, hi = ground
            weight = min(smooth((t - lo) / EASE) if lo > 0 else 1.0, smooth((hi - t) / EASE) if hi < 1 else 1.0)
            offset.z += (rest_foot - lowest_foot(arm)) * weight
            root.location = to_root @ offset
            bpy.context.view_layer.update()
            foot = min(FEET, key=lambda b: arm.pose.bones[b].tail.z)
            planted.append((foot, arm.pose.bones[foot].tail.y))
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f)
            pb.keyframe_insert("location", frame=f)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, frames
    arm.animation_data.action = None
    # How fast the planted foot slides back under the body: the ground speed (in the model's units) at which the
    # clip's feet don't skate.
    slides = [b[1] - a[1] for a, b in zip(planted, planted[1:]) if a[0] == b[0]]
    if slides:
        report["foot_speed"] = round(sum(slides) / len(slides) * FPS, 3)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    out_blend, out_fbx = argv[0], argv[1]
    bones_json = argv[2] if len(argv) > 2 else None
    scene = bpy.context.scene
    scene.render.fps = FPS
    lods = sorted([o for o in scene.objects if o.type == "MESH" and "_LOD" in o.name], key=lambda o: o.name)
    for o in list(scene.objects):
        if o not in lods:
            bpy.data.objects.remove(o, do_unlink=True)
    for i, o in enumerate(lods):
        o.name = f"{NAME}_LOD{i}"
    arm = build_armature()
    skin(lods[0], arm)
    for o in lods[1:]:
        transfer_weights(lods[0], o, arm)
    lengthen_tail(arm, lods)
    if bones_json:
        json.dump({b.name: [list(b.head_local), list(b.tail_local)] for b in arm.data.bones}, open(bones_json, "w"))
    report = {"unweighted": sum(1 for v in lods[0].data.vertices if not v.groups)}
    for name, (frames, loop, strike, keys) in CLIPS.items():
        report[name] = {"frames": frames, "seconds": round(frames / FPS, 3), "loop": loop,
                        "strike": None if strike is None else round(strike * frames / FPS, 3)}
        bake(arm, name, frames, keys, report[name])
    for pb in arm.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    for o in lods:
        o.hide_render = False
    bpy.ops.wm.save_as_mainfile(filepath=out_blend)
    for o in scene.objects:
        o.select_set(o in lods or o == arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out_fbx, use_selection=True, object_types={"MESH", "ARMATURE"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
        use_mesh_modifiers=False, add_leaf_bones=False, use_armature_deform_only=True,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.0, path_mode="STRIP", embed_textures=False)
    print("REPORT" + json.dumps(report))


if __name__ == "__main__":
    main()
