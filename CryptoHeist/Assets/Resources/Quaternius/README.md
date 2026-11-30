# Imported models

All models in this folder are by **Quaternius** (https://quaternius.com) and are released under
**CC0 1.0 Universal** (public domain). See `LICENSE-Quaternius.txt`.

| Files | Source pack |
| --- | --- |
| `Male_*.fbx`, `Female_Casual.fbx` | Animated Men / Women Characters (Feb 2019), unmodified |
| `Gun_*.obj` | Animated FPS Guns (Jun 2018), re-exported barrel-forward with assigned colours |
| `../Models/Car_*.fbx` | Realistic Car Pack (Nov 2018), re-exported from Blender with smooth shading |

The game loads these by name through `Kit.cs`. Delete a file and the game falls back to its
code-generated version of that model.
