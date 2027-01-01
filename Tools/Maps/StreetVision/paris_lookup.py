"""Create or query a local Paris façade index (standard Python, SQLite FTS5 and RTree).

python3 Tools/Maps/StreetVision/paris_lookup.py Build/StreetVisionParis/full-test
Repeat with --address "17 rue des beaux arts", --search "Opéra", --rnb ID,
--key p5-912616961-7 or --near 48.85641 2.33483 --radius 100 to get JSON lines.

The location is the midpoint of a mapped wall. BAN coordinates belong to address
points. "inside" describes point containment in the fitted polygon, not proof of
an entrance. "nearby" is context only. RNB and "spatial" labels are estimated
polygon matches. "street" means the mapped road faced by the wall.
Storefronts keep zero-based opening indices and their exact inscription sources.
The signage_coverage view counts openings and walls, not unique businesses.
"""

import argparse
import collections
import hashlib
import json
import math
import re
import sqlite3
import tempfile
import unicodedata
from contextlib import closing
from pathlib import Path

BUILD = Path(__file__).resolve().parents[3] / "Build"
CACHE = BUILD / "inputs/StreetVisionParis"
DATABASE = "ParisBuildings.sqlite"
EARTH_M = 6371008.8

SCHEMA = """
CREATE TABLE metadata (name TEXT PRIMARY KEY, value TEXT NOT NULL);
CREATE TABLE walls (
    id INTEGER PRIMARY KEY, key TEXT UNIQUE NOT NULL,
    basis TEXT NOT NULL CHECK(basis IN ('photo','inferred','retained','partial')),
    retained_reason TEXT, donor TEXT, rnb TEXT, arr INTEGER NOT NULL,
    street TEXT, lon REAL NOT NULL, lat REAL NOT NULL,
    game_x REAL, game_z REAL, width_m REAL, game_eave_m REAL,
    map TEXT, building TEXT, piece INTEGER, game_address TEXT,
    jsonl_offset INTEGER, jsonl_bytes INTEGER,
    CHECK (arr BETWEEN 1 AND 20 AND lat BETWEEN 48 AND 49 AND lon BETWEEN 2 AND 3)
);
CREATE TABLE labels (
    id INTEGER PRIMARY KEY, wall_id INTEGER NOT NULL REFERENCES walls(id),
    kind TEXT NOT NULL, text TEXT NOT NULL, folded TEXT NOT NULL,
    status TEXT NOT NULL CHECK(status IN ('inside','nearby','spatial','street')),
    source TEXT NOT NULL, source_id TEXT, position_type TEXT,
    lon REAL, lat REAL, offset_m REAL, front_distance_m REAL
);
CREATE TABLE storefronts (
    id INTEGER PRIMARY KEY, wall_id INTEGER NOT NULL REFERENCES walls(id),
    opening INTEGER NOT NULL, kind TEXT NOT NULL,
    left REAL NOT NULL, right REAL NOT NULL,
    inscription TEXT, signSource TEXT, folded TEXT,
    CHECK ((inscription IS NULL AND signSource IS NULL) OR
           (length(inscription)>0 AND signSource IN ('mapped','photo','detail'))),
    UNIQUE(wall_id,opening)
);
CREATE VIEW signage_coverage AS
    SELECT count(*) AS openings, count(DISTINCT wall_id) AS walls,
           count(inscription) AS signed_openings,
           count(DISTINCT CASE WHEN inscription IS NOT NULL THEN wall_id END) AS signed_walls,
           count(CASE WHEN signSource='mapped' THEN 1 END) AS mapped,
           count(CASE WHEN signSource='photo' THEN 1 END) AS photo,
           count(CASE WHEN signSource='detail' THEN 1 END) AS detail
    FROM storefronts;
"""
INDEXES = """
CREATE INDEX labels_by_wall ON labels(wall_id);
CREATE INDEX walls_by_building ON walls(map,building,piece);
CREATE INDEX walls_by_rnb ON walls(rnb) WHERE rnb IS NOT NULL;
CREATE INDEX walls_by_district ON walls(arr,basis);
CREATE VIRTUAL TABLE geo USING rtree(id, minlon, maxlon, minlat, maxlat);
INSERT INTO geo SELECT id, lon, lon, lat, lat FROM walls;
CREATE VIRTUAL TABLE terms USING fts5(folded, content='labels', content_rowid='id');
INSERT INTO terms(terms) VALUES('rebuild');
INSERT INTO terms(terms,rank) VALUES('integrity-check',1);
CREATE VIRTUAL TABLE sign_terms USING fts5(folded, content='storefronts', content_rowid='id');
INSERT INTO sign_terms(sign_terms) VALUES('rebuild');
INSERT INTO sign_terms(sign_terms,rank) VALUES('integrity-check',1);
ANALYZE;
"""


