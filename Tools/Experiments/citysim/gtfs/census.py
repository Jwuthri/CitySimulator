"""INSEE residence-to-work flows and synthetic weekday origins for the IDFM network."""

import csv
import gzip
import hashlib
import io
import json
import math
import shutil
import tempfile
from collections import Counter, defaultdict
from pathlib import Path
from urllib.request import urlopen
from zipfile import ZipFile

import numpy as np

from .importer import HOME

DATA = HOME / "demand"
MOBILITY = "RP2022_mobpro.zip"
BOUNDARIES = "communes-50m.geojson.gz"
PROFILES = "data-rf-2025.zip"
SOURCES = {
    MOBILITY: "https://www.insee.fr/fr/statistiques/fichier/8589904/" + MOBILITY,
    BOUNDARIES: "https://etalab-datasets.geo.data.gouv.fr/contours-administratifs/2024/geojson/"
    + BOUNDARIES,
    PROFILES: "https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/histo-validations-reseau-ferre/files/f23d8b3b613b51008b8419a33a47e0cf",
}
HOURS = list(range(5, 11))


def digest(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def fetch_sources(folder=DATA):
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    for name, url in SOURCES.items():
        path = folder / name
        if path.exists():
            continue
        with tempfile.TemporaryDirectory(dir=folder) as tmp:
            part = Path(tmp) / name
            with urlopen(url, timeout=180) as src, part.open("wb") as dst:
                shutil.copyfileobj(src, dst)
            if name.endswith(".zip"):
                with ZipFile(part) as z:
                    if z.testzip():
                        raise ValueError("Corrupt archive: " + name)
            else:
                with gzip.open(part) as f:
                    while f.read(1 << 20):
                        pass
            part.replace(path)


def read_flows(archive, zones, motorists=None, *, car_pairs=None):
    """Only retain aggregates. IPONDI expands the survey to estimates of workers."""
    totals, homes, jobs = Counter(), Counter(), Counter()
    flows = defaultdict(lambda: [0.0, 0.0])
    with (
        ZipFile(archive) as z,
        io.TextIOWrapper(z.open("FD_MOBPRO_2022.csv"), encoding="utf-8-sig") as src,
    ):
        rows = csv.reader(src, delimiter=";")
        header = next(rows)
        home, arm, work, w, mode, region, work_region = [
            header.index(k) for k in ("COMMUNE", "ARM", "DCLT", "IPONDI", "TRANS", "REGION", "REGLT")
        ]
        for row in rows:
            totals["records"] += 1
            h = row[arm] if row[home] == "75056" else row[home]
            j = row[work]
            if row[region] != "11" and row[work_region] != "11":
                continue
            weight = float(row[w])
            if not math.isfinite(weight) or weight < 0:
                raise ValueError("Bad census weight")
            if h in zones:
                homes[h] += weight
            if j in zones:
                jobs[j] += weight
            if h not in zones or j not in zones:
                key = "outbound" if h in zones else "inbound" if j in zones else "unmatched"
                totals[key] += weight
                if row[region] == row[work_region] == "11":
                    totals["unresolved_internal"] += weight
                continue
            totals["internal_workers"] += weight
            if motorists is not None and row[mode] == "5":
                motorists[j] += weight
            if car_pairs is not None and row[mode] == "5":
                car_pairs[h, j] += weight
            pair = flows[h, j]
            pair[0] += weight
            if row[mode] == "6":
                pair[1] += weight
                totals["internal_transit"] += weight
    return flows, homes, jobs, totals


def profiles(archive, n):
    from openpyxl import load_workbook

    weights = defaultdict(lambda: np.zeros(len(HOURS)))
    with ZipFile(archive) as z:
        name = next(s for s in z.namelist() if s.endswith("2025_T1_PROFIL_FER.xlsx"))
        wb = load_workbook(io.BytesIO(z.read(name)), read_only=True, data_only=True)
        try:
            rows = wb.active.values
            cols = list(next(rows))
            sid, cat, hr, pct = [
                cols.index(k) for k in ("ID_ZdC", "CAT_JOUR", "TRNC_HORR_60", "Pourcentage_validations")
            ]
            for r in rows:
                if r[cat] != "JOHV":
                    continue
                key = "IDFM:" + str(r[sid])
                if key not in n.stop_key or r[hr] == "ND":
                    continue
                h = int(r[hr].split("H")[0])
                if h in HOURS:
                    weights[key][h - HOURS[0]] += float(r[pct])
        finally:
            wb.close()
    # Average duplicate operator profiles before conditioning on the morning window.
    return {k: (v / v.sum()).tolist() for k, v in sorted(weights.items()) if v.sum() > 0}


def compile_demand(n, folder=DATA):
    import shapely

    folder = Path(folder)
    paths = {k: folder / k for k in SOURCES}
    with gzip.open(paths[BOUNDARIES]) as f:
        features = json.load(f)["features"]
    zones = {}
    polygons = []
    for f in features:
        p = f["properties"]
        if p.get("region") != "11" or p["code"] == "75056":
            continue
        poly = shapely.geometry.shape(f["geometry"])
        center = poly.representative_point()
        zones[p["code"]] = {"name": p["nom"], "center": [center.y, center.x], "stations": []}
        polygons.append(poly)
    del features
    codes = list(zones)
    stations = [s for s in n.stops if s["type"] == 1]
    xy = shapely.points([(s["lon"], s["lat"]) for s in stations])
    for i, j in zip(*shapely.STRtree(polygons).query(xy, predicate="within")):
        zones[codes[j]]["stations"].append(stations[i]["id"])
    hourly = profiles(paths[PROFILES], n)
    motorists = Counter()
    flows, homes, jobs, totals = read_flows(paths[MOBILITY], zones, motorists)
    for code, z in zones.items():
        z.update(resident_workers=homes[code], jobs=jobs[code])
    if not hourly or totals["internal_transit"] <= 0:
        raise ValueError("Empty commuting dataset")
    meta = {
        "version": 1,
        "timetable": n.meta["sha256"],
        "sources": {k: {"url": SOURCES[k], "sha256": digest(v)} for k, v in paths.items()},
        "zones": len(zones),
        "profiles": len(hourly),
        "hours": HOURS,
        "pairs": len(flows),
        "transit_pairs": sum(v[1] > 0 for v in flows.values()),
        **totals,
    }
    with tempfile.TemporaryDirectory(dir=folder) as tmp:
        tmp = Path(tmp)
        with (tmp / "flows.csv").open("w", newline="") as f:
            writer = csv.writer(f)
            writer.writerow(["home", "work", "workers", "transit"])
            for (h, w), pair in sorted(flows.items()):
                writer.writerow([h, w, *pair])
        for name, data in [
            ("zones.json", zones),
            ("hourly.json", hourly),
            ("motorists.json", motorists),
            ("manifest.json", meta),
        ]:
            (tmp / name).write_text(json.dumps(data, ensure_ascii=False, indent=2, sort_keys=True))
        for name in ("flows.csv", "hourly.json", "zones.json", "motorists.json", "manifest.json"):
            (tmp / name).replace(folder / name)
    return meta


def project(points):
    """Local metres for spatial search, exact radius checked after the lookup."""
    return np.asarray(points) * [111320.0, 111320.0 * math.cos(math.radians(48.85))]


def systematic(weights, unit, rng):
    """Proportional sampling with one random start. Small flows remain eligible."""
    weights = np.asarray(weights, dtype=float)
    if unit <= 0 or not np.isfinite(weights).all() or np.any(weights < 0):
        raise ValueError("Invalid demand weights")
    cdf = weights.cumsum()
    draws = np.arange(rng.random() * unit, cdf[-1], unit)
    return np.searchsorted(cdf, draws, side="right")


def generate(n, folder=DATA, *, weight=5, participation=0.75, seed=42):
    """Produce morning requests. Codes identify areas, anchor indices are local to this run."""
    from scipy.spatial import cKDTree

    if type(weight) is not int or weight < 1 or not 0 < participation <= 1:
        raise ValueError("Use an integer weight >=1 and 0 < participation <=1")
    folder = Path(folder)
    meta = json.loads((folder / "manifest.json").read_text())
    if meta["timetable"] != n.meta["sha256"]:
        raise ValueError("Recompile demand with this timetable")
    zones = json.loads((folder / "zones.json").read_text())
    hourly = json.loads((folder / "hourly.json").read_text())
    rng = np.random.default_rng(seed)
    with (folder / "flows.csv").open() as f:
        flows = [
            (int(r["home"]), int(r["work"]), float(r["transit"]))
            for r in csv.DictReader(f)
            if float(r["transit"]) > 0
        ]
    matrix = np.asarray(flows)
    pairs = matrix[systematic(matrix[:, 2], weight / participation, rng), :2].astype("i4")
    if not len(pairs):
        raise ValueError("No commuters sampled")
    rng.shuffle(pairs)
    # Pick within-zone access points uniformly from station areas, regardless of
    # how many platforms each has. No private addresses are created or recovered.
    points = []
    offsets = np.zeros(100000, dtype="i4")
    counts = offsets.copy()
    for code, z in zones.items():
        i = int(code)
        offsets[i] = len(points)
        points.extend(n._positions[n.stop_key[s]] for s in z["stations"])
        if not z["stations"]:
            points.append(z["center"])
        counts[i] = len(points) - offsets[i]
    points = np.asarray(points)
    anchors = offsets[pairs] + rng.integers(0, counts[pairs], dtype="i4")
    same = anchors[:, 0] == anchors[:, 1]
    if same.any():
        zone = pairs[same, 1]
        anchors[same, 1] = offsets[zone] + (anchors[same, 1] - offsets[zone] + 1) % counts[zone]
    stations = [n._positions[n.stop_key[k]] for k in hourly]
    dist, indices = cKDTree(project(stations)).query(project(points))
    profiles = np.array(list(hourly.values()))
    clock_weights = profiles[indices]
    clock_weights[dist > 10000] = profiles.mean(axis=0)
    draws = rng.random(len(pairs))
    hour = np.sum(draws[:, None] > np.cumsum(clock_weights[anchors[:, 0]], axis=1), axis=1)
    depart = (HOURS[0] + hour) * 3600 + rng.integers(0, 3600, size=len(pairs))
    requests = np.column_stack((pairs, anchors, depart)).astype("i4")
    return (
        points,
        requests,
        {
            "weight": weight,
            "participation": participation,
            "seed": seed,
            "representatives": len(pairs),
            "passengers": len(pairs) * weight,
            "source": meta,
            "profile_fallback": int((dist[anchors[:, 0]] > 10000).sum()),
        },
    )


def walking(n, points, radius=600):
    from scipy.spatial import cKDTree

    if not 0 < radius <= 3000:
        raise ValueError("Access radius must be in (0, 3000] metres")
    platforms = np.flatnonzero(n._boarding)
    tree = cKDTree(project(n._positions[platforms]))
    offsets = [0]
    links = []
    for (lat, lon), near in zip(
        points, tree.query_ball_point(project(points), radius * 1.05, return_sorted=True)
    ):
        ids = platforms[near]
        dy, dx = (n._positions[ids] - [lat, lon]).T
        d = 111320 * np.hypot(dy, dx * math.cos(math.radians(lat)))
        links.extend((i, math.ceil(length / 1.25)) for i, length in zip(ids, d) if length <= radius)
        offsets.append(len(links))
    return np.asarray(offsets, dtype="i4"), np.asarray(links, dtype="i4").reshape((-1, 2))
