"""python -m citysim.day prepare | plan"""

import argparse
from pathlib import Path

from . import DATA
from .build import prepare
from .planner import GOALS, plan
from .services import Shock
from .world import World


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    commands = cli.add_subparsers(dest="command", required=True)
    build = commands.add_parser("prepare")
    build.add_argument("--workers", type=int, default=6, choices=range(1, 33))
    build.add_argument("--offline", action="store_true")
    build.add_argument("--seed", type=int, default=42)
    run = commands.add_parser("plan")
    run.add_argument("--output", type=Path, default=DATA / "lab")
    run.add_argument("--seed", type=int, default=42)
    run.add_argument("--budget", type=int, default=7)
    run.add_argument("--goal", choices=GOALS, default="Balanced")
    run.add_argument("--zone", default="75112")
    run.add_argument(
        "--start", type=int, default=1020, help="Local minutes after midnight"
    )
    run.add_argument(
        "--end", type=int, default=1200, help="Local minutes after midnight"
    )
    run.add_argument("--loss", type=float, default=1.0)
    run.add_argument(
        "--closure", type=int, default=-1, help="Directed road edge to close"
    )
    run.add_argument("--max-low-income-delay", type=float, default=0.25)
    args = cli.parse_args()
    if args.command == "prepare":
        prepare(args.workers, args.seed, args.offline)
    else:
        shock = Shock(args.zone, args.start, args.end, args.loss, args.closure)
        world = World(args.output, args.seed)
        result = plan(
            world,
            shock=shock,
            budget=args.budget,
            goal=args.goal,
            max_low_income_delay=args.max_low_income_delay,
        )
        for name, i in result["winners"].items():
            print(name, result["trials"][i]["actions"])
        print(args.output / "report.json")


if __name__ == "__main__":
    main()