def fold(text):
    value = text.casefold().replace("œ", "oe").replace("æ", "ae")
    value = "".join(
        c for c in unicodedata.normalize("NFKD", value) if not unicodedata.combining(c)
    )
    return " ".join(re.findall(r"[^\W_]+", value))


def address_terms(text):
    # BAN spells house-number extensions as individual letters, e.g. 2 B.
    return re.sub(
        r"^(\d+) *(bis|ter|quater|[btq])\b", lambda m: f"{m[1]} {m[2][0]}", fold(text)
    )


def inventory():
    sites = json.loads((BUILD / "StreetVision/sites.json").read_text(encoding="utf-8"))
    original = json.loads(
        (BUILD / "StreetVision/draw.json").read_text(encoding="utf-8")
    )
    for site in sites:
        key = f"p5-{site['seed']}-{site['edge']}"
        yield (
            dict(
                site,
                key=key,
                arr=6,
                street=original["street"],
                osm=original["osm"],
                source_map="5.city",
                building=f"original-{site['seed']}",
                piece=0,
            ),
            {},
        )
    with (CACHE / "attributes.jsonl").open(encoding="utf-8") as attrs:
        for filename in ["inventory_paris.jsonl", "inventory_world.jsonl"]:
            with (CACHE / filename).open(encoding="utf-8") as sites:
                for line in sites:
                    site = json.loads(line)
                    attr = json.loads(attrs.readline())
                    if site["key"] != attr["key"]:
                        raise ValueError(f"Out-of-order attributes at {site['key']}")
                    yield site, attr
        if attrs.readline():
            raise ValueError("Unmatched trailing attributes")


def storefronts(row):
    for index, op in enumerate(row["openings"]):
        inscription = op.get("inscription") or None
        source = op.get("signSource") or None
        if bool(inscription) != bool(source):
            raise ValueError(
                f"Missing sign text or provenance at {row['key']} opening {index}"
            )
        if not inscription and op["kind"] not in ("display", "shutter"):
            continue
        yield (
            index,
            op["kind"],
            op["left"],
            op["right"],
            inscription,
            source,
            fold(inscription) if inscription else None,
        )


def release(folder):
    package = folder / "ParisStreetVision.jsonl"
    digest = hashlib.sha256()
    records = {}
    offset = 0
    with package.open("rb") as stream:
        for raw in stream:
            digest.update(raw)
            row = json.loads(raw)
            key = row["key"]
            if key in records or row["basis"] not in ("photo", "inferred", "partial"):
                raise ValueError(f"Invalid release row {key}")
            records[key] = (
                row["basis"],
                None,
                row.get("donor"),
                row.get("eave"),
                row["address"] or None,
                offset,
                len(raw),
                tuple(storefronts(row)),
            )
            offset += len(raw)
    with (folder / "retained.jsonl").open(encoding="utf-8") as stream:
        for line in stream:
            row = json.loads(line)
            if row["key"] in records:
                raise ValueError(f"Already in release: {row['key']}")
            records[row["key"]] = (
                "retained",
                row["reason"],
                None,
                None,
                None,
                None,
                None,
                (),
            )
    report = json.loads((folder / "coverage.json").read_text(encoding="utf-8"))
    if report["sha256"][package.name] != digest.hexdigest():
        raise ValueError("Package SHA-256 does not match coverage.json")
    return records, digest.hexdigest()


def labels(site, attr):
    if site["street"]:
        yield "street", site["street"], "street", "OSM", site.get("osm") or None, {}
    if attr.get("name"):
        yield "building", attr["name"], "spatial", "Overture Buildings", None, {}
    for field, kind, source in (
        ("addresses", "address", "BAN"),
        ("names", "building", "Overture Buildings centroid"),
        ("places", "place", "OSM"),
    ):
        for item in site[field]:
            yield (
                kind,
                item["text"],
                item["match"],
                source,
                item.get("id") or item.get("source"),
                item,
            )


