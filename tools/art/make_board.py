"""Wood texture + an exact grid. Pass GameConfig's board half size (default 4). Lines are 0.6 apart
(half the 1.2 stone spacing), centered, ending at least 0.4 inside the edge: half 4 -> 13 lines, half 5 -> 15."""
import sys
from PIL import Image, ImageDraw, ImageEnhance

src, dst = sys.argv[1], sys.argv[2]
HALF = float(sys.argv[3]) if len(sys.argv) > 3 else 4.0
SIZE = 1024
BOARD_UNITS = HALF * 2
SPACING_UNITS = 0.6
EDGE_MARGIN = 0.4          # the outermost line stays this far inside the board edge
LINES_EACH_SIDE = int((HALF - EDGE_MARGIN) / SPACING_UNITS + 1e-6)
STAR = LINES_EACH_SIDE - 3  # star points on the 4th line from the edge, like a Go board
STAR_STEPS = (-STAR, 0, STAR)
LINE_COLOR = (120, 78, 40, 210)
LINE_WIDTH = 3
STAR_RADIUS = 7
EDGE_TRIM = 8              # the generated texture has a thin bevel on its border
GRAIN_CONTRAST = 0.55      # soften the grain so the grid reads first
BRIGHTNESS = 1.06

wood = Image.open(src).convert("RGB")
w, h = wood.size
wood = wood.crop((EDGE_TRIM, EDGE_TRIM, w - EDGE_TRIM, h - EDGE_TRIM)).resize((SIZE, SIZE), Image.LANCZOS)
wood = ImageEnhance.Contrast(wood).enhance(GRAIN_CONTRAST)
wood = ImageEnhance.Brightness(wood).enhance(BRIGHTNESS)

board = wood.convert("RGBA")
overlay = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
draw = ImageDraw.Draw(overlay)
ppu = SIZE / BOARD_UNITS
center = SIZE / 2
extent = LINES_EACH_SIDE * SPACING_UNITS * ppu
for k in range(-LINES_EACH_SIDE, LINES_EACH_SIDE + 1):
    p = center + k * SPACING_UNITS * ppu
    draw.line([(p, center - extent), (p, center + extent)], fill=LINE_COLOR, width=LINE_WIDTH)
    draw.line([(center - extent, p), (center + extent, p)], fill=LINE_COLOR, width=LINE_WIDTH)
for i in STAR_STEPS:
    for j in STAR_STEPS:
        if (i == 0) != (j == 0):
            continue  # 4 corner points + center, like a small Go board
        x = center + i * SPACING_UNITS * ppu
        y = center + j * SPACING_UNITS * ppu
        draw.ellipse([x - STAR_RADIUS, y - STAR_RADIUS, x + STAR_RADIUS, y + STAR_RADIUS], fill=LINE_COLOR)
board = Image.alpha_composite(board, overlay)
board.save(dst)
print("board", board.size, "line spacing px", SPACING_UNITS * ppu)
