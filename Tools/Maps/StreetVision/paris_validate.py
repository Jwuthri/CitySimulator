"""Offline audit of a ParisStreetVision release. No network or model access.

Usage: python3 Tools/Maps/StreetVision/paris_validate.py Build/StreetVisionParis/release
Use --partial for a work-in-progress subset. Reports JSON on stdout and exits 1
on errors. --output also saves the report. --no-image-hashes skips wall reads.
"""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
import math
import os
from pathlib import Path
import re
import struct
import sys
import unicodedata

ROOT = Path(__file__).resolve().parents[3]
INPUT = Path(os.environ.get("PARIS_SURVEY_ROOT", ROOT / "Build/inputs/StreetVisionParis"))
HEADER = struct.Struct("<4sqi")
ENTRY = struct.Struct("<iii4fqiIBH")
ROOFS = ("zinc", "mansard", "slate", "terracotta", "flat")


def lines(path):
    with path.open(encoding="utf-8") as stream:
        for n, line in enumerate(stream, 1):
            if not line.strip():
                continue
            try:
                yield n, json.loads(line)
            except (ValueError, TypeError) as exc:
                raise ValueError(f"{path}:{n}: {exc}") from exc


def digest(path):
    h = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def num(x):
    return isinstance(x, (float, int)) and not isinstance(x, bool) and math.isfinite(x)


def inrange(x, lo, hi):
    return num(x) and lo <= x <= hi


class Issues:
    def __init__(self):
        self.counts = Counter()
        self.examples = defaultdict(list)

    def add(self, code, detail):
        self.counts[code] += 1
        if len(self.examples[code]) < 8:
            self.examples[code].append(str(detail)[:220])

    def report(self):
        return {k: {"count": n, "examples": self.examples[k]}
                for k, n in sorted(self.counts.items())}


def validate_geometry(r, error):
    key = r.get("key", "?")
    def check(ok, code):
        if not ok:
            error.add(code, key)
        return ok

    check(isinstance(key, str) and bool(key), "key")
    n, edge = r.get("vertices"), r.get("edge")
    check(type(n) is int and 3 <= n <= 65535 and type(edge) is int and 0 <= edge < n,
          "ring")
    check(type(r.get("seed")) is int and -(2**31) <= r["seed"] < 2**31, "seed")
    for field in ("startX", "startZ"):
        check(inrange(r.get(field), -1000000, 1000000), field)
    check(inrange(r.get("width"), 1, 512), "width")
    check(num(r.get("eave")) and 3 < r["eave"] <= 128, "eave")
    check(inrange(r.get("ground"), 1.5, 10), "ground")
    if num(r.get("eave")) and num(r.get("ground")):
        check(r["eave"] > r["ground"] or (r.get("rows")==[] and r["ground"]==r["eave"] and r.get("basis")=="inferred" and r.get("dormers")=="none"), "ground_above_eave")
    tint = r.get("tint")
    check(isinstance(tint, list) and len(tint) == 3 and
          all(type(v) is int and 0 <= v <= 255 for v in tint), "tint")
    check(type(r.get("bays")) is int and 1 <= r["bays"] <= 32, "bays")
    rows = r.get("rows")
    if not check(isinstance(rows, list) and len(rows) <= 32, "rows"):
        return
    check(r.get("upper_floors") == len(rows), "floor_count")
    bottom = r.get("ground")
    for row in rows:
        if not check(isinstance(row, dict), "row_type"):
            continue
        b, t = row.get("bottom"), row.get("top")
        check(num(b) and num(bottom) and abs(b-bottom) < .05 and num(t) and t > bottom+1.2,
              "floor_height")
        check(inrange(row.get("left"), 0, 1) and inrange(row.get("right"), 0, 1)
              and row["left"] <= row["right"], "floor_span")
        xs, ws = row.get("x"), row.get("w")
        if check(isinstance(xs, list) and isinstance(ws, list) and
                 1 <= len(xs) <= 32 and len(xs) == len(ws), "windows"):
            check(all(inrange(x, 0, 1) for x in xs) and
                  all(a < b for a, b in zip(xs, xs[1:])), "window_positions")
            check(num(r.get("width")) and all(num(w) and 0 < w <= r["width"] for w in ws),
                  "window_widths")
        for field in ("blinds", "cloth", "pots"):
            if field in row:
                values = row[field]
                if check(isinstance(values, list) and isinstance(xs, list)
                         and len(values) == len(xs), "row_" + field):
                    if field == "blinds":
                        check(all(inrange(x, 0, 1) for x in values), "blind_values")
                    elif field == "cloth":
                        check(all(type(x) is int and 0 <= x <= 0xffffff for x in values),
                              "cloth_values")
                    else:
                        check(all(type(x) is bool for x in values), "pot_values")
        bottom = t
    check(num(bottom) and num(r.get("eave")) and abs(bottom-r["eave"]) < .05, "top_eave")
    openings = r.get("openings")
    if check(isinstance(openings, list) and len(openings) <= 64, "openings"):
        for op in openings:
            check(isinstance(op, dict) and inrange(op.get("left"), 0, 1)
                  and inrange(op.get("right"), 0, 1) and op["left"] < op["right"],
                  "opening_span")


