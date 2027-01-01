"""Draws the busy landscape behind the widget preview. Usage: python3 tools/generate-backdrop.py"""
import random
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

WIDTH, HEIGHT = 720, 960
OUTPUT = Path(__file__).parent.parent / "src/ShintView.App/Assets/Backdrop.jpg"


def mix(first, second, share):
    return tuple(round(a + (b - a) * share) for a, b in zip(first, second))


def ridge(rng, base, height, step):
    points, y = [], base
    for x in range(0, WIDTH + step, step):
        y += rng.uniform(-height, height)
        y = min(max(y, base - 3 * height), base + 3 * height)
        points.append((x, y))
    return [(0, HEIGHT), *points, (WIDTH, HEIGHT)]


rng = random.Random(12)
image = Image.new("RGB", (WIDTH, HEIGHT))
pencil = ImageDraw.Draw(image)
for y in range(HEIGHT):
    share = min(1, y / (HEIGHT * 0.6))
    pencil.line((0, y, WIDTH, y), mix((74, 120, 168), (250, 214, 170), share))
pencil.ellipse((470, 210, 590, 330), (255, 246, 224))
for _ in range(26):
    x, y, size = rng.uniform(-60, WIDTH), rng.uniform(40, 380), rng.uniform(40, 150)
    pencil.ellipse((x, y, x + size * 2.4, y + size * 0.4), mix((255, 255, 255), (240, 190, 170), rng.random()))
image = image.filter(ImageFilter.GaussianBlur(3))
pencil = ImageDraw.Draw(image)
for level, color in enumerate([(128, 134, 160), (86, 104, 124), (52, 84, 82), (30, 58, 48)]):
    pencil.polygon(ridge(rng, 420 + level * 105, 26 - level * 3, 26), color)
for _ in range(900):
    x, y = rng.uniform(0, WIDTH), rng.uniform(740, HEIGHT)
    size = 2 + (y - 740) / 26
    color = rng.choice([(236, 226, 120), (244, 244, 236), (206, 96, 84), (62, 104, 66), (24, 44, 38), (110, 150, 84)])
    pencil.ellipse((x, y, x + size, y + size), color)
image.save(OUTPUT, quality=80, optimize=True)
