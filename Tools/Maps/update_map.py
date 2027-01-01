"""Build one coherent monthly street, shoreline and satellite survey for spectator mode."""
import json
import os
import re
import shutil
from pathlib import Path

import requests


def survey(work,out,seed):
    import regions
    metadata=requests.get("https://tiles.openfreemap.org/planet",timeout=30)
    metadata.raise_for_status()
    url=metadata.json()["tiles"][0]
    if not re.fullmatch(r"https://tiles\.openfreemap\.org/planet/[\w.-]+/\{z\}/\{x\}/\{y\}\.pbf",url):
        raise ValueError("Unexpected map source")
    # All the tile readers use the same edition. Isolate relative input paths
    # inside this job so nothing is written to the installed game.
    home=Path.cwd()
    try:
        os.chdir(work)
        regions.out=out
        import paris_world as street
        import compile as central
        import paris_life
        terrain=street.cache/"terrain"
        terrain.mkdir(exist_ok=True)
        (terrain/"planet.json").write_bytes(metadata.content)
        shutil.copyfile(Path(__file__).with_name("paris_corridors.json"),street.cache/"corridors.json")
        # Keep bundled hub indices stable across changing street surveys.
        shared=out/"ParisRegion.bin"
        shared.symlink_to(seed/shared.name)
        street.fetch()
        if any(not (street.source/f"{x}-{y}.pbf").exists() for x,y in street.cells()):
            raise ValueError("Missing survey tile")
        regions.cache.mkdir(parents=True,exist_ok=True)
        for x,y in regions.config(5)[3]:
            regions.path(x,y).symlink_to((street.source/f"{x}-{y}.pbf").absolute())
        stats=central.convert(5)
        if stats["buildings"]<20000 or stats["roadLines"]<1000 or stats["tunnelLines"]<1:
            raise ValueError("Incomplete central survey")
        # live_seine initialises from the new 5.city on import.
        import live_seine
        live_seine.main()
        import suburbs  # Rasterises z7, z9 and z11 using terrain/planet.json
        street.build(background=True)
        paris_life.build()
        shared.unlink()
        (out/"5.png").unlink()
        return url.split("/")[-4]
    finally:
        os.chdir(home)
