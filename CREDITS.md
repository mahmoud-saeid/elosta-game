# جاتا بالمصري (Gata bel Masry) - Credits and licences (prototype)

The game was renamed by the project owner from "الأسطى / El Osta" to "جاتا6 المصرية", and on 14 Dec 2026 to "جاتا بالمصري". The name is used in the app label under the launcher icon, the title screen and the phone's About screen.
- Former hero character "James" (unity/Assets/Game/james/Jg.glb, no longer used as the hero from update 2.0) and the hero's animations (Idle, Walk, Run, Punch, Kick, still used): Mixamo / Adobe. Free with an Adobe ID, royalty-free, commercial use allowed in games. The raw files must not be redistributed standalone.
- Hero character (unity/Assets/Game/mike/Mike.glb, source files in tools/models/mike_alger/: scene.gltf, scene.bin, textures/MikeAlger_Material_baseColor.jpeg, license.txt): "Rigged T-Pose Human Male w 50 Face Blendshapes" by Mike Alger (https://sketchfab.com/mikealger), https://sketchfab.com/3d-models/rigged-t-pose-human-male-w-50-face-blendshapes-cc7e4596bcd145208a6992c757854c07, licensed under CC BY 4.0 (http://creativecommons.org/licenses/by/4.0/). It is a scan of the author himself, scanned by Doob and rigged by High Fidelity. Changed for this project by tools/convert_mike_alger.py: bones renamed to the Mixamo names the game uses, each bone turned in its rest pose to match the hero's rig (the mesh is unchanged), texture packed into one file. Downloaded by the project owner on 20 Dec 2026. The player's hero from update 2.0.
- Sports car (unity/Assets/Game/v2/nsx.gltf, nsx.bin, nsx_Material.009_baseColor.jpeg, nsx_Material.011_baseColor.png, nsx_Material.011_normal.png, nsx_Material.016_baseColor.jpeg; source files in tools/models/honda_nsx_1990/: scene.gltf, scene.bin, textures/, license.txt): "Honda NSX 1990" by Lexyc16 (https://sketchfab.com/Lexyc16), https://sketchfab.com/3d-models/honda-nsx-1990-1cc15628a00a4739a6b6c01128927c8d, licensed under CC BY 4.0 (http://creativecommons.org/licenses/by/4.0/). The author states on the model page that it was made in Blender 2.90. Changed for this project by tools/convert_nsx.py: scaled to 4.40 m, parts and wheels laid out the way the game's cars are, materials renamed, the showcase ground planes and the pop-up headlamp animation left out. Downloaded by the project owner on 20 Dec 2026. The design of the car belongs to Honda; the "NSX" lettering on its number plates is part of the model.
- Pedestrian characters: Mixamo (Remy, Kate, Megan, Alex) plus their animations. Same Mixamo terms as above.
- Launcher icon picture (tools/icon_src/cairo_sunset_hero.png, a young man with a Cairo taxi, the Cairo Tower and the pyramids at sunset): made and supplied by the project owner, Mahmoud Saeid, on 14 Dec 2026, from an image prompt written for him in this project; the image tool he used is not recorded here. It contains no GTA artwork and no logos. Owner: Mahmoud Saeid. The Android icon files made from it by tools/user_icon.py (no other artwork added): unity/Assets/Icons/icon_1024.png, icon_round.png, adaptive_fg.png, adaptive_bg.png. They replace the earlier generated skyline icon (tools/mkicon.py, tools/icon.py), which is no longer used.
- Front menu pictures (unity/Assets/Resources/Menu/): menu_art.jpg is the owner's icon picture above (tools/icon_src/cairo_sunset_hero.png) with its dark rounded corners filled in by tools/menu_art.py, shown full screen behind the menu. menu_logo.png, the «جاتا بالمصري» logo, is drawn for this project by tools/menu_art.py (gold lettering, outline and red band, no third-party artwork); released with the rest of the project under CC BY-SA 4.0. Its lettering is set in Lalezar (unity/Assets/Game/f/lalezar.ttf, SIL Open Font License 1.1, Copyright 2015 The Lalezar Project Authors, https://github.com/BornaIz/Lalezar; licence text in unity/Assets/Game/f/lalezar.OFL.txt), downloaded from the Google Fonts repository.
- Title-screen wordmark (used only if the logo picture is missing): drawn for this project by a small Python/Pillow script (Arabic wordmark in Noto Kufi Bold). No third-party artwork. Released with the rest of the project under CC BY-SA 4.0.
- Font: Noto Kufi Arabic (SIL Open Font Licence 1.1), Google / Noto Project.
- Streets, buildings, signs and textures: generated in code for this project.
- Road surface detail (unity/Assets/Game/tex/asphalt_detail_orm.png, added for update 1.1): stones, grain, cracks, patches and stains of the asphalt, drawn from noise by tools/asphalt_detail.py for this project; no photographs or third-party textures. Owner: Mahmoud Saeid. Released with the rest of the project under CC BY-SA 4.0.
- Engine: Godot 4.4 (MIT).
- Vehicles (taxi, microbus, tuktuk, sedan, hatchback, compact, police car): Grab3D, https://grab3d.com/models/vehicles/ - CC0 1.0 Universal Public Domain Dedication (no attribution required, commercial use allowed). Each model file carries its own LICENSE.txt: assets/v2/<name>.LICENSE.txt. Files used: 1990s-taxi.glb, 1990s-minivan.glb, tuk-tuk.glb, 1990s-sedan.glb, 1990s-hatchback.glb, 1990s-compact-car.glb, 1990s-police-car.glb. Grab3D states the geometry and textures are procedural (Blender scripts), not generative-AI output. The taxi's two-tone paint is a modification of the body mesh for this project.
- Egyptian police car (unity/Assets/Game/v2/egy-police.gltf, egy-police.bin, egy-police.LICENSE.txt; source tools/models/Egyptian_Police_Car.glb): made by Mahmoud Saeid himself in Blender (confirmed 16 Dec 2026). Owner: Mahmoud Saeid. Released with the rest of the project under CC BY-SA 4.0. Converted by tools/convert_egy_police.py (names and root rotation only). Since update 1.1 it is the police car in the game; modern-police stays in v2/ for going back.
- Modern cars (unity/Assets/Game/v2/modern-<kind>.gltf, .bin, _body_pbr_albedo.jpg, _lights.png, _tire_x_albedo.png, for kind = sedan, taxi, police, hatch, compact, microbus, tuktuk; the taxi also has modern-taxi_sign_glow_x_albedo.png): original models made for this project in Blender 5 entirely by script (tools/blender/build_car.py with tools/blender/cars.py, bake_body.py, make_text.py, export_sedan.py), with no third-party geometry, textures or brand logos. Owner: Mahmoud Saeid. Released with the rest of the project under CC BY-SA 4.0. Each has its own modern-<kind>.LICENSE.txt. The Arabic lettering baked into the taxi roof sign ("تاكسي") and the police doors ("شرطة") is set in Cairo (unity/Assets/Game/f/cairo.ttf, SIL Open Font License 1.1, The Cairo Project Authors). They replace the Grab3D 1990s cars in the game; the old Grab3D files stay in v2/ for going back.
- Landmarks (unity/Assets/Game/v2/lm/: lm-pyramid-khufu, lm-pyramid-khafre, lm-pyramid-menkaure, lm-cairo-tower and lm-sphinx, each .gltf + .bin; textures lm_blocks.png, lm_granite.png, lm_tread.png, lm_casing.png, lm_granite_smooth.png, lm_sand.png, lm_concrete.png, lm_glass.png, lm_sign.png, lm_sphinx.png, lm_sphinx_head.png): the three Giza pyramids, the Sphinx and the Cairo Tower, original models made for this project in Blender 5 entirely by script (tools/blender/build_landmarks.py), with every texture drawn by tools/blender/landmark_tex.py from noise; no third-party geometry, textures or photographs. Owner: Mahmoud Saeid. Released with the rest of the project under CC BY-SA 4.0; see v2/lm/LICENSE.txt. The tower's entrance sign ("برج القاهرة", lm_sign.png) is set in Cairo (unity/Assets/Game/f/cairo.ttf, SIL Open Font License 1.1, The Cairo Project Authors). They replace the dump's cone pyramids, its box Sphinx and its box-and-ring tower.

## Audio (assets/sfx/)
All sourced from OpenGameArt.org, downloaded and converted to mono Ogg Vorbis for the game.
- street.ogg - "City Ambience - Traffic - Street - Cars and Tram" by Gregor Quendel, CC BY-SA 4.0. https://opengameart.org/content/free-general-ambience-sounds
- crowd.ogg - "Crowd Shouting/Speaking Ambience" by StarNinjas, CC0. https://opengameart.org/content/crowd-shoutingspeaking-ambience
- horn.ogg - "Car Signal" (car2.wav) by Yaroslav_Novikov, CC0. https://opengameart.org/content/car-signal
- siren.ogg - "Sirens and Alarm Noise" by aquinn, CC0. https://opengameart.org/content/sirens-and-alarm-noise
- engine.ogg - "Car Engine Loop 96kHz, 4s" by qubodup, CC BY 3.0 (also offered under GPL 3.0). https://opengameart.org/content/car-engine-loop-96khz-4s
- punch.ogg - "37 hits/punches" (hit.mp3, trimmed), CC0. https://opengameart.org/content/37-hitspunches
- kick.ogg, hit2.ogg - "75 CC0 breaking / falling / hit sfx" by rubberduck, CC0. https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx
- adhan.ogg - "Adhan" by Aishatu98, CC0 1.0. Downloaded from Wikimedia Commons: https://commons.wikimedia.org/wiki/File:Adhan.ogg (original: https://upload.wikimedia.org/wikipedia/commons/e/e7/Adhan.ogg). Played once at sunset in game as the call to prayer.
- step1.ogg, step2.ogg - "100 CC0 SFX #2" by rubberduck, CC0. https://opengameart.org/content/100-cc0-sfx-2

## Removed: files with no provenance line (2 Dec)

1.4 MB of art was in the project with no record of where it came from. It has been deleted and every
surface that used it now has a procedural material generated in code, so the game carries no asset it
cannot credit. Nothing in this section is in the build.

| Removed file | Was used for | Replaced by |
| --- | --- | --- |
| assets/t/sky.jpg | panoramic sky | `ProceduralSkyMaterial` in `_env()`, desert palette, sun disc |
| assets/t/asphalt.jpg | road surface | `make_asphalt()`, seeded aggregate and chips |
| assets/t/plaster.jpg | facade detail layer | `make_plaster()` |
| assets/t/facade_a.jpg, facade_b.jpg | building facades | `make_facade()`, the procedural facade builder that was already in the project |
| assets/t/shutter.jpg | shop shutters | procedural louvre slats and rust streaks in `make_shop()` |
| assets/t/bark.jpg | tree trunks | `make_bark()`, vertical grain streaks |
| assets/t/foliage.jpg | tree crowns | `make_foliage()`, mottled leaf clusters |
| assets/boss/Boss.gltf, buffer.bin, Boss_diffuse.jpg, Boss_normal.jpg | the boss character | the credited Mixamo `assets/c/suit.glb`, same rig and bone posing |


Everything else in assets/ has a named source above, or is procedural code in main.gd.

assets/c (casual_2, casual_hoodie, punk, suit, worker and the A_* animation clips) are Mixamo
characters, recorded as such in ASSETS.md at download time, and fall under the same Mixamo terms
as the other characters. There is no page URL for them because Mixamo has no per-asset page.

## Lion statue (Qasr el-Nil bridge)

- File: `assets/models/lion_statue.glb` (1,263,632 bytes, glTF 2.0, 13,908 triangles, 13 meshes, one material with a 2048 px sandstone texture).
- Title: "Lion statue" (seated lion on a chamfered socle).
- Author: Innerscene Corp (innerscene.com), built from MakeHuman/MPFB CC0 assets.
- Licence: CC0 1.0 Universal (public domain dedication). The GLB's own `asset.copyright` field states the dedication in full.
- Source: https://www.innerscene.com/tools/library/3d-parts/lion-statue-6115b7b8
- Downloaded 2 December 2026. No credit is required by the licence; it is credited here anyway.
- Not yet placed in the scene.

## Sky HDRI

- File: `assets/sky/aristea_1k.hdr` (1,453,254 bytes, 1k equirectangular HDR).
- Title: "Aristea Wreck (Pure Sky)".
- Authors: Greg Zaal (original), Jarod Guest (sky edits).
- Licence: CC0 1.0 Universal (public domain). https://polyhaven.com/license
- Source: https://polyhaven.com/a/aristea_wreck_puresky
- Downloaded 2 December 2026; md5 af70994dfdd8a5d6850665540a637c31 matches the md5 Poly Haven publishes for that file.
- Rendered through `assets/sky/panorama_sky.gdshader`, which samples the panorama above the horizon and blends to a warm desert horizon colour below it, because the HDRI's own lower hemisphere is a grey gradient that showed as a blue wash over open ground.

## Generated voice (assets/sfx/voice/)
Text-to-speech lines generated for this project. No third-party recording and no attribution is owed for them; they are not CC-licensed files.
- cop1.ogg - police bark, "اقف مكانك يا واد هنجيبك"
- cop2.ogg - police bark, "شايفك يا ولد، اقف مكانك"
- npc1.ogg - punched man, "ايه ده يا مجنون؟ انت عبيطي"
- npc2.ogg - punched man, "انت مالك يا ابني؟"
- vend1.ogg - kiosk vendor, "فول وطعمية، فول وطعمية سخنة"
- vend2.ogg - kiosk vendor, "اتفضل يا بيه، فول ولا طعمية؟"
- vend3.ogg - kiosk vendor, "الطعمية لسه طالعة سخنة من الزيت"
- vend4.ogg - kiosk vendor, "تعالى يا باشا، أحلى فول في الحي"
- taxi1.ogg - taxi driver, "رايح فين يا باشا؟"
- taxi2.ogg - taxi driver, "الشوارع زحمة النهاردة، اقعد مستريح"
- taxi3.ogg - taxi driver, "أنا واخد طريق تاني أسرع، متقلقش"
- taxi4.ogg - taxi driver, "العربية مكيفة يا بيه، ارتاح"
- assets/sfx/boom.ogg: generated for this project with ffmpeg (filtered noise burst). No third-party material.
- assets/sfx/music_calm.ogg, assets/sfx/music_chase.ogg: original music bed synthesised for this project by a Python script (plucked Hijaz-scale phrase, bass, darbuka-style hits). No samples, no third-party material. Released under CC BY-SA 4.0 with the rest of the project.
- assets/signs/sign_*.png (16 files): AI-generated image created for this project, no third-party attribution.
- assets/f/cairo.ttf (Cairo, The Cairo Project Authors) and assets/f/amiri_b.ttf (Amiri Bold, The Amiri Project Authors): SIL Open Font License 1.1, from https://github.com/google/fonts (ofl/cairo, ofl/amiri). Used for in-world landmark and shop lettering.
- unity/Assets/Game/trees/tree_ficus_round.gltf, tree_ficus_broad.gltf (with their .bin, tree_leaf_atlas.png and tree_bark.png): the street ficus trees and their leaf and bark atlases, geometry and textures generated procedurally for this project. No third-party material.

## Microsoft Rocketbox avatars (unity/Assets/Game/rb/)
The game's cast besides the hero (from version 1.6): المعلم صقر, الباشا زكي, نور, the police, the detectives, the pasha's guards, the thief and his gang, and the people in the street.
- Author: Microsoft (Microsoft Rocketbox Avatar Library). https://github.com/microsoft/Microsoft-Rocketbox
- Licence: MIT License, Copyright (c) 2020 Microsoft. The licence text is kept next to the files in `unity/Assets/Game/rb/LICENSE.txt`.
- Changes made for this project: the 2048 TGA textures were converted to JPEG (colour and normal maps) and PNG (opacity maps); only the high-detail mesh of each FBX is used; on Police_Male_03 the English word POLICE on the cap, chest badge and back of the vest was painted over with the Arabic word «شرطة» (files `m172_head_color.jpg`, `m172_body_color.jpg`). The walk, run and idle takes were retargeted onto each avatar in the editor.
- Files (each folder holds the avatar's `.fbx` and its `*_color.jpg`, `*_normal.jpg` and, where it has one, `*_opacity.png`):
  - `Business_Male_02/`: Business_Male_02.fbx m008_body_color.jpg m008_body_normal.jpg m008_head_color.jpg m008_head_normal.jpg m008_opacity_color.png
  - `Business_Male_04/`: Business_Male_04.fbx m015_body_color.jpg m015_body_normal.jpg m015_head_color.jpg m015_head_normal.jpg
  - `Construction_Male_02/`: Construction_Male_02.fbx m101_body_color.jpg m101_body_normal.jpg m101_head_color.jpg m101_head_normal.jpg m101_helmet_color.jpg m101_helmet_normal.jpg
  - `Delivery_Male_01/`: Delivery_Male_01.fbx m112_body_color.jpg m112_body_normal.jpg m112_head_color.jpg m112_head_normal.jpg
  - `Female_Adult_02/`: Female_Adult_02.fbx f002_body_color.jpg f002_body_normal.jpg f002_head_color.jpg f002_head_normal.jpg f002_opacity_color.png
  - `Female_Adult_06/`: Female_Adult_06.fbx f202_body_color.jpg f202_body_normal.jpg f202_head_color.jpg f202_head_normal.jpg f202_opacity_color.png
  - `Female_Adult_10/`: Female_Adult_10.fbx f201_body_color.jpg f201_body_normal.jpg f201_head_color.jpg f201_head_normal.jpg f201_opacity_color.png
  - `Male_Adult_02/`: Male_Adult_02.fbx m003_body_color.jpg m003_body_normal.jpg m003_head_color.jpg m003_head_normal.jpg m003_opacity_color.png
  - `Male_Adult_07/`: Male_Adult_07.fbx m013_body_color.jpg m013_body_normal.jpg m013_head_color.jpg m013_head_normal.jpg m013_opacity_color.png
  - `Male_Adult_14/`: Male_Adult_14.fbx m012_body_color.jpg m012_body_normal.jpg m012_head_color.jpg m012_head_normal.jpg
  - `Male_Adult_15/`: Male_Adult_15.fbx m204_body_color.jpg m204_body_normal.jpg m204_head_color.jpg m204_head_normal.jpg
  - `Male_Adult_18/`: Male_Adult_18.fbx m023_body_color.jpg m023_body_normal.jpg m023_head_color.jpg m023_head_normal.jpg
  - `Police_Male_03/`: Police_Male_03.fbx m172_body_color.jpg m172_body_normal.jpg m172_equipment_color.jpg m172_equipment_normal.jpg m172_head_color.jpg m172_head_normal.jpg
  - `_anim/`: f_idle_neutral_01.fbx f_run_neutral_01.fbx f_walk_neutral_01.fbx m_idle_neutral_01.fbx m_run_neutral_01.fbx m_walk_neutral_01.fbx
