"""Full weekday report, with offline and live views using the same forecast."""

import csv
import json

from ..activity import PURPOSES
from .study import HERE, MODELS, REFERENCE, study


def page(folder=REFERENCE, blind=False):
    data = study(folder, blind)
    data["purposes"] = PURPOSES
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
        keys = ["line", "group", "start", "end", "status", "added", "opening", "source"]
        w.writerow(
            keys
            + MODELS
            + (["observed", "without", "impact", "reason"] if d["results"] else [])
        )
        for i, r in enumerate(d["run"]["rows"]):
            line = [r.get(k) for k in keys] + [r.get("pred", {}).get(k) for k in MODELS]
            if d["results"]:
                s = d["results"]["rows"][i]
                line.extend(
                    s.get(k) for k in ["observed", "without", "impact", "reason"]
                )
            w.writerow(line)
    with (out / "hourly.csv").open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["hour", *PURPOSES])
        for i, h in enumerate(d["run"]["population"]["hourly"]):
            w.writerow([i, *h])
