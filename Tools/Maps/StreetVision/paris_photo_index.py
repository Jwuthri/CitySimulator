"""Extract only Paris-aligned row groups from the weekly Panoramax GeoParquet.

No /api/search pagination. Respect https://api.panoramax.xyz/llms.txt.
"""

import io
import json
import struct
import time

import pyarrow as pa
import pyarrow.compute as pc
import pyarrow.parquet as pq
import requests
from draw import ROOT

DIR = ROOT / "Build/inputs/StreetVisionParis"
URL = "https://api.panoramax.xyz/data/geoparquet/panoramax.parquet"
UA = "Tidehaven/1.0 (OpenAI agent; https://help.openai.com/)"
MIN_X, MIN_Y = 2.218, 48.810
MAX_X, MAX_Y = 2.475, 48.906


def fetch(session, path, offset, nbytes, edition):
    if path.exists():
        if path.stat().st_size != nbytes:
            raise OSError(f"Invalid cache length: {path}")
        return
    start = time.monotonic()
    print(f"reading {path.name} ({nbytes / 1e6:.1f} MB)", flush=True)
    with session.get(
        URL,
        headers={"Range": f"bytes={offset}-{offset + nbytes - 1}", "If-Match": edition["etag"]},
        stream=True,
        timeout=(12, 75),
    ) as r:
        r.raise_for_status()
        if (
            r.status_code != 206
            or r.headers.get("Content-Range") != f"bytes {offset}-{offset + nbytes - 1}/{edition['size']}"
        ):
            raise OSError("Invalid byte range")
        part = path.with_suffix(".part")
        count = 0
        with part.open("wb") as stream:
            for data in r.iter_content(1024 * 256):
                stream.write(data)
                count += len(data)
        if count != nbytes:
            raise OSError("Truncated GeoParquet block")
        part.replace(path)
    print("cached", path.name, round(time.monotonic() - start, 2), "sec", flush=True)


def metadata(session):
    path = DIR / "edition.json"
    if not path.is_file():
        resp = session.head(URL, timeout=20)
        resp.raise_for_status()
        edition = {
            "url": URL,
            "timestamp": resp.headers["Last-Modified"],
            "size": int(resp.headers["Content-Length"]),
            "etag": resp.headers["ETag"],
        }
        path.write_text(json.dumps(edition, indent=2))
    edition = json.loads(path.read_text())
    tail = DIR / "footer.bin"
    if not tail.exists():
        tiny = DIR / "magic.bin"
        fetch(session, tiny, edition["size"] - 8, 8, edition)
        n, magic = struct.unpack("<I4s", tiny.read_bytes())
        if magic != b"PAR1":
            raise ValueError("Missing GeoParquet footer")
        fetch(session, tail, edition["size"] - n - 8, n + 8, edition)
    return edition, pq.ParquetFile(tail).metadata


def groups(meta):
    for i in range(meta.num_row_groups):
        group = meta.row_group(i)
        s, t = (group.column(meta.schema.names.index(k)).statistics for k in ("xmin", "ymin"))
        if s.min <= MAX_X and s.max >= MIN_X and t.min <= MAX_Y and t.max >= MIN_Y:
            start = group.column(0)
            last = group.column(group.num_columns - 1)
            offset = start.dictionary_page_offset or start.data_page_offset
            end = (last.dictionary_page_offset or last.data_page_offset) + last.total_compressed_size
            yield i, offset, end - offset


def download():
    DIR.mkdir(parents=True, exist_ok=True)
    session = requests.Session()
    session.headers.update({"User-Agent": UA, "Accept-Encoding": "identity"})
    edition, meta = metadata(session)
    for i, offset, nbytes in sorted(groups(meta), key=lambda a: abs(a[0] - 397)):
        fetch(session, DIR / f"block-{i}.bin", offset, nbytes, edition)


class ParquetBlock(io.BytesIO):
    """Present a cached row group at its original absolute file offsets."""

    def __init__(self, filename, offset):
        super().__init__(filename.read_bytes())
        self.offset = offset

    def tell(self):
        return super().tell() + self.offset

    def seek(self, offset, whence=0):
        return super().seek(offset - self.offset if not whence else offset, whence) + self.offset


