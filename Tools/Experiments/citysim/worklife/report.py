"""Offline dashboard, blind report and agent-readable weekday comparisons."""

import csv
import json

from . import BASE, MODELS, REFERENCE, WEEK
from .score import study


def page(folder=REFERENCE, blind=False):
    data = study(folder, blind)
    data.update(labels=MODELS, days=WEEK)
    value = json.dumps(
        data, allow_nan=False, ensure_ascii=False, separators=(",", ":")
    ).replace("<", r"\u003c")
    css = "\n".join(
        (BASE.parent / f).read_text()
        for f in [
            "planning/control.css",
            "activity/results.css",
            "worklife/results.css",
        ]
    )
    return (
        (BASE / "results.html")
        .read_text()
        .replace("/* style */", css)
        .replace("/* code */", (BASE / "results.js").read_text())
        .replace("<!-- data -->", value)
    )


def dashboard(folder):
    return page(folder if (folder / "forecast.sha256").is_file() else REFERENCE)


def export(folder, blind=False):
    data = study(folder, blind)
    outcome = data["outcomes"]
    filename = "report" if outcome else "predictions"
    (folder / (filename + ".html")).write_text(page(folder, blind))
    with (folder / (filename + ".csv")).open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(
            ["model", "weekday", "baseline", "predicted"]
            + (["year", "observed", "signed_error"] if outcome else [])
        )
        for k in MODELS:
            for i, y in enumerate(data["run"]["models"][k]["prediction"]):
                row = [k, WEEK[i], data["run"]["train"]["mean"][i], y]
                if not outcome:
                    w.writerow(row)
                else:
                    for year, record in outcome["observed"].items():
                        value = record["mean"][i]
                        w.writerow([*row, year, value, y - value])
