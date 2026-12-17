#!/usr/bin/env python3
"""Generate Quest/Android launcher icons from the selected avatar source image.

The bundled source keeps the original halftone dot-grid composition; pass
another avatar path only for an explicit rebuild.
"""
from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

CROP_BOX = (186, 165, 1280, 1259)
PAD_RATIO = 1.14
AVATAR_SCALE = 0.88
DEFAULT_SOURCE = Path(__file__).resolve().parent / "assets" / "avatar-grid.png"
HOOD_ARC_BBOX = (500, 178, 770, 215)
DENSITIES = {
    "mipmap-mdpi": 48,
    "mipmap-hdpi": 72,
    "mipmap-xhdpi": 96,
    "mipmap-xxhdpi": 144,
    "mipmap-xxxhdpi": 192,
}


def repair_hood_outline(source: Image.Image) -> Image.Image:
    """Restore the crown segment of the bonnet outer outline."""
    repaired = source.convert("RGB")
    draw = ImageDraw.Draw(repaired)
    draw.arc(
        HOOD_ARC_BBOX,
        start=30,
        end=150,
        fill=(0, 0, 0),
        width=10,
    )
    draw.line((500, 206, 519, 211), fill=(0, 0, 0), width=10)
    draw.line((770, 206, 747, 180), fill=(0, 0, 0), width=10)
    return repaired


def build_source_icon(source: Image.Image, repair: bool = False) -> Image.Image:
    bust = repair_hood_outline(source).crop(CROP_BOX) if repair else source.crop(CROP_BOX)
    padded = Image.new(
        "RGB",
        (int(bust.width * PAD_RATIO), int(bust.height * PAD_RATIO)),
        "white",
    )
    avatar = bust.resize(
        (int(bust.width * AVATAR_SCALE), int(bust.height * AVATAR_SCALE)),
        Image.Resampling.LANCZOS,
    )
    padded.paste(
        avatar,
        (
            (padded.width - avatar.width) // 2,
            (padded.height - avatar.height) // 2,
        ),
    )
    # Low-opacity emboss gives the flat line art a lightly raised badge feel.
    embossed = padded.filter(ImageFilter.EMBOSS)
    relief = Image.blend(padded, embossed, 0.18)
    return relief.filter(ImageFilter.GaussianBlur(0.4))


def badge_mask(size: int) -> Image.Image:
    inset = size // 12
    radius = size // 6
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        (inset, inset, size - inset - 1, size - inset - 1),
        radius=radius,
        fill=255,
    )
    return mask


def add_depth(icon: Image.Image, size: int) -> Image.Image:
    base = icon.resize((size, size), Image.Resampling.LANCZOS).convert("RGBA")
    mask = badge_mask(size)

    shadow = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    shadow_layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    shadow_layer.putalpha(mask)
    shadow_layer = shadow_layer.filter(ImageFilter.GaussianBlur(max(4, size // 32)))
    shadow.alpha_composite(shadow_layer)

    outline = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    inset = size // 12
    stroke = max(1, size // 96)
    ImageDraw.Draw(outline).rounded_rectangle(
        (inset, inset, size - inset - 1, size - inset - 1),
        radius=size // 6,
        outline=(150, 165, 180, 190),
        width=stroke,
    )

    result = Image.alpha_composite(shadow, base)
    return Image.alpha_composite(result, outline)


def save_round_icon(icon: Image.Image, size: int, path: Path) -> None:
    rgba = add_depth(icon, size)
    circular_mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(circular_mask).ellipse((0, 0, size - 1, size - 1), fill=255)
    rgba.putalpha(circular_mask)
    rgba.save(path, optimize=True)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "source",
        type=Path,
        nargs="?",
        default=DEFAULT_SOURCE,
        help="Local avatar source image; defaults to the bundled grid avatar",
    )
    parser.add_argument(
        "--project-root",
        type=Path,
        default=Path(__file__).resolve().parents[1],
        help="PinchDrop Quest project root",
    )
    args = parser.parse_args()

    source = Image.open(args.source)
    icon = build_source_icon(source, repair=args.source.name == "avatar-cleaned.png")
    res = args.project_root / "Assets/Plugins/Android/res"

    for density, size in DENSITIES.items():
        out_dir = res / density
        out_dir.mkdir(parents=True, exist_ok=True)
        square = add_depth(icon, size)
        white_background = Image.new("RGB", square.size, "white")
        white_background.paste(square, mask=square.getchannel("A"))
        white_background.save(out_dir / "ic_launcher.png", optimize=True)
        save_round_icon(icon, size, out_dir / "ic_launcher_round.png")

    docs = args.project_root / "docs/assets"
    docs.mkdir(parents=True, exist_ok=True)
    add_depth(icon, 512).save(docs / "pinchdrop-icon-512.png", optimize=True)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
