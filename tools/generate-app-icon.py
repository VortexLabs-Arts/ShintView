"""Draws the round mirror of ShintView: the Windows icon and the picture of the installer. Usage: python3 tools/generate-app-icon.py"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

SCALE = 16
TILE, LINE = "#1B1E22", "#FDFDFC"
GROUND, INK, INK_SOFT = "#F6F7F8", "#1B1E22", "#565D66"
APP = Path(__file__).parent.parent / "src/ShintView.App"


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
images[-1].save(APP / "ShintView.ico", sizes=[(size, size) for size in SIZES], append_images=images[:-1])

installer = Image.new("RGB", (640, 360), GROUND)
pencil = ImageDraw.Draw(installer)
installer.paste(images[-1].resize((112, 112), Image.Resampling.LANCZOS), (264, 72), images[-1].resize((112, 112), Image.Resampling.LANCZOS))
for text, font, size, color, height in (("ShintView", "Inter-SemiBold", 40, INK, 236), ("Installation…", "Inter-Regular", 20, INK_SOFT, 284)):
    pencil.text((320, height), text, color, ImageFont.truetype(APP / f"Assets/Fonts/{font}.ttf", size), anchor="mm")
installer.save(APP / "Installer.png", optimize=True)
