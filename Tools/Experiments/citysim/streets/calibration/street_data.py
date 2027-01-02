"""Supply, access and commercial stops for a common Nov–Dec Paris morning."""

import gzip
import json
import sqlite3
import unicodedata
from urllib.request import urlopen

import numpy as np
import shapely as geo
from pyproj import Transformer
from scipy.spatial import cKDTree

from ...gtfs.census import digest
from .. import ROOT
from ..routing import roads
from ..traffic import read
from . import od
from .network_fit import LATER, OUTPUT
from .observations import DAYS

FOLDER = OUTPUT / "operations"
IGN = ROOT.parents[2] / "inputs/StreetVisionParis/attributes/B-75.gpkg"
DATES = DAYS[-2:] + LATER
SOURCES = {
    "works": "chantiers-perturbants",
    "zone": "ztl",
    "pedestrian": "aires-pietonnes",
    "shared": "zones-de-rencontre",
    "road": "referentiel-comptages-routiers",
    "parking": "stationnement-sur-voie-publique-emprises",
    "signals": "signalisation-tricolore",
    "construction": "chantiers-a-paris",
    "streets": "plan-de-voirie-chaussees",
}
COLUMNS = {
    "parking": "regpri,regpar,typsta,nomvoie,plarel,placal,lon,lar,geo_point_2d",
    "signals": "lib_ouvrag,lib_regime,lib_voie,lib_lumina,geo_point_2d",
}
PARIS = "https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/"
project = Transformer.from_crs(4326, 2154, always_xy=True)
unproject = Transformer.from_crs(2154, 4326, always_xy=True)


def fetch(offline):
    FOLDER.mkdir(exist_ok=True)
    manifest = {}
    for k, name in SOURCES.items():
        path = FOLDER / (k + ".json.gz")
        url = PARIS + name + "/exports/json" + ("?select=" + COLUMNS[k] if k in COLUMNS else "")
        if not path.exists():
            if offline:
                raise FileNotFoundError(path)
            with urlopen(url, timeout=150) as f:
                raw = f.read()
            if raw.startswith(b"\x1f\x8b"):
                raw = gzip.decompress(raw)
            if not json.loads(raw):
                raise ValueError(name)
            path.write_bytes(gzip.compress(raw, compresslevel=2, mtime=0))
        manifest[k] = [url, digest(path)]
    manifest["IGN"] = [IGN.name, digest(IGN)]
    path = FOLDER / "sources.json"
    if offline and path.exists() and json.loads(path.read_text()) != manifest:
        raise ValueError("Cached operations sources differ from the saved manifest")
    path.write_text(json.dumps(manifest, indent=2))


def records(k):
    with gzip.open(FOLDER / (k + ".json.gz")) as f:
        return json.load(f)


def active(row):
    return bool(
        row.get("date_debut")
        and row.get("date_fin")
        and row["date_debut"] <= min(DATES)
        and row["date_fin"] >= max(DATES)
    )


def polygons(rows):
    geom = geo.from_geojson([json.dumps(x["geo_shape"]["geometry"]) for x in rows])
    return geo.transform(geom, lambda xy: np.column_stack(project.transform(xy[:, 0], xy[:, 1])))


def contains(polys, xy):
    i, _ = geo.STRtree(polys).query(geo.points(xy), predicate="within")
    return np.bincount(i, minlength=len(xy)) > 0


def points(rows):
    lon, lat = zip(*[(x["geo_point_2d"]["lon"], x["geo_point_2d"]["lat"]) for x in rows])
    return np.column_stack(project.transform(lon, lat))


def shapes(db, table, cols, where):
    rows = db.execute(f"SELECT geometrie,{cols} FROM {table} WHERE {where}").fetchall()
    # GeoPackage headers have optional XY/Z/M envelopes before the WKB.
    return geo.force_2d(
        geo.from_wkb([b[8 + (0, 32, 48, 48, 64)[(b[3] >> 1) & 7] :] for b, *_ in rows])
    ), [x[1:] for x in rows]


def match_ign(db, p, unit):
    lines, rows = shapes(
        db,
        "troncon_de_route",
        "importance,nombre_de_voies,largeur_de_chaussee,sens_de_circulation,reserve_aux_bus,acces_vehicule_leger,prive,position_par_rapport_au_sol",
        "etat_de_l_objet='En service' AND sens_de_circulation!='Sans objet' AND nature NOT IN ('Sentier','Escalier','Chemin')",
    )
    at = geo.points(p)
    left, right = geo.STRtree(lines).query(at, predicate="dwithin", distance=16)
    part = lines[right]
    along = geo.line_locate_point(part, at[left])
    vector = geo.get_coordinates(geo.line_interpolate_point(part, along + 3)) - geo.get_coordinates(
        geo.line_interpolate_point(part, np.maximum(0, along - 3))
    )
    cos = (vector * unit[left]).sum(1) / np.maximum(0.1, np.linalg.norm(vector, axis=1))
    distance = geo.distance(part, at[left])
    score = distance + 18 * (1 - abs(cos))
    order = np.lexsort((score, left))
    _, idx = np.unique(left[order], return_index=True)
    j = order[idx]
    j = j[abs(cos[j]) > 0.75]
    out = np.zeros((len(p), 9))
    for k in j:
        imp, n, width, direction, bus, access, private, level = rows[right[k]]
        forward = "Sens direct" if cos[k] > 0 else "Sens inverse"
        out[left[k]] = [
            int(imp),
            n or 0,
            width or 0,
            direction == "Double sens",
            direction not in ("Double sens", forward),
            bus in ("Double sens", forward),
            access not in ("Libre", "A péage") or bool(private),
            level != "0",
            1,
        ]
    return out


