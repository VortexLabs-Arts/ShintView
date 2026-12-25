"""Creates the 8 alert sounds of ShintView. Usage: python3 tools/generate-sounds.py"""
import math
import struct
import wave
from pathlib import Path

RATE = 22050
PEAK = 0.7
OUTPUT = Path(__file__).parent.parent / "src/ShintView.App/Assets/Sounds"

BELL = ((1, 1), (2.76, 0.45), (5.4, 0.2))
SOFT = ((1, 1), (2, 0.25), (3, 0.08))
DEEP = ((1, 1), (2, 0.8), (3, 0.5), (4, 0.25))


def note(start, pitch, length, partials=SOFT, attack=0.006, glide=1.0, loudness=1.0):
    return start, pitch, length, partials, attack, glide, loudness


SOUNDS = {
    "SmallBell": [note(0, 1318.5, 0.9, BELL)],
    "Chime": [note(0, 1046.5, 0.8, BELL), note(0.18, 784, 0.8, BELL), note(0.36, 1318.5, 1.0, BELL)],
    "LowTwice": [note(0, 174.6, 0.38, DEEP, 0.012), note(0.42, 174.6, 0.6, DEEP, 0.012)],
    "Drop": [note(0, 520, 0.16, SOFT, 0.004, 2.1), note(0.2, 620, 0.2, SOFT, 0.004, 2.0, 0.6)],
    "Wood": [note(0, 760, 0.12, ((1, 1), (2.6, 0.5)), 0.002), note(0.16, 620, 0.16, ((1, 1), (2.6, 0.5)), 0.002)],
    "Rising": [note(0, 523.3, 0.3), note(0.14, 659.3, 0.3), note(0.28, 784, 0.6)],
    "Glass": [note(0, 2093, 0.7, ((1, 1), (1.51, 0.5), (2.32, 0.3))), note(0.09, 2637, 0.6, ((1, 0.6), (1.51, 0.3)))],
    "Pulse": [note(index * 0.2, 440, 0.18, SOFT, 0.05) for index in range(3)],
}


def render(notes):
    total = max(start + length for start, _, length, *_ in notes)
    samples = [0.0] * round(total * RATE)
    for start, pitch, length, partials, attack, glide, loudness in notes:
        first, count = round(start * RATE), round(length * RATE)
        phase = 0.0
        for index in range(min(count, len(samples) - first)):
            share = index / count
            phase += 2 * math.pi * pitch * glide**share / RATE
            fade = min(1, index / RATE / attack) * math.exp(-5 * share) * min(1, (1 - share) * 12)
            tone = sum(level * math.sin(phase * ratio) for ratio, level in partials)
            samples[first + index] += loudness * fade * tone
    peak = max(map(abs, samples))
    return [round(value / peak * PEAK * 32767) for value in samples]


for name, notes in SOUNDS.items():
    with wave.open(str(OUTPUT / f"{name}.wav"), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        data = render(notes)
        file.writeframes(struct.pack(f"<{len(data)}h", *data))
