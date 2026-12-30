"""Reconstruct municipal stocks and distinguish measured from estimated years."""

import csv
import io
import json
import shutil
from collections import defaultdict
from urllib.request import urlopen
from zipfile import ZipFile

import numpy as np
import openpyxl

from ..activity.sources import DEPTS
from ..gtfs.census import digest
from ..line11 import ROOT as SHARED
from ..line11 import SOURCES
from ..line11.inputs import fetch
from ..worklife.sources import export
from . import HERE, RAW

YEARS = range(2015, 2026)
URLS = {
    "annual.xlsx": "https://www.insee.fr/fr/statistiques/fichier/2522602/fichier_pop_reference_6825.xlsx",
    "pop.zip": "https://www.insee.fr/fr/statistiques/fichier/9003931/DS_RP_SERIE_HISTORIQUE_2023_CSV_FR.zip",
    "lines": "https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/referentiel-des-lignes/exports/json",
    "jobs": export(
        "etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last",
        where='code_region="11"',
        select="code_commune,"
        + ",".join(
            f"sum({field}_{y}) as {label}{y}"
            for field, label in [
                ("effectifs_salaries", "e"),
                ("nombre_d_etablissements", "b"),
            ]
            for y in YEARS
        ),
        group_by="code_commune",
    ),
}


def acquire():
    RAW.mkdir(parents=True, exist_ok=True)
    hashes = {}
    for k, url in URLS.items():
        f = RAW / k
        if not f.exists():
            tmp = f.with_name(k + ".part")
            with urlopen(url, timeout=600) as src, tmp.open("wb") as out:
                shutil.copyfileobj(src, out)
            tmp.replace(f)
        hashes[k] = digest(f)
    for y in [2024, 2025]:
        hashes[str(y)] = fetch(
            RAW / f"annual{y}.zip",
            json.loads((HERE / "archives.json").read_bytes())[str(y) + ".gtfs"],
        )
    for k in ["paris-2023.zip", "grid.zip"]:
        hashes[k] = fetch(SHARED / "raw" / k, SOURCES[k])
    return hashes


def stocks():
    anchors = defaultdict(dict)
    with ZipFile(RAW / "pop.zip") as z:
        (member,) = [m for m in z.namelist() if m.endswith("_data.csv")]
        with io.TextIOWrapper(z.open(member)) as f:
            for row in csv.reader(f, delimiter=";"):
                k, geo, _, field, cat, _, _, y, n = row
                if k[:2] not in DEPTS or geo not in ("ARM", "COM") or k == "75056":
                    continue
                if (
                    field in ("DWELLINGS", "POP")
                    and cat == "_T"
                    and n
                    and int(y) >= 2012
                ):
                    anchors[k][field, int(y)] = float(n)
    jobs = {}
    with (RAW / "jobs").open(encoding="utf-8-sig") as f:
        for r in csv.DictReader(f, delimiter=";"):
            jobs[r["code_commune"]] = r
    book = openpyxl.load_workbook(RAW / "annual.xlsx", read_only=True, data_only=True)
    pop = {}
    names = {}
    for y in YEARS:
        if y == 2024:
            continue
        pop[y] = {}
        for k, name, n in book[str(y)].iter_rows(
            min_row=9, max_col=3, values_only=True
        ):
            k = str(k).zfill(5)
            if (
                len(k) == 5
                and k[:2] in DEPTS
                and k.isdigit()
                and isinstance(n, (float, int))
            ):
                pop[y][k] = n
                names[k] = name
    book.close()
    out = {}
    for y in YEARS:
        values = {}
        levels = (
            pop[y]
            if y != 2024
            else {k: (n + pop[2025].get(k, n)) / 2 for k, n in pop[2023].items()}
        )
        for k in sorted(set(anchors) | set(levels) | set(jobs)):
            if k == "75056":
                continue
            a = anchors[k]
            row = jobs.get(k, {})
            p = levels.get(k, 0)
            if k.startswith("751") and not p:
                base = max(i for i in [2012, 2017, 2023] if i <= y)
                p = (
                    levels["75056"]
                    * a["POP", base]
                    / sum(anchors[f"751{i:02}"]["POP", base] for i in range(1, 21))
                )
                names[k] = "Paris " + str(int(k[-2:]))
            house = np.interp(
                y,
                [2012, 2017, 2023],
                [a.get(("DWELLINGS", i), 0) for i in (2012, 2017, 2023)],
            )
            values[k] = [
                round(p),
                round(house),
                int(row.get(f"e{y}", 0)),
                int(row.get(f"b{y}", 0)),
            ]
        out[y] = values
    return names, out


def totals(values):
    return {
        dept: np.sum(
            [v for k, v in values.items() if k.startswith(dept)], axis=0
        ).tolist()
        for dept in ["", *DEPTS]
    }
