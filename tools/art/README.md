# Art pipeline scripts

Post-processing for images generated with Scenario. Needs Python 3 with Pillow (`pip install pillow`).

## make_board.py
Draws the exact grid onto a grid-free wood texture and writes the board sprite.

```
python tools/art/make_board.py tools/art/source/wood_raw.png augmentation-alkkagi/Assets/_Project/Art/Match/board_5.png 5
```

The last argument is the board half size; there is one board per `GameConfig` board size (`board_4` to `board_7.png`). Lines are 0.6 apart (half the 1.2 stone spacing),
the outermost one at least 0.4 inside the edge (half 4: 13 lines, half 5: 15), star points on the
4th line from the edge. Rerun it whenever the board size changes, and keep `spawnRowOffset` on a
grid line (a multiple of 0.6). `source/wood_raw.png` is the grid-free wood texture from Scenario.

## crop_stone.py
Trims a generated stone (transparent background) to the edge of the circle and squares it,
so the sprite is exactly 1 unit across in game.

```
python tools/art/crop_stone.py <stone_raw.png> augmentation-alkkagi/Assets/_Project/Art/Match/stone_white.png
```

## slice_icons.py
Cuts the Scenario icon sheet (4 columns, 13 augments in the order listed in the script) into
square 256px icons named `icon_<augment id>.png`. The Augment Asset builder wires them by id.

```
python tools/art/slice_icons.py tools/art/source/icons_sheet.png augmentation-alkkagi/Assets/_Project/Art/Icons
```

A new augment needs a new icon: generate a sheet in the same style (same prompt wording, transparent
background) and pass its column count and ids:

```
python tools/art/slice_icons.py tools/art/source/icons_sheet_2.png augmentation-alkkagi/Assets/_Project/Art/Icons 3 hawaii,domain,energy_wave
```

Later sheets so far: `icons_sheet_2.png` (hawaii, domain, energy_wave), `icons_sheet_3.png`
(dolbao, talk, tasty_hand) and `icons_sheet_4.png` (misdirection, in_the_zone, iron_heart, ignite_pass,
meteor_jam: 2 rows), all 3 columns, and `icons_sheet_5.png` (2 columns: level_up, late_right). Sheet 5 used `Art/Icons/icon_iron_heart.png` as the style reference. `icons_sheet_6.png` (3 columns: absorb, kings_return, portal) used the same reference; the cape of kings_return crosses into the first cell, so the first two were cut at the empty gap (x = 470) instead of the cell edge.

## Portal (포탈)
`source/portal_raw.png` is the Scenario output (white swirl with navy outlines, `effect_zone.png` as reference). It is trimmed
to the circle, the halo outside the outline is cut with a circular mask, and it is resized to 512px into `Art/Effects/effect_portal.png`;
the game tints it with the portal owner's color.

## Zone circle (영역전개)
`source/zone_circle_raw.png` is the Scenario output (white circle with navy outlines, transparent). It is
resized to 512px into `Art/Effects/effect_zone.png`; the game tints it with the zone owner's stone color.

## Emotes
`source/emotes_sheet.png` is the Scenario output: five white go-stone faces in one row on a transparent background
(thumbs, laugh, angry, beg, snicker). Each is cut on the empty columns between them, trimmed to its visible
pixels, padded square and saved at 256px as `Art/Emotes/emote_<id>.png`.

Later: `source/emotes_sheet_2.png` and `emotes_sheet_2_alt.png` are two Scenario takes (GPT Image 2.5 Flare, the first
sheet as style reference) of the same pair, sweating/glancing and sticking the tongue out. `sweat` is cut from the left
face of `emotes_sheet_2.png`, `tongue` from the right face of `emotes_sheet_2_alt.png`, the same way, except that the
trim ignores nearly clear pixels (alpha 32 or less: those sheets carry faint specks that otherwise shrink the face) and
the result is scaled to 240px inside the 256px square, to match the margin of the first five.

## Aim arrow

`Art/Match/aim_arrow.png` is drawn by `make_aim_arrow.py` (white fill, navy outline, pointing right), not by
Scenario. The left 110px (tail) and the right 248px (head) are the sprite's slice borders, so the shaft stretches
with shot power; `GameSceneBuilder.LoadAimArrow` sets the borders, pixels per unit and full-rect mesh on import.
The game tints it white → orange → red by power (`AimIndicator`).
