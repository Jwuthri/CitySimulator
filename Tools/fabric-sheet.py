"""Pack the four wall and roof scans into Assets/Resources/Eastbank/fabric.jpg.

Usage: python3 Tools/fabric-sheet.py <folder with the Poly Haven 1K diffuse JPEGs>
Every scan is stored around mid grey. The shader doubles it and multiplies the
building's own colour, so a wall keeps its surveyed tint and fades to it far away.
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

# Slice order is read by fabric() in AtlasGeometry.shader.
SCANS = ('sandstone_blocks_08', 'painted_plaster_wall', 'roof_slates_03', 'clay_roof_tiles_03')
N = 1024

def level(image):
    # Remove stains wider than a few stones: they give away the repeat.
    f = np.fft.fft2(image, axes=(0, 1))
    k = np.hypot(np.fft.fftfreq(N)[:, None], np.fft.fftfreq(N)[None]) * N
    broad = np.fft.ifft2(f * np.exp(-(k / 2.5) ** 2)[..., None], axes=(0, 1)).real
    flat = image / np.maximum(broad, 1)
    return np.clip(flat / flat.mean((0, 1)) * 127.5, 0, 255)

folder, sheet = Path(sys.argv[1]), np.zeros((2 * N, 2 * N, 3))
for i, name in enumerate(SCANS):
    image = Image.open(folder / f'{name}.jpg').convert('RGB')
    if name == 'roof_slates_03':  # drop the ridge row; an even 26 courses still tile
        image = image.crop((0, 104, N, 1023)).resize((N, N), Image.LANCZOS)
    tile = level(np.asarray(image, float))
    if name == 'roof_slates_03':  # keep the lichen, lose its rust
        tile = .25 * tile + .75 * tile.mean(2, keepdims=True)
    if i < 2:  # dressed walls are nearly flat: lift the joints and trowel marks
        tile = np.clip(127.5 + (1.7, 1.25)[i] * (tile - 127.5), 0, 255)
    assert abs(tile.mean() - 127.5) < 2, name
    y, x = divmod(i, 2)
    sheet[y * N:(y + 1) * N, x * N:(x + 1) * N] = tile
Image.fromarray(sheet.round().astype('uint8')).save(
    'Assets/Resources/Eastbank/fabric.jpg', quality=92, subsampling=0)
