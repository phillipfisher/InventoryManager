"""Generates the PWA icons in src/InventoryManager/wwwroot/icons. Requires Pillow.

    python tools/generate-icons.py
"""
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent.parent / "src" / "InventoryManager" / "wwwroot" / "icons"
BG = (37, 99, 235)        # #2563eb
TOP = (255, 255, 255)
LEFT = (219, 234, 254)    # #dbeafe
RIGHT = (191, 219, 254)   # #bfdbfe
TAPE = (37, 99, 235)
SS = 4  # supersampling factor


def box(draw: ImageDraw.ImageDraw, cx: float, cy: float, s: float) -> None:
    """Isometric box centred on (cx, cy), roughly s wide."""
    w, h, d = s / 2, s / 4, s / 2
    top = [(cx, cy - h - d / 2), (cx + w, cy - d / 2), (cx, cy + h - d / 2), (cx - w, cy - d / 2)]
    left = [(cx - w, cy - d / 2), (cx, cy + h - d / 2), (cx, cy + h + d / 2), (cx - w, cy + d / 2)]
    right = [(cx + w, cy - d / 2), (cx, cy + h - d / 2), (cx, cy + h + d / 2), (cx + w, cy + d / 2)]
    draw.polygon(left, fill=LEFT)
    draw.polygon(right, fill=RIGHT)
    draw.polygon(top, fill=TOP)
    # packing tape across the lid
    t = s * 0.06
    draw.polygon([(cx - w / 2 - t, cy - h / 2 - d / 2), (cx - w / 2 + t, cy - h / 2 - d / 2 - t / 2),
                  (cx + w / 2 + t, cy + h / 2 - d / 2), (cx + w / 2 - t, cy + h / 2 - d / 2 + t / 2)], fill=TAPE)


def make(size: int, name: str, *, rounded: bool, glyph_scale: float) -> None:
    n = size * SS
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if rounded:
        d.rounded_rectangle([0, 0, n - 1, n - 1], radius=n * 0.22, fill=BG)
    else:
        d.rectangle([0, 0, n, n], fill=BG)
    box(d, n / 2, n / 2, n * glyph_scale)
    img.resize((size, size), Image.LANCZOS).save(OUT / name)
    print("wrote", OUT / name)


OUT.mkdir(parents=True, exist_ok=True)
make(192, "icon-192.png", rounded=True, glyph_scale=0.62)
make(512, "icon-512.png", rounded=True, glyph_scale=0.62)
make(512, "icon-maskable-512.png", rounded=False, glyph_scale=0.50)  # glyph inside 80% safe zone
make(180, "apple-touch-icon.png", rounded=False, glyph_scale=0.58)   # iOS applies its own mask
make(32, "favicon-32.png", rounded=True, glyph_scale=0.70)
