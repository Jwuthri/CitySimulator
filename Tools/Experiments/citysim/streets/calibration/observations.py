"""Import actual counts and detector states. Keep time windows and spatial units explicit."""

import gzip
import json
from datetime import datetime, timedelta
from urllib.parse import urlencode
from urllib.request import urlopen
from zoneinfo import ZoneInfo

import numpy as np
from scipy.spatial import cKDTree

from ...gtfs.census import digest, project
from . import DATA

PARIS = "https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/comptages-routiers-permanents/exports/json"
REGION = "https://atom.geo-ide.developpement-durable.gouv.fr/atomArchive/GetResource?id=bbaa9a88-7aac-4ff4-aa76-b73160ac9e71&dataType=dataset"
DAYS = ("2026-09-15", "2026-09-22", "2026-09-29", "2026-10-06", "2026-10-13", "2026-11-24", "2026-12-01")
ZONE = ZoneInfo("Europe/Paris")


def paris_url(d, geometry):
    times = [datetime.fromisoformat(d).replace(tzinfo=ZONE, hour=h).isoformat() for h in (7, 11)]
    return (
        PARIS
        + "?"
        + urlencode(
            {
                "select": "iu_ac,libelle,t_1h,q,k,etat_trafic,etat_barre"
                + (",geo_shape" if geometry else ""),
                "where": f"t_1h >= date'{times[0]}' and t_1h <= date'{times[1]}' and q is not null and k is not null",
            }
        )
    )


def fetch(folder=DATA, offline=False):
    folder.mkdir(exist_ok=True, parents=True)
    files = {
        "regional.zip": REGION,
        **{d + ".json.gz": paris_url(d, i == 0) for i, d in enumerate(DAYS)},
    }
    meta = {}
    for name, url in files.items():
        f = folder / name
        if not f.exists():
            if offline:
                raise FileNotFoundError(f)
            with urlopen(url, timeout=120) as src:
                data = src.read()
            if data.startswith(b"\x1f\x8b"):
                data = gzip.decompress(data)
            if name.endswith(".gz"):
                if not json.loads(data):
                    raise ValueError(
                        f"No observations for {name}. Use a cached extract or refresh DAYS within the rolling Paris archive."
                    )
                data = gzip.compress(data, mtime=0)
            elif not data.startswith(b"PK"):
                raise ValueError("Expected the DRIEAT shapefile archive")
            tmp = f.with_suffix(".part")
            tmp.write_bytes(data)
            tmp.replace(f)
        meta[name] = {"url": url, "sha256": digest(f)}
    return meta


def hour(value):
    end = datetime.fromisoformat(value)
    if end.tzinfo is None or end.minute or end.second:
        raise ValueError("Expected offset-aware timestamps on the hour")
    start = end.astimezone(ZONE) - timedelta(hours=1)
    return start.date().isoformat(), start.hour


def holdout(point):
    # Keep nearby sites and both travel directions together. Never split by row.
    a, b = np.floor(np.asarray(point) / 2000).astype("i8")
    return bool((a * 17 + b * 37) % 5 == 0)


class Matcher:
    """Search the full mapped polylines, including the two directions of a road."""

    def __init__(self, r):
        road = (r.lanes > r.bus) & (r.kind != 13)
        self.edges = np.flatnonzero(road).astype("i4")
        start = r.begin[road]
        end = r.end[road]
        sign = np.sign(end - start)
        count = np.abs(end - start)
        lane = np.repeat(np.arange(len(start)), count)
        offset = np.arange(len(lane)) - np.repeat(count.cumsum() - count, count)
        a = start[lane] + offset * sign[lane]
        pos = project(r.xy)
        self.origin = pos[a]
        diff = pos[a + sign[lane]] - self.origin
        self.length = np.maximum(0.01, np.linalg.norm(diff, axis=1))
        self.unit = diff / self.length[:, None]
        self.ids = self.edges[lane]
        # Additional samples on long sections avoid missing the closest segment.
        counts = np.ceil(self.length / 25).astype(int)
        self.key = np.repeat(np.arange(len(lane)), counts)
        u = (np.arange(len(self.key)) - np.repeat(counts.cumsum() - counts, counts) + 0.5) / counts[
            self.key
        ]
        self.tree = cKDTree(self.origin[self.key] + diff[self.key] * u[:, None])
        self.kind = r.kind

    def match(self, point, direction, regional):
        near = self.tree.query_ball_point(point, 50)
        if not near:
            return
        i = np.unique(self.key[near])
        diff = point - self.origin[i]
        along = np.sum(diff * self.unit[i], axis=1).clip(0, self.length[i])
        dist = np.linalg.norm(diff - self.unit[i] * along[:, None], axis=1)
        cosine = self.unit[i] @ direction
        ok = (cosine >= 0.72) & (dist <= (32 if regional else 22))
        if not ok.any():
            return
        score = dist + 22 * (1 - cosine) + np.where(self.kind[self.ids[i]] >= 10, 5.0, 0.0)
        order = np.argsort(np.where(ok, score, np.inf))
        j = order[0]
        edge = self.ids[i[j]]
        # Parallel unrelated links at nearly the same score are ambiguous.
        other = (self.ids[i] != edge) & ok
        if np.any(other & (score < score[j] + 1.0) & (dist > dist[j] + 0.05)):
            return
        return int(edge), round(float(dist[j]), 1), round(float(cosine[j]), 3)


