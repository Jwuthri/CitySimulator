"""Read only the metadata and intersecting columns of Overture building tiles."""
from regions import cache, out, regions
import json,math,sys
import overture_catalog
from concurrent.futures import ThreadPoolExecutor
import pyarrow.parquet as pq
import pyarrow.fs as fs
import numpy as np
edition="2026-12-16.0"
root=cache/'LiveAtlas'/edition
root.mkdir(parents=True,exist_ok=True)
def index():
    # Preserve the pinned STAC edition for offline rebuilds when complete.
    old=root/'collection.json'
    if old.exists():
        items=[root/link['href'].split('/')[-1] for link in json.loads(old.read_bytes())['links']
               if link['rel']=='item']
        if items and all(p.is_file() for p in items):
            return [json.loads(p.read_bytes()) for p in items]
    cached=root/'s3-index.json'
    if cached.exists():
        return json.loads(cached.read_bytes())
    items=overture_catalog.partitions('buildings',edition)
    # building_names.py also reads the per-partition JSON by numeric ID.
    for item in items:
        file=root/(item['id']+'.json')
        if not file.exists():
            tmp=file.with_suffix('.part')
            tmp.write_text(json.dumps(item))
            tmp.replace(file)
    temp=cached.with_suffix('.part')
    temp.write_text(json.dumps(items))
    temp.replace(cached)
    return items

def intersects(bb,a,b,x,y):
    return bb[0]<x and bb[1]<y and bb[2]>a and bb[3]>b
def box(i):
    _,a,b,*_=regions[i]
    d=.037/math.cos(math.radians(a))
    return b-d,a-.037,b+d,a+.037
def parquet(row):
    return pq.ParquetFile(row['assets']['aws']['href'].replace('https://overturemaps-us-west-2.s3.us-west-2.amazonaws.com/','overturemaps-us-west-2/'),filesystem=fs.S3FileSystem(anonymous=True,region='us-west-2',request_timeout=60))
def download(i):
    bounds=box(i)
    cols=['bbox','height','num_floors','subtype','class','facade_color','facade_material','roof_shape','roof_material','roof_color','roof_height']
    for r in files:
        if not intersects(r['bbox'],*bounds):continue
        p=parquet(r)
        parts=[]
        for k in range(p.num_row_groups):
            g=p.metadata.row_group(k)
            bb=[getattr(g.column(p.schema.names.index(c)).statistics,'min' if c.endswith('min') else 'max') for c in ['xmin','ymin','xmax','ymax']]
            if not intersects(bb,*bounds):continue
            parts.append(k)
        print(i,r['id'],len(parts),flush=True)
        def fetch(k):
            dest=root/f"{i}-{r['id']}-{k}.parquet"
            if dest.exists():return
            table=p.read_row_group(k,columns=cols)
            bb=table['bbox'].combine_chunks()
            a,b,x,y=bounds
            mask=(bb.field('xmin').to_numpy()<x)&(bb.field('xmax').to_numpy()>a)&(bb.field('ymin').to_numpy()<y)&(bb.field('ymax').to_numpy()>b)
            pq.write_table(table.filter(mask),dest)
        with ThreadPoolExecutor(3) as pool:list(pool.map(fetch,parts))
if __name__=='__main__':
    files=index()
    with ThreadPoolExecutor(2) as pool:list(pool.map(download,regions))
def write(i):
    import struct,re
    _,lat,lon,*_=regions[i]
    def merc(a):return math.asinh(math.tan(math.radians(a)))
    r=6378137*math.cos(math.radians(lat))
    def color(v):
        if v and re.fullmatch('#?[a-fA-F0-9]{6}',v):return int(v[-6:],16)
        return 0
    data=bytearray()
    for file in sorted(root.glob(f'{i}-*.parquet')):
        for q in pq.read_table(file).to_pylist():
            b=q['bbox']
            x1,x2=[4088+r*math.radians(b[k]-lon) for k in ('xmin','xmax')]
            z1,z2=[4088+r*(merc(b[k])-merc(lat)) for k in ('ymin','ymax')]
            if min(x2-x1,z2-z1)<3 or max(x2-x1,z2-z1)>400:continue
            roof={'flat':1,'gabled':2,'hipped':2,'pyramidal':2,'mansard':3,'gambrel':3}.get(q['roof_shape'],0)
            style={'brick':3,'glass':8,'steel':9,'metal':9,'wood':2,'stone':1,'plaster':6,'concrete':5}.get(q['facade_material'],0)
            rc=color(q['roof_color']) or {'tiles':0xae5c42,'slate':0x53565f,'metal':0x7f8b94,'grass':0x578451}.get(q['roof_material'],0)
            wc=color(q['facade_color'])
            height=q['height'] or 0
            levels=q['num_floors'] or 0
            if not 2<height<950:height=0
            if not 0<levels<225:levels=0
            if not any([height,levels,wc,rc,style,roof]):continue
            data.extend(struct.pack('<fffffBBBII',(x1+x2)/2,(z1+z2)/2,x2-x1,z2-z1,height,levels,roof,style,wc,rc))
    print(i,len(data)//31)
    (out/f'Facades{i}.bin').write_bytes(b'FAC1'+data)
if __name__=='__main__':
    for i in regions:write(i)
