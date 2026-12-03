# Jormungandr

Jörmungandr, the colossal Midgard Serpent: a massive, thick-bodied serpent with dark slate-green scales fading to a pale frost-white belly, frost rimed along its back, a ridge of short jagged dorsal spines running from behind its head to its tail, and a broad, flat, wedge-shaped head as wide as the body with two curved horns sweeping back and long pale fangs; the body stays as thick as the head is wide for most of its length, about twenty head-lengths in all, then tapers over its last third to a thin pointed tail.. valheim style, serpent, 12.0 m long.

| Variant | Unity / Unreal | Godot / glTF |
|---------|----------------|--------------|
| base | `Jormungandr.fbx` | `Jormungandr.glb` |

- **LODs**: `_LOD0` 7970 triangles, `_LOD1` 3966 triangles, `_LOD2` 1986 triangles. Unity builds an LOD Group from the `_LOD0`.. names when the FBX imports.
  The GLB holds LOD0 only.
- **Material**: one per variant (`M_Jormungandr`), each with its own base colour (`Textures/Jormungandr_BaseColor.png`, ...) and the shared normal map `Textures/Jormungandr_Normal.png` (tangent space, OpenGL +Y, as Unity and Godot read it). 1024 px, bilinear filtering with mipmaps, smoothness 0.15, not metallic. LOD0 to LOD2 share the texture.
- **Source**: `Jormungandr.blend` keeps each variant's material.

**Rig**: the forge's `serpent` skeleton, 39 bones, root `root`.
In Unity import as **Generic** with root node `root` (Humanoid can't map this skeleton). FBX takes are named `Jormungandr|<clip>`. These clips move the root (root motion), so apply it while they play: Coil, Uncoil, Constrict; `travel_m` in `asset.json` says where each ends up. The others are in place: the game moves the character, at a gait clip's ground speed.

| Clip | Frames at 30 fps | Loops | Events | Ground speed or travel |
|------|------------------|-------|--------|------------------------|
| Idle | 90 (3.0 s) | yes | - | - |
| Slither | 59 (1.967 s) | yes | - | 3.087 m/s |
| Lunge | 24 (0.8 s) | no | hit at frame 13 | - |
| Coil | 176 (5.867 s) | no, holds its last frame | - | root motion: 5.306 m on, 0.863 m right |
| Coiled | 90 (3.0 s) | yes | - | - |
| Uncoil | 264 (8.8 s) | no | - | root motion: 6.715 m on, -4.492 m right |
| Constrict | 527 (17.567 s) | no | grab at frame 184, hit at frame 237 | root motion: 12.032 m on, -4.922 m right |
| Death | 45 (1.5 s) | no, holds its last frame | land at frame 27 | - |

Usable in: noncommercial, commercial, mods, packs. Made with AI models; raw AI output may not be protected by copyright.

AI disclosure: 3D model generated with AI (TRELLIS.2 from a Z-Image Turbo concept), reduced and painted by AssetForge scripts in Blender, rigged and animated by script, with human review at each stage.

Made by AssetForge from workspace `jormungandr`; see `asset.json` and `NOTICES.txt`.
