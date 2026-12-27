"""Save a local interactive replay with aggregate results only."""

import json
from pathlib import Path

from . import DATA
from .viewer import geography, read_state


def export(root=DATA, ident=None):
    root = Path(root)
    run = read_state(root, ident)
    if not run or run["status"] != "complete":
        raise ValueError("Choose a completed search")
    folder = root / run["id"]
    data = {
        "run": run,
        "geo": geography(root.parent),
        "runs": [],
        "busy": False,
        "latest": run["id"],
    }
    package = json.dumps(data, ensure_ascii=False, allow_nan=False).replace(
        "<", r"\u003c"
    )
    base = Path(__file__).parent
    html = (base / "control.html").read_text()
    style = (base / "control.css").read_text()
    js = (base / "control.js").read_text()
    html = html.replace(
        '<link rel="stylesheet" href="/control.css" />', f"<style>{style}</style>"
    )
    html = html.replace(
        '<script src="/control.js"></script>',
        f'<script id="snapshot" type="application/json">{package}</script><script>{js}</script>',
    )
    if 'href="/control.css"' in html or 'src="/control.js"' in html:
        raise ValueError("Could not inline viewer resources")
    tmp = folder / "report.part"
    tmp.write_text(html)
    final = folder / "report.html"
    tmp.replace(final)
    return final


if __name__ == "__main__":
    print(export())
