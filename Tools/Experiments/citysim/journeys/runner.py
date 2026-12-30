import time

import numpy as np

from ..shifts import REFERENCE
from ..shifts.report import combined
from .trips import population, samples, simulate


def training():
    d = combined(REFERENCE, False)
    return [
        (r, s["impact"])
        for b in [d, d["branches"]]
        for r, s in zip(b["run"]["rows"], b["results"]["rows"])
        if r["newArea"] and not r["shared"] and "impact" in s
    ]


def run(rows, folder):
    start = time.time()
    folder.mkdir(exist_ok=True, parents=True)
    pop = population()
    pairs, flows = pop[-2:]
    ids = np.arange(4096)
    features = simulate("202306", [(None, ids)], pop)
    print(
        "calibration",
        flows.shape,
        flows[:, 2:].sum(axis=0),
        features.mean(axis=0),
        time.time() - start,
        flush=True,
    )
    np.savez(
        folder / "calibration.npz",
        x=features,
        y=flows[pairs[ids], 3] / flows[pairs[ids], 2],
        pair=pairs[ids],
        coverage=flows[:, 2:].sum(axis=0),
    )
    cases = [r for r in rows if "base" in r] + [r for r, _ in training()]
    sets = samples(cases, pop)
    for m in sorted({r[k] for r in cases for k in ("start", "end")}):
        here = [r for r in cases if m in [r["start"], r["end"]]]
        batches = [(r["key"], sets[r["group"]]) for r in here]
        paths = simulate(m, batches, pop)
        split = np.cumsum([len(v) for _, v in batches])[:-1]
        np.savez(
            folder / (m + ".npz"),
            **dict(zip([r["group"] for r in here], np.split(paths, split))),
        )
        print(m, len(paths), paths[:, -1].sum(), time.time() - start, flush=True)
