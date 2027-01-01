"""Compile physical properties for each eligible street-facing Paris wall.

Read the municipal inventories made by paris_inventory.py, then spatially match
the APUR and Overture building layers. No model requests.
"""

from __future__ import annotations

import collections
import gzip
import json
import time

import numpy as np
import pyarrow.parquet as pq
import requests
import shapely as shp
from draw import ROOT, R, Z, digest
from paris_inventory import OUTPUT, districts

STORE = OUTPUT / "attributes"
APUR = "https://carto2.apur.org/apur/rest/services/OPENDATA/EMPRISE_BATIE_PARIS/MapServer/0"
APUR_FIELDS = (
    "OBJECTID,n_sq_eb,an_const,an_rehab,c_perconst,h_med,h_moy,h_min,h_max,c_morpho,"
    "c_tissu,c_toiture_mat,c_forme_toit,b_terrasse,m2_tuile,m2_autre,m2_mineral,m2_vegetal,"
    "m2_penteinf10,m2_planchers,Shape_Area"
)
EDITION = "2026-12-16.0"
ATLAS = ROOT / "Build/inputs/LiveAtlas" / EDITION


def download_apur():
    STORE.mkdir(parents=True, exist_ok=True)
    client = requests.Session()
    client.headers["User-Agent"] = "Tidehaven Paris municipal survey importer/1.0"

    def fetch(**params):
        for attempt in range(4):
            try:
                response = client.get(APUR + "/query", params=params, timeout=95)
                response.raise_for_status()
                data = response.json()
                if "error" in data:
                    raise ValueError(data["error"])
                return data
            except (ValueError, requests.RequestException):
                if attempt == 3:
                    raise
                time.sleep(3**attempt)

    manifest = STORE / "apur_pages.json"
    if not manifest.exists():
        count = fetch(f="json", where="1=1", returnCountOnly="true")["count"]
        manifest.write_text(
            json.dumps(
                {"source": APUR, "count": count, "page": 3000, "fields": APUR_FIELDS}
            )
        )
    info = json.loads(manifest.read_text())
    for start in range(0, info["count"], info["page"]):
        file = STORE / f"apur-{start}.geojson.gz"
        if file.exists():
            continue
        data = fetch(
            f="geojson",
            where="1=1",
            outFields=APUR_FIELDS,
            orderByFields="OBJECTID ASC",
            resultOffset=start,
            resultRecordCount=info["page"],
            outSR=4326,
            geometryPrecision=7,
        )
        n = len(data["features"])
        if n != min(info["page"], info["count"] - start):
            raise ValueError((start, n))
        tmp = file.with_suffix(".tmp")
        tmp.write_bytes(
            gzip.compress(
                json.dumps(data, ensure_ascii=False, separators=(",", ":")).encode(),
                compresslevel=2,
                mtime=0,
            )
        )
        tmp.replace(file)
        print(file.name, n, flush=True)
        time.sleep(0.15)


def download_overture():
    """Only request intersecting row groups and selected fields from the pinned public edition."""
    import pyarrow as pa
    from pyarrow import fs

    path = STORE / f"overture-{EDITION}.parquet"
    if path.exists():
        return
    xmin, ymin, xmax, ymax = shp.union_all(districts()).buffer(0.0005).bounds

    def intersects(l, b, r, t):
        return (l < xmax) & (r > xmin) & (b < ymax) & (t > ymin)

    cols = [
        "id",
        "geometry",
        "bbox",
        "names.primary",
        "height",
        "min_height",
        "is_underground",
        "num_floors",
        "subtype",
        "class",
        "facade_color",
        "facade_material",
        "roof_material",
        "roof_shape",
        "roof_color",
        "roof_height",
    ]
    tables = []
    for file in sorted(ATLAS.glob("*.json")):
        item = json.loads(file.read_text())
        if "bbox" not in item or not intersects(*item["bbox"]):
            continue
        url = item["assets"]["aws"]["href"].replace(
            "https://overturemaps-us-west-2.s3.us-west-2.amazonaws.com/",
            "overturemaps-us-west-2/",
        )
        p = pq.ParquetFile(
            url,
            filesystem=fs.S3FileSystem(
                anonymous=True, region="us-west-2", request_timeout=60
            ),
            pre_buffer=True,
        )
        groups = []
        axes = ("xmin", "ymin", "xmax", "ymax")
        for i in range(p.num_row_groups):
            metadata = p.metadata.row_group(i)
            bounds = [
                getattr(
                    metadata.column(p.schema.names.index(axis)).statistics, axis[1:]
                )
                for axis in axes
            ]
            if intersects(*bounds):
                groups.append(i)
        print("Reading", len(groups), "intersecting Overture blocks", flush=True)
        table = p.read_row_groups(groups, columns=cols)
        bbox = table["bbox"].combine_chunks()
        mask = intersects(*[bbox.field(axis).to_numpy() for axis in axes])
        tables.append(table.filter(mask))
    result = pa.concat_tables(tables)
    tmp = path.with_suffix(".tmp")
    pq.write_table(result, tmp, compression="zstd")
    tmp.replace(path)
    print(path, len(result), flush=True)


