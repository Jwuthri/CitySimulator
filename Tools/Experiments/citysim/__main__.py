"""JSON commands for agents without an embedded Python interpreter."""
import argparse
import json
from pathlib import Path
import sys

from . import Lab, Snapshot, SimulationError
from .data import download, convert, discover, SOURCES
from .lab import CITIES
from .scale import measure


def main():
    cli = argparse.ArgumentParser(prog="python -m citysim")
    cli.add_argument("--threads", type=int, default=2)
    cli.add_argument("--workers", type=int, default=2)
    sub = cli.add_subparsers(dest="command", required=True)
    p = sub.add_parser("snapshot")
    p.add_argument("city", choices=CITIES)
    p.add_argument("output", type=Path)
    p.add_argument("--warmup", type=int, default=0)
    p = sub.add_parser("run")
    p.add_argument("snapshot", type=Path)
    p.add_argument("actions", type=Path, help="JSON mapping of experiment names to lists of changes")
    p.add_argument("output", type=Path)
    p.add_argument("--days", type=int, required=True)
    p = sub.add_parser("compare")
    p.add_argument("scenario")
    p.add_argument("baseline")
    p = sub.add_parser("replay")
    p.add_argument("snapshot")
    p = sub.add_parser("benchmark")
    p.add_argument("--blocks", nargs="+", type=int, default=[10, 100, 250, 500, 1000])
    p = sub.add_parser("discover")
    p.add_argument("query")
    p = sub.add_parser("fetch")
    p.add_argument("source", choices=SOURCES)
    p.add_argument("output", type=Path)
    p.add_argument("--hour", help="Required for traffic, ISO hour including timezone")
    p = sub.add_parser("convert")
    p.add_argument("raw", type=Path)
    p.add_argument("output", type=Path)
    args = cli.parse_args()
    if args.command == "discover":
        return discover(args.query)
    if args.command == "fetch":
        return {"rows": download(args.source, args.output, args.hour)}
    if args.command == "convert":
        return convert(args.raw, args.output)["counts"]
    if args.command == "compare":
        return Snapshot.load(args.scenario).compare(Snapshot.load(args.baseline))

    lab = Lab(workers=args.workers, threads=args.threads)
    if args.command == "benchmark":
        return list(measure(lab, args.blocks))
    if args.command == "snapshot":
        root = lab.snapshot(args.city, warmup=args.warmup)
        root.save(args.output)
        return {"snapshot": root.id, "metrics": root.metrics, "rail": root.rail}
    root = Snapshot.load(args.snapshot)
    if args.command == "replay":
        return {"verified": lab.replay(root).id}
    specs = json.loads(args.actions.read_text())
    if not isinstance(specs, dict) or not specs:
        raise ValueError("Expected a nonempty object of named scenarios")
    batch = {}
    for name, changes in specs.items():
        if not name.isidentifier() or not isinstance(changes, list):
            raise ValueError("Use identifier names and lists of actions")
        run = root.fork()
        for action in changes:
            run = run.change(**action)
        batch[name] = run
    runs = lab.parallel(batch, args.days)
    args.output.mkdir(parents=True, exist_ok=False)
    for name, snapshot in runs.items():
        snapshot.save(args.output / (name + ".json"))
    return {k: v.metrics for k, v in runs.items()}


if __name__ == "__main__":
    try:
        print(json.dumps(main(), ensure_ascii=False, indent=2))
    except (SimulationError, ValueError, OSError, KeyError, TypeError) as error:
        print(json.dumps(dict(error=str(error))), file=sys.stderr)
        sys.exit(1)
