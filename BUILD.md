# BUILD - جاتا6 المصرية (Gata 6 Egyptian) prototype (Godot 4.4.1, Android)

## What this is
A single-street Egyptian action prototype. Godot 4.4.1, GL Compatibility renderer, portrait of a Cairo/Giza side street ("حي الباشوات"), a drivable fleet (taxi, microbus, tuktuk, sedan, hatchback, compact, police car), pedestrians, a fight system, a wanted/heat system with police cars and an arrest, a working in-game phone (map with the player position and landmarks, camera that saves photos, taxi call), a title screen, and a full day/night cycle with the adhan at sunset.

## Toolchain used for the last build
- Godot 4.4.1 stable, linux x86_64 binary.
- JDK 17 (export needs 17, not 21).
- Android SDK with build-tools and platform 34.
- Debug keystore at /tmp/elosta/debug.keystore (debug builds only; not for a store).

## Exact export command
    /tmp/Godot_v4.4.1-stable_linux.x86_64 --headless --path /tmp/proj \
        --export-debug Android /tmp/elosta_new.apk

Export preset is in export_presets.cfg (Android, arm64-v8a only). Re-import assets once before the first export if the .godot cache is missing:

    /tmp/Godot_v4.4.1-stable_linux.x86_64 --headless --path /tmp/proj --import

## Last build
- File: elosta_game.apk
- Size: 76,400,823 bytes (72.9 MB)
- 340 entries, lib/arm64-v8a/libgodot_android.so + libc++_shared.so present, debug-signed.
- Verified: the APK is a valid zip, the arm64 libraries are inside, and every asset (models, textures, all ogg files including adhan.ogg) is packed.
- NOT verified: it has never been installed or run on a phone or tablet. No device test, no emulator test. Treat the build as unverified until someone installs it.

## QA state
- Scripts compile with no errors; the game boots and renders in the Godot editor and headless render runs.
- Every screenshot reviewed for this build came from the Linux renderer (GL Compatibility, software rasterizer, no GPU). Frame rate measured there is meaningless; the useful number is the scene cost: about 1,760 draw calls and 1.5 million primitives per frame.
- Audio files load and play, but no one has listened to the mix on a phone speaker.
- Weak points kept on purpose in this prototype: buildings and signage are procedural (box geometry with generated facade textures), the car models have no steering wheel or dashboard, the arrest is a scripted moment rather than a full police AI, and the phone is a panel with static rows, not a working phone.

## Controls
- Left stick / WASD: move. Shift: run.
- J: punch. K: kick.
- E / Q: rotate camera.
- Action button: enter a car, sit, buy, and other context actions.
- P or the "موبايل" button: open and close the phone.

## Stage 3 - landmark district (procedural)
- World extended south from the old quarter: the avenue now opens onto a corniche, a Nile channel, a Gezira island, and a road network.
- Landmarks built from procedural geometry only (boxes, cylinders, hemispheres, cone-capped pyramids): Cairo Tower (lattice shaft, gold rings, observation deck, mast), the Nile bridge with two lion statues at its mouth, Bab Zuweila (two round towers, arch, minarets, wall with battlements), the Citadel (plateau, Muhammad Ali mosque with dome, semi-domes and two pencil minarets, curtain walls, walking ramp), three pyramids plus a sphinx silhouette, desert and citadel-approach buildings.
- Roads: corniche (east-west), bridge approach, island loop, desert road and pyramid link, citadel approach. Cars are kept on land by invisible barrier rectangles (car_walls) and out of the Nile by the same; the player is blocked by real collision boxes.
- Tourists: 11 extra NPCs placed at the tower plaza, the bridge, the gate, the citadel and the pyramids.
- Phone map rewritten to draw the whole city from city_map data (water, blocks, roads, pins) with the four landmarks pinned; the taxi list now offers the landmarks and sizes its rows to the screen.
- No new external assets were used for this stage, so CREDITS.md is unchanged.
done
- Night: the tower's observation-deck band and crown ring are emissive, and the gate arch has its own warm light. Both read at TOD 0.95.

## Stage 3b - facades on the district blocks
- Every corniche block and every desert block is now built by `_facade_block()`: body, procedural
  `make_facade()` texture on all four faces (no photo textures), a ground-floor shopfront band with a
  door frame, awning, sign board and Arabic shop name on the corniche side, a roof parapet, a stair
  hut and a water tank, plus a warm light over each shop.
- Bab Zuweila: wall raised to 14 m so there is a band above the arch, the arch voussoirs rebuilt at a
  tighter spacing with no gaps, the wall segments extended to close the holes beside the arch, and a
  dark sign board with the gate name on the band above the arch.

## Stage 3c - arch, citadel stairs, citadel wall
- Bab Zuweila arch rebuilt as a solid stepped spandrel over a real semicircular opening (26 slices,
  radius 5, springing at 6 m), with a separate arch ring band and a keystone. No rotated boxes, no
  gaps. The small mosque behind the gate was moved 16 m along the wall and its dome darkened,
  because the pale dome filled the arch opening when seen straight on.
- Citadel: the thin rotated ramp slab is gone, replaced by 16 solid steps that rest on the ground,
  rising to the plateau top. The north curtain wall now has a gatehouse with a real arched opening
  over the steps, plus a string course, horizontal and vertical masonry joints, and arrow slits.
- The citadel name moved onto a sign board on the wall beside the gate instead of floating in front
  of it.
- Fog / ambient experiment: `FOGDENS` and `AMBIENT` env overrides added for A/B renders. Tested
  fog 0.0018 / ambient 0.50 against the current 0.0035 / 0.66. The street is essentially unchanged
  and the district improves only slightly, so the change was NOT applied; the pale district is not
  a fog problem.

## Citadel gate: stone material (Dec 2)
- `make_masonry()` builds a 256x256 procedural ashlar texture at load (no external file, no licence question).
- `mat_stone(col, tiling)` = that texture with triplanar UVs; `box_tex()` is the textured twin of `box()`.
- Applied to: plateau block, all four curtain-wall runs, both gate towers, the arch spandrel slices, the string course, the stairs, the mosque base and the courtyard edge.
- Removed the 0.07/0.08 m joint strips and the step-edge highlight (they rendered as thin bright yellow lines across the frame).
- All citadel albedos roughly halved (wall 0.36/0.32/0.27) because flat pale surfaces were blowing out under sun 0.88 + sky ambient 0.66.
