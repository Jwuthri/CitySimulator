"""Offline audit of survey assignments, image provenance and outstanding locations.

Use --verify for final image byte checks. Use --watch N for a live dashboard.
Neither command accesses the network or touches inference.
"""

import argparse
import collections
import datetime
import gzip
import json
import time

import numpy as np
import pyarrow as pa
import pyarrow.compute as pc
import pyarrow.parquet as pq
from draw import digest
from paris_photo_alternates import TABLE, read_alternates
from paris_photo_index import DIR, HOST, ParquetBlock, groups
from paris_photo_match import compact


def records(path):
    if not path.is_file():
        return
    with path.open() as stream:
        for line in stream:
            if line.endswith("\n"):
                yield json.loads(line)


def atomic(path, obj):
    tmp = path.with_suffix(path.suffix + ".tmp")
    tmp.write_text(json.dumps(obj, indent=2, ensure_ascii=False, allow_nan=False) + "\n")
    tmp.replace(path)


def providers(ids):
    # Some metadata list both a contributor account and a producer organisation.
    path = DIR / "photo-producers.json"
    names = json.loads(path.read_text()) if path.exists() else {}
    missing = ids - set(names)
    if missing:
        meta = pq.ParquetFile(DIR / "footer.bin").metadata
        requested = pa.array(sorted(missing))
        for i, ofs, _ in groups(meta):
            src = ParquetBlock(DIR / f"block-{i}.bin", ofs)
            t = pq.ParquetFile(src, metadata=meta).read_row_group(
                i, columns=["id", "license", "providers"], use_threads=False
            )
            t = t.filter(pc.is_in(t["id"], value_set=requested))
            for rec in t.to_pylist():
                if rec["license"] != "etalab-2.0":
                    raise ValueError("Licence mismatch " + rec["id"])
                names[rec["id"]] = list(dict.fromkeys(p["name"] for p in rec["providers"] if p["name"]))
        if ids - set(names):
            raise ValueError("Missing photo provenance")
        atomic(path, names)
    return names


