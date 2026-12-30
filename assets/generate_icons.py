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
LEGACY_FRAME_FROM = 32  # smaller icons leave the frame out, so the letters have room and stay readable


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
        "green": ("#7EBC0A", "#A3B86A"),
        "violet": ("#A78BFA", "#2DD4BF"),
        "amber": ("#F2B33D", "#F472B6"),
        "rose": ("#F47A8E", "#A78BFA"),
        "blue": ("#4AA3E8", "#22D3EE"),
        "teal": ("#3DBBAE", "#4AA3E8"),
    },
    "light": {
        "green": ("#5B8700", "#6E9A3C"),
        "violet": ("#6D4FD8", "#0E9F8E"),
        "amber": ("#A35F0B", "#BE185D"),
        "rose": ("#C8284A", "#7C5CF0"),
        "blue": ("#1F6FB8", "#0891B2"),
        "teal": ("#1D7F75", "#1F6FB8"),
    },
}


def draw_icon(size: int, base: str, accent: str) -> Image.Image:
    b = BASES[base]
    a1, a2 = ACCENTS[base][accent]
    s = size * SUPER
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.22), fill=hex_rgb(b["background"]))

    # Knob: 270 degree sweep from 135 degrees (bottom-left) to 405 (bottom-right)
    cx = cy = s / 2
    r_out = s * 0.40
    stroke = max(2, int(s * 0.12))
    box = [cx - r_out, cy - r_out, cx + r_out, cy + r_out]
    d.arc(box, start=135, end=405, fill=hex_rgb(b["track"]), width=stroke)
    d.arc(box, start=135, end=270, fill=hex_rgb(a1), width=stroke)
    d.arc(box, start=270, end=340, fill=hex_rgb(a2), width=stroke)

    angle = math.radians(340)
    inner, outer = r_out * 0.35, r_out * 0.78
    x1, y1 = cx + inner * math.cos(angle), cy + inner * math.sin(angle)
    x2, y2 = cx + outer * math.cos(angle), cy + outer * math.sin(angle)
    pointer = hex_rgb(b["pointer"])
    d.line([x1, y1, x2, y2], fill=pointer, width=max(2, int(s * 0.05)))
    dot = s * 0.05
    d.ellipse([cx - dot, cy - dot, cx + dot, cy + dot], fill=pointer)

    return img.resize((size, size), Image.LANCZOS)


def draw_legacy_icon(size: int, base: str, accent: str) -> Image.Image:
    accent_colour = hex_rgb(ACCENTS[base][accent][0])
    s = size * SUPER
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    background = hex_rgb(BASES[base]["background"])

    if size >= LEGACY_FRAME_FROM:
        d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.16), fill=background,
                            outline=accent_colour, width=int(s * (0.06 if size < 64 else 0.035)))
        letters = int(s * (0.72 if size < 64 else 0.64))
    else:
        d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.16), fill=background)
        letters = int(s * 0.88)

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
                # The knob is the same at every size, so its small sizes come from the big one; the legacy logo has its own
                own_sizes = frames[:-1] if draw is draw_legacy_icon else []
                frames[-1].save(res / f"{logo}-{base}-{accent}.ico", format="ICO",
                                sizes=[(f.width, f.height) for f in frames], append_images=own_sizes)
                count += 1
                if draw is draw_icon:
                    for frame in frames:
                        if frame.width in (32, 256):
                            frame.save(assets / f"icon-{base}-{accent}-{frame.width}.png")

    draw_logo().save(assets / "logo.png")
    print(f"written {count} icons (logos x bases x accents) and assets/logo.png")


if __name__ == "__main__":
    main()