def populate(db, folder):
    records, digest = release(folder)
    counts = collections.Counter()
    db.executescript(SCHEMA)
    db.executemany(
        "INSERT INTO metadata VALUES (?,?)",
        [
            ("package_sha256", digest),
            (
                "storefronts",
                "Zero-based JSON opening index, left/right as fractions of wall width. Inscriptions are game signs, not registered business identities. Source is the opening's original signSource.",
            ),
            (
                "coordinates",
                "WGS84. Walls are façade midpoints. Address points are BAN positions.",
            ),
            (
                "basis",
                "photo = photo-derived, partial = photographed lower floors with inferred remainder, inferred = procedural using a donor, retained = existing shell",
            ),
            (
                "status",
                "inside: point in fitted footprint; nearby: uncertain; spatial: polygon estimate; street: facing road",
            ),
            (
                "rnb",
                "IGN BD TOPO via spatial match. Identifier may refer to an adjacent building.",
            ),
            (
                "sources",
                "OSM and Overture Maps Foundation Buildings under ODbL 1.0. IGN BD TOPO and Base Adresse Nationale under Licence Ouverte 2.0. See Regions/NOTICE.txt.",
            ),
        ],
    )
    for i, (site, attr) in enumerate(inventory(), 1):
        key = site["key"]
        basis, reason, donor, eave, address, offset, size, shops = records.pop(key)
        if address and not any(
            item["text"] == address and item["match"] == "inside"
            for item in site["addresses"]
        ):
            raise ValueError(f"Unverified game address on {key}")
        lon, lat = site["location"]
        x, z = ((a + b) / 2 for a, b in zip(site["left"], site["right"], strict=True))
        db.execute(
            "INSERT INTO walls VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
            (
                i,
                key,
                basis,
                reason,
                donor,
                attr.get("rnb"),
                site["arr"],
                site["street"] or None,
                lon,
                lat,
                x,
                z,
                site["width"],
                eave,
                site["source_map"],
                site["building"],
                site["piece"],
                address,
                offset,
                size,
            ),
        )
        counts[basis] += 1
        if shops:
            db.executemany(
                "INSERT INTO storefronts VALUES (NULL,?,?,?,?,?,?,?,?)",
                ((i, *shop) for shop in shops),
            )
        for kind, text, status, source, ref, item in labels(site, attr):
            folded = address_terms(text) if kind == "address" else fold(text)
            db.execute(
                "INSERT INTO labels VALUES (NULL,?,?,?,?,?,?,?,?,?,?,?,?)",
                (
                    i,
                    kind,
                    text,
                    folded,
                    status,
                    source,
                    ref,
                    item.get("type"),
                    item.get("lon"),
                    item.get("lat"),
                    item.get("offset"),
                    item.get("frontDistance"),
                ),
            )
    if records:
        raise ValueError(f"{len(records)} unknown release keys")
    db.executescript(INDEXES)
    if db.execute("PRAGMA quick_check").fetchone() != ("ok",):
        raise ValueError("SQLite integrity check failed")
    if db.execute("SELECT rtreecheck('geo')").fetchone() != ("ok",):
        raise ValueError("Spatial index check failed")
    return counts


def build(folder):
    target = folder / DATABASE
    with tempfile.TemporaryDirectory(dir=folder) as tmp:
        path = Path(tmp) / DATABASE
        with closing(sqlite3.connect(path)) as db, db:
            counts = populate(db, folder)
            db.row_factory = sqlite3.Row
            signs = dict(db.execute("SELECT * FROM signage_coverage").fetchone())
        path.replace(target)
    print(f"{target}: {sum(counts.values())} façades {dict(counts)}")
    print("Storefront coverage", signs)


def distance(lat1, lon1, lat2, lon2):
    a, b = math.radians(lat1), math.radians(lat2)
    h = (
        math.sin((b - a) / 2) ** 2
        + math.cos(a) * math.cos(b) * math.sin(math.radians(lon2 - lon1) / 2) ** 2
    )
    return 2 * EARTH_M * math.asin(math.sqrt(min(h, 1)))


