"""Build immutable player inputs and compare the same poses from three fresh QA processes."""

import argparse
import json
from pathlib import Path

import infer
import luna
import numpy as np
from draw import C, D, digest, save
from emit import parameters
from verify import check_frames, read

T = D / "Models"
MUSE = "meta-models/Muse-Glimmer-1.5-30B-GGUF:INT4-Q4_K"
MODELS = {"qwen": infer.MODEL, "muse": MUSE, "luna": luna.MODEL}


def load(p):
    return json.loads(p.read_text())


def prediction(name, key):
    path = (D if name == "qwen" else T / name) / "predictions"
    rec = load(path / (key + ".json"))
    raw = load(path / (key + ".response.json"))
    original = read("predictions/" + key + ".json")
    if (
        rec["key"] != key
        or rec["model"] != MODELS[name]
        or raw["model"] != rec["model"]
        or rec["wall_sha256"] != original["wall_sha256"]
        or rec["wall_sha256"] != digest(C / (key + "-wall.jpg"))
    ):
        raise ValueError((key, name, "input mismatch"))
    result = luna.output(raw) if name == "luna" else json.loads(raw["choices"][0]["message"]["content"])
    if result != rec["result"] or set(result) != set(infer.props):
        raise ValueError(key)
    for field, rule in infer.props.items():
        v = result[field]
        if type(v) is not {"string": str, "integer": int, "boolean": bool}[rule["type"]]:
            raise ValueError(field)
        if "enum" in rule and v not in rule["enum"]:
            raise ValueError(field)
        if "minimum" in rule and not rule["minimum"] <= v <= rule["maximum"]:
            raise ValueError(field)
    return result, rec["seconds"]


def trial(name):
    folder = T / name
    folder.mkdir(parents=True, exist_ok=True)
    rows = []
    for s in read("manifest.json")["sites"]:
        k = s["key"]
        model, _ = prediction(name, k)
        g = parameters(s, model)
        if name == "qwen" and (g != s["geometry"] or model != s["model"]):
            raise ValueError("Control differs")
        # Match emit.py field names and its five-decimal precision.
        rows.append(
            {
                "key": k,
                **{("groundUse" if f == "ground" else f): v for f, v in model.items()},
                "ground": round(g["ground"], 5),
                "eave": round(g["eave"], 5),
                "centres": [round(v, 5) for v in g["centres"]],
            }
        )
    return {"model": MODELS[name], "sites": rows}


def verify_trial(name, data):
    folder = T / name
    source = trial(name)
    loaded = load(folder / "loaded.json")
    if source != load(folder / "trial.json") or loaded["model"] != source["model"]:
        raise ValueError(name)
    rows = {s["key"]: s for s in loaded["sites"]}
    for s in source["sites"]:
        for k, v in s.items():
            x = rows[s["key"]][k]
            if k in ["eave", "ground", "centres"]:
                np.testing.assert_allclose(x, v, atol=1e-5, rtol=0)
            elif x != v:
                raise ValueError((name, s["key"], k, v, x))
    results, triangles = check_frames(data, folder)
    for k, v in results.items():
        photo = "photo-" + k + ".jpg"
        if v["hashes"][photo] != read("checks.json")["views"][k]["hashes"][photo]:
            raise ValueError(photo)
    save(
        folder / "checks.json",
        {"views": results, "triangles": triangles, "trial_sha256": digest(folder / "trial.json")},
    )
    return triangles, rows


def gallery():
    data = read("manifest.json")
    review = load(T / "review.json")
    sites = data["sites"]
    stats = {}
    controls = None
    for name in MODELS:
        triangles, rows = verify_trial(name, data)
        fixed = {
            k: [s[f] for f in ("address", "places", "startX", "startZ", "vertices", "edge")]
            for k, s in rows.items()
        }
        if controls is not None and fixed != controls:
            raise ValueError("Changed street metadata")
        controls = fixed
        hits = []
        elapsed = 0
        for s in sites:
            k = s["key"]
            m, seconds = prediction(name, k)
            elapsed += seconds
            s.setdefault("variants", {})[name] = m
            if k in review["rows"]:
                truth = review["rows"][k]
                test = [m["upper_floors"], m["bays"], m["shutters"] != "none"]
                matches = [x == y for x, y in zip(test, truth, strict=True)]
                hits.append([*matches, all(matches[:2]), all(matches)])
        stats[name] = {
            "triangles": triangles,
            "hits": np.sum(hits, axis=0).tolist(),
            "n": len(hits),
            "recorded_seconds": elapsed,
            "cutoffs": len(list((T / name / "predictions").glob("*.cutoff.json"))),
        }
        print(name, stats[name])
    save(T / "summary.json", stats)
    obj = {"sites": sites, "stats": stats, "review": review, "street": data["street"]}
    html = Path(__file__).with_name("models.html").read_text()
    (T / "compare.html").write_text(html.replace("__TRIAL__", json.dumps(obj).replace("</", "<\\/")))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["prepare", "gallery", "muse"])
    action = parser.parse_args().action
    if action == "muse":
        (T / "muse").mkdir(exist_ok=True, parents=True)
        infer.run(MUSE, T / "muse", retry_length=True)
    elif action == "prepare":
        for name in MODELS:
            data = trial(name)
            save(T / name / "trial.json", data)
            print(name, len(data["sites"]))
    else:
        gallery()
