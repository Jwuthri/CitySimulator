"""Build directed links between actual OSM junctions, preserving road geometry."""

import json
import shutil
from array import array
from urllib.request import urlopen

import numpy as np

from ..gtfs.census import digest, project
from . import ROOT

URL = "https://download.geofabrik.de/europe/france/ile-de-france-latest.osm.pbf"
# Missing-tag defaults in km/h, lanes per direction, saturation flow per lane.
DEFAULTS = {
    "motorway": (110, 2, 2050),
    "trunk": (80, 2, 1900),
    "primary": (50, 1, 1750),
    "secondary": (50, 1, 1650),
    "tertiary": (40, 1, 1550),
    "motorway_link": (60, 1, 1600),
    "trunk_link": (50, 1, 1550),
    "primary_link": (40, 1, 1500),
    "secondary_link": (40, 1, 1400),
    "tertiary_link": (30, 1, 1300),
    "unclassified": (40, 1, 1300),
    "residential": (30, 1, 1150),
    "living_street": (20, 1, 800),
    "service": (20, 1, 750),
    "busway": (40, 1, 1400),
    "bus_guideway": (40, 1, 1400),
}
KINDS = list(DEFAULTS)
YES = {"yes", "1", "true"}
BUS = {"yes", "designated", "permissive", "only", "official"}
NO = {"no", "private", "agricultural", "forestry", "delivery", "customers", "permit"}
CONTROLS = ["None", "Traffic light", "Stop", "Give way"]


def fetch(folder=ROOT):
    folder.mkdir(exist_ok=True, parents=True)
    f = folder / "idf.osm.pbf"
    if not f.exists():
        tmp = f.with_suffix(".part")
        with urlopen(URL, timeout=180) as src, tmp.open("wb") as dest:
            shutil.copyfileobj(src, dest)
        tmp.replace(f)
    return f


def number(v, limit=12):
    if v and v.isdigit() and 0 < int(v) <= limit:
        return int(v)
    return 0


