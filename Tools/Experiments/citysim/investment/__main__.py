import argparse

from .runner import run


def main():
    parser = argparse.ArgumentParser(
        description="Validate and extend the €348M Paris plan"
    )
    for key, value in {
        "rounds": 8,
        "workers": 4,
        "seed": 108731,
        "repeats": 16,
    }.items():
        parser.add_argument("--" + key, type=int, default=value)
    state = run(**vars(parser.parse_args()))
    print(state["id"], state["chosen"])
    from .report import export

    print(export(ident=state["id"]))


if __name__ == "__main__":
    main()
