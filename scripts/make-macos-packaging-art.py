#!/usr/bin/env python3
"""Build the macOS DMG background from the desktop app icon colors."""
from __future__ import annotations

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
BACKGROUND_PATH = ROOT / "docs" / "macos" / "dmg-background.png"
BACKGROUND_2X_PATH = ROOT / "docs" / "macos" / "dmg-background@2x.png"

# Brand colors sampled from src/EasyRedmineTool.Desktop/Assets/app-icon.png
BLUE = (0x02, 0x83, 0xFB, 255)
NAVY = (0x0B, 0x3A, 0x6E, 255)
PAPER = (0xF4, 0xF8, 0xFC, 255)


def load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for candidate in (
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        "/System/Library/Fonts/Supplemental/Arial Unicode.ttf",
        "/Library/Fonts/Arial.ttf",
    ):
        if Path(candidate).is_file():
            return ImageFont.truetype(candidate, size=size)
    return ImageFont.load_default()


def make_background(width: int, height: int) -> Image.Image:
    image = Image.new("RGBA", (width, height), PAPER)
    wash = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    wash_draw = ImageDraw.Draw(wash)
    wash_draw.ellipse(
        (-int(width * 0.15), -int(height * 0.35), int(width * 0.55), int(height * 0.85)),
        fill=(*BLUE[:3], 28),
    )
    wash_draw.ellipse(
        (int(width * 0.45), -int(height * 0.25), int(width * 1.15), int(height * 0.95)),
        fill=(*BLUE[:3], 22),
    )
    wash = wash.filter(ImageFilter.GaussianBlur(radius=max(12, width // 40)))
    image = Image.alpha_composite(image, wash)
    draw = ImageDraw.Draw(image)

    # Arrow between the app (left) and Applications (right).
    cy = int(height * 0.46)
    left = int(width * 0.40)
    right = int(width * 0.60)
    shaft = max(6, width // 90)
    head = max(16, width // 28)
    draw.line((left, cy, right - head, cy), fill=BLUE, width=shaft)
    draw.polygon(
        [(right, cy), (right - head, cy - head // 2), (right - head, cy + head // 2)],
        fill=BLUE,
    )

    title_font = load_font(max(18, width // 28))
    hint_font = load_font(max(14, width // 38))
    title = "Time Tracker for Redmine installieren"
    hint = "App nach Programme ziehen"
    title_box = draw.textbbox((0, 0), title, font=title_font)
    hint_box = draw.textbbox((0, 0), hint, font=hint_font)
    title_w = title_box[2] - title_box[0]
    hint_w = hint_box[2] - hint_box[0]
    draw.text(((width - title_w) / 2, int(height * 0.78)), title, font=title_font, fill=NAVY)
    draw.text(((width - hint_w) / 2, int(height * 0.86)), hint, font=hint_font, fill=BLUE)
    return image.convert("RGB")


def main() -> None:
    BACKGROUND_PATH.parent.mkdir(parents=True, exist_ok=True)
    make_background(660, 400).save(BACKGROUND_PATH, format="PNG")
    make_background(1320, 800).save(BACKGROUND_2X_PATH, format="PNG")
    print(f"wrote {BACKGROUND_PATH.relative_to(ROOT)}")
    print(f"wrote {BACKGROUND_2X_PATH.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
