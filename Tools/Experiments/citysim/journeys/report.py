"""Standalone and control center views of the same signed forecast."""

import csv
import json

from .study import HERE, KEYS, REFERENCE, study


def page(folder=REFERENCE, blind=False):
    data = study(folder, blind)
    return (
        (HERE / "results.html")
        .read_text()
        .replace("/* style */", (HERE.parent / "planning/control.css").read_text())
        .replace("/* code */", (HERE / "results.js").read_text())
        .replace(
            "<!-- data -->",
            json.dumps(data, ensure_ascii=False).replace("<", r"\u003c"),
        )
    )


def export(folder, out, blind=False):
    out.mkdir(parents=True, exist_ok=True)
    d = study(folder, blind)
    stem = "report" if d["results"] else "predictions"
    (out / (stem + ".html")).write_text(page(folder, blind))
    with (out / (stem + ".csv")).open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(
            [
                "line",
                "group",
                "start",
                "end",
                "status",
                "distance_m",
                "paired_commutes",
                "mean_minutes_saved",
                *KEYS,
            ]
            + (
                ["observed", "peer_baseline", "estimated_change", "reason"]
                if d["results"]
                else []
            )
        )
        for i, r in enumerate(d["run"]["rows"]):
            trips = r.get("trips", {})
            line = (
                [r[k] for k in ["line", "group", "start", "end", "status", "distance"]]
                + [trips.get("both"), trips.get("minutesSaved")]
                + [r.get("pred", {}).get(k) for k in KEYS]
            )
            if d["results"]:
                s = d["results"]["rows"][i]
                line.extend(
                    s.get(k) for k in ["observed", "without", "impact", "reason"]
                )
            w.writerow(line)
