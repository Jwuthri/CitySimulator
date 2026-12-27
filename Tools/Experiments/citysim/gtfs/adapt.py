"""Run or extend a regional commuter learning experiment."""

import argparse
import json
import shutil
import sys
from pathlib import Path

import numpy as np

from . import HOME, TransitNetwork
from .assignment import Plans
from .census import DATA
from .learning import Workdays


def load_cache(path, plans):
    if path is None or not path.is_file():
        return None
    with np.load(path, allow_pickle=False) as z:
        if (str(z["plan_hash"]), str(z["graph_hash"])) != (
            plans.meta["plan_hash"],
            plans.meta["graph_hash"],
        ):
            return None
        return dict(z)


def run(n, p, motorists, output, *, days, source=None, options=None, workers=8, cache=None):
    """Branch to a new directory, preserving the complete observation history."""
    if days < 1:
        raise ValueError("Provide at least one workday")
    output = Path(output)
    if output.exists():
        raise FileExistsError("Choose a new experiment folder")
    if source is not None:
        if set(options or {}) - {"overrides"}:
            raise ValueError("A checkpoint preserves its behavioral parameters")
        engine = Workdays.restore(n, p, motorists, source, workers=workers)
        if options:
            engine.change_capacity(options["overrides"])
    else:
        engine = Workdays(
            n, p, motorists, workers=workers, cache=load_cache(cache, p), **(options or {})
        )
    output.mkdir(parents=True)
    for i in range(1, len(engine.steps) + 1):
        name = f"day-{i:04d}.npy"
        shutil.copyfile(Path(source) / name, output / name)
    for _ in range(days):
        summary = engine.step(output)
        if summary["day"] % 5 == 0:
            print(
                "Workday",
                summary["day"],
                "affected passengers",
                summary["affected"],
                file=sys.stderr,
                flush=True,
            )
    engine.save(output)
    return summary


def main():
    cli = argparse.ArgumentParser(prog="python -m citysim.gtfs.adapt")
    cli.add_argument("output", type=Path)
    cli.add_argument("--network", type=Path, default=HOME / "network")
    cli.add_argument("--plans", type=Path, default=HOME / "morning.npz")
    cli.add_argument("--data", type=Path, default=DATA)
    cli.add_argument("--days", type=int, default=60)
    cli.add_argument("--workers", type=int, default=8)
    cli.add_argument("--resume", type=Path)
    cli.add_argument("--seed", type=int)
    cli.add_argument("--fixed", action="store_true")
    for key in ("alpha", "decay", "review", "car-share", "bike-share"):
        cli.add_argument("--" + key, type=float)
    cli.add_argument("--capacity", action="append", default=[], metavar="ROUTE=PLACES")
    a = cli.parse_args()
    options = {
        k: getattr(a, k)
        for k in ("seed", "alpha", "decay", "review", "car_share", "bike_share")
        if getattr(a, k) is not None
    }
    if a.fixed:
        if "review" in options:
            cli.error("Use either --fixed or --review")
        options["review"] = 0.0
    if a.capacity:
        options["overrides"] = {}
        for entry in a.capacity:
            k, v = entry.rsplit("=", 1)
            options["overrides"][k] = int(v)
    with TransitNetwork(a.network) as n:
        p = Plans.load(n, a.plans)
        cars = json.loads((a.data / "motorists.json").read_text())
        return run(
            n,
            p,
            cars,
            a.output,
            days=a.days,
            options=options,
            workers=a.workers,
            source=a.resume,
            cache=a.plans.parent / "alternatives.npz",
        )


if __name__ == "__main__":
    try:
        print(json.dumps(main(), indent=2))
    except (ValueError, OSError, KeyError) as exc:
        cli_error = {"error": str(exc)}
        print(json.dumps(cli_error), file=sys.stderr)
        sys.exit(1)