def clean_sign(raw):
    text = " ".join(unicodedata.normalize("NFC", raw).split()) if isinstance(raw, str) else ""
    if (len(text) > 40 or sum(c.isalpha() for c in text) < 2 or
            any(not (c.isalpha() or c in " -&.'’·") for c in text) or
            re.search(r"(?i)^(unknown|n/a|none|unreadable|illisible|null)$|www\.|\.fr\b|\.com\b", text)):
        return ""
    return text


def sign_overlap(op, shop):
    """Fraction of the rendered opening covered in original wall-image pixels."""
    if not all(num(x) for x in (op.get("left"), op.get("right"), shop.get("left"), shop.get("right"))):
        return 0
    left = (op["left"] + .015) / 1.03
    right = (op["right"] + .015) / 1.03
    a, b = shop["left"] / 100, shop["right"] / 100
    return max(0, min(right, b)-max(left, a)) / max(1e-9, right-left)


class RetailEvidence:
    """Verify model output against its immutable input and completed job."""
    def __init__(self, photos, errors, image_hashes):
        self.photos, self.errors, self.image_hashes = photos, errors, image_hashes
        self.pred = {}
        self.jobs = {}
        self.letters = {}
        for kind, folder in (("signs", INPUT / "signs"), ("lettering", INPUT / "lettering")):
            path = folder / "predictions.jsonl"
            if path.exists():
                for _, p in lines(path):
                    key = p.get("key")
                    if (kind, key) in self.pred:
                        errors.add("duplicate_" + kind + "_prediction", key)
                    self.pred[kind, key] = p
        path = INPUT / "letters.jsonl"
        if path.exists():
            self.letters = {r["key"]: r for _, r in lines(path) if r.get("status") == "ok"}

    def read(self, kind, key, job):
        p = self.pred.get((kind, key))
        if not p or not p.get("line") or not job or p.get("job") != job:
            self.errors.add("retail_prediction_join", (kind, key, job))
            return None
        ident = kind, job
        if ident not in self.jobs:
            folder = INPUT / kind / "jobs" / job[:2] / job
            try:
                self.jobs[ident] = (json.loads((folder / "inputs.json").read_text()),
                                    json.loads((folder / "complete.json").read_text()))
            except (OSError, ValueError):
                self.jobs[ident] = None
        if not self.jobs[ident]:
            self.errors.add("retail_job_missing", ident)
            return None
        manifest, complete = self.jobs[ident]
        i = p.get("index")
        inputs, outputs = manifest.get("inputs", []), complete.get("lines", [])
        if (manifest.get("model") != "gpt-6-luna" or manifest.get("via") != "codex-chatgpt"
                or complete.get("job") != job):
            self.errors.add("retail_job_provider", ident)
        if not (type(i) is int and 1 <= i <= len(inputs) and i <= len(outputs)):
            self.errors.add("retail_job_index", (kind, key, i))
            return None
        if inputs[i-1].get("key") != key or inputs[i-1].get("sha256") != p.get("sha256"):
            self.errors.add("retail_job_input", (kind, key))
        output = outputs[i-1]
        if isinstance(output, str):
            numbered = re.match(r"^(\d+)[\s.:)]+(.+)$", output.strip().strip(" `*"))
            if numbered and int(numbered[1]) == i:
                output = numbered[2]
        if output != p.get("line"):
            self.errors.add("retail_job_output", (kind, key))
        if kind == "signs":
            if key not in self.photos or self.photos[key].get("sha256") != p.get("sha256"):
                self.errors.add("retail_photo_hash", key)
            elif self.image_hashes:
                root = "retail" if (INPUT / "retail.jsonl").exists() else "walls"
                path = INPUT / root / (key + ".jpg")
                if not path.is_file() or digest(path) != p["sha256"]:
                    self.errors.add("retail_file_hash", key)
        else:
            frame = self.letters.get(key)
            if not frame or frame.get("sha256") != p.get("sha256"):
                self.errors.add("detail_input_hash", key)
            elif self.image_hashes:
                path = INPUT / frame.get("path", "")
                if not path.is_file() or digest(path) != p.get("sha256"):
                    self.errors.add("detail_image_hash", key)
        try:
            value = json.loads(p["line"])
            if kind == "signs" and self.photos.get(key, {}).get("extent") == "lower":
                value.update(skin="unknown", columns=0, bands=0)
            return value
        except (TypeError, ValueError):
            self.errors.add("retail_output_json", (kind, key))
            return None

    def detail(self, key, index, job, wall, shop, name, survey_job):
        frame = self.letters.get(key, {})
        if (key != f"{wall}~{index}" or frame.get("wall") != wall or frame.get("index") != index
                or frame.get("sign_job") != survey_job
                or frame.get("bounds") != [shop.get("left"), shop.get("right")]):
            self.errors.add("detail_opening_join", (key, wall, index))
        if frame.get("wall_sha256") != self.photos.get(wall, {}).get("sha256"):
            self.errors.add("detail_wall_hash", key)
        value = self.read("lettering", key, job)
        if value is not None and clean_sign(value) != name:
            self.errors.add("detail_text", (wall, key))
        if clean_sign(shop.get("sign")):
            self.errors.add("detail_overwrites_photo_text", (wall, index))


