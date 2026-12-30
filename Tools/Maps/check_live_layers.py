"""Check the shipping index against all cached catalogues and spatial samples."""
import json
from collections import Counter

from live_layers import CACHE, HOSTS, OUT, PICKS, compile_index


def check():
    layers = json.loads(OUT.read_text())["layers"]
    indexed = {(d["host"], d["id"]): d for d in layers}
    source = compile_index()
    assert len(indexed) == len(layers) == len(source), "Missing or duplicate catalogue entries"
    assert {d["host"] for d in layers} == set(HOSTS)
    samples = {h: json.loads((CACHE / (h + ".checks")).read_text()) for h in HOSTS}
    counts = Counter()
    for expected in source:
        host, key = expected["host"], expected["id"]
        row = indexed[host, key]
        assert row["title"] == expected["title"] and row["license"] == expected["license"]
        if "point" not in expected:
            assert "point" not in row and "keys" not in row
            counts["directory only"] += 1
            continue
        hits = samples[host][key]
        if not isinstance(hits, int):
            assert "point" not in row and "keys" not in row
            counts["unavailable"] += 1
            continue
        assert row["point"] == expected["point"] and row["keys"] == expected["keys"]
        assert row["nearby"] == (hits > 0)
        assert 0 < len(row["keys"]) == len(row["labels"]) <= 9
        counts["central" if hits else "other mapped"] += 1

    for key in PICKS:
        assert indexed[HOSTS[0], key].get("point"), "Review featured dataset " + key
    charging = indexed[HOSTS[0], next(iter(PICKS))]
    assert charging["keys"][:4] == ["adresse_station", "statut_pdc", "last_updated", "id_pdc"]
    print(len(layers), "entries verified across", len(HOSTS), "portals", dict(counts))


if __name__ == "__main__":
    check()