def project_ll(points):
    lon, lat = points.T
    return 4088 + R * np.column_stack(
        (np.radians(lon - 2.326), np.arcsinh(np.tan(np.radians(lat))) - Z)
    )


def repair(shapes):
    valid = shp.is_valid(shapes)
    shapes[~valid] = shp.make_valid(shapes[~valid])
    return shapes


def apur():
    """Each page is ordered by OBJECTID. Reject partial or changing service responses."""
    info = json.loads((STORE / "apur_pages.json").read_text())
    attrs = []
    shapes = []
    for page in range(0, info["count"], info["page"]):
        with gzip.open(STORE / f"apur-{page}.geojson.gz") as src:
            records = json.load(src)["features"]
        geoms = shp.from_geojson(
            [json.dumps(f["geometry"]) if f["geometry"] else None for f in records]
        )
        shapes.extend(geoms)
        attrs.extend(f["properties"] for f in records)
    if (
        len({r["OBJECTID"] for r in attrs}) != info["count"]
        or len(attrs) != info["count"]
    ):
        raise ValueError("APUR pagination mismatch")
    return repair(shp.transform(np.array(shapes), project_ll)), attrs


def overture():
    data = pq.read_table(STORE / f"overture-{EDITION}.parquet")
    keep = np.array([not v for v in data["is_underground"].to_pylist()])
    data = data.filter(keep)
    shapes = shp.from_wkb(data["geometry"].to_numpy())
    return repair(shp.transform(shapes, project_ll)), data.drop(
        ["geometry", "bbox", "is_underground"]
    ).to_pylist()


def targets():
    fields = ["key", "left", "right", "normal", "h", "building", "piece"]
    return [
        {k: row[k] for k in fields}
        for name in ("inventory_paris", "inventory_world")
        for line in (OUTPUT / (name + ".jsonl")).open()
        if (row := json.loads(line))
    ]


def probes(sites):
    # Five lateral probes, each sampled 0.65, 1.65 and 3 metres inside the
    # wall. This avoids assigning the neighbouring parcel or a rear wing.
    a, b, n = (np.array([s[k] for s in sites]) for k in ["left", "right", "normal"])
    segment = b - a
    across = np.array([0.11, 0.3, 0.5, 0.7, 0.89])
    depth = np.array([0.65, 1.65, 3])
    coords = (
        a[:, None, None, :]
        + segment[:, None, None, :] * across[None, :, None, None]
        - n[:, None, None, :] * depth[None, None, :, None]
    )
    return coords


