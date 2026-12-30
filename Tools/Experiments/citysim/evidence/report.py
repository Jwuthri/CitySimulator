"""Forecast evidence page. Works from the reference folder alone."""

import json

from . import HERE, REFERENCE, openings, response
from .register import entries
from .study import MODELS, PRIMARY, study

KEEP = "line operator group key between kind runs pairs pred observed half trend".split()


def lines():
    """New rail lines: locked forecasts against taps."""
    d = openings.study()
    run = d["run"]
    return {
        "sha": d["sha"],
        "primary": run["primary"],
        "models": {**run["models"], "official": "Official projection, converted to taps"},
        "half": run["half"]["80"],
        "existing": run["error"],
        "error": d["results"]["error"],
        "rows": [
            {**{k: r[k] for k in ("line", "month", "runs", "pred")}, "taps": (r["observed"] or {}).get("taps")}
            for r in d["rows"]
        ],
    }


def refit():
    """Refitted agents: error on routes held out, and on the lines opened before the refit."""
    d = response.study()
    return {
        "sha": d["sha"], "primary": d["run"]["primary"], "models": d["run"]["models"], "elasticity": d["run"]["elasticity"],
        **{k: d[k] for k in ("buses", "trams", "opened")},
        "cable": next(r["pred"]["agents"] for r in d["run"]["lines"] if "Cable" in r["line"]),
    }


def data(folder=REFERENCE):
    d = study(folder)
    extra = json.loads((folder / "cases.json").read_bytes())
    parts = {
        "holdout": d["results"]["rows"],
        "development": d["run"]["development"],
        "prospective": d["run"]["prospective"],
    }
    return {
        "models": MODELS,
        "primary": PRIMARY,
        "sha": d["sha"],
        "summary": {"holdout": d["results"]["summary"], "development": d["development"]},
        "placebo": d["run"]["placebo"],
        "expected": d["run"]["expected"],
        "fits": d["run"]["fits"],
        "protocol": d["run"]["protocol"],
        "variants": json.loads((folder / "variants.json").read_bytes()),
        "rows": {
            k: [{**{f: r.get(f) for f in KEEP}, **x} for r, x in zip(v, extra[k])]
            for k, v in parts.items()
        },
        "registry": entries(folder),
        "openings": lines(),
        "refit": refit(),
    }


def page(folder=REFERENCE):
    return (
        (HERE / "page.html")
        .read_text()
        .replace("/* style */", (HERE.parent / "planning/control.css").read_text())
        .replace("<!-- data -->", json.dumps(data(folder), ensure_ascii=False).replace("<", r"\u003c"))
    )
