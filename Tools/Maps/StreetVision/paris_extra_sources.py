"""Audit unindexed Panoramax rows offline against the municipal façade inventory.

The default mode audits new catalogue sources and produces metadata only. These
records are incompatible with the image worker due to licences or camera models.
--adjacent RELEASE produces two additional Etalab plans from the original
approved catalogues. --ground RELEASE focuses on nearby lower floors with
at least 8 m of nominal coverage. No mode requests a catalogue, image or service.
"""
import json
from collections import Counter, defaultdict

import numpy as np
import pyarrow as pa
import pyarrow.compute as pc
import pyarrow.parquet as pq
from scipy.spatial import cKDTree

from paris_inventory import load_obstacles
from paris_photo_extra import candidates as sphere_candidates
from paris_photo_index import DIR, HOST, MAX_X, MAX_Y, MIN_X, MIN_Y, ParquetBlock, groups
from paris_photo_match import compact, gps, inventories
from paris_photo_planar import expected_height, visible_candidates

OUT = DIR / "extra_sources"
SOURCES = {
    "etalab": ("ign", "etalab-2.0", HOST, "main-pictures/"),
    "osmfr": ("osm-fr", "CC-BY-SA-4.0", "https://panoramax.openstreetmap.fr/", "images/"),
}


def all_of(*conditions):
    keep = conditions[0]
    for condition in conditions[1:]:
        keep = pc.and_(keep, condition)
    return keep


def unindexed():
    meta = pq.ParquetFile(DIR / "footer.bin").metadata
    ids = pa.concat_tables(
        [pq.read_table(DIR / (name + ".parquet"), columns=["id"]) for name in ("cameras", "pinhole")]
    )["id"]
    for i, offset, length in groups(meta):
        path = DIR / f"block-{i}.bin"
        if path.stat().st_size != length:
            raise ValueError(f"Incomplete cached metadata in {path}")
        block = ParquetBlock(path, offset)
        data = pq.ParquetFile(block, metadata=meta).read_row_group(
            i, use_threads=False,
            columns=["id", "bbox", "license", "view:azimuth", "providers", "assets", "links",
                     "pers:interior_orientation", "instance", "collection", "datetime",
                     "quality:horizontal_accuracy", "panoramax:horizontal_pixel_density"],
        )
        x = pc.struct_field(data["bbox"], "xmin")
        y = pc.struct_field(data["bbox"], "ymin")
        keep = all_of(pc.greater(x, MIN_X), pc.less(x, MAX_X), pc.greater(y, MIN_Y), pc.less(y, MAX_Y),
                      pc.invert(pc.is_in(data["id"], value_set=ids)))
        yield data.filter(keep)


def static(data):
    data = data.filter(all_of(
        pc.is_valid(data["view:azimuth"]), pc.is_valid(data["datetime"]),
        pc.greater_equal(data["panoramax:horizontal_pixel_density"], 15),
        pc.greater_equal(pc.list_value_length(data["assets"]), 2),
        pc.greater_equal(pc.list_value_length(data["providers"]), 1),
        pc.greater_equal(pc.list_value_length(data["links"]), 1),
    ))
    hd, sd = [pc.list_element(data["assets"], i) for i in (0, 1)]
    link = pc.list_element(data["links"], 0)
    provider = pc.list_element(data["providers"], 0)
    optics = data["pers:interior_orientation"]
    t = pa.table({
        "id": data["id"], "lon": pc.struct_field(data["bbox"], "xmin"),
        "lat": pc.struct_field(data["bbox"], "ymin"), "quality": data["quality:horizontal_accuracy"],
        "az": data["view:azimuth"], "collection": data["collection"], "date": data["datetime"],
        "url": pc.struct_field(sd, "href"), "hd": pc.struct_field(hd, "href"),
        "licence": data["license"], "licence_url": pc.struct_field(link, "href"),
        "author": pc.struct_field(provider, "name"), "author_id": pc.struct_field(provider, "id"),
        "instance": pc.struct_field(data["instance"], "name"),
        "model": pc.struct_field(optics, "camera_model"), "fov": pc.struct_field(optics, "field_of_view"),
        "dimensions": pc.struct_field(optics, "sensor_array_dimensions"),
        "density": data["panoramax:horizontal_pixel_density"],
    })
    t = t.filter(all_of(
        pc.equal(pc.struct_field(hd, "title"), "HD picture"),
        pc.equal(pc.struct_field(sd, "title"), "SD picture"),
        pc.equal(pc.struct_field(link, "rel"), "license"),
        pc.is_valid(t["licence_url"]), pc.not_equal(t["author"], ""),
    ))
    return pa.concat_tables([
        t.filter(all_of(pc.equal(t["instance"], name), pc.equal(t["licence"], licence),
                        pc.starts_with(t["url"], host + "derivates/"), pc.ends_with(t["url"], "/sd.jpg"),
                        pc.starts_with(t["hd"], host + hd_dir), pc.ends_with(t["hd"], ".jpg")))
        for name, licence, host, hd_dir in SOURCES.values()
    ])


