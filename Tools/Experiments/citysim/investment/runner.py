"""Cost the frozen study, learn extensions, then evaluate locked alternatives."""

import fcntl
import time
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path

from ..gtfs import TransitNetwork
from ..planning import DATA
from ..planning.catalog import budget_of
from ..planning.metrics import summary, training
from ..planning.model import Model
from ..planning.runner import new_id, ranked
from ..planning.viewer import read_state
from ..rail.search import write
from .costs import CPI, LIMIT, SOURCES, TOP_UP, YEARS, price, totals
from .design import (
    CORE,
    IDENTITY,
    SOURCE,
    caps,
    choose,
    pack,
    propose_round,
    scenarios,
    shortlist,
    validate,
)
from .volumes import CALENDAR, LAYOVER, RESERVE, coverage, volumes

ROOT = DATA.parent / "investment"


def run(rounds=8, workers=4, seed=108731, repeats=16, root=ROOT):
    for x, lo, hi in [
        (rounds, 1, 20),
        (workers, 1, 6),
        (seed, 10000, 9999999),
        (repeats, 4, 40),
    ]:
        if type(x) != int or not lo <= x <= hi:
            raise ValueError("Invalid study parameters")
    root = Path(root)
    root.mkdir(exist_ok=True, parents=True)
    with (root / "writer.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        name = new_id()
        folder = root / name
        folder.mkdir()
        cases = scenarios(seed, repeats)
        state = {
            "id": name,
            "status": "running",
            "start": time.time(),
            "revision": 0,
            "completed": 0,
            "options": {
                "rounds": rounds,
                "workers": workers,
                "seed": seed,
                "repeats": repeats,
            },
            "version": 2,
            "archive": SOURCE,
            "limit": LIMIT,
            "topup": TOP_UP,
            "years": YEARS,
            "sources": SOURCES,
            "cpi": CPI,
            "calendar": CALENDAR,
            "layover": LAYOVER,
            "reserve": RESERVE,
            "cases": cases,
            "core": {"ids": CORE, "results": {}},
            "trials": [],
            "screen": {},
            "shortlist": [],
            "chosen": None,
        }

        def save(message):
            state.update(
                message=message, updated=time.time(), revision=state["revision"] + 1
            )
            write(folder / "state.json", state)
            print(message, flush=True)

        save("Preparing the archived nine-project plan")
        write(root / "latest.json", {"id": name})
        try:
            with TransitNetwork() as n, ThreadPoolExecutor(max_workers=workers) as pool:
                model = Model(
                    n,
                    workers=workers,
                    log=save,
                    limits={"bus": 32, "tram": 4, "train": 3},
                    include_stations=False,
                )
                study(model, state, pool, save)
            state["status"] = "complete"
            save("Matched comparisons complete")
            return state
        except BaseException as e:
            state["status"] = "failed"
            save(str(e) or "Interrupted")
            raise


def study(model, state, pool, save):
    if model.identity != IDENTITY:
        raise ValueError("GTFS or commuter cohorts differ from the archived study")
    if (DATA / SOURCE / "state.json").exists():
        source = read_state(DATA, SOURCE)
        if (
            source["identity"] != IDENTITY
            or sorted(source["alternative"]["ids"]) != CORE
            or source["alternative"]["cost"] != 348
        ):
            raise ValueError("The archived plan has changed")
    if budget_of(CORE, model.library, 500) != 348:
        raise ValueError("Legacy plan mismatch")
    state["identity"] = model.identity
    core = state["core"]
    taken = {model.library[k]["route"] for k in CORE}
    projects = [
        p
        for p in model.projects
        if p["id"] in CORE or (p["route"] not in taken and p["mode"] in ("bus", "tram"))
    ]
    save("Measuring full-day service, peak fleets and additional mileage")
    routes = [p["route"] for p in projects]
    state["coverage"] = coverage(model.n, routes, state["cases"])
    days = volumes(model.n, routes)
    library = {p["id"]: price(p, days[p["route"]]) for p in projects}
    core.update(totals(library, CORE))
    cap, high_cap = caps(core)
    options = [p for p in library.values() if p["id"] not in CORE and p["cost"] <= cap]
    # The order and activation indices stay identical across all branches.
    model.projects = [library[k] for k in CORE] + options
    model.library = library
    state.update(library=library, volumes=days, cap=cap, high_cap=high_cap)
    save(f"Priced core €{core['cost']:,} · {len(options)} affordable additions")
    cases = state["cases"]
    opt = state["options"]
    trials = state["trials"]
    controls = {}

    def reference(case):
        key = case["id"]
        if key not in controls:
            model.prepare(case)
            sample = model.sample(case)
            baseline = model.evaluate([], case, sample, LIMIT)
            fixed = model.evaluate(CORE, case, sample, max(LIMIT, core["cost"]))
            core["results"][key] = summary(model, case, sample, baseline, fixed)
            controls[key] = (sample, baseline, fixed)
            state["completed"] += 1
            save(f"Core · {case['label']} · {core['results'][key]['hours']:+,.0f} h")
        return controls[key]

    def compare(batch, case, screen=False):
        key = case["id"]
        sample, baseline, fixed = reference(case)

        def simulate(p):
            result = model.evaluate(CORE + p["ids"], case, sample, LIMIT)
            delta = summary(model, case, sample, fixed, result)
            total = (
                summary(model, case, sample, baseline, result) if case["hold"] else None
            )
            return delta, total

        jobs = {pool.submit(simulate, p): p for p in batch}
        for job in as_completed(jobs):
            p = jobs[job]
            delta, total = job.result()
            gain = delta["hours"]
            if screen:
                state["screen"][p["ids"][0]] = gain
            else:
                p["results"][key] = delta
                if total is not None:
                    p["combined"][key] = total
            state["completed"] += 1
            save(
                f"{case['label']} · {p['agent']} #{p['id']} · {gain:+,.0f} incremental h"
            )

    def score(batch):
        for p in batch:
            budget_of(p["ids"], library, cap)
            p.update(totals(library, p["ids"]), results={}, combined={})
        trials.extend(batch)
        for case in cases[:3]:
            compare(batch, case)
        for p in batch:
            p.update(training(p["results"]))
        if trials:
            save(f"Training leader · #{ranked(trials)[0]['id']}")

    state["phase"] = "screen"
    compare(
        [
            {"id": i + 1, "agent": p["line"], "ids": [p["id"]]}
            for i, p in enumerate(options)
        ],
        cases[0],
        True,
    )
    state["phase"] = "search"
    batch = []
    for key, budget in [
        ("cost", cap),
        ("high", high_cap),
        ("cost", cap // 2),
        ("cost", cap // 4),
    ]:
        ids = pack(options, state["screen"], budget, key)
        if ids and not any(x["ids"] == ids for x in batch):
            batch.append(
                {
                    "id": len(batch) + 1,
                    "ids": ids,
                    "agent": "Reserve" if key == "high" else "Value",
                    "round": 0,
                }
            )
    score(batch)
    for i in range(1, opt["rounds"] + 1):
        batch = propose_round(options, trials, i, opt["seed"], cap, high_cap)
        if not batch:
            break
        score(batch)

    state.update(phase="validation", shortlist=shortlist(trials, high_cap))
    finalists = [p for p in ranked(trials) if p["id"] in state["shortlist"]]
    save("Finalists locked · starting unseen timetables and passenger draws")
    controls.clear()
    model.banks.clear()
    model.base_book.clear()
    for case in cases[3:]:
        compare(finalists, case)
        controls.clear()
    core["validation"] = validate(core["results"])
    for p in finalists:
        p["validation"] = validate(p["results"])
        p["total_validation"] = validate(p["combined"])
    state["chosen"] = choose(finalists, high_cap, core["validation"]["passes"])
    state["phase"] = "finished"
