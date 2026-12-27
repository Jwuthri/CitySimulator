"""Freeze the observed morning branch and prepare directed homebound paths."""

import csv
import io
import json
from types import SimpleNamespace
from urllib.request import urlopen
from zipfile import ZipFile

import numpy as np
from scipy.spatial import cKDTree

from ..gtfs import HOME, TransitNetwork
from ..gtfs.assignment import Plans, route
from ..gtfs.census import digest, project
from ..gtfs.choices import CAR, WALK
from ..streets import ROOT
from ..streets.demand import sample
from ..streets.routing import Router, incremental, roads
from . import DATA

SOURCE = "https://www.insee.fr/fr/statistiques/fichier/8290591/ensemble.zip"


def morning(n):
    p = Plans.load(n, HOME / "morning.npz")
    report = json.loads((ROOT / "impact/report.json").read_text())
    paths = json.loads((ROOT / "paths.json").read_text())
    if (
        report["paths"] != paths
        or report["timetable"] != n.meta["sha256"]
        or paths["graph"] != p.meta["graph_hash"]
        or paths["plan"] != p.meta["plan_hash"]
        or paths["road"] != json.loads((ROOT / "roads.json").read_text())["sha256"]
    ):
        raise ValueError("Rebuild the original street experiment first")
    with np.load(ROOT / "impact/people.npz") as z:
        return p, SimpleNamespace(**z), paths


def returns(depart, seed):
    # A shared appointment for the evening. Late road arrivals can push it back.
    rng = np.random.default_rng(seed)
    return np.clip(
        depart + rng.normal(9.5, 0.85, len(depart)) * 3600, 14 * 3600, 21 * 3600
    ).astype("i4")


def evening(workers, seed):
    with TransitNetwork() as n:
        p, branch, paths = morning(n)
        valid = np.flatnonzero((branch.choice < WALK) & (branch.after >= 0))
        q = p.requests[valid][:, [1, 0, 3, 2, 4]].copy()
        q[:, 4] = np.maximum(
            returns(branch.depart, seed)[valid], branch.after[valid] + 4 * 3600
        )
        print("Routing", len(q), "returning transit commuters", flush=True)
        pm = route(
            n,
            p.meta["day"],
            p.points,
            q,
            weight=paths["weight"],
            workers=workers,
            details={"seed": seed, "morning": digest(ROOT / "impact/people.npz")},
        )
        pm.save(DATA / "evening.npz")
        print("Timetable routes", sum(pm.arrivals >= 0), flush=True)


def neighbors(points):
    # One reproducible local anchor per purpose, including one for a lunch break.
    xy = project(points)
    distance, keys = cKDTree(xy).query(xy, k=40)
    dest = []
    for length in [850, 1600, 2800, 350]:
        chosen = abs(distance - length).argmin(1)
        dest.append(keys[np.arange(len(xy)), chosen])
    return np.array(dest, dtype="i4")


def driving(workers):
    with TransitNetwork() as n:
        p, branch, paths = morning(n)
        xy, depart = sample(p, np.load(ROOT / "cars.npy"), paths["seed"])
        cars = branch.choice == CAR
        commute = np.vstack((xy, p.requests[cars, 2:4]))
        local = neighbors(p.points)
        a = np.stack((np.tile(np.arange(len(p.points)), 3), local[:3].ravel()), axis=1)
        pairs = np.vstack((commute[:, ::-1], a, a[:, ::-1]))
        router = Router(roads(), workers)
        anchors, _ = router.snap(p.points)
        result = incremental(router, anchors[pairs], len(commute), paths["weight"])
        if not result["ok"].all():
            raise ValueError("Unroutable homebound or local trip")
        np.savez(
            DATA / "returns.npz",
            **result,
            xy=xy,
            depart=depart,
            anchors=anchors,
            local=local,
            branch=digest(ROOT / "impact/people.npz"),
        )
        print("Directed return paths saved", flush=True)


def residents(folder=DATA, offline=False):
    path = folder / "ensemble.zip"
    if not path.exists():
        if offline:
            raise FileNotFoundError(path)
        with urlopen(SOURCE, timeout=120) as response:
            tmp = path.with_suffix(".part")
            tmp.write_bytes(response.read())
        with ZipFile(tmp) as z:
            if z.testzip():
                raise ValueError("Corrupt INSEE population download")
        tmp.replace(path)
    with (
        ZipFile(path) as z,
        io.TextIOWrapper(z.open("donnees_communes.csv"), encoding="utf-8-sig") as f,
    ):
        rows = list(csv.DictReader(f, delimiter=";"))
    return {row["COM"]: int(row["PMUN"]) for row in rows if row["REG"] == "11"}


def prepare(workers=6, seed=42, offline=False):
    DATA.mkdir(exist_ok=True, parents=True)
    residents(offline=offline)
    evening(workers, seed)
    driving(workers)
