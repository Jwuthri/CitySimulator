"""Local control-center report, also available without a server."""

import csv
import json

from . import HERE, REFERENCE, validation
from .score import study


def combined(folder, blind):
    d = study(folder, blind)
    other = folder / "branches"
    if (other / "forecast.sha256").is_file():
        d["branches"] = validation.study(other, blind)
        if d["branches"]["run"]["training"] != d["sha"]:
            raise ValueError("Different training study")
    return d


def page(folder=REFERENCE, blind=False):
    data = combined(folder, blind)
    css = "\n".join(
        (HERE.parent / name).read_text()
        for name in [
            "planning/control.css",
            "activity/results.css",
            "worklife/results.css",
            "years/results.css",
            "shifts/results.css",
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
    return page(folder if (folder / "forecast.sha256").is_file() else REFERENCE)


def export(folder, blind=False):
    data = combined(folder, blind)
    results = data["results"]
    stem = "report" if results else "predictions"
    (folder / (stem + ".html")).write_text(page(folder, blind))
    with (folder / (stem + ".csv")).open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(
            [
                "sample",
                "route",
                "group",
                "status",
                "schedule_start",
                "schedule_end",
                "baseline_month",
                "outcome_month",
                "model",
                "baseline",
                "forecast_change",
                "eligible",
            ]
            + (
                ["after", "counterfactual", "estimated_change", "error_pp", "missing"]
                if results
                else []
            )
        )
        for sample, batch in [("terminal", data), ("branch", data.get("branches"))]:
            if not batch:
                continue
            for i, r in enumerate(batch["run"]["rows"]):
                for k in [
                    *data["run"]["models"],
                    *(["previousFit", "developmentFit"] if sample == "branch" else []),
                ]:
                    lag = int(sample == "branch" and r["end"] != "202606")
                    values = [
                        sample,
                        r["line"],
                        r["group"],
                        r["status"],
                        r["start"],
                        r["end"],
                        int(r["start"]) + lag,
                        int(r["end"]) + lag,
                        k,
                        r.get("base"),
                        r.get("pred", {}).get(k),
                        r["newArea"] and not r["shared"],
                    ]
                    if results:
                        s = batch["results"]["rows"][i] if batch["results"] else {}
                        values += [
                            s.get("observed"),
                            s.get("without"),
                            s.get("impact"),
                            100 * s["errors"][k] if "errors" in s else None,
                            s.get("reason"),
                        ]
                    w.writerow(values)
