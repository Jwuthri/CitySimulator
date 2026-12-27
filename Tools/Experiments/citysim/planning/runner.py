"""Single writer per lab. Parallel trials share immutable schedules and paired samples."""

import fcntl
import json
import os
import time
from concurrent.futures import ThreadPoolExecutor, as_completed
from datetime import UTC, datetime
from pathlib import Path
from uuid import uuid4

import numpy as np

from ..gtfs import TransitNetwork
from ..rail.search import write
from . import BUDGET, DATA
from .metrics import summary, training, uncertainty
from .model import Model, scenarios
from .search import propose


class Halt(Exception):
    pass


def options(rounds=4, seed=411, workers=3, budget=BUDGET, repeats=8):
    opts = dict(
        rounds=rounds, seed=seed, workers=workers, budget=budget, repeats=repeats
    )
    for k, (low, high) in dict(
        rounds=(1, 20),
        seed=(0, 9999999),
        workers=(1, 6),
        budget=(50, BUDGET),
        repeats=(4, 40),
    ).items():
        if type(opts[k]) != int or not low <= opts[k] <= high:
            raise ValueError(f"{k} must be an integer between {low} and {high}")
    return opts


def ranked(items):
    return sorted(items, key=lambda x: (-x["score"], x["cost"], x["id"]))


def select(trials):
    for trial in ranked(trials):
        if trial["score"] > 0 and trial["uncertainty"]["passes"]:
            return trial["id"]
    return 0


def new_id():
    return datetime.now(UTC).strftime("%Y%m%d-%H%M%S") + "-" + uuid4().hex[:6]


def run(root=DATA, name=None, **kwargs):
    root = Path(root)
    root.mkdir(exist_ok=True, parents=True)
    opt = options(**kwargs)
    with (root / "writer.lock").open("a") as mutex:
        fcntl.flock(mutex, fcntl.LOCK_EX | fcntl.LOCK_NB)
        return _run(root, name or new_id(), opt)