def assign(sites, shapes, attrs):
    search = shp.STRtree(shapes)
    mapping = {}
    hist = collections.Counter()
    for start in range(0, len(sites), 4096):
        batch = sites[start : start + 4096]
        samples = probes(batch)
        hits, feature = search.query(
            shp.points(samples.reshape((-1, 2))), predicate="within"
        )
        pairs, points = np.unique(
            (hits // 15) * len(shapes) + feature, return_counts=True
        )
        wall, piece = np.divmod(pairs, len(shapes))
        # A high aggregate vote plus majority support near the façade. All
        # sampled points must support a single clear winner in ambiguous splits.
        near = (hits % 3) != 2
        matched = np.bincount(
            np.searchsorted(pairs, (hits[near] // 15) * len(shapes) + feature[near]),
            minlength=len(pairs),
        )
        merit = points + matched
        order = np.lexsort((piece, -merit, wall))
        _, first = np.unique(wall[order], return_index=True)
        which = order[first]
        second = order[np.minimum(first + 1, len(order) - 1)]
        margins = np.where(
            (first < len(order) - 1) & (wall[which] == wall[second]),
            merit[which] - merit[second],
            merit[which],
        )
        for index in which[
            (points[which] >= 9) & (matched[which] >= 6) & (margins >= 5)
        ]:
            row = batch[wall[index]]
            mapping[row["key"]] = (attrs[piece[index]], int(points[index]))
            hist[int(points[index])] += 1
    return mapping, hist


def match_layer(name, loader):
    sites = targets()
    shapes, attrs = loader()
    mapping, hist = assign(sites, shapes, attrs)
    temp = STORE / f"{name}_matched.tmp"
    with temp.open("w") as stream:
        for k, (v, n) in mapping.items():
            stream.write(
                json.dumps(
                    [k, v, n],
                    ensure_ascii=False,
                    separators=(",", ":"),
                    allow_nan=False,
                )
                + "\n"
            )
    temp.replace(STORE / f"{name}_matched.jsonl")
    print(name, len(attrs), len(mapping), hist, flush=True)


IGN_EDITION = "BDTOPO_3-5_TOUSTHEMES_GPKG_LAMB93_D075_2026-09-15"
IGN_URL = f"https://data.geopf.fr/telechargement/download/BDTOPO/{IGN_EDITION}/{IGN_EDITION}.7z"


def download_ign():
    """Fetch the Paris department only, then stream just its GeoPackage to the cache."""
    import subprocess

    gpkg = STORE / "B-75.gpkg"
    if gpkg.exists():
        return
    archive = STORE / (IGN_EDITION + ".7z")
    if not archive.exists():
        with requests.get(IGN_URL, stream=True, timeout=95) as response:
            response.raise_for_status()
            tmp = archive.with_suffix(".download")
            with tmp.open("wb") as out:
                for block in response.iter_content(2**20):
                    out.write(block)
            tmp.replace(archive)
    tmp = gpkg.with_suffix(".tmp")
    with tmp.open("wb") as stream:
        subprocess.run(["bsdtar", "-xOf", archive, "*.gpkg"], stdout=stream, check=True)
    tmp.replace(gpkg)


def ign():
    import sqlite3

    from pyproj import Transformer

    to_l93 = Transformer.from_crs(4326, 2154, always_xy=True)
    to_ll = Transformer.from_crs(2154, 4326, always_xy=True)
    limit = shp.transform(
        shp.union_all(districts()), lambda xy: np.stack(to_l93.transform(*xy.T), axis=1)
    ).buffer(65)
    shp.prepare(limit)
    l, b, r, t = limit.bounds
    attr_keys = [
        "cleabs",
        "usage_1",
        "nombre_d_etages",
        "materiaux_des_murs",
        "materiaux_de_la_toiture",
        "hauteur",
        "appariement_fichiers_fonciers",
        "identifiants_rnb",
    ]
    joins = ",".join(attr_keys)
    with sqlite3.connect(f"file:{STORE / 'B-75.gpkg'}?mode=ro", uri=True) as db:
        if db.execute(
            "select srs_id from gpkg_geometry_columns where table_name='batiment'"
        ).fetchone() != (2154,):
            raise ValueError("IGN CRS mismatch")
        records = db.execute(
            f"""select geometrie,{joins} from batiment b
                join rtree_batiment_geometrie g on g.id=b.fid
                where g.minx<? and g.maxx>? and g.miny<? and g.maxy>?
                and etat_de_l_objet='En service' and construction_legere=0 order by b.fid""",
            (r, l, t, b),
        ).fetchall()
    # GeoPackageBinary header followed by optional envelope and ordinary WKB.
    geom = shp.from_wkb(
        [p[8 + (0, 32, 48, 48, 64)[(p[3] >> 1) & 7] :] for p, *_ in records]
    )
    valid = shp.intersects(limit, geom)
    props = [
        dict(zip(attr_keys, r[1:], strict=True))
        for r, take in zip(records, valid, strict=True)
        if take
    ]
    shapes = shp.transform(
        geom[valid], lambda p: project_ll(np.stack(to_ll.transform(*p.T), axis=1))
    )
    return repair(shapes), props


PERIODS = {
    1: "pre-1800",
    2: "1801-1850",
    3: "1851-1914",
    5: "1915-1939",
    6: "1940-1967",
    7: "1968-1975",
    8: "1976-1981",
    9: "1982-1989",
    10: "1990-1999",
    11: "2000-2007",
    12: "2008+",
}
ROOFS = {1: "flat", 2: "gabled", 3: "gabled", 4: "mansard"}
USAGE = {
    "Résidentiel": "residential",
    "Commercial et services": "commercial",
    "Industriel": "industrial",
    "Sportif": "sports",
    "Religieux": "religious",
    "Agricole": "agricultural",
    "Annexe": "outbuilding",
}
# Cerema Dmatgm and Dmatto codes describe potentially mixed materials. A stone
# structure need not have exposed stone. The player may use it as a weak prior.
WALLS = {
    "1": "stone",
    "2": "stone",
    "3": "concrete",
    "4": "brick",
    "5": "concrete_block",
    "6": "wood",
}
COVERS = {"1": "tiles", "2": "slate", "3": "zinc", "4": "concrete"}
SOURCES = {
    "A": {
        "name": "Apur, Emprise Bâtie Paris",
        "url": APUR,
        "metadata": "https://geocatalogue.apur.org/catalogue/srv/fre/catalog.search#/metadata/28f07fd4-937b-4489-9331-90b4602d8cab",
        "license": "ODbL 1.0",
    },
    "I": {
        "name": "IGN BD TOPO 3.5 Paris, September 2026",
        "url": IGN_URL,
        "metadata": "https://data.geopf.fr/annexes/ressources/documentation/DC_BDTOPO_3-5.pdf",
        "materials": "https://doc-datafoncier.cerema.fr/doc/guide/ff/dmatgm-dmatto-materiaux-des-murs-et-des-toits",
        "license": "Licence Ouverte 2.0",
    },
    "O": {
        "name": "Overture Maps, Buildings " + EDITION,
        "url": "https://stac.overturemaps.org/"
        + EDITION
        + "/buildings/building/collection.json",
        "license": "ODbL 1.0",
    },
}


def good_height(value):
    return round(value, 2) if value and 2.5 <= value <= 400 else None


def colour(value):
    import re

    return (
        "#" + value[-6:].upper()
        if value and re.fullmatch("#?[A-Fa-f0-9]{6}", value)
        else None
    )


def materials(code, values):
    return sorted({values[c] for c in (code or "") if c in values})


def merge(site, apur_row, ign_row, ov_row):
    a, _na = apur_row
    i, ni = ign_row
    o, no = ov_row
    item = {"key": site["key"], "h": round(site["h"], 2)}
    # A spatial match is not a certification. Keep coverage and source IDs in
    # the local audit files. Restrict transferred tax-roll details to reliable
    # building correspondences and prefer explicit façade tags when available.
    source = "".join(k for k, data in (("A", a), ("I", i), ("O", o)) if data)
    if source:
        item["source"] = source
    if a:
        item["period"] = PERIODS.get(a["c_perconst"])
        if 500 <= (a["an_const"] or 0) <= 2026:
            item["year"] = int(a["an_const"])
        if 1500 <= (a["an_rehab"] or 0) <= 2026:
            item["rehab"] = int(a["an_rehab"])
    conf = i.get("appariement_fichiers_fonciers") or ""
    tax = bool(
        conf
        and ni >= 12
        and float(conf.split()[-1]) >= (0.8 if conf.startswith("C") else 0.6)
    )
    eave = good_height(i.get("hauteur"))
    median = good_height(a.get("h_med"))
    overture_height = good_height(o.get("height"))
    if eave:
        item["eave"] = eave
    # APUR measures roof elevation relative to terrain. IGN is gutter height,
    # so a below-gutter median can expose an adjacent wing or other mismatch.
    if median and eave and median < eave - 2:
        median = None
    if overture_height and eave and overture_height < eave - 2:
        overture_height = None
    if (
        overture_height
        and median
        and abs(overture_height - median) > max(5, median * 0.28)
    ):
        overture_height = None
    if overture_height or median:
        item["height"] = overture_height or median
        item["height_src"] = "O" if overture_height else "A"
    floor_options = []
    for src, count in [
        ("O", o.get("num_floors")),
        ("I", i.get("nombre_d_etages") if tax else None),
    ]:
        if not count or not 1 <= count <= 120:
            continue
        h = eave or item.get("height")
        if h and not (2.1 * count - 1.0 <= h <= 5.5 * count + 3):
            continue
        floor_options.append((src, count))
    if floor_options:
        item["levels_src"], item["levels"] = floor_options[0]
    shape = o.get("roof_shape") or ROOFS.get(a.get("c_forme_toit"))
    if shape:
        item["roof_shape"] = shape
        item["roof_shape_src"] = "O" if o.get("roof_shape") else "A"
    roof = o.get("roof_material")
    if roof == "roof_tiles":
        roof = "tiles"
    if roof:
        item["roof_src"] = "O"
    elif tax:
        choices = materials(i.get("materiaux_de_la_toiture"), COVERS)
        if len(choices) == 1:
            roof = choices[0]
            item["roof_src"] = "I"
        elif choices:
            item["roof_mix"] = choices
    if not roof:
        # APUR "A" means other, including zinc. Do not force every unknown
        # pitched roof to zinc or every mineral surface to concrete.
        roof = {"T": "tiles", "V": "grass"}.get(a.get("c_toiture_mat"))
        if roof:
            item["roof_src"] = "A"
    item["roof_material"] = roof
    wall = o.get("facade_material")
    if wall:
        item["wall_src"] = "O"
    elif tax:
        choices = materials(i.get("materiaux_des_murs"), WALLS)
        if len(choices) == 1:
            wall = choices[0]
            item["wall_src"] = "I"
        elif choices:
            item["wall_mix"] = choices
    item["wall_material"] = wall
    item["wall_color"] = colour(o.get("facade_color"))
    item["roof_color"] = colour(o.get("roof_color"))
    item["usage"] = o.get("subtype") or USAGE.get(i.get("usage_1"))
    item["class"] = o.get("class")
    name = (o.get("names") or {}).get("primary")
    if name and no >= 12:
        item["name"] = name
    rnb = i.get("identifiants_rnb")
    if rnb and len(rnb) == 12 and rnb.isalnum() and ni >= 12:
        item["rnb"] = rnb
    return {k: v for k, v in item.items() if v is not None}


def export():
    tables = []
    files = []
    for name in ["apur", "ign", "overture"]:
        path = STORE / f"{name}_matched.jsonl"
        files.append(path)
        with path.open() as stream:
            tables.append({k: (attrs, n) for k, attrs, n in map(json.loads, stream)})
    stats = collections.Counter()
    values = collections.defaultdict(collections.Counter)
    keys = set()
    dst = OUTPUT / "attributes.jsonl"
    tmp = dst.with_suffix(".tmp")
    with tmp.open("w") as stream:
        for site in targets():
            key = site["key"]
            if key in keys:
                raise ValueError("Repeated wall " + key)
            keys.add(key)
            record = merge(site, *(t.get(key, ({}, 0)) for t in tables))
            stats.update(record.keys())
            for label in (
                "source",
                "wall_material",
                "roof_material",
                "usage",
                "roof_shape",
                "period",
                "levels_src",
                "height_src",
            ):
                if label in record:
                    values[label][record[label]] += 1
            print(
                json.dumps(
                    record, separators=(",", ":"), ensure_ascii=False, allow_nan=False
                ),
                file=stream,
            )
    tmp.replace(dst)
    files.extend(
        [
            dst,
            OUTPUT / "inventory_paris.jsonl",
            OUTPUT / "inventory_world.jsonl",
            STORE / (IGN_EDITION + ".7z"),
            STORE / f"overture-{EDITION}.parquet",
            STORE / "apur_pages.json",
        ]
    )
    report = {
        "walls": len(keys),
        "available": dict(stats),
        "values": values,
        "sources": SOURCES,
        "method": "Interior voting at five positions along each frontage and three depths. "
        "Requires 9/15 interior probe matches, at least 6/10 near the wall, and clear lead over alternate polygons.",
        "interpretation": [
            "h is mapped height. height uses Overture height or APUR median, eave is IGN gutter height.",
            "levels includes ground floor. APUR year and period may be estimated.",
            "IGN wall properties describe construction and may differ from visible cladding.",
            "Zinc includes zinc or aluminium in IGN records. Mixed materials are kept separately.",
            "source uses A for APUR, O for Overture and I for IGN. Audit IDs and sample counts in *_matched.jsonl.",
        ],
        "sha256": {p.name: digest(p) for p in files},
    }
    dst.with_suffix(".summary.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2) + "\n"
    )
    print(dst, dict(stats), flush=True)


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--export-only",
        action="store_true",
        help="Use the previously matched polygon attributes",
    )
    options = parser.parse_args()
    if not options.export_only:
        download_apur()
        download_ign()
        download_overture()
        match_layer("apur", apur)
        match_layer("ign", ign)
        match_layer("overture", overture)
    export()
