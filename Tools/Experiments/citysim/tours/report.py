"""Offline reports carry a few synthetic household examples, plus the forecast lock."""

import csv
import json
from functools import lru_cache
from pathlib import Path

from . import MODELS, REFERENCE, targets
from .inspect_day import examples, load_day
from .score import study

BASE = Path(__file__).parent


@lru_cache(maxsize=1)
def samples(folder, revision):
    return examples(load_day(folder))


def payload(folder, blind=False):
    data = study(folder, blind)
    path = folder / "households.npz"
    data["live"] = path.is_file()
    if path.is_file():
        data["examples"] = samples(folder, path.stat().st_mtime_ns)
    else:
        saved = json.loads((folder / "examples.json").read_bytes())
        if data["sha"] != saved["forecast"]:
            raise ValueError("Household examples refer to another run")
        data["examples"] = saved["examples"]
    return data


def page(folder=REFERENCE, blind=False):
    value = json.dumps(
        payload(folder, blind),
        allow_nan=False,
        ensure_ascii=False,
        separators=(",", ":"),
    ).replace("<", r"\u003c")
    style = "\n".join(
        path.read_text()
        for path in (
            BASE.parent / "planning/control.css",
            BASE.parent / "activity/results.css",
            BASE / "results.css",
        )
    )
    return (
        (BASE / "results.html")
        .read_text()
        .replace("/* style */", style)
        .replace("/* code */", (BASE / "results.js").read_text())
        .replace("<!-- data -->", value)
    )


def dashboard(folder):
    return page(folder if folder.is_dir() else REFERENCE)


def export(folder, blind=False):
    data = study(folder, blind)
    prefix = "predictions" if blind else "report"
    (folder / f"{prefix}.html").write_text(page(folder, blind))
    with (folder / f"{prefix}.csv").open("w", newline="") as file:
        out = csv.writer(file)
        out.writerow(
            ["window", "name", "area", "shared", "model", "daily", "low80", "high80"]
            + (["observed", "error"] if data["scores"] else [])
        )
        for w, rows in data["run"]["stations"].items():
            for key in targets(w):
                r = rows[key]
                for m in MODELS:
                    values = [
                        w,
                        r["name"],
                        key,
                        r["shared"],
                        m,
                        r[m]["daily"],
                        *r[m]["range80"],
                    ]
                    if data["scores"]:
                        actual = data["scores"]["scores"][w]["means"][key]
                        values.extend([actual, r[m]["daily"] - actual])
                    out.writerow(values)
