# Saehrimnir

Sæhrímnir, the boar of Valhalla that is butchered every night and whole again by morning: a colossal, barrel-bodied wild boar with coarse soot-black bristles, a tall crest of stiff bristles running along its spine, pale healed cleaver scars criss-crossing its flanks, small fierce red eyes and four long curving ivory tusks, its humped shoulders half again as tall as its hindquarters, on short thick legs, standing square.. valheim style, creature, 1.8 m tall.

| Variant | Unity / Unreal | Godot / glTF |
|---------|----------------|--------------|
| base | `Saehrimnir.fbx` | `Saehrimnir.glb` |

- **LODs**: `_LOD0` 7996 triangles, `_LOD1` 5824 triangles, `_LOD2` 5824 triangles. Unity builds an LOD Group from the `_LOD0`.. names when the FBX imports.
  The GLB holds LOD0 only.
- **Material**: one per variant (`M_Saehrimnir`), each with its own base colour (`Textures/Saehrimnir_BaseColor.png`, ...) and the shared normal map `Textures/Saehrimnir_Normal.png` (tangent space, OpenGL +Y, as Unity and Godot read it). 1024 px, bilinear filtering with mipmaps, smoothness 0.15, not metallic. LOD0 to LOD2 share the texture.
- **Source**: `Saehrimnir.blend` keeps each variant's material.

**Rig**: the forge's `quadruped` skeleton, 32 bones, root `root`.
In Unity import as **Generic** with root node `root` (Humanoid can't map this skeleton). The tail is `tail_01` to `tail_04`, 0.5863 m, ending in a rigid club (0.1466 m); `asset.json` gives its radius at each joint for a tail physics component. FBX takes are named `Saehrimnir|<clip>`. Clips are in place: the game moves the character, at a gait clip's ground speed so its planted feet don't skate.

| Clip | Frames at 30 fps | Loops | Events | Ground speed or travel |
|------|------------------|-------|--------|------------------------|
| Idle | 462 (15.4 s) | yes | - | - |
| Walk | 39 (1.3 s) | yes | - | 0.8 m/s |
| Trot | 23 (0.767 s) | yes | - | 1.85 m/s |
| Run | 20 (0.667 s) | yes | - | 4.256 m/s |
| Bite | 15 (0.5 s) | no | hit at frame 9 | - |
| Death | 36 (1.2 s) | no, holds its last frame | land at frame 22 | - |

Usable in: noncommercial, commercial, mods, packs. Made with AI models; raw AI output may not be protected by copyright.

AI disclosure: 3D model generated with AI (TRELLIS.2 from a Z-Image Turbo concept), reduced and painted by AssetForge scripts in Blender, rigged and animated by script, with human review at each stage.

Made by AssetForge from workspace `saehrimnir`; see `asset.json` and `NOTICES.txt`.
