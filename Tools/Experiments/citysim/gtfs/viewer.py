"""Local, read-only network explorer for the pinned timetable."""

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
    @lru_cache(1)
    def mapdata():
        return gzip.compress(
            json.dumps(overview(network), separators=(",", ":")).encode(), compresslevel=2
        )

    class Handler(BaseHTTPRequestHandler):
        def do_GET(self):
            url = urlparse(self.path)
            mimetype = "application/json; charset=utf-8"
            code = 200
            zipped = False
            try:
                if url.path == "/":
                    body = Path(__file__).with_name("explorer.html").read_bytes()
                    mimetype = "text/html; charset=utf-8"
                elif url.path == "/network":
                    body = mapdata()
                    zipped = True
                else:
                    args = {k: v[0] for k, v in parse_qs(url.query).items()}
                    body = json.dumps(
                        api(network, url.path, args), ensure_ascii=False, allow_nan=False
                    ).encode()
            except (KeyError, ValueError) as exc:
                code = 400
                body = json.dumps({"error": str(exc)}).encode()
            self.send_response(code)
            self.send_header("Content-Type", mimetype)
            if zipped:
                self.send_header("Content-Encoding", "gzip")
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