def audit_retail(r, s, evidence, errors, warnings):
    key = r["key"]
    c = Counter()
    job = r.get("surveyJob")
    survey = evidence.read("signs", key, job) if job else None
    if job:
        c["additional_survey"] += 1
    skin = r.get("skin")
    if "film" in r:
        if (skin not in ("glass", "ribbon") or not survey or survey.get("skin") != skin
                or len(r["film"]) != 36 or not all(type(v) is int and 0 <= v <= 0xffffff for v in r["film"])):
            errors.add("glazing_evidence", key)
        else:
            from paris_materials import panel_palette
            if r["film"] != panel_palette(key, r["eave"]):
                errors.add("glazing_sample", key)
            c["sampled_glazing"] += 1
    if skin == "blank":
        if not survey or survey.get("skin") != "blank" or r.get("basis") != "inferred":
            errors.add("blind_wall_evidence", key)
        c["blind_wall"] += 1
    if survey and survey.get("skin") == "brick" and r.get("masonry") == "brick" and skin not in ("glass","ribbon"):
        c["surveyed_brick"] += 1
    if skin is not None and skin not in ("glass", "ribbon", "modern", "historic", "brick", "blank", "unknown"):
        errors.add("skin_value", (key, skin))
    if skin in ("glass", "ribbon"):
        c[skin] += 1
        for field in ("panels", "bands"):
            if not (type(r.get(field)) is int and 1 <= r[field] <= 64):
                errors.add("skin_" + field, key)
        if type(r.get("panels")) is int and r["panels"] > 0 and num(r.get("width")):
            if not .4 <= r["width"]/r["panels"] <= 4.5:
                warnings.add("unusual_panel_width", key)
        if type(r.get("bands")) is int and r["bands"] > 0 and num(r.get("eave")):
            if not .5 <= r["eave"]/r["bands"] <= 5:
                warnings.add("unusual_panel_height", key)
    elif any(r.get(f) not in (None, 0) for f in ("panels", "bands")):
        errors.add("non_glass_panels", key)
    c["single_storey"] += not bool(r.get("rows"))
    shops = [op for op in r.get("openings", []) if op.get("kind") in ("display", "shutter")]
    c["fronts_with_shops"] += bool(shops)
    c["shops"] += len(shops)
    c["fronts_with_labels"] += any(op.get("inscription") for op in shops)
    mapped = {p["text"] for p in s.get("places", []) if p.get("match") == "inside"}
    mapped &= set(r.get("places") or [])
    anchored = {}
    if any(op.get("signSource") == "mapped" for op in shops):
        from paris_retail import sign_anchors
        anchors = sign_anchors(s, r, shops)
        anchored = {id(shops[i]): name for i, name in anchors.items()}
    for op in r.get("openings", []):
        glaze = op.get("glaze")
        if glaze is not None and not (isinstance(glaze, list) and len(glaze) == 8
                                      and all(type(v) is int and 0 <= v <= 0xffffff for v in glaze)):
            errors.add("glaze_palette", key)
        for field in ("enamel", "ink"):
            if field in op and not (type(op[field]) is int and 0 <= op[field] <= 0xffffff):
                errors.add("shop_" + field, key)
        name, source = op.get("inscription"), op.get("signSource")
        if not name and not source:
            continue
        if (op.get("kind") not in ("display", "shutter") or not isinstance(name, str)
                or not name or (source != "mapped" and clean_sign(name) != name)):
            errors.add("sign_text_or_kind", key)
            continue
        if source is None:
            warnings.add("legacy_sign_without_source", key)
            continue
        if source == "mapped":
            c["sign_text_mapped"] += 1
            if name not in mapped:
                errors.add("sign_unmapped", (key, name))
            elif anchored.get(id(op)) != name:
                errors.add("sign_off_frontage", (key, name))
        elif source in ("photo", "detail"):
            c["sign_text_" + source] += 1
            candidates = (survey or {}).get("shops", [])
            if source == "photo":
                matches = [p for p in candidates if clean_sign(p.get("sign")) == name
                           and sign_overlap(op, p) >= .5]
                if not matches:
                    errors.add("sign_photo_opening", (key, name))
            else:
                dk, dj = op.get("detailKey"), op.get("detailJob")
                frame = evidence.letters.get(dk, {})
                i = frame.get("index")
                if not (type(i) is int and 0 <= i < len(candidates)):
                    errors.add("detail_opening_index", (key, dk))
                    continue
                original = candidates[i]
                if not dk or sign_overlap(op, original) < .5:
                    errors.add("detail_opening_overlap", (key, dk))
                evidence.detail(dk, i, dj, key, original, name, job)
        else:
            errors.add("sign_source", (key, source))
    return c


