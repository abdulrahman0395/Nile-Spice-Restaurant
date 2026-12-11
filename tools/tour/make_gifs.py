"""Joins the frames the tour saved into GIFs: one picture per step, held long enough to read."""

import shutil
from pathlib import Path

from PIL import Image

TOUR = Path(__file__).resolve().parents[2] / "docs" / "tour"
FRAMES = TOUR / "frames"
WIDTH = 960
STEP_MS = 1600
LAST_MS = 3200


def main() -> None:
    if not FRAMES.exists():
        print("No frames to join.")
        return

    for folder in sorted(p for p in FRAMES.iterdir() if p.is_dir()):
        pictures = [shrink(Image.open(file).convert("RGB")) for file in sorted(folder.glob("*.png"))]
        if not pictures:
            continue

        # Flat colors and text: a palette per frame without dithering keeps the letters sharp.
        steps = [p.quantize(colors=255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for p in pictures]
        durations = [STEP_MS] * (len(steps) - 1) + [LAST_MS]
        target = TOUR / f"{folder.name}.gif"
        steps[0].save(target, save_all=True, append_images=steps[1:], duration=durations, loop=0, optimize=True)
        print(f"{target.name}: {len(steps)} steps, {target.stat().st_size // 1024} KB")

    # The README opens with the home page, the first step of the menu tour.
    home = FRAMES / "menu" / "01.png"
    if home.exists():
        still = shrink(Image.open(home).convert("RGB"))
        still.quantize(colors=255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).save(TOUR / "home.png", optimize=True)
        print(f"home.png: {(TOUR / 'home.png').stat().st_size // 1024} KB")

    shutil.rmtree(FRAMES)


def shrink(picture: Image.Image) -> Image.Image:
    """Desktop steps get smaller to fit a README; phone steps keep their size."""
    if picture.width <= WIDTH:
        return picture
    height = round(picture.height * WIDTH / picture.width)
    return picture.resize((WIDTH, height), Image.Resampling.LANCZOS)


if __name__ == "__main__":
    main()
