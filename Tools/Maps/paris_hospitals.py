#!/usr/bin/env python3
"""Refresh the Paris ED and transport AED snapshot. See docs/PARIS-HOSPITALS.md."""
import csv
import hashlib
import io
import json
import math
from pathlib import Path
import re
import subprocess
import tempfile
import unicodedata

OUTPUT = Path(__file__).resolve().parents[2] / "Assets/StreamingAssets/Regions/ParisHospitals.json"
IDF = "https://data.iledefrance.fr/api/explore/v2.1/catalog/datasets/"
SAE = ("https://data.drees.solidarites-sante.gouv.fr/api/explore/v2.1/catalog/datasets/"
       "708_bases-statistiques-sae/attachments/sae_2025_bases_statistiques_formats_sas_csv7z")
SHA256 = "b86f407093e35a23baaee786ba1ad1278b523ec7c549a88169b794a75f89128f"
STATIONS = "gares-et-stations-du-reseau-ferre-dile-de-france-par-ligne"
RATP = "defibrillateurs-du-reseau-ratp"
SNCF = "defibrillateurs-dans-les-gares-sncf-ile-de-france"
CENTER = (48.8566, 2.3522)

# FINESS geographical establishments, excluding specialty-only EDs.
NAMES = {
    "750000523": "Saint-Joseph", "750100018": "Hôtel-Dieu",
    "750100042": "Lariboisière", "750100075": "Saint-Louis",
    "750100091": "Saint-Antoine", "750100109": "Armand-Trousseau",
    "750100125": "Pitié-Salpêtrière", "750100166": "Cochin",
    "750100208": "Necker–Enfants malades", "750100232": "Bichat–Claude-Bernard",
    "750100273": "Tenon", "750150237": "Croix Saint-Simon",
    "750803447": "Européen Georges-Pompidou", "750803454": "Robert-Debré",
    "920000577": "CH de Nanterre", "920000585": "Rives de Seine – Neuilly",
    "920000619": "Quatre Villes – Saint-Cloud", "920000643": "Franco-Britannique",
    "920000650": "Foch", "920100013": "Ambroise-Paré", "920100021": "Antoine-Béclère",
    "920100039": "Beaujon", "920100047": "Louis-Mourier", "920120011": "Percy",
    "930000302": "André-Grégoire", "930000328": "Delafontaine",
    "930100037": "Avicenne", "930100045": "Jean-Verdier",
    "940000573": "CHI de Créteil", "940100027": "Henri-Mondor",
    "940100043": "Bicêtre", "940120017": "Bégin",
}


def download(url):
    return subprocess.check_output(["curl", "-fsSL", "--retry", "2", "--max-time", "120", url])


def export(dataset):
    url = IDF + dataset
    meta = json.loads(download(url))["metas"]["default"]
    rows = json.loads(download(url + "/exports/json"))
    print(dataset, len(rows), meta["data_processed"])
    if len(rows) != meta["records_count"]:
        raise ValueError("Incomplete export: " + dataset)
    return rows


def point(p):
    return round(p["lat"], 6), round(p["lon"], 6)


def km(a, b):
    # Local equirectangular projection at Paris latitude.
    return math.hypot((a[0] - b[0]) * 111.2, (a[1] - b[1]) * 73.2)


def hospitals():
    coords = {x["nofinesset"]: point(x["coord"]) for x in export("finess")
              if x["nofinesset"] in NAMES}
    with tempfile.TemporaryDirectory() as folder:
        archive = Path(folder) / "sae.7z"
        data = download(SAE)
        if hashlib.sha256(data).hexdigest() != SHA256:
            raise ValueError("DREES archive changed, review before refreshing")
        archive.write_bytes(data)

        def table(name):
            raw = subprocess.check_output(["tar", "-xOf", archive, "*/Bases CSV ancienne casse/" + name + "_2025r.csv"])
            return [r for r in csv.DictReader(io.StringIO(raw.decode("latin1")), delimiter=";")
                    if r["FI"] in NAMES]

        auth = {r["FI"]: r for r in table("URGENCES")}
        visits = table("URGENCES2")
        response = {r["FI"]: r for r in table("SMURSAMU")}

    for fi, name in NAMES.items():
        a = auth[fi]
        selected = [r for r in visits if r["FI"] == fi]
        expected = sorted(t for t in ("GEN", "PED") if a["AUT" + t] == "1")
        lat, lon = coords[fi]
        if (not expected or a["AUTSU"] != "1" or km(coords[fi], CENTER) > 12
                or sorted(r["URG"] for r in selected) != expected
                or any(int(r["PASSU"]) <= 0 for r in selected)):
            raise ValueError(fi)
        mobile = response.get(fi, {})
        yield dict(id="finess-" + fi, name=name, lat=lat, lon=lon, kind="hospital",
                   capacity=sum(int(r["PASSU"]) for r in selected),
                   samu=mobile.get("SAMU") == "1", smur=mobile.get("SMUR") == "1",
                   pediatric="PED" in expected, pediatricOnly=expected == ["PED"], emergency=True)


def tokens(name):
    plain = unicodedata.normalize("NFD", name.lower()).encode("ascii", "ignore").decode()
    return set(re.findall("[a-z]{3,}", plain)) - set(
        "des metro gare rer ligne les saint paris porte pont sur sous rue place mairie".split())


def aeds():
    stations = [(point(r["geo_point_2d"]), tokens(r["nom_gares"])) for r in export(STATIONS)]
    seen = set()
    for op, dataset, label, geo in (("RATP", RATP, "adr_voie", "point_geographique"),
                                    ("SNCF", SNCF, "nom_gare", "position_geographique")):
        for row in sorted(export(dataset), key=lambda r: r[label] or ""):
            if not row[geo] or not row[label] or row.get("acc_lib", "OUI") != "OUI":
                continue
            p = point(row[geo])
            if p in seen or not km(p, CENTER) <= 12:
                continue
            name = " ".join(row[label].split())
            words = tokens(name)
            if not any(words & other and km(p, q) <= 0.30 for q, other in stations):
                continue
            seen.add(p)
            lat, lon = p
            yield dict(id=f"{op.lower()}-{lat:.6f}-{lon:.6f}", name=f"{op} {name}",
                       lat=lat, lon=lon, kind="aed", capacity=0, pediatric=False, emergency=False)


if __name__ == "__main__":
    sites = [*hospitals(), *sorted(aeds(), key=lambda s: s["id"])]
    if any(sum(s["id"].startswith(prefix) for s in sites) < minimum
           for prefix, minimum in (("ratp-", 250), ("sncf-", 50))):
        raise ValueError("Unexpected AED coverage loss")
    result = dict(source="DREES / FINESS / RATP / SNCF", edition="SAE 2025 + IDF 2026–27", sites=sites)
    with tempfile.NamedTemporaryFile(dir=OUTPUT.parent, delete=False, mode="w", encoding="utf8") as f:
        json.dump(result, f, ensure_ascii=False, separators=(",", ":"), allow_nan=False)
        f.write("\n")
    Path(f.name).chmod(0o644)
    Path(f.name).replace(OUTPUT)
    print(len(sites), "sites")
