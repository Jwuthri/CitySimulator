"""Verify the real player's pose log and produce an offline comparison."""

import argparse
import hashlib
import json
import re
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[3]
SHOT = re.compile(r"^Vendome shot (\w+) \((.+?)\) \((.+?)\) ([.\d]+) ([.\d]+)$", re.MULTILINE)


def validate(folder):
    views = json.loads((folder / "views.json").read_text())
    survey = json.loads((folder / "measurements.json").read_text())
    log = (folder / "player.log").read_text()
    if "Vendome survey finished" not in log or re.search(
        r"Exception:|Vendome .*failed|Native Crash Reporting", log
    ):
        raise ValueError("Incomplete survey or player error")
    counts = re.search(
        r"Vendome game sites (\d+) elevations (\d+) bays (\d+) triangles (\d+)/(\d+)/(\d+)", log
    )
    sites, faces, bays, high, medium, low = map(int, counts.groups())
    if [sites - 47, faces - 63, bays - 268] != [
        survey[k] for k in ["sites", "faces", "bays"]
    ] or not high > medium > low:
        raise ValueError("Mapped coverage or level of detail mismatch")
    poses = SHOT.findall(log)
    if len(poses) != len(views):
        raise ValueError("Incomplete capture sequence")
    summary = {}
    seen = set()
    for view, (key, pos, angles, fov, hour) in zip(views, poses):
        if key != view["key"]:
            raise ValueError(f"Unexpected capture {key}")
        x, z, y = view["eye"]
        dx, dz, dy = np.subtract(view["aim"], view["eye"])
        expected = np.degrees([-np.arctan2(dy, np.hypot(dx, dz)), np.arctan2(dx, dz), 0])
        error = (np.fromstring(angles, sep=",") - expected + 180) % 360 - 180
        offset = np.fromstring(pos, sep=",") - [4335 + x, y, 5030 + z]
        if np.max(np.abs(error)) > 0.03 or np.max(np.abs(offset)) > 0.02 or float(fov) != view["fov"]:
            raise ValueError(f"Camera mismatch {key}, {error}, {offset}")
        files = {}
        for path in [folder / f"game-{key}.png", folder / f"photo-{key}.jpg"]:
            with Image.open(path) as im:
                if im.size != (1600, 960) or np.asarray(im.convert("L")).std() < 12:
                    raise ValueError(f"Bad frame {path}")
            digest = hashlib.sha256(path.read_bytes()).hexdigest()
            if digest in seen:
                raise ValueError(f"Duplicate frame {path}")
            seen.add(digest)
            files[path.name] = digest
        summary[key] = {"camera_error_deg": error.tolist(), "offset_m": offset.tolist(), "hashes": files}
    (folder / "checks.json").write_text(json.dumps(summary, indent=2))
    template = Path(__file__).with_name("compare.html").read_text()
    (folder / "compare.html").write_text(template.replace("__VIEWS__", json.dumps(views)))
    print(f"{len(summary)} matched views. Player triangles {high} / {medium} / {low}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=ROOT / "Build/Vendome/Survey")
    validate(parser.parse_args().out)
