"""Find Overture partitions from their published S3 prefix and GeoParquet footers.

The root STAC index can advertise a release whose child collections are gone.
Use the public, anonymous bucket instead. Never mix editions or guess coverage.
"""
import json
import math
import re
from concurrent.futures import ThreadPoolExecutor
from xml.etree import ElementTree

import requests

BUCKET = 'overturemaps-us-west-2'
BASE = f'https://{BUCKET}.s3.us-west-2.amazonaws.com/'
EDITION = re.compile(r'\d{4}-\d{2}-\d{2}\.\d+')
THEMES = {'places': 'place', 'buildings': 'building'}


def listing(prefix, directories=False):
    params = {'list-type': '2', 'prefix': prefix}
    if directories:
        params['delimiter'] = '/'
    path = '{*}CommonPrefixes/{*}Prefix' if directories else '{*}Contents/{*}Key'
    while True:
        response = requests.get(BASE, params=params, timeout=30)
        response.raise_for_status()
        root = ElementTree.fromstring(response.content)
        for node in root.findall(path):
            if not node.text or not node.text.startswith(prefix):
                raise ValueError('Unexpected Overture prefix')
            yield node.text
        if root.findtext('{*}IsTruncated') == 'false':
            return
        token = root.findtext('{*}NextContinuationToken')
        if not token or params.get('continuation-token') == token:
            raise ValueError('Incomplete Overture listing')
        params['continuation-token'] = token


def latest():
    editions = [p.split('/')[1] for p in listing('release/', True)
                if EDITION.fullmatch(p.split('/')[1])]
    if not editions:
        raise ValueError('No published Overture releases')
    return max(editions, key=lambda v: (v.split('.')[0], int(v.split('.')[1])))


def partitions(theme, edition):
    import pyarrow.fs as fs
    import pyarrow.parquet as pq
    if not EDITION.fullmatch(edition):
        raise ValueError('Invalid Overture edition')
    prefix = f'release/{edition}/theme={theme}/type={THEMES[theme]}/'
    paths = [k for k in listing(prefix) if k.endswith('.parquet')]
    if not paths:
        raise ValueError(f'Missing Overture {theme} release {edition}')
    store = fs.S3FileSystem(anonymous=True, region='us-west-2', request_timeout=60)

    def describe(key):
        part = re.fullmatch(r'part-(\d+)-[\w.-]+\.parquet', key[len(prefix):])
        if not part:
            raise ValueError('Unexpected Overture partition name')
        footer = pq.read_metadata(BUCKET+'/'+key, filesystem=store)
        metadata = json.loads(footer.metadata[b'geo'])
        bbox = metadata['columns'][metadata['primary_column']]['bbox']
        if (len(bbox) != 4 or not all(math.isfinite(n) for n in bbox)
                or not -180 <= bbox[0] < bbox[2] <= 180
                or not -90 <= bbox[1] < bbox[3] <= 90):
            raise ValueError('Invalid Overture partition bounds')
        return dict(id=part[1], bbox=bbox, assets={'aws': {'href': BASE+key}})

    with ThreadPoolExecutor(4) as pool:
        items = list(pool.map(describe, paths))
    if len(set(item['id'] for item in items)) != len(items):
        raise ValueError('Duplicate Overture partition ID')
    print('Overture', edition, theme, len(items), 'partitions', flush=True)
    return items
