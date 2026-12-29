"""Portable HTML and station-level comparisons."""

import csv
import json
from pathlib import Path

from . import MODELS, REFERENCE
from .score import study

BASE = Path(__file__).parent


def page(folder=REFERENCE, blind=False):
    data = study(folder, blind)
    # Keep the full matched panel in the study files, not in the browser.
    data["run"]["controls"] = len(data["run"]["controls"])
    if data["result"]:
        for obs in data["result"]["observations"].values():
            obs["stations"] = {
                k: v for k, v in obs["stations"].items() if k in data["run"]["stations"]
            }
    value = json.dumps(
        data, allow_nan=False, ensure_ascii=False, separators=(",", ":")
    ).replace("<", r"\u003c")
    css = "\n".join(
        f.read_text()
        for f in (
            BASE.parent / "planning/control.css",
            BASE.parent / "activity/results.css",
            BASE / "results.css",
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
    return page(folder if (folder / "forecast.sha256").exists() else REFERENCE)


def export(folder, blind=False):
    data = study(folder, blind)
    scored = data["result"]
    name = "report" if scored else "predictions"
    (folder / f"{name}.html").write_text(page(folder, blind))
    with (folder / f"{name}.csv").open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(
            ["area", "name", "model", "annual_2011_equivalent", "low80", "high80"]
            + (
                [
                    "year",
                    "controls",
                    "forecast_per_100k",
                    "observed_per_100k",
                    "error_per_100k",
                    "observed_validations",
                    "days",
                ]
                if scored
                else []
            )
        )
        for k, row in data["run"]["stations"].items():
            for m in MODELS:
                base = [k, row["name"], m, row[m]["annual"], *row[m]["range80"]]
                if not scored:
                    w.writerow(base)
                else:
                    for y, s in scored["scores"].items():
                        r = s["rows"][k]
                        obs = scored["observations"][y]["stations"][k]
                        w.writerow(
                            [
                                *base,
                                y,
                                s["count"],
                                r[m]["point"],
                                r["actual"],
                                r[m]["error"],
                                obs["total"],
                                obs["days"],
                            ]
                        )
