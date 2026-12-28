"""Print recent and incoming notifications from a running agent city."""
import argparse
from time import sleep

from citysim import LiveCity, SimulationError


def incoming(previous, current):
    # History is a bounded FIFO. Preserve repeated actions at the same minute.
    for size in range(min(len(previous), len(current)), 0, -1):
        if previous[-size:] == current[:size]:
            return current[size:]
    return current


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pid", type=int)
    args = parser.parse_args()
    game = LiveCity(pid=args.pid)
    previous = []
    while True:
        report = game.events()
        for line in incoming(previous, report["history"]):
            print(report["city"], line, flush=True)
        previous = report["history"]
        sleep(.6)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
    except SimulationError as error:
        raise SystemExit(str(error))
