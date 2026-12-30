import numpy as np

from ..journeys import model, study, trips


def morning(rows, folder):
    pop = trips.population()
    sets = trips.samples(rows, pop)
    for m in sorted({r[k] for r in rows for k in ("start", "end")}):
        group = [r for r in rows if m in (r["start"], r["end"])]
        batches = [(r["key"], sets[r["group"]]) for r in group]
        x = trips.simulate(m, batches, pop)
        arrays = np.split(x, np.cumsum([len(v) for _, v in batches])[:-1])
        np.savez(
            folder / (m + ".npz"), **dict(zip([r["group"] for r in group], arrays))
        )
    locked = study.study(blind=True)["run"]
    for r in rows:
        y, _ = model.estimate(r, folder, locked["calibration"]["beta"])
        r["pred"]["morning"] = y["choice"] * locked["scales"]["choice"]
