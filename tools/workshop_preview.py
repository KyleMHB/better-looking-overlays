"""Render About/Preview.png, the Workshop preview and in-game mod list image, from a blo-preview run.

Usage:
  python tools/workshop_preview.py

The run films one round white stockpile three ways: as the base game draws it, with the mod's defaults, and with the
crosshatch fill pattern. The newest blo-preview run is used unless BLO_PREVIEW_RUN names a run folder. Labels come from
the English Keyed file.
"""
import os
import sys

from PIL import Image, ImageDraw

import overlay_art as art
from overlay_art import fit, setting_chip, shadowed

OUT = art.ROOT / "About" / "Preview.png"
CANVAS = (1280, 720)
BG = (38, 36, 33, 255)
# The zone sits at the frame's centre, about 1140 frame pixels across. 1330 leaves floor round it and stays clear of the
# game's top icons (to y 45) and bottom bar (from y 1390).
CROP = 1330
MARGIN, GAP = 24, 16
SHOTS = [
    ("preview-vanilla", ("BetterLookingOverlays_VanillaZone", "", None)),
    ("preview-ours", ("BetterLookingOverlays_SettingsCategory", "", None)),
    ("preview-crosshatch", ("BetterLookingOverlays_FillPatterns", "", True)),
]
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


def panel(run, name, side):
    frame = Image.open(run / f"blo-{name}.png").convert("RGBA")
    cx, cy = frame.width // 2, frame.height // 2
    box = (cx - CROP // 2, cy - CROP // 2, cx + CROP // 2, cy + CROP // 2)
    return frame.crop(box).resize((side, side), Image.LANCZOS)


def main():
    run = run_folder()
    img = Image.new("RGBA", CANVAS, BG)
    side = (CANVAS[0] - 2 * MARGIN - 2 * GAP) // 3
    title_h, chip_gap, chip_h = 96, 14, 44
    top = (CANVAS[1] - title_h - side - chip_gap - chip_h) // 2 + title_h
    labels = [art.chip_text(chip) for _, chip in SHOTS]
    # One size for every chip: the largest at which the longest fits under its panel.
    size = 26
    while size > 12 and max(art.font(size).getlength(t.lower()) + (90 if on else 0) for t, on in labels) + 24 > side:
        size -= 1
    title = art.keyed()["BetterLookingOverlays_SettingsCategory"]
    shadowed(img, (CANVAS[0] / 2, top - title_h / 2 - 4), title, fit(title, 64, CANVAS[0] - 2 * MARGIN), fill=art.CREAM, blur=6, offset=3)
    for i, (name, chip) in enumerate(SHOTS):
        x = MARGIN + i * (side + GAP)
        tile = panel(run, name, side)
        ImageDraw.Draw(img).rectangle([x - 3, top - 3, x + side + 2, top + side + 2], fill=(235, 225, 200, 90))
        img.alpha_composite(tile, (x, top))
        text, on = labels[i]
        chip = Image.new("RGBA", (side, chip_h + 10), (0, 0, 0, 0))
        w = setting_chip(chip, (0, 0), text, on, side, size=size)
        img.alpha_composite(chip, (x + (side - w) // 2, top + side + chip_gap))
    img = img.convert("RGB")
    img.save(OUT, optimize=True)
    if OUT.stat().st_size > LIMIT:
        img.quantize(256, method=Image.Quantize.MEDIANCUT).save(OUT, optimize=True)
    print(f"{OUT} from {run.name}: {OUT.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
