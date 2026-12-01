import sys
from PIL import Image
STONE_SIZE = 256  # plenty for a stone that is ~60px on screen
src, dst = sys.argv[1], sys.argv[2]
img = Image.open(src).convert("RGBA")
alpha = img.split()[3].point(lambda a: 255 if a > 40 else 0)
box = alpha.getbbox()
img = img.crop(box)
side = max(img.size)
square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
square.paste(img, ((side - img.size[0]) // 2, (side - img.size[1]) // 2))
square = square.resize((STONE_SIZE, STONE_SIZE), Image.LANCZOS)
square.save(dst)
print(src.split("/")[-1], "bbox", box, "->", square.size)
