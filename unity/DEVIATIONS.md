# Port deviations

The Unity port reproduces the Godot game (`main.gd`, `hud.gd`, `missions.gd`) as it is, including
its layout numbers. These two places are deliberately not the same, both in the phone HUD and both
approved by the author of the game. Everything else follows the Godot source.

## 1. Map landmark labels are clamped inside the map panel

- Source: `hud.gd:323`. Each pin name is drawn in a 130 px box that starts at `pin + (-142, 6)`
  and is right-aligned when the pin is west of x = 0, so the name ends 12 px to the left of the pin.
- Effect in the Godot build: for a pin in the western third of the map the box starts left of the
  panel, and the name is cut off at the screen edge. باب زويلة does this.
- Port: same box, same alignment, same font size, but the box's left edge is clamped to stay
  inside the map area (`HudPhone.cs`, `DrawMap`).

## 2. The taxi destination list leaves room for the footer

- Source: `hud.gd:379-390` builds `min(pins.size(), 10)` rows with `rh = clamp(avail / n - 8, 38, 54)`
  where `avail = panel height - 118`, starting at the panel's top + 104, and `hud.gd:403` draws the
  footer line at the panel's bottom - 22. At 620 the rows fill the area down to 598, which is the
  footer's baseline, so the footer prints over the bottom of row ten.
- Port: the same row count and the same row height formula, with the footer's 26 px taken out of
  the row area (`avail = panel height - 144`), so the footer sits below the last row and all ten
  destinations stay on the list. Row height at 620 goes from 42.2 to 39.6, above his 38 px floor
  (`HudPhone.cs`, `TaxiRows`).
- Considered and rejected: dropping the list to nine rows. It fixes the overlap with less arithmetic
  but removes the tenth landmark (الأهرامات) from the destinations a player can call a taxi to, which
  changes what the game contains rather than how it looks.
