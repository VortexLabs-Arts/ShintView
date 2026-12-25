"""Draws the round mirror of ShintView as a Windows icon. Usage: python3 tools/generate-app-icon.py"""
from pathlib import Path

from PIL import Image, ImageDraw

SCALE = 16
TILE, LINE = "#1B1E22", "#FDFDFC"
OUTPUT = Path(__file__).parent.parent / "src/ShintView.App/ShintView.ico"


def draw(size: int) -> Image.Image:
    side = size * SCALE
    image = Image.new("RGBA", (side, side))
    pencil = ImageDraw.Draw(image)
    pencil.rounded_rectangle((0, 0, side - 1, side - 1), side * 0.22, TILE)
    unit = side / 32
    small = size <= 24
    width = round(unit * (3 if small else 1.9))

    def line(*points: float) -> None:
        pixels = [value * unit for value in points]
        pencil.line(pixels, LINE, width)
        for x, y in zip(pixels[::2], pixels[1::2]):
            pencil.ellipse((x - width / 2, y - width / 2, x + width / 2, y + width / 2), LINE)

    pencil.ellipse([value * unit for value in (7, 4, 25, 22)], outline=LINE, width=width)
    line(11.5, 26.5, 20.5, 26.5)
    line(13, 13.5, 16.5, 10)
    if not small:
        line(15.7, 16.3, 19.5, 12.5)
    return image.resize((size, size), Image.Resampling.LANCZOS)


SIZES = (16, 20, 24, 32, 40, 48, 64, 256)
images = [draw(size) for size in SIZES]
images[-1].save(OUTPUT, sizes=[(size, size) for size in SIZES], append_images=images[:-1])
