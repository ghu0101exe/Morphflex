"""Generate Windows icon sizes from the original MORPHFLEX logo."""
from pathlib import Path

from PIL import Image

root = Path(__file__).resolve().parents[1]
output = root / "assets" / "icons"
output.mkdir(parents=True, exist_ok=True)
sizes = [16, 24, 32, 48, 64, 128, 256]

with Image.open(root / "Morphflex-logo.png") as source:
    logo = source.convert("RGBA")
    logo = logo.crop(logo.getbbox())
    for size in sizes:
        icon = Image.new("RGBA", (size, size))
        thumbnail = logo.copy()
        thumbnail.thumbnail((size, size), Image.Resampling.LANCZOS)
        icon.alpha_composite(thumbnail, ((size - thumbnail.width) // 2, (size - thumbnail.height) // 2))
        icon.save(output / f"Morphflex-{size}.png")
    with Image.open(output / "Morphflex-256.png") as icon:
        icon.save(output / "Morphflex.ico", sizes=[(size, size) for size in sizes])