def midpoint(coords):
    p = project(np.asarray(coords, dtype=float)[:, 1::-1])
    a = np.diff(p, axis=0)
    length = np.linalg.norm(a, axis=1)
    mid = length.sum() / 2
    if mid < 2:
        return
    k = np.searchsorted(length.cumsum(), mid)
    unit = a[k] / length[k]
    return p[k] + unit * (mid - length[:k].sum()), unit


def prepare(r, folder=DATA, offline=False):
    import shapefile

    meta = fetch(folder, offline)
    matcher = Matcher(r)
    sensors = {}
    rows = []
    seen = set()
    for d in DAYS:
        with gzip.open(folder / (d + ".json.gz")) as src:
            for rec in json.load(src):
                key = rec["iu_ac"]
                if d == DAYS[0] and key not in sensors:
                    geo = (rec.get("geo_shape") or {}).get("geometry") or {}
                    pair = midpoint(geo["coordinates"]) if geo.get("type") == "LineString" else None
                    match = matcher.match(*pair, False) if pair else None
                    sensors[key] = (match, holdout(pair[0])) if match else None
                if not sensors.get(key):
                    continue
                dt, h = hour(rec["t_1h"])
                if dt != d or not 6 <= h < 11:
                    raise ValueError("Unexpected Paris hour")
                q, k = rec["q"], rec["k"]
                status = rec["etat_trafic"]
                if (
                    rec["etat_barre"] != "Ouvert"
                    or status not in ("Fluide", "Pré-saturé", "Saturé", "Bloqué")
                    or not (0 <= k <= 100 and 0 <= q <= 15000)
                    or q == k == 0
                ):
                    continue
                if (key, dt, h) in seen:
                    continue
                seen.add((key, dt, h))
                (link, gap, alignment), reserved = sensors[key]
                rows.append(
                    {
                        "site": "P" + key,
                        "label": rec["libelle"].replace("_", " "),
                        "department": "75",
                        "day": dt,
                        "start": h,
                        "end": h + 1,
                        "observed": q,
                        "occupation": k,
                        "jam": int(status in ("Saturé", "Bloqué")),
                        "edge": link,
                        "gap": gap,
                        "alignment": alignment,
                        "reserved": reserved,
                    }
                )
    paris = sum(bool(x) for x in sensors.values())
    # Use the supplied WGS84 y,x columns. French O (ouest) means west.
    bearings = ["N", "NE", "E", "SE", "S", "SO", "O", "NO"]
    total = 0
    with shapefile.Reader(str(folder / "regional.zip")) as sf:
        for rec in sf.iterRecords():
            if rec.departemen == "75" or not rec.ppm_tv_jo or rec.ppm_tv_jo <= 0:
                continue
            total += 1
            if rec.direction not in bearings:
                continue
            p = project([rec.y, rec.x])
            angle = bearings.index(rec.direction) * np.pi / 4
            match = matcher.match(p, np.array([np.cos(angle), np.sin(angle)]), True)
            if not match:
                continue
            link, gap, alignment = match
            rows.append(
                {
                    "site": rec.id_unique,
                    "label": (rec.route_ou_r + " " + rec.commune).strip(),
                    "department": rec.departemen,
                    "day": rec.campagne,
                    "start": 6,
                    "end": 10,
                    "observed": rec.ppm_tv_jo,
                    "occupation": None,
                    "jam": None,
                    "edge": link,
                    "gap": gap,
                    "alignment": alignment,
                    "reserved": holdout(p),
                }
            )
    # Also keep a mapped edge entirely on one side of the geographic split.
    reserved = {x["edge"] for x in rows if x["reserved"]}
    for x in rows:
        x["reserved"] = x["edge"] in reserved
        x["split"] = split(x)
    payload = {
        "sources": meta,
        "paris_sites": len(sensors),
        "paris_matched": paris,
        "regional_sites": total,
        "regional_matched": sum(x["department"] != "75" for x in rows),
        "observations": rows,
    }
    with gzip.open(folder / "counts.json.gz", "wt") as f:
        json.dump(payload, f, ensure_ascii=False, separators=(",", ":"))
    return payload


def split(x):
    future = x["department"] == "75" and x["day"] in DAYS[-2:]
    if x["reserved"]:
        return "test" if future or x["department"] != "75" else "unused"
    return "future" if future else "train"
