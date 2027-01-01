"""Seekable raw DEFLATE per façade. Keep the JSONL and the PSV1 index as QA evidence."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import zlib
from paris_index import HEADER, SITE


def pack(folder):
    out=folder/'package'
    out.mkdir(exist_ok=True)
    src=folder/'ParisStreetVision.jsonl'
    index=out/'ParisStreetVision.idx'
    data=out/'ParisStreetVision.bin'
    offset=0
    with src.open('rb') as rows, src.with_suffix('.idx').open('rb') as old, \
         data.open('wb') as stream,index.open('wb') as dst:
        magic,size,count=HEADER.unpack(old.read(HEADER.size))
        assert magic==b'PSV1' and size==src.stat().st_size
        dst.write(HEADER.pack(b'PSV2',0,count))
        for i in range(count):
            fields=list(SITE.unpack(old.read(SITE.size)))
            if fields[7]!=rows.tell():
                raise ValueError(i)
            address=old.read(fields[-1])
            line=rows.read(fields[8])
            z=zlib.compressobj(6,zlib.DEFLATED,-15)
            payload=struct.pack('<i',len(line))+z.compress(line)+z.flush()
            fields[7]=offset
            fields[8]=len(payload)
            stream.write(payload)
            dst.write(SITE.pack(*fields)+address)
            offset+=len(payload)
        if old.read(1) or rows.read(1):
            raise ValueError('Unexpected trailing rows')
        dst.seek(0)
        dst.write(HEADER.pack(b'PSV2',offset,count))
    print(count,'walls',size,'raw',offset,'packed',round(offset/size,3))
    check(folder)


def check(folder):
    out=folder/'package'
    index=out/'ParisStreetVision.idx'
    data=out/'ParisStreetVision.bin'
    src=folder/'ParisStreetVision.jsonl'
    with src.open('rb') as rows,index.open('rb') as idx,data.open('rb') as blob:
        magic,size,count=HEADER.unpack(idx.read(HEADER.size))
        assert magic==b'PSV2' and size==data.stat().st_size
        for i in range(count):
            rec=SITE.unpack(idx.read(SITE.size))
            idx.read(rec[-1])
            assert rec[7]==blob.tell()
            n,=struct.unpack('<i',blob.read(4))
            row=zlib.decompress(blob.read(rec[8]-4),-15)
            if len(row)!=n or row!=rows.readline():
                raise ValueError(i)
        if rows.read(1) or idx.read(1) or blob.read(1):
            raise ValueError('Trailing bytes')
    hashes={path.name:hashlib.file_digest(path.open('rb'),'sha256').hexdigest() for path in [data,index]}
    (folder/'packed.json').write_text(json.dumps(hashes,indent=2))


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('folder',type=Path)
    pack(p.parse_args().folder)
