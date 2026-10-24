"""Generates the MAVC-NG icons and logo for every base theme and accent colour.

Run from the repository root:  python assets/generate_icons.py

Outputs:
  app/src/MavcNg.App/Resources/app-<base>-<accent>.ico   one multi-size icon per combination
                                                          (window, taskbar, tray, Alt-Tab)
  assets/icon-<base>-<accent>-32.png and -256.png        preview images
  assets/logo.png                                         dark logo with wordmark (README)

The colours here must match app/src/MavcNg.App/Themes/ThemePalettes.cs.
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
SUPER = 8  # supersampling factor for smooth edges
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]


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
        "green": ("#6DB25A", "#A3B86A"),
        "violet": ("#A78BFA", "#2DD4BF"),
        "amber": ("#F2B33D", "#F472B6"),
        "rose": ("#F47A8E", "#A78BFA"),
        "blue": ("#4AA3E8", "#22D3EE"),
        "teal": ("#3DBBAE", "#4AA3E8"),
    },
    "light": {
        "green": ("#3F7F2E", "#6E9A3C"),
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
    for base in BASES:
        for accent in ACCENTS[base]:
            frames = [draw_icon(size, base, accent) for size in SIZES]
            for frame in frames:
                if frame.width in (32, 256):
                    frame.save(assets / f"icon-{base}-{accent}-{frame.width}.png")
            frames[-1].save(res / f"app-{base}-{accent}.ico", format="ICO",
                            sizes=[(f.width, f.height) for f in frames])
            count += 1

    draw_logo().save(assets / "logo.png")
    print(f"written {count} icons (bases x accents) and assets/logo.png")


if __name__ == "__main__":
    main()
