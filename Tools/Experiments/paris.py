"""Run an illustrative corridor experiment using observed Line 1 locations.

All prices, demand, the alignment, service and surrounding network are simulated.
The test deliberately omits then restores an existing stop. It is not a siting study.
"""
import json
from pathlib import Path

from citysim import Lab, Snapshot
from citysim.data import ParisGrid, convert, download
from citysim.lab import ROOT


def station_tiles(layer):
    if layer["source"] != "stations" or layer["map_sha256"] != ParisGrid().hash:
        raise ValueError("Expected stations converted against the Paris extract")
    stations = {r["name"]: r["tile"] for r in layer["records"] if r["line"] == "METRO 1"}
    names = ["Bastille", "Saint-Paul", "Hôtel de Ville", "Châtelet", "Louvre-Rivoli",
             "Palais Royal - Musée du Louvre", "Tuileries", "Concorde"]
    return [stations[name] for name in names]


def report(folder, scenarios):
    metrics = ("TransitRiders", "Drivers", "commuters", "commuteMinutes", "construction",
               "over60", "Employed", "waitingSeconds", "unassignedLegs", "Net")
    rows = {}
    for name, snapshot in scenarios.items():
        history = snapshot.history[-7:]
        rows[name] = [{k: day[k] for k in metrics} for day in history]
        for day in rows[name]:
            day["construction"] -= snapshot.data["checkpoints"][-2]["construction"]
    template = Path(__file__).with_name("corridor.html").read_text()
    (folder / "report.html").write_text(template.replace("__RUNS__", json.dumps(rows)))


def main():
    folder = ROOT / "Build/Research"
    raw = folder / "stations.raw.json"
    if not raw.exists():
        download("stations", raw)
    layer = convert(raw, folder / "stations.json")
    tiles = station_tiles(layer)
    middle = tiles.pop(4)
    lab = Lab(workers=2)
    start = lab.snapshot("paris", warmup=2)
    if start.rail[2]["stops"]:
        raise ValueError("Expected a free metro slot")
    path = start.fork()
    for tile in tiles:
        path = path.add_station(2, tile)
    base = lab.run(path.headway(2, 8), days=1)
    folder = folder / "corridor"
    base.save(folder / "start.json")
    saved = Snapshot.load(folder / "start.json")
    infill = saved.fork().add_station(2, middle, index=4)
    experiments = dict(control=saved.fork(), infill=infill, frequent=saved.fork().headway(2, 4),
                       both=infill.headway(2, 4), pass_only=saved.fork().policy("transit_pass", True))
    scenarios = lab.parallel(experiments, days=7)
    baseline = scenarios["control"]
    summary = {"source": layer["url"], "raw_sha256": layer["raw_sha256"], "start": saved.id,
               "description": "Illustrative seven-day scenarios on generated demand. Final day deltas vs control.",
               "control": baseline.metrics, "deltas": {}}
    for name, result in scenarios.items():
        result.save(folder / (name + ".json"))
        delta = result.compare(baseline)
        summary["deltas"][name] = delta
        print(name, {k: delta[k] for k in ("TransitRiders", "Drivers", "commuteMinutes", "construction")})
    report(folder, scenarios)
    (folder / "comparison.json").write_text(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
