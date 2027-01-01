"""One GPT-6 Luna Responses request per original Paris trial input, without retries."""

import argparse
import base64
import json
import os
import time

import requests
from draw import C, D, digest, save
from infer import PROMPT, schema

MODEL = "gpt-6-luna"
OUT = D / "Models/luna/predictions"


def output(response):
    if response["status"] != "completed" or not response["model"].startswith(MODEL):
        raise ValueError(response["status"])
    (text,) = [
        c["text"]
        for item in response["output"]
        if item["type"] == "message"
        for c in item["content"]
        if c["type"] == "output_text"
    ]
    return json.loads(text)


def run(*, out=OUT, prompt=PROMPT, fields=schema):
    sites = json.loads((D / "sites.json").read_text())
    if len(sites) != 16 or [s["key"] for s in sites] != [f"v{i:02}" for i in range(1, 17)]:
        raise ValueError("This run is scoped to the 16 saved frontages")
    manifest = json.loads((D / "manifest.json").read_text())
    if manifest["osm"] != 4227121 or manifest["seed"] != 278290035499465:
        raise ValueError("Unexpected street")
    out.mkdir(exist_ok=True, parents=True)
    session = requests.Session()
    session.trust_env = False
    session.headers["Authorization"] = "Bearer " + os.environ["OPENAI_API_KEY"]
    for site, control in zip(sites, manifest["sites"], strict=True):
        k = site["key"]
        wall = C / (k + "-wall.jpg")
        sha = digest(wall)
        orig = json.loads((D / "predictions" / (k + ".json")).read_text())
        if sha != orig["wall_sha256"] or site["width"] != control["width"] or control["key"] != k:
            raise ValueError(k)
        marker = out / (k + ".sent")
        if marker.exists():
            continue
        data = base64.b64encode(wall.read_bytes()).decode("ascii")
        body = {
            "model": MODEL,
            "store": False,
            "reasoning": {"effort": "low"},
            "max_output_tokens": 4096,
            "input": [
                {
                    "role": "user",
                    "content": [
                        {"type": "input_image", "image_url": "data:image/jpeg;base64," + data},
                        {"type": "input_text", "text": prompt.format(width=site["width"])},
                    ],
                }
            ],
            "text": {
                "format": {"type": "json_schema", "name": "facade", "strict": True, "schema": fields}
            },
        }
        with marker.open("x") as stream:
            stream.write(sha)
        start = time.monotonic()
        response = session.post(
            "https://api.openai.com/v1/responses", json=body, timeout=180, allow_redirects=False
        )
        elapsed = time.monotonic() - start
        answer = response.json()
        save(out / (k + ".response.json"), answer)
        if not response.ok:
            raise ValueError((k, response.status_code, answer.get("error", {}).get("code")))
        result = output(answer)
        save(
            out / (k + ".json"),
            {"key": k, "model": MODEL, "wall_sha256": sha, "seconds": elapsed, "result": result},
        )
        print(k, round(elapsed, 2), answer["model"], answer["usage"]["total_tokens"], flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--send-16", action="store_true", required=True)
    parser.parse_args()
    run()
