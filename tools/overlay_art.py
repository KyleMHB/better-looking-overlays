"""Shared pieces for the Workshop art scripts: the blo-showcase run, its marks, frame grabs and the lettering.

The footage comes from a `blo-showcase` run (2560x1440 `build.mp4`, `recording.json` and the batch's `shots.json`):

    python tools/blo_test.py run blo-showcase --seed 1 --record --show-ui --frames 12 --quit-on-finish

RUN_NAME pins the run the published art was cut from. While it is empty the newest blo-showcase run is used; set
BLO_SHOWCASE_RUN to a run folder to use that one instead.
"""
import json
import os
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
HARNESS_CANDIDATES = [
    Path(os.environ["RIMWORLD_DEV_TESTS_ROOT"]) if os.environ.get("RIMWORLD_DEV_TESTS_ROOT") else None,
    Path("E:/Coding/Templates/tools/rimworld-dev-tests"),
    Path("E:/Coding/Rimworld/RimWorldDevTests"),
]
RUN_NAME = "20261129-083918-blo-showcase-s1"
RIMWORLD_FONT = ROOT.parent / "Configurable Quality" / "artifacts" / "steam-page-mockup" / "RimWordFont.ttf"
if not RIMWORLD_FONT.is_file():  # in a git worktree ROOT.parent is not the workspace
    RIMWORLD_FONT = Path("E:/Coding/Rimworld/Configurable Quality/artifacts/steam-page-mockup/RimWordFont.ttf")
FRAME = (2560, 1440)
CREAM = (235, 225, 200, 255)
WHITE = (245, 245, 245, 255)
MUTED = (190, 184, 168, 255)
# The picture runs a little behind the batch's marks, and each beat's mark is two frames after its change, so cuts start
# this long after a mark to be clear of the frame that still shows the old look.
LEAD = 0.75


def harness():
    for candidate in HARNESS_CANDIDATES:
        if candidate and (candidate / "work" / "ffmpeg" / "ffmpeg.exe").is_file():
            return candidate
    sys.exit("shared dev-test harness not found (set RIMWORLD_DEV_TESTS_ROOT)")


def tool(name):
    for candidate in [shutil.which(name), ROOT / f"work/ffmpeg/{name}.exe", harness() / f"work/ffmpeg/{name}.exe"]:
        if candidate and Path(candidate).is_file():
            return str(candidate)
    sys.exit(f"{name} not found (PATH, work/ffmpeg or the shared harness's work/ffmpeg)")


def run_folder():
    override = os.environ.get("BLO_SHOWCASE_RUN")
    if override:
        return Path(override)
    runs = harness() / "work/userdata/blo/BetterLookingOverlaysTests"
    if RUN_NAME:
        return runs / RUN_NAME
    found = sorted(p for p in runs.glob("*-blo-showcase-*") if (p / "shots.json").is_file() and (p / "build.mp4").is_file())
    if not found:
        sys.exit(f"no recorded blo-showcase run under {runs}; record one first (see TESTING.md)")
    return found[-1]


def mark_times(run):
    """Mark name -> seconds into build.mp4."""
    marks = {m["name"]: m["t"] for m in json.loads((run / "shots.json").read_text(encoding="utf-8"))["marks"]}
    origin = json.loads((run / "recording.json").read_text(encoding="utf-8"))["videoOriginMonotonicSeconds"]
    return {name: t - origin for name, t in marks.items()}


def end_time(marks, mark, finish):
    """A segment's end: seconds after its own mark, or (other mark, seconds) for a beat whose length is not a fixed time."""
    if isinstance(finish, tuple):
        return marks[finish[0]] + finish[1]
    return marks[mark] + finish


def frame_at(run, seconds):
    """One full 2560x1440 frame of the run's video."""
    out = subprocess.run([tool("ffmpeg"), "-v", "error", "-ss", f"{seconds:.3f}", "-i", str(run / "build.mp4"),
                          "-frames:v", "1", "-f", "image2pipe", "-vcodec", "png", "-"], check=True, capture_output=True).stdout
    from io import BytesIO
    return Image.open(BytesIO(out)).convert("RGBA")


