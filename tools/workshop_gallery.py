"""Render the Workshop gallery images (1920x1080) from a blo-showcase run into docs/images/workshop/.

Usage:
  python tools/workshop_gallery.py              # every image
  python tools/workshop_gallery.py patterns     # one image by name

Every picture is a frame of the run's video, taken a moment after a mark so the change has settled. The first image is
the before and after: the same scene as the base game draws it and with the mod. Setting names come from the English
Keyed file. The run is chosen as overlay_art.py describes.
"""
import sys

from PIL import Image, ImageDraw

import overlay_art as art
from overlay_art import fit, font, setting_chip, shadowed

OUT = art.ROOT / "docs" / "images" / "workshop"
CANVAS = (1920, 1080)
BG = (38, 36, 33, 255)
# Seconds after a mark at which its frame is taken: past the picture's lag, inside the beat's hold.
SETTLE = 1.2

# Crops (width, height, left, top) in 2560x1440 frame pixels; see render_workshop_gifs.py for the cameras.
ZONES = (1600, 900, 90, 380)
RING = (1600, 900, 860, 40)
CLOSE = (2048, 1152, 260, 40)
FLOOR_NAMES = (1280, 720, 380, 120)
PATTERN_CLOSE = (2016, 1134, 352, 52)
PATTERN_TILE = (1024, 576, 320, 610)
WINDOW = (1920, 1080, 320, 180)
PATTERNS = ["Diagonal", "Crosshatch", "Dots", "Horizontal", "Waves", "Vertical", "Grid", "Zigzag", "Bricks", "Rings", "Crosses"]


class Frames:
    """Frames of the run by mark, cached."""

    def __init__(self):
        self.run = art.run_folder()
        self.marks = art.mark_times(self.run)
        self.cache = {}

    def at(self, mark):
        if mark not in self.cache:
            self.cache[mark] = art.frame_at(self.run, self.marks[mark] + SETTLE)
        return self.cache[mark]

    def tile(self, mark, crop, size):
        w, h, x, y = crop
        return self.at(mark).crop((x, y, x + w, y + h)).resize(size, Image.LANCZOS)


def canvas(title):
    img = Image.new("RGBA", CANVAS, BG)
    shadowed(img, (CANVAS[0] / 2, 64), title, fit(title, 64, CANVAS[0] - 120), fill=art.CREAM, blur=6, offset=3)
    return img


def framed(img, tile, xy, chip=None):
    """A tile with a thin cream frame and, optionally, a setting chip in its top-left corner."""
    x, y = xy
    ImageDraw.Draw(img).rectangle([x - 3, y - 3, x + tile.width + 2, y + tile.height + 2], fill=(235, 225, 200, 90))
    img.alpha_composite(tile, (x, y))
    if chip:
        text, on = art.chip_text(chip) if isinstance(chip, tuple) else (chip, None)
        setting_chip(img, (x + 12, y + 12), text, on, tile.width - 24, size=max(18, tile.width // 26))


def grid(img, frames, cells, cols, top, gap=24, bottom=40):
    """Tiles of one aspect in a centred grid below `top`. cells: [(mark, crop, chip), ...]."""
    rows = (len(cells) + cols - 1) // cols
    aspect = cells[0][1][1] / cells[0][1][0]
    width = (CANVAS[0] - 80 - gap * (cols - 1)) // cols
    height = round(width * aspect)
    room = CANVAS[1] - top - bottom
    if rows * height + gap * (rows - 1) > room:
        height = (room - gap * (rows - 1)) // rows
        width = round(height / aspect)
    left = (CANVAS[0] - (cols * width + gap * (cols - 1))) // 2
    for i, (mark, crop, chip) in enumerate(cells):
        r, c = divmod(i, cols)
        framed(img, frames.tile(mark, crop, (width, height)), (left + c * (width + gap), top + r * (height + gap)), chip)


# ---------- the images ----------

def vanilla_vs_ours(frames):
    """The same zones, areas and ring as the base game draws them, and with the mod."""
    img = canvas("the base game, then with better looking overlays")
    vanilla = ("BetterLookingOverlays_VanillaZone", "", None)
    ours = ("BetterLookingOverlays_SettingsCategory", "", None)
    grid(img, frames, [
        ("compare-vanilla", ZONES, vanilla), ("compare-ours", ZONES, ours),
        ("compare-vanilla", RING, vanilla), ("compare-ours", RING, ours),
    ], 2, 130)
    return img


def line_styles(frames):
    img = canvas("four line styles")
    grid(img, frames, [
        ("line-" + mark, ZONES, ("BetterLookingOverlays_LineStyle", "BetterLookingOverlays_LineStyle_" + key, None))
        for mark, key in [("solid", "Solid"), ("dashed", "Dashed"), ("longdash", "LongDash"), ("dotted", "Dotted")]
    ], 2, 130)
    return img


def patterns(frames):
    img = canvas(f"{len(PATTERNS)} fill patterns, chosen per zone and area type")
    cells = [("patterns-on", PATTERN_TILE, "each type's default")]
    cells += [("pattern-" + p.lower(), PATTERN_TILE, art.keyed()["BetterLookingOverlays_Pattern_" + p]) for p in PATTERNS]
    grid(img, frames, cells, 4, 130, gap=18)
    return img


def options(frames):
    img = canvas("rounded corners, highlights, floor names and fill strength")
    grid(img, frames, [
        ("corners-on", CLOSE, ("BetterLookingOverlays_RoundedCorners", "", True)),
        ("highlight-on", PATTERN_CLOSE, ("BetterLookingOverlays_HighlightSelectedPattern", "", True)),
        ("labels-on", FLOOR_NAMES, ("BetterLookingOverlays_FloorLabels", "", True)),
        ("fill-strong", ZONES, ("BetterLookingOverlays_ZoneFill", "30", None)),
    ], 2, 130)
    return img


def settings(frames):
    img = canvas("every option in the mod settings, with a live preview")
    grid(img, frames, [("settings-labels", WINDOW, None)], 1, 130)
    return img


IMAGES = {
    "vanilla-vs-ours": vanilla_vs_ours,
    "line-styles": line_styles,
    "patterns": patterns,
    "options": options,
    "settings": settings,
}


if __name__ == "__main__":
    wanted = sys.argv[1:]
    unknown = [n for n in wanted if n not in IMAGES]
    if unknown:
        sys.exit(f"unknown image {unknown}; choose from {', '.join(IMAGES)}")
    frames = Frames()
    OUT.mkdir(parents=True, exist_ok=True)
    for i, (name, make) in enumerate(IMAGES.items(), 1):
        if not wanted or name in wanted:
            out = OUT / f"blo-gallery-{i}-{name}.png"
            make(frames).convert("RGB").save(out)
            print(f"Wrote {out.relative_to(art.ROOT)} from {frames.run.name}")
