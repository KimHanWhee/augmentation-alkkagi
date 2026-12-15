"""Draws the aiming arrow sprite: white fill, navy outline, pointing right, sliceable.

usage: python tools/art/make_aim_arrow.py <out.png>

The left 110px (rounded tail) and the right 248px (head) are the sprite's slice borders; the shaft between them
is uniform, so the game stretches it to any length (ShootController, SpriteDrawMode.Sliced).
"""
import sys
from PIL import Image, ImageDraw

W, H = 768, 192
SS = 4  # supersampling
NAVY = (31, 43, 82, 255)
WHITE = (255, 255, 255, 255)
OUTLINE = 14
ROUND = 6
CY = 96
SHAFT_HALF = 28
TAIL_X = 60
HEAD_BASE_X = 560
HEAD_TIP_X = 720
HEAD_HALF = 70


def shape(draw, grow, color):
    s = SS
    r = (SHAFT_HALF + grow) * s
    # Tail cap and shaft.
    draw.ellipse([(TAIL_X * s - r), (CY * s - r), (TAIL_X * s + r), (CY * s + r)], fill=color)
    draw.rectangle([TAIL_X * s, CY * s - r, (HEAD_BASE_X + 4) * s, CY * s + r], fill=color)
    # Head: the triangle plus a stroke of `grow` around it rounds its corners.
    tri = [(HEAD_BASE_X * s, (CY - HEAD_HALF) * s), (HEAD_TIP_X * s, CY * s), (HEAD_BASE_X * s, (CY + HEAD_HALF) * s)]
    draw.polygon(tri, fill=color)
    w = grow * 2 * s
    draw.line(tri + [tri[0]], fill=color, width=w, joint="curve")
    for x, y in tri:
        draw.ellipse([x - grow * s, y - grow * s, x + grow * s, y + grow * s], fill=color)


def main():
    out = sys.argv[1]
    img = Image.new("RGBA", (W * SS, H * SS), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    shape(draw, ROUND + OUTLINE, NAVY)
    shape(draw, ROUND, WHITE)
    img = img.resize((W, H), Image.LANCZOS)
    img.save(out)


if __name__ == "__main__":
    main()
