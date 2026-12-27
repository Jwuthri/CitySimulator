import argparse

from . import GOALS, options
from .runner import run


def main():
    parser = argparse.ArgumentParser(
        description="Run a Paris commute investment search"
    )
    for k, v in options().items():
        if k == "goal":
            parser.add_argument("--goal", choices=GOALS, default=v)
        else:
            parser.add_argument("--" + k, type=int, default=v)
    args = vars(parser.parse_args())
    state = run(**args)
    print(state["id"], state["status"], state["chosen"])
    if state["status"] == "complete":
        from .export import export

        print(export(ident=state["id"]))


if __name__ == "__main__":
    main()
