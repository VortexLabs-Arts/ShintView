import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from PIL import Image


def compress(file: Path) -> None:
    with Image.open(file) as image:
        smaller = image.convert("RGB").quantize(256, dither=Image.Dither.NONE)
    smaller.save(file, optimize=True)


with ThreadPoolExecutor() as workers:
    list(workers.map(compress, Path(sys.argv[1]).rglob("*.png")))
