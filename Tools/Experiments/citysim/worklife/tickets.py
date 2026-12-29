"""Only the T3b line. The forecast entry point always requests 2023."""

from collections import Counter
from datetime import date
from statistics import mean
from zipfile import ZipFile

from ..line11 import ROOT, validation_url
from ..line11.inputs import day_key, fetch, rows


def days(year):
    return [date(year, 11, d) for d in range(13, 31) if date(year, 11, d).weekday() < 5]


def average(values, year):
    result = []
    for weekday in range(5):
        observations = [
            values[d.isoformat()]
            for d in days(year)
            if d.weekday() == weekday and d.isoformat() in values
        ]
        if len(observations) < 2 or min(observations) <= 0:
            raise ValueError("Need two positive observations for each weekday")
        result.append(mean(observations))
    return result


def read(year):
    url = validation_url("surface", year)
    archive = ROOT / "raw" / f"surface-{year}.zip"
    sha = fetch(archive, url)
    total = Counter()
    selected = set(days(year))
    suppressed = 0
    fields = [
        "jour",
        "libelleligne",
        "codestiftrns",
        "codestifres",
        "codestifligne",
        "nbvald",
    ]
    with ZipFile(archive) as z:
        for filename in z.namelist():
            name = filename.upper()
            if (
                "NB" not in name
                or "PROFIL" in name
                or not name.endswith((".TXT", ".CSV"))
                or any(s in name for s in ("_T1", "_T2", "_T3", "_S1"))
            ):
                continue
            it = rows(z, filename)
            header = next(it)
            indices = [header.index(f) for f in fields]
            for r in it:
                if not r or r[indices[1]].strip().upper() != "T3B":
                    continue
                when, _, op, network, code, raw = [r[i].strip() for i in indices]
                if (op, network, code) != ("100", "112", "3"):
                    raise ValueError("Check tram identity")
                d = day_key(when)
                if d not in selected:
                    continue
                if raw.isdigit():
                    value = int(raw)
                elif "5" in raw and ("<" in raw or "moins" in raw.lower()):
                    value = 2.5
                    suppressed += 1
                else:
                    raise ValueError(raw)
                total[d.isoformat()] += value
    return {
        "values": dict(total),
        "mean": average(total, year),
        "suppressed": suppressed,
        "sha256": sha,
        "url": url,
    }
