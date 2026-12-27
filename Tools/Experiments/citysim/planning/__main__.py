import argparse

from .runner import options, run


def main():
    parser = argparse.ArgumentParser(
        description="Run a Paris commute investment search"
    )
    for k, v in options().items():
        parser.add_argument("--" + k, type=int, default=v)
    args = vars(parser.parse_args())
    state = run(**args)
    print(state["id"], state["status"], state["chosen"])


if __name__ == "__main__":
    main()
