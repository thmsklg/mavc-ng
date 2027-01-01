"""Generates the MAVC-NG icons and logo for every base theme and accent colour.

Run from the repository root:  python assets/generate_icons.py

Outputs:
  app/src/MavcNg.App/Resources/app-<base>-<accent>.ico   one multi-size icon per combination
                                                          (window, taskbar, tray, Alt-Tab)
  app/src/MavcNg.App/Resources/legacy-<base>-<accent>.ico the same with the legacy logo, the MAVC letters
                                                          that are on the enclosure
  assets/icon-<base>-<accent>-32.png and -256.png        preview images
  assets/logo.png                                         dark logo with wordmark (README)

The colours here must match app/src/MavcNg.App/Kit/ThemePalettes.cs.
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
SUPER = 8  # supersampling factor for smooth edges
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]

LEGACY_LETTERS = Image.open(ROOT / "assets" / "legacy-letters.png").convert("L")  # white letters on black


def hex_rgb(h: str):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


# Base surfaces. The knob track and the pointer contrast with the background in each base.
BASES = {
    "dark": {"background": "#1A1A1A", "track": "#383838", "pointer": "#EAEAEA"},
    "light": {"background": "#F2F2F2", "track": "#D4D4D4", "pointer": "#1F1F1F"},
}

# Accent presets. Each base has its own values, so the accent stays readable on that background.
ACCENTS = {
    "dark": {
        "green": "#7EBC0A",
        "violet": "#A78BFA",
        "amber": "#F2B33D",
        "rose": "#F47A8E",
        "blue": "#4AA3E8",
        "teal": "#3DBBAE",
    },
    "light": {
        "green": "#5B8700",
        "violet": "#6D4FD8",
        "amber": "#A35F0B",
        "rose": "#C8284A",
        "blue": "#1F6FB8",
        "teal": "#1D7F75",
    },
}


# The knob turns 270 degrees, from the lower left over the top to the lower right. The logo shows it at two thirds.
KNOB_START, KNOB_LEVEL, KNOB_END = 135, 315, 405

# Shares of the icon's size: the ring's middle line and width, and the pointer's two ends and width.
# The small icons have a larger ring, so it stays readable next to the clock.
KNOB = {"ring": 0.31, "ring_width": 0.115, "from": 0.02, "to": 0.145, "pointer_width": 0.10}
SMALL_KNOB = {"ring": 0.36, "ring_width": 0.14, "from": 0.03, "to": 0.17, "pointer_width": 0.13}
SMALL_SIZE = 32


def point_at(centre: float, radius: float, degrees: float) -> tuple[float, float]:
    return centre + radius * math.cos(math.radians(degrees)), centre + radius * math.sin(math.radians(degrees))


def draw_dot(d: ImageDraw.ImageDraw, x: float, y: float, width: float, fill) -> None:
    d.ellipse([x - width / 2, y - width / 2, x + width / 2, y + width / 2], fill=fill)


def draw_round_arc(d: ImageDraw.ImageDraw, centre: float, radius: float, width: float, start: int, end: int, fill) -> None:
    """An arc with round ends; the radius is the middle of the line."""
    outer = radius + width / 2
    d.arc([centre - outer, centre - outer, centre + outer, centre + outer], start=start, end=end, fill=fill, width=round(width))
    for degrees in (start, end):
        draw_dot(d, *point_at(centre, radius, degrees), width, fill)


def draw_icon(size: int, base: str, accent: str) -> Image.Image:
    b = BASES[base]
    knob = SMALL_KNOB if size <= SMALL_SIZE else KNOB
    s = size * SUPER
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.235), fill=hex_rgb(b["background"]))

    centre, ring, width = s / 2, s * knob["ring"], s * knob["ring_width"]
    draw_round_arc(d, centre, ring, width, KNOB_START, KNOB_END, hex_rgb(b["track"]))
    draw_round_arc(d, centre, ring, width, KNOB_START, KNOB_LEVEL, hex_rgb(ACCENTS[base][accent]))

    pointer, pointer_width = hex_rgb(b["pointer"]), s * knob["pointer_width"]
    ends = [point_at(centre, s * knob[end], KNOB_LEVEL) for end in ("from", "to")]
    d.line(ends, fill=pointer, width=round(pointer_width))
    for x, y in ends:
        draw_dot(d, x, y, pointer_width, pointer)

    return img.resize((size, size), Image.LANCZOS)


def draw_legacy_icon(size: int, base: str, accent: str) -> Image.Image:
    accent_colour = hex_rgb(ACCENTS[base][accent])
    s = size * SUPER
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    background = hex_rgb(BASES[base]["background"])

    # Whole pixels in the small sizes, so the frame is a sharp line and the letters get the rest
    frame = max(1, round(size * 0.035))
    gap = max(1, round(size * (0.06 if size < 64 else 0.145)))
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.16), fill=background, outline=accent_colour, width=frame * SUPER)
    letters = s - 2 * (frame + gap) * SUPER

    mask = LEGACY_LETTERS.resize((letters, letters), Image.LANCZOS)
    offset = (s - letters) // 2
    img.paste(Image.new("RGBA", mask.size, accent_colour + (255,)), (offset, offset), mask)
    return img.resize((size, size), Image.LANCZOS)


# The logos the settings offer: the start of the icon's file name, and what draws it
LOGOS = {"app": draw_icon, "legacy": draw_legacy_icon}


def load_font(px: int) -> ImageFont.FreeTypeFont:
    for candidate in ("C:/Windows/Fonts/segoeuib.ttf", "C:/Windows/Fonts/arialbd.ttf"):
        if Path(candidate).exists():
            return ImageFont.truetype(candidate, px)
    return ImageFont.load_default()


def draw_logo(height: int = 256) -> Image.Image:
    icon = draw_icon(height, "dark", "green")
    font = load_font(int(height * 0.42))
    text = "MAVC-NG"
    probe = ImageDraw.Draw(Image.new("RGBA", (1, 1)))
    left, top, right, bottom = probe.textbbox((0, 0), text, font=font)
    pad = int(height * 0.25)
    width = height + pad + (right - left) + pad
    img = Image.new("RGBA", (width, height), hex_rgb(BASES["dark"]["background"]) + (255,))
    img.paste(icon, (0, 0), icon)
    y = (height - (bottom - top)) / 2 - top
    ImageDraw.Draw(img).text((height + pad, y), text, font=font, fill=hex_rgb(BASES["dark"]["pointer"]))
    return img


def main() -> None:
    assets = ROOT / "assets"
    res = ROOT / "app" / "src" / "MavcNg.App" / "Resources"
    res.mkdir(parents=True, exist_ok=True)

    count = 0
    for logo, draw in LOGOS.items():
        for base in BASES:
            for accent in ACCENTS[base]:
                frames = [draw(size, base, accent) for size in SIZES]
                frames[-1].save(res / f"{logo}-{base}-{accent}.ico", format="ICO",
                                sizes=[(f.width, f.height) for f in frames], append_images=frames[:-1])
                count += 1
                if draw is draw_icon:
                    for frame in frames:
                        if frame.width in (32, 256):
                            frame.save(assets / f"icon-{base}-{accent}-{frame.width}.png")

    draw_logo().save(assets / "logo.png")
    print(f"written {count} icons (logos x bases x accents) and assets/logo.png")


if __name__ == "__main__":
    main()
