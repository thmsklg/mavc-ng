"""Generates the MAVC-NG icon and logo rasters from the design constants below.

Run from the repository root:  python assets/generate_icons.py
Outputs:
  assets/icon-256.png, assets/icon-*.png  (app icon sizes)
  app/src/MavcNg.App/Resources/app.ico     (Windows icon, multi-size)
  assets/logo.png                          (icon + wordmark)
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
BG = (20, 22, 27)          # #14161B  dark surface
RING_TRACK = (46, 50, 60)  # #2E323C
TEAL = (45, 212, 191)      # #2DD4BF  accent
VIOLET = (167, 139, 250)   # #A78BFA  accent 2
TEXT = (235, 237, 242)     # #EBEDF2

SUPER = 8  # supersampling factor for smooth edges


def draw_icon(size: int) -> Image.Image:
    s = size * SUPER
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Rounded-square background
    radius = int(s * 0.22)
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=radius, fill=BG)

    # Knob geometry: 270 degree sweep, starting at 135 degrees (bottom-left)
    cx = cy = s / 2
    r_out = s * 0.34
    stroke = max(2, int(s * 0.085))
    box = [cx - r_out, cy - r_out, cx + r_out, cy + r_out]

    # Track (full sweep)
    d.arc(box, start=135, end=405, fill=RING_TRACK, width=stroke)
    # Value arc, teal to violet in two halves
    d.arc(box, start=135, end=270, fill=TEAL, width=stroke)
    d.arc(box, start=270, end=340, fill=VIOLET, width=stroke)

    # Pointer
    import math
    angle = math.radians(340)
    inner = r_out * 0.35
    outer = r_out * 0.78
    x1, y1 = cx + inner * math.cos(angle), cy + inner * math.sin(angle)
    x2, y2 = cx + outer * math.cos(angle), cy + outer * math.sin(angle)
    d.line([x1, y1, x2, y2], fill=TEXT, width=max(2, int(s * 0.05)))
    dot = s * 0.05
    d.ellipse([cx - dot, cy - dot, cx + dot, cy + dot], fill=TEXT)

    return img.resize((size, size), Image.LANCZOS)


def load_font(px: int) -> ImageFont.FreeTypeFont:
    for candidate in ("C:/Windows/Fonts/segoeuib.ttf", "C:/Windows/Fonts/arialbd.ttf"):
        if Path(candidate).exists():
            return ImageFont.truetype(candidate, px)
    return ImageFont.load_default()


def draw_logo(height: int = 256) -> Image.Image:
    icon = draw_icon(height)
    font = load_font(int(height * 0.42))
    text = "MAVC-NG"
    probe = ImageDraw.Draw(Image.new("RGBA", (1, 1)))
    left, top, right, bottom = probe.textbbox((0, 0), text, font=font)
    text_w = right - left
    pad = int(height * 0.25)
    width = height + pad + text_w + pad
    img = Image.new("RGBA", (width, height), BG + (255,))  # dark canvas: wordmark is light
    img.paste(icon, (0, 0), icon)
    d = ImageDraw.Draw(img)
    y = (height - (bottom - top)) / 2 - top
    d.text((height + pad, y), text, font=font, fill=TEXT)
    return img


def main() -> None:
    assets = ROOT / "assets"
    res = ROOT / "app" / "src" / "MavcNg.App" / "Resources"
    res.mkdir(parents=True, exist_ok=True)

    sizes = [16, 24, 32, 48, 64, 128, 256]
    frames = {}
    for size in sizes:
        frames[size] = draw_icon(size)
        frames[size].save(assets / f"icon-{size}.png")

    frames[256].save(res / "app.ico", format="ICO", sizes=[(s, s) for s in sizes])
    draw_logo().save(assets / "logo.png")
    print("written:", ", ".join(str(p.relative_to(ROOT)) for p in sorted(assets.glob("*.png"))))


if __name__ == "__main__":
    main()
