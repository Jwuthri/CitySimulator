"""Mode choice from survey shares, line response from past route experiments."""

import numpy as np
from scipy.optimize import minimize
from scipy.special import expit

# Log distance, access/transfer minutes, wait, ride and changes.
DEFAULT = np.array([0.0, 1.0, -0.06, -0.06, -0.03, -0.25])


def design(x):
    return np.column_stack((np.ones(len(x)), np.log1p(x[:, 0]), x[:, 1:5]))


def probability(x, beta):
    return x[:, 5] * expit(design(x) @ beta)


def fit(x, y):
    served = x[:, 5] > 0
    X = design(x[served])

    def loss(beta):
        z = X @ beta
        return np.logaddexp(0, z).sum() - y[served] @ z + np.sum((beta - DEFAULT) ** 2)

    res = minimize(
        loss,
        DEFAULT,
        method="L-BFGS-B",
        bounds=[(-8, 8), (0, 6)] + [(-1, 0)] * 3 + [(-4, 0)],
    )
    if not res.success:
        raise ValueError(res.message)
    return res.x


def calibrate(path):
    with np.load(path / "calibration.npz") as data:
        x, y = data["x"], data["y"]
        test = data["pair"] % 5 == 0
        beta = fit(x[~test], y[~test])

        def error(b):
            return float(np.mean((probability(x[test], b) - y[test]) ** 2) ** 0.5)

        return {
            "defaultRMSE": error(DEFAULT),
            "fitRMSE": error(beta),
            "holdout": int(test.sum()),
            "count": len(x),
            "coverage": data["coverage"].tolist(),
            "beta": fit(x, y).tolist(),
        }


def estimate(r, folder, beta):
    def read(k):
        with np.load(folder / (r[k] + ".npz")) as f:
            return f[r["group"]]

    a, b = read("start"), read("end")
    if not np.array_equal(a[:, 0], b[:, 0]):
        raise ValueError("Unpaired trips")

    def riders(x, p):
        return float(probability(x, p) @ x[:, 6])

    def summary(x):
        use = x[:, 6] > 0
        return {
            "served": int(x[:, 5].sum()),
            "onLine": int(use.sum()),
            "riders": riders(x, beta),
            "minutes": x[use, 1:5].mean(axis=0).tolist() if use.any() else None,
        }

    def change(p):
        # Stabilize sparse catchments with ten unchanged expected users.
        return (riders(b, p) - riders(a, p)) / (10 + riders(a, p))

    both = (a[:, 5] * b[:, 5]) > 0
    delta = (b[:, 1:4] - a[:, 1:4]).sum(axis=1)
    stats = {
        "n": len(a),
        "before": summary(a),
        "after": summary(b),
        "both": int(both.sum()),
        "minutesSaved": float(-delta[both].mean()) if both.any() else None,
    }
    return {
        "previous": r["pred"]["previous"],
        "development": r["pred"]["development"],
        "doors": change(DEFAULT),
        "choice": change(beta),
    }, stats


def scale(x, y):
    x = np.asarray(x)
    return float(np.clip((x @ y) / (x @ x), 0, 1)) if x @ x else 0.0
