# Fjalarr

Fjalarr, the rooster that crows from the gallows-wood to wake the giants at Ragnarök: a huge, gaunt and sinister rooster with ragged plumage of dried-blood red fading to soot black, a tattered black-red comb and wattles, glowing ember-orange eyes, a cruel hooked black beak, long ragged black sickle tail feathers, and bony dark-grey legs with long iron-black spurs and talons, standing hunched on the ground with its wings spread wide, each wing as long as its body.. valheim style, bird, 2.5 m tall.

| Variant | Unity / Unreal | Godot / glTF |
|---------|----------------|--------------|
| base | `Fjalarr.fbx` | `Fjalarr.glb` |

- **LODs**: `_LOD0` 7990 triangles, `_LOD1` 3985 triangles, `_LOD2` 1994 triangles. Unity builds an LOD Group from the `_LOD0`.. names when the FBX imports.
  The GLB holds LOD0 only.
- **Material**: one per variant (`M_Fjalarr`), each with its own base colour (`Textures/Fjalarr_BaseColor.png`, ...) and the shared normal map `Textures/Fjalarr_Normal.png` (tangent space, OpenGL +Y, as Unity and Godot read it). 1024 px, bilinear filtering with mipmaps, smoothness 0.15, not metallic. LOD0 to LOD2 share the texture.
- **Source**: `Fjalarr.blend` keeps each variant's material.

**Rig**: the forge's `flyer` skeleton, 29 bones, root `root`.
In Unity import as **Generic** with root node `root` (Humanoid can't map this skeleton). FBX takes are named `Fjalarr|<clip>`. Clips are in place: the game moves the character, at a gait clip's ground speed so its planted feet don't skate.

| Clip | Frames at 30 fps | Loops | Events | Ground speed or travel |
|------|------------------|-------|--------|------------------------|
| Idle | 90 (3.0 s) | yes | - | - |
| Walk | 28 (0.933 s) | yes | - | 1.362 m/s |
| Fly | 14 (0.467 s) | yes | - | - |
| Attack | 20 (0.667 s) | no | hit at frame 11 | - |
| Death | 40 (1.333 s) | no, holds its last frame | land at frame 24 | - |

Usable in: noncommercial, commercial, mods, packs. Made with AI models; raw AI output may not be protected by copyright.

AI disclosure: 3D model generated with AI (TRELLIS.2 from a Z-Image Turbo concept), reduced and painted by AssetForge scripts in Blender, rigged and animated by script, with human review at each stage.

Made by AssetForge from workspace `fjalarr`; see `asset.json` and `NOTICES.txt`.
