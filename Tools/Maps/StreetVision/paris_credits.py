"""Write one credit per source photograph actually used on each compiled wall.

Run python3 Tools/Maps/StreetVision/paris_credits.py Build/StreetVisionParis/smoke
after compiling. Only the compiled keys count. Candidate lists, unused downloads
and rejected predictions must never appear in the release credits.
"""

import argparse
import csv
import hashlib
import json
import os
from datetime import UTC, datetime
from pathlib import Path
from uuid import UUID

BUILD = Path(__file__).resolve().parents[3] / "Build"
CACHE = Path(os.environ.get("PARIS_SURVEY_ROOT", BUILD / "inputs/StreetVisionParis"))
STAC = "https://api.panoramax.xyz/api/collections"
HEADER = ("key", "author", "captured_utc", "license", "source")


def records(path):
    # The two input journals may still be appending later batches during a build.
    with path.open(encoding="utf-8") as stream:
        for line in stream:
            if not line.endswith("\n"):
                break
            yield json.loads(line)


def photo_keys(package, shops=False):
    # Before procedural fallbacks were added, all the records were photo-derived.
    keys = {}
    with package.open(encoding="utf-8") as stream:
        for line in stream:
            row = json.loads(line)
            key = row["key"]
            if key in keys:
                raise ValueError(f"Duplicate wall in {package}: {key}")
            keys[key] = row.get("surveyJob") if shops else row.get("basis")
    if not keys:
        raise ValueError(f"Empty release: {package}")
    if shops:
        return [k for k, job in keys.items() if job]
    if all(b is None for b in keys.values()):
        return list(keys)
    if not all(keys.values()):
        raise ValueError(f"Missing basis in mixed release: {package}")
    return [k for k, basis in keys.items() if basis in ("photo","partial")]


def credit(key, source):
    author = source["author"].strip()
    if not author or any(char in author for char in "\t\r\n"):
        raise ValueError(f"Invalid author for {key}")
    if source["licence"] != "etalab-2.0":
        raise ValueError(f"Unrecognised photo licence for {key}")
    when = datetime.fromisoformat(source["date"])
    if when.utcoffset() is None:
        raise ValueError(f"Missing UTC offset for {key}")
    utc = when.astimezone(UTC).isoformat().replace("+00:00", "Z")
    url = f"{STAC}/{UUID(source['collection'])}/items/{UUID(source['id'])}"
    return key, author, utc, source["licence"], url


def credits(keys, shops=False):
    if not keys:
        return []
    requested = set(keys)
    hashes = {}
    sub = "signs" if shops else "luna"
    for row in records(CACHE/sub/"predictions.jsonl"):
        key = row["key"]
        if key not in requested or not row.get("line"):
            continue
        if hashes.setdefault(key, row["sha256"]) != row["sha256"]:
            raise ValueError(f"Ambiguous prediction input for {key}")
    found = {}

    producers=CACHE / "photo-producers.json"
    names=json.loads(producers.read_text()) if producers.exists() else {}

    def add(key, digest, source):
        if digest != hashes.get(key):
            return
        by = names.get(source["id"])
        entry = credit(key, dict(source, author=" / ".join(by)) if by else source)
        if found.setdefault(key, entry) != entry:
            raise ValueError(f"Ambiguous photograph for {key}")

    # The original survey predates photos.jsonl. Recreate the city's key and
    # verify the exact crop that was sent to the model for this wall.
    pilot = BUILD / "StreetVision/sites.json"
    if pilot.exists():
        for site in json.loads(pilot.read_text(encoding="utf-8")):
            key = f"p5-{site['seed']}-{site['edge']}"
            if key in requested:
                path = BUILD / "inputs/StreetVision" / (site["key"] + "-wall.jpg")
                add(key, hashlib.sha256(path.read_bytes()).hexdigest(), site["source"])

    source = CACHE / "retail.jsonl" if shops and (CACHE / "retail.jsonl").exists() else CACHE / "photos.jsonl"
    for row in records(source):
        if row["key"] in requested and row["status"] == "ok":
            add(row["key"], row["sha256"], row["source"])
    missing = requested - found.keys()
    if missing:
        raise ValueError(
            f"Missing verified credits for {len(missing)} walls: {sorted(missing)[:5]}"
        )
    return [found[k] for k in keys]


def write(folder):
    package = folder / "ParisStreetVision.jsonl"
    geometry = credits(photo_keys(package))
    storefronts = credits(photo_keys(package, True), True)
    rows = sorted(set(geometry + storefronts))
    target = folder / "ParisStreetSources.tsv"
    temp = target.with_suffix(".tsv.tmp")
    with temp.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, delimiter="\t", lineterminator="\n")
        writer.writerow(HEADER)
        writer.writerows(rows)
    temp.replace(target)
    print(
        f"{target}: {len({r[0] for r in rows})} façades, {len({r[4] for r in rows})} photos, "
        f"{len({r[1] for r in rows})} authors"
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    folder = parser.add_mutually_exclusive_group(required=True)
    folder.add_argument("folder", type=Path, nargs="?")
    folder.add_argument("--output", type=Path, help="Compiled release directory")
    args = parser.parse_args()
    write(args.folder or args.output)
