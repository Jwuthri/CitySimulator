"""Write an atomic byte-offset index for the Paris player. Does not invoke inference."""
import argparse
import math
import os
from pathlib import Path
import json
import struct
import tempfile

HEADER = struct.Struct("<4sqi")
SITE = struct.Struct("<iii4fqiIBH")
ROOFS = ("zinc", "mansard", "slate", "terracotta", "flat")


def build_index(jsonl_path):
    """Index the released JSONL after writing it. All offsets count UTF-8 bytes."""
    src = Path(jsonl_path)
    dst = src.with_suffix(".idx")
    seen = set()
    tmp = None
    try:
        with src.open("rb") as stream, tempfile.NamedTemporaryFile(
            dir=dst.parent, prefix=dst.name + ".", delete=False
        ) as output:
            tmp = Path(output.name)
            output.write(HEADER.pack(b"PSV1", 0, 0))
            offset = 0
            for line in stream:
                site = json.loads(line)
                seed, n, edge = (site[f] for f in ("seed", "vertices", "edge"))
                x, z, width, eave = (site[f] for f in ("startX", "startZ", "width", "eave"))
                identity = (seed, n, round(x, 2), round(z, 2), edge)
                if identity in seen:
                    raise ValueError(f"Duplicate Paris street edge {identity}")
                seen.add(identity)
                if not (
                    all(math.isfinite(t) for t in (x, z, width, eave))
                    and 3 <= n <= 65535 and 0 <= edge < n
                    and 1 <= width <= 512 and 3 < eave <= 128
                    and len(line) <= 262144 and site["key"]
                ):
                    raise ValueError(f"Invalid Paris street edge {identity}")
                address = (site.get("address") or "").encode("utf-8")
                if len(address) > 1024:
                    raise ValueError(f"Invalid address {identity}")
                r, g, b = site.get("tint") or (230, 220, 208)
                if any(not 0 <= v <= 255 for v in (r, g, b)):
                    raise ValueError(f"Invalid stone palette {identity}")
                tint = int(r) << 16 | int(g) << 8 | int(b)
                roof = site.get("roof")
                roof_id = ROOFS.index(roof) if roof in ROOFS else 0
                output.write(SITE.pack(seed, n, edge, x, z, width, eave, offset, len(line),
                                       tint, roof_id, len(address)))
                output.write(address)
                offset += len(line)
            output.seek(0)
            output.write(HEADER.pack(b"PSV1", offset, len(seen)))
        if src.stat().st_size != offset:
            raise ValueError("JSONL changed during indexing")
        os.replace(tmp, dst)
        return dst
    finally:
        if tmp is not None:
            tmp.unlink(missing_ok=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("jsonl", type=Path)
    print(build_index(parser.parse_args().jsonl))
