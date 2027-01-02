"""Build a self-contained, offline Paris comparison and coverage viewer."""
import argparse
import hashlib
import sqlite3
import json
import math
import os
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
BOUNDARIES = ROOT / "Build/inputs/StreetVisionParis/arrondissements.geojson"


def read(path, default):
    return json.loads(path.read_text()) if path.exists() else default


def checks(path):
    data = read(path, [])
    if isinstance(data, dict):
        data = data.get("checks", data.get("views", []))
    if isinstance(data, dict):
        return data
    return {item["key"]: item for item in data if "key" in item}


def map_data(path):
    geo = read(path, {"features": []})
    features = []
    for feature in geo.get("features", []):
        props = feature["properties"]
        number = int(props.get("c_ar", 0))
        if not 1 <= number <= 20:
            continue
        geometry = feature["geometry"]
        polys = geometry["coordinates"]
        if geometry["type"] == "Polygon":
            polys = [polys]
        elif geometry["type"] != "MultiPolygon":
            continue
        features.append({"arr": number, "name": props.get("l_aroff") or str(number),
                         "polys": polys})
    if not features:
        return []
    # Equirectangular projection scaled at the latitude of Paris.
    coords = [p for f in features for poly in f["polys"] for ring in poly for p in ring]
    sx = math.cos(math.radians(48.86))
    x0, x1 = min(p[0] for p in coords), max(p[0] for p in coords)
    y0, y1 = min(p[1] for p in coords), max(p[1] for p in coords)
    scale = min(680 / ((x1-x0)*sx), 480 / (y1-y0))
    def xy(p):
        return (round(20+(p[0]-x0)*sx*scale, 1), round(20+(y1-p[1])*scale, 1))
    result = []
    for f in features:
        paths = []
        outer = []
        for poly in f["polys"]:
            for index, ring in enumerate(poly):
                pts = [xy(p) for p in ring]
                if not pts:
                    continue
                paths.append("M" + "L".join(f"{x},{y}" for x,y in pts) + "Z")
                if index == 0:
                    outer.append(pts)
        # Find an area-weighted centroid of the largest ring.
        def area_centroid(pts):
            cross = [a[0]*b[1]-b[0]*a[1] for a,b in zip(pts,pts[1:]+pts[:1])]
            area = sum(cross)
            if abs(area) < 1e-5:
                return 0, pts[0]
            x = sum((a[0]+b[0])*c for a,b,c in zip(pts,pts[1:]+pts[:1],cross))/(3*area)
            y = sum((a[1]+b[1])*c for a,b,c in zip(pts,pts[1:]+pts[:1],cross))/(3*area)
            return abs(area), (round(x,1),round(y,1))
        center = max((area_centroid(p) for p in outer), default=(0,(0,0)))[1]
        result.append({"arr": f["arr"], "name": f["name"], "path": "".join(paths), "center": center})
    return sorted(result, key=lambda f:f["arr"])


