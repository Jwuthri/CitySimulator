"""Mode shares and conditional choice between two distinct transit paths."""

import numpy as np
from scipy.optimize import minimize
from scipy.special import expit, logsumexp, softmax

from ..journeys.model import scale


def features(p, ids, x):
    # Generalized minutes include a change penalty and extra disutility of waiting.
    cost = x[:, :, 0] * 1.6 + x[:, :, 1] * 2 + x[:, :, 2] + 6 * x[:, :, 3]
    u = np.where(x[:, :, 4] > 0, -cost / 12, -1e6)
    weights = softmax(u, axis=1) * x[:, :, 4]
    d = np.linalg.norm(p["origin"][ids] - p["dest"][ids], axis=1) / 1000
    h = p["time"][ids] // 3600
    design = np.column_stack(
        [
            np.ones(len(ids)),
            np.log1p(d),
            np.maximum(-20, logsumexp(u, axis=1)),
            np.eye(10)[p["kind"][ids]],
            np.eye(6)[h // 4],
        ]
    )
    return design, weights


def calibrate(p, tmp):
    with np.load(tmp / "fit.npz") as file:
        x, ids = file["x"], file["ids"]
    X, _ = features(p, ids, x)
    y = np.isin(p["mode"][ids], [3, 4]).astype(float)
    test = p["person"][ids] % 5 == 0

    def fit(i):
        def loss(b):
            z = X[i] @ b
            return np.logaddexp(0, z).sum() - y[i] @ z + np.sum(b * b), X[i].T @ (
                expit(z) - y[i]
            ) + 2 * b

        result = minimize(
            loss,
            np.zeros(X.shape[1]),
            jac=True,
            method="L-BFGS-B",
            bounds=[(None, None), (0, 6), (0, 6)] + [(None, None)] * 16,
        )
        if not result.success:
            raise ValueError(result.message)
        return result.x

    served = x[:, 0, 4] > 0
    prediction = expit(X[test] @ fit(~test & served)) * served[test]
    return {
        "beta": fit(served).tolist(),
        "n": len(ids),
        "test": int(test.sum()),
        "brier": float(np.mean((prediction - y[test]) ** 2)),
        "constant": float(np.mean((y[~test].mean() - y[test]) ** 2)),
    }


def estimate(r, p, tmp, beta, calendar):
    with np.load(tmp / "samples.npz") as f:
        ids, w = f[r["group"]]
    ids = ids.astype(int)

    def usage(m):
        with np.load(tmp / (m + "-paths.npz")) as f:
            x = f[r["group"]]
        X, a = features(p, ids, x)
        ridership = w * expit(X @ beta) * np.sum(a * x[:, :, 5], axis=1)
        return {
            "users": float(ridership.sum()),
            "byHour": np.bincount(
                p["time"][ids] // 3600, weights=ridership, minlength=24
            ).tolist(),
            "byPurpose": np.bincount(
                p["kind"][ids], weights=ridership, minlength=10
            ).tolist(),
            "alternatives": int(x[:, 1, 4].sum()),
            "reachable": int(x[:, 0, 4].sum()),
            "schedule": calendar[m][r["key"]],
        }

    a, b = usage(r["start"]), usage(r["end"])

    def change(before, after):
        return (after - before) / (10 + before)

    plain = change(a["users"], b["users"])

    def adjusted(item):
        return item["users"] * np.sqrt(item["schedule"]["ratio"])

    return (
        {"before": a, "after": b, "n": len(ids)},
        plain,
        change(adjusted(a), adjusted(b)),
    )


def predict(rows, p, tmp, calendar, train):
    fit = calibrate(p, tmp)

    def apply(r):
        return estimate(r, p, tmp, fit["beta"], calendar)

    inputs = [apply(r)[1:] for r, y in train]
    factors = [scale(v, [y for r, y in train]) for v in zip(*inputs)]
    for r in rows:
        if "base" in r:
            stats, a, b = apply(r)
            r["day"] = stats
            r["pred"].update(allDay=a * factors[0], adjusted=b * factors[1], rawDay=b)
    return fit, factors
