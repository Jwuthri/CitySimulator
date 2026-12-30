"""Street-facing places. Read selected columns from intersecting Overture row groups only."""
import json,requests,math,sys,re
from concurrent.futures import ThreadPoolExecutor
from regions import cache,out,regions
from street_almanac import encode,packed
from city_profiles import project
from street_sources import inside
def get(url):
    r=requests.get(url,timeout=30);r.raise_for_status();return r.json()
def catalog():
    host='https://stac.overturemaps.org/'
    edition=max(x['href'].split('/')[-2] for x in get(host+'catalog.json')['links'] if x['rel']=='child' and re.fullmatch(r'[0-9.-]+',x['href'].split('/')[-2]))
    collection=get(host+edition+'/places/place/collection.json')
    with ThreadPoolExecutor(4) as pool:
        return list(pool.map(get,[l['href'] for l in collection['links'] if l['rel']=='item']))
def place_rows(i,items):
    import pyarrow.parquet as pq
    import pyarrow.fs as fs
    _,lat,lon,*_=regions[i]
    dx=.037/math.cos(math.radians(lat))
    def hit(a,b,x,y):return a<lon+dx and x>lon-dx and b<lat+.037 and y>lat-.037
    store=fs.S3FileSystem(anonymous=True,region='us-west-2',request_timeout=60)
    seen=set()
    for item in items:
        if not hit(*item['bbox']):continue
        src=item['assets']['aws']['href'].replace('https://overturemaps-us-west-2.s3.us-west-2.amazonaws.com/','overturemaps-us-west-2/')
        p=pq.ParquetFile(src,filesystem=store)
        groups=[]
        for j in range(p.num_row_groups):
            g=p.metadata.row_group(j)
            if hit(*[getattr(g.column(p.schema.names.index(k)).statistics,'min' if k.endswith('min') else 'max') for k in ['xmin','ymin','xmax','ymax']]):groups.append(j)
        def rows(j):
            table=p.read_row_group(j,columns=['bbox','names.primary','basic_category','confidence','operating_status'])
            bb=table['bbox'].combine_chunks()
            a=bb.field('xmin').to_numpy()
            b=bb.field('ymin').to_numpy()
            return table.filter((abs(a-lon)<dx)&(abs(b-lat)<.037)).to_pylist()
        for group in map(rows,groups):
            for r in group:
                if r.get('operating_status') in ('permanently_closed','temporarily_closed') or (r.get('confidence') or 0)<.62:continue
                typ=(r.get('basic_category') or '').lower()
                name=(r.get('names') or {}).get('primary')
                if not name:continue
                kind=next((j for j,v in enumerate(['cafe|coffee|bakery|tea_shop','restaurant|pizza|bistro|food|bar$|pub$','pharmacy|drugstore','clothing|boutique|shop|store|supermarket|grocery|florist|salon|barber','bank|hotel|cinema|theater|bookshop'],1) if re.search(v,typ)),0)
                if not kind:continue
                x,z=project(i,r['bbox']['ymin'],r['bbox']['xmin'])
                key=(int(x/6),int(z/6),name.casefold())
                if key in seen or not inside((x,z)):continue
                seen.add(key)
                yield encode(41,(x,z),a=kind,b=round(r['confidence']*100),name=name[:42])
def generate(i,items=None):
    rows=list(place_rows(i,items or catalog()))
    print('shops',i,len(rows),flush=True)
    if len(rows)<60:raise ValueError('Too few public places')
    return packed(rows)
if __name__=='__main__':
    items=catalog()
    def job(i):
        try:(out/f'Fronts{i}.bin').write_bytes(generate(i,items))
        except Exception:
            import traceback;traceback.print_exc()
    with ThreadPoolExecutor(2) as pool:list(pool.map(job,list(map(int,sys.argv[1:])) or regions))
