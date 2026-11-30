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
import workshop_preview as preview
from overlay_art import setting_chip

OUT = art.ROOT / "docs" / "images" / "workshop"
CANVAS = (1920, 1080)
BORDER = 10
# Seconds after a mark at which its frame is taken: past the picture's lag, inside the beat's hold.
SETTLE = 1.2
# The panels start below the title.
TOP = 150

# Crops (width, height, left, top) in 2560x1440 frame pixels; see render_workshop_gifs.py for the cameras. Each is tight on
# one subject so it is shown at or above its frame size: zoomed out, the border and glow are a few pixels wide and vanish.
# The compare camera (also selected and fill): the L-shaped stockpile, the stockpile with the dump beside it, the ring.
STOCKPILE = (540, 540, 955, 670)
STOCKPILE_DUMP = (600, 640, 980, 535)
RING = (740, 740, 1712, 100)
# The close camera (corners, floor names): the stockpile, and the two floor names on the right.
CLOSE_STOCKPILE = (700, 700, 1410, 450)
FLOOR_NAMES = (800, 400, 1400, 200)
# The pattern camera: the stockpile, and the growing zone's top-left corner.
PATTERN_STOCKPILE = (760, 760, 1440, 430)
PATTERN_TILE = (480, 270, 370, 620)
# The stockpile's outer bottom-right corner on the lineup camera, enlarged so a one-cell dash reads.
STOCKPILE_CORNER = (480, 270, 1840, 935)
WINDOW = (1400, 1080, 580, 180)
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
    """The preview image's sunburst under an outlined cream title, so the gallery reads as one set with it."""
    img = preview.sunburst().resize(CANVAS, Image.LANCZOS)
    size = 76
    while art.font(size).getlength(title.lower()) + 2 * preview.STROKE > CANVAS[0] - 120:
        size -= 2
    width = art.font(size).getlength(title.lower())
    preview.lettering(img, ((CANVAS[0] - width) / 2, 102), title, size, preview.CREAM)
    return img


def framed(img, tile, xy, chip=None):
    """A tile cut out like the preview's stickers: a thick ink outline over a hard drop shadow, and optionally a
    setting chip in its top-left corner."""
    x, y = xy
    draw = ImageDraw.Draw(img, "RGBA")
    o = BORDER
    draw.rectangle([x - o + 8, y - o + 10, x + tile.width + o + 7, y + tile.height + o + 9], fill=preview.SHADOW)
    draw.rectangle([x - o, y - o, x + tile.width + o - 1, y + tile.height + o - 1], fill=preview.INK)
    img.alpha_composite(tile, (x, y))
    if chip:
        text, on = art.chip_text(chip) if isinstance(chip, tuple) else (chip, None)
        setting_chip(img, (x + 12, y + 12), text, on, tile.width - 24, size=min(36, max(18, tile.width // 26)))


def grid(img, frames, cells, cols, top=TOP, gap=44, bottom=44):
    """Tiles of one aspect in a centred grid below `top`. cells: [(mark, crop, chip), ...]."""
    rows = (len(cells) + cols - 1) // cols
    aspect = cells[0][1][1] / cells[0][1][0]
    width = (CANVAS[0] - 100 - gap * (cols - 1)) // cols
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

VANILLA = ("BetterLookingOverlays_VanillaZone", "", None)
OURS = ("BetterLookingOverlays_SettingsCategory", "", None)


def pair(title, frames, crop, left, right):
    """The same crop twice, side by side: [(mark, chip), (mark, chip)]."""
    img = canvas(title)
    grid(img, frames, [(mark, crop, chip) for mark, chip in (left, right)], 2)
    return img


def vanilla_vs_ours(frames):
    return pair("base game vs this mod", frames, STOCKPILE,
                ("compare-vanilla", VANILLA), ("compare-ours", OURS))


def selected_zone(frames):
    return pair("selected zones stand out", frames, STOCKPILE,
                ("selected-vanilla", VANILLA), ("selected-ours", OURS))


def other_overlays(frames):
    return pair("radius rings too", frames, RING,
                ("compare-vanilla", VANILLA), ("compare-ours", OURS))


def fill_strength(frames):
    return pair("stronger fill if you need it", frames, STOCKPILE_DUMP,
                ("fill-default", ("BetterLookingOverlays_ZoneFill", "9", None)),
                ("fill-strong", ("BetterLookingOverlays_ZoneFill", "30", None)))


def patterns(frames):
    img = canvas(f"{len(PATTERNS)} fill patterns")
    shown = ["Diagonal", "Crosshatch", "Waves", "Bricks", "Rings", "Zigzag"]
    grid(img, frames, [("pattern-" + p.lower(), PATTERN_TILE, art.keyed()["BetterLookingOverlays_Pattern_" + p])
                       for p in shown], 3)
    return img


def line_styles(frames):
    img = canvas("four line styles")
    grid(img, frames, [
        ("lineup-line-" + mark, STOCKPILE_CORNER, art.keyed()["BetterLookingOverlays_LineStyle_" + key].lower())
        for mark, key in [("solid", "Solid"), ("dashed", "Dashed"), ("longdash", "LongDash"), ("dotted", "Dotted")]
    ], 2)
    return img


def rounded_corners(frames):
    return pair("rounded corners", frames, CLOSE_STOCKPILE,
                ("corners-off", ("BetterLookingOverlays_RoundedCorners", "", False)),
                ("corners-on", ("BetterLookingOverlays_RoundedCorners", "", True)))


def highlight(frames):
    return pair("selected pattern lights up", frames, PATTERN_STOCKPILE,
                ("highlight-off", ("BetterLookingOverlays_HighlightSelectedPattern", "", False)),
                ("highlight-on", ("BetterLookingOverlays_HighlightSelectedPattern", "", True)))


def floor_names(frames):
    img = canvas("zone names on the floor")
    grid(img, frames, [("labels-on", FLOOR_NAMES, ("BetterLookingOverlays_FloorLabels", "", True))], 1)
    return img


def settings(frames):
    img = canvas("live preview in settings")
    grid(img, frames, [("settings-labels", WINDOW, None)], 1)
    return img


IMAGES = {
    "vanilla-vs-ours": vanilla_vs_ours,
    "selected-zone": selected_zone,
    "other-overlays": other_overlays,
    "fill-strength": fill_strength,
    "patterns": patterns,
    "line-styles": line_styles,
    "rounded-corners": rounded_corners,
    "highlight": highlight,
    "floor-names": floor_names,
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
            out = OUT / f"blo-gallery-{i:02}-{name}.png"
            make(frames).convert("RGB").save(out)
            print(f"Wrote {out.relative_to(art.ROOT)} from {frames.run.name}")
