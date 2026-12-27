"""Measure the actual worker. Never change the simulated map to meet a machine budget."""
from statistics import median


def measure(lab, sizes=(10, 100, 250, 500, 1000), days=9):
    for blocks in sizes:
        snapshot, perf = lab.benchmark(blocks, days=days)
        yield dict(threads=lab.threads, build=snapshot.data["build"], blocks=blocks,
                   agents=snapshot.data["checkpoints"][0]["stats"]["Population"],
                   end=snapshot.metrics["Population"], median_ms=median(perf["step_ms"][2:]),
                   **perf)


def recommend(rows, *, cpu_threads, ram_mib, max_step_ms, parallel=1):
    """Largest tested population meeting an explicit per-batch budget. No extrapolation."""
    if min(cpu_threads, ram_mib, max_step_ms, parallel) <= 0:
        raise ValueError("Expected positive budgets")
    choices = []
    for row in rows:
        if row["peak_rss_mib"] <= 0 or row["median_ms"] > max_step_ms:
            continue
        # ps polling can miss transient peaks. Reserve 50% above the measured RSS.
        count = min(int(ram_mib / (1.5*row["peak_rss_mib"])), cpu_threads // (row["threads"]+1))
        if count >= parallel:
            choices.append(dict(agents=row["agents"], workers=count, threads=row["threads"],
                                median_ms=row["median_ms"], build=row["build"]))
    return max(choices, key=lambda r: r["agents"], default=None)
