"""Validate trial provenance, camera matches and timed pairs before publishing."""
import csv
import json
import re
import tempfile
from statistics import multimode
from pathlib import Path

import numpy as np
from draw import C, digest, save
from elevations import A, PROMPT, SCHEMA
from finish import generate
from floor_bench import F, sequence
from relief import T, compare_loaded, load, prepare, read
from verify import check_frames

models = ["muse", "luna"]


def audit(table):
    # These pre-existing visual estimates never enter fitting or rendering.
    review = load(T/"review.json")
    scores = {}
    for site in table:
        key = site["key"]
        if key not in review["rows"]:
            continue
        f, b, shutters = review["rows"][key]
        rows = site["rows"]
        scores[key] = [len(rows) == f, multimode(len(r["x"]) for r in rows) == [b],
                       any(r["shutters"] != "none" for r in rows) == shutters]
    points = np.array(list(scores.values()))
    return dict(fields=["upper_floors", "unique_modal_bay_count", "visible_shutters"],
                per_site=scores, exact=points.sum(axis=0).tolist(), joint=int(points.all(axis=1).sum()),
                reference_sha256=digest(T/"review.json"), excluded=review["excluded"])


def provenance():
    spec = load(A/"luna/request-spec.json")
    sites = read("manifest.json")["sites"]
    hashes = {s["key"]: digest(C/(s["key"]+"-wall.jpg")) for s in sites}
    if spec != dict(inputs=hashes, prompt=PROMPT, schema=SCHEMA):
        raise ValueError("Request spec changed")
    out = {}
    for model in models:
        folder = A/model/"predictions"
        if model == "luna" and len(list(folder.glob("*.sent"))) != 16:
            raise ValueError("Unexpected send count")
        records = [load(folder/(key+".json")) for key in hashes]
        # prepare checks both the raw responses and the image digests.
        table = prepare(model+"-rows")["sites"]
        out[model] = {
            "visual_check": audit(table),
            "seconds": sum(r["seconds"] for r in records),
            "upper_rows": sum(len(s["rows"]) for s in table),
            "windows": sum(len(r["x"]) for s in table for r in s["rows"]),
            "street_openings": sum(len(s["openings"]) for s in table),
        }
    u = [load(A/"luna/predictions"/(k+".response.json"))["usage"] for k in hashes]
    tokens = sum(v["input_tokens"] for v in u)
    writes = sum(v["input_tokens_details"]["cache_write_tokens"] for v in u)
    hits = sum(v["input_tokens_details"]["cached_tokens"] for v in u)
    generated = sum(v["output_tokens"] for v in u)
    out["luna"].update(input_tokens=tokens, cache_write_tokens=writes, cached_tokens=hits,
                       output_tokens=generated,
                       estimated_usd=((tokens-hits-writes)*.10+hits*.01+writes*.125+generated*.50)/1e6)
    return out


def measurements(ms):
    return dict(fps=1000/ms.mean(), mean_ms=ms.mean(), p95_ms=np.percentile(ms, 95),
                frames=ms.size, over_16_67=int((ms > 1000/60).sum()))


