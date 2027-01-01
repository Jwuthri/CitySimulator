"""Offline comparison in the single shared Mac player, no model access."""
import importlib.util
from contextlib import closing
import os
import re
import select
import signal
import subprocess
import sys
import time
from pathlib import Path

from draw import ROOT, D, digest, save
from relief import prepare

F = D / "FloorSurvey"
spec = importlib.util.spec_from_file_location("isolation", ROOT / "Tools/isolated-decade.py")
iso = importlib.util.module_from_spec(spec)
spec.loader.exec_module(iso)
iso.out = F
sequence = ["muse-rows", "luna-rows", "muse-before", "muse", "luna", "luna-before",
            "luna-before.2", "luna.2", "muse.2", "muse-before.2",
            "luna-finish", "muse-finish", "muse-finish.2", "luna-finish.2", "luna-rows.2", "muse-rows.2"]


def inputs(tag):
    variant = tag.split(".")[0]
    if variant.endswith("-finish"):
        from finish import generate
        return generate(prepare(variant.replace("-finish", "-rows")), F / tag)
    return prepare(variant)


def heavy():
    listing = subprocess.check_output(["ps", "-Aco", "%cpu=,comm="], text=True)
    return [(c, n) for line in listing.splitlines() if len(p := line.split(None, 1)) == 2
            for c, n in [p] if float(c) > 100 and n != "Tidehaven"]


def run(tag, sha):
    folder = F / tag
    folder.mkdir(exist_ok=True)
    if (folder/"player.log").exists():
        raise FileExistsError(folder)
    save(folder/"trial.json", inputs(tag))
    shots = tag.endswith(("-rows", "-finish"))
    iso.idle(1)
    # Log external load throughout. Bound preflight so a busy workstation
    # cannot strand the shared game behind this benchmark indefinitely.
    deadline = time.monotonic()+6
    while heavy() and time.monotonic()<deadline:
        time.sleep(1)
    iso.note("Starting "+tag)
    args = ["./Tools/mac.sh", "play", "--no-build", "--foreground", "-atlasQA", "-streetVisionQA",
            "-streetVisionTrial", "-streetFrames", *(["-streetShots"] if shots else []),
            "-screen-fullscreen", "0", "-screen-width", "1440", "-screen-height", "960",
            "-logFile", str(folder/"player.log")]
    with (folder/"launch.log").open("w") as stream, (folder/"workloads.log").open("w") as history:
        with subprocess.Popen(args, stdout=stream, stderr=subprocess.STDOUT) as job:
            while job.poll() is None:
                print(iso.utc(), iso.active(), heavy(), file=history, flush=True)
                try:
                    job.wait(timeout=1)
                except subprocess.TimeoutExpired:
                    pass
    log = (folder/"player.log").read_text()
    if (job.returncode or "Street frame survey finished 16" not in log or
            "Street FPS 1440x960" not in log or "sync=0 cap=-1 paced=False rate=0" not in log or
            (shots and "StreetVision survey finished" not in log) or "Exception:" in log or
            digest(iso.assembly) != sha):
        raise RuntimeError(tag)
    iso.note(tag+" "+re.search("StreetVision sites .*", log)[0])


def main():
    F.mkdir(exist_ok=True)
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(143))
    tags = [t for t in sys.argv[1:] if t != "--no-build"] or sequence
    try:
        iso.note("Waiting for shared Unity slots")
        gate = iso.build/".tidehaven-exclusive.lock"
        # The shared player can be busy for minutes. Watch for release without
        # spinning or launching shlock every frame. Recheck stale PIDs on timeout.
        while True:
            try:
                with gate.open() as owner, closing(select.kqueue()) as events:
                    os.kill(int(owner.read()), 0)
                    notice = select.kevent(owner.fileno(), filter=select.KQ_FILTER_VNODE,
                                           flags=select.KQ_EV_ADD | select.KQ_EV_ONESHOT,
                                           fflags=select.KQ_NOTE_DELETE | select.KQ_NOTE_RENAME)
                    if os.fstat(owner.fileno()).st_nlink and not events.control([notice], 1, 5):
                        continue
            except (ProcessLookupError, FileNotFoundError, ValueError):
                pass
            if not subprocess.call(["/usr/bin/shlock", "-p", iso.pid, "-f", gate]):
                iso.owned.append(gate)
                iso.note("Reserved "+gate.name)
                break
        for n in (1, 2):
            iso.reserve(Path(os.environ.get("UNITY_SLOT_ROOT", iso.build))/f".unity-slot-{n}.lock")
        iso.idle()
        # A preceding job can have just built these sources while we waited.
        sources = (ROOT/"Assets/Scripts/Mapped").glob("StreetVision*.cs")
        fresh = (iso.assembly.exists() and all(p.stat().st_mtime < iso.assembly.stat().st_mtime for p in sources)
                 and b"StreetSurfaces" in iso.assembly.read_bytes() and b"StreetHardware" in iso.assembly.read_bytes())
        if "--no-build" not in sys.argv and not fresh:
            with (F/"build.log").open("w") as stream:
                subprocess.run(["./Tools/mac.sh", "build"], stdout=stream, stderr=subprocess.STDOUT, check=True)
        iso.reserve(iso.build/".tidehaven-editor.lock")
        signature = iso.signed_digest("start")
        if b"StreetFrameSurvey" not in iso.assembly.read_bytes():
            raise RuntimeError("Missing frame survey")
        for tag in tags:
            run(tag, signature[1])
        if iso.signed_digest("end") != signature:
            raise RuntimeError("Build changed")
    finally:
        for lock in iso.owned.copy()[::-1]:
            iso.release(lock)


if __name__ == "__main__":
    main()
