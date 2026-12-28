"""A portable, read-only result with the exact forecast and matched observations."""

import json
from pathlib import Path

from . import ROOT
from .forecast import load

REFERENCE = Path(__file__).with_name("reference")


def dashboard(folder):
    """Use the packaged study on a fresh checkout. Never hide an invalid local run."""
    return page(folder if folder.exists() else REFERENCE)


def page(folder=ROOT / "study"):
    run, sha = load(folder)
    scores = json.loads((folder / "outcomes.json").read_text())
    if scores["forecast"] != sha:
        raise ValueError("Outcomes refer to another forecast")
    base = Path(__file__).parent
    data = json.dumps(
        dict(run=run, **scores), ensure_ascii=False, allow_nan=False
    ).replace("<", r"\u003c")
    css = (base.parent / "planning/control.css").read_text() + (
        base / "results.css"
    ).read_text()
    return (
        (base / "results.html")
        .read_text()
        .replace("/* style */", css)
        .replace("/* script */", (base / "results.js").read_text())
        .replace("<!-- state -->", data)
    )


def export(folder=ROOT / "study"):
    path = folder / "report.html"
    path.write_text(page(folder))
    return path


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser()
    parser.add_argument("--folder", default=ROOT / "study", type=Path)
    print(export(parser.parse_args().folder))
