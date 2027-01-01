"""Round-trip validation of the actual float vertices shipped to the player."""
from pathlib import Path
import gzip
import hashlib
import io
import struct
import sys

import numpy as np
import shapely as shp

from fit_blocks import buildings, pairs


def verify(folder, city):
    data = (folder/f"{city}.city").read_bytes()
    rows = list(buildings(data, city))
    src = io.BytesIO(gzip.decompress((folder/f"{city}.fit").read_bytes()))
    assert src.read(36) == b"FIT1" + hashlib.sha256(data).digest()
    count, = struct.unpack("<i", src.read(4))
    touched = set()
    pieces = []
    for _ in range(count):
        idx, size = struct.unpack("<iH", src.read(6))
        assert 0 <= idx < len(rows) and idx not in touched
        touched.add(idx)
        for _ in range(size):
            low, high, n, r, t = struct.unpack("<ffHHi", src.read(16))
            points = np.frombuffer(src.read(n*8), "<f4").reshape(-1, 2)
            rings = np.frombuffer(src.read(r*2), "<u2")
            faces = np.frombuffer(src.read(t*2), "<u2")
            assert low < high and t >= 3 and t%3 == 0 and max(faces) < n
            assert rings[0] == 0 and np.all(rings[:-1] < rings[1:])
            outer, *holes = np.split(points, rings[1:])
            poly = shp.Polygon(outer, holes)
            assert poly.is_valid, (city, idx, shp.is_valid_reason(poly))
            pieces.append((low, high, poly))
    assert not src.read()
    pieces.extend(row for i,row in enumerate(rows) if i not in touched)
    remaining = pairs(pieces)
    print(city, len(rows), len(pieces), "conflicts", len(remaining), remaining[:2], flush=True)
    assert not remaining


if __name__ == "__main__":
    for key in map(int, sys.argv[1:] or range(5, 12)):
        verify(Path("Assets/StreamingAssets/Regions"), key)
