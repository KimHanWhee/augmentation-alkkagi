"""Cuts a Scenario icon sheet into one square icon per augment.

Default: the original 4-column sheet in the order below. A later sheet passes its own layout:
    slice_icons.py <sheet> <out_dir> <columns> <id,id,...>
"""
import sys
from PIL import Image

src, out_dir = sys.argv[1], sys.argv[2]
COLUMNS = int(sys.argv[3]) if len(sys.argv) > 3 else 4
SIZE = 256
PADDING = 0.06  # empty margin around each icon, as a fraction of the icon size
# Faint glow below this alpha doesn't count toward the icon's bounds (later sheets glow wider).
BOUNDS_ALPHA = 64
# Order the sheet was generated in (docs/GDD.md §4.6 ids).
IDS = ["heavy", "power_up", "knockback", "cushion",
       "last_stand", "rope", "corner_world", "mirror",
       "freeze", "brake", "jinbo", "steal",
       "copy"]
if len(sys.argv) > 4:
    IDS = sys.argv[4].split(",")

sheet = Image.open(src).convert("RGBA")
cell = sheet.width // COLUMNS
rows = (len(IDS) + COLUMNS - 1) // COLUMNS
cell_h = sheet.height // rows
for i, augment_id in enumerate(IDS):
    x, y = (i % COLUMNS) * cell, (i // COLUMNS) * cell_h
    piece = sheet.crop((x, y, x + cell, y + cell_h))
    box = piece.getchannel("A").point(lambda a: 255 if a >= BOUNDS_ALPHA else 0).getbbox()
    if box is None:
        raise SystemExit(f"empty cell for {augment_id}")
    piece = piece.crop(box)
    side = int(max(piece.size) * (1 + PADDING * 2))
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(piece, ((side - piece.width) // 2, (side - piece.height) // 2))
    square.resize((SIZE, SIZE), Image.LANCZOS).save(f"{out_dir}/icon_{augment_id}.png")
    print(augment_id, box)
