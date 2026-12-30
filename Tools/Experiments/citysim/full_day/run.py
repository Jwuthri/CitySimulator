import numpy as np

from ..journeys.runner import training
from .paths import route, sample


def run(rows, p, folder):
    cases = [r for r in rows if "base" in r] + [r for r, y in training()]
    sets = sample(cases, p)
    ids = np.random.default_rng(50).choice(len(p["time"]), 6000, replace=False)
    x, _ = route("202306", p, ids, [None] * len(ids))
    np.savez(folder / "fit.npz", x=x, ids=ids)
    for m in sorted({r[k] for r in cases for k in ("start", "end")}):
        subset = [r for r in cases if m in (r["start"], r["end"])]
        batches = [sets[r["group"]][0] for r in subset]
        ids = np.concatenate(batches)
        x, affected = route(
            m, p, ids, [r["key"] for r, b in zip(subset, batches) for _ in b]
        )
        split = np.cumsum([len(b) for b in batches])[:-1]
        np.savez(
            folder / (m + "-paths.npz"),
            affected=affected,
            **dict(zip([r["group"] for r in subset], np.split(x, split))),
        )
        print(m, len(x), affected, x[:, 1, 4].mean(), flush=True)
    np.savez(folder / "samples.npz", **{k: np.array(v) for k, v in sets.items()})
