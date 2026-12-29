"""Run or inspect a headless activity experiment."""

import argparse
import json
from pathlib import Path

from . import ROOT
from .forecast import run
from .population import SEED, WEIGHT
from .report import export
from .score import score
from .timeline import occupancy, population, resident, snapshot


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    for name in ("forecast", "score", "report", "resident", "snapshot"):
        cmd = commands.add_parser(name)
        cmd.add_argument("--folder", type=Path, default=ROOT / "study")
        if name == "forecast":
            cmd.add_argument("--seed", type=int, default=SEED)
            cmd.add_argument("--weight", type=int, default=WEIGHT)
        if name == "report":
            cmd.add_argument("--blind", action="store_true")
        if name == "resident":
            cmd.add_argument("person", type=int)
        if name == "snapshot":
            cmd.add_argument("minute", type=int)
    args = parser.parse_args()
    folder = args.folder
    if args.command == "forecast":
        _, sha = run(folder, args.weight, args.seed)
        print("Locked", sha)
        export(folder, blind=True)
    elif args.command == "score":
        print(json.dumps(score(folder)["scores"], indent=2))
        export(folder)
    elif args.command == "report":
        export(folder, args.blind)
    elif args.command == "resident":
        print(json.dumps(resident(folder, args.person), indent=2, ensure_ascii=False))
    else:
        print(
            json.dumps(snapshot(occupancy(population(folder)), args.minute), indent=2)
        )


if __name__ == "__main__":
    main()
