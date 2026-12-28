"""Compare two local Mac players with the same camera, city and cache warmup."""

import argparse
import csv
import json
import math
import os
import re
import statistics
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PLAYER = ROOT / "Build/Fusion-Master/Tidehaven.app"


def run(app, output, key, flags):
    player = app.resolve() / "Contents/MacOS/Tidehaven"
    log = output / (key + ".log")
    scratch = tempfile.mkdtemp(prefix=key, dir=output)
    with (output / (key + ".time")).open("w") as metrics:
        subprocess.run(
            ["/usr/bin/time", "-l", str(player), "-screen-fullscreen", "0",
             "-screen-width", "1600", "-screen-height", "960", "-logFile", str(log),
             "-havenDense", "-havenPan", "-havenPanCsv", *flags],
            env={**os.environ, "TMPDIR": scratch + "/"},
            stdout=subprocess.DEVNULL, stderr=metrics, timeout=240, check=True,
        )
    text = log.read_text()
    if ("Camera finished" not in text or "1600x960" not in text
            or re.search("Native Crash Reporting|Exception:|ERROR:|Shader error|failed", text)):
        raise RuntimeError("Invalid replay in " + str(log))
    peak = re.search(r"(\d+)\s+maximum resident set size", Path(metrics.name).read_text())
    result = {"peak_MiB": round(int(peak[1]) / 2**20, 1)}
    with Path(str(log) + ".csv").open() as data:
        frames = list(csv.DictReader(data))
    for city in ("Eastbank", "Tokyo"):
        sample = [f for f in frames if f["city"] == city]
        if len(sample) != 600:
            raise RuntimeError(f"{len(sample)} frames for {city}")
        times = sorted(float(f["wall_ms"]) for f in sample)
        result[city] = dict(p95=times[math.ceil(.95 * len(times)) - 1],
                            maximum=max(times), stalls=sum(t >= 100 for t in times),
                            unfocused=sum(f["focused"] != "1" for f in sample),
                            collections=sum(int(f["collections"]) for f in sample))
    print(key, result, flush=True)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before", type=Path, help="Baseline .app. Defaults to the new player with the classic switches.")
    parser.add_argument("--after", type=Path, default=PLAYER)
    parser.add_argument("--runs", type=int, default=3)
    parser.add_argument("--output", type=Path, default=ROOT / "Build/StreetStudy/bench",
                        help="Write captures, timings and report to this directory.")
    args = parser.parse_args()
    if args.runs < 1:
        parser.error("Provide at least one pair")
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    classic = ["-classicHud", "-classicLighting", "-classicBuildings", "-classicFrontage"]
    captures = {"before": [], "after": []}
    for i in range(args.runs):
        for name in captures:
            before = name == "before"
            app = (args.before or args.after) if before else args.after
            flags = classic if before and not args.before else []
            captures[name].append(run(app, output, f"{name}-{i+1}", flags))
    summary = {}
    for city in ("Eastbank", "Tokyo"):
        base, new = [statistics.median(r[city]["p95"] for r in rows) for rows in captures.values()]
        summary[city] = {"before_ms": base, "after_ms": new, "change_pct": round(100*(new/base-1), 2)}
    old, new = [max(r["peak_MiB"] for r in rows) for rows in captures.values()]
    summary["peak_difference_MiB"] = round(new - old, 1)
    report = dict(baseline=str(args.before or "classic switches"), runs=captures, summary=summary)
    (output / "report.json").write_text(json.dumps(report, indent=2) + "\n")
    print(summary)


if __name__ == "__main__":
    main()