def visual_flags(r):
    """Heuristics for review, not runtime rejection criteria."""
    flags = set()
    width = r["width"]
    if width > 50:
        flags.add("wide_frontage")
    if r["eave"] > 35:
        flags.add("tall_frontage")
    for row in r["rows"]:
        pitch = row["top"] - row["bottom"]
        if pitch < 2.25 or pitch > 4.6:
            flags.add("unusual_floor_pitch")
        spans = [(x-w/(2*width), x+w/(2*width)) for x, w in zip(row["x"], row["w"])]
        if spans and (spans[0][0] < -.005 or spans[-1][1] > 1.005):
            flags.add("window_beyond_frontage")
        if any(b > c+.005 for (_, b), (c, _) in zip(spans, spans[1:])):
            flags.add("overlapping_windows")
    return flags


def audit_index(file, errors):
    """Yield JSON records while checking their byte-index entries and offsets."""
    index = file.with_suffix(".idx")
    if not index.exists():
        errors.add("index_missing", index)
        yield from (r for _, r in lines(file))
        return
    with file.open("rb") as data, index.open("rb") as idx:
        header = idx.read(HEADER.size)
        if len(header) != HEADER.size:
            errors.add("index_header", index)
            yield from (r for _, r in lines(file))
            return
        magic, size, count = HEADER.unpack(header)
        if magic != b"PSV1" or size != file.stat().st_size or not 0 <= count <= 1000000:
            errors.add("index_header", (magic, size, count))
            yield from (r for _, r in lines(file))
            return
        offset = 0
        for raw in data:
            r = json.loads(raw)
            entry = idx.read(ENTRY.size)
            if len(entry) != ENTRY.size:
                errors.add("index_truncated", offset)
            else:
                seed, n, edge, x, z, width, eave, start, length, tint, roof, alen = ENTRY.unpack(entry)
                address = idx.read(alen)
                if (seed, n, edge) != (r.get("seed"), r.get("vertices"), r.get("edge")):
                    errors.add("index_identity", r.get("key"))
                if not all(num(r.get(k)) and abs(v-r[k]) < .02 for k, v in
                           (("startX", x), ("startZ", z), ("width", width), ("eave", eave))):
                    errors.add("index_geometry", r.get("key"))
                if start != offset or length != len(raw) or address != (r.get("address") or "").encode():
                    errors.add("index_offset_or_address", r.get("key"))
                expected = r.get("tint") or [230, 220, 208]
                if len(expected) == 3 and all(type(v) is int for v in expected):
                    if tint != (expected[0] << 16 | expected[1] << 8 | expected[2]):
                        errors.add("index_tint", r.get("key"))
                expected_roof = ROOFS.index(r["roof"]) if r.get("roof") in ROOFS else 0
                if roof != expected_roof:
                    errors.add("index_roof", r.get("key"))
            offset += len(raw)
            yield r
        if idx.read(1):
            errors.add("index_trailing", index)
        # Count records independently of the index header.
        with file.open("rb") as check:
            actual = sum(1 for _ in check)
        if actual != count:
            errors.add("index_count", (actual, count))


def load_inventory(errors):
    inventory = {}
    originals = {}
    original_file = ROOT / "Build/StreetVision/sites.json"
    if not original_file.exists():
        errors.add("original_inventory_missing", original_file)
    else:
        for s in json.loads(original_file.read_text()):
            original_id = s["key"]
            key = f"p5-{s['seed']}-{s['edge']}"
            s.update(key=key, arr=6, source_map="5.city", building="original-"+str(s["seed"]), piece=0)
            originals[key] = ROOT / "Build/inputs/StreetVision" / (original_id + "-wall.jpg")
            inventory[key] = s
    for name in ("inventory_paris.jsonl", "inventory_world.jsonl"):
        path = INPUT / name
        if not path.exists():
            errors.add("inventory_missing", path)
            continue
        for _, s in lines(path):
            k = s["key"]
            if k in inventory:
                errors.add("inventory_duplicate_key", k)
                continue
            inventory[k] = s
    return inventory, originals


