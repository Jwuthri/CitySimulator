"""Local network explorer and planning controls for the pinned timetable."""

import csv
import gzip
import json
import sys
import webbrowser
from collections import Counter
from functools import lru_cache
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

from .importer import clock, seconds


def overview(n):
    # A small contextual layer for the canvas. Detailed line queries use the dated feed.
    routes = n._trips["route"]
    shapes = [Counter() for _ in n.routes]
    for i, shape in n.db.execute("SELECT i,shape FROM trips"):
        if shape:
            shapes[routes[i]][shape] += 1
    tracks = []
    for r, patterns in zip(n.routes, shapes):
        if r["mode"] in ("bus", "train"):
            patterns = dict(patterns.most_common(1 if r["mode"] == "bus" else 8))
        for shape in patterns:
            row = n.db.execute("SELECT points FROM shapes WHERE id=?", (shape,)).fetchone()
            if not row:
                continue
            points = json.loads(row[0])
            step = max(1, len(points) // 100)
            tracks.append(
                [r["i"], [[round(a, 5), round(b, 5)] for a, b in points[:-1:step] + points[-1:]]]
            )
    return {
        "meta": n.meta,
        "routes": n.routes,
        "tracks": tracks,
        "stations": [[r["id"], r["name"], r["lat"], r["lon"]] for r in n.stops if r["type"] == 1],
    }


def segment(points, start, end):
    """Fit two stops to a forward section of a shape, including looping lines."""

    def distance(p, s):
        return (p[0] - s["lat"]) ** 2 + ((p[1] - s["lon"]) * 0.66) ** 2

    first = best = float("inf")
    left = 0
    section = None
    for j, p in enumerate(points):
        cost = first + distance(p, end)
        if cost < best:
            best, section = cost, (left, j)
        d = distance(p, start)
        if d < first:
            first, left = d, j
    if section and best < (500 / 111320) ** 2:
        a, b = section
        return points[a : b + 1]
    return []


def api(n, path, q):
    if path == "/line":
        return n.line(q["route"], q["day"], int(q["direction"]))
    if path == "/board":
        start = q["time"]
        end = clock(seconds(start) + 3600)
        stop, day = q["stop"], q["day"]
        lines = n.headways(stop, day, start, end)
        platform = n.stops[n.platform_ids(stop)[0]]
        return {
            "station": platform["parent"] or platform["id"],
            "departures": n.departures(stop, day, start, end)[:80],
            "frequencies": lines,
            "transfers": n.connections(stop),
            "windows": n.windows(stop, day),
        }
    if path == "/journey":
        options = [q["close"]] if q.get("close") else []
        result = n.journey(q["origin"], q["destination"], q["day"], q["time"], closed_routes=options)
        if result:
            for leg in result["legs"]:
                points = n.trip(leg["trip"], True)["points"]
                leg["points"] = segment(points, leg["origin"], leg["destination"])
        return result
    if path == "/trip":
        result = n.trip(q["trip"], True)
        for call in result["calls"]:
            call.update(n.stops[n.stop_key[call["stop"]]])
        return result
    raise ValueError("Unknown endpoint")


def serve(network, port=8765, launch=False):
    root = network.path.parent
    scenarios = ("baseline", "larger-buses")

    @lru_cache(1)
    def reports():
        runs = {}
        for name in scenarios:
            path = root / name / "report.json"
            if path.is_file():
                data = json.loads(path.read_text())
                if data["meta"]["timetable"] == network.meta["sha256"]:
                    if runs and data["meta"] != next(iter(runs.values()))["meta"]:
                        continue
                    runs[name] = data
        if not runs:
            raise ValueError(
                "No capacity run for this timetable. See the passenger guide in TRANSIT.md."
            )
        zones = json.loads((root / "demand/zones.json").read_text())
        for z in zones.values():
            z.pop("stations")
            z.update(transit_home=0, transit_work=0)
        with (root / "demand/flows.csv").open() as f:
            for r in csv.DictReader(f):
                zones[r["home"]]["transit_home"] += float(r["transit"])
                zones[r["work"]]["transit_work"] += float(r["transit"])
        return {"zones": zones, "runs": runs}

    @lru_cache(1)
    def plans():
        from .assignment import Plans

        return Plans.load(network, root / "morning.npz")

    @lru_cache(1)
    def diary(revision):
        from .learning_view import Diary

        return Diary(network, plans(), root / "learning")

    @lru_cache(2)
    def simulation(name):
        from .capacity import Boarding

        if name not in reports()["runs"]:
            raise ValueError("Unknown capacity experiment")
        return Boarding.load(network, plans(), root / name)

    def rider(name, i):
        run = reports()["runs"][name]
        match = next((item for item in run["examples"] if item["id"] == i), None)
        result = match or simulation(name).passenger(i)
        for leg in result["legs"]:
            t = leg["actual"] or leg["planned"]
            leg["points"] = segment(
                network.trip(t["trip"], True)["points"], leg["origin"], leg["destination"]
            )
        return result

    @lru_cache(1)
    def crowd_data():
        return gzip.compress(json.dumps(reports(), separators=(",", ":")).encode(), compresslevel=2)

    @lru_cache(1)
    def mapdata():
        return gzip.compress(
            json.dumps(overview(network), separators=(",", ":")).encode(), compresslevel=2
        )

    @lru_cache(1)
    def traffic(revision):
        from ..streets.viewer import TrafficView

        return TrafficView(network, root / "streets")

    class Handler(BaseHTTPRequestHandler):
        def do_POST(self):
            # The only mutation allowed by the viewer is a same-origin lab command.
            from ..planning.viewer import command

            try:
                origin = f"http://127.0.0.1:{self.server.server_port}"
                if (
                    self.path != "/control-action"
                    or self.headers.get("Origin") != origin
                    or "http://" + self.headers.get("Host", "") != origin
                    or self.headers.get_content_type() != "application/json"
                ):
                    self.send_error(403)
                    return
                size = int(self.headers.get("Content-Length", "-1"))
                if not 0 < size <= 2048:
                    raise ValueError("Invalid command size")
                data = command(root / "planning", json.loads(self.rfile.read(size)))
                self.send_response(200)
            except (OSError, ValueError, TypeError, KeyError, ImportError) as exc:
                self.send_response(400)
                data = {"error": str(exc)}
            content = json.dumps(data).encode()
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(content)))
            self.end_headers()
            self.wfile.write(content)

        def do_GET(self):
            url = urlparse(self.path)
            mimetype = "application/json; charset=utf-8"
            code = 200
            zipped = False
            try:
                if url.path == "/":
                    body = Path(__file__).with_name("explorer.html").read_bytes()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/evidence":
                    from ..evidence.report import page

                    body = page().encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/full-day":
                    from ..full_day.report import page
                    from ..full_day.study import REFERENCE

                    trial = root / "full_day" / "trial"
                    body = page(trial if (trial / "forecast.sha256").exists() else REFERENCE).encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/journeys":
                    from ..journeys.report import page
                    from ..journeys.study import REFERENCE

                    folder = root / "journeys" / "study"
                    body = page(folder if (folder / "forecast.sha256").exists() else REFERENCE).encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/shifts":
                    from ..shifts.report import dashboard

                    body = dashboard(root / "shifts" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/years":
                    from ..years.report import dashboard

                    body = dashboard(root / "years" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/worklife":
                    from ..worklife.report import dashboard

                    body = dashboard(root / "worklife" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/access":
                    from ..access.report import dashboard

                    body = dashboard(root / "access" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/history":
                    from ..history.report import dashboard

                    body = dashboard(root / "history" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/tours":
                    from ..tours.report import dashboard

                    body = dashboard(root / "tours" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/tours-person":
                    from ..tours.inspect_day import household, load_day

                    who = int(parse_qs(url.query)["id"][0])
                    body = json.dumps(household(load_day(root / "tours" / "study"), who)).encode()
                elif url.path == "/activity":
                    from ..activity.report import dashboard

                    body = dashboard(root / "activity" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/activity-person":
                    from ..activity.timeline import resident

                    who = int(parse_qs(url.query)["id"][0])
                    body = json.dumps(resident(root / "activity" / "study", who)).encode()
                elif url.path == "/benchmark":
                    from ..benchmark.report import dashboard

                    body = dashboard(root / "benchmark" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/line11":
                    from ..line11.report import dashboard

                    body = dashboard(root / "line11" / "study").encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/investment":
                    from ..investment.report import page

                    body = page().encode()
                    mimetype = "text/html; charset=utf-8"
                elif url.path in ("/control", "/control.js", "/control.css"):
                    filename, mimetype = {
                        "/control": ("control.html", "text/html"),
                        "/control.js": ("control.js", "application/javascript"),
                        "/control.css": ("control.css", "text/css"),
                    }[url.path]
                    body = (Path(__file__).parent.parent / "planning" / filename).read_bytes()
                    mimetype += "; charset=utf-8"
                elif url.path in ("/control-data", "/control-map", "/control-person", "/investment-data"):
                    from ..planning.viewer import geography, person, status

                    args = {k: v[0] for k, v in parse_qs(url.query).items()}
                    if url.path == "/investment-data":
                        payload = status(root / "investment", network.meta["sha256"], args)
                    elif url.path == "/control-map":
                        payload = geography(root)
                    elif url.path == "/control-person":
                        payload = person(root / "planning", args)
                    else:
                        payload = status(root / "planning", network.meta["sha256"], args)
                    body = gzip.compress(json.dumps(payload, allow_nan=False).encode(), compresslevel=2)
                    zipped = True
                elif url.path in ("/rail", "/rail.js", "/rail.css"):
                    filename, mimetype = {
                        "/rail": ("rail.html", "text/html"),
                        "/rail.js": ("rail.js", "application/javascript"),
                        "/rail.css": ("rail.css", "text/css"),
                    }[url.path]
                    body = (Path(__file__).parent.parent / "rail" / filename).read_bytes()
                    mimetype += "; charset=utf-8"
                elif url.path == "/rail-data":
                    from ..rail.report import dashboard

                    payload = dashboard(root, network.meta["sha256"])
                    body = gzip.compress(json.dumps(payload, allow_nan=False).encode(), compresslevel=2)
                    zipped = True
                elif url.path in ("/day", "/day.js", "/day.css"):
                    filename, mimetype = {
                        "/day": ("day.html", "text/html"),
                        "/day.js": ("day.js", "application/javascript"),
                        "/day.css": ("day.css", "text/css"),
                    }[url.path]
                    body = (Path(__file__).parent.parent / "day" / filename).read_bytes()
                    mimetype += "; charset=utf-8"
                elif url.path.startswith("/day-"):
                    from ..day.viewer import query

                    args = {k: v[0] for k, v in parse_qs(url.query).items()}
                    payload = query(root, network.meta["sha256"], url.path, args)
                    body = gzip.compress(json.dumps(payload, allow_nan=False).encode(), compresslevel=2)
                    zipped = True
                elif url.path == "/accuracy":
                    from ..streets.calibration.report import dashboard

                    report = root / "accuracy" / "report.html"
                    if not report.exists():
                        raise ValueError("Run python3 -m citysim.streets accuracy first.")
                    saved = json.loads(report.with_name("profile.json").read_text())
                    if saved["paths"] != dashboard(root, network.meta["sha256"])["profile"]["paths"]:
                        raise ValueError("Rebuild the accuracy report for this network.")
                    body = report.read_bytes()
                    mimetype = "text/html; charset=utf-8"
                elif url.path in ("/calibration", "/calibration.js"):
                    script = url.path.endswith(".js")
                    name = "calibration.js" if script else "calibration.html"
                    body = (Path(__file__).parent.parent / "streets" / "calibration" / name).read_bytes()
                    mimetype = ("application/javascript" if script else "text/html") + "; charset=utf-8"
                elif url.path == "/calibration-data":
                    from ..streets.calibration.report import dashboard

                    payload = dashboard(root, network.meta["sha256"])
                    body = gzip.compress(json.dumps(payload, allow_nan=False).encode(), compresslevel=2)
                    zipped = True
                elif url.path in ("/traffic", "/traffic.js"):
                    script = url.path.endswith(".js")
                    name = "traffic.js" if script else "traffic.html"
                    body = (Path(__file__).parent.parent / "streets" / name).read_bytes()
                    mimetype = ("application/javascript" if script else "text/html") + "; charset=utf-8"
                elif url.path.startswith("/traffic-"):
                    artifact = root / "streets/impact/links.npz"
                    if not artifact.is_file():
                        raise ValueError("Run the street experiment first. See TRAFFIC.md.")
                    args = {k: v[0] for k, v in parse_qs(url.query).items()}
                    data = traffic(artifact.stat().st_mtime_ns).query(url.path, args, plans)
                    body = gzip.compress(
                        json.dumps(data, separators=(",", ":"), allow_nan=False).encode(),
                        compresslevel=2,
                    )
                    zipped = True
                elif url.path == "/learning":
                    body = Path(__file__).with_name("learning.html").read_bytes()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/trends.js":
                    body = Path(__file__).with_name("trends.js").read_bytes()
                    mimetype = "application/javascript; charset=utf-8"
                elif url.path == "/workdays":
                    from .learning_view import overview as workdays

                    body = gzip.compress(
                        json.dumps(workdays(network, root / "learning"), separators=(",", ":")).encode(),
                        compresslevel=2,
                    )
                    zipped = True
                elif url.path == "/diary":
                    revision = (root / "learning/report.json").stat().st_mtime_ns
                    who = int(parse_qs(url.query)["id"][0])
                    body = json.dumps(diary(revision).person(who), ensure_ascii=False).encode()
                elif url.path == "/passengers.js":
                    body = Path(__file__).with_name("passengers.js").read_bytes()
                    mimetype = "application/javascript; charset=utf-8"
                elif url.path == "/network":
                    body = mapdata()
                    zipped = True
                elif url.path == "/crowding":
                    body = crowd_data()
                    zipped = True
                else:
                    args = {k: v[0] for k, v in parse_qs(url.query).items()}
                    if url.path == "/rider":
                        payload = rider(args["scenario"], int(args["id"]))
                    elif url.path == "/vehicle":
                        payload = simulation(args["scenario"]).vehicle(args["trip"], args["service"])
                    else:
                        payload = api(network, url.path, args)
                    body = json.dumps(payload, ensure_ascii=False, allow_nan=False).encode()
            except (KeyError, ValueError, FileNotFoundError, ImportError) as exc:
                code = 400
                body = json.dumps({"error": str(exc)}).encode()
            self.send_response(code)
            self.send_header("Content-Type", mimetype)
            if zipped:
                self.send_header("Vary", "Accept-Encoding")
                if "gzip" in self.headers.get("Accept-Encoding", ""):
                    self.send_header("Content-Encoding", "gzip")
                else:
                    body = gzip.decompress(body)
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            try:
                self.wfile.write(body)
            except BrokenPipeError:
                pass

    with HTTPServer(("127.0.0.1", port), Handler) as server:
        url = f"http://127.0.0.1:{server.server_port}/"
        print(url, file=sys.stderr, flush=True)
        if launch:
            webbrowser.open(url)
        server.serve_forever()
