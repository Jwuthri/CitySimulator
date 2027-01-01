"""Additional pass-specific HD labels, sharing a deduplicated original cache.

Run paris_photo_evening.py pass1 --collect. Later passes can specify additional
--source-plan paths. The scan coordinator supplies signs/photos-finished after
each pass. Each sign journal and its leases belong to that pass only.
"""

import argparse
import datetime
import fcntl
import json
import re
import time
from pathlib import Path

import cv2
import paris_photo_letters as worker
from draw import digest
from paris_photo_index import DIR
from paris_photo_report import atomic

E = DIR / "evening"
PRIMARY = E / "primary-hd-sids.json"
CLAIMS = E / "letter-claims.jsonl"
NEXT = E / "letter-next"
END = datetime.datetime.fromisoformat("2027-01-01T16:40:00-08:00").timestamp()


def primary_ids():
    """The original job has a frozen set of outstanding requests. Never race it."""
    version = digest(DIR / "signs/predictions.jsonl")
    if PRIMARY.is_file():
        info = json.loads(PRIMARY.read_text())
        if info["hash"] == version:
            return set(info["cameras"])
    if not worker.signs_ready():
        raise ValueError("Original signs have not finished")
    main = worker.Candidates()
    main.refresh()
    atomic(PRIMARY, {"hash": version, "cameras": sorted(main.choices)})
    return set(main.choices)


class Extensions(worker.SharedLimit):
    def __init__(self, folder, primary):
        super().__init__(120, END)
        self.primary = primary
        self.folder = folder
        self.owners = {}
        self.offset = 0

    def rate(self):
        # All extensions together stay below 0.5/s until the root queue
        # releases its 1.5/s, then 2/s. Backoff may lower either allowance.
        return min(60 / self.delay, 120 if (DIR / "letters-finished").is_file() else 30)

    def wait(self):
        while True:
            super().wait()
            with NEXT.open("a+") as gate:
                fcntl.flock(gate, fcntl.LOCK_EX)
                gate.seek(0)
                now = time.time()
                seconds = max(float(gate.read().strip() or 0), worker.pause_epoch()) - now
                if seconds <= 0:
                    gate.seek(0)
                    gate.truncate()
                    gate.write(str(now + 60 / self.rate()))
                    gate.flush()
                    return
            time.sleep(min(2.0, seconds))

    def read_claims(self, log):
        log.seek(self.offset)
        for line in log:
            entry = json.loads(line)
            self.owners[entry["sid"]] = entry["pass"]
        self.offset = log.tell()

    def reserved(self):
        with CLAIMS.open("a+") as log:
            fcntl.flock(log, fcntl.LOCK_EX)
            self.read_claims(log)
        return self.primary | self.owners.keys()

    def claim(self, sid):
        with CLAIMS.open("a+") as log:
            fcntl.flock(log, fcntl.LOCK_EX)
            self.read_claims(log)
            if sid in self.primary or sid in self.owners or (worker.HD / (sid + ".jpg")).exists():
                return False
            worker.journal(log, {"sid": sid, "pass": self.folder.name})
            self.owners[sid] = self.folder.name
            self.offset = log.tell()
            return True

    def complete(self, c, processed, charged):
        """Wait for originals in progress elsewhere to become reusable cache hits."""
        for sid, hits in c.choices.items():
            if not any(h["key"] not in processed for h in hits):
                continue
            if (worker.HD / (sid + ".jpg")).is_file():
                return False
            if sid in charged:
                continue
            if sid in self.primary:
                if not (DIR / "letters-finished").exists():
                    return False
            elif sid in self.owners:
                if not (E / self.owners[sid] / "letters-finished").exists():
                    return False
            else:
                return False
        return True


class CachedOnly:
    """Never schedule a request. Reproject approved poses only when the original is on disk."""

    halted = False

    def __init__(self, candidates):
        self.ids = set(candidates.items)

    def reserved(self):
        return self.ids

    def claim(self, sid):
        raise RuntimeError("Unexpected cache-only reservation " + sid)

    def rate(self):
        return 0

    def complete(self, c, processed, charged):
        if charged:
            raise ValueError("Unexpected online register")
        for archive in [DIR, *sorted(E.glob("pass*"))]:
            if (archive / "letters.lock").exists() and not (archive / "letters-finished").exists():
                return False
        return not any(
            (worker.HD / (sid + ".jpg")).exists() and any(h["key"] not in processed for h in hits)
            for sid, hits in c.choices.items()
        )


def run(args):
    if re.fullmatch(r"visible[0-9]+", args.name):
        worker.CACHE_ONLY = True
    elif not re.fullmatch(r"pass[0-9]+", args.name):
        raise ValueError("Expected a numbered pass")
    run = E / args.name
    if not run.is_dir():
        raise ValueError("Initialize the photo pass first")
    lease = (run / "letters.lock").open("a")
    fcntl.flock(lease, fcntl.LOCK_EX | fcntl.LOCK_NB)
    plans = args.source_plan or [DIR / "extra_sphere/schedule.jsonl", E / "pin0.jsonl"]
    if not all(p.is_file() for p in plans):
        raise FileNotFoundError("Missing camera plans")
    if not (run / "hd").exists():
        (run / "hd").symlink_to(worker.HD)
    if (run / "hd").resolve() != worker.HD.resolve():
        raise ValueError("Invalid cache link")
    cv2.setNumThreads(1)
    if args.audit:
        worker.configure_pass(run, plans, END)
        from paris_photo_letter_report import check

        check(True, worker.DONE.exists(), root=run)
        return
    if (run / "letters-finished").exists():
        raise SystemExit("Already finished")
    if time.time() >= END:
        raise SystemExit("Window expired")
    primary = None if worker.CACHE_ONLY else primary_ids()
    worker.configure_pass(run, plans, END)
    candidates = worker.Candidates()
    worker.collect(candidates, CachedOnly(candidates) if worker.CACHE_ONLY else Extensions(run, primary))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("name")
    parser.add_argument("--source-plan", action="append", type=Path)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--collect", action="store_true")
    mode.add_argument("--audit", action="store_true")
    run(parser.parse_args())
