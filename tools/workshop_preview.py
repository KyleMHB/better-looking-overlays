"""Render About/Preview.png, the Workshop preview and in-game mod list image, from a blo-preview run.

Usage:
  python tools/workshop_preview.py

Three die-cut stickers of one round white stockpile on a sunburst, under the title: as the base game draws it when
selected, with the mod's defaults and with the crosshatch fill pattern. Every sticker gets the same levels stretch, so
none is brightened more than another. The newest blo-preview run is used unless BLO_PREVIEW_RUN names a run folder. The
title comes from the English Keyed file.
"""
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

import overlay_art as art

OUT = art.ROOT / "About" / "Preview.png"
W, H = 1280, 720
INK = (24, 20, 18, 255)
CREAM = (250, 240, 218, 255)
YELLOW = (255, 196, 60, 255)
SHADOW = (60, 20, 5, 150)
RAY_LIGHT, RAY_DARK = (232, 122, 48, 255), (214, 92, 40, 255)
RAYS, RAY_CENTRE = 28, (900, 330)
# The zone in a 2560x1440 shot: radius 4.9 cells round the centre cell, 9 cells across frame x 824-1736.
ZONE_RADIUS = 4.9
CELL = (1736 - 824) / 9
ZONE_CENTRE = (1280, 770)
# The sticker's edge sits this many cells outside the zone, so the zone's own outline stays clear of the cut line.
MARGIN = 0.15
STICKER_WIDTH, STICKER_OUTLINE = 250, 12
# Shot, rotation and top-left position on the canvas.
STICKERS = [
    ("vanilla", 10, (640, 50)),
    ("ours", -8, (950, 110)),
    ("crosshatch", 6, (850, 330)),
]
TITLE_SIZES = (92, 110)
STROKE = 12
# Steam refuses a preview over 1 MB.
LIMIT = 1024 * 1024


def run_folder():
    override = os.environ.get("BLO_PREVIEW_RUN")
    if override:
        return art.Path(override)
    runs = art.harness() / "work/userdata/blo/BetterLookingOverlaysTests"
    found = sorted(p for p in runs.glob("*-blo-preview-*") if (p / "blo-preview-crosshatch.png").is_file())
    if not found:
        sys.exit(f"no blo-preview run under {runs}; run `python tools/blo_test.py run blo-preview --seed 1` first")
    return found[-1]


def sunburst():
    img = Image.new("RGBA", (W, H), RAY_LIGHT)
    draw = ImageDraw.Draw(img)
    cx, cy = RAY_CENTRE
    reach = 2 * W
    for i in range(0, RAYS, 2):
        a0, a1 = 2 * math.pi * i / RAYS, 2 * math.pi * (i + 1) / RAYS
        draw.polygon([(cx, cy), (cx + reach * math.cos(a0), cy + reach * math.sin(a0)),
                      (cx + reach * math.cos(a1), cy + reach * math.sin(a1))], fill=RAY_DARK)
    return img


def zone_mask(size):
    """The zone's cells, grown by MARGIN, in frame pixels."""
    mask = Image.new("L", size, 0)
    draw = ImageDraw.Draw(mask)
    grow = CELL * MARGIN
    reach = math.ceil(ZONE_RADIUS)
    for dx in range(-reach, reach + 1):
        for dz in range(-reach, reach + 1):
            if dx * dx + dz * dz <= ZONE_RADIUS * ZONE_RADIUS:
                x0 = ZONE_CENTRE[0] + (dx - 0.5) * CELL - grow
                y0 = ZONE_CENTRE[1] - (dz + 0.5) * CELL - grow
                draw.rectangle([x0, y0, x0 + CELL + 2 * grow, y0 + CELL + 2 * grow], fill=255)
    return mask


def sticker(run, name, angle):
    frame = Image.open(run / f"blo-preview-{name}.png").convert("RGBA")
    mask = zone_mask(frame.size)
    frame.putalpha(mask)
    piece = frame.crop(mask.getbbox())
    # Slate darker and the white overlays nearer full white, the same for every sticker.
    rgb = piece.convert("RGB").point(lambda v: max(0, min(255, int((v - 45) * 2.1))))
    rgb.putalpha(piece.getchannel("A"))
    piece = rgb.resize((STICKER_WIDTH, STICKER_WIDTH * rgb.height // rgb.width), Image.LANCZOS)
    pad = STICKER_OUTLINE * 3
    cut = Image.new("RGBA", (piece.width + 2 * pad, piece.height + 2 * pad))
    cut.paste(piece, (pad, pad), piece)
    edge = cut.getchannel("A").point(lambda p: 255 if p > 128 else 0).filter(ImageFilter.MaxFilter(STICKER_OUTLINE * 2 + 1))
    out = Image.new("RGBA", cut.size)
    out.paste(Image.new("RGBA", cut.size, INK), (0, 0), edge)
    out.alpha_composite(cut)
    return out.rotate(angle, resample=Image.BICUBIC, expand=True)


def place(img, piece, xy, offset=(10, 12)):
    shadow = Image.new("RGBA", piece.size, SHADOW)
    shadow.putalpha(ImageChops.multiply(piece.getchannel("A"), Image.new("L", piece.size, SHADOW[3])))
    img.alpha_composite(shadow, (xy[0] + offset[0], xy[1] + offset[1]))
    img.alpha_composite(piece, xy)


def lettering(img, xy, text, size, fill):
    """Outlined title text with a solid drop shadow."""
    fnt = art.font(size)
    draw = ImageDraw.Draw(img)
    text = text.lower()
    draw.text((xy[0] + 8, xy[1] + 10), text, font=fnt, fill=INK, stroke_width=STROKE, stroke_fill=INK, anchor="ls")
    draw.text(xy, text, font=fnt, fill=fill, stroke_width=STROKE, stroke_fill=INK, anchor="ls")


def main():
    run = run_folder()
    img = sunburst()
    for name, angle, xy in STICKERS:
        place(img, sticker(run, name, angle), xy)
    # The last word gets its own line in yellow.
    first, _, last = art.keyed()["BetterLookingOverlays_SettingsCategory"].rpartition(" ")
    lettering(img, (44, 540), first, TITLE_SIZES[0], CREAM)
    lettering(img, (48, 670), last, TITLE_SIZES[1], YELLOW)
    img = img.convert("RGB")
    img.save(OUT, optimize=True)
    if OUT.stat().st_size > LIMIT:
        img.quantize(256, method=Image.Quantize.MEDIANCUT).save(OUT, optimize=True)
    print(f"{OUT} from {run.name}: {OUT.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
