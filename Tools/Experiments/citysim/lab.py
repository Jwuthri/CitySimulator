from __future__ import annotations

import csv
import hashlib
import json
import os
import plistlib
import re
import subprocess
import sys
import tempfile
import time
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass, replace
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
CITIES = {"azure": 0, "paris": 5, "san_francisco": 6, "new_york": 7, "london": 8,
          "tokyo": 9, "barcelona": 10, "dubai": 11}
FLAGS = {"filters", "housing_aid", "transit_pass", "outreach"}


class SimulationError(RuntimeError):
    pass


def _json(data):
    return json.dumps(data, sort_keys=True, separators=(",", ":"), allow_nan=False)


def _integer(value, low, high):
    if type(value) is not int or not low <= value <= high:
        raise ValueError(f"Expected an integer in [{low}, {high}], received {value!r}")
    return value


def _action(data):
    """Only the typed intervention vocabulary can cross the process boundary."""
    op = data["op"]
    if op in FLAGS or op == "pause":
        args = {"value": _integer(data["value"], 0, 1)}
    elif op in ("headway", "tax", "grid_power", "rail_seats", "rider_weight"):
        limits = {"headway": (3, 30), "rail_seats": (1, 3000), "rider_weight": (1, 50), "tax": (0, 20), "grid_power": (0, 100_000_000)}
        args = {"value": _integer(data["value"], *limits[op])}
    elif op == "station":
        args = {"index": _integer(data["index"], -1, 15), "tile": _integer(data["tile"], 0, 512**2-1)}
    else:
        raise ValueError(f"Unknown intervention {op!r}")
    if op in ("headway", "pause", "station", "rail_seats"):
        args["line"] = _integer(data["line"], 0, 7)
    if set(data) != {"op", *args}:
        raise ValueError(f"Unexpected parameters for {op}")
    return dict(op=op, **args)


@dataclass(frozen=True)
class Snapshot:
    """Immutable replay checkpoint including the observations made at each boundary."""
    _data: str

    @property
    def data(self):
        return json.loads(self._data)

    @property
    def id(self):
        return hashlib.sha256(self._data.encode()).hexdigest()

    @property
    def metrics(self):
        return _metrics(self.data["checkpoints"][-1])

    @property
    def rail(self):
        return self.data["rail"]

    @property
    def history(self):
        return [_metrics(frame) for frame in self.data["history"]]

    def save(self, path):
        path = Path(path)
        path.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.NamedTemporaryFile("w", dir=path.parent, delete=False) as tmp:
            json.dump({"id": self.id, "snapshot": self.data}, tmp, allow_nan=False)
        os.replace(tmp.name, path)

    @classmethod
    def load(cls, path):
        record = json.loads(Path(path).read_text())
        value = cls(_json(record["snapshot"]))
        if value.id != record["id"] or value.data["plan"]["version"] != 1:
            raise ValueError("Damaged or unsupported snapshot")
        return value

    def fork(self):
        return Scenario(self)

    def compare(self, baseline):
        return compare(self, baseline)


def _metrics(frame):
    # Preserve nested stats for replay. Each leaf becomes a numeric column
    # for comparison and history, e.g. Taxes.Low or Demand.Homes.x.
    metrics = {}

    def collect(values, prefix=""):
        for key, value in values.items():
            name = prefix + key
            if isinstance(value, dict):
                collect(value, name + ".")
            else:
                metrics[name] = value

    collect(frame["stats"])
    metrics.update((k, v) for k, v in frame.items() if k != "stats")
    return metrics


def compare(scenario: Snapshot, baseline: Snapshot):
    """Signed final differences for sibling branches of equal duration."""
    s, b = scenario.data, baseline.data
    if not s["parent"] or s["parent"] != b["parent"] or s["build"] != b["build"]:
        raise ValueError("Use two branches of the same snapshot and worker build")
    if s["checkpoints"][-1]["day"] != b["checkpoints"][-1]["day"]:
        raise ValueError("Run the unchanged control and intervention for the same number of days")
    end, control = scenario.metrics, baseline.metrics
    return {k: end[k] - control[k] for k in end if k != "day"}


