"""Additional pass-specific HD labels, sharing a deduplicated original cache.

Run paris_photo_evening.py pass1 --collect. Later passes can specify additional
--source-plan paths. The scan coordinator supplies signs/photos-finished after
each pass. Each sign journal and its leases belong to that pass only.
A visibleN pass reuses cached originals offline unless --secondary is set.
Secondary workers give the first two surveys priority on the shared rate gate.
Use --snapshot with --collect to seal only currently signed rows backed by
existing HD originals. Supply --source-plan for each camera plan in that
snapshot, then use the same arguments with --audit to validate the output.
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
from paris_photo_report import atomic, records

E = DIR / "evening"
PRIMARY = E / "primary-hd-sids.json"
CLAIMS = E / "letter-claims.jsonl"
NEXT = E / "letter-next"
END = datetime.datetime.fromisoformat("2027-01-01T16:47:30-08:00").timestamp()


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
    def __init__(self, folder, primary, secondary=False):
        super().__init__(120, END)
        self.primary = primary
        self.folder = folder
        self.owners = {}
        self.offset = 0
        self.secondary = secondary
        self.earliest = 0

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

    def optional_rate(self, now):
        # Re-evaluate spare capacity before every secondary reservation. While
        # the initial queue is live, keep most of the 0.5/s for pass1. Allow
        # a larger share once its 1.5/s is released and pass1 catches up.
        phase = E / "pass1"
        done = (phase / "letters-finished").exists()
        if not (phase / "letters-plan.json").exists():
            return 0.0
        backlog = 0 if done else json.loads((phase / "letters-plan.json").read_text())["remaining_requests"]
        if not (DIR / "letters-finished").exists():
            if backlog >= 450:
                return 0.0
            return 0.10 if backlog >= 80 else 0.24
        if done:
            return 2.0
        margin = 1.70 - (backlog + 25) / max(self.end - now, 1.0)
        return max(0.0, min(0.85 if backlog >= 80 else 1.45, margin))

    def may_submit(self):
        if not self.secondary:
            return True
        now = time.time()
        if now < self.earliest:
            return False
        speed = self.optional_rate(now)
        if speed <= 0 or worker.pause_epoch() > now:
            self.earliest = now + 5
            return False
        # All optional processes share this throttle in addition to the
        # common start gate. Missing a slot never reserves a camera or bytes.
        with (E / "letter-optional-next").open("a+") as fp:
            fcntl.flock(fp, fcntl.LOCK_EX)
            fp.seek(0)
            self.earliest = float(fp.read().strip() or 0)
            if self.earliest > now:
                return False
            self.earliest = now + 1 / speed
            fp.seek(0)
            fp.truncate()
            fp.write(str(self.earliest))
            fp.flush()
            return True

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
        resolved = {}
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
                owner = E / self.owners[sid]
                if owner not in resolved:
                    resolved[owner] = {
                        r["sid"] for r in records(owner / "letter-requests.jsonl") if r["event"] == "finish"
                    }
                if sid not in resolved[owner] and not (owner / "letters-finished").exists():
                    return False
            else:
                return False
        return True


class CachedOnly:
    """Never schedule a request. Reproject approved poses only when the original is on disk."""

    halted = False

    def __init__(self, candidates, snapshot=False):
        self.ids = set(candidates.items)
        self.snapshot = snapshot

    def reserved(self):
        return self.ids

    def may_submit(self):
        return False

    def claim(self, sid):
        raise RuntimeError("Unexpected cache-only reservation " + sid)

    def rate(self):
        return 0

    def complete(self, c, processed, charged):
        if charged:
            raise ValueError("Unexpected online register")
        if self.snapshot:
            # The caller has frozen a prefix of the sign journal. Ranked() selected
            # all currently reusable frames, and the pool has drained.
            return True
        for archive in [DIR, *sorted(E.glob("pass*"))]:
            if (archive / "letters.lock").exists() and not (archive / "letters-finished").exists():
                return False
        return not any(
            (worker.HD / (sid + ".jpg")).exists() and any(h["key"] not in processed for h in hits)
            for sid, hits in c.choices.items()
        )


def run(args):
    if re.fullmatch(r"visible[0-9]+", args.name):
        worker.CACHE_ONLY = not args.secondary
    elif not re.fullmatch(r"pass[0-9]+", args.name):
        raise ValueError("Expected a numbered pass")
    if args.cache_only or args.snapshot:
        worker.CACHE_ONLY = True
    worker.PLAN_ONLY = bool(args.snapshot and args.source_plan)
    run = E / args.name
    if not run.is_dir():
        raise ValueError("Initialize the photo pass first")
    lease = (run / "letters.lock").open("a")
    fcntl.flock(lease, fcntl.LOCK_EX | fcntl.LOCK_NB)
    plans = args.source_plan or (
        [E / "cached_next.jsonl"]
        if args.name == "pass2"
        else [DIR / "extra_sphere/schedule.jsonl", E / "pin0.jsonl"]
    )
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
    if time.time() >= END and not args.snapshot:
        raise SystemExit("Window expired")
    primary = None if worker.CACHE_ONLY else primary_ids()
    # A snapshot cannot submit storage requests. It processes one frozen
    # batch of signed rows and may be generated after the transfer window.
    worker.configure_pass(run, plans, float("inf") if args.snapshot else END)
    candidates = worker.Candidates()
    worker.collect(
        candidates,
        CachedOnly(candidates, args.snapshot)
        if worker.CACHE_ONLY
        else Extensions(run, primary, args.secondary),
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("name")
    dispatch = parser.add_mutually_exclusive_group()
    dispatch.add_argument("--secondary", action="store_true")
    dispatch.add_argument("--cache-only", action="store_true")
    dispatch.add_argument(
        "--snapshot", action="store_true", help="Project current signed rows from disk once, then seal"
    )
    parser.add_argument("--source-plan", action="append", type=Path)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--collect", action="store_true")
    mode.add_argument("--audit", action="store_true")
    run(parser.parse_args())
