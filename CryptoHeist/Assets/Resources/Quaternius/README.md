# Imported models

All models in this folder are by **Quaternius** (https://quaternius.com) and are released under
**CC0 1.0 Universal** (public domain). See `LICENSE-Quaternius.txt`.

| Files | Source pack |
| --- | --- |
| `Male_*.fbx`, `Female_Casual.fbx` | Animated Men / Women Characters (Feb 2019), unmodified |
| `Car_*.obj` | Realistic Car Pack (Nov 2018) |
| `Gun_*.obj` | Animated FPS Guns (Jun 2018) |
| `Building*.obj` | Buildings Pack (Jan 2019) |
| `Streetlight_Single.obj`, `TrafficLight.obj` | Modular Street Pack (Mar 2018) |

The `.obj` files were re-exported from the original FBX files so that every model is +Y up,
+Z front, in metres, with its origin at the bottom centre (guns: at their centre, one unit long).
The gun files ship without colours, so their `.mtl` colours were assigned here.

The game loads these by name through `Kit.cs`. Delete a file and the game falls back to its
code-generated version of that model.
