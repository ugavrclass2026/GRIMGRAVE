"""Writes Markers.pdf: the four corner markers for the table tracker, one per letter-size page.

Print at 100% / "Actual size". The exact printed size doesn't matter (the tracker uses marker centres
only), but each one needs its white border, so don't trim them closer than the dashed line.
"""

import os

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from table_tracker import MARKER_NAMES

DPI = 300
PAGE = (int(8.5 * DPI), int(11 * DPI))
MARKER_CM = 12.0
HERE = os.path.dirname(os.path.abspath(__file__))


def cm(value):
    return int(round(value / 2.54 * DPI))


def font(size):
    for name in ("arialbd.ttf", "arial.ttf", "DejaVuSans-Bold.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def marker_page(marker_id):
    page = Image.new("L", PAGE, 255)
    draw = ImageDraw.Draw(page)
    side = cm(MARKER_CM)
    marker = cv2.aruco.generateImageMarker(cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50), marker_id, side)
    left = (PAGE[0] - side) // 2
    top = cm(4.5)
    page.paste(Image.fromarray(marker), (left, top))

    # Ticks on all four sides pointing at the marker's centre (where to touch during VR alignment).
    cx, cy = left + side // 2, top + side // 2
    gap, tick = cm(0.4), cm(1.2)
    for dx, dy in ((0, -1), (0, 1), (-1, 0), (1, 0)):
        sx = cx + dx * (side // 2 + gap)
        sy = cy + dy * (side // 2 + gap)
        draw.line([(sx, sy), (sx + dx * tick, sy + dy * tick)], fill=0, width=6)

    # Cut line: keep at least this much white around the marker.
    margin = cm(1.0)
    box = [left - margin, top - margin, left + side + margin, top + side + margin]
    for i in range(box[0], box[2], 40):
        draw.line([(i, box[1]), (i + 20, box[1])], fill=120, width=3)
        draw.line([(i, box[3]), (i + 20, box[3])], fill=120, width=3)
    for i in range(box[1], box[3], 40):
        draw.line([(box[0], i), (box[0], i + 20)], fill=120, width=3)
        draw.line([(box[2], i), (box[2], i + 20)], fill=120, width=3)

    name = MARKER_NAMES[marker_id].upper()
    title = f"Marker {marker_id}: {name} corner"
    draw.text((PAGE[0] // 2, cm(2.2)), title, fill=0, font=font(80), anchor="mm")
    notes = [
        "Corners are named as seen from the Commander's seat.",
        "Tape it flat at that corner of the board, the right way up.",
        "Keep the white border. Don't let pieces or hands rest on it.",
    ]
    y = top + side + cm(2.2)
    for line in notes:
        draw.text((PAGE[0] // 2, y), line, fill=60, font=font(44), anchor="mm")
        y += cm(0.9)
    return page


def main():
    pages = [marker_page(i).convert("RGB") for i in range(4)]
    path = os.path.join(HERE, "Markers.pdf")
    pages[0].save(path, save_all=True, append_images=pages[1:], resolution=DPI)
    print("Wrote", path)


if __name__ == "__main__":
    main()
