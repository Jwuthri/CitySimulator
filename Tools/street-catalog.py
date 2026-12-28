"""Read-only input audit. Validate the supplied references without unpacking into Assets."""

import argparse
from collections import Counter
import json
import math
from pathlib import Path
import struct
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "citystate-metropolis-full-package/citystate-models-zips"


def obj(archive, path, expected=None, bounds=None, *, optional=False):
    triangles = 0
    lo, hi = [math.inf] * 3, [-math.inf] * 3
    with archive.open(path) as stream:
        for line in stream:
            if line.startswith(b"f "):
                triangles += len(line.split()) - 3
            elif bounds and line.startswith(b"v "):
                for i, value in enumerate(map(float, line.split()[1:4])):
                    if not math.isfinite(value):
                        raise ValueError("Non-finite position in " + path)
                    lo[i], hi[i] = min(lo[i], value), max(hi[i], value)
    if not triangles and optional:
        return 0
    if triangles <= 0 or expected is not None and triangles != expected:
        raise ValueError(f"Unexpected face count in {path}, {triangles} vs {expected}")
    if bounds:
        a, b = bounds
        # The OBJs have already converted Blender Z-up to Y-up. Do not
        # convert twice or use the GLB's display-grid node translations.
        edges = [a["x"], a["z"], -b["y"], b["x"], b["z"], -a["y"]]
        if any(abs(x-y) > .001 for x, y in zip(lo+hi, edges)):
            raise ValueError("Local mesh bounds disagree with contract in " + path)
    return triangles


def glb(archive, path):
    with archive.open(path) as stream:
        magic, version, size, length, kind = struct.unpack("<4sIII4s", stream.read(20))
        if (magic, version, size, kind) != (b"glTF", 2, archive.getinfo(path).file_size, b"JSON"):
            raise ValueError("Invalid GLB " + path)
        return json.loads(stream.read(length))


def png(archive, path):
    with archive.open(path) as stream:
        signature, _, kind, width, height = struct.unpack(">8sI4sII", stream.read(24))
        if signature != b"\x89PNG\r\n\x1a\n" or kind != b"IHDR" or min(width, height) < 1:
            raise ValueError("Invalid texture " + path)
        return [width, height]


def building(archive, prefix, files, contract, item):
    data = glb(archive, prefix + next(p for p in files if p.endswith(".glb")))
    names = {m["name"] for m in data["meshes"]}
    slots = {row["id"]: row for row in contract["slots"]}
    if len(slots) != len(contract["slots"]):
        raise ValueError("Duplicate slot in " + prefix)
    near, far, anchors, aliases = {}, {}, Counter(), {}
    for key, slot in slots.items():
        target = slot["aliasOf"]
        if target:
            if target not in slots or slots[target]["aliasOf"]:
                raise ValueError("Unresolved alias " + prefix + key)
            aliases[key] = target
            continue
        near[key] = obj(archive, prefix+key+".obj", slot["triangles"], (slot["min"], slot["max"]))
        if slot["lod1Triangles"]:
            lod = key+"_LOD1"
            far[lod] = obj(archive, prefix+lod+".obj", slot["lod1Triangles"])
        anchors.update(a["type"] for a in slot["templateAnchors"])
    missing = (set(near) | set(far)) - names
    if missing:
        raise ValueError(f"GLB missing meshes in {prefix} {sorted(missing)}")
    item.update(family=contract["family"], slots=len(slots), aliases=len(aliases),
                near=len(near), far=len(far), sockets=dict(anchors),
                near_triangles=sum(near.values()), far_triangles=sum(far.values()))
    if len(far) < len(near):
        item["review"].append("Create distance geometry")
    if not any("door" in str(node.get("name", "")).lower() for node in data["nodes"]):
        item["review"].append("Use the simulation entrance")
    if "albedo.png" not in files:
        item["review"].append("Check shared material binding")


def scan(folder):
    items, shared = {}, {}
    for bundle in sorted(folder.glob("*.zip")):
        with ZipFile(bundle) as archive:
            corrupt = archive.testzip()
            if corrupt:
                raise ValueError(f"CRC failure in {bundle.name} {corrupt}")
            paths = archive.namelist()
            for path in paths:
                if "/shared-prop-texture/" in path and path.endswith(".png"):
                    shared[Path(path).name] = png(archive, path)
                if not path.endswith("/contract.json"):
                    continue
                prefix = path.removesuffix("contract.json")
                category, name = prefix.rstrip("/").split("/")[-2:]
                key = category+"/"+name
                if key in items:
                    raise ValueError("Duplicate kit " + key)
                files = {p[len(prefix):] for p in paths if p.startswith(prefix)}
                item = dict(bundle=bundle.name, category=category, review=[],
                            maps={p: png(archive, prefix+p) for p in sorted(files) if p.endswith(".png")})
                contract = json.loads(archive.read(path))
                if category == "building":
                    building(archive, prefix, files, contract, item)
                elif category == "vehicle":
                    item["near_triangles"] = obj(archive, prefix+"body.obj", contract["bodyTriangles"])
                    if contract["lod1Triangles"]:
                        item["far_triangles"] = obj(archive, prefix+"body_LOD1.obj", contract["lod1Triangles"])
                    else:
                        item["review"].append("Create distance geometry")
                    for axle in ("front", "rear"):
                        if not obj(archive, prefix+axle+"Wheels.obj", optional=True):
                            item["review"].append("Empty "+axle+" wheel mesh")
                    for texture in ("colorMask.png", "normal.png"):
                        if texture not in files:
                            item["review"].append("Provide a fallback for "+texture)
                else:
                    item["near_triangles"] = sum(obj(archive, prefix+p) for p in files if p.endswith(".obj"))
                    if not item["near_triangles"]:
                        raise ValueError("Missing object in "+prefix)
                    item["review"].append("Uses shared atlas")
                items[key] = item
    if not items:
        raise ValueError("No model contracts found in " + str(folder))
    kits = [v for v in items.values() if v["category"] == "building"]
    totals = {field: sum(v[field] for v in kits) for field in ("near", "far", "slots", "aliases")}
    totals["attachments"] = sum(sum(k["sockets"].values()) for k in kits)
    totals["need_distance"] = sum(k["near"] > k["far"] for k in kits)
    return dict(usage="Reference only. No distribution clearance recorded.",
                counts=dict(Counter(item["category"] for item in items.values())),
                buildings=totals, shared_textures=shared, items=items)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, nargs="?", default=SOURCE)
    directory = ROOT / "Build/StreetStudy"
    directory.mkdir(parents=True, exist_ok=True)
    report = scan(parser.parse_args().folder)
    (directory / "catalog.json").write_text(json.dumps(report, indent=2, sort_keys=True)+"\n")
    print(report["counts"], report["buildings"])