def planar_candidates(sites, photos):
    """Estimate perspective availability assuming landscape orientation and nominal pitch."""
    positions = gps(photos)
    tree = cKDTree(positions)
    bearing = np.deg2rad(photos["az"].to_numpy())
    forward = np.column_stack((np.sin(bearing), np.cos(bearing)))
    w, h = np.asarray(photos["dimensions"].to_pylist(), float).T
    pixels = np.minimum(2048, w)
    focal = pixels / (2 * np.tan(np.deg2rad(photos["fov"].to_numpy() / 2)))
    top = np.tan(np.arctan(0.5 * pixels * h / (focal * w)) - np.deg2rad(1))
    gathered = []
    for start in range(0, len(sites), 2048):
        part = sites[start : start + 2048]
        a, b, normal = [np.asarray([s[k] for s in part]) for k in ("left", "right", "normal")]
        mid = (a + b) * 0.5
        near = tree.query_ball_point(mid, 72, return_sorted=True)
        i = np.repeat(np.arange(len(part)), list(map(len, near)))
        if not len(i):
            continue
        j = np.concatenate(near).astype(int)
        delta = mid[i] - positions[j]
        back = -np.sum(delta * normal[i], axis=1)
        incidence = back / np.maximum(0.01, np.linalg.norm(delta, axis=1))
        good = (incidence > 0.20) & (back > 3.5) & (np.sum(delta * forward[j], axis=1) > 10)
        i, j, incidence = i[good], j[good], incidence[good]
        if not len(i):
            continue
        left, right = a[i] - positions[j], b[i] - positions[j]
        depths = [np.sum(v * forward[j], axis=1) for v in (left, right)]
        side = forward[j, ::-1] * [1, -1]
        x1, x2 = [np.sum(v * side, axis=1) * focal[j] / np.maximum(z, 1)
                  for v, z in zip((left, right), depths, strict=True)]
        zmin = np.minimum(*depths)
        span = x2 - x1
        pm = span / np.linalg.norm(right - left, axis=1)
        height = np.asarray([expected_height(s) for s in part])[i]
        visible = 1.9 + zmin * top[j]
        valid = ((zmin > 10) & (np.maximum(abs(x1), abs(x2)) < 0.49 * pixels[j])
                 & (span > 54) & (pm >= 4.4) & (visible >= height * 0.91))
        if valid.any():
            cost = 1.35 * (1 - incidence[valid]) + 65 / span[valid] + 14 / pm[valid]
            cost += 0.38 * np.maximum(height[valid] + 1.8 - visible[valid], 0)
            gathered.append((i[valid] + start, j[valid], cost))
    if not gathered:
        return positions, [], [], []
    face, cam, cost = [np.concatenate(x) for x in zip(*gathered)]
    order = np.lexsort((cam, cost, face))
    return positions, face[order], cam[order], cost[order]