@dataclass(frozen=True)
class Scenario:
    parent: Snapshot
    _changes: tuple[str, ...] = ()

    def change(self, op, **kwargs):
        return replace(self, _changes=self._changes + (_json(_action(dict(op=op, **kwargs))),))

    def policy(self, name, enabled):
        if name not in FLAGS or type(enabled) is not bool:
            raise ValueError(f"Expected one of {sorted(FLAGS)} and a boolean")
        return self.change(name, value=int(enabled))

    def tax(self, percent):
        return self.change("tax", value=percent)

    def grid_power(self, capacity):
        return self.change("grid_power", value=capacity)

    def headway(self, line, minutes):
        return self.change("headway", line=line, value=minutes)

    def pause(self, line, paused=True):
        if type(paused) is not bool:
            raise ValueError("paused must be a boolean")
        return self.change("pause", line=line, value=int(paused))

    def rail_seats(self, line, places):
        return self.change("rail_seats", line=line, value=places)

    def rider_weight(self, people):
        """Stress the booking model only. One representative requests this many places."""
        return self.change("rider_weight", value=people)

    def add_station(self, line, tile, index=-1):
        return self.change("station", line=line, tile=tile, index=index)


class Lab:
    def __init__(self, app=None, *, workers=2, threads=2, timeout=600):
        self.app = Path(app or os.getenv("CITYSIM_APP", ROOT / "Build/Research/CityWorker.app")).resolve()
        self.workers = _integer(workers, 1, 64)
        self.threads = _integer(threads, 1, 64)
        self.timeout = timeout
        if not (self.app / "Contents/Info.plist").is_file():
            raise FileNotFoundError(f"Missing {self.app}. Run Tools/Experiments/build.sh or set CITYSIM_APP")
        with (self.app / "Contents/Info.plist").open("rb") as f:
            name = plistlib.load(f)["CFBundleExecutable"]
        self.exe = self.app / "Contents/MacOS" / name

    def snapshot(self, city="paris", *, warmup=0, blocks=0):
        if city not in CITIES or (blocks and city != "azure"):
            raise ValueError("Use a supported city, or azure with synthetic benchmark blocks")
        plan = dict(version=1, region=CITIES[city], blocks=blocks, stages=[])
        if _integer(warmup, 0, 36500):
            plan["stages"].append({"changes": [], "days": warmup})
        return self._execute(plan)[0]

    def replay(self, snapshot):
        """Check the complete recorded run, including final line matrices."""
        state = snapshot.data
        data = self._execute(state["plan"])[0].data
        data["parent"] = state["parent"]
        if Snapshot(_json(data)).id != snapshot.id:
            raise SimulationError("Snapshot does not replay on this build")
        return snapshot

    def benchmark(self, blocks, days=5):
        plan = dict(version=1, region=0, blocks=_integer(blocks, 1, 1000),
                    stages=[{"days": days, "changes": []}])
        return self._execute(plan)

    def run(self, scenario: Scenario, days=1):
        plan = scenario.parent.data["plan"]
        plan["stages"].append(dict(days=days, changes=list(map(json.loads, scenario._changes))))
        return self._execute(plan, scenario.parent)[0]

    def parallel(self, scenarios: dict[str, Scenario], days=1):
        # No pool of shared Unity objects. A failed run leaves its parent pristine.
        with ThreadPoolExecutor(max_workers=self.workers) as pool:
            jobs = {name: pool.submit(self.run, run, days) for name, run in scenarios.items()}
            return {name: job.result() for name, job in jobs.items()}

    def commuters(self, snapshot: Snapshot):
        """Reconstruct and verify the exact Paris snapshot before exposing its demand."""
        state = snapshot.data
        if state["plan"]["region"] != CITIES["paris"]:
            raise ValueError("Expected a Paris snapshot")
        records = []
        replay = self._execute(state["plan"], commuters=records)[0].data
        replay["parent"] = state["parent"]
        if Snapshot(_json(replay)).id != snapshot.id:
            raise SimulationError("Commuter export does not match the snapshot")
        if len(records) != snapshot.metrics["commuters"]:
            raise SimulationError("Incomplete commuter export")
        return records

    def search(self, snapshot: Snapshot, question: str, *, at: str, provider="local",
               model="", base_url="", api_key=None, limit=100):
        """Search the final snapshot day at HH:MM. Only explicit AI providers receive the question."""
        providers = {"local": "local", "ollama": "Ollama", "codex": "Codex",
                     "claude-code": "ClaudeCode", "openai": "OpenAI", "claude": "Claude",
                     "openrouter": "OpenRouter", "custom": "Compatible"}
        if provider not in providers:
            raise ValueError("Choose a provider from " + ", ".join(providers))
        if not isinstance(at, str) or not re.fullmatch(r"(?:[01][0-9]|2[0-3]):[0-5][0-9]", at):
            raise ValueError("Use 24-hour time HH:MM")
        if not isinstance(question, str) or not 1 <= len(question.strip()) <= 256:
            raise ValueError("Enter a question of 1 to 256 characters")
        if provider == "custom" and not (model and base_url):
            raise ValueError("Custom search requires model and base_url")
        if base_url and provider != "custom":
            raise ValueError("base_url is only available for custom search")
        if api_key is not None and provider not in ("openai", "claude", "openrouter", "custom"):
            raise ValueError("This provider does not take an API key here")
        state = snapshot.data
        options = dict(question=question.strip(), backend=providers[provider], model=model,
                       minute=int(at[:2])*60 + int(at[3:]), limit=_integer(limit, 1, 10000),
                       baseUrl=base_url, build=state["build"])
        replay, stats = self._execute(state["plan"], search=options, api_key=api_key)
        data = replay.data
        data["parent"] = state["parent"]
        if Snapshot(_json(data)).id != snapshot.id:
            raise SimulationError("Search replay does not match the snapshot")
        return dict(stats["search"], at=at, provider=provider)

    def _execute(self, plan, parent=None, commuters=None, *, search=None, api_key=None):
        if plan["version"] != 1 or plan["region"] not in CITIES.values():
            raise ValueError("Unknown experiment format or region")
        _integer(plan["blocks"], 0, 1000)
        day = 0
        for stage in plan["stages"]:
            day += _integer(stage["days"], 0, 36500-day)
            for change in stage["changes"]:
                _action(change)

        with tempfile.TemporaryDirectory(prefix="citysim-") as folder:
            work = Path(folder)
            request, response, log = (work / x for x in ("request.json", "result.json", "worker.log"))
            request.write_text(_json(plan))
            cmd = [str(self.exe), "-batchmode", "-nographics", "-job-worker-count", str(self.threads),
                   "-logFile", str(log), "-experiment", str(request), str(response)]
            if commuters is not None:
                cmd.extend(["-commuters", str(work / "commuters.csv")])
            env = None
            if search is not None:
                path = work / "search.json"
                path.write_text(_json(search))
                cmd.extend(["-city-search", str(path)])
                env = dict(os.environ, CITYSIM_SESSION_KEY=api_key or "")
            # Launch directly so timeouts kill the actual worker, never just its shell.
            started = time.monotonic()
            with tempfile.TemporaryFile() as output, subprocess.Popen(
                    cmd, cwd=work, env=env, stdout=output, stderr=subprocess.STDOUT) as p:
                peak = 0
                try:
                    while p.poll() is None:
                        if time.monotonic() - started > self.timeout:
                            raise SimulationError("City worker timed out")
                        if sys.platform == "darwin":
                            rss = subprocess.run(["/bin/ps", "-o", "rss=", "-p", str(p.pid)],
                                                 capture_output=True).stdout.strip()
                            if rss.isdigit():
                                peak = max(peak, int(rss))
                        try:
                            p.wait(timeout=.25)
                        except subprocess.TimeoutExpired:
                            pass
                finally:
                    if p.poll() is None:
                        p.kill()
                        p.wait()
                text = log.read_text(errors="replace") if log.exists() else ""
                if p.returncode or not response.exists() or "Experiment failed:" in text:
                    output.seek(0)
                    msg = re.search(r"Experiment failed: (.*)", text)
                    raise SimulationError(msg[1] if msg else (text or output.read().decode(errors="replace"))[-2000:])
            result = json.loads(response.read_text())
            if commuters is not None:
                export = work / "commuters.csv"
                if not export.exists():
                    raise SimulationError("Rebuild the worker with Tools/Experiments/build.sh for commuter export")
                with export.open(encoding="utf-8-sig") as f:
                    commuters.extend({k:int(v) for k,v in row.items()} for row in csv.DictReader(f))
            if search is not None:
                output_path = work / "search.json.out"
                if not output_path.exists():
                    raise SimulationError("Use a search-enabled CityWorker and create a new snapshot")
                matches = json.loads(output_path.read_text())
        perf = dict(elapsed_s=time.monotonic()-started, peak_rss_mib=peak/1024,
                    setup_ms=result.pop("setupMs"), step_ms=result.pop("stepMs"))
        if search is not None:
            perf["search"] = matches
        if result["version"] != 1 or result["checkpoints"][-1]["day"] != day:
            raise SimulationError("Incomplete worker response")
        if parent:
            previous = parent.data
            if (result["build"] != previous["build"] or result["checkpoints"][:-1] != previous["checkpoints"]
                    or result["history"][:len(previous["history"])] != previous["history"]):
                raise SimulationError("Worker version or replay differs from parent. Start a fresh baseline.")
        result.update(plan=plan, parent=parent.id if parent else None)
        return Snapshot(_json(result)), perf