def _run(root, name, opt):
    if Path(name).name != name or name in (".", ".."):
        raise ValueError("Invalid experiment ID")
    folder = root / name
    folder.mkdir()
    state = dict(
        id=name,
        version=1,
        revision=0,
        phase="setup",
        round=0,
        start=time.time(),
        options=opt,
        trials=[],
        active=[],
        cases=[],
        completed=0,
        events=[],
        projects=[],
        shortlist=[],
        chosen=None,
        expected=opt["rounds"] * 12 + 3 * (1 + opt["repeats"]),
        status="running",
    )

    def save(message=None):
        state["revision"] += 1
        state["updated"] = time.time()
        if message:
            print(message, flush=True)
            state["events"].append([round(time.time() - state["start"], 1), message])
        tmp = folder / "state.part"
        tmp.write_text(
            json.dumps(
                state,
                ensure_ascii=False,
                allow_nan=False,
                default=lambda v: v.item() if isinstance(v, np.generic) else vars(v),
            )
        )
        tmp.replace(folder / "state.json")

    def checkpoint():
        while True:
            path = folder / "command"
            cmd = path.read_text().strip() if path.exists() else ""
            if cmd == "stop":
                raise Halt
            if cmd != "pause":
                if state["status"] == "paused":
                    state["status"] = "running"
                    save("Resuming experiments")
                return
            if state["status"] != "paused":
                state["status"] = "paused"
                save("Paused at a simulation checkpoint")
            time.sleep(0.5)

    def note(message):
        checkpoint()
        save(message)

    save("Initializing regional experiment")
    write(root / "latest.json", dict(id=name, pid=os.getpid()))
    try:
        with (
            TransitNetwork() as n,
            ThreadPoolExecutor(max_workers=opt["workers"]) as pool,
        ):
            model = Model(n, root, opt["workers"], log=note)
            cases = scenarios(model.day, opt["seed"], opt["repeats"])
            state.update(identity=model.identity, projects=model.projects, cases=cases)
            control = {}

            def baseline(case):
                k = case["id"]
                if k not in control:
                    model.prepare(case)
                    note("Matching unchanged network · " + case["label"])
                    sample = model.sample(case)
                    base = model.evaluate([], case, sample)
                    control[k] = (sample, base)
                    case["requests"] = sum(map(len, sample)) * model.weight
                    if k == "base":
                        np.savez_compressed(
                            folder / "control.npz", am=base[0], pm=base[1]
                        )
                    if k in ("base", "rain", "sat"):
                        case["services"] = [
                            bank.counts
                            for bank in model.banks[case["date"], case["rain"]]
                        ]
                    save()
                return control[k]

            def task(p, case, sample, base):
                result = model.evaluate(p["ids"], case, sample, opt["budget"])
                metrics = summary(model, case, sample, base, result)
                return metrics, result if case["id"] == "base" else None

            def compare(batch, case):
                checkpoint()
                sample, base = baseline(case)
                state["case"] = case["id"]
                state["active"] = [p["id"] for p in batch]
                save(f"{case['label']} · testing {len(batch)} packages")
                jobs = {pool.submit(task, p, case, sample, base): p for p in batch}
                for job in as_completed(jobs):
                    p = jobs[job]
                    metrics, both = job.result()
                    if both is not None:
                        # Store signed, per-person changes compactly. No names or external IDs.
                        np.savez_compressed(
                            folder / f"delta-{p['id']}.npz",
                            am=both[0] - base[0],
                            pm=both[1] - base[1],
                        )
                    p["results"][case["id"]] = metrics
                    state["active"].remove(p["id"])
                    state["completed"] += 1
                    save(
                        f"{p['agent']} · #{p['id']} · {case['label']} · {metrics['hours']:+,.0f} h"
                    )
                    checkpoint()
                jobs.clear()

            trials = state["trials"]
            for j in range(1, opt["rounds"] + 1):
                state.update(phase="search", round=j)
                batch = propose(model.projects, trials, j, opt["seed"], opt["budget"])
                if not batch:
                    break
                for p in batch:
                    p["results"] = {}
                trials.extend(batch)
                note(f"Round {j} · {len(batch)} new portfolios")
                for case in cases[:3]:
                    compare(batch, case)
                for p in batch:
                    p.update(training(p["results"]))
                best = ranked(trials)[0]
                save(
                    f"Updated predictions · #{best['id']} leads at {best['score']:+,.0f} h"
                )
            final = ranked(trials)[:3]
            state.update(
                shortlist=[x["id"] for x in final],
                phase="validation",
                expected=state["completed"] + len(final) * (len(cases) - 3),
            )
            note("Search frozen · opening unseen tests")
            for case in cases[3:]:
                compare(final, case)
                del control[case["id"]]
            for p in final:
                p["uncertainty"] = uncertainty(p["results"])
            choice = select(final)
            if choice:
                winner = next(p for p in final if p["id"] == choice)
                state.update(
                    phase="audit",
                    case="base",
                    expected=state["completed"] + len(winner["ids"]),
                )
                sample, base = control["base"]
                winner["marginals"] = {}
                note(
                    f"Removing each investment from #{choice} on the reference weekday"
                )

                def remove(item):
                    subset = [k for k in winner["ids"] if k != item]
                    result = model.evaluate(subset, cases[0], sample, opt["budget"])
                    stats = summary(model, cases[0], sample, base, result)
                    return winner["results"]["base"]["hours"] - stats["hours"]

                jobs = {pool.submit(remove, item): item for item in winner["ids"]}
                for job in as_completed(jobs):
                    item = jobs[job]
                    value = winner["marginals"][item] = job.result()
                    state["completed"] += 1
                    note(
                        f"{model.library[item]['line']} · marginal contribution {value:+,.1f} h"
                    )
            state.update(chosen=choice, phase="complete", status="complete", case=None)
            save(
                "Finished · "
                + (
                    f"recommended package #{state['chosen']}"
                    if state["chosen"]
                    else "keep the current network"
                )
            )
    except Halt:
        state.update(status="stopped", active=[])
        save("Stopped · completed observations retained")
    except Exception as exc:
        state.update(status="failed", active=[])
        save(str(exc))
        raise
    return state