def audit(name, sites, photos, tree, reasons, prior, other):
    sphere = name.endswith("_sphere")
    if not len(photos):
        return {"catalogue": 0, "walls": 0}, set()
    matcher = sphere_candidates if sphere else planar_candidates
    positions, face, cam, cost = matcher(sites, photos)
    selected = visible_candidates(sites, positions, face, cam, cost, tree) if len(face) else {}
    grouped = defaultdict(list)
    seen = set(prior)
    for i in sorted(selected, key=lambda i: (sites[i]["rank"], selected[i][1], sites[i]["key"])):
        j, score = selected[i]
        s = sites[i]
        grouped[j].append(s | {"first": s["building"] not in seen, "score": round(score, 4),
                               "plan": name, "skipped": reasons[s["key"]]})
        seen.add(s["building"])
    order = sorted(grouped, key=lambda j: (not any(s["first"] for s in grouped[j]),
                                             grouped[j][0]["score"], j))
    authors, years, models = Counter(), Counter(), Counter()
    with (OUT / (name + ".jsonl")).open("w") as out:
        for j, src in zip(order, photos.take(pa.array(order, type=pa.int64())).to_pylist(), strict=True):
            authors[src["author"]] += len(grouped[j])
            models[src["model"] or "unknown"] += len(grouped[j])
            years[src["date"].year] += len(grouped[j])
            src.update(date=src["date"].isoformat() + "Z", gps=positions[j].tolist(), height=1.9,
                       metadata_only=True,
                       projection="sphere" if sphere else "uncalibrated")
            out.write(compact({"source": src, "sites": grouped[j]}) + "\n")
    keys = {sites[i]["key"] for i in selected}
    result = {
        "catalogue": len(photos), "cameras": len(grouped), "walls": len(keys),
        "reasons": Counter(reasons[k] for k in keys), "districts": Counter(sites[i]["arr"] for i in selected),
        "buildings_absent_from_schedule": len(seen - prior),
        "outside_other_trials": Counter(reasons[k] for k in keys - other),
        "years": years, "authors": authors, "models": models,
    }
    print(name, len(photos), "cameras selected", len(grouped), "walls", len(keys), result["reasons"], flush=True)
    return result, keys


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    report = {"edition": json.loads((DIR / "edition.json").read_text()),
              "scope": "Offline geometric candidates only. Availability and calibration untested."}
    counts = Counter()
    tables = []
    for group in unindexed():
        counts.update(group["license"].to_pylist())
        tables.append(static(group))
    report["unindexed"] = counts
    catalogue = pa.concat_tables(tables)
    if len(catalogue) != pc.count_distinct(catalogue["id"]).as_py():
        raise ValueError("Duplicate source image")
    for source, (instance, *_rest) in SOURCES.items():
        table = catalogue.filter(pc.equal(catalogue["instance"], instance))
        pq.write_table(table, OUT / (source + "_static.parquet"), compression="zstd")
    reasons = {r["key"]: r["reason"] for r in map(json.loads, (DIR / "schedule.skipped.jsonl").open())}
    sites = [s for s in inventories(True) if reasons.get(s["key"]) in ("uncovered", "partial", "obstructed")
             and s["h"] <= 35 and s["width"] <= 50]
    prior = {tuple(s["building"]) for r in map(json.loads, (DIR / "schedule.jsonl").open()) for s in r["sites"]}
    trials = sorted((DIR / "extra_sphere").glob("schedule*.jsonl")) + sorted((DIR / "evening").glob("pin*.jsonl"))
    other = {s["key"] for path in trials for r in map(json.loads, path.open()) for s in r["sites"]}
    report["other_trials"] = [str(path.relative_to(DIR)) for path in trials]
    report["targets"] = len(sites)
    tree = load_obstacles()
    total = set()
    for source, kind in (("osmfr", "sphere"), ("etalab", "sphere"), ("etalab", "planar"), ("osmfr", "planar")):
        name = source + "_" + kind
        t = catalogue.filter(pc.equal(catalogue["instance"], SOURCES[source][0]))
        if kind == "sphere":
            t = t.filter(pc.equal(t["fov"], 360))
        else:
            t = t.filter(all_of(pc.greater_equal(t["fov"], 40), pc.less_equal(t["fov"], 110),
                                pc.equal(pc.list_value_length(t["dimensions"]), 2)))
            w, h = [pc.list_element(t["dimensions"], i) for i in (0, 1)]
            t = t.filter(all_of(pc.greater_equal(w, h), pc.greater_equal(h, 720)))
        result, keys = audit(name, sites, t, tree, reasons, prior, other)
        result["incremental"] = Counter(reasons[k] for k in keys - total)
        report[name] = result
        total.update(keys)
    report["union"] = Counter(reasons[k] for k in total)
    report["union_outside_other_trials"] = Counter(reasons[k] for k in total - other)
    (OUT / "summary.json").write_text(json.dumps(report, indent=2, ensure_ascii=False) + "\n")