def validate():
    data = read("manifest.json")
    keys = [p["key"] for p in data["poses"] if p["key"].endswith("-street")]
    report = {"extraction": provenance(), "runs": {}, "groups": {}}
    series, tables = {}, {}
    original = read("checks.json")
    header = None
    camera = None
    for tag in sequence:
        folder = F/tag
        name = tag.split(".")[0]
        model = name.split("-")[0]
        trial = load(folder/"trial.json")
        if name not in tables:
            expected = prepare(name.replace("-finish", "-rows"))
            if name.endswith("-finish"):
                with tempfile.TemporaryDirectory() as tmp:
                    generate(expected, Path(tmp))
                    for file in Path(tmp).glob("surface-*.png"):
                        if digest(file) != digest(folder/file.name):
                            raise ValueError(file)
            compare_loaded(trial, json.loads(json.dumps(expected, default=lambda x:x.tolist())), tag)
            tables[name] = {s["key"]: s for s in trial["sites"]}
        else:
            for path in [folder/"trial.json", *folder.glob("surface-*.png")]:
                if digest(path) != digest(F/name/path.name):
                    raise ValueError(path)
        loaded = load(folder/"loaded.json")
        if loaded["model"] != trial["model"]:
            raise ValueError(tag)
        actual = {s["key"]: s for s in loaded["sites"]}
        prior = {s["key"]: s for s in load(T/model/"loaded.json")["sites"]}
        for site in trial["sites"]:
            k = site["key"]
            compare_loaded(actual[k], site, k)
            for field in ["address", "places", "edge", "vertices", "startX", "startZ"]:
                compare_loaded(actual[k][field], prior[k][field], field)
        log = (folder/"player.log").read_text()
        if "Exception:" in log or "Street frame survey finished 16" not in log:
            raise ValueError(tag)
        if name.endswith("-finish") and "Street surface pairs 16" not in log:
            raise ValueError(tag)
        current = re.search(r"Street FPS .*", log)[0]
        poses = re.findall(r"^Street sample (.+)$", log, re.M)
        header, camera = header or current, camera or poses
        if current != header or camera != poses or len(poses)!=16:
            raise ValueError("Changed benchmark conditions "+tag)
        values = re.search(r"StreetVision sites 16 triangles (\d+)/(\d+)/(\d+)", log)
        tris = list(map(int, values.groups()))
        if name in (model, model+"-before") and tris != load(A/"summary.json")[name]["triangles"]:
            raise ValueError("Changed reference mesh")
        if tag == name and name.endswith(("-rows", "-finish")):
            results, triangles = check_frames(data, folder)
            for k, v in results.items():
                photo = "photo-" + k + ".jpg"
                if v["hashes"][photo] != original["views"][k]["hashes"][photo]:
                    raise ValueError(photo)
                if name.endswith("-finish"):
                    shot = "game-"+k+".png"
                    if v["hashes"][shot] == digest(F/(model+"-rows")/shot):
                        raise ValueError("Unchanged appearance "+k)
            save(folder/"checks.json", {"views": results, "triangles": triangles,
                                        "trial_sha256": digest(folder/"trial.json")})
        with (folder/"times.csv").open() as stream:
            rows = list(csv.DictReader(stream))
        if [(r["view"], int(r["frame"])) for r in rows] != [(k,i) for k in keys for i in range(1,121)]:
            raise ValueError("Invalid samples "+tag)
        ms = np.array([float(r["ms"]) for r in rows]).reshape(16,120)
        if not np.all(np.isfinite(ms) & (ms>0)):
            raise ValueError(tag)
        loads = [line for line in (folder/"workloads.log").read_text().splitlines()
                 if not line.endswith("[]") or line.count("Tidehaven")>1 or "'Unity'" in line]
        report["runs"][tag] = measurements(ms) | dict(triangles=tris, busy_samples=loads)
        series.setdefault(name, []).append(ms)
        print(tag, tris, round(1000/ms.mean(),2), "fps", len(loads), "busy samples")
    report["conditions"] = header
    for name, runs in series.items():
        if report["runs"][name]["triangles"] != report["runs"][name+".2"]["triangles"]:
            raise ValueError("Different LOD counts")
        ms = np.hstack(runs)
        report["groups"][name] = measurements(ms) | dict(
            triangles=report["runs"][name]["triangles"],
            by_view={k:measurements(t) for k,t in zip(keys,ms,strict=True)})
    if (F/"start.sha256").read_bytes() != (F/"end.sha256").read_bytes():
        raise ValueError("Assembly changed")
    save(F/"results.json",report)
    return dict(floorSurvey=True, metrics=report, sites=[dict(key=s["key"], number=" / ".join(
        addr["text"].split(data["street"])[0].strip() for addr in s["addresses"]),
        width=s["width"], point=s["location"]) for s in data["sites"]],
        tables={m:tables[m+"-rows"] for m in models})


if __name__ == "__main__":
    payload = validate()
    template = Path(__file__).with_name("relief.html").read_text()
    (F/"compare.html").write_text(template.replace("__RELIEF__", json.dumps(payload).replace("</","<\\/")))
