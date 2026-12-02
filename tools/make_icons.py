"""Draws the Calendar Agenda logo and writes every size the package and the Store need.

Usage:  python tools/make_icons.py
Needs:  Pillow (pip install pillow)
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "CalendarAgenda" / "Assets"
STORE = ROOT / "docs" / "store"

HEADER_TOP = (0x3B, 0x82, 0xF6)     # blue
HEADER_BOTTOM = (0x4F, 0x46, 0xE5)  # indigo
CARD = (0xFF, 0xFF, 0xFF)
CARD_EDGE = (0xD5, 0xDB, 0xE3)
LINE = (0xC9, 0xD1, 0xDC)
RING = (0x1E, 0x29, 0x3B)
ROWS = [(0x25, 0x63, 0xEB), (0x93, 0x33, 0xEA), (0xEA, 0x58, 0x0C)]  # blue, purple, orange
NOW_ROW = (0xEF, 0xF4, 0xFF)

SUPERSAMPLE = 4


def logo(size: int) -> Image.Image:
    """The logo on a transparent square. Small sizes get a simpler drawing."""
    simple = size <= 32
    medium = 32 < size <= 100
    s = size * SUPERSAMPLE
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))

    pad = s * (0.06 if simple else 0.08)
    left, top, right, bottom = pad, pad + s * (0.02 if simple else 0.05), s - pad, s - pad
    radius = s * (0.16 if simple else 0.14)

    # Soft shadow (large sizes only).
    if not simple:
        shadow = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        ImageDraw.Draw(shadow).rounded_rectangle(
            (left, top + s * 0.02, right, bottom + s * 0.02), radius, fill=(15, 23, 42, 70))
        img.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(s * 0.025)))

    draw = ImageDraw.Draw(img)

    # Card.
    edge = max(SUPERSAMPLE, int(s * 0.012))
    draw.rounded_rectangle((left, top, right, bottom), radius, fill=CARD_EDGE)
    draw.rounded_rectangle((left + edge, top + edge, right - edge, bottom - edge), radius - edge, fill=CARD)

    # Header band with a vertical gradient, clipped to the card's rounded top.
    header_bottom = top + (bottom - top) * (0.34 if simple else 0.30)
    gradient = Image.new("RGBA", (s, s))
    gdraw = ImageDraw.Draw(gradient)
    for y in range(int(top), int(header_bottom) + 1):
        t = (y - top) / max(1, header_bottom - top)
        color = tuple(int(a + (b - a) * t) for a, b in zip(HEADER_TOP, HEADER_BOTTOM))
        gdraw.line((0, y, s, y), fill=color + (255,))
    mask = Image.new("L", (s, s), 0)
    mdraw = ImageDraw.Draw(mask)
    mdraw.rounded_rectangle((left, top, right, bottom), radius, fill=255)
    mdraw.rectangle((0, header_bottom, s, s), fill=0)
    img.paste(gradient, (0, 0), mask)

    # Binder rings.
    if not simple:
        ring_w, ring_h = s * 0.055, s * 0.15
        for cx in (s * 0.34, s * 0.66):
            draw.rounded_rectangle(
                (cx - ring_w / 2, top - ring_h * 0.45, cx + ring_w / 2, top + ring_h * 0.55),
                ring_w / 2, fill=RING)

    # Agenda rows: a colored marker and a grey line, the first one highlighted as "now".
    inner_left = left + (right - left) * 0.12
    inner_right = right - (right - left) * 0.12
    body_top = header_bottom + (bottom - header_bottom) * 0.14
    body_bottom = bottom - (bottom - header_bottom) * 0.14
    rows = 2 if simple else 3
    row_h = (body_bottom - body_top) / rows
    widths = [1.0, 0.78, 0.9]
    for i in range(rows):
        cy = body_top + row_h * (i + 0.5)
        bar_h = row_h * (0.42 if simple else 0.48 if medium else 0.34)
        if i == 0 and not simple and not medium:
            draw.rounded_rectangle(
                (inner_left - s * 0.035, cy - row_h * 0.42, inner_right + s * 0.035, cy + row_h * 0.42),
                s * 0.04, fill=NOW_ROW)
        marker_w = bar_h * (1.0 if simple else 0.9)
        draw.rounded_rectangle(
            (inner_left, cy - bar_h / 2, inner_left + marker_w, cy + bar_h / 2), marker_w / 2, fill=ROWS[i])
        line_left = inner_left + marker_w + s * 0.05
        line_right = line_left + (inner_right - line_left) * widths[i]
        line_h = bar_h * (0.75 if simple else 0.7 if medium else 0.62)
        tint = tuple(int(c + (255 - c) * 0.55) for c in ROWS[i])
        draw.rounded_rectangle(
            (line_left, cy - line_h / 2, line_right, cy + line_h / 2), line_h / 2,
            fill=ROWS[i] if simple else tint if medium else LINE)

    return img.resize((size, size), Image.LANCZOS)


def on_canvas(width: int, height: int, logo_size: int, background=(0, 0, 0, 0)) -> Image.Image:
    canvas = Image.new("RGBA", (width, height), background)
    mark = logo(logo_size)
    canvas.alpha_composite(mark, ((width - logo_size) // 2, (height - logo_size) // 2))
    return canvas


def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    STORE.mkdir(parents=True, exist_ok=True)

    outputs = {
        # Command Palette list icon (loaded by path, so no scale qualifier).
        "AppIcon.png": logo(256),
        # Package logos, referenced from Package.appxmanifest.
        "StoreLogo.png": logo(50),
        "StoreLogo.scale-200.png": logo(100),
        "Square44x44Logo.scale-100.png": logo(44),
        "Square44x44Logo.scale-200.png": logo(88),
        "Square44x44Logo.targetsize-16_altform-unplated.png": logo(16),
        "Square44x44Logo.targetsize-24_altform-unplated.png": logo(24),
        "Square44x44Logo.targetsize-32_altform-unplated.png": logo(32),
        "Square44x44Logo.targetsize-48_altform-unplated.png": logo(48),
        "Square44x44Logo.targetsize-256_altform-unplated.png": logo(256),
        "Square150x150Logo.scale-100.png": on_canvas(150, 150, 110),
        "Square150x150Logo.scale-200.png": on_canvas(300, 300, 220),
        "Wide310x150Logo.scale-100.png": on_canvas(310, 150, 110),
        "Wide310x150Logo.scale-200.png": on_canvas(620, 300, 220),
        "LockScreenLogo.scale-200.png": logo(48),
        "SplashScreen.scale-200.png": on_canvas(1240, 600, 400),
    }
    for name, image in outputs.items():
        image.save(ASSETS / name)

    # Store listing artwork.
    logo(300).save(STORE / "logo-300.png")
    on_canvas(1080, 1080, 820, (0xF5, 0xF7, 0xFB, 255)).save(STORE / "box-art-1080.png")
    on_canvas(2160, 2160, 1640, (0xF5, 0xF7, 0xFB, 255)).save(STORE / "box-art-2160.png")
    logo(512).save(ROOT / "docs" / "logo.png")
    print(f"Wrote {len(outputs)} package assets and the Store artwork.")


if __name__ == "__main__":
    main()