def read_group(meta, i, offset, fov_deg=360):
    src = ParquetBlock(DIR / f"block-{i}.bin", offset)
    reader = pq.ParquetFile(src, metadata=meta)
    t = reader.read_row_group(
        i,
        columns=[
            "id",
            "bbox",
            "collection",
            "datetime",
            "license",
            "view:azimuth",
            "providers",
            "assets",
            "pers:interior_orientation.field_of_view",
            "panoramax:horizontal_pixel_density",
            "quality:horizontal_accuracy",
            "instance",
        ],
        use_threads=False,
    )
    x = pc.struct_field(t["bbox"], "xmin")
    y = pc.struct_field(t["bbox"], "ymin")
    fov = pc.struct_field(t["pers:interior_orientation"], "field_of_view")
    filt = pc.equal(t["license"], "etalab-2.0")
    for cond in [
        pc.equal(fov, fov_deg),
        pc.greater(x, MIN_X),
        pc.greater(y, MIN_Y),
        pc.less(x, MAX_X),
        pc.less(y, MAX_Y),
    ]:
        filt = pc.and_(filt, cond)
    return t.filter(filt)


HOST = "https://panoramax-storage-public-fast.s3.gra.perf.cloud.ovh.net/"


def collect(fov=360):
    """Only open-licensed panoramas with orientation, provenance and direct storage URLs."""
    meta = pq.ParquetFile(DIR / "footer.bin").metadata
    tables = []
    for i, ofs, nbytes in groups(meta):
        data = read_group(meta, i, ofs, fov)
        if not len(data):
            continue
        provider = pc.struct_field(pc.list_element(data["providers"], 0), "name")
        if fov == 95:
            data = data.filter(pc.equal(provider, "immergis"))
            provider = pc.struct_field(pc.list_element(data["providers"], 0), "name")
        direct = pc.struct_field(pc.list_element(data["assets"], 1), "href")
        data = data.filter(
            pc.and_(
                pc.starts_with(direct, HOST),
                pc.and_(
                    pc.is_valid(provider),
                    pc.and_(
                        pc.is_valid(data["view:azimuth"]),
                        pc.greater_equal(data["panoramax:horizontal_pixel_density"], 15),
                    ),
                ),
            )
        )
        if not len(data):
            continue
        assets = data["assets"]
        hd = pc.list_element(assets, 0)
        sd = pc.list_element(assets, 1)
        if not (
            pc.all(pc.equal(pc.struct_field(hd, "title"), "HD picture")).as_py()
            and pc.all(pc.equal(pc.struct_field(sd, "title"), "SD picture")).as_py()
        ):
            raise ValueError("Unexpected asset roles")
        t = pa.table(
            {
                "id": data["id"],
                "lon": pc.struct_field(data["bbox"], "xmin"),
                "lat": pc.struct_field(data["bbox"], "ymin"),
                "quality": data["quality:horizontal_accuracy"],
                "az": data["view:azimuth"],
                "collection": data["collection"],
                "date": data["datetime"],
                "url": pc.struct_field(sd, "href"),
                "hd": pc.struct_field(hd, "href"),
                "licence": data["license"],
                "author": pc.struct_field(pc.list_element(data["providers"], 0), "name"),
            }
        )
        print("group", i, "eligible pictures", len(t), flush=True)
        tables.append(t)
    all_data = pa.concat_tables(tables)
    if len(all_data) != pc.count_distinct(all_data["id"]).as_py():
        raise ValueError("duplicate picture id")
    for col in ["url", "hd"]:
        if not pc.all(pc.starts_with(all_data[col], HOST)).as_py():
            raise ValueError("Unexpected photo host")
    dest = DIR / ("cameras.parquet" if fov == 360 else "pinhole.parquet")
    tmp = dest.with_suffix(".part")
    pq.write_table(all_data, tmp, compression="zstd")
    tmp.replace(dest)
    print(
        "usable photos",
        len(all_data),
        "sequences",
        pc.count_distinct(all_data["collection"]).as_py(),
        "dates",
        pc.min_max(all_data["date"]).as_py(),
        flush=True,
    )


if __name__ == "__main__":
    download()
    collect()
    collect(95)
