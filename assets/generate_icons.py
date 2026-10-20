"""Generates the MAVC-NG icons and logo for every theme.

Run from the repository root:  python assets/generate_icons.py

Outputs:
  app/src/MavcNg.App/Resources/app-<theme>.ico   one multi-size icon per theme (window, taskbar, tray)
  assets/icon-<theme>-<size>.png                  preview PNGs
  assets/logo.png                                 dark logo with wordmark (README)

The palettes here must match app/src/MavcNg.App/Themes/ThemePalettes.cs.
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


THEMES = {
    "dark": {
        "background": hex_rgb("#14161B"),
        "track": hex_rgb("#2E323C"),
        "accent": hex_rgb("#2DD4BF"),
        "accent2": hex_rgb("#A78BFA"),
        "pointer": hex_rgb("#EBEDF2"),
    },
    "light": {
        "background": hex_rgb("#F4F5F8"),
        "track": hex_rgb("#D3D8E2"),
        "accent": hex_rgb("#0E9F8E"),
        "accent2": hex_rgb("#7C5CF0"),
        "pointer": hex_rgb("#1E2128"),
    },
    "ocean": {
        "background": hex_rgb("#0B1F33"),
        "track": hex_rgb("#1E3A56"),
        "accent": hex_rgb("#38BDF8"),
        "accent2": hex_rgb("#22D3EE"),
        "pointer": hex_rgb("#E6F4FF"),
    },
}


def draw_icon(size: int, p: dict) -> Image.Image:
    s = size * SUPER
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.22), fill=p["background"])

    # Knob: 270 degree sweep from 135 degrees (bottom-left) to 405 (bottom-right)
    cx = cy = s / 2
    r_out = s * 0.34
    stroke = max(2, int(s * 0.085))
    box = [cx - r_out, cy - r_out, cx + r_out, cy + r_out]
    d.arc(box, start=135, end=405, fill=p["track"], width=stroke)
    d.arc(box, start=135, end=270, fill=p["accent"], width=stroke)
    d.arc(box, start=270, end=340, fill=p["accent2"], width=stroke)

    angle = math.radians(340)
    inner, outer = r_out * 0.35, r_out * 0.78
    x1, y1 = cx + inner * math.cos(angle), cy + inner * math.sin(angle)
    x2, y2 = cx + outer * math.cos(angle), cy + outer * math.sin(angle)
    d.line([x1, y1, x2, y2], fill=p["pointer"], width=max(2, int(s * 0.05)))
    dot = s * 0.05
    d.ellipse([cx - dot, cy - dot, cx + dot, cy + dot], fill=p["pointer"])

    return img.resize((size, size), Image.LANCZOS)


def load_font(px: int) -> ImageFont.FreeTypeFont:
    for candidate in ("C:/Windows/Fonts/segoeuib.ttf", "C:/Windows/Fonts/arialbd.ttf"):
        if Path(candidate).exists():
            return ImageFont.truetype(candidate, px)
    return ImageFont.load_default()


def draw_logo(height: int = 256) -> Image.Image:
    p = THEMES["dark"]
    icon = draw_icon(height, p)
    font = load_font(int(height * 0.42))
    text = "MAVC-NG"
    probe = ImageDraw.Draw(Image.new("RGBA", (1, 1)))
    left, top, right, bottom = probe.textbbox((0, 0), text, font=font)
    pad = int(height * 0.25)
    width = height + pad + (right - left) + pad
    img = Image.new("RGBA", (width, height), p["background"] + (255,))
    img.paste(icon, (0, 0), icon)
    y = (height - (bottom - top)) / 2 - top
    ImageDraw.Draw(img).text((height + pad, y), text, font=font, fill=p["pointer"])
    return img


def main() -> None:
    assets = ROOT / "assets"
    res = ROOT / "app" / "src" / "MavcNg.App" / "Resources"
    res.mkdir(parents=True, exist_ok=True)

    for name, palette in THEMES.items():
        frames = []
        for size in SIZES:
            frame = draw_icon(size, palette)
            frames.append(frame)
            if size in (32, 256):
                frame.save(assets / f"icon-{name}-{size}.png")
        frames[-1].save(res / f"app-{name}.ico", format="ICO",
                        sizes=[(f.width, f.height) for f in frames])

    draw_logo().save(assets / "logo.png")
    print("written: app-*.ico for", ", ".join(THEMES), "and assets/logo.png")


if __name__ == "__main__":
    main()
