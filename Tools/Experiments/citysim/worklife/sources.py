"""Reference-year filters are applied to every input, including multi-year exports."""

import csv
import io
import shutil
from collections import Counter, defaultdict
from contextlib import closing
from urllib.parse import urlencode
from urllib.request import urlopen
from zipfile import ZipFile

import numpy as np
from openpyxl import load_workbook

from ..activity.sources import DEPTS
from ..gtfs.census import digest
from . import DATA

INSEE = "https://www.insee.fr/fr/statistiques/fichier/"
URSSAF = "https://open.urssaf.fr/api/explore/v2.1/catalog/datasets/"


def export(name, **params):
    return URSSAF + name + "/exports/csv?" + urlencode(params)


URLS = {
    "i21": INSEE + "7756729/base-cc-filosofi-2021-geo2025_csv.zip",
    "i": INSEE + "8984752/FILOSOFI_CC_csv.zip",
    "j21": INSEE + "8201899/base-flux-mobilite-domicile-lieu-travail-2021-csv.zip",
    "j": INSEE + "8998300/base-flux-mobilite-domicile-lieu-travail-2023_csv.zip",
    "prices": INSEE + "8988813/T_2201_2202_fr.xlsx",
    "localprice": INSEE + "7649921/donnees_insee_premiere_n1959.xlsx",
    "work": INSEE + "8739400/if_inf_109.xlsx",
    "pay": export(
        "effectifs-salaries-et-masse-salariale-du-secteur-prive-par-departement-x-grand-s",
        where='code_region="11" and annee>=2019',
    ),
    "sectors": export(
        "nombre-etab-effectifs-salaries-et-masse-salariale-secteur-prive-dep-x-na17i",
        where='code_region="11" and annee>=2022',
    ),
    "jobs": export(
        "etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last",
        where='code_region="11"',
        select="code_commune,sum(effectifs_salaries_2021) as n21,sum(effectifs_salaries_2023) as n23,sum(effectifs_salaries_2025) as n25",
        group_by="code_commune",
    ),
}
# Monthly French HICP (I25, TOTAL) from the same Eurostat series as economy2023.
CPI = {2021: 87.31, 2023: 97.74}
# Insee Flash IDF 109, paragraph 1, regular telework among employees in 2022.
REGULAR_2022 = 0.34


def acquire(current):
    manifest = {}
    DATA.mkdir(parents=True, exist_ok=True)
    for key in ["i", "j", "work"] if current else ["i21", "j21"]:
        manifest[key] = URLS[key]
    for key in ["prices", "localprice", "pay", "jobs", "sectors"]:
        manifest[key] = URLS[key]
    for k, url in manifest.items():
        path = DATA / k
        if not path.exists():
            temp = path.with_suffix(".partial")
            with urlopen(url, timeout=300) as src, temp.open("wb") as dest:
                shutil.copyfileobj(src, dest)
            if k not in ["jobs", "pay", "sectors"]:
                with ZipFile(temp) as z:
                    if z.testzip():
                        raise ValueError(k)
            temp.replace(path)
    return {k: {"url": v, "sha256": digest(DATA / k)} for k, v in manifest.items()}


def rows(key):
    with (DATA / key).open(encoding="utf-8-sig", newline="") as f:
        yield from csv.DictReader(f, delimiter=";")


def sheet(key, tab):
    with (
        (DATA / key).open("rb") as f,
        closing(load_workbook(f, read_only=True, data_only=True)) as wb,
    ):
        return list(wb.worksheets[tab].values)


def income(current):
    data = defaultdict(dict)
    with ZipFile(DATA / ("i" if current else "i21")) as z:
        (member,) = [k for k in z.namelist() if k.endswith("_data.csv")]
        with io.TextIOWrapper(z.open(member), encoding="utf-8-sig") as f:
            for r in csv.DictReader(f, delimiter=";"):
                k = r["GEO"]
                if r["GEO_OBJECT"] not in ("COM", "ARM", "DEP") or k[:2] not in DEPTS:
                    continue
                field = {"MED_SL": "annual", "PR_MD60": "poverty"}.get(
                    r["FILOSOFI_MEASURE"]
                )
                if field and r["OBS_VALUE"]:
                    if int(r["TIME_PERIOD"]) != (2023 if current else 2021):
                        raise ValueError("Wrong income vintage")
                    data[k][field] = float(r["OBS_VALUE"])
    if any(len(data[k]) != 2 for k in DEPTS) or len(data) < 1000:
        raise ValueError("Missing local income coverage")
    return data


