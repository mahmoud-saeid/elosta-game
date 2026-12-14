# HANDOFF — جاتا6 المصرية (Gata 6 Egyptian)

Written for someone who has never seen this project. Read this before touching anything.

## What this is

An original Egyptian GTA-style open-world game for Android, built in Godot 4.4.1. It is a single
Godot project that exports a real, installable debug APK. It is NOT for store publishing.

- Game title (in game, in the title screen, and on the Android launcher): `جاتا6 المصرية`
- Package name: `com.elosta.game`
- Everything in it is either original, CC0, or CC BY-SA. See Licences below.

## Where things are

The project lives on the build machine at `/tmp/proj`. It is NOT in a git repo. Treat `/tmp` as
temporary: if the machine is rebuilt, the project is gone. `elosta_source.zip` (attached to the
reports and in `/downloads`) is the portable copy: it contains the project minus the .godot cache,
minus the .glb character/car models and their .bin buffers, and minus `assets/h` and `assets/c`.
Those model files are deliberately excluded because they are large and are not ours to
redistribute. Without them the project opens but characters and cars are missing.

Toolchain on the build machine:

- Godot 4.4.1: `/tmp/Godot_v4.4.1-stable_linux.x86_64`
- JDK 17: `/tmp/jdk`
- Android SDK with build-tools 34.0.0: `/tmp/android-sdk`
- Debug keystore: `/tmp/elosta/debug.keystore`

The machine has no GPU. Rendering uses the `gl_compatibility` renderer under Xvfb. Frame rate there
is meaningless; judge cost by draw calls and primitive counts instead.

## Build and export

Export the APK:

    /tmp/Godot_v4.4.1-stable_linux.x86_64 --headless --path /tmp/proj \
        --export-debug Android /tmp/elosta_new.apk
    cp /tmp/elosta_new.apk /downloads/elosta_game.apk

Verify it is a real, signed APK and that the label is right:

    /tmp/android-sdk/build-tools/34.0.0/apksigner verify /tmp/elosta_new.apk
    /tmp/android-sdk/build-tools/34.0.0/aapt dump badging /tmp/elosta_new.apk | grep application-label

The Android app label lives in `export_presets.cfg` under `package/name`, not only in
`project.godot` under `config/name`. Changing only `project.godot` leaves the old label on the
device. Change both.

Rebuild the source zip:

    rm -rf /tmp/pack && mkdir -p /tmp/pack
    cp -a /tmp/proj /tmp/pack/elosta
    cd /tmp/pack/elosta
    rm -rf .godot
    find . -name "*.glb" -delete
    rm -rf ./assets/h ./assets/c
    find . -name "*.bin" -delete
    cd /tmp/pack && tar czf /downloads/elosta_source.zip elosta

## Taking screenshots without a display

The main scene reads environment variables in `_ready()` so a shot can be composed without
touching code. Run:

    SHOT="camx,camy,camz,lookx,looky,lookz" SHOTFOV=58 SHOTNAME=myname TOD=0.35 \
      timeout 90 xvfb-run -a -s "-screen 0 1300x740x24" \
      /tmp/Godot_v4.4.1-stable_linux.x86_64 --path /tmp/proj \
      --rendering-driver opengl3 --resolution 1280x720

- Output lands at `/tmp/shot_<SHOTNAME>.png`.
- `TOD` is time of day, 0..1: 0.25 sunrise, 0.5 noon, 0.75 sunset, 0.95 late night.
- Setting `SHOT` also turns the title screen off unless you also set `SHOTTITLE=1`.
- `SHOTACT` runs an action first: `cars|drvcheck|hands|phone|arrest|street|sit|snap|taxi|punch|kick|fight|lineup|wanted`.
  `SHOTPAGE` picks the phone page for `SHOTACT=phone`: `map|camera|taxi|photo|msgs|set`.
- `MAPSHOT=1` hides the HUD, raises the camera far plane to 4000 and turns fog off, for aerial shots.
- Always look at the resulting PNG. Coordinates that look right in a list are frequently wrong.

## Current state

Done and verified by rendering:

- The neighbourhood: one avenue of procedural buildings with Arabic shop signage, a cafe, a
  pharmacy, a food kiosk, a mechanic, a mosque, the player's house, traffic, pedestrians, police.
- Player: rigged character with idle/walk/run/punch/kick, a follow camera, on-screen controls.
- Driving: several vehicles with seated drivers, enter/exit, engine and horn audio, traffic.
- Phone: map, camera (saves a PNG to `user://photos/`), taxi call, photo album, messages, settings.
- Day/night cycle with the adhan, street lighting, police light bar, arrest sequence, wanted stars.
- Title screen and launcher icon. The icon's Arabic title is two lines because a single line crops
  the dot of the ج below the descender; do not collapse it back to one line.
