# جاتا6 المصرية (Gata 6 Egyptian)

An original Egyptian open-world action game prototype for Android, built with **Godot 4.4.1** using the GL Compatibility renderer. It is a Cairo-inspired street district with Arabic signage and UI, drivable vehicles, pedestrians, and missions.

## How to open it

1. Install Godot 4.4.1 (the standard build, not the .NET one).
2. In the Project Manager click **Import**, select `project.godot` from this folder, and open the project.
3. Press **F5** to run. The main scene is `main.tscn`.

To export an Android build, use the Android preset in `export_presets.cfg` (arm64-v8a). `BUILD.md` has the details.

## What is in here

- `main.gd` - world, district, vehicles and gameplay
- `missions.gd`, `hud.gd`, `hero.gd` - missions, HUD and the player character
- `assets/` - models, textures, signs and audio
- `CREDITS.md` - every third-party asset with its author and licence
- `HANDOFF.md`, `BUILD.md`, `RESTORE.md`, `ASSETS.md` - project notes

## Licence

Project code and original art are released under CC BY-SA 4.0. Third-party assets keep their own licences; character models and animations come from Mixamo and are not redistributable as raw files. See `CREDITS.md`.
