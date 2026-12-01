# Art pipeline scripts

Post-processing for images generated with Scenario. Needs Python 3 with Pillow (`pip install pillow`).

## make_board.py
Draws the exact grid onto a grid-free wood texture and writes the board sprite.

```
python tools/art/make_board.py <wood.png> augmentation-alkkagi/Assets/_Project/Art/Match/board.png
```

The grid constants at the top match `GameConfig` defaults: board half size 4, line spacing 0.6
(half the 1.2 stone spacing), 13 lines, star points at the 3rd line from center. Change them
together with the config, and keep `spawnRowOffset` on a grid line (a multiple of 0.6).

## crop_stone.py
Trims a generated stone (transparent background) to the edge of the circle and squares it,
so the sprite is exactly 1 unit across in game.

```
python tools/art/crop_stone.py <stone_raw.png> augmentation-alkkagi/Assets/_Project/Art/Match/stone_white.png
```
