"""Local control-center report, also available without a server."""

import csv
import json

from . import HERE, REFERENCE
from .score import study


def page(folder=REFERENCE, blind=False):
    data = study(folder, blind)
    if data["results"]:
        from .diagnostics import checks

        data["diagnostics"] = checks(data)
        path = folder / "context.json"
        if path.exists():
            context = json.loads(path.read_bytes())
            if context["sha"] != data["sha"]:
                raise ValueError("Different timeline")
            data["traffic"] = context["series"]
    data["local"] = json.loads((folder / "municipalities.json").read_bytes())
    css = "\n".join(
        (HERE.parent / name).read_text()
        for name in [
            "planning/control.css",
            "activity/results.css",
            "worklife/results.css",
            "years/results.css",
        ]
    )
    return (
        (HERE / "results.html")
        .read_text()
        .replace("/* style */", css)
        .replace("/* code */", (HERE / "results.js").read_text())
        .replace(
            "<!-- data -->",
            json.dumps(data, ensure_ascii=False, allow_nan=False).replace(
                "<", r"\u003c"
            ),
        )
    )


def dashboard(folder):
    return page(folder if (folder / "municipalities.json").is_file() else REFERENCE)


def export(folder, blind=False):
    d = study(folder, blind)
    scored = d["results"]
    name = "report" if scored else "predictions"
    (folder / (name + ".html")).write_text(page(folder, blind))
    with (folder / (name + ".csv")).open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(
            [
                "line",
                "kind",
                "start",
                "end",
                "series",
                "group",
                "baseline",
                "predicted_change",
                "band_half_width",
            ]
            + (
                [
                    "observed",
                    "counterfactual",
                    "adjusted_change",
                    "absolute_error",
                    "reason",
                ]
                if scored
                else []
            )
        )
        for i, r in enumerate(d["run"]["rows"]):
            for label in ["line", "station"]:
                cell = r if label == "line" else r.get(label)
                if not cell:
                    continue
                base = [
                    r["name"],
                    r["kind"],
                    r["start"],
                    r["end"],
                    label,
                    cell["group"],
                    cell["base"],
                    cell.get("prediction"),
                    cell.get("width"),
                ]
                if scored:
                    v = scored["rows"][i][label]
                    base.extend(
                        v.get(k)
                        for k in ("observed", "without", "impact", "error", "reason")
                    )
                w.writerow(base)
