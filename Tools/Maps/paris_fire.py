#!/usr/bin/env python3
"""Rebuild ParisFire.json from the pinned Interior Ministry archive. See docs/PARIS-FIRE.md."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import urllib.request
import xml.etree.ElementTree as ET
import zipfile

OUTPUT = Path(__file__).resolve().parents[2] / "Assets/StreamingAssets/Regions/ParisFire.json"
URL = ("https://static.data.gouv.fr/resources/liste-des-casernes-a-paris-et-dans-les-departements-"
       "de-la-petite-couronne-551678/b523181e-5749-40e5-a8f4-871c511e5fdd/20160115-164054/"
       "bb47b645570f57bfc7239a6b7c55ed875331e6c03501eade14f653063a160e.zip")
SHA256 = "f1bb47b645570f57bfc7239a6b7c55ed875331e6c03501eade14f653063a160e"

# Reviewed territorial centres in the BSPP 2024 roster and 2025 map.
PARIS = frozenset("""
BLAN MALA BITC LAND MTMA BSLT DAUP AUTE MENI CHAR PARM CHTO CHLY GREN PLAI
PROY CHPT POIS COBI ROUS SEVI STHO NATI MASS
""".split())
SUBURBS = frozenset("""
MTRL BOND BLME DRAN LACO PANT AUBE STDE STOU GENN ASNI COBE LEVA CBVE NANT
STCL MEUD BOUL ISSY CLAM PLCL MTGE BGLR VIMB VINC NOGT MALF CRET VIJF RUNG PUTX
""".split())
DISPLAY = {
    "ASNI": "Asnières-sur-Seine", "BLME": "Le Blanc-Mesnil", "BOUL": "Boulogne",
    "CBVE": "Courbevoie-La Défense", "CHTO": "Château-d’Eau", "ISSY": "Issy-les-Moulineaux",
    "MALF": "Maisons-Alfort", "MASS": "Masséna", "MENI": "Ménilmontant",
    "NATI": "Nativité", "NOGT": "Nogent-sur-Marne", "PROY": "Port-Royal",
    "SEVI": "Sévigné", "STCL": "Saint-Cloud", "STDE": "Saint-Denis",
    "STHO": "Saint-Honoré", "STOU": "Saint-Ouen", "CRET": "Créteil", "BGLR": "Bourg-la-Reine",
}


def build(archive):
    if hashlib.sha256(archive).hexdigest() != SHA256:
        raise ValueError("Unreviewed archive. Check source revision before updating.")
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        root = ET.fromstring(z.read("Bspp.kml"))
    sites = {}
    for point in root.findall(".//{*}Placemark"):
        fields = {item.get("name"): item.text for item in point.findall(".//{*}SimpleData")}
        code = fields["CS"]
        if code not in PARIS | SUBURBS:
            continue
        lon, lat = map(float, point.findtext(".//{*}coordinates").split(",")[:2])
        if code in sites or not (48.74 < lat < 48.97 and 2.17 < lon < 2.53):
            raise ValueError(f"Duplicate or misplaced station {code}")
        sites[code] = dict(id="bspp-" + code.lower(),
                           name=DISPLAY.get(code, fields["DENO_CS"].title()),
                           lat=round(lat, 6), lon=round(lon, 6), kind="fire",
                           capacity=0, pediatric=False, emergency=False)
    if sites.keys() != PARIS | SUBURBS:
        raise ValueError("Incomplete station roster")
    # Annual report 2024, PDF pp. 18 and 53. SAV alone excludes road rescue.
    return dict(source="BSPP", edition="2024", interventions=474053, fires=9147,
                medicalShare=392309 / 474053, population=7000000,
                sites=[sites[key] for key in sorted(sites)])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, help="Use a local copy of the source ZIP")
    parser.add_argument("--check", action="store_true", help="Compare without writing")
    args = parser.parse_args()
    if args.archive:
        archive = args.archive.read_bytes()
    else:
        with urllib.request.urlopen(URL, timeout=60) as response:
            archive = response.read()
    data = build(archive)
    raw = (json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode()
    if args.check:
        if OUTPUT.read_bytes() != raw:
            raise SystemExit("Packaged file differs from reviewed source")
    else:
        OUTPUT.write_bytes(raw)
    print(f"{len(PARIS)} Paris and {len(SUBURBS)} suburban stations, {len(raw)} bytes")


if __name__ == "__main__":
    main()