def wider_candidates(sites, photos, sphere):
    """Rank off-axis spherical or long-range 95° views at actual SD resolution."""
    from paris_photo_planar import CAM_HEIGHT, FOCAL, PITCH

    pos = gps(photos)
    tree = cKDTree(pos)
    az = np.deg2rad(photos["az"].to_numpy())
    forward = np.column_stack((np.sin(az), np.cos(az)))
    top = np.tan(np.arctan(540 / FOCAL) + np.deg2rad(PITCH))
    parts = []
    for start in range(0, len(sites), 400):
        part = sites[start:start + 400]
        a, b, normal = [np.array([s[k] for s in part]) for k in ("left", "right", "normal")]
        mid = (a + b) / 2
        near = tree.query_ball_point(mid, 66 if sphere else 145, return_sorted=True)
        i = np.repeat(np.arange(len(a)), list(map(len, near)))
        if not len(i):
            continue
        j = np.concatenate(near).astype(int)
        ray = mid[i] - pos[j]
        back = -np.sum(ray * normal[i], axis=1)
        incidence = back / np.maximum(np.linalg.norm(ray, axis=1), .01)
        if sphere:
            ok = (back >= 2.7) & (incidence >= .34)
        else:
            ok = (back >= 5) & (incidence >= .19) & (np.sum(ray * forward[j], axis=1) > 15)
        i, j, incidence, back = [v[ok] for v in (i, j, incidence, back)]
        left, right = a[i] - pos[j], b[i] - pos[j]
        width = np.linalg.norm(right - left, axis=1)
        if sphere:
            ld, rd = np.linalg.norm(left, axis=1), np.linalg.norm(right, axis=1)
            angle = np.arccos(np.clip((left * right).sum(1) / np.maximum(.01, ld * rd), -1, 1))
            span = angle * 2048 / (2 * np.pi)
            pm = span / width
            ok = (span >= 67) & (pm >= 5.2) & (np.maximum(ld, rd) < 5 * back)
            borderline = (span < 76) | (pm < 5.6) | (incidence < .42)
        else:
            depths = [np.sum(v * forward[j], axis=1) for v in (left, right)]
            side = forward[j, ::-1] * [1, -1]
            x1, x2 = [np.sum(v * side, axis=1) * FOCAL / np.maximum(z, 1)
                      for v, z in zip((left, right), depths, strict=True)]
            span = x2 - x1
            pm = span / width
            height = np.array([expected_height(s) for s in part])[i]
            visible = CAM_HEIGHT + np.minimum(*depths) * top
            ok = ((np.maximum(abs(x1), abs(x2)) <= 1003) & (span >= 36)
                  & (pm >= 3.2) & (visible >= height * .94))
            borderline = (span < 54) | (pm < 4.4) | (incidence < .20)
        if ok.any():
            cost = 2 * (1 - incidence[ok]) + 65 / span[ok] + (12 if sphere else 14) / pm[ok]
            parts.append((i[ok] + start, j[ok], cost + 8 * borderline[ok]))
    if not parts:
        return pos, [], [], []
    face, cam, cost = [np.concatenate(x) for x in zip(*parts)]
    order = np.lexsort((cam, cost, face))
    return pos, face[order], cam[order], cost[order]