def part(s):
    return (s.get("source_map"), s.get("building"), s.get("piece"))


def audit(folder, partial=False, image_hashes=True):
    errors, warnings = Issues(), Issues()
    inventory, originals = load_inventory(errors)
    photos = {}
    photo_path = INPUT / "photos.jsonl"
    if photo_path.exists():
        for _, p in lines(photo_path):
            if p.get("status") == "ok":
                k = p["key"]
                if k in photos and photos[k].get("sha256") != p.get("sha256"):
                    warnings.add("multiple_photo_versions", k)
                photos[k] = p
    else:
        errors.add("photos_manifest_missing", photo_path)
    retail_photos = photos
    if (INPUT / "retail.jsonl").exists():
        retail_photos = {}
        for _, r in lines(INPUT / "retail.jsonl"):
            if r["status"] != "ok" or r["key"] in retail_photos:
                errors.add("retail_camera_identity", r["key"])
            retail_photos[r["key"]] = r
    retail_evidence = RetailEvidence(retail_photos, errors, image_hashes)
    predictions = {}
    pred_path = INPUT / "luna/predictions.jsonl"
    if pred_path.exists():
        for _, p in lines(pred_path):
            k = p["key"]
            if k in predictions and predictions[k] != p:
                errors.add("conflicting_predictions", k)
            predictions[k] = p
    else:
        errors.add("predictions_missing", pred_path)
    # Direct observations can be retained as donors even when their own shell
    # is deliberately excluded from the release.
    direct_path = folder / "direct/ParisStreetVision.jsonl"
    direct = {}
    if direct_path.exists():
        for _, row in lines(direct_path):
            direct[row["key"]] = row.get("upper_floors")
    elif not partial:
        errors.add("direct_inventory_missing", direct_path)
    attrs = {}
    ap = INPUT / "attributes.jsonl"
    if ap.exists():
        for _, a in lines(ap):
            k = a["key"]
            if k in attrs:
                errors.add("duplicate_attribute", k)
            if k not in inventory:
                errors.add("orphan_attribute", k)
            for field in ("h", "height", "eave", "levels"):
                if field in a and (not num(a[field]) or a[field] < 0):
                    errors.add("attribute_value", (k, field, a[field]))
            attrs[k] = a
    elif not partial:
        errors.add("attributes_missing", ap)

    counts = defaultdict(Counter)
    parts = defaultdict(set)
    for s in inventory.values():
        ar = str(s.get("arr", ""))
        if ar not in {str(i) for i in range(1, 21)}:
            errors.add("inventory_district", (s["key"], ar))
        counts[ar]["edges"] += 1
        parts[ar].add(part(s))
    for ar in parts:
        counts[ar]["parts"] = len(parts[ar])

    file = folder / "ParisStreetVision.jsonl"
    if not file.exists():
        errors.add("release_missing", file)
        return {"errors": errors.report(), "warnings": warnings.report()}
    seen, identities, used_parts, sources, donors, job_cache = set(), set(), defaultdict(set), set(), Counter(), {}
    photo_parts = defaultdict(set)
    bases = {}
    direct_floors_changed = set()
    facts = {}
    direct_hashes = {}
    distributions = defaultdict(Counter)
    measured_orig = set()
    for r in audit_index(file, errors):
        k = r.get("key")
        validate_geometry(r, errors)
        if not isinstance(k, str) or not k:
            continue
        if k in seen:
            errors.add("duplicate_release_key", k)
        seen.add(k)
        vals = [r.get(x) for x in ("seed", "vertices", "startX", "startZ", "edge")]
        if all(num(x) for x in vals):
            ident = (vals[0], vals[1], round(vals[2], 2), round(vals[3], 2), vals[4])
            if ident in identities:
                errors.add("duplicate_geometry", k)
            identities.add(ident)
        s = inventory.get(k)
        if not s:
            errors.add("release_not_in_inventory", k)
            continue
        ar = str(s["arr"])
        c = counts[ar]
        c["records"] += 1
        used_parts[ar].add(part(s))
        if (r.get("seed"), r.get("vertices"), r.get("edge")) != (s["seed"], s["n"], s["edge"]):
            errors.add("inventory_identity", k)
        if not (num(r.get("startX")) and num(r.get("startZ")) and num(r.get("width"))
                and abs(r["startX"]-s["start"][0]) < .01
                and abs(r["startZ"]-s["start"][1]) < .01
                and abs(r["width"]-s["width"]) < .025):
            errors.add("inventory_geometry", k)
        addresses = [a["text"] for a in s.get("addresses", []) if a.get("match") == "inside"]
        places = [a["text"] for a in s.get("places", []) if a.get("match") == "inside"]
        if (r.get("address") or "") != (addresses[0] if addresses else ""):
            errors.add("unmapped_address", k)
        if not isinstance(r.get("places", []), list) or any(p not in places for p in r.get("places", [])):
            errors.add("unmapped_place", k)
        if isinstance(r.get("places"), list) and len(set(r["places"])) != len(r["places"]):
            errors.add("duplicate_place", k)
        if r.get("name") and r["name"] not in {a["text"] for a in s.get("names", [])
                                                if a.get("match") == "inside"}:
            errors.add("unmapped_name", k)
        c["addresses"] += bool(r.get("address"))
        c["places"] += bool(r.get("places"))
        c.update(audit_retail(r, s, retail_evidence, errors, warnings))
        if k in attrs:
            c["attribute_matches"] += 1
            distributions["attribute_sources"][str(attrs[k].get("source", "unknown"))] += 1
        basis = r.get("basis", "photo")
        if basis not in ("photo", "inferred", "partial"):
            errors.add("unknown_basis", (k, basis))
            continue
        bases[k] = basis
        facts[k] = (r.get("roof"), r.get("wall"), r.get("eave"))
        try:
            for flag in visual_flags(r):
                warnings.add(flag, k)
        except (TypeError, KeyError, ZeroDivisionError):
            errors.add("visual_geometry", k)
        c[basis] += 1
        if basis == "photo":
            c["compiled"] += 1
            photo_parts[ar].add(part(s))
        distributions["wall"][str(r.get("wall", "unknown"))] += 1
        distributions["roof"][str(r.get("roof", "unknown"))] += 1
        distributions["floors"][str(r.get("upper_floors", "unknown"))] += 1
        if basis in ("inferred", "partial"):
            donor = r.get("donor")
            if donor:
                if not isinstance(donor, str) or donor not in predictions or (
                        direct and donor not in direct):
                    errors.add("unknown_donor", (k, donor))
                else:
                    donors[donor] += 1
            elif not partial:
                errors.add("donor_missing", k)
            if basis == "inferred":
                continue
            obs = r.get("observedRows", 0)
            stop = r.get("observedHeight", 0)
            source = photos.get(k, {})
            if (source.get("extent") != "lower" or source.get("observed") != stop or
                type(obs) is not int or not 1 <= obs <= min(len(r["rows"]), direct.get(k, 0)) or
                r["rows"][obs-1]["top"] > stop):
                errors.add("partial_extent", k)
            else:
                c["observed_lower_rows"] += obs
        elif photos.get(k, {}).get("extent") == "lower":
            errors.add("partial_reported_as_full", k)
        if basis == "photo" and k in direct and direct[k] != r.get("upper_floors"):
            direct_floors_changed.add(k)
        if k in originals:
            measured_orig.add(k)
        p = predictions.get(k)
        if not p or not p.get("line") or not p.get("job"):
            errors.add("photo_missing_luna", k)
        if k not in originals:
            photo = photos.get(k)
            if not photo:
                errors.add("photo_missing_manifest", k)
            else:
                src = photo.get("source") or {}
                if not src.get("id") or not src.get("licence") or not src.get("author"):
                    errors.add("photo_attribution_incomplete", k)
                if src.get("id"):
                    sources.add(src["id"])
                if p and photo.get("sha256") != p.get("sha256"):
                    errors.add("prediction_photo_hash", k)
        else:
            original_src = s.get("source") or {}
            if original_src.get("id"):
                sources.add(original_src["id"])
        if image_hashes:
            wall = originals.get(k, INPUT / "walls" / (k + ".jpg"))
            if not wall.exists():
                errors.add("wall_missing", k)
            else:
                sha = digest(wall)
                direct_hashes[k] = sha
                if p and sha != p.get("sha256"):
                    errors.add("wall_hash", k)
        if p and p.get("job"):
            job = p["job"]
            if job not in job_cache:
                job_dir = INPUT / "luna/jobs" / job[:2] / job
                try:
                    manifest = json.loads((job_dir / "inputs.json").read_text())
                    complete = json.loads((job_dir / "complete.json").read_text())
                    job_cache[job] = (manifest, complete)
                except (OSError, ValueError):
                    job_cache[job] = None
            job_data = job_cache[job]
            if not job_data:
                errors.add("luna_job_missing", (k, job))
            else:
                manifest, complete = job_data
                i = p.get("index")
                inputs = manifest.get("inputs", [])
                output = complete.get("lines", [])
                if manifest.get("model") != "gpt-6-luna" or manifest.get("via") != "codex-chatgpt":
                    errors.add("luna_provider", (k, job))
                if not (type(i) is int and 1 <= i <= len(inputs) and
                        inputs[i-1].get("key") == k and inputs[i-1].get("sha256") == p.get("sha256")):
                    errors.add("luna_input_join", k)
                if type(i) is int:
                    expected = output[i-1] if 1 <= i <= len(output) else None
                    if isinstance(expected, str) and expected.startswith(str(i) + " "):
                        expected = expected.split(" ", 1)[1]
                    if expected != p.get("line"):
                        errors.add("luna_output_join", k)

    for ar in counts:
        counts[ar]["enhanced_parts"] = len(used_parts[ar])
        counts[ar]["photo_parts"] = len(photo_parts[ar])
    missing_original = set(originals) - measured_orig
    if missing_original:
        (warnings if partial else errors).add("original_photo_missing", sorted(missing_original)[:20])
    missing = set(inventory) - seen
    excluded = folder / "retained.jsonl"
    if not excluded.exists():
        excluded = folder / "excluded.jsonl"
    excluded_keys = set()
    if excluded.exists():
        for _, ex in lines(excluded):
            k = ex.get("key")
            if k in seen:
                errors.add("excluded_also_compiled", k)
            if k not in inventory:
                errors.add("excluded_not_in_inventory", k)
            if k in excluded_keys:
                errors.add("duplicate_exclusion", k)
            excluded_keys.add(k)
            if k in inventory:
                counts[str(inventory[k]["arr"])]["retained"] += 1
    unaccounted = missing - excluded_keys
    if unaccounted:
        (warnings if partial else errors).add("inventory_unaccounted",
                                              f"{len(unaccounted)} keys; e.g. {sorted(unaccounted)[:5]}")
    if excluded_keys:
        warnings.add("retained_frontages" if excluded.name == "retained.jsonl"
                     else "excluded_frontages", len(excluded_keys))

    # Constraint provenance is recorded for the primary frontage of each
    # physical part, which may differ from the current frontage.
    cp = folder / "constraints.jsonl"
    constraint_keys = set()
    if cp.exists():
        for _, row in lines(cp):
            k, main = row.get("key"), row.get("main")
            if k in constraint_keys or k not in seen:
                errors.add("constraint_key", k)
            constraint_keys.add(k)
            if main not in inventory or k not in inventory:
                errors.add("constraint_main", (k, main))
                continue
            if part(inventory[k]) != part(inventory[main]):
                errors.add("constraint_wrong_part", (k, main))
            a = attrs.get(main, {})
            if row.get("attributes", "") != a.get("source", ""):
                errors.add("constraint_attributes", k)
            if row.get("basis") != bases.get(k):
                errors.add("constraint_basis", k)
            expected_src = "IGN" if a.get("eave") else a.get("height_src") or "fit"
            if row.get("eave_src") != expected_src:
                errors.add("constraint_eave_source", k)
            roof, wall, eave = facts.get(k, (None, None, None))
            shape = a.get("roof_shape")
            expected_roof = ("flat" if shape == "flat" else "mansard"
                             if shape in ("mansard", "gambrel") else
                             {"slate": "slate", "tiles": "terracotta",
                              "zinc": "zinc"}.get(a.get("roof_material")))
            if expected_roof and roof != expected_roof:
                errors.add("constraint_roof", (k, roof, expected_roof))
            if a.get("eave") and num(eave) and abs(eave-a["eave"]) > .0011:
                errors.add("constraint_eave", (k, eave, a["eave"]))
            material = a.get("wall_material")
            expected_wall = {"stone": "pale limestone", "brick": "red brick",
                             "concrete": "gray stone", "concrete_block": "gray stone",
                             "plaster": "white plaster", "metal": "gray stone",
                             "glass": "gray stone", "wood": "sandstone"}.get(material)
            # A part with a directly surveyed primary frontage inherits its
            # measured finish on the other walls of that same part.
            if (row.get("basis") == "inferred" and main not in direct and expected_wall and wall != expected_wall
                    and not (material == "brick" and wall == "brown brick")):
                errors.add("constraint_wall_material", (k, wall, expected_wall))
            distance = row.get("donor_distance")
            if distance is not None and not (num(distance) and distance >= 0):
                errors.add("constraint_donor_distance", k)
            counts[str(inventory[k]["arr"])]["ign_eave"] += bool(a.get("eave"))
        if constraint_keys != seen:
            errors.add("constraint_coverage", (len(seen-constraint_keys), len(constraint_keys-seen)))
    elif not partial:
        errors.add("constraints_missing", cp)

    # Compare independently computed counts with published coverage where supplied.
    coverage = folder / "coverage.json"
    global_parts = set().union(*parts.values())
    global_enhanced = set().union(*used_parts.values()) if used_parts else set()
    global_photo = set().union(*photo_parts.values()) if photo_parts else set()
    global_counts = sum(counts.values(), Counter())
    global_counts["parts"] = len(global_parts)
    global_counts["enhanced_parts"] = len(global_enhanced)
    global_counts["photo_parts"] = len(global_photo)
    global_counts["buildings"] = len({p[:2] for p in global_parts})
    global_counts["floor_count_adapted"] = len(direct_floors_changed)
    if coverage.exists():
        summary = json.loads(coverage.read_text())
        published = summary.get("arrondissements", {})
        for ar, actual in counts.items():
            row = published.get(ar)
            if not isinstance(row, dict):
                errors.add("coverage_district_missing", ar)
                continue
            for field in ("edges", "parts", "compiled", "addresses", "places", "enhanced_parts", "photo_parts", "inferred", "retained", "ign_eave",
                          "partial", "observed_lower_rows", "single_storey", "additional_survey", "glass", "ribbon", "sampled_glazing", "surveyed_brick", "blind_wall", "fronts_with_shops", "shops",
                          "fronts_with_labels", "sign_text_photo", "sign_text_mapped", "sign_text_detail"):
                if field == "retained" and excluded.name == "excluded.jsonl":
                    continue
                if field in row and row[field] != actual[field]:
                    (warnings if partial else errors).add("coverage_count",
                        (ar, field, row[field], actual[field]))
        for field, actual in global_counts.items():
            if field in summary.get("totals", {}) and summary["totals"][field] != actual:
                (warnings if partial else errors).add("coverage_total",
                    (field, summary["totals"][field], actual))
        for filename, expected in summary.get("sha256", {}).items():
            if filename not in ("ParisStreetVision.jsonl", "ParisStreetVision.idx"):
                continue
            target = folder / filename
            if not target.exists() or digest(target) != expected:
                errors.add("coverage_hash", filename)
    elif not partial:
        errors.add("coverage_missing", coverage)

    if donors:
        top = donors.most_common(5)
        if top[0][1] > max(25, sum(donors.values()) * .05):
            warnings.add("concentrated_donor", top)
    orphan_walls = {p.stem for p in (INPUT/"walls").glob("*.jpg") if p.stem not in photos}
    if orphan_walls and photo_path.exists():
        # Acquisition writes the image before appending its manifest row.
        # Refresh only the apparent orphans to avoid reporting that race.
        for _, photo in lines(photo_path):
            if photo.get("status") == "ok":
                orphan_walls.discard(photo.get("key"))
    if orphan_walls:
        warnings.add("wall_files_without_manifest", sorted(orphan_walls)[:8])
    for ar, c in counts.items():
        if c["edges"] and c["records"] / c["edges"] < .5:
            warnings.add("low_district_coverage", f"{ar}: {c['records']}/{c['edges']}")
    for kind in ("wall", "roof", "floors"):
        dist = distributions[kind]
        if dist and dist.most_common(1)[0][1] > .8 * sum(dist.values()):
            warnings.add("dominant_" + kind, dist.most_common(3))
    return {
        "mode": "partial" if partial else "release",
        "ok": not errors.counts,
        "counts": dict(global_counts),
        "arrondissements": dict(sorted(counts.items(), key=lambda x: int(x[0]) if x[0].isdigit() else 0)),
        "provenance": {"unique_photo_ids": len(sources), "hashed_wall_files": len(direct_hashes),
                       "luna_jobs_checked": len(job_cache), "original_photos": len(measured_orig),
                       "distinct_donors": len(donors), "top_donors": donors.most_common(5),
                       "donors_outside_release": len(set(donors)-seen),
                       "orphan_wall_files": len(orphan_walls),
                       "uncompiled": len(missing), "unaccounted": len(unaccounted)},
        "distributions": {k: v.most_common(12) for k, v in distributions.items()},
        "errors": errors.report(), "warnings": warnings.report(),
    }


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("folder", type=Path)
    p.add_argument("--partial", action="store_true")
    p.add_argument("--no-image-hashes", action="store_true")
    p.add_argument("--output", type=Path)
    args = p.parse_args()
    try:
        report = audit(args.folder, args.partial, not args.no_image_hashes)
    except (OSError, ValueError, KeyError, TypeError, OverflowError) as exc:
        print(json.dumps({"ok": False, "fatal": str(exc)}, ensure_ascii=False))
        return 1
    text = json.dumps(report, ensure_ascii=False, indent=2) + "\n"
    if args.output:
        args.output.write_text(text, encoding="utf-8")
    sys.stdout.write(text)
    return 0 if report.get("ok") else 1


if __name__ == "__main__":
    sys.exit(main())
