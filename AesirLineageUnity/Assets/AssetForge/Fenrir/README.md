# Fenrir

a colossal wolf covered all over in thick shaggy jet-black fur, black from nose to tail with no grey, a broad heavy head with a long muzzle and tall pointed ears, its lips drawn far back in a snarl that bares massive oversized white fangs, the upper fangs long as daggers and reaching past its lower jaw, and rows of big jagged teeth along both jaws; a thick bristling black mane over its neck and shoulders, long lean powerful legs with big black clawed paws, and a long bushy black tail; a heavy rusted iron collar round its neck with a short stub of three thick broken chain links hanging at its throat, and a separate iron shackle round each foreleg with nothing joining them; it stands square on all four straight legs with its head held forward at shoulder height and its tail held out behind it, slightly lowered; its body is twice as long as it is tall at the shoulder. valheim style, creature, 2.2 m tall.

| Variant | Unity / Unreal | Godot / glTF |
|---------|----------------|--------------|
| base | `Fenrir.fbx` | `Fenrir.glb` |

- **LODs**: `_LOD0` 7978 triangles, `_LOD1` 3978 triangles, `_LOD2` 1994 triangles. Unity builds an LOD Group from the `_LOD0`.. names when the FBX imports.
  The GLB holds LOD0 only.
- **Material**: one per variant (`M_Fenrir`), each with its own base colour (`Textures/Fenrir_BaseColor.png`, ...) and the shared normal map `Textures/Fenrir_Normal.png` (tangent space, OpenGL +Y, as Unity and Godot read it). 1024 px, bilinear filtering with mipmaps, smoothness 0.15, not metallic. LOD0 to LOD2 share the texture.
- **Source**: `Fenrir.blend` keeps each variant's material.

**Rig**: the forge's `quadruped` skeleton, 37 bones, root `root`.
In Unity import as **Generic** with root node `root` (Humanoid can't map this skeleton). The tail is `tail_01` to `tail_07`, 1.572 m; `asset.json` gives its radius at each joint for a tail physics component. FBX takes are named `Fenrir|<clip>`. Clips are in place: the game moves the character, at a gait clip's ground speed so its planted feet don't skate.

| Clip | Frames at 30 fps | Loops | Events | Ground speed or travel |
|------|------------------|-------|--------|------------------------|
| Idle | 407 (13.567 s) | yes | - | - |
| Walk | 36 (1.2 s) | yes | - | 0.934 m/s |
| Run | 19 (0.633 s) | yes | - | 4.829 m/s |
| Bite | 28 (0.933 s) | no | hit at frame 14 | - |
| BiteLunge | 46 (1.533 s) | no | hit at frame 26 | - |
| BiteShake | 67 (2.233 s) | no | hit at frame 19, rip at frame 52 | - |
| Death | 36 (1.2 s) | no, holds its last frame | land at frame 22 | - |

Usable in: noncommercial, commercial, mods, packs. Made with AI models; raw AI output may not be protected by copyright.

AI disclosure: 3D model generated with AI (TRELLIS.2 from a Z-Image Turbo concept), reduced and painted by AssetForge scripts in Blender, rigged and animated by script, with human review at each stage.

Made by AssetForge from workspace `fenrir`; see `asset.json` and `NOTICES.txt`.
