"""Identify alternate observations among earlier, already scheduled cameras.

Offline schedule pass. Allocate no network requests. Each alternate has nine
unoccluded sight lines toward the wall. Reserve these for first-choice images
which fail automatic validation, before publishing a single result per wall.
"""

import json
from collections import Counter

import numpy as np
from draw import digest
from paris_inventory import load_obstacles
from paris_photo_index import DIR
from paris_photo_match import compact
from paris_photo_reuse import scheduled_views, through

TABLE = DIR / "alternate-views.json"


def read_alternates(generation):
    if not TABLE.exists():
        return {}
    lookup = json.loads(TABLE.read_text())
    if lookup["schedule"] != generation:
        raise ValueError("Run paris_photo_alternates.py for the current schedule")
    return lookup["candidates"]


def find():
    path = DIR / "schedule.jsonl"
    groups = list(map(json.loads, path.open()))
    sources = [g["source"] for g in groups]
    sites = []
    assigned = []
    for j, g in enumerate(groups):
        for site in g["sites"]:
            sites.append(site)
            assigned.append(j)
    face, cam, cost, pos = scheduled_views(sites, sources)
    # An earlier camera should already be cached, even if several downloads
    # are still in flight. Exclude nearly simultaneous observations.
    prior = cam + 8 < np.asarray(assigned)[face]
    options = through(sites, face[prior], cam[prior], cost[prior], pos, load_obstacles())
    counts = Counter()
    candidate = {}
    for i, choices in sorted(options.items()):
        others = [(sources[j]["id"], q) for q, j, rays in sorted(choices) if rays == 9 and q <= 7.25][:2]
        if others:
            site = sites[i]
            counts[site["plan"]] += 1
            candidate[site["key"]] = others
    print("alternates", len(candidate), dict(counts), flush=True)
    tmp = DIR / "alternate-views.tmp"
    tmp.write_text(compact({"schedule": digest(path), "candidates": candidate}))
    tmp.replace(DIR / "alternate-views.json")


if __name__ == "__main__":
    find()
