"""Run historical intervention tests."""

import argparse
import json
from pathlib import Path

from . import ROOT
from .report import export


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument(
        "action", choices=["forecast", "score", "branches", "evaluate", "report"]
    )
    cli.add_argument("--folder", type=Path, default=ROOT / "study")
    cli.add_argument("--blind", action="store_true")
    args = cli.parse_args()
    if args.action == "forecast":
        from .forecast import run

        print(run(args.folder))
    if args.action == "score":
        from .score import score

        print(json.dumps(score(args.folder)["groups"], indent=2))

    if args.action == "branches":
        from .followup import run as followup

        print(followup(args.folder / "branches"))
    if args.action == "evaluate":
        from .validation import score as evaluate

        print(json.dumps(evaluate(args.folder / "branches")["groups"], indent=2))
    export(args.folder, args.blind or args.action == "forecast")


if __name__ == "__main__":
    main()
