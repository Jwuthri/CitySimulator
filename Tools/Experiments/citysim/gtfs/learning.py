"""Persistent adaptive commute experiments with a repeating weekday supply."""

import hashlib
import json
from pathlib import Path

import numpy as np

from .capacity import capacities
from .choices import CAR, MODES, OPTIONS, WALK, Menu
from .replay import index, replay

# One compact row per representative per workday, memory-mapped by the viewer.
DAY = np.dtype(
    [
        ("choice", "i1"),
        ("arrival", "i4"),
        ("wait", "i4"),
        ("denied", "i4"),
        ("missed", "i4"),
        ("pressure", "i2"),
        ("before", "f4"),
        ("after", "f4"),
    ]
)


class Workdays:
    """Run one day at a time, then update beliefs only for the choices experienced."""

    def __init__(
        self,
        n,
        p,
        motorists,
        *,
        seed=17,
        workers=8,
        alpha=0.35,
        review=0.25,
        car_share=0.45,
        bike_share=0.55,
        overrides=None,
        cache=None,
        decay=0.04,
    ):
        if not (
            0 < alpha <= 1
            and 0 <= review <= 1
            and 0 <= decay <= 1
            and 0 <= car_share <= 1
            and 0 <= bike_share <= 1
            and 1 <= workers <= 32
            and seed >= 0
        ):
            raise ValueError("Check learning rate, review, access shares, seed and workers")
        self.config = {
            "seed": seed,
            "alpha": alpha,
            "review": review,
            "decay": decay,
            "car_share": car_share,
            "bike_share": bike_share,
            "overrides": overrides or {},
        }
        self.p = p
        self.weight = p.meta["weight"]
        self.n = n
        self.menu = m = Menu(n, p, seed, workers, car_share, bike_share)
        self.cap = capacities(n, overrides)
        self.ix = index(n, p.graph)
        self.lines = p.graph[:, 5].copy()
        self.limit = self.cap[self.lines]
        self.ids = m.ids
        self.pending = np.full(m.size, -1, dtype="i4")
        self.awake = np.zeros(m.size, dtype=bool)
        self.chosen = np.zeros(m.size, dtype="i1")
        self.prior = m.prior(self.ids)
        self.estimate = self.prior.copy()
        self.fixed_arrival = None
        self.steps = []
        self.cached = cache
        # Proxy for competition for road space at the destination. Car commutes
        # are fixed background. Time profile follows frozen departure demand.
        zones, self.zone = np.unique(p.requests[:, 1], return_inverse=True)
        demand = np.array([motorists.get(str(k), 0.0) for k in zones], dtype=float)
        if not np.isfinite(demand).all() or np.any(demand < 0):
            raise ValueError("Invalid background")
        self.road_hash = hashlib.sha256(demand).hexdigest()
        profile = np.bincount(p.requests[:, 4] // 1800, minlength=48) / m.size
        share = (p.meta.get("demand") or {}).get("participation", 1.0)
        self.road_base = demand[:, None] * share * profile
        self.road_cap = np.maximum(150, self.road_base.max(axis=1, keepdims=True) / 0.85)
        self.background_delay = self._delay(self.road_base)
        self.route_count = len(n.routes)
        self.interventions = []

    def change_capacity(self, overrides):
        """Adjust supply from tomorrow without erasing what riders learned."""
        merged = {**self.config["overrides"], **overrides}
        self.cap = capacities(self.n, merged)
        self.limit = self.cap[self.lines]
        self.interventions.append({"day": len(self.steps) + 1, "overrides": dict(overrides)})
        self.config["overrides"] = merged

    def _delay(self, loads):
        # Illustrative congestion curve, expressed as excess fraction of driving time.
        return 0.3 * np.minimum(2, loads / self.road_cap) ** 2

    def _cars(self, choices, depart, arrival):
        drivers = np.flatnonzero(choices == CAR)
        slots = self.zone[drivers] * 48 + depart[drivers] // 1800
        extra = (
            np.bincount(slots, minlength=self.road_base.size).reshape(self.road_base.shape) * self.weight
        )
        load = self.road_base + extra
        delay = self._delay(load)
        arrival[drivers] += np.rint((self.menu.distance[drivers] / 8.0) * delay.ravel()[slots]).astype(
            "i4"
        )
        return {
            "added_car_trips": int(extra.sum()),
            "peak_added_halfhour": int(extra.sum(axis=0).max()),
            "extra_car_km": round(float(self.menu.distance[drivers].sum() * self.weight / 1000), 2),
            "road_pressure_pct": round(float((delay - self.background_delay).max() * 100), 3),
        }

    def _learn(self, day, chosen, finish, scheduled, wait, missed, refused, pressure, avoid):
        m = self.menu
        ids = self.ids
        self.awake |= (avoid >= 0) | (finish < 0) | (wait >= 1200)
        need = (avoid >= 0) & (self.pending < 0) & ~m.tried
        self.pending[need] = avoid[need]
        # For an unusually long wait without an overcrowded boarding, seek
        # service on a different first line at the next weekly review.
        long = (wait >= 1200) & (self.pending < 0) & ~m.tried & (m.last[:, 0] > m.first[:, 0])
        self.pending[long] = self.lines[m.legs[m.first[long, 0], 0]]
        # Only the first reported trouble spot informs an alternative search.
        if (day == 1 or day % 5 == 0) and self.config["review"] > 0:
            search = avoid if day == 1 else self.pending
            added = m.extend(search, self.cached if day == 1 else None)
            self.pending[added] = -1
            if len(added):
                self.prior[added, 1:4] = m.prior(added)[:, 1:4]
                self.estimate[added, 1:4] = self.prior[added, 1:4]
        before = self.estimate[ids, chosen]
        diff = finish - m.target
        planned = scheduled - m.target
        # Experienced cost includes the realized arrival and the extra disutility
        # of waiting, missed changes, rejections and boarding a crowded vehicle.
        penalty = (
            finish
            - scheduled
            + np.maximum(1.8 * diff, -0.24 * diff)
            - np.maximum(1.8 * planned, -0.24 * planned)
        )
        penalty += np.minimum(refused, 5) * 180 + missed * 240 + np.maximum(0, pressure - 800) * 2.4
        penalty += 0.4 * np.maximum(0, wait - 900)
        prior = (
            scheduled
            - m.depart[ids, chosen]
            + m.effort[ids, chosen]
            + np.maximum(1.8 * planned, -0.24 * planned)
        )
        cost = np.where(finish < 0, 14400 + np.minimum(wait, 7200), prior + penalty)
        after = before + self.config["alpha"] * (cost - before)
        # Unused alternatives become less certain and revert toward schedule estimates.
        active = np.flatnonzero(self.awake)
        self.estimate[active] += self.config["decay"] * (self.prior[active] - self.estimate[active])
        self.estimate[ids, chosen] = after
        rng = np.random.default_rng([self.config["seed"], day])
        consider = np.flatnonzero(self.awake & (rng.random(len(ids)) < self.config["review"]))
        new = chosen.copy()
        if len(consider):
            score = self.estimate[consider].copy()
            # Inertia and heterogeneous review days prevent synchronous switching.
            score[np.arange(len(consider)), chosen[consider]] -= m.inertia[consider]
            new[consider] = score.argmin(axis=1)
        self.chosen = new
        return before, after

    def step(self, output=None, *, streets=None):
        """Simulate the current choices and commit tomorrow's decisions."""
        p, m, w = self.p, self.menu, self.weight
        day = len(self.steps) + 1
        if output is not None and (Path(output) / f"day-{day:04d}.npy").exists():
            raise FileExistsError("Choose a new run or resume the last saved checkpoint")
        chosen = self.chosen
        k = self.ids, chosen
        start = m.depart[k]
        scheduled = m.arrival[k]
        if streets is None:
            result = replay(
                p.graph,
                *self.ix,
                self.cap,
                w,
                p.meta["grace"] * 60,
                m.legs,
                m.first[k],
                m.last[k],
                start,
                scheduled,
            )
            road = self._cars(chosen, start, result[0])
        else:
            result, road = streets.run(self, chosen)
            # A road delay or a broken transfer can trigger a review even
            # without a full vehicle or a twenty-minute station wait.
            disrupted = (result[0] > scheduled + 300) | (result[2] > 0)
            self.awake |= disrupted
            seek = disrupted & (m.last[k] > m.first[k]) & ~m.tried & (self.pending < 0)
            self.pending[seek] = self.lines[m.legs[m.first[k][seek], 0]]
        arrival, wait, missed, refused, crowd, avoid, load, denied = result
        if np.any(load > self.limit):
            raise RuntimeError("Over-capacity boarding")
        before, after = self._learn(day, chosen, arrival, scheduled, wait, missed, refused, crowd, avoid)
        if self.fixed_arrival is None:
            self.fixed_arrival = arrival.copy()
        actual = arrival >= 0
        paired = actual & (self.fixed_arrival >= 0)
        arrival_gain = self.fixed_arrival[paired] - arrival[paired]
        # Changing departure time can move arrival without saving any travel.
        travel_gain = arrival_gain + start[paired] - p.requests[paired, 4]
        transit = chosen < WALK
        count = lambda mask: int(np.count_nonzero(mask)) * w
        mode = m.mode[k]
        late = actual & (arrival > m.target)

        def mean(v):
            return round(float(v.mean()) / 60, 3) if len(v) else None

        crowded = load * 10 >= self.limit * 9
        line_denials = np.bincount(self.lines, weights=denied, minlength=self.route_count).astype("i4")
        line_busy = np.bincount(self.lines[crowded], minlength=self.route_count)
        rush = np.bincount(start // 1800, minlength=48) * w
        od = p.requests[:, 4]
        row = dict(
            day=day,
            requests=len(chosen) * w,
            arrived=count(actual),
            stranded=count(arrival == -3),
            no_route=count((arrival == -1) | (arrival == -2)),
            late=count(late),
            affected=count(refused > 0),
            denied=int(denied.sum()),
            missed=count(missed > 0),
            misses=int(missed.sum()) * w,
            crowded_segments=int(crowded.sum()),
            crowded_riders=count(crowd >= 900),
            mean_wait=mean(wait[actual & transit]),
            mean_travel=mean((arrival - start)[actual]),
            late_hours=round(float((arrival[late] - m.target[late]).sum()) * w / 3600, 2),
            saved_hours=round(float(travel_gain.sum()) * w / 3600, 2),
            improved=count(arrival_gain > 0),
            worse=count(arrival_gain < 0),
            recovered=count(actual & (self.fixed_arrival < 0)),
            lost=count(~actual & (self.fixed_arrival >= 0)),
            changed=count(chosen != 0),
            route_changed=count(m.different[k]),
            mode_changed=count(mode != m.mode[:, 0]),
            earlier=count(start < od),
            later=count(start > od),
            next_switches=count(chosen != self.chosen),
            modes=dict(zip(MODES, (np.bincount(mode, minlength=len(MODES)) * w).tolist())),
            choices=dict(zip(OPTIONS, (np.bincount(chosen, minlength=len(OPTIONS)) * w).tolist())),
            departures=rush.tolist(),
            **road,
        )
        if row["arrived"] + row["stranded"] + row["no_route"] != row["requests"]:
            raise RuntimeError("Lost commuters")
        if output is not None:
            output = Path(output)
            output.mkdir(parents=True, exist_ok=True)
            target = output / f"day-{day:04d}.npy"
            values = np.empty(m.size, dtype=DAY)
            for field, value in zip(
                DAY.names, (chosen, arrival, wait, refused, missed, crowd, before, after)
            ):
                values[field] = value
            np.save(target, values)
        self.steps.append({"summary": row, "denied": line_denials.tolist(), "busy": line_busy.tolist()})
        return row

    def save(self, output):
        """Persist learned beliefs and the exact routing menu used by this branch."""
        d = Path(output)
        d.mkdir(exist_ok=True, parents=True)
        state = {
            name: getattr(self.menu, name)
            for name in (
                "first",
                "last",
                "legs",
                "depart",
                "arrival",
                "mode",
                "different",
                "effort",
                "tried",
                "target",
            )
        }
        meta = {
            "version": 1,
            "config": self.config,
            "plan": self.p.meta,
            "road_hash": self.road_hash,
            "interventions": self.interventions,
        }
        np.savez(
            d / "state.npz",
            meta=json.dumps(meta),
            estimate=self.estimate,
            chosen=self.chosen,
            pending=self.pending,
            awake=self.awake,
            fixed_arrival=self.fixed_arrival,
            **state,
        )
        (d / "history.json").write_text(json.dumps(self.steps, separators=(",", ":")))
        report = self.report()
        (d / "report.json").write_text(json.dumps(report, ensure_ascii=False, allow_nan=False))

    def report(self):
        denied = np.array([s["denied"] for s in self.steps])
        busy = np.array([s["busy"] for s in self.steps])
        lines = []
        for i in np.argsort(-denied.max(axis=0), kind="stable"):
            if not denied[:, i].any() and not busy[:, i].any():
                continue
            r = self.n.routes[i]
            lines.append(
                {
                    "id": r["id"],
                    "label": r["mode"] + " " + r["name"],
                    "denied": denied[:, i].tolist(),
                    "crowded": busy[:, i].tolist(),
                }
            )
        return {
            "meta": self.p.meta,
            "config": self.config,
            "interventions": self.interventions,
            "days": [s["summary"] for s in self.steps],
            "lines": lines,
        }

    @classmethod
    def restore(cls, n, p, motorists, folder, workers=8):
        d = Path(folder)
        with np.load(d / "state.npz", allow_pickle=False) as z:
            meta = json.loads(str(z["meta"]))
            if meta["version"] != 1 or meta["plan"] != p.meta:
                raise ValueError("Different journey plan or checkpoint version")
            obj = cls(n, p, motorists, workers=workers, **meta["config"])
            obj.interventions = meta.get("interventions", [])
            if meta["road_hash"] != obj.road_hash:
                raise ValueError("Road demand changed")
            for key in (
                "first",
                "last",
                "legs",
                "depart",
                "arrival",
                "mode",
                "different",
                "effort",
                "tried",
                "target",
            ):
                setattr(obj.menu, key, z[key])
            obj.prior = obj.menu.prior(obj.ids)
            for key in ("estimate", "chosen", "awake", "pending", "fixed_arrival"):
                setattr(obj, key, z[key])
        obj.steps = json.loads((d / "history.json").read_text())
        return obj
