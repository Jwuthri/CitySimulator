"""Compact geographic context, audit trail and independently scored finalists."""

import json
from pathlib import Path

import numpy as np
from shapely.geometry import LineString

from ..streets import ROOT
from .search import write
from .sites import PARIS_BOX, SCALE


def lines(geometry):
    if geometry.is_empty:
        return []
    if geometry.geom_type == "LineString":
        return [np.round(np.array(geometry.simplify(10).coords) / SCALE, 6).tolist()]
    return [line for g in getattr(geometry, "geoms", []) for line in lines(g)]


def context(atlas):
    # All arrays are [latitude, longitude] in the report.
    tracks = [lines(t.track.intersection(PARIS_BOX)) for t in atlas.tracks]
    areas = []
    for code, geom in sorted(atlas.bounds.items()):
        if code == "75056":
            continue
        areas.append(
            [
                code,
                [
                    [
                        list(pair[::-1])
                        for pair in polygon.exterior.simplify(0.0002).coords
                    ]
                    for polygon in getattr(geom, "geoms", [geom])
                ],
            ]
        )
    rivers = []
    source = ROOT / "rivers.json"
    if source.exists():
        for points in json.loads(source.read_text()):
            if len(points) > 1:
                rivers.extend(
                    lines(
                        LineString(np.asarray(points) * SCALE).intersection(PARIS_BOX)
                    )
                )
    stations = {}
    for i, modes in atlas.modes.items():
        if not modes & {"metro", "tram", "rer", "train"}:
            continue
        lat, lon = atlas.n._positions[i]
        if 48.78 <= lat <= 48.94 and 2.19 <= lon <= 2.49:
            kind = 1 if modes & {"rer", "train"} else 0
            stations[(atlas.n.stops[i]["name"], kind)] = [lat, lon]
    return {
        "areas": areas,
        "tracks": tracks,
        "rivers": rivers,
        "stations": [[name, kind, *xy] for (name, kind), xy in stations.items()],
    }


def attribution(folder, entry):
    """Account for the winning and losing journeys in the paired replay."""
    path = folder / f"trial-{entry['proposal']['id']}.npz"
    if not path.exists():
        return None
    own = 0.0
    gross = 0.0
    with np.load(path, allow_pickle=False) as z:
        for peak, key in enumerate(("am", "pm")):
            seconds = z[key + "_seconds"]
            users = z[key + "_users"]
            unit = entry["peaks"][peak]["requests"] / len(seconds)
            if not np.isclose(
                seconds.sum() * unit / 3600, entry["peaks"][peak]["hours"]
            ):
                raise ValueError("Mismatched passenger results")
            own += float(seconds[users].sum()) * unit / 3600
            gross += float(seconds[seconds > 0].sum()) * unit / 3600
    total = entry["total"]["hours"]
    return {"users": own, "other": total - own, "benefit": gross, "cost": gross - total}


def export_html(folder, report):
    """Portable local viewer containing only the public aggregate report."""
    base = Path(__file__).parent
    html = (base / "rail.html").read_text()
    for name, css in [
        ("day", base.parent / "day/day.css"),
        ("rail", base / "rail.css"),
    ]:
        html = html.replace(
            f'<link rel="stylesheet" href="/{name}.css" />',
            f"<style>{css.read_text()}</style>",
        )
    data = json.dumps(report, ensure_ascii=False, allow_nan=False).replace(
        "<", r"\u003c"
    )
    code = (base / "rail.js").read_text()
    html = html.replace(
        '<script src="/rail.js"></script>',
        f'<script type="application/json" id="snapshot">{data}</script><script>{code}</script>',
    )
    path = Path(folder) / "report.html"
    tmp = path.with_suffix(".html.part")
    tmp.write_text(html)
    tmp.replace(path)


def publish(folder, study, results, geography, upcoming=None):
    if not results:
        raise ValueError("Validate at least one proposal")
    for entry in results:
        h = entry["proposal"]
        if study["history"][h["id"]] != h or study["meta"] != entry["meta"]:
            raise ValueError("The validation run is for a different search")
    results = sorted(results, key=lambda f: -f["total"]["hours"])
    results = [
        {**entry, "breakdown": attribution(Path(folder), entry)} for entry in results
    ]
    winner = results[0]
    report = {
        "study": study,
        "results": results,
        "geography": geography,
        "upcoming": upcoming,
        "selected": winner["proposal"]["id"] if winner["total"]["hours"] > 0 else None,
    }
    write(Path(folder) / "report.json", report)
    export_html(folder, report)
    return report


def dashboard(root, timetable):
    path = root / "rail/report.json"
    if not path.is_file():
        raise ValueError("Run python3 -m citysim.rail to generate a stop search")
    report = json.loads(path.read_text())
    meta = report["study"]["meta"]
    if timetable != meta["source"]:
        raise ValueError("This stop search used a different timetable")
    for i, path in enumerate([root / "morning.npz", root / "day/evening.npz"]):
        with np.load(path, allow_pickle=False) as z:
            origin = json.loads(str(z["meta"]))
        if (
            origin["graph_hash"] != meta["graphs"][i]
            or origin.get("plan_hash", meta["plans"][i]) != meta["plans"][i]
        ):
            raise ValueError("The regional commute windows have changed")
    return report
