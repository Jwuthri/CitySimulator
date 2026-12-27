"""Discover public datasets and convert two Paris feeds to georeferenced city layers."""
import gzip
import hashlib
import json
import math
import struct
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import urlencode
from urllib.request import Request, urlopen

from .lab import ROOT

SOURCES = {
    "stations": ("data.iledefrance-mobilites.fr", "emplacement-des-gares-idf",
                 "id_gares,nom_gares,mode,res_com,idrefligc,geo_point_2d"),
    "traffic": ("opendata.paris.fr", "comptages-routiers-permanents",
                "iu_ac,libelle,t_1h,q,k,geo_point_2d"),
}


def _get(url):
    req = Request(url, headers={"User-Agent": "Tidehaven-CitySim/1.0", "Accept": "application/json"})
    with urlopen(req, timeout=60) as stream:
        b = stream.read()
    return json.loads(gzip.decompress(b) if b.startswith(b"\x1f\x8b") else b)


def discover(query, limit=10):
    """Metadata only. Discovery never executes or imports arbitrary dataset content."""
    if not 1 <= limit <= 50:
        raise ValueError("Choose 1 to 50 records")
    rows = _get("https://www.data.gouv.fr/api/1/datasets/?" + urlencode({"q": query, "page_size": limit}))
    return [dict(title=r["title"], url=r["page"], license=r["license"],
                 publisher=(r.get("organization") or {}).get("name"), modified=r["last_modified"],
                 formats=sorted({s["format"] for s in r["resources"] if s.get("format")}))
            for r in rows["data"]]


def download(source, path, hour=None):
    """Save the exact observations and metadata before deriving local tile associations."""
    host, key, fields = SOURCES[source]
    url = f"https://{host}/api/explore/v2.1/catalog/datasets/{key}"
    params = dict(select=fields)
    if source == "traffic":
        when = datetime.fromisoformat(hour or "")
        if when.tzinfo is None or when.minute or when.second or when.microsecond:
            raise ValueError("Supply a complete hour with timezone")
        stamp = when.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:00:00Z")
        params["where"] = f"t_1h = date'{stamp}' and q is not null and k is not null"
    query = url + "/exports/json?" + urlencode(params)
    meta = _get(url)["metas"]["default"]
    rows = _get(query)
    if not isinstance(rows, list) or not rows:
        raise ValueError("Empty feed. Check the requested hour and dataset coverage")
    payload = dict(source=source, url=query, retrieved=datetime.now(timezone.utc).isoformat(),
                   metadata={k: meta.get(k) for k in ("publisher","title","modified","license","license_url")},
                   rows=rows)
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, ensure_ascii=False))
    return len(rows)


class ParisGrid:
    """Same local Mercator and 16 m nearest-cell convention as Tools/Maps/compile.py."""
    def __init__(self, path=ROOT / "Assets/StreamingAssets/Regions/5.city"):
        b = Path(path).read_bytes()
        magic, city, lat, lon = struct.unpack_from("<4si2f", b)
        if magic != b"THA1" or city != 5:
            raise ValueError("Expected the compiled Paris map")
        self.hash = hashlib.sha256(b).hexdigest()
        self.lat, self.lon = round(lat, 5), round(lon, 5)
        start = 36 + 2048**2
        size = 512**2
        self.land, self.kind = b[start:start+size], b[start+size:start+2*size]
        if len(self.kind) != size:
            raise ValueError("Truncated grid")

    def project(self, lat, lon):
        if not (-85 <= lat <= 85 and -180 <= lon <= 180):
            raise ValueError("Invalid coordinates")
        def north(y):
            return math.asinh(math.tan(math.radians(y)))
        radius = 40075016.6856 * math.cos(math.radians(self.lat)) / (2 * math.pi)
        x = 4088 + radius * math.radians(lon-self.lon)
        z = 4088 + radius * (north(lat)-north(self.lat))
        return x, z

    def road(self, lat, lon, max_m=64):
        x, z = self.project(lat, lon)
        if not (-8 <= x < 8184 and -8 <= z < 8184):
            return None, "outside"
        ix, iz, d = int((x+8)//16), int((z+8)//16), math.ceil(max_m/16)
        options = []
        for j in range(max(0, iz-d), min(512, iz+d+1)):
            for i in range(max(0, ix-d), min(512, ix+d+1)):
                tile = i + 512*j
                if self.kind[tile] == 1 and self.land[tile] == 0:
                    options.append((math.hypot(i*16-x, j*16-z), tile))
        if not options or min(options)[0] > max_m:
            return None, "unmatched"
        distance, tile = min(options)
        return tile, round(distance, 2)


def convert(raw, output, grid=None):
    grid = grid or ParisGrid()
    data = Path(raw).read_bytes()
    payload = json.loads(data)
    source = payload["source"]
    if source not in SOURCES:
        raise ValueError("Unknown adapter")
    records, counts = [], Counter()
    for row in payload.pop("rows"):
        try:
            pos = row["geo_point_2d"]
            lat, lon = float(pos["lat"]), float(pos["lon"])
            tile, distance = grid.road(lat, lon)
            if tile is None:
                counts[distance] += 1
                continue
            if source == "stations":
                info = dict(id=row["id_gares"], name=row["nom_gares"], mode=row["mode"],
                            line=row["res_com"], line_id=row["idrefligc"])
            else:
                flow, occupancy = float(row["q"]), float(row["k"])
                if not (0 <= flow < math.inf and 0 <= occupancy <= 100):
                    raise ValueError("Invalid sensor value")
                info = dict(id=row["iu_ac"], name=row["libelle"], hour=row["t_1h"],
                            vehicles_per_hour=flow, occupancy_pct=occupancy)
            records.append(dict(**info, lat=lat, lon=lon, tile=tile, snap_m=distance))
            counts["matched"] += 1
        except (KeyError, ValueError, TypeError):
            counts["invalid"] += 1
    records.sort(key=lambda r: (r["tile"], str(r["id"]), str(r.get("line_id"))))
    layer = dict(**payload, format="citysim.layer.v1", map_sha256=grid.hash,
                 raw_sha256=hashlib.sha256(data).hexdigest(), counts=dict(counts),
                 attribution="Tile matching uses OpenStreetMap contributors via OpenFreeMap, ODbL 1.0",
                 records=records)
    Path(output).write_text(json.dumps(layer, indent=2, ensure_ascii=False, allow_nan=False))
    return layer
