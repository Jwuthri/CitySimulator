#!/usr/bin/env python3
"""Build once, then run the million-resident decade alone in the shared Mac player."""
import argparse
import csv
import datetime
import hashlib
import os
from pathlib import Path
import signal
import subprocess
import sys
import time

os.chdir(Path(__file__).resolve().parents[1])
# Keep lock and result paths relative to the open working directory so that
# moving Documents during a run does not strand reservations.
build = Path("Build")
app = build / "Fusion-Master/Tidehaven.app"
assembly = app / "Contents/Resources/Data/Managed/Assembly-CSharp.dll"
out = build / "IsolatedDecade" / datetime.datetime.now().strftime("%Y%m%d-%H%M%S")
pid = str(os.getpid())
owned = []


def utc():
    return datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds")


def note(message):
    print(utc(), message, flush=True)
    with (out / "run.log").open("a") as stream:
        print(utc(), message, file=stream)


def reserve(path):
    # shlock reclaims stale PIDs atomically. Never delete another runner's lock.
    while subprocess.call(["/usr/bin/shlock", "-p", pid, "-f", path]):
        time.sleep(1)
    owned.append(path)
    note(f"Reserved {path.name}")


def release(path):
    if path.exists() and path.read_text().strip() == pid:
        path.unlink()
    owned.remove(path)


def active():
    listing = subprocess.check_output(["ps", "-Aco", "pid=,comm="], text=True)
    return {int(parts[0]): parts[1] for line in listing.splitlines()
            if len(parts := line.split(None, 1)) == 2 and parts[1] in ("Unity", "Tidehaven")}


def idle(quiet_seconds=0):
    last = None
    since = None
    while True:
        running = active()
        if not running:
            now = time.monotonic()
            if since is None:
                since = now
            if now-since >= quiet_seconds:
                return
        else:
            since = None
        if running and running != last:
            note(f"Waiting for existing jobs {running}")
        last = running
        time.sleep(2)


def signed_digest(tag):
    subprocess.run(["codesign", "--verify", app], check=True)
    if not os.access(app / "Contents/Helpers/ParisData", os.X_OK):
        raise RuntimeError("Missing ParisData helper")
    digest = hashlib.sha256(assembly.read_bytes()).hexdigest()
    (out / (tag + ".sha256")).write_text(f"{digest}  {assembly}\n")
    # The signature also covers the executable, Burst library and assets.
    info = subprocess.check_output(["codesign", "-dvvv", app], stderr=subprocess.STDOUT, text=True)
    cdhash = next(line for line in info.splitlines() if line.startswith("CDHash="))
    note(f"{tag} {cdhash} {digest}")
    return cdhash, digest


def step(name):
    idle()
    note(f"Starting mac.sh {name}")
    with (out / (name + ".log")).open("w") as stream:
        subprocess.run(["./Tools/mac.sh", name], stdout=stream, stderr=subprocess.STDOUT, check=True)
    note(f"Completed mac.sh {name}")


def run():
    # An interactive city can stay open indefinitely. Don't block other
    # projects while waiting for it. Recheck after acquiring all the locks.
    # Don't take a short gap between two launches in another QA sequence.
    idle(30)
    # Acquire the shared worktree slots in the same order as unity-slot.sh.
    # Hold no editor lock while existing jobs drain, even if they build first.
    slots = Path(os.environ.get("UNITY_SLOT_ROOT", build))
    for n in (1, 2):
        reserve(slots / f".unity-slot-{n}.lock")
    reserve(build / ".tidehaven-exclusive.lock")
    editor = build / ".tidehaven-editor.lock"
    reserve(editor)
    idle()
    release(editor)
    if not args.installed:
        step("economy")
        step("build")
    else:
        note("Reusing the specified signed build")
    reserve(editor)
    idle()
    before = signed_digest("decade")
    if args.installed and args.installed != before[1]:
        raise RuntimeError("The requested build is no longer installed")
    log = out / "decade.log"
    command = ["./Tools/mac.sh", "play", "--no-build", "--foreground",
               "-screen-fullscreen", "0", "-screen-width", "1600", "-screen-height", "960",
               "-logFile", str(log.resolve()), "-havenDense", "-haven1000", "-charterScale",
               "-throughDay", "-midnightDays", "3650", "-scaleSaves"]
    if args.offscreen:
        command.extend(["-batchmode", "-havenRender"])
    note("Starting " + " ".join(command))
    samples = seen = 0
    with (out / "console.log").open("w") as console, (out / "isolation.csv").open("w") as trace:
        writer = csv.writer(trace)
        writer.writerow(["utc", "monotonic_seconds", "player_pid", "unity_editors", "other_players"])
        started = time.monotonic()
        player = subprocess.Popen(command, stdout=console, stderr=subprocess.STDOUT)
        try:
            while player.poll() is None:
                jobs = active()
                if jobs.get(player.pid) == "Tidehaven":
                    seen += 1
                    del jobs[player.pid]
                writer.writerow([utc(), round(time.monotonic()-started, 3), player.pid,
                                 list(jobs.values()).count("Unity"), list(jobs.values()).count("Tidehaven")])
                trace.flush()
                samples += 1
                if jobs:
                    raise RuntimeError(f"Concurrent jobs detected {jobs}")
                if not all(path.read_text().strip() == pid for path in owned):
                    raise RuntimeError("Lost a benchmark lock")
                try:
                    player.wait(timeout=2)
                except subprocess.TimeoutExpired:
                    pass
        finally:
            if player.poll() is None:
                player.terminate()
                player.wait()
        if player.returncode or not seen:
            raise RuntimeError(f"Player exit {player.returncode}, observed in {seen} samples")
    note(f"Player finished alone in {samples} samples")
    if before != signed_digest("end"):
        raise RuntimeError("Installed player changed during test")
    if args.offscreen:
        header = log.read_text(errors="replace")[:32768]
        if "Replay camera 1600x960" not in header or "Initializing Metal device caps" not in header:
            raise RuntimeError("Offscreen rendering was not verified")
    with (out / "report.log").open("w") as report:
        subprocess.run([sys.executable, "Tools/decade-report.py", log, "--require-saves"],
                       stdout=report, stderr=subprocess.STDOUT, check=True)
    note("Decade, saves and isolation checks passed")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--installed", metavar="SHA256", help="Reuse this verified assembly without rebuilding")
    parser.add_argument("--offscreen", action="store_true", help="Render each frame to the 1600x960 Metal target")
    args = parser.parse_args()
    if os.environ.get("UNITY_SLOT"):
        sys.exit("Run outside unity-slot.sh so both slots can be reserved")
    out.mkdir(parents=True)
    note(f"Runner {pid} output {out}")
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(143))
    try:
        run()
    finally:
        for lock in owned.copy()[::-1]:
            release(lock)
        note("Released benchmark locks")
