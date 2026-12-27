import argparse
import json
import sys
from pathlib import Path

from . import HOME, TransitNetwork, compile_feed, fetch


def main():
    parser = argparse.ArgumentParser(prog="python -m citysim.gtfs")
    parser.add_argument("--network", type=Path, default=HOME / "network")
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("info")
    commands.add_parser("routes").add_argument("--mode")
    commands.add_parser("search").add_argument("text")
    commands.add_parser("fetch").add_argument("--output", type=Path, default=HOME / "feed.zip")
    commands.add_parser("import").add_argument("--source", type=Path, default=HOME / "feed.zip")
    commands.add_parser("connections").add_argument("stop")
    commands.add_parser("trip").add_argument("trip_id")
    p = commands.add_parser("line")
    p.add_argument("route")
    p.add_argument("day")
    p.add_argument("--direction", type=int, choices=(0, 1), default=0)
    for name in ("departures", "headways"):
        p = commands.add_parser(name)
        for arg in ("stop", "day", "start", "end"):
            p.add_argument(arg)
        p.add_argument("--route")
    p = commands.add_parser("journey")
    for arg in ("origin", "destination", "day", "time"):
        p.add_argument(arg)
    p.add_argument("--close", action="append", default=[])
    p.add_argument("--mode", action="append", default=[])
    p = commands.add_parser("serve")
    p.add_argument("--port", type=int, default=8765)
    p.add_argument("--open", action="store_true")
    a = parser.parse_args()
    cmd = a.command
    if cmd == "fetch":
        return str(fetch(a.output))
    if cmd == "import":
        return compile_feed(a.source, a.network)
    with TransitNetwork(a.network) as n:
        if cmd == "info":
            return n.meta
        if cmd == "routes":
            return [r for r in n.routes if not a.mode or r["mode"] == a.mode]
        if cmd == "search":
            return n.search(a.text)
        if cmd == "connections":
            return n.connections(a.stop)
        if cmd == "trip":
            return n.trip(a.trip_id, True)
        if cmd == "line":
            return n.line(a.route, a.day, a.direction)
        if cmd in ("departures", "headways"):
            return getattr(n, cmd)(a.stop, a.day, a.start, a.end, a.route)
        if cmd == "journey":
            return n.journey(a.origin, a.destination, a.day, a.time, modes=a.mode, closed_routes=a.close)
        if cmd == "serve":
            from .viewer import serve

            serve(n, a.port, a.open)


if __name__ == "__main__":
    try:
        print(json.dumps(main(), ensure_ascii=False, indent=2))
    except (ValueError, KeyError, OSError) as exc:
        print(json.dumps({"error": str(exc)}), file=sys.stderr)
        sys.exit(1)
