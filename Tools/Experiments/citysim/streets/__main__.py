"""python -m citysim.streets build | calibrate | accuracy | forecast | reconstruct | movements | operations | diagnose | mobility | compare"""

import argparse
from pathlib import Path

from ..gtfs import HOME, TransitNetwork
from ..gtfs.assignment import Plans
from .experiment import compare
from .importer import compile_roads, fetch, waterways
from .routing import prepare


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    build = commands.add_parser("build")
    build.add_argument("--source", type=Path)
    build.add_argument("--workers", type=int, default=12, choices=range(1, 33))
    fit = commands.add_parser(
        "calibrate", help="Tune against independent traffic and bus observations"
    )
    fit.add_argument("--offline", action="store_true")
    fit.add_argument("--workers", type=int, choices=range(1, 7), default=2)
    fit.add_argument("--bus-observations", type=Path)
    run = commands.add_parser("compare")
    run.add_argument("--checkpoint", type=Path, default=HOME / "learning")
    run.add_argument("--days", type=int, default=20)
    run.add_argument("--cycle", type=int, default=80)
    run.add_argument("--output", type=Path)
    run.add_argument("--profile", type=Path, help="Apply an explicit calibration profile")
    audit = commands.add_parser(
        "accuracy", help="Replay Paris road counts and export the dashboard"
    )
    audit.add_argument("--workers", type=int, choices=range(1, 7), default=2)
    audit.add_argument("--output", type=Path, default=HOME / "accuracy")
    forecast = commands.add_parser(
        "forecast", help="Fit network demand and replay later Paris mornings"
    )
    forecast.add_argument("--offline", action="store_true")
    commands.add_parser("reconstruct", help="Generate new Paris routes and fit morning demand")
    movement = commands.add_parser(
        "movements", help="Fit independent trips and turn choices without local history"
    )
    movement.add_argument("--offline", action="store_true")
    operations = commands.add_parser(
        "operations",
        help="Model junctions, restrictions, deliveries and closures on withheld streets",
    )
    operations.add_argument("--offline", action="store_true")
    diagnosis = commands.add_parser(
        "diagnose", help="Audit non-ring Paris errors and replay two experiments"
    )
    diagnosis.add_argument("--offline", action="store_true")
    mobility = commands.add_parser(
        "mobility", help="Test driver routes and export the Paris morning forecast"
    )
    mobility.add_argument("--offline", action="store_true")
    args = parser.parse_args()
    if args.command == "mobility":
        from .calibration.mobility import run as mobility_test

        mobility_test(args.offline)
        return
    if args.command == "diagnose":
        from .calibration.diagnosis import run as diagnose

        diagnose(args.offline)
        return
    if args.command == "operations":
        from .calibration.operations import run as replay_operations

        replay_operations(args.offline)
        return
    if args.command == "movements":
        from .calibration.movements import run as movements

        movements(args.offline)
        return
    if args.command == "reconstruct":
        from .calibration.reconstruct import run as reconstruct

        reconstruct()
        return
    if args.command == "forecast":
        from .calibration.network_fit import run as forecast_traffic

        forecast_traffic(args.offline)
        return
    if args.command == "accuracy":
        from .calibration.accuracy import export, run

        export(args.output, *run(args.output, args.workers))
        return
    with TransitNetwork() as n:
        p = Plans.load(n, HOME / "morning.npz")
        if args.command == "build":
            print(compile_roads(args.source or fetch()))
            waterways(args.source or fetch())
            print(prepare(n, p, workers=args.workers))
        elif args.command == "calibrate":
            from .calibration.report import calibrate

            report = calibrate(
                n, p, workers=args.workers, offline=args.offline, observed_bus=args.bus_observations
            )
            print("Selected", report["profile"]["params"])
            for key in ("paris", "suburbs", "congestion", "bus"):
                metric = "rmse" if key == "congestion" else "mae"
                scores = report["scores"]["test"][key]
                print(key, metric, scores["before"][metric], "->", scores["after"][metric])
        else:
            compare(
                n,
                p,
                days=args.days,
                cycle=args.cycle,
                checkpoint=args.checkpoint,
                output=args.output,
                profile=args.profile,
            )


if __name__ == "__main__":
    main()