def commuting(current):
    # Keep small communes stable and limit the influence of private-sector
    # employment on public and self-employed commuters.
    jobs = {}
    a, b = ("n23", "n25") if current else ("n21", "n23")
    for row in rows("jobs"):
        jobs[row["code_commune"]] = (int(row[a]), int(row[b]))
    matrix = defaultdict(Counter)
    raw = 0
    with ZipFile(DATA / ("j" if current else "j21")) as z:
        (member,) = [
            k
            for k in z.namelist()
            if k.lower().endswith(".csv") and "meta" not in k.lower()
        ]
        with io.TextIOWrapper(z.open(member), encoding="utf-8-sig") as f:
            it = csv.reader(f, delimiter=";")
            if next(it)[-1] != (
                "NBFLUX_C23_ACTOCC15P" if current else "NBFLUX_C21_ACTOCC15P"
            ):
                raise ValueError("Check commute fields")
            for h, _, j, _, n in it:
                if h[:2] not in DEPTS or j[:2] not in DEPTS:
                    continue
                start, end = jobs.get(j, (0, 0))
                growth = np.clip((end + 100) / (start + 100), 0.5, 2)
                matrix[h][j] += float(n) * (0.3 + 0.7 * growth)
                raw += float(n)
    if raw < 4e6 or len(matrix) < 1000:
        raise ValueError("Incomplete commute matrix")
    return matrix, {
        "pairs": sum(map(len, matrix.values())),
        "commuters": round(raw),
        "origins": len(matrix),
        "employmentZones": len(jobs),
        "jobs": sum(k[1] for k in jobs.values()),
        "oldJobs": sum(k[0] for k in jobs.values()),
    }


def basket(year):
    # Move the Paris-area basket with relative changes in national outlay shares.
    # Keep the rest as one residual category before normalizing.
    local = sheet("localprice", 2)
    accounts = sheet("prices", 1)
    cols = [list(map(str, accounts[3])).index(str(y)) for y in (2022, year)]
    amounts = {
        r[0]: np.array([r[i] for i in cols], float)
        for r in accounts
        if r[0] in ["CP01", "CP04", "CP07", "CP09", "CP11", "S14"]
    }
    if local[2][1] != "Région parisienne" or local[9][0] != "Transports":
        raise ValueError("Check price basket")
    shares = {}
    residual = 1
    for k, i, c in [
        ("food", 3, "CP01"),
        ("housing", 6, "CP04"),
        ("travel", 9, "CP07"),
        ("leisure", 11, "CP09"),
        ("meals", 12, "CP11"),
    ]:
        ratio = amounts[c] / amounts["S14"]
        weight = local[i][1] / 100
        residual -= weight
        shares[k] = weight * ratio[1] / ratio[0]
    shares["other"] = residual
    total = sum(shares.values())
    return {k: float(v / total) for k, v in shares.items()}


def payroll(start, stop):
    # Rolling payroll / mean end-quarter jobs, compared with a full reference year.
    def annual(end):
        totals = defaultdict(Counter)
        seen = set()
        for r in rows("pay"):
            q = int(r["annee"]) * 4 + int(r["trimestre"])
            if not end - 4 < q <= end:
                continue
            d = r["code_departement"]
            key = (q, d, r["grand_secteur_d_activite"])
            if key in seen:
                raise ValueError("Duplicate payroll observation")
            seen.add(key)
            totals[d]["jobs"] += int(r["effectifs_salaries_brut"])
            totals[d]["pay"] += float(r["masse_salariale_brut"])
        if len(seen) != 4 * 7 * len(DEPTS):
            raise ValueError("Incomplete payroll year")
        return {d: 4 * totals[d]["pay"] / totals[d]["jobs"] for d in DEPTS}

    old, new = annual(start * 4 + 4), annual(stop)
    return {d: new[d] / old[d] for d in DEPTS}


def remote(current):
    # The 2022 region-wide level is observed. Relative sector gradients for
    # that year and the two-day duration are explicit simulation assumptions.
    rate, days, sector = REGULAR_2022, 2.0, [0.6, 0.5, 0.3, 0.25, 0.15]
    if current:
        data = sheet("work", 2)
        sector = [data[i][1] / 100 for i in range(3, 8)]
        rate = data[8][1] / 100
        days = (
            sum(
                (7 - i) * round(sheetrow[1])
                for i, sheetrow in enumerate(sheet("work", 3))
                if 4 <= i <= 6
            )
            / 100
        )
    weights = Counter()
    people = Counter()
    for row in rows("sectors"):
        if int(row["annee"]) != (2025 if current else 2022):
            continue
        name = row["secteur_na17i"].split()[0]
        k = (
            0
            if name in ("JZ", "KZ")
            else 1
            if name == "MNb"
            else 2
            if name.startswith(("C", "DE"))
            else 3
            if name == "GZ"
            else 4
        )
        d = row["code_departement"]
        n = float(row["effectifs_salaries_moyens"])
        people[d] += n
        weights[d] += sector[k] * n
    return rate, days, {d: weights[d] / people[d] for d in DEPTS}


def prepare(current, macro):
    manifest = acquire(current)
    base, year = (2023, 2025) if current else (2021, 2023)
    matrix, stats = commuting(current)
    incomes = income(current)
    growth = payroll(base, 2026 * 4 + 3 if current else 2023 * 4 + 4)
    rate, days, sector = remote(current)
    prices = macro["values"]["prices"] / CPI[base]
    return (
        matrix,
        incomes,
        {
            "sources": manifest,
            "flows": stats,
            "base": base,
            "year": year,
            "shares": basket(year),
            "payroll": growth,
            "deflator": prices,
            "quarter": "2026 Q3" if current else "2023 Q4",
            "remote": rate,
            "days": days,
            "sector": sector,
            "remoteYear": 2024 if current else 2022,
            "macroMonth": macro["month"],
            "incomeZones": len(incomes),
        },
    )
