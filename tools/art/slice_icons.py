"""Cuts the Scenario icon sheet (4 columns, augments in a fixed order) into one square icon per augment."""
import sys
from PIL import Image

src, out_dir = sys.argv[1], sys.argv[2]
COLUMNS = 4
SIZE = 256
PADDING = 0.06  # empty margin around each icon, as a fraction of the icon size
# Order the sheet was generated in (docs/GDD.md §4.6 ids).
IDS = ["heavy", "power_up", "knockback", "cushion",
       "last_stand", "rope", "corner_world", "mirror",
       "freeze", "brake", "jinbo", "steal",
       "copy"]

sheet = Image.open(src).convert("RGBA")
cell = sheet.width // COLUMNS
for i, augment_id in enumerate(IDS):
    x, y = (i % COLUMNS) * cell, (i // COLUMNS) * cell
    piece = sheet.crop((x, y, x + cell, y + cell))
    box = piece.getbbox()
    if box is None:
        raise SystemExit(f"empty cell for {augment_id}")
    piece = piece.crop(box)
    side = int(max(piece.size) * (1 + PADDING * 2))
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(piece, ((side - piece.width) // 2, (side - piece.height) // 2))
    square.resize((SIZE, SIZE), Image.LANCZOS).save(f"{out_dir}/icon_{augment_id}.png")
    print(augment_id, box)
