"""Serve the current experiment or an audited reference. Export an offline copy."""

import argparse
import csv
import json
from pathlib import Path

from . import ROOT
from .score import compare, verify

BASE = Path(__file__).parent
REFERENCE = BASE / "reference"


def dashboard(folder):
    return page(folder if folder.exists() else REFERENCE)


def study(folder, blind):
    run, sha = verify(folder)
    path = folder / "outcomes.json"
    scores = None
    if not blind and path.exists():
        scores = json.loads(path.read_bytes())
        if scores["forecast"] != sha:
            raise ValueError("Scores refer to another run")
        for year, stations in scores["records"].items():
            for entry in stations.values():
                days = entry["days"]
                value = (
                    sum(days.values()) / len(days)
                    if set(days) == set(run["days"][year])
                    else None
                )
                if value != entry["actual"]:
                    raise ValueError("Inconsistent daily counts")
        if any(scores[k] != v for k, v in compare(run, scores["records"]).items()):
            raise ValueError("Scores do not match observations")
    return {"run": run, "sha": sha, "scores": scores}


def page(folder=ROOT / "study", *, blind=False):
    return render(study(folder, blind))


def render(data):
    payload = json.dumps(data, ensure_ascii=False, allow_nan=False).replace(
        "<", r"\u003c"
    )
    styles = (BASE.parent / "planning/control.css").read_text() + (
        BASE / "results.css"
    ).read_text()
    return (
        (BASE / "results.html")
        .read_text()
        .replace("/* theme */", styles)
        .replace("/* code */", (BASE / "results.js").read_text())
        .replace("<!-- run -->", payload)
    )


def spreadsheet(data, path):
    scores = data["scores"]
    fields = [
        "project",
        "year",
        "station",
        "gate",
        "model",
        "base_2023",
        "forecast",
        "low_80",
        "high_80",
        "low_95",
        "high_95",
    ]
    if scores:
        fields += [
            "observed",
            "error_taps",
            "error_percent",
            "inside_80",
            "inside_95",
            "separate_operator",
        ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(fields)
        for project, years in data["run"]["projects"].items():
            for year, group in years.items():
                for gate in group["rows"]:
                    key = gate["key"]
                    for name, point in gate["predictions"].items():
                        bounds = gate["ranges"][name]
                        row = [
                            project,
                            year,
                            gate["name"],
                            key,
                            name,
                            gate["base"],
                            point,
                            *bounds["80"],
                            *bounds["95"],
                        ]
                        if scores:
                            rec = scores["records"][year][key]
                            actual = rec["actual"]
                            if actual is None:
                                row += [None] * 5
                            else:
                                row += [
                                    actual,
                                    point - actual,
                                    100 * (point / actual - 1) if actual else None,
                                ]
                                row += [
                                    bounds[k][0] <= actual <= bounds[k][1]
                                    for k in ("80", "95")
                                ]
                            row.append(rec["additional"])
                        writer.writerow(row)


def export(folder=ROOT / "study", *, blind=False):
    data = study(folder, blind)
    output = folder / ("predictions.html" if blind else "report.html")
    output.write_text(render(data))
    spreadsheet(data, output.with_suffix(".csv"))
    return output


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument("--folder", type=Path, default=ROOT / "study")
    cli.add_argument("--blind", action="store_true")
    args = cli.parse_args()
    print(export(args.folder, blind=args.blind))