def query(db, args):
    # Pre-signage archives remain searchable with the original label index.
    has_signs = db.execute(
        "SELECT 1 FROM sqlite_master WHERE name='storefronts'"
    ).fetchone()
    if args.near:
        lat, lon = args.near
        if not (-90 <= lat <= 90 and -180 <= lon <= 180 and 0 < args.radius <= 100000):
            raise ValueError(
                "Use WGS84 latitude and longitude and a radius of 0–100000 metres"
            )
        # Conservative RTree envelope followed by actual great-circle distance.
        dlat = math.degrees(args.radius / EARTH_M)
        dlon = dlat / math.cos(math.radians(min(89.999, abs(lat) + dlat)))
        db.create_function("metres", 2, lambda a, b: distance(lat, lon, a, b))
        sql = """SELECT w.*, metres(w.lat,w.lon) AS distance_m FROM geo g JOIN walls w ON w.id=g.id
                 WHERE g.maxlon>=? AND g.minlon<=? AND g.maxlat>=? AND g.minlat<=?
                   AND metres(w.lat,w.lon)<=? ORDER BY distance_m,w.key"""
        params = [lon - dlon, lon + dlon, lat - dlat, lat + dlat, args.radius]
    elif args.key is not None or args.rnb is not None:
        if args.rnb is not None:
            sql, params = (
                "SELECT * FROM walls WHERE rnb=? ORDER BY key",
                [args.rnb.upper()],
            )
        else:
            sql, params = "SELECT * FROM walls WHERE key=?", [args.key]
    else:
        text = (
            address_terms(args.address)
            if args.address is not None
            else fold(args.search)
        )
        if not text:
            raise ValueError("Use at least one word or number")
        # Only normalized alphanumeric tokens ever enter the bound FTS query.
        phrase = '"' + text + '"'
        restriction = " AND kind='address'" if args.address is not None else ""
        if args.strict:
            restriction += " AND status='inside'"
        signs = ""
        if has_signs and not restriction:
            signs = """UNION ALL
                SELECT s.wall_id,s.id,s.inscription,'sign','inscription',s.signSource,s.opening,
                       length(s.folded),1
                FROM sign_terms JOIN storefronts s ON s.id=sign_terms.rowid WHERE sign_terms MATCH ?1"""
        # A sign may repeat an OSM place or span multiple openings. Keep one
        # result per wall, with the original labels and storefronts separate.
        sql = f"""WITH hits AS (
                SELECT l.wall_id,l.id,l.text,l.kind,l.status,l.source,NULL AS opening,
                       length(l.folded) AS n, CASE l.status WHEN 'inside' THEN 0 WHEN 'spatial' THEN 2
                            WHEN 'street' THEN 3 ELSE 4 END AS priority
                FROM terms JOIN labels l ON l.id=terms.rowid WHERE terms MATCH ?1 {restriction}
                {signs}
                ), ranked AS (
                SELECT *,row_number() OVER (PARTITION BY wall_id ORDER BY
                    (n=?2 AND priority<4) DESC,priority,n,id) AS rn FROM hits)
                SELECT w.*,r.text AS matched_text,r.kind AS matched_kind,r.status AS matched_status,
                       r.source AS matched_source,r.opening AS matched_opening
                FROM ranked r JOIN walls w ON w.id=r.wall_id
                WHERE rn=1 ORDER BY (r.n=?2 AND r.priority<4) DESC,r.priority,r.n,w.key"""
        params = [phrase, len(text)]
    for wall in db.execute(sql + " LIMIT ?", (*params, args.limit)):
        row = dict(wall)
        ident = row.pop("id")
        if "distance_m" in row:
            row["distance_m"] = round(row["distance_m"], 2)
        row["labels"] = [
            dict(label)
            for label in db.execute(
                """SELECT kind,text,status,source,source_id,position_type,lon,lat,offset_m,front_distance_m
               FROM labels WHERE wall_id=? AND kind!='street' ORDER BY id""",
                (ident,),
            )
            if not args.strict or label["status"] == "inside"
        ]
        if has_signs:
            row["storefronts"] = [
                dict(op)
                for op in db.execute(
                    """SELECT opening,kind,left,right,inscription,signSource FROM storefronts
                       WHERE wall_id=? ORDER BY opening""",
                    (ident,),
                )
            ]
        yield row


def main():
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument(
        "folder",
        type=Path,
        help="Compiled release directory, or database file when querying",
    )
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--address", help="Search BAN addresses only")
    mode.add_argument(
        "--search", help="Search names, streets, addresses, shops and inscriptions"
    )
    mode.add_argument("--near", type=float, nargs=2, metavar=("LAT", "LON"))
    mode.add_argument("--key", help="Exact wall key")
    mode.add_argument("--rnb", help="French building identifier")
    parser.add_argument(
        "--radius",
        type=float,
        help="Search radius in metres (default 100)",
    )
    parser.add_argument(
        "--strict",
        action="store_true",
        help="Require text matches inside the fitted footprint",
    )
    parser.add_argument("--limit", type=int, help="Maximum results (default 10)")
    args = parser.parse_args()
    if args.radius is not None and args.near is None:
        parser.error("--radius requires --near LAT LON")
    if args.radius is None:
        args.radius = 100
    if args.strict and args.address is None and args.search is None:
        parser.error("--strict requires --address or --search")
    if all(
        arg is None
        for arg in (args.address, args.search, args.near, args.key, args.rnb)
    ):
        if args.limit is not None or not args.folder.is_dir():
            parser.error("Supply a query option or a compiled release directory")
        build(args.folder)
        return
    if args.limit is None:
        args.limit = 10
    if args.limit <= 0:
        parser.error("--limit must be positive")
    path = args.folder if args.folder.is_file() else args.folder / DATABASE
    with closing(sqlite3.connect(path.resolve().as_uri() + "?mode=ro", uri=True)) as db:
        db.row_factory = sqlite3.Row
        try:
            for result in query(db, args):
                print(json.dumps(result, ensure_ascii=False))
        except ValueError as exc:
            parser.error(str(exc))


if __name__ == "__main__":
    main()
