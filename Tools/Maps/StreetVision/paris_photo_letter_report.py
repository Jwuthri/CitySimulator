"""Check HD sign inputs against original shop order, camera IDs and transfer allowance."""

import argparse
import collections
import datetime
import json

import cv2
from draw import digest
from paris_photo_index import DIR
from paris_photo_letters import (
    DONE,
    HIGH,
    LOG,
    LOW,
    REQUESTS,
    SINGLE,
    Candidates,
    signs_ready,
)
from paris_photo_report import atomic, records


def coverage(rows):
    """Rerank sign inputs offline to separate filtered, failed and budget-limited crops."""
    cv2.setNumThreads(1)
    c = Candidates()
    c.refresh()
    for stream in c.streams.values():
        stream.close()
    attempts = {
        k: event["error"] for event in records(REQUESTS) if event["event"] == "finish" for k in event["keys"]
    }
    eligible = set(c.by_wall)
    if rows - attempts.keys() or attempts.keys() - eligible:
        raise ValueError("Unaccounted HD candidates")
    rejected = attempts.keys() - rows
    failed = sum(bool(attempts[k]) for k in rejected)
    status = json.loads(DONE.read_text())
    return {
        "all_signs_received": signs_ready(),
        "sign_rows": len(c.finished),
        "blank_stores": c.blanks,
        "screened_out": c.blanks - len(eligible),
        "eligible": len(eligible),
        "unattempted": len(eligible - attempts.keys()),
        "failed_request": failed,
        "failed_projection": len(rejected) - failed,
        "ready": len(rows),
        "stop": status["stop"],
    }


def check(verify=False, include_coverage=False, root=DIR):
    final = DONE.exists()
    walls = {r["key"]: r for r in records(root / "photos.jsonl") if r["status"] == "ok"}
    signs = {r["key"]: r for r in records(root / "signs/predictions.jsonl") if r.get("line")}
    reserved = {}
    completed = set()
    hashes = {}
    agencies = collections.Counter()
    areas = collections.Counter()
    lenses = collections.Counter()
    failures = 0
    peak = 0
    for event in records(REQUESTS):
        sid = event["sid"]
        if event["event"] == "reserve":
            if sid in reserved or event["bytes"] != SINGLE:
                raise ValueError("Duplicate request or reservation mismatch " + sid)
            reserved[sid] = event["bytes"]
            peak = max(peak, sum(reserved.values()))
        elif event["online"]:
            if sid in completed or reserved.get(sid) != SINGLE or not 0 <= event["charge"] <= SINGLE:
                raise ValueError("Unknown or invalid request " + sid)
            reserved[sid] = event["charge"]
            completed.add(sid)
            if event["error"]:
                failures += 1
    if final and reserved.keys() != completed:
        raise ValueError("Unexpected transfer ledger")
    rows = set()
    shops = set()
    for r in records(LOG):
        k = r["key"]
        p = walls[r["wall"]]
        line = signs[r["wall"]]
        index = r["index"]
        shop = json.loads(line["line"])["shops"][index]
        actual = p["width"] * 1.03 * (shop["right"] - shop["left"]) / 100
        if (
            k in rows
            or k != r["wall"] + "~" + str(index)
            or r["status"] != "ok"
            or index < 0
            or shop["sign"].strip()
            or line["sha256"] != p["sha256"]
            or r["wall_sha256"] != p["sha256"]
            or r["bounds"] != [shop["left"], shop["right"]]
            or r["sign_job"] != line["job"]
            or abs(actual - r["width"]) > 1e-6
            or r["elevation"] != [LOW, HIGH]
            or r["arr"] != p["arr"]
        ):
            raise ValueError("Incorrect storefront binding " + k)
        src = r["source"]
        sid = p["sid"]
        if (
            sid != src["id"]
            or sid != r["sid"]
            or src["url"] != p["source"]["hd"]
            or src["sd"] != p["source"]["url"]
            or src["licence"] != "etalab-2.0"
            or src["path"] != "hd/" + sid + ".jpg"
            or r["matrix"] != p["matrix"]
            or r["path"] != "letters/" + k + ".jpg"
        ):
            raise ValueError("Incorrect original source or pose " + k)
        for field in ("author", "date", "gps", "lat", "lon", "height", "focal", "collection", "projection"):
            if src.get(field) != p["source"].get(field):
                raise ValueError("Source metadata drift " + k + " " + field)
        for obj in [r, src]:
            path = root / obj["path"]
            if verify and path not in hashes and digest(path) != obj["sha256"]:
                raise ValueError("Changed photo bytes " + k)
            if hashes.setdefault(path, obj["sha256"]) != obj["sha256"]:
                raise ValueError("Conflicting hashes " + k)
        rows.add(k)
        shops.add(r["wall"])
        areas[r["arr"]] += 1
        lenses[src.get("projection", "sphere")] += 1
        agencies[src["author"]] += 1
    if final and len(rows) != json.loads(DONE.read_text())["ready"]:
        raise ValueError("Incomplete sign crop log")
    info = {
        "updated": datetime.datetime.now(datetime.UTC).isoformat(timespec="seconds"),
        "final": final,
        "verified_bytes": verify,
        "ready": len(rows),
        "walls": len(shops),
        "sources": len(hashes) - len(rows),
        "requests": len(reserved),
        "finished": len(completed),
        "charged_including_reserved": sum(reserved.values()),
        "peak_reserved": peak,
        "errors": failures,
        "districts": areas,
        "by_lens": lenses,
        "credit_counts": agencies,
    }
    if include_coverage:
        if not final:
            raise ValueError("Use --coverage after letters-finished")
        info["coverage"] = coverage(rows)
    atomic(root / "letters-audit.json", info)
    print({k: v for k, v in info.items() if k not in ("districts", "credit_counts")})


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--verify", action="store_true")
    p.add_argument("--coverage", action="store_true")
    args = p.parse_args()
    check(args.verify, args.coverage)
