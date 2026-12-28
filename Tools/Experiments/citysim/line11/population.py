"""Pre-extension residential cells with regional work destinations."""

import io
import shutil
import subprocess
from collections import Counter
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile

import numpy as np
from pyproj import Transformer

from ..gtfs.census import DATA, MOBILITY, digest, read_flows
from . import ROOT

# Proxy work destinations by Paris arrondissement. No post-opening hourly inputs.
HUBS = {
    "Châtelet": [1, 4, 5, 6, 7],
    "République": [3, 10, 11, 19, 20],
    "Nation": [12, 13],
    "Saint-Lazare": [2, 8, 9, 17, 18],
    "Montparnasse Bienvenüe": [14, 15, 16],
}


def grid(file):
    # The INSEE zip wraps a 7z. Stream the 600+ MB mainland table.
    project = Transformer.from_crs(4326, 3035, always_xy=True)
    x, y = project.transform(2.44, 48.88)
    records = []
    with TemporaryDirectory() as tmp, ZipFile(file) as z:
        archive = Path(tmp) / "pop.7z"
        with (
            z.open("Filosofi2019_carreaux_200m_csv.7z") as source,
            archive.open("wb") as output,
        ):
            shutil.copyfileobj(source, output)
        with subprocess.Popen(
            ["bsdtar", "-xOf", str(archive), "carreaux_200m_met.csv"],
            stdout=subprocess.PIPE,
        ) as proc:
            for row in io.TextIOWrapper(proc.stdout):
                if not row.startswith("CRS3035RES200mN"):
                    continue
                north, east = row.split(",", 1)[0].split("mN")[1].split("E")
                if abs(int(north) - y) > 11000 or abs(int(east) - x) > 11000:
                    continue
                parts = row.split(",", 7)
                records.append(
                    (
                        int(east) + 100,
                        int(north) + 100,
                        parts[5].split()[0][:5],
                        float(parts[6]),
                    )
                )
        if proc.returncode or not records:
            raise ValueError("Missing INSEE grid")
    east, north, homes, pop = zip(*records)
    lon, lat = Transformer.from_crs(3035, 4326, always_xy=True).transform(east, north)
    return np.column_stack([lat, lon]), np.array(homes), np.array(pop)


def population():
    path = ROOT / "cells.npz"
    inputs = [ROOT / "raw/grid.zip", DATA / MOBILITY]
    hashes = [digest(f) for f in inputs]
    if path.exists():
        with np.load(path, allow_pickle=False) as z:
            if z["sources"].tolist() == hashes and z["hubs"].tolist() == list(HUBS):
                return tuple(
                    z[k] for k in ("xy", "homes", "population", "transit", "cars")
                )
    xy, homes, pop = grid(inputs[0])
    city = {"751%02d" % i for i in range(1, 21)}
    cars = Counter()
    # INSEE 2022 census, weighted usual mode to each work arrondissement.
    pairs, *_ = read_flows(inputs[1], set(homes) | city, car_pairs=cars)

    def by_hub(h, ids, driver):
        return sum(
            cars[h, j] if driver else pairs[h, j][1]
            for j in ("751%02d" % i for i in ids)
        )

    def weights(driver):
        table = {
            h: [by_hub(h, ids, driver) for ids in HUBS.values()] for h in set(homes)
        }
        return np.array([table[h] for h in homes])

    transit, driving = weights(False), weights(True)
    np.savez_compressed(
        path,
        xy=xy,
        homes=homes,
        population=pop,
        transit=transit,
        cars=driving,
        sources=hashes,
        hubs=list(HUBS),
    )
    return xy, homes, pop, transit, driving
