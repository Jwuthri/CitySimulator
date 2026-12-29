"""Freeze the historical forecast, then evaluate separately."""

import argparse
import json
from pathlib import Path

from ..activity.population import SEED, WEIGHT
from . import ROOT


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    commands = cli.add_subparsers(dest="action", required=True)
    for action in ("forecast", "score", "report"):
        cmd = commands.add_parser(action)
        cmd.add_argument("--folder", type=Path, default=ROOT / "study")
        if action == "forecast":
            cmd.add_argument("--weight", type=int, default=WEIGHT)
            cmd.add_argument("--seed", type=int, default=SEED)
        if action == "report":
            cmd.add_argument("--blind", action="store_true")
    args = cli.parse_args()
    if args.action == "forecast":
        from .forecast import run
        from .scenario import save

        experiment, sha = run(args.folder, args.weight, args.seed)
        print(sha, flush=True)
        save(args.folder, experiment)
    elif args.action == "score":
        from .audit import audit
        from .score import score

        print(json.dumps(score(args.folder)["scores"], indent=2))
        audit(args.folder)
    from .report import export

    export(args.folder, args.action == "forecast" or getattr(args, "blind", False))


if __name__ == "__main__":
    main()
