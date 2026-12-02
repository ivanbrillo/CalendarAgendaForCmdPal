"""Turns raw Command Palette captures into the README images, Store screenshots and hero banner.

Usage:  python tools/make_screenshots.py <captures-folder> [inset]

The folder holds window captures with `inset` pixels between the capture edge and the visible
palette (capture margin plus the window's see-through border). Use the demo calendars from
make_demo_calendars.py, never real ones:
  01-search.png  02-agenda.png  03-actions.png  05-filter.png
"""

import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
FONTS = Path("C:/Windows/Fonts")
BG_A, BG_B = (0x1E, 0x3A, 0x8A), (0x6D, 0x28, 0xD9)
RADIUS = 12


def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(str(FONTS / ("seguisb.ttf" if bold else "segoeui.ttf")), size)


def gradient(width: int, height: int) -> Image.Image:
    """Diagonal blue-to-violet background, like the one behind the captures."""
    small = Image.new("RGB", (64, 64))
    for y in range(64):
        for x in range(64):
            t = (x * 0.8 + y * 0.45) / (63 * 1.25)
            small.putpixel((x, y), tuple(int(a + (b - a) * t) for a, b in zip(BG_A, BG_B)))
    return small.resize((width, height), Image.BICUBIC).convert("RGBA")


def window(capture: Path, margin: int, height: int | None = None) -> Image.Image:
    """The palette window cut out of a capture, with rounded corners and a transparent outside."""
    img = Image.open(capture).convert("RGBA")
    box = (margin, margin, img.width - margin, img.height - margin)
    win = img.crop(box)
    if height:
        win = win.crop((0, 0, win.width, height))
    mask = Image.new("L", win.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, win.width - 1, win.height - 1), RADIUS, fill=255)
    win.putalpha(mask)
    return win


def with_shadow(win: Image.Image, blur: int = 28, offset: int = 14, pad: int = 60) -> Image.Image:
    canvas = Image.new("RGBA", (win.width + 2 * pad, win.height + 2 * pad), (0, 0, 0, 0))
    shadow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle(
        (pad, pad + offset, pad + win.width, pad + win.height + offset), RADIUS, fill=(8, 10, 30, 150))
    canvas.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(blur)))
    canvas.alpha_composite(win, (pad, pad))
    return canvas


def store_shot(win: Image.Image, caption: str, sub: str, out: Path) -> None:
    W, H = 1920, 1080
    canvas = gradient(W, H)
    draw = ImageDraw.Draw(canvas)
    title_font, sub_font = font(60, True), font(32)
    draw.text((W // 2, 92), caption, font=title_font, fill="white", anchor="mm")
    draw.text((W // 2, 160), sub, font=sub_font, fill=(225, 228, 255), anchor="mm")
    framed = with_shadow(win)
    scale = min(1.0, (H - 230) / framed.height, (W - 120) / framed.width)
    if scale < 1.0:
        framed = framed.resize((int(framed.width * scale), int(framed.height * scale)), Image.LANCZOS)
    canvas.alpha_composite(framed, ((W - framed.width) // 2, 210 + (H - 210 - framed.height) // 2))
    canvas.convert("RGB").save(out, optimize=True)


def hero(agenda: Image.Image, logo: Image.Image, out: Path) -> None:
    W, H = 2000, 960
    canvas = gradient(W, H)
    draw = ImageDraw.Draw(canvas)
    framed = with_shadow(agenda)
    canvas.alpha_composite(framed, (W - framed.width - 30, (H - framed.height) // 2))

    x = 100
    canvas.alpha_composite(logo.resize((150, 150), Image.LANCZOS), (x - 8, 170))
    draw.text((x, 360), "Calendar Agenda", font=font(84, True), fill="white")
    draw.text((x, 465), "for Windows Command Palette", font=font(40), fill=(225, 228, 255))
    bullets = [
        "Outlook, Google and iCloud calendars",
        "Join Teams, Zoom or Meet in one keypress",
        "What's on now and next, at a glance",
    ]
    for i, line in enumerate(bullets):
        y = 575 + i * 62
        draw.ellipse((x, y + 14, x + 16, y + 30), fill=(147, 197, 253))
        draw.text((x + 34, y), line, font=font(34), fill="white")
    canvas.convert("RGB").save(out, optimize=True)


def main() -> None:
    captures = Path(sys.argv[1])
    margin = int(sys.argv[2]) if len(sys.argv) > 2 else 69
    (DOCS / "screenshots").mkdir(parents=True, exist_ok=True)
    (DOCS / "store").mkdir(parents=True, exist_ok=True)

    agenda = window(captures / "02-agenda.png", margin)
    actions = window(captures / "03-actions.png", margin)
    filters = window(captures / "05-filter.png", margin)
    search = window(captures / "01-search.png", margin, height=232)

    # README images: the window on a transparent background with a soft shadow.
    for name, win in [("agenda", agenda), ("actions", actions), ("calendars", filters), ("search", search)]:
        with_shadow(win, pad=40).save(DOCS / "screenshots" / f"{name}.png", optimize=True)

    # Store screenshots (1920x1080).
    store_shot(agenda, "Your day at a glance", "Upcoming meetings from all your calendars, grouped by day",
               DOCS / "store" / "screenshot-1-agenda.png")
    store_shot(actions, "Join in one keypress", "Teams, Zoom, Google Meet and Webex links are found for you",
               DOCS / "store" / "screenshot-2-join.png")
    store_shot(filters, "All your accounts together", "Outlook, Google and iCloud side by side, or one at a time",
               DOCS / "store" / "screenshot-3-calendars.png")

    hero(agenda, Image.open(DOCS / "logo.png").convert("RGBA"), DOCS / "hero.png")
    print("Wrote docs/hero.png, docs/screenshots/*.png and docs/store/screenshot-*.png")


if __name__ == "__main__":
    main()
