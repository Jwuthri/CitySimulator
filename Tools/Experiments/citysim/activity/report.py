"""Export or serve a standalone comparison with an optional local day explorer."""

import csv
import json
from functools import lru_cache
from pathlib import Path

from . import REFERENCE, TARGETS
from .score import MODELS, metrics, study
from .timeline import STATES, check_walks, occupancy, population

BASE = Path(__file__).parent


@lru_cache(maxsize=1)
def clock(folder, revision):
    p = population(folder)
    return {
        "clock": occupancy(p)[:, :, ::15].round(2).tolist(),
        "fastWalks": check_walks(p),
    }


def payload(folder, blind=False):
    data = study(folder, blind)
    if data["result"]:
        scores = data["result"]
        scores["omit"] = {
            k: metrics(
                data["run"], scores["observations"], [j for j in TARGETS if j != k]
            )
            for k in TARGETS
        }
    path = folder / "population.npz"
    data["localDay"] = path.is_file()
    if path.is_file():
        data.update(clock(folder, path.stat().st_mtime_ns))
    elif (folder / "clock.json").exists():
        observed = json.loads((folder / "clock.json").read_bytes())
        if observed["forecast"] != data["sha"]:
            raise ValueError("Mismatched population")
        data.update({k: observed[k] for k in ("clock", "fastWalks")})
    data["states"] = STATES
    data["order"] = list(TARGETS)
    return data


def page(folder=REFERENCE, blind=False):
    data = payload(folder, blind)
    value = json.dumps(
        data, ensure_ascii=False, allow_nan=False, separators=(",", ":")
    ).replace("<", r"\u003c")
    css = (BASE.parent / "planning/control.css").read_text() + (
        BASE / "results.css"
    ).read_text()
    return (
        (BASE / "results.html")
        .read_text()
        .replace("/* theme */", css)
        .replace("/* code */", (BASE / "results.js").read_text())
        .replace("<!-- run -->", value)
    )


def dashboard(folder):
    return page(folder if folder.exists() else REFERENCE)


def export(folder, blind=False):
    data = study(folder, blind)
    prefix = "predictions" if blind else "report"
    (folder / f"{prefix}.html").write_text(page(folder, blind))
    with (folder / f"{prefix}.csv").open("w", newline="") as f:
        out = csv.writer(f)
        out.writerow(
            [
                "line",
                "station",
                "id",
                "model",
                "daily",
                "low80",
                "high80",
                "low95",
                "high95",
            ]
            + (["observed", "error"] if data["result"] else [])
        )
        for k in TARGETS:
            r = data["run"]["stations"][k]
            for model in MODELS:
                pred = r[model]
                row = [
                    r["line"],
                    r["name"],
                    k,
                    model,
                    pred["daily"],
                    *pred["ranges"]["80"],
                    *pred["ranges"]["95"],
                ]
                if data["result"]:
                    observed = data["result"]["observations"][k]["actual"]
                    row += [observed, pred["daily"] - observed]
                out.writerow(row)