def extra_plan(sites, reasons, tree, sphere):
    """Only pre-approved IGN Etalab static hosts and camera types already calibrated in the worker."""
    from paris_photo_reuse import through

    name = "wider_sphere" if sphere else "long_pinhole"
    photos = pq.read_table(DIR / ("cameras.parquet" if sphere else "pinhole.parquet"))
    pos, face, cam, cost = wider_candidates(sites, photos, sphere)
    print(name, "pairs", len(face), "walls", len(set(face)), flush=True)
    if len(face) and not sphere:
        # The large perspective inventory generates >1M proposals. Use three
        # cheap centre and edge rays before the nine-ray acceptance test.
        selected = visible_candidates(sites, pos, face, cam, cost, tree)
        face = np.asarray(list(selected), dtype=int)
        cam = np.asarray([selected[i][0] for i in face], dtype=int)
        cost = np.asarray([selected[i][1] for i in face])
    choices = through(sites, face, cam, cost, pos, tree) if len(face) else {}
    groups = defaultdict(list)
    counts = Counter()
    keys = set()
    for i, options in choices.items():
        score, j, clear = min(options)
        s = sites[i]
        keys.add(s["key"])
        counts[reasons[s["key"]]] += 1
        counts["borderline" if score >= 8 else "standard"] += 1
        # Require the worker's extra image-level quality checks, including
        # vegetation, gradient strength and aligned upper façade line detail.
        groups[int(j)].append(s | {
            "plan": "reuse", "clear_rays": clear, "score": score, "first": True, "novel": True,
            "skipped": reasons[s["key"]], "candidate_set": name, "borderline": score >= 8,
        })
    order = sorted(groups, key=lambda j: (min(s["score"] for s in groups[j]), j))
    path = OUT / (name + ".jsonl")
    with path.with_suffix(".part").open("w") as out:
        for j, src in zip(order, photos.take(pa.array(order, type=pa.int64())).to_pylist(), strict=True):
            if (src["licence"] != "etalab-2.0" or not src["url"].startswith(HOST + "derivates/")
                    or not src["url"].endswith("/sd.jpg") or (not sphere and src["author"] != "immergis")):
                raise ValueError("Unexpected source")
            src.update(date=src["date"].isoformat() + "Z", gps=pos[j].tolist(),
                       height=2.5 if src["author"] == "immergis" else 1.9,
                       path=("sd/" if sphere else "rect/") + src["id"] + ".jpg")
            if not sphere:
                src.update(fov=95, projection="pinhole")
            counts["cached"] += int((DIR / src["path"]).is_file())
            out.write(compact({"source": src, "sites": groups[j]}) + "\n")
    path.with_suffix(".part").replace(path)
    counts.update(cameras=len(order), walls=len(keys))
    print(name, counts, flush=True)
    return keys, counts


def adjacent(release):
    OUT.mkdir(parents=True, exist_ok=True)
    reasons = {r["key"]: r["reason"] for r in map(json.loads, (DIR / "schedule.skipped.jsonl").open())}
    trials = sorted((DIR / "extra_sphere").glob("schedule*.jsonl")) + sorted((DIR / "evening").glob("pin*.jsonl"))
    if not trials:
        raise ValueError("Run the earlier expansion plans first")
    other = {s["key"] for path in trials for r in map(json.loads, path.open()) for s in r["sites"]}
    inferred = {r["key"] for r in map(json.loads, (release / "ParisStreetVision.jsonl").open())
                if r.get("basis") == "inferred"}
    keep = inferred - other
    sites = [s for s in inventories(True) if s["key"] in keep and s["h"] <= 35 and s["width"] <= 50
             and reasons.get(s["key"]) in ("uncovered", "obstructed", "partial")]
    report = {"proposals_only": True, "target": len(sites),
              "excluded": [str(path.relative_to(DIR)) for path in trials]}
    tree = load_obstacles()
    keys, report["wider_sphere"] = extra_plan(sites, reasons, tree, True)
    _, report["long_pinhole"] = extra_plan([s for s in sites if s["key"] not in keys], reasons, tree, False)
    (OUT / "adjacent.json").write_text(json.dumps(report, indent=2) + "\n")


