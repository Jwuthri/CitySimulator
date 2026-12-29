"""Offline and live dashboard with an outcome-free prediction export."""

import csv
import json
from pathlib import Path

from . import MODELS, REFERENCE
from .score import study

BASE = Path(__file__).parent


def page(folder=REFERENCE, blind=False):
    data = study(folder, blind)
    data["run"]["controls"] = len(data["run"]["controls"])
    value = json.dumps(
        data, allow_nan=False, ensure_ascii=False, separators=(",", ":")
    ).replace("<", r"\u003c")
    css = "\n".join(
        (BASE.parent / f).read_text()
        for f in (
            "planning/control.css",
            "activity/results.css",
            "history/results.css",
            "access/results.css",
        )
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
    scored = data["scores"]
    name = "report" if scored else "predictions"
    (folder / f"{name}.html").write_text(page(folder, blind))
    with (folder / f"{name}.csv").open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(
            ["area", "station", "model", "predicted_daily", "low80", "high80"]
            + (["year", "observed_daily", "error", "dates_reported"] if scored else [])
        )
        for k, r in data["run"]["stations"].items():
            for m in MODELS:
                base = [k, r["name"], m, r[m]["point"], *r[m]["range80"]]
                if not scored:
                    w.writerow(base)
                else:
                    for year, score in scored["scores"].items():
                        actual = score["actual"][k]
                        days = sum(
                            x is not None
                            for x in scored["observations"][year][k]["values"]
                        )
                        w.writerow([*base, year, actual, r[m]["point"] - actual, days])
    if data["scenarios"]:
        with (folder / "economy.csv").open("w", newline="") as f:
            w = csv.writer(f)
            keys = sorted(data["scenarios"]["current"]["values"])
            w.writerow(
                [
                    "case",
                    *keys,
                    "exposure",
                    "median_remaining",
                    "walk",
                    "bike",
                    "park",
                    "bus",
                    "new_outings",
                ]
            )
            for scenario in data["scenarios"]["cases"].values():
                info = scenario["info"]
                w.writerow(
                    [
                        scenario["label"],
                        *[scenario["prices"][k] for k in keys],
                        scenario["exposure"],
                        scenario["pockets"][1],
                        *info["modes"],
                        info["new"],
                    ]
                )
