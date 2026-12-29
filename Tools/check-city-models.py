"""Check supplied contracts, runtime mesh and texture banks, and the latest garden flight."""
from collections import Counter
import csv
from pathlib import Path
import struct
from zipfile import ZipFile

root = Path(__file__).resolve().parents[1]
source = root / 'citystate-metropolis-full-package/citystate-models-zips'
bank = root / 'Assets/StreamingAssets/CityKits'
log = (root / 'Build/Fusion-Master/garden.log').read_text()
assert 'Garden finished' in log and 'Garden failed' not in log and 'Exception:' not in log

contracts = {}
archives = sorted(source.glob('*.zip'))
assert len(archives) == 5
for number, archive in enumerate(archives, 1):
    with ZipFile(archive) as bundle:
        for name in bundle.namelist():
            if name.endswith('/contract.json'):
                key = name.split('/', 1)[1].rsplit('/', 1)[0]
                assert key not in contracts, key
                contracts[key] = number


def string(stream):
    # BinaryWriter uses a 7-bit encoded length for UTF-8 strings.
    size = 0
    for shift in range(0, 35, 7):
        b = stream.read(1)[0]
        size |= (b & 127) << shift
        if b < 128:
            return stream.read(size).decode()
    raise ValueError("Invalid string length")


def bank_bytes(size, layers):
    return layers * sum(max(4, size >> i) ** 2 for i in range(size.bit_length()))


slots = {}
with (bank / 'meshes.bin').open('rb') as stream:
    magic, count, layers, size = struct.unpack('<4i', stream.read(16))
    assert magic == 0x43495431 and count == len(contracts) == 121
    for _ in range(count):
        key = string(stream)
        layer, number = struct.unpack('<ii', stream.read(8))
        assert key not in slots and 0 <= layer < layers and number > 0
        for _ in range(number):
            part = string(stream)
            vertices, indices = struct.unpack('<ii', stream.read(8))
            assert vertices > 0 and indices > 0 and indices % 3 == 0, (key, part)
            stream.seek(32 * vertices + 4 * indices, 1)
        slots[key] = number
    assert stream.tell() == (bank / 'meshes.bin').stat().st_size
assert slots.keys() == contracts.keys()
assert (bank / 'paint.bin').stat().st_size == bank_bytes(size, layers)

anchors = Counter()
with (bank / 'fittings.bin').open('rb') as stream:
    assert struct.unpack('<3i', stream.read(12)) == (0x46495431, layers, 512)
    while key := string(stream):
        slot = string(stream)
        number, = struct.unpack('<i', stream.read(4))
        assert key in slots and 0 < number <= 512
        for _ in range(number):
            kind = string(stream)
            stream.seek(20, 1)
        anchors[key] += number
    assert stream.tell() + bank_bytes(512, layers) == (bank / 'fittings.bin').stat().st_size
assert f'Loaded {sum(anchors.values())} building fittings and {layers} surface layers' in log

rows = []
for key, number in sorted(contracts.items()):
    category, name = key.split('/', 1)
    if category == 'vehicle':
        record, use = 'Garden passed fleet ' + name, 'Fleet renderer, both distances'
    elif category == 'building':
        record, use = 'Garden assembly ' + name, 'Building selector and assembly, both distances'
    else:
        record, use = 'Garden passed ' + key, 'Park designer catalogue'
    assert record in log.splitlines(), key
    rows.append((key, number, slots[key], anchors[key], use))
with (root / 'docs/model-coverage.csv').open('w', newline='', encoding='utf-8-sig') as stream:
    writer = csv.writer(stream, lineterminator='\n')
    writer.writerow(('Model', 'Archive', 'Mesh slots including detail variants', 'Attachment points', 'Player check'))
    writer.writerows(rows)
print(f'{count} sets verified, {sum(slots.values())} mesh slots, {sum(anchors.values())} attachments, {layers} texture layers')