def ground(release):
    """Plan additional lower-storey observations, retaining the true target elevation.

    A standard pinhole worker should produce 'partial' for any truncated wall.
    Feed those attempts through paris_visible.py to measure the actual extent.
    """
    import shapely as shp
    from paris_photo_planar import ANGLE, CAM_HEIGHT, FOCAL, PITCH

    OUT.mkdir(parents=True, exist_ok=True)

    def rows(path):
        with path.open() as stream:
            yield from map(json.loads, stream)

    prior = sorted((DIR / "extra_sphere").glob("schedule*.jsonl")) + sorted((DIR / "evening").glob("pin*.jsonl"))
    if not prior:
        raise ValueError("Missing prior plans")
    scheduled = {s["key"] for p in prior for r in rows(p) for s in r["sites"]}
    omitted = set(scheduled)
    for name in ("wider_sphere", "long_pinhole"):
        path = OUT / (name + ".jsonl")
        if path.exists():
            omitted.update(s["key"] for r in rows(path) for s in r["sites"])
    attempted = defaultdict(set)
    for path in [DIR / "photos.jsonl", *sorted((DIR / "evening").glob("*/photos.jsonl"))]:
        for r in rows(path):
            k = r["key"]
            attempted[k].update(x for x in (r.get("sid"), r.get("primary_sid")) if x)
            attempted[k].update(a[0] for a in r.get("alternate_attempts", []))
            if path.parent != DIR and r["status"] == "ok":
                omitted.add(k)
    targets = {r["key"] for r in rows(release / "ParisStreetVision.jsonl") if r["basis"] == "inferred"} - omitted
    reasons = {r["key"]: r["reason"] for r in rows(DIR / "schedule.skipped.jsonl")}
    eaves = {r["key"]: r.get("eave") for r in rows(DIR / "attributes.jsonl")}
    street = {r["key"]: r["street"] for name in ("inventory_paris", "inventory_world")
              for r in rows(DIR / (name + ".jsonl"))}
    surveyed = {street[k] for k in scheduled}
    sites = [s for s in inventories(True) if s["key"] in targets and s["width"] <= 50 and s["h"] <= 35
             and (eaves.get(s["key"]) or (22 if s["h"] <= 5 else s["h"])) >= 7.5]

    photos = pq.read_table(DIR / "pinhole.parquet")
    ids = photos["id"].to_pylist()
    pos = gps(photos)
    tree = cKDTree(pos)
    obstacles = load_obstacles()
    theta = np.deg2rad(photos["az"].to_numpy())
    forward = np.column_stack([np.sin(theta), np.cos(theta)])
    sinp, cosp = np.sin(np.deg2rad(PITCH)), np.cos(np.deg2rad(PITCH))
    top = np.tan(np.arctan(534.5 / FOCAL) + np.deg2rad(PITCH))
    bottom = np.tan(np.arctan(-534.5 / FOCAL) + np.deg2rad(PITCH))
    counts, selected = Counter(targets=len(sites)), {}
    for start in range(0, len(sites), 512):
        part = sites[start:start+512]
        a, b, n = [np.asarray([s[k] for s in part]) for k in ("left", "right", "normal")]
        mid = (a + b) * .5
        near = tree.query_ball_point(mid, 50, return_sorted=True)
        i = np.repeat(np.arange(len(mid)), list(map(len, near)))
        if not len(i):
            continue
        j = np.concatenate(near).astype(int)
        ray = pos[j] - mid[i]
        back = (ray * n[i]).sum(1)
        cosine = back / np.maximum(np.linalg.norm(ray, axis=1), .01)
        ok = (back >= 2.5) & (cosine >= .18) & ((forward[j] * ray).sum(1) < -6)
        i, j, cosine = i[ok], j[ok], cosine[ok]
        left, right = a[i] - pos[j], b[i] - pos[j]
        zl, zr = [(v * forward[j]).sum(1) for v in (left, right)]
        side = forward[j, ::-1] * [1, -1]
        xl, xr = [(v * side).sum(1) for v in (left, right)]
        zmin, zmax = np.minimum(zl, zr), np.maximum(zl, zr)
        # Test all four corners at the actual near and far depths. The smallest
        # local horizontal pixel density occurs on the more distant jamb.
        projections = np.array([FOCAL * x / np.maximum(1, z * cosp + dy * sinp)
                                for dy in (.08 - CAM_HEIGHT, 8 - CAM_HEIGHT)
                                for x, z in ((xl, zl), (xr, zr))])
        spare = 1023.5 - np.max(abs(projections), axis=0)
        span = np.minimum(projections[1] - projections[0], projections[3] - projections[2])
        pm = span / np.linalg.norm(left - right, axis=1)
        far = pm * (zmin * cosp + (8 - CAM_HEIGHT) * sinp) / np.maximum(1, zmax * cosp + (8 - CAM_HEIGHT) * sinp)
        reach = CAM_HEIGHT + zmin * top
        ok = ((zmin > 3) & (spare >= 20) & (reach >= 8) & (CAM_HEIGHT + zmin * bottom <= .08)
              & (span >= 70) & (far >= 5))
        if not ok.any():
            continue
        i, j, cosine, far, span, spare, reach = [v[ok] for v in (i, j, cosine, far, span, spare, reach)]
        fresh = np.array([ids[q] not in attempted.get(part[k]["key"], ()) for k, q in zip(i, j)])
        counts["attempted_pairs_excluded"] += int((~fresh).sum())
        counts["before_obstacles"] += int(fresh.sum())
        # The central ray cheaply filters blocked views before testing all nine.
        for fractions in ([0], np.linspace(-.49, .49, 9)):
            v = np.flatnonzero(fresh)
            origins = (mid[i[v], None] + .08 * n[i[v], None]
                       + (b[i[v]] - a[i[v]])[:, None] * np.asarray(fractions)[None, :, None])
            targets_xy = np.repeat(pos[j[v]], len(fractions), axis=0)
            lines = shp.linestrings(np.stack([origins.reshape((-1, 2)), targets_xy], axis=1))
            hit = obstacles.query(lines, predicate="intersects")[0]
            fresh[v[hit // len(fractions)]] = False
        counts["nine_rays_clear"] += int(fresh.sum())
        for m in np.flatnonzero(fresh):
            score = 2 * (1 - cosine[m]) + 12 / far[m] + 70 / span[m] + max(0, 10 - reach[m]) / 4
            candidate = (float(score), int(j[m]), float(cosine[m]), float(span[m]), float(far[m]), float(reach[m]))
            k = int(i[m] + start)
            selected[k] = min(selected.get(k, candidate), candidate)

    groups = defaultdict(list)
    by_reason, named, unseen = Counter(), Counter(), Counter()
    for i, (score, j, cosine, span, pm, reach) in selected.items():
        s = sites[i]
        key = s["key"]
        if key in omitted or ids[j] in attempted.get(key, ()):
            raise ValueError("Reused observation")
        height = eaves.get(key) or (22 if s["h"] <= 5 else s["h"])
        reason = reasons.get(key, "retry")
        by_reason[reason] += 1
        novel = bool(street[key] and street[key] not in surveyed)
        if street[key]:
            named[street[key]] += 1
        if novel:
            unseen[street[key]] += 1
        counts["reaches_10m" if reach >= 10 else "reaches_8m"] += 1
        groups[j].append(s | dict(
            plan="ground_pin", first=key not in attempted, novel=key not in attempted,
            score=round(score, 4), proposed_full=False, clear_rays=9,
            estimate=min(height, 25), survey_height=bool(eaves.get(key)), prior_reason=reason,
            incidence=round(cosine, 3), lower_span=round(span, 1), far_pm=round(pm, 2),
            nominal_reach=round(reach, 2), new_street=novel,
        ))
    order = sorted(groups, key=lambda j: (not any(s["new_street"] for s in groups[j]),
                                         min(s["score"] for s in groups[j]), j))
    path = OUT / "ground_pinhole.jsonl"
    with path.with_suffix(".part").open("w") as out:
        for j, src in zip(order, photos.take(pa.array(order, type=pa.int64())).to_pylist(), strict=True):
            if (src["licence"] != "etalab-2.0" or not src["url"].startswith(HOST + "derivates/")
                    or not src["url"].endswith("/sd.jpg") or src["author"] != "immergis"):
                raise ValueError("Unexpected source")
            src.update(date=src["date"].isoformat() + "Z", gps=pos[j].tolist(), height=CAM_HEIGHT,
                       path="rect/" + src["id"] + ".jpg", projection="pinhole", fov=ANGLE)
            counts["cached"] += int((DIR / src["path"]).is_file())
            out.write(compact({"source": src, "sites": groups[j]}) + "\n")
    path.with_suffix(".part").replace(path)
    counts.update(cameras=len(order), walls=len(selected), named_streets=len(named))
    report = dict(proposals_only=True, counts=counts, reason=by_reason, new_streets=unseen)
    (OUT / "ground_pinhole.json").write_text(json.dumps(report, indent=2, ensure_ascii=False) + "\n")
    print(compact(report))


if __name__ == "__main__":
    import argparse
    from pathlib import Path

    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--ground", type=Path, metavar="RELEASE",
                       help="Plan unattempted pinhole views reaching at least the first upper floor")
    modes.add_argument("--adjacent", type=Path, metavar="RELEASE",
                       help="Audit additional compatible Etalab views of inferred walls in RELEASE")
    args = parser.parse_args()
    if args.ground:
        ground(args.ground)
    elif args.adjacent:
        adjacent(args.adjacent)
    else:
        main()