- The landmark district: Cairo Tower (lattice shaft, gold rings, lit observation deck, crown ring),
  the Nile channel with a bridge and two lion statues, Bab Zuweila, the Citadel with the Muhammad
  Ali mosque, three pyramids and a sphinx silhouette, drivable roads between them, 11 tourists.
  Night lighting at every landmark.
- The phone map draws the whole city from the `city_map` data in `main.gd`, with the four landmarks
  pinned, and the taxi list offers them as destinations.

Pending, in the order it was asked for:

1. Before/after pair for the pale daylight look: render the approved street and the district with
   current settings, then with `Environment.fog_density` (now 0.0035) and
   `ambient_light_energy` (now 0.66) lowered. Keep the change only if the street still reads like
   the street the user approved.
2. Near-camera facades: the buildings flanking Bab Zuweila and the citadel approach are blank
   walls with a flat roof slab. They need window openings, shutters, a shopfront or an awning. The
   street's buildings already do this in `_street()` and can be copied; a texture is cheaper than
   geometry if the budget is tight.
3. Replace the box-built lions with a real CC0 or CC BY lion model if a good one can be found on
   Poly Pizza or Sketchfab. Verify the licence on the asset page, record author and licence in
   CREDITS.md, and keep the original link.
4. Nothing has been tested on a real Android device. Nobody has listened to the audio. Both are
   open risks, and both should be stated in any report that claims the build works.

## Hard rules from the user

- Original look only. No GTA assets of any kind.
- Arabic signage and Arabic UI throughout.
- `CREDITS.md` must name every asset file, its author and its licence. Keep it accurate.
- Screenshots are approved by the user BEFORE the APK is sent to him. Do not send the APK to the
  user without that approval.
- Be honest about weak points. The user checks every image himself and catches what you miss.
- APK size does not matter. Do not trade texture resolution or detail for bytes.
- Passwords never go in chat. If a CAPTCHA or security block appears, stop and report.

## Licences and third-party assets

The project is published under CC BY-SA 4.0. The CC BY-SA assets stay in; do not swap them out to
change the licence.

- Character models and animations: Mixamo (Adobe account [redacted]). Mixamo's terms allow
  use in a project but do not allow redistributing the raw animation files on their own. That is
  why the source zip excludes `assets/h`, `assets/c` and the `.glb` files.
- Vehicles: Grab3D, CC0. Pages: grab3d.com/models/vehicles/1990s-taxi, 1990s-minivan, tuk-tuk,
  1990s-sedan, 1990s-hatchback, 1990s-compact-car, 1990s-police-car.
- Adhan audio: Wikimedia Commons `File:Adhan.ogg`, CC0, uploader Aishatu98.
- Facade and sky photographic textures and any other bundled art: recorded in `CREDITS.md` with
  author and licence. `CREDITS.md` is the authority; read it before adding anything.
- The launcher icon and the title screen artwork are original, made for this project, CC BY-SA 4.0.
- The landmark district (tower, gate, citadel, pyramids, lions) is procedural geometry written in
  `main.gd`. No external asset is involved, which is why the stage 3 notes in `BUILD.md` list none.

If you add an asset, add its line to `CREDITS.md` in the same commit that adds the file. An asset
with no credit line is a bug.

## Code map

- `main.gd` — everything in the 3D world: environment, street, landmark district, characters,
  vehicles, police, arrest, phone logic, input. Large by design; the district lives under the
  "landmark district" comment block.
- `hud.gd` — all 2D drawing: HUD, phone pages, title screen, map.
- `BUILD.md` — a running log of what each stage changed.
- `CREDITS.md` — asset provenance. The authority on licences.

## Open provenance question (read this before publishing anything)

Three sets of files in the project have no record of where they came from, so they cannot be
credited, which breaks the user's rule that every asset file is named with its author and licence.
I searched my own asset log (ASSETS.md) and the full build transcript and found no source for them.
Do not invent one.