class Audit:
    def __init__(self):
        self.sites = {}
        self.summary = json.loads((DIR / "schedule.summary.json").read_text())
        self.generations = {
            p.name: digest(p) for p in (DIR / "schedule.jsonl", DIR / "schedule.skipped.jsonl")
        }
        self.alternatives = read_alternates(self.generations["schedule.jsonl"])
        if TABLE.exists():
            self.generations[TABLE.name] = digest(TABLE)
        self.sources = {}
        for entry in records(DIR / "schedule.jsonl"):
            src = entry["source"]
            sid = src["id"]
            if sid in self.sources or src["licence"] != "etalab-2.0" or not src["url"].startswith(HOST):
                raise ValueError(sid)
            self.sources[sid] = src
            for site in entry["sites"]:
                k = site["key"]
                if k in self.sites or site["width"] > 50 or site["h"] > 35:
                    raise ValueError(k)
                self.sites[k] = (sid, site)
        self.names = providers(set(self.sources))
        self.exclusions = list(records(DIR / "schedule.skipped.jsonl"))
        if len(self.sources) != self.summary["cameras"] or len(self.sites) != self.summary["planned"]:
            raise ValueError("Stale camera schedule")
        keys = {s["key"] for s in self.exclusions}
        if (
            len(keys) != len(self.exclusions)
            or keys & set(self.sites)
            or len(keys) + len(self.sites) != self.summary["mapped"]
        ):
            raise ValueError("Missing or overlapping subjects")
        self.verified = set()

    def audit(self, verify=False):
        counts = collections.Counter()
        district = collections.defaultdict(collections.Counter)
        projection = collections.defaultdict(collections.Counter)
        by_source = collections.defaultdict(list)
        outcomes = {}
        wall_hashes = {}
        recovered = collections.Counter()
        chosen_lens = collections.Counter()
        alternate_attempts = collections.Counter()
        for rec in records(DIR / "photos.jsonl"):
            k = rec["key"]
            sid, site = self.sites[k]
            if (
                k in outcomes
                or rec.get("primary_sid", rec["sid"]) != sid
                or rec["arr"] != site["arr"]
                or rec["width"] != site["width"]
            ):
                raise ValueError("Duplicate or changed binding " + k)
            alternates = dict(self.alternatives.get(k, []))
            tried = rec.get("alternate_attempts", [])
            for other, reason in tried:
                if other not in alternates or other == sid:
                    raise ValueError("Unscheduled alternate " + k)
                alternate_attempts[reason] += 1
            if "primary_sid" in rec:
                sid = rec["sid"]
                if (
                    rec["status"] != "ok"
                    or not tried
                    or tried[-1] != [sid, "ok"]
                    or rec["score"] != alternates[sid]
                    or rec["fit"]["clear_rays"] != 9
                ):
                    raise ValueError("Alternate source mismatch " + k)
                recovered[rec["primary_reason"]] += 1
            if rec["status"] == "ok":
                reference = self.sources[sid]
                src = rec["source"]
                chosen_lens[src.get("projection", "sphere")] += 1
                if src.get("projection", "sphere") != reference.get("projection", "sphere"):
                    raise ValueError("Mismatched projection " + k)
                for field in (
                    "id",
                    "path",
                    "url",
                    "licence",
                    "author",
                    "date",
                    "gps",
                    "height",
                    "collection",
                    "az",
                ):
                    if src[field] != reference[field]:
                        raise ValueError("Source metadata drift " + k + " " + field)
                mat = np.asarray(rec["matrix"])
                if mat.shape != (3, 3) or not np.allclose(mat @ mat.T, np.eye(3), atol=1e-5):
                    raise ValueError("Invalid camera basis " + k)
                if src.get("projection") == "pinhole":
                    st = rec["fit"]
                    if not (
                        0 < src["focal"]
                        and st["upper"] >= 0.77
                        and st["coverage"] >= 0.93
                        and st["bottom"] >= 0.96
                    ):
                        raise ValueError("Incomplete structure accepted " + k)
                path = DIR / "walls" / (k + ".jpg")
                if not path.exists():
                    raise ValueError("Missing output " + k)
                if verify:
                    for p, sha in ((path, rec["sha256"]), (DIR / src["path"], src["sha256"])):
                        if p in self.verified:
                            continue
                        if digest(p) != sha:
                            raise ValueError("Changed image bytes " + str(p))
                        self.verified.add(p)
                by_source[sid].append(k)
                wall_hashes[k] = rec["sha256"]
            outcomes[k] = rec
        for row in self.exclusions:
            reason = "schedule_" + row["reason"]
            counts[reason] += 1
            district[row["arr"]][reason] += 1
        parts = set()
        for k, (sid, site) in self.sites.items():
            r = outcomes.get(k)
            outcome = "pending" if not r else ("ready" if r["status"] == "ok" else "rejected_" + r["reason"])
            counts[outcome] += 1
            district[site["arr"]][outcome] += 1
            projection[site["plan"]][outcome] += 1
            if outcome == "ready":
                parts.add(tuple(site["building"]))
        if sum(counts.values()) != self.summary["mapped"]:
            raise ValueError("Unaccounted frontages")
        credits = collections.Counter()
        tmp = DIR / "photo-sources.tmp"
        with gzip.open(tmp, "wt", encoding="utf-8") as stream:
            for sid, keys in sorted(by_source.items()):
                names = self.names[sid]
                for name in names:
                    credits[name] += 1
                src = outcomes[keys[0]]["source"]
                record = {
                    f: src[f]
                    for f in ("id", "author", "licence", "url", "date", "collection", "sha256", "bytes")
                }
                record.update(providers=names, projection=src.get("projection", "sphere"), keys=keys)
                stream.write(compact(record) + "\n")
        tmp.replace(DIR / "photo-sources.jsonl.gz")
        info = {
            "updated": datetime.datetime.now(datetime.UTC).isoformat(timespec="seconds"),
            "mapped": self.summary["mapped"],
            "planned": len(self.sites),
            "complete": len(outcomes),
            "ready_parts": len(parts),
            "ready_cameras": len(by_source),
            "counts": counts,
            "distinct_crop_digests": len(set(wall_hashes.values())),
            "by_plan": projection,
            "ready_projection": chosen_lens,
            "recovered": recovered,
            "alternate_attempts": alternate_attempts,
            "districts": district,
            "source_credits": credits,
            "verified_bytes": verify,
            "catalog": json.loads((DIR / "edition.json").read_text()),
            "schedule_hashes": self.generations,
        }
        atomic(DIR / "photo-report.json", info)
        return info


if __name__ == "__main__":
    opts = argparse.ArgumentParser(description=__doc__)
    opts.add_argument("--watch", type=int, default=0)
    opts.add_argument("--verify", action="store_true")
    args = opts.parse_args()
    audit = Audit()
    while True:
        info = audit.audit(args.verify)
        print(
            info["updated"],
            "readiness",
            info["counts"],
            "parts",
            info["ready_parts"],
            "verified",
            args.verify,
            flush=True,
        )
        if not args.watch or info["complete"] == info["planned"] or (DIR / "stop-report").exists():
            break
        time.sleep(max(45, args.watch))
