"""Independent pre-evaluation trip ends for the Paris movements experiment."""

import csv
import io
import json
import shutil
from collections import defaultdict
from datetime import date
from urllib.request import urlopen
from zipfile import ZipFile

import numpy as np

from ...activity import sources
from ...gtfs.census import digest, project, systematic
from .. import ROOT
from ..importer import DEFAULTS, directions
from ..routing import Router, roads
from .fit import SEED
from .local import OUTPUT

FOLDER = OUTPUT / "movements"
SOURCES = {
    "2026-09.csv": (
        "https://static.data.gouv.fr/resources/trajets-realises-en-covoiturage-registre-de-preuve-de-covoiturage/20261006-192421/2026-09.csv",
        "68864ea82527f871cf813ee184d3856d89330de493d6454b74d134a2efddfafd",
    ),
    "school.zip": (
        "https://www.insee.fr/fr/statistiques/fichier/8582969/base-flux-mobilite-domicile-lieu-etude-2022_csv.zip",
        "3d76590d0c80eead00fd3daf3b8560ed845a1fa01306cdb2db4c3c68b6894e46",
    ),
}


def fetch(offline):
    FOLDER.mkdir(exist_ok=True)
    for name, (url, checksum) in SOURCES.items():
        path = FOLDER / name
        if not path.exists():
            if offline:
                raise FileNotFoundError(path)
            tmp = path.with_suffix(".part")
            with urlopen(url, timeout=180) as src, tmp.open("wb") as dst:
                shutil.copyfileobj(src, dst)
            if digest(tmp) != checksum:
                raise ValueError("Unexpected OD download")
            tmp.replace(path)
        if digest(path) != checksum:
            raise ValueError(f"Changed input {path}")


def rides(reader):
    # Passenger matches may share a vehicle. Take one pair per trip.
    seen = set()
    for row in reader:
        if row[8] not in sources.DEPTS or row[18] not in sources.DEPTS or row[1] in seen:
            continue
        if (
            not "05" <= row[4][:2] < "11"
            or not row[3].startswith("2026-09-")
            or date.fromisoformat(row[3]).weekday() >= 5
        ):
            continue
        try:
            pair = [float(row[j]) for j in (6, 5, 16, 15)]
        except ValueError:
            continue
        if not np.isfinite(pair).all():
            continue
        seen.add(row[1])
        h, m, s = map(int, row[4].split(":"))
        yield (*pair, h * 3600 + m * 60 + s)


def schools(rng):
    east, north, codes, _, ages = zip(*sources.read_grid())
    xy = project(sources.coordinates(east, north, 3035))
    pop = np.array(ages)[:, :2].sum(1)
    home = defaultdict(list)
    for i in np.flatnonzero(pop):
        home[codes[i]].append(i)
    facilities, kind, codes = sources.facilities()
    dest = defaultdict(list)
    for i in np.flatnonzero(kind == 2):
        dest[codes[i]].append(i)
    flows = []
    with (
        ZipFile(FOLDER / "school.zip") as z,
        io.TextIOWrapper(z.open(z.namelist()[0]), encoding="latin1") as f,
    ):
        for a, _, b, _, count in csv.reader(f, delimiter=";"):
            if a in home and b in dest and (a.startswith("75") or b.startswith("75")):
                flows.append((a, b, float(count)))
    if not flows:
        raise ValueError("No Paris study flows")
    pairs = []
    for j in systematic([x[2] for x in flows], 10, rng):
        a, b, _ = flows[j]
        weight = pop[home[a]]
        p = xy[rng.choice(home[a], p=weight / weight.sum())]
        q = facilities[rng.choice(dest[b])]
        if np.linalg.norm(q - p) >= 800:
            pairs.append((p, q))
    return np.array(pairs)


def ambiguous(tags, reverse):
    """A busway alone can exhaust an otherwise drivable approach. Never
    override an explicit motor restriction, bus-only road or lane allocation."""
    if tags.get("highway") not in ("primary", "secondary", "tertiary"):
        return False
    if not (
        tags.get("busway") == "lane"
        or tags.get("busway:" + ("left" if reverse else "right")) == "lane"
    ):
        return False
    if any(
        k.split(":")[0] in {"access", "vehicle", "motorcar", "motor_vehicle", "psv", "bus"}
        or k.startswith(("lanes:bus", "lanes:psv"))
        for k in tags
    ):
        return False
    # Verify that the car direction exists with the ambiguous tag removed.
    return any(
        rev == reverse and lanes > bus
        for rev, lanes, bus, *_ in directions(
            {k: v for k, v in tags.items() if not k.startswith("busway")}
        )
    )


def repair(r):
    import osmium

    paris = (abs(r.pos[r.src, 0] - 48.855) < 0.08) & (abs(r.pos[r.src, 1] - 2.35) < 0.15)
    ids = np.flatnonzero(paris & (r.lanes == r.bus) & np.isin(r.kind, [2, 3, 4]))
    ways = set(r.way[ids])
    source = ROOT / "idf.osm.pbf"
    if digest(source) != json.loads((ROOT / "roads.json").read_text())["sha256"]:
        raise ValueError("Road extract has changed")
    tags = {
        w.id: dict(w.tags)
        for w in osmium.FileProcessor(str(source), osmium.osm.WAY).with_filter(
            osmium.filter.KeyFilter("highway")
        )
        if w.id in ways
    }
    changes = np.array(
        [e for e in ids if ambiguous(tags[r.way[e]], r.begin[e] > r.end[e])], dtype="i4"
    )
    apply_links(r, changes)
    return changes


def apply_links(r, changes):
    if (
        changes.ndim != 1
        or changes.dtype.kind != "i"
        or np.any((changes < 0) | (changes >= len(r.src)))
        or np.any(r.lanes[changes] != r.bus[changes])
    ):
        raise ValueError("Invalid busway scenario")
    r.lanes[changes] += 1
    r.rate[changes] = np.array([v[2] for v in DEFAULTS.values()])[r.kind[changes]]


def prepare(offline):
    fetch(offline)
    rng = np.random.default_rng(SEED)
    with (FOLDER / "2026-09.csv").open() as f:
        rpc = np.asarray(list(rides(csv.reader(f, delimiter=";"))))
    study = schools(rng)
    print("Trip ends", len(rpc), len(study), flush=True)
    xy = np.concatenate((project(rpc[:, :4].reshape(-1, 2, 2)), study))
    category = np.arange(len(xy)) >= len(rpc)
    times = np.r_[
        rpc[:, 4] + rng.integers(-150, 151, len(rpc)),
        rng.normal(7.8 * 3600, 2100, len(study)).clip(6 * 3600, 10 * 3600),
    ].astype("i4")
    r = roads()
    changed = repair(r)
    print("Ambiguous links", len(changed), flush=True)
    router = Router(r, workers=2, movements=True)
    dist, node = router.tree.query(xy)
    pairs = router.near[node]
    ok = (dist.max(1) < 500) & (pairs[:, 0] != pairs[:, 1])
    result = router.route(pairs[ok])
    np.savez(
        FOLDER / "independent.npz",
        **result,
        study=category[ok],
        depart=times[ok],
        changes=changed,
        road=digest(ROOT / "roads.npz"),
        sources=json.dumps(SOURCES),
    )
    print("Routed", result["ok"].sum(), len(result["row"]), flush=True)
