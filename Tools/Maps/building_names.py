"""Export named buildings from the same Overture release and row groups as live_buildings.py."""
import json
from concurrent.futures import ThreadPoolExecutor

from live_buildings import parquet, root
from regions import config, mercator, out, regions


def labels(city):
    size, cx, cy, _ = config(city)
    files = {}
    result = set()
    for cached in sorted(root.glob(f'{city}-*.parquet')):
        _, item, group = cached.stem.split('-')
        if item not in files:
            files[item] = parquet(json.loads((root / f'{item}.json').read_text()))
        rows = files[item].read_row_group(int(group), columns=['bbox', 'names.primary'])
        for row in rows.filter(rows['names'].is_valid()).to_pylist():
            name = ' '.join((row['names']['primary'] or '').split())
            if not name:
                continue
            box = row['bbox']
            lon = (box['xmin'] + box['xmax']) / 2
            lat = (box['ymin'] + box['ymax']) / 2
            a, b = mercator(lat, lon)
            x, z = round(4088 + size * (a - cx)), round(4088 + size * (cy - b))
            if min(x, z) >= 0 and max(x, z) < 8176:
                result.add((x, z, name))
    if not result:
        raise ValueError(f'No names for {city}. Run live_buildings.py first.')
    print(regions[city][0], len(result), flush=True)
    return ''.join(f'{city}\t13\t{x}\t{z}\t{name}\n' for x, z, name in sorted(result))


if __name__ == '__main__':
    with ThreadPoolExecutor(3) as pool:
        data = ''.join(pool.map(labels, regions))
    (out / 'BuildingNames.tsv').write_text(data, encoding='utf-8')