def normalized(s):
    return "".join(x for x in unicodedata.normalize("NFD", s.casefold()) if x.isalnum())


def context(offline=False):
    fetch(offline)
    r = roads()
    od.apply_links(r, read(od.FOLDER / "independent.npz").changes)
    xy = np.column_stack(project.transform(r.pos[:, 1], r.pos[:, 0]))
    mask = (abs(r.pos[r.src, 0] - 48.855) < 0.08) & (abs(r.pos[r.src, 1] - 2.35) < 0.15)
    edges = np.flatnonzero(mask & (r.lanes > r.bus))
    start, end = xy[r.src[edges]], xy[r.dst[edges]]
    segment = geo.linestrings(np.stack([start, end], axis=1))
    mid = (start + end) / 2
    unit = (end - start) / np.maximum(1, np.linalg.norm(end - start, axis=1))[:, None]
    with sqlite3.connect(f"file:{IGN}?mode=ro", uri=True) as db:
        ign = match_ign(db, mid, unit)
        hubs, _ = shapes(db, "zone_d_activite_ou_d_interet", "nature", "nature='Zone industrielle'")
    print("IGN matches", ign[:, -1].sum(), len(edges), flush=True)
    zone = polygons(records("zone"))
    inside = contains(geo.buffer(zone, -12), xy)
    ztl = contains(geo.buffer(zone, -12), mid)
    ped = contains(
        polygons(
            [x for x in records("pedestrian") if (x["paru_bovp"] or "9999")[:10] <= min(DATES)]
        ),
        mid,
    )
    shared = contains(
        polygons([x for x in records("shared") if (x["first_date_arr"] or "9999") <= min(DATES)]),
        mid,
    )
    parking = [x for x in records("parking") if x["geo_point_2d"]]
    bays = points([x for x in parking if x["regpri"] == "LIVRAISON"])
    lamps = points(
        [
            x
            for x in records("signals")
            if x["geo_point_2d"] and (x["lib_lumina"] or "").startswith("Phare ")
        ]
    )
    counts = []
    for pts in [lamps, bays, points(parking)]:
        tree = cKDTree(pts)
        counts.extend(
            tree.query_ball_point(p, d, return_length=True)
            for d, p in [(17, end), (55, mid), (150, mid)]
        )
    counts = np.column_stack(counts)
    work = [
        x
        for x in records("construction")
        if x["geo_shape"] and active(x) and "EMPRISE_CHAUSSEE" in (x["localisation_detail"] or [])
    ]
    i, j = geo.STRtree(polygons(work)).query(segment, predicate="dwithin", distance=2)
    sites = np.bincount(i, minlength=len(edges))
    works = [x for x in records("works") if x["geo_shape"] and active(x)]
    i, j = geo.STRtree(polygons(works)).query(segment, predicate="dwithin", distance=4)
    names = json.loads((ROOT / "names.json").read_text())
    closed = np.zeros(len(edges), bool)
    rest = closed.copy()
    match = {}
    for a, b in zip(i, j):
        row = works[b]
        name = normalized(names[r.label[edges[a]]]).replace("ruedelafayette", "ruelafayette")
        street = normalized(row["voie"] or "").replace("ruedelafayette", "ruelafayette")
        if not name or name not in street:
            continue
        if row["impact_circulation"] in ("BARRAGE_TOTAL", "IMPASSE"):
            closed[a] = True
            match.setdefault(row["identifiant"], []).append(int(edges[a]))
        elif row["impact_circulation"] in ("RESTREINTE", "SENS_UNIQUE"):
            rest[a] = True
    print(
        "Closure matches",
        match,
        "construction",
        len(work),
        "signals",
        len(lamps),
        "bays",
        len(bays),
        flush=True,
    )
    # Approach supply: estimate the relative share at competing junctions,
    # with the existing 50% light cycle as the reference.
    lanes = (r.lanes - r.bus).astype(float)
    flow = lanes[edges]
    arms = np.bincount(r.dst[edges], weights=flow, minlength=len(xy))[r.dst[edges]]
    lit = (r.control[edges] == 1) & (counts[:, 0] > 0)
    share = (flow / np.maximum(1, arms)).clip(0.30, 0.70)
    factor = np.where(lit, 1 + 0.55 * (share - 0.5), 1.0)
    factor *= np.where((sites > 0) | rest, 0.86, 1.0)
    factor *= np.where(shared, 0.8, 1.0)
    # Preserve OSM lane assignments when IGN's one-way direction disagrees.
    compatible = (ign[:, 8] > 0) & (ign[:, 4] == 0) & (ign[:, 1] > 0)
    usable = ign[:, 1] / (1 + ign[:, 3])
    factor *= np.where(compatible, 1 + 0.18 * (usable / flow - 1).clip(-0.5, 1), 1.0)
    factor = np.where(np.isin(r.kind[edges], [0, 1, 5, 6]), 1.0, factor)
    # Full barricades and dead ends exclude through routes. A pedestrian
    # polygon needs corroboration by restricted access in the IGN layer.
    blocked = closed | (ped & (ign[:, 6] > 0))
    extra = np.column_stack((ign, counts, ztl, ped, shared, sites, rest, closed, share, factor))
    np.savez(
        FOLDER / "context.npz",
        edges=edges,
        extra=extra,
        xy=xy,
        mid=mid,
        unit=unit,
        blocked=edges[blocked],
        closed=edges[closed],
        zone=edges[ztl],
        inside=inside,
        bays=bays,
        hubs=geo.get_coordinates(geo.centroid(hubs)),
        factors=factor,
        road=digest(ROOT / "roads.npz"),
        matches=json.dumps(match),
    )