def generate(folder, boundaries=BOUNDARIES):
    folder = Path(folder).resolve()
    poses = read(folder/"poses.json", [])
    before = checks(folder/"before/checks.json")
    after = checks(folder/"after/checks.json")
    # Locate only the addresses used in the viewer. The city index can be large.
    sites = {p.get("site") for p in poses}
    addresses = {}
    details = {}
    building_names = {}
    database = folder/"ParisBuildings.sqlite"
    if database.is_file():
        conn = sqlite3.connect(database.as_uri()+"?mode=ro", uri=True)
        try:
            for site in sites:
                labels=conn.execute("""SELECT DISTINCT l.text,l.source,l.status
                    FROM labels l JOIN walls w ON l.wall_id=w.id
                    WHERE w.key=? AND l.kind='building' AND l.status IN ('inside','spatial')
                    ORDER BY l.status,l.text""",(site,))
                building_names[site]=[dict(name=n,source=src,match=how) for n,src,how in labels]
        finally:
            conn.close()
    unsure = {}
    for r in read(folder/"sign-conflicts.json",{}).get("conflicts",[]):
        if r["key"] in sites:
            unsure.setdefault(r["key"],[]).append(r["inscription"])
    earlier=folder.parent/"ground"
    frozen=earlier!=folder and (earlier/"poses.json").exists() and poses==read(earlier/"poses.json",[])
    old=checks(earlier/"after/checks.json") if frozen else {}
    path = folder/"ParisStreetVision.jsonl"
    if path.exists():
        with path.open() as stream:
            for line in stream:
                row = json.loads(line)
                if row.get("key") in sites:
                    addresses[row["key"]] = row.get("address", "")
                    details[row["key"]] = dict(basis=row.get("basis","photo"),names=building_names.get(row["key"],[]),unsure=unsure.get(row["key"],[]),skin=row.get("skin",row.get("wall","")),
                        signs=[dict(text=op["inscription"],source=op.get("signSource","")) for op in row.get("openings",[]) if op.get("inscription")])
    frames = []
    def unchanged(path,expected):
        return path.is_file() and hashlib.sha256(path.read_bytes()).hexdigest()==expected
    for p in poses:
        key = p.get("key","")
        if not re.fullmatch(r"arr\d{2}-(front|street)", key):
            continue
        images = {}
        for label, name in (("photo",f"photo-{key}.jpg"),
                            ("before",f"before/game-{key}.png"),
                            ("after",f"after/game-{key}.png")):
            if (folder/name).is_file():
                images[label] = name
        if not images:
            continue
        check = after.get(key)
        first=earlier/f"after/game-{key}.png"
        previous=("../ground/after/"+first.name if first.is_file() and key in old and old[key].get("ready")
                  and check and old[key].get("photo")==check.get("photo")
                  and unchanged(first,old[key].get("capture")) else None)
        prior = before.get(key)
        for tag, pair in (("before", prior), ("after", check)):
            if pair and (not unchanged(folder/f"photo-{key}.jpg",pair["photo"])
                         or not unchanged(folder/tag/f"game-{key}.png",pair["capture"])):
                raise ValueError(f"Reference or {tag} render changed for {key}")
        frames.append({k:p.get(k) for k in ("key","site","arr","street","point","eye","aim","fov","source","retail","pool")}
                      | {"previous":previous, "detail":details.get(p.get("site"),{}),"address": p.get("address") or addresses.get(p.get("site")) or "",
                         "images":images, "verified":bool(check and check.get("ready") and
                                                       ("before" not in images or (prior and prior.get("ready")))),
                         "check":check or {}, "beforeCheck":prior or {}})
    coverage = read(folder/"coverage.json", {})
    stage=(folder/"coverage.json").resolve().parent
    prior={}
    if (stage/"growth/growth-manifest.json").is_file():
        survey=os.environ.get("PARIS_SURVEY_ROOT")
        baseline=Path(survey)/"baseline" if survey else stage.parent/"release"
        previous=read(baseline/"coverage.json",{}).get("arrondissements",{})
        districts=coverage.get("arrondissements",{})
        if previous and previous.keys()==districts.keys() and all(
                previous[n]["edges"]==districts[n]["edges"] for n in previous):
            prior={n:v["compiled"] for n,v in previous.items()}
    retail=bool(poses and poses[0].get("retail"))
    growth=(folder/"growth-manifest.json").exists()
    more="../compare.html" if retail or growth else "shops/compare.html" if (folder/"shops/after/checks.json").exists() else None
    payload = {"retail":retail,"growth":growth,"prior":prior,"newViews":(folder/"growth/compare.html").exists(),
               "more":more,"finder":(folder/"finder.html").is_file(),"frames":frames,"districts":map_data(boundaries),
               "stats":coverage.get("arrondissements",{}),"totals":coverage.get("totals",{})}
    template = Path(__file__).with_suffix(".html").read_text()
    data = json.dumps(payload, ensure_ascii=False, separators=(",",":"), allow_nan=False).replace("<","\\u003c")
    (folder/"compare.html").write_text(template.replace("__PARIS_DATA__",data))
    return folder/"compare.html"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--boundaries", type=Path, default=BOUNDARIES)
    args = parser.parse_args()
    print(generate(args.folder, args.boundaries))
