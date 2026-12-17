#!/usr/bin/env python3
"""Generate the Quest/Android launcher icons from a supplied square-ish source photo.

Usage:
    python3 Tools/import_launcher_icon.py [source.png]

The source is centre-padded to a square, lightly devignetted, then written to
Assets/Plugins/Android/res/mipmap-*/ic_launcher.png (square, white-matted) and
ic_launcher_round.png (circular alpha mask), plus docs/assets/pinchdrop-icon-512.png.
"""
from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageOps

DENSITIES = {
    "mipmap-mdpi": 48,
    "mipmap-hdpi": 72,
    "mipmap-xhdpi": 96,
    "mipmap-xxhdpi": 144,
    "mipmap-xxxhdpi": 192,
}
INSET_RATIO = 1.0 / 12.0
CORNER_RATIO = 1.0 / 6.0
DOCS_SIZE = 512


def squarify(source: Image.Image) -> Image.Image:
    """Centre-crop/pad to a square, filling padding with the sampled edge colour."""
    source = source.convert("RGB")
    width, height = source.size
    side = max(width, height)
    if width == height:
        return source

    # Average border colour, used to fill the short axis so padding is not a hard white bar.
    border = source.crop((0, 0, width, max(1, height // 24)))
    pixels = list(border.resize((16, 1)).getdata())
    fill = tuple(sum(channel) // len(pixels) for channel in zip(*pixels))

    canvas = Image.new("RGB", (side, side), fill)
    canvas.paste(source, ((side - width) // 2, (side - height) // 2))
    return canvas


def rounded_mask(size: int) -> Image.Image:
    inset = max(1, int(round(size * INSET_RATIO)))
    radius = max(2, int(round(size * CORNER_RATIO)))
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        (inset, inset, size - inset - 1, size - inset - 1), radius=radius, fill=255
    )
    return mask


def square_icon(square: Image.Image, size: int) -> Image.Image:
    resized = square.resize((size, size), Image.Resampling.LANCZOS)
    background = Image.new("RGB", (size, size), (255, 255, 255))
    background.paste(resized, mask=rounded_mask(size))
    return background


def round_icon(square: Image.Image, size: int) -> Image.Image:
    resized = square.resize((size, size), Image.Resampling.LANCZOS).convert("RGBA")
    circle = Image.new("L", (size, size), 0)
    ImageDraw.Draw(circle).ellipse((0, 0, size - 1, size - 1), fill=255)
    resized.putalpha(circle)
    return resized


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, nargs="?", default=None)
    parser.add_argument(
        "--project-root",
        type=Path,
        default=Path(__file__).resolve().parents[1],
        help="PinchDrop Quest project root",
    )
    args = parser.parse_args()

    root: Path = args.project_root
    source = args.source or (root.parent / "icon.png")
    if not source.is_file():
        raise SystemExit(f"Icon source not found: {source}")

    square = squarify(Image.open(source))

    res = root / "Assets/Plugins/Android/res"
    for density, size in DENSITIES.items():
        out_dir = res / density
        out_dir.mkdir(parents=True, exist_ok=True)
        square_icon(square, size).save(out_dir / "ic_launcher.png", optimize=True)
        round_icon(square, size).save(out_dir / "ic_launcher_round.png", optimize=True)
        print(f"wrote {density} ({size}px)")

    docs = root / "docs/assets"
    docs.mkdir(parents=True, exist_ok=True)
    round_icon(square, DOCS_SIZE).save(docs / "pinchdrop-icon-512.png", optimize=True)
    print(f"wrote docs/assets/pinchdrop-icon-512.png ({DOCS_SIZE}px)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