| Path | Bytes | What it is | Decision needed |
| --- | --- | --- | --- |
| assets/boss/Boss.gltf + buffer.bin + Boss_diffuse.jpg + Boss_normal.jpg | ~904 KB total | The boss character model | Find the real source and licence, replace it with a Mixamo character like the pedestrians, or remove the boss |
| assets/t/*.jpg - asphalt, bark, facade_a, facade_b, foliage, plaster, shutter, sky | ~528 KB total (individually 7 to 141 KB) | The photographic textures behind the facades, road, foliage, sky and shutters | Replace with known-licence textures (Poly Haven and ambientCG are both CC0) or drop them: the procedural generators `make_facade()`, `make_shop()` and `make_asphalt()` in main.gd already produce textures, and `_env()` has a procedural sky behind the `NOTEX` switch |

Together about 1.4 MB of art with no provenance line.

assets/c is NOT in this list: ASSETS.md recorded those as Mixamo characters when they were
downloaded, and Mixamo has no per-asset page, so there is no URL to cite.

CREDITS.md carries the same three files in an "Unresolved provenance" section so nobody mistakes
the project for fully cleared.

## Regenerating the icon

The front menu (14 Dec 2026) shows the owner's picture full screen behind it and a drawn logo at the
top of the menu column (`HudMenuArt.cs`, two quads on the UI layer: the art before the glyph mesh,
render queue 3999, the logo after it, 4001). Only the front menu shows the art; the pause menu keeps
the game behind it. `python3 tools/menu_art.py` rebuilds both pictures in `Resources/Menu/`.

Since 14 Dec 2026 the launcher icon is the owner's own picture, `tools/icon_src/cairo_sunset_hero.png`
(it arrives with rounded corners and near-black outside them). `python3 tools/user_icon.py [preview_dir]`
fills the corners for the adaptive layers, makes them see-through for the legacy icon, cuts the round
icon, and writes the four files in `unity/Assets/Icons/`. To change the icon, replace that picture and
run it again. The older generator below is kept only for history.

The icon is generated, not hand-drawn. The generator is now inside the project at
`tools/mkicon.py` (Python 3 with Pillow and raqm for Arabic shaping). Run it from anywhere; it
writes `icon.png`, `icon_fg.png`, `icon_bg.png` and the preview PNGs. Keep the title on two lines:
a single line crops the dot of the ج below the descender, which is how the "حاتا6" bug happened.

## Citadel materials (2 Dec, latest)

- The citadel is built in `_citadel()` in `main.gd`. It now uses three helpers defined just above `_ramp()`: `make_masonry()` (procedural 256 px ashlar texture, generated at load, seamless across the tile edge), `mat_stone(col, tiling, off)` (that texture, triplanar) and `box_tex()` (the textured twin of `box()`).
- `make_leadtex()` / `mat_lead(col)` give the domes a weathered lead material. They are the same dome meshes as before; only the material changed.
- Albedos here are deliberately about half what looks right on paper: sun 0.88 + sky ambient 0.66 push any flat surface above ~0.45 albedo into white through the filmic curve. Flat colour boxes are the worst offenders because they have no texture multiplying them down.
- Do NOT try to fix pale surfaces with fog or ambient. That was measured: fog_density 0.0018 with ambient 0.50 against 0.0035 / 0.66 changed nothing on the street and nothing on the district. The pair was rejected to protect the approved street look, so the global lighting is untouched. Fix pale surfaces by lowering that object's own albedo or giving it a texture.
- Thin geometry reads as debug lines. 0.07 m and 0.08 m strips laid on a wall face caught the sun and looked like a yellow gizmo; they were removed rather than darkened.

## Lion statue asset (2 Dec)

- `assets/models/lion_statue.glb`: seated lion on a socle, CC0, Innerscene. Full entry in CREDITS.md. Downloaded and licence-checked, not yet placed in the scene and not yet inspected in a render.
- Intended use: the pair of lions at the Qasr el-Nil bridge end of the corniche.

## Uncredited art removed (2 Dec, latest)

- `assets/t/` and `assets/boss/` are deleted. Nothing in the project is now without an author and a licence in CREDITS.md.
- Every surface that used those files has a procedural replacement: `make_asphalt()`, `make_plaster()`, `make_bark()`, `make_foliage()`, the existing `make_facade()` and `make_shop()` for facades and shutters, and `ProceduralSkyMaterial` for the sky.
- The boss is now `assets/c/suit.glb` (Mixamo, credited). It keeps the same `mixamorig` bone posing code, so the arm pose hook (BANG / BAX) still works.
- The `NOTEX` environment switch is now meaningless for these surfaces: the procedural path is the only path. Do not re-add photo textures unless the file has a named author and licence.
- Visual cost, measured against the previous build: the sky is a clean gradient instead of a photographic cloud panorama. That is the one visible loss. If a photographic sky is wanted back, it has to come from a credited source (Poly Haven HDRIs are CC0 and Godot loads .hdr), not from the old file.
