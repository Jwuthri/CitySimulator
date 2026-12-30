"""Permanent list of interventions and what each one has already been used for."""

import csv
import json
import sys

import numpy as np

from ..shifts import supply
from . import HERE, REFERENCE, effects, openings, panel, registry, study

FIELDS = "status study line operator group kind between windows runs source note".split()


def entries(folder=REFERENCE):
    record, _ = study.load(folder)
    out = []
    opened = (folder / "outcomes.json").exists()
    for part, status in (
        ("development", "calibration"),
        ("holdout", "evaluated" if opened else "locked, unseen"),
        ("prospective", "locked, unseen"),
    ):
        for r in record[part]:
            out.append(
                {
                    "status": status,
                    "study": "evidence",
                    **{k: r[k] for k in ("line", "operator", "group", "kind")},
                    "between": " to ".join(r["between"]),
                    "windows": " ".join("/".join(p) for p in r["pairs"]),
                    "runs": "{:.0f} to {:.0f}".format(*r["runs"]),
                    "source": f"Archived timetable of {r['between'][1]}",
                }
            )
    for name, path in registry.STUDIES.items():
        controls = {}
        for r in json.loads((path / "forecast.json").read_bytes())["rows"]:
            out.append(
                {
                    "status": "evaluated",
                    "study": name,
                    "line": r.get("line"),
                    "operator": r.get("operator"),
                    "group": r["group"],
                    "windows": f"{r.get('start', '')}/{r['end']}",
                }
            )
            for g in r.get("controls") or {}:
                controls.setdefault(g, set()).add(str(r["end"]))
        for g, ends in sorted(controls.items()):
            out.append({"status": "control", "study": name, "group": g, "windows": " ".join(sorted(ends))})
    scored = {r["group"] for r in openings.study()["rows"] if r.get("observed")}
    for r in json.loads((HERE / "openings.json").read_bytes()):
        out.append(
            {
                "status": "evaluated" if r["group"] in scored else "locked, unseen",
                "study": "openings",
                "line": r["name"],
                "group": r["group"],
                "kind": "opening",
                "between": r["opened"],
                "source": r["source"],
                "note": r["note"],
            }
        )
    return out


def cases(folder=REFERENCE):
    """Service history, stops and earlier ridership for the page. Written once."""
    record, _ = study.load(folder)
    _, levels, _ = panel.development()
    held = json.loads((folder / "outcomes.json").read_bytes())["levels"]
    months = registry.months(True)
    runs = {m: registry.service(m) for m in months}
    nets = {m: supply.network(m)["routes"] for m in months}
    out = {}
    for part in ("development", "holdout", "prospective"):
        out[part] = []
        for r in record[part]:
            k, g = r["key"], r["group"]
            stops = [np.array(nets[m][k]["calls"])[:, :2].tolist() for m in r["between"]]
            taps = {m: v[g] for m in months for v in (levels.get(m, {}), held.get(m, {})) if g in v}
            item = {
                "service": {m: runs[m][k][1] for m in months if k in runs[m]},
                "stops": stops,
                "taps": taps if part != "development" else {},
            }
            base = taps.get(r["pairs"][0][0], 0)
            if part == "prospective" and base >= effects.FLOOR:
                item["base"] = base
                item["half"] = study.interval(r, base, record)
            out[part].append(item)
    (folder / "cases.json").write_text(json.dumps(out))


def prospective(levels, folder=REFERENCE):
    """Score the September 2026 forecast once its counts are published.

    levels holds weekday taps per group for 202509 and 202609, from panel.collect.
    """
    record, _ = study.load(folder)
    if not levels.get("202609"):
        raise ValueError("September 2026 counts are not published yet")
    registry.months(True)
    same = [r for r in registry.unchanged(["202509", "202609"]) if r[1] == "202609"]
    peers = effects.Peers(levels, same, {r["group"] for r in record["prospective"]})
    rows = []
    for r in record["prospective"]:
        s = {**r, "peers": {"202609": float(peers.expected(r["group"], "202609", r["operator"]))}}
        s["observed"] = effects.observe(s, levels)
        if s["observed"]:
            s["half"] = study.interval(r, s["observed"]["base"], record)
            rows.append(s)
    return {"rows": rows, "summary": study.summarize(rows, record["noise"])}


def write(folder=REFERENCE):
    cases(folder)
    with (folder / "registry.csv").open("w", newline="") as f:
        w = csv.DictWriter(f, FIELDS)
        w.writeheader()
        w.writerows(entries(folder))


if __name__ == "__main__":
    if sys.argv[1:] == ["openings"]:
        print(json.dumps(openings.study()["results"], indent=1, default=float))
    else:
        write()
