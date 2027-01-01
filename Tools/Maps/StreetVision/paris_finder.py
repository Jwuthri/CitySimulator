"""Build one offline finder.html from an indexed Paris StreetVision release.

Run python3 Tools/Maps/StreetVision/paris_finder.py Build/StreetVisionParis/glass
after paris_lookup.py and paris_sign_conflicts.py, before paris_gallery.py.
The HTML includes its own compressed data and uses no remote scripts or tiles.
"""

import argparse
import base64
import csv
import gzip
import json
import re
import sqlite3
import time
from contextlib import closing
from pathlib import Path

BASIS = ("photo", "inferred", "retained", "partial")
SOURCES = ("mapped", "photo", "detail")
TEMPLATE = Path(__file__).with_suffix(".html")


def read_json(path, fallback):
    if not path.exists():
        return fallback
    return json.loads(path.read_text(encoding="utf-8"))


def credits(path):
    if not path.exists():
        return {}
    result = {}
    with path.open(encoding="utf-8") as f:
        for record in csv.DictReader(f, delimiter="\t"):
            url = record["source"]
            if not re.fullmatch(
                r"https://api\.panoramax\.xyz/api/collections/[0-9a-f-]+/items/[0-9a-f-]+",
                url,
            ):
                raise ValueError(f"Unexpected attribution URL at {record['key']}")
            result.setdefault(record["key"], []).append([record["author"], record["captured_utc"][:10], url])
    return result


def payload(db, folder):
    survey = read_json(folder / "coverage.json", {})
    package = db.execute(
        "SELECT value FROM metadata WHERE name='package_sha256'"
    ).fetchone()[0]
    if survey and survey["sha256"]["ParisStreetVision.jsonl"] != package:
        raise ValueError("ParisBuildings.sqlite is out of date for this release")
    report = read_json(folder / "sign-conflicts.json", None)
    if report is None:
        raise FileNotFoundError(folder / "sign-conflicts.json")
    conflicts = {(x["key"], x["opening"]): x for x in report["conflicts"]}
    if len(conflicts) != report["totals"]["ambiguous_signs"]:
        raise ValueError("Inconsistent ambiguous sign count")
    references = credits(folder / "ParisStreetSources.tsv")
    wanted = {p["site"]: i for i, p in enumerate(read_json(folder / "poses.json", []))}
    rows = {}
    # Format shared with paris_finder.html. Primary attributes are positional
    # for compactness. Only present labels occupy space in the detail object.
    sql = """SELECT id,key,basis,arr,lat,lon,rnb,street,width_m,game_eave_m,
                    coalesce(donor,retained_reason) FROM walls ORDER BY id"""
    for ident, key, basis, arr, lat, lon, rnb, street, width, eave, extra in db.execute(
        sql
    ):
        details = {}
        if key in references:
            details["ref"] = references[key]
        rows[ident] = [
            key,
            BASIS.index(basis),
            arr,
            round(lat, 6),
            round(lon, 6),
            rnb,
            street,
            round(width, 1),
            None if eave is None else round(eave, 1),
            extra,
            details,
        ]
    if not rows:
        raise ValueError("Empty Paris index")
    for ident, kind, text, status, ref, lat, lon in db.execute(
        """SELECT wall_id,kind,text,status,source_id,lat,lon
           FROM labels WHERE kind!='street' ORDER BY id"""
    ):
        info = rows[ident][-1]
        if kind == "address":
            target = "addresses" if status == "inside" else "nearby"
            info.setdefault(target, []).append([text, lat, lon])
        elif kind == "building":
            names = info.setdefault("names", [])
            if not any(previous[0] == text for previous in names):
                names.append([text, status])
        elif kind == "place":
            if not re.fullmatch(
                r"https://www\.openstreetmap\.org/(node|way|relation)/\d+", ref or ""
            ):
                raise ValueError(f"Unexpected mapped place link on {rows[ident][0]}")
            info.setdefault("places", []).append([text, ref])
    for ident, index, name, source, left, right in db.execute(
        """SELECT wall_id,opening,inscription,signSource,left,right
           FROM storefronts WHERE inscription IS NOT NULL ORDER BY wall_id,opening"""
    ):
        row = rows[ident]
        conflict = conflicts.pop((row[0], index), None)
        sign = [index, name, SOURCES.index(source), round(left, 4), round(right, 4)]
        if conflict:
            if (conflict["inscription"], conflict["sign_source"]) != (name, source):
                raise ValueError(f"Stale sign conflict on {row[0]} opening {index}")
            sign.append(
                [
                    [x["wall"], x["name"], x["distance_m"]]
                    for x in conflict["candidates"]
                ]
            )
        row[-1].setdefault("signs", []).append(sign)
    if conflicts:
        raise ValueError("Conflict report contains missing signs")
    signs = db.execute(
        "SELECT signed_openings,photo+detail FROM signage_coverage"
    ).fetchone()
    if signs[1] != report["totals"]["photo_or_detail_signs"]:
        raise ValueError("Transcription coverage does not match the sign audit")

    # Lead with the same locations used in the comparison gallery, then
    # frontages with an address, before less fully documented records.
    def priority(row):
        return wanted.get(row[0], 10**6), "addresses" not in row[-1]

    return {
        "rows": sorted(rows.values(), key=priority),
        "signs": signs[0],
        "uncertain": len(report["conflicts"]),
        "gallery": bool(wanted),
    }


def generate(folder):
    folder = Path(folder).resolve()
    source = (folder / "ParisBuildings.sqlite").as_uri() + "?mode=ro"
    with closing(sqlite3.connect(source, uri=True)) as db:
        data = payload(db, folder)
    raw = json.dumps(
        data, ensure_ascii=False, allow_nan=False, separators=(",", ":")
    ).encode()
    encoded = base64.b64encode(gzip.compress(raw, compresslevel=5, mtime=0)).decode(
        "ascii"
    )
    template = TEMPLATE.read_text(encoding="utf-8")
    sentinel = "__FINDER_GZIP__"
    if template.count(sentinel) != 1:
        raise ValueError("Expected one embedded database slot")
    target = folder / "finder.html"
    temp = target.with_suffix(".html.tmp")
    temp.write_text(template.replace(sentinel, encoded), encoding="utf-8")
    temp.replace(target)
    return target


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    start = time.perf_counter()
    dest = generate(parser.parse_args().folder)
    print(
        f"{dest} · {dest.stat().st_size:,} bytes · {time.perf_counter() - start:.2f} seconds"
    )
