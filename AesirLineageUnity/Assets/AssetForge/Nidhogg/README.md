# Nidhogg

a heavy, low-slung, wingless four-legged dragon armoured in bone: a big horned dragon skull for a head with a gaping jaw of jagged fangs, a thick arched neck covered in vertebra plates, broad cracked bone plates and rib-like bone bands over a shrivelled charred-black hide, a ridge of tall bone spikes down its spine, short thick legs splayed like a crocodile's with big hooked claws on the front feet, and a long heavy tail of vertebrae ending in a club of bone spikes; the bones are ash-grey and smoke-stained, its belly hangs close to the ground, its body is three times as long as it is tall, and its tail is as long as its body. valheim style, creature, 3.0 m tall.

| Variant | Unity / Unreal | Godot / glTF |
|---------|----------------|--------------|
| base | `Nidhogg.fbx` | `Nidhogg.glb` |

- **LODs**: `_LOD0` 7990 triangles, `_LOD1` 3992 triangles, `_LOD2` 1996 triangles. Unity builds an LOD Group from the `_LOD0`.. names when the FBX imports.
  The GLB holds LOD0 only.
- **Material**: one per variant (`M_Nidhogg`), each with its own base colour (`Textures/Nidhogg_BaseColor.png`, ...) and the shared normal map `Textures/Nidhogg_Normal.png` (tangent space, OpenGL +Y, as Unity and Godot read it). 1024 px, bilinear filtering with mipmaps, smoothness 0.15, not metallic. LOD0 to LOD2 share the texture.
- **Source**: `Nidhogg.blend` keeps each variant's material.

**Rig**: the forge's `quadruped` skeleton, 39 bones, root `root`.
In Unity import as **Generic** with root node `root` (Humanoid can't map this skeleton). The tail is `tail_01` to `tail_11`, 4.0486 m; `asset.json` gives its radius at each joint for a tail physics component. FBX takes are named `Nidhogg|<clip>`. Clips are in place: the game moves the character, at a gait clip's ground speed so its planted feet don't skate.

| Clip | Frames at 30 fps | Loops | Events | Ground speed or travel |
|------|------------------|-------|--------|------------------------|
| Idle | 372 (12.4 s) | yes | - | - |
| Walk | 40 (1.333 s) | yes | - | 1.35 m/s |
| Run | 18 (0.6 s) | yes | - | 6.001 m/s |
| Bite | 15 (0.5 s) | no | hit at frame 9 | - |
| TailSwipe | 30 (1.0 s) | no | hit at frame 16 | - |
| Death | 36 (1.2 s) | no, holds its last frame | land at frame 22 | - |

Usable in: noncommercial, commercial, mods, packs. Made with AI models; raw AI output may not be protected by copyright.

AI disclosure: 3D model generated with AI (TRELLIS.2 from a Z-Image Turbo concept), reduced and painted by AssetForge scripts in Blender, rigged and animated by script, with human review at each stage.

Made by AssetForge from workspace `nidhogg`; see `asset.json` and `NOTICES.txt`.
