# Art source

The buildings, stores, characters, weapons, trees, clouds, street furniture, ATM, mining rig, GPU and
turret are modelled by a Blender script,
and the surface textures are generated with numpy. Nothing here is needed to run the game; it is
here so the art can be changed and rebuilt.

```
python3 textures.py                                   # surface textures -> ./tex
python3 decor.py                                      # graffiti, shop signs, billboards -> ./tex
blender -b -P assets.py -- out tex [folder-with-Car_*.obj]
```

Then copy `out/*.fbx` to `Assets/Resources/Models` and `tex/*` to `Assets/Resources/Tex`, and
regenerate `Assets/Scripts/Core/KitSizes.cs` from `out/meta.json` (it lists each model's authored size).

- Tested with Blender 4.0 (the script uses `use_auto_smooth`, which later versions replaced).
- Models are built Z up, facing -Y, origin at the bottom centre, in metres. The FBX export
  settings turn that into +Z forward in Unity.
- Material names in `assets.py` (`MATS`) must match the table in `Assets/Scripts/Core/Mats.cs`.
  The game replaces each imported material with its own textured version by name.
- The optional third argument re-exports the Quaternius cars with smooth shading.