def directions(t):
    kind = t.get("highway")
    if (
        kind not in DEFAULTS
        or t.get("area") == "yes"
        or t.get("service") in {"driveway", "parking_aisle", "emergency_access"}
    ):
        return
    default, base, _ = DEFAULTS[kind]
    mode = t.get("motorcar", t.get("motor_vehicle", t.get("vehicle", t.get("access"))))
    bus = t.get("bus", t.get("psv"))
    dedicated = kind in ("busway", "bus_guideway")
    car = not dedicated and mode not in NO
    public = bus in BUS or (bus not in NO and (dedicated or car))
    single = t.get(
        "oneway",
        "yes" if kind in ("motorway", "motorway_link") or t.get("junction") == "roundabout" else "no",
    )
    one = single in YES or single == "-1"
    total = number(t.get("lanes")) - number(t.get("lanes:both_ways"))
    for side, reverse in (("forward", False), ("backward", True)):
        suffix = ":" + side
        normal = not one or reverse == (single == "-1")
        contraflow = (
            t.get("oneway:bus", t.get("oneway:psv")) == "no" or t.get("busway") == "opposite_lane"
        )
        drive = car and normal and t.get("motor_vehicle" + suffix) not in NO
        transit = (
            public
            and (normal or contraflow or t.get("bus" + suffix) in BUS)
            and t.get("bus" + suffix) not in NO
        )
        if not drive and not transit:
            continue
        count = number(t.get("lanes" + suffix))
        opposite = number(t.get("lanes:" + ("forward" if reverse else "backward")))
        if not count and total > 0 and normal:
            count = total if one else max(1, total - opposite if opposite else total // 2)
        speed = number(t.get("maxspeed" + suffix, t.get("maxspeed")), 140)
        lanes = count or base
        dedicated_count = 0
        for prefix in ("bus", "psv"):
            layout = t.get(prefix + ":lanes" + suffix, t.get(prefix + ":lanes", "") if one else "")
            dedicated_count = max(
                dedicated_count,
                number(t.get("lanes:" + prefix + suffix, t.get("lanes:" + prefix) if one else None)),
                layout.split("|").count("designated"),
            )
        if (
            t.get("busway:" + ("left" if reverse else "right")) == "lane"
            or t.get("busway") == "lane"
            and normal
        ):
            dedicated_count = max(1, dedicated_count)
        # A busway tag with no cross-section gives one additional reserved lane.
        if not count and drive and transit:
            lanes += dedicated_count
        reserved = min(lanes, dedicated_count) if drive else lanes
        if not transit:
            reserved = 0
        yield reverse, lanes, reserved, transit, speed or default, bool(count), bool(speed)


def compile_roads(source, folder=ROOT):
    import osmium

    folder.mkdir(exist_ok=True, parents=True)
    proc = (
        osmium.FileProcessor(str(source))
        .with_locations()
        .with_filter(osmium.filter.KeyFilter("highway", "restriction", "restriction:motorcar"))
    )
    stamp = proc.header.get("osmosis_replication_timestamp")
    signals = {}
    restrictions = []
    ids = array("q")
    coords = array("d")
    starts = []
    ways = []
    names = {}
    attrs = []
    for obj in proc:
        if obj.is_node():
            tag = obj.tags.get("highway")
            if tag in ("traffic_signals", "stop", "give_way"):
                d = obj.tags.get("traffic_signals:direction") or obj.tags.get("direction")
                signals[obj.id] = (
                    1 if tag == "traffic_signals" else 2 if tag == "stop" else 3,
                    {"forward": 1, "backward": -1}.get(d, 0),
                )
        elif obj.is_way():
            if obj.tags.get("highway") not in DEFAULTS:
                continue
            tags = dict(obj.tags)
            arcs = list(directions(tags))
            if not arcs or len(obj.nodes) < 2 or any(not n.location.valid() for n in obj.nodes):
                continue
            wi = len(ways)
            ways.append(obj.id)
            name = tags.get("name") or tags.get("ref", "")
            label = names.setdefault(name, len(names))
            for arc in arcs:
                attrs.append((wi, label, KINDS.index(tags["highway"]), *arc))
            starts.append(len(ids))
            for n in obj.nodes:
                ids.append(n.ref)
                coords.append(n.lat)
                coords.append(n.lon)
        else:
            rule = obj.tags.get("restriction:motorcar") or obj.tags.get("restriction", "")
            if rule.startswith(("no_", "only_")) and not {
                "motorcar",
                "motor_vehicle",
                "vehicle",
            }.intersection(obj.tags.get("except", "").split(";")):
                members = {(m.role, m.type): m.ref for m in obj.members}
                if (
                    len(obj.members) == 3
                    and {("from", "w"), ("via", "n"), ("to", "w")} <= members.keys()
                ):
                    restrictions.append(
                        (
                            members["from", "w"],
                            members["via", "n"],
                            members["to", "w"],
                            rule.startswith("only_"),
                            rule == "no_u_turn",
                        )
                    )
    if not ways:
        raise ValueError("No motor roads in extract")
    print(f"{len(ways):,} ways · {len(ids):,} geometry points", flush=True)
    xy = np.asarray(coords).reshape(-1, 2)
    node, inv, freq = np.unique(np.asarray(ids), return_inverse=True, return_counts=True)
    control = np.zeros((len(node), 2), dtype="i1")
    if signals:
        _, a, b = np.intersect1d(node, list(signals), return_indices=True)
        control[a] = np.array(list(signals.values()))[b]
    inv = inv.ravel()
    split = (freq[inv] > 1) | (control[inv, 0] > 0)
    starts = np.array(starts)
    split[starts] = split[starts - 1] = True
    cut = np.flatnonzero(split)
    # Junctions share a node ID. No connection at a mere crossing of two polylines.
    junction, nidx = np.unique(inv[cut], return_inverse=True)
    nidx = nidx.ravel()
    pos = np.empty((len(junction), 2))
    pos[nidx] = xy[cut]
    between = np.ones(len(cut), bool)
    first = np.searchsorted(cut, starts)
    between[first - 1] = False
    a = np.flatnonzero(between)
    offsets = first - np.arange(len(ways))
    arcs = np.array(attrs, dtype="i4")
    repeats = np.diff(np.r_[offsets, len(a)])[arcs[:, 0]]
    origin = np.repeat(np.cumsum(repeats) - repeats - offsets[arcs[:, 0]], repeats)
    selected = a[np.arange(len(origin)) - origin]
    wi, label, kind, rev, lanes, bus, public, speed, mapped, limit = np.repeat(arcs, repeats, axis=0).T
    left, right = selected + rev, selected + 1 - rev
    src, dst = nidx[left], nidx[right]
    rule, direction = control[junction[dst]].T
    rule[(direction != 0) & (direction != 1 - 2 * rev)] = 0
    dy, dx = np.diff(project(xy), axis=0).T
    dist = np.r_[0.0, np.cumsum(np.hypot(dy, dx))]
    metres = np.maximum(1, abs(dist[cut[right]] - dist[cut[left]]))
    valence = np.bincount(np.r_[nidx[a], nidx[a + 1]], minlength=len(junction))
    np.savez(
        folder / "roads.npz",
        pos=pos,
        node=node[junction],
        src=src.astype("i4"),
        dst=dst.astype("i4"),
        way=np.array(ways)[wi],
        label=label,
        kind=kind.astype("u1"),
        lanes=lanes.astype("u1"),
        bus=bus.astype("u1"),
        public=public.astype(bool),
        speed=speed.astype("u1"),
        mapped=mapped.astype(bool),
        limit=limit.astype(bool),
        control=rule,
        metres=metres.astype("f4"),
        xy=xy,
        begin=cut[left].astype("i4"),
        end=cut[right].astype("i4"),
        restrictions=np.asarray(restrictions, dtype="i8").reshape(-1, 5),
    )
    (folder / "names.json").write_text(json.dumps(list(names), ensure_ascii=False))
    meta = {
        "sha256": digest(source),
        "timestamp": stamp,
        "ways": len(ways),
        "links": len(src),
        "nodes": len(pos),
        "intersections": int((valence >= 3).sum()),
        "signals": int((control[junction, 0] == 1).sum()),
        "lane_tags": int(mapped.sum()),
        "speed_tags": int(limit.sum()),
        "bus_links": int((bus > 0).sum()),
        "rules": len(restrictions),
    }
    (folder / "roads.json").write_text(json.dumps(meta, indent=2))
    return meta


def waterways(source, folder=ROOT):
    """Thin contextual river and canal traces for the offline street map."""
    import osmium

    proc = (
        osmium.FileProcessor(str(source))
        .with_locations()
        .with_filter(osmium.filter.TagFilter(("waterway", "river"), ("waterway", "canal")))
    )
    lines = []
    for w in proc:
        if (
            w.is_way()
            and w.tags.get("name")
            and len(w.nodes) > 1
            and all(n.location.valid() for n in w.nodes)
        ):
            lines.append([[round(n.lat, 5), round(n.lon, 5)] for n in w.nodes])
    (folder / "rivers.json").write_text(json.dumps(lines, separators=(",", ":")))
