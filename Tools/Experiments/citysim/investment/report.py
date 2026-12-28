"""The control center and portable report render the same study."""

import json
from pathlib import Path

from ..planning.viewer import read_state
from .runner import ROOT


def page(state=None):
    base = Path(__file__).parent
    css = (base.parent / "planning/control.css").read_text() + (
        base / "review.css"
    ).read_text()
    data = json.dumps(state, ensure_ascii=False, allow_nan=False).replace(
        "<", r"\u003c"
    )
    return (
        (base / "review.html")
        .read_text()
        .replace("/* style */", css)
        .replace("/* viewer */", (base / "review.js").read_text())
        .replace("<!-- data -->", data)
    )


def export(root=ROOT, ident=None):
    state = read_state(root, ident)
    if not state or state["status"] != "complete":
        raise ValueError("Select a completed validation study")
    path = root / state["id"] / "report.html"
    temp = path.with_suffix(".part")
    temp.write_text(page(state))
    temp.replace(path)
    return path


if __name__ == "__main__":
    print(export())
