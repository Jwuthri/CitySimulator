"""python -m citysim.streets build | compare"""

import argparse
from pathlib import Path

from ..gtfs import HOME, TransitNetwork
from ..gtfs.assignment import Plans
from . import ROOT
from .experiment import compare
from .importer import compile_roads, fetch, waterways
from .routing import prepare


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    build = commands.add_parser("build")
    build.add_argument("--source", type=Path)
    build.add_argument("--workers", type=int, default=12, choices=range(1, 33))
    run = commands.add_parser("compare")
    run.add_argument("--checkpoint", type=Path, default=HOME / "learning")
    run.add_argument("--days", type=int, default=20)
    run.add_argument("--cycle", type=int, default=80)
    run.add_argument("--output", type=Path, default=ROOT / "impact")
    args = parser.parse_args()
    with TransitNetwork() as n:
        p = Plans.load(n, HOME / "morning.npz")
        if args.command == "build":
            print(compile_roads(args.source or fetch()))
            waterways(args.source or fetch())
            print(prepare(n, p, workers=args.workers))
        else:
            compare(
                n, p, days=args.days, cycle=args.cycle, checkpoint=args.checkpoint, output=args.output
            )


if __name__ == "__main__":
    main()