def keyed():
    root = ET.parse(ROOT / "Languages" / "English" / "Keyed" / "BetterLookingOverlays.xml").getroot()
    return {e.tag: (e.text or "") for e in root}


def supported_versions():
    root = ET.parse(ROOT / "About" / "About.xml").getroot()
    return [li.text for li in root.find("supportedVersions")]


# ---------- lettering ----------

def font(size):
    """RimWordFont, the RimWorld-style lettering the other mods' Workshop art uses, for all text. The file is local and not
    distributed."""
    return ImageFont.truetype(str(RIMWORLD_FONT), size)


def fit(text, size, width):
    """The largest size up to `size` at which the lowercased text fits `width`."""
    while size > 12 and font(size).getlength(text.lower()) > width:
        size -= 1
    return font(size)


def shadowed(base, xy, text, fnt, anchor="mm", fill=WHITE, blur=4, offset=2):
    # RimWordFont draws lowercase as capitals; its capital O is a decorative glyph, so text goes in lowercase.
    text = text.lower()
    shadow = Image.new("RGBA", base.size, (0, 0, 0, 0))
    ImageDraw.Draw(shadow).text((xy[0] + offset, xy[1] + offset), text, font=fnt, anchor=anchor, fill=(0, 0, 0, 220))
    base.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(blur)))
    ImageDraw.Draw(base).text(xy, text, font=fnt, anchor=anchor, fill=fill)


def switch(on, height):
    """The on/off pill the other mods' Workshop art uses: blue with the knob right when on, dark with it left when off."""
    k = 4
    h = height * k
    w = round(h * 152 / 66)
    icon = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(icon)
    draw.rounded_rectangle([0, 0, w - 1, h - 1], radius=h // 2, fill="#8ed5ff" if on else "#40545d")
    inset = round(h * 8 / 66)
    knob = h - 2 * inset
    kx = w - inset - knob if on else inset
    draw.ellipse([kx, inset, kx + knob, inset + knob], fill="#f5eedc")
    label = font(round(h * 0.42))
    lx = (inset * 2.5) if on else (w - inset * 2.5)
    draw.text((lx, h / 2), "on" if on else "off", font=label, anchor="lm" if on else "rm", fill="#10232f" if on else "#f5eedc")
    return icon.resize((w // k, height), Image.LANCZOS)


def setting_chip(img, xy, text, on, max_width, size=30):
    """A dark chip with a setting's label and its switch, or no switch when `on` is None (a choice, not a toggle)."""
    text = text.lower()
    icon = switch(on, size + 9) if on is not None else None
    iw = icon.width + 12 if icon else 0
    pad = 12
    while size > 11 and font(size).getlength(text) + iw + pad * 2 > max_width:
        size -= 1
    fnt = font(size)
    w = round(pad + fnt.getlength(text) + iw + pad)
    h = size + 9 + 2 * 6
    chip = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(chip).rounded_rectangle([0, 0, w - 1, h - 1], radius=8, fill=(20, 20, 20, 205), outline=(235, 225, 200, 120))
    ImageDraw.Draw(chip).text((pad, h / 2), text, font=fnt, anchor="lm", fill=WHITE)
    if icon:
        chip.alpha_composite(icon, (w - pad - icon.width, 6))
    img.alpha_composite(chip, xy)
    return w


def chip_text(chip):
    """A chip spec (Keyed label key, value or Keyed value key, switch) as its text and switch state."""
    label_key, value, on = chip
    text_of = keyed()
    label = text_of.get(label_key, label_key)
    if "{0}" in label:
        # RimWordFont has no % glyph.
        return label.replace("{0}%", f"{value} percent").replace("{0}", str(value)), on
    if value:
        return f"{label}: {text_of.get(value, value)}", on
    return label, on
