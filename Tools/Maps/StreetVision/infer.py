"""One constrained local vision request per wall. No model for missing metadata."""

import base64
import json
import time

import requests
from draw import C, D, digest, save

MODEL = "unsloth/Qwen4-35B-A3B-GGUF:UD-Q4_K_M"
URL = "http://127.0.0.1:18637/v1/chat/completions"


def choices(*values):
    return {"type": "string", "enum": list(values)}


def integer(a, b):
    return {"type": "integer", "minimum": a, "maximum": b}


palette = ["black", "charcoal", "cream", "white", "blue", "green", "red", "brown", "gold", "gray"]
props = {
    "upper_floors": integer(1, 8),
    "bays": integer(1, 14),
    "wall": choices(
        "pale limestone",
        "white plaster",
        "cream render",
        "sandstone",
        "red brick",
        "brown brick",
        "gray stone",
        "pink render",
    ),
    "masonry": choices("smooth", "block", "rusticated", "brick"),
    "roof": choices("mansard", "slate", "zinc", "terracotta", "flat"),
    "dormers": choices("none", "rectangular", "arched"),
    "shutters": choices("none", "white", "gray", "green", "blue", "brown"),
    "frames": choices(*palette),
    "window_shape": choices("tall", "standard", "wide"),
    "railings": choices("none", "individual", "continuous", "both"),
    "long_balcony_floor": integer(0, 8),
    "top_balcony": {"type": "boolean"},
    "ornament": choices("minimal", "moulded", "ornate"),
    "ground": choices("shops", "gallery", "cafe", "hotel", "residential", "garage", "institution"),
    "shop_trim": choices(*palette),
    "awning": choices("none", *palette),
    "arched_ground": {"type": "boolean"},
    "door_bay": integer(0, 14),
    "door_color": choices(*palette),
    "occlusion": choices("light", "moderate", "heavy"),
}
schema = {"type": "object", "properties": props, "required": list(props), "additionalProperties": False}
PROMPT = """Measure the main building facade in this rectified street photograph. It spans a mapped frontage of {width:.1f} metres. Ignore slivers of adjoining buildings, cars, street furniture and reflections. The top edge may be smeared by projection. Read the regular facade below the roof. Return the observed facade as JSON. upper_floors counts rows of full storey windows ABOVE the ground floor, excluding attic dormers. bays counts vertical window axes across the frontage, counting paired casements as a single window. Use the dominant finish. frames means the window sash colour. long_balcony_floor is the first continuous balcony row, counted up from 1 above ground, or 0 if absent. top_balcony indicates a continuous rail on the last full floor. door_bay is the main door's column from left starting at 1, or 0 if unclear. Choose the closest material or colour. Never guess text or place names."""


def run(model=MODEL, folder=D, retry_length=False):
    out = folder / "predictions"
    out.mkdir(exist_ok=True)
    session = requests.Session()
    session.trust_env = False
    for f in json.loads((D / "sites.json").read_text()):
        k = f["key"]
        wall = C / (k + "-wall.jpg")
        dst = out / (k + ".json")
        if dst.exists():
            cached = json.loads(dst.read_text())
            if cached["model"] != model or cached["wall_sha256"] != digest(wall):
                raise ValueError(
                    f"Stale predictions in {out}. Use a clean results folder for a new draw."
                )
            continue
        raw = out / (k + ".response.json")
        cutoff = out / (k + ".cutoff.json")
        if raw.exists():
            previous = json.loads(raw.read_text())
            if (
                retry_length
                and not cutoff.exists()
                and previous["model"] == model
                and previous["choices"][0]["finish_reason"] == "length"
            ):
                raw.rename(cutoff)
            else:
                raise ValueError(
                    f"Previous response for {k} failed parsing. Preserve it for evaluation."
                )
        data = base64.b64encode(wall.read_bytes()).decode("ascii")
        content = [
            {"type": "image_url", "image_url": {"url": "data:image/jpeg;base64," + data}},
            {"type": "text", "text": PROMPT.format(width=f["width"])},
        ]
        body = {
            "model": model,
            "messages": [{"role": "user", "content": content}],
            "temperature": 0,
            "max_tokens": 750,
            "reasoning_effort": "none",
            "response_format": {
                "type": "json_schema",
                "json_schema": {"name": "facade", "strict": True, "schema": schema},
            },
        }
        elapsed = 0.0
        while True:
            if retry_length and cutoff.exists():
                body["max_tokens"] = 4096
            start = time.monotonic()
            response = session.post(URL, json=body, timeout=240)
            if not response.ok:
                raise ValueError(response.text[:500])
            answer = response.json()
            elapsed += time.monotonic() - start
            save(raw, answer)
            if (
                retry_length
                and not cutoff.exists()
                and answer["choices"][0]["finish_reason"] == "length"
            ):
                raw.rename(cutoff)
                continue
            break
        result = json.loads(answer["choices"][0]["message"]["content"])
        if set(result) != set(props):
            raise ValueError(k)
        save(
            dst,
            {
                "key": k,
                "model": model,
                "wall_sha256": digest(wall),
                "seconds": elapsed,
                "result": result,
            },
        )
        print(k, round(elapsed, 2), "seconds", answer.get("usage", {}).get("total_tokens"), flush=True)


if __name__ == "__main__":
    run()
