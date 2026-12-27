"""Command line access to regional demand, frozen journeys and capacity branches."""

import argparse
import json
import sys
from pathlib import Path

from . import HOME, TransitNetwork
from .census import DATA, compile_demand, fetch_sources


def cli():
    parser = argparse.ArgumentParser(prog="python -m citysim.gtfs.commute")
    parser.add_argument("--network", type=Path, default=HOME / "network")
    parser.add_argument("--data", type=Path, default=DATA)
    parser.add_argument("--plans", type=Path, default=HOME / "morning.npz")
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("prepare").add_argument("--offline", action="store_true")
    cmd = commands.add_parser("plan")
    cmd.add_argument("day")
    cmd.add_argument("--weight", type=int, default=5)
    cmd.add_argument("--participation", type=float, default=0.75)
    cmd.add_argument("--workers", type=int, default=6)
    cmd.add_argument("--seed", type=int, default=42)
    cmd.add_argument("--close", action="append", default=[])
    cmd.add_argument("--grace", type=int, default=120)
    cmd.add_argument("--radius", type=int, default=600)
    cmd = commands.add_parser("run")
    cmd.add_argument("output", type=Path)
    cmd.add_argument("--capacity", action="append", default=[], metavar="MODE_OR_ROUTE=PLACES")
    cmd = commands.add_parser("rider")
    cmd.add_argument("output", type=Path)
    cmd.add_argument("id", type=int)
    cmd = commands.add_parser("compare")
    cmd.add_argument("control", type=Path)
    cmd.add_argument("experiment", type=Path)
    args = parser.parse_args()
    if args.command == "compare":
        return compare(args.control, args.experiment)
    with TransitNetwork(args.network) as n:
        if args.command == "prepare":
            if not args.offline:
                fetch_sources(args.data)
            return compile_demand(n, args.data)
        from .assignment import Plans, plan
        from .capacity import Boarding

        if args.command == "plan":
            if args.plans.exists() or args.plans.suffix != ".npz":
                raise ValueError("Choose a new .npz file for the plans")
            p = plan(
                n,
                args.day,
                args.data,
                weight=args.weight,
                participation=args.participation,
                seed=args.seed,
                workers=args.workers,
                closed=args.close,
                grace=args.grace,
                radius=args.radius,
            )
            p.save(args.plans)
            return {"file": str(args.plans), "legs": len(p.legs), "meta": p.meta}
        if args.command == "run" and args.output.exists():
            raise ValueError("Choose a new directory for the experiment")
        p = Plans.load(n, args.plans)
        if args.command == "rider":
            return Boarding.load(n, p, args.output).passenger(args.id)
        overrides = {}
        for entry in args.capacity:
            key, value = entry.rsplit("=", 1)
            if key in n.meta["by_mode"]:
                overrides.update({r["id"]: int(value) for r in n.routes if r["mode"] == key})
            else:
                overrides[key] = int(value)
        run = Boarding(n, p, overrides)
        run.save(args.output)
        return run.summary()


def compare(control, experiment):
    import numpy as np

    a, b = [json.loads((d / "report.json").read_text()) for d in (control, experiment)]
    if a["meta"] != b["meta"]:
        raise ValueError("Capacity branches must use the same frozen demand and schedule")
    with np.load(control / "results.npz") as src, np.load(experiment / "results.npz") as alt:
        x, y = src["arrival"], alt["arrival"]
    paired = (x >= 0) & (y >= 0)
    w = a["meta"]["weight"]
    delta = (y[paired] - x[paired]).astype("i8")
    return {
        "control": a["summary"],
        "experiment": b["summary"],
        "earlier": int((delta < 0).sum()) * w,
        "later": int((delta > 0).sum()) * w,
        "newly_arrived": int(((x < 0) & (y >= 0)).sum()) * w,
        "newly_stranded": int(((x >= 0) & (y < 0)).sum()) * w,
        "paired_passenger_hours_saved": round(float(-delta.sum() * w / 3600), 2),
    }


if __name__ == "__main__":
    try:
        print(json.dumps(cli(), indent=2, ensure_ascii=False))
    except (ValueError, OSError, KeyError) as e:
        print(json.dumps({"error": str(e)}), file=sys.stderr)
        sys.exit(1)
