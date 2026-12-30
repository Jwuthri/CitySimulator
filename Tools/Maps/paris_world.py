"""Build the offline Paris street extension. Run from repository root."""
from regions import config, out, Path, json, requests, time, ThreadPoolExecutor
import struct, sys, math
cache=Path('Build/ParisImport')
source=cache/'world'
source.mkdir(parents=True,exist_ok=True)
step,cx,cy,_=config(5)
def tile(x,z):
    return math.floor(cx+(x-4088)/step),math.floor(cy-(z-4088)/step)
def hubs(include_hall=False):
    with (out/'ParisRegion.bin').open('rb') as db:
        _,count,_,_=struct.unpack('<4I',db.read(16))
        for _ in range(count):
            x,z,n,hall=struct.unpack('<iiHB',db.read(11))
            point=(x,z,db.read(n).decode())
            yield (*point,bool(hall)) if include_hall else point
def cells():
    a,b=tile(4088,4088)
    grid={(i,j) for i in range(a-11,a+12) for j in range(b-11,b+12)}
    stations={tile(x,z) for x,z,_ in hubs()}
    corridor={tuple(p) for p in json.loads((cache/"corridors.json").read_text())}
    return sorted(grid|stations|corridor,key=lambda p:(p not in grid,math.hypot(p[0]-a,p[1]-b)))
def fetch():
    url=json.loads((cache/'terrain/planet.json').read_text())['tiles'][0]
    def download(pair):
        i,j=pair
        f=source/f'{i}-{j}.pbf'
        if f.exists():return
        for k in range(4):
            try:
                r=requests.get(url.format(z=14,x=i,y=j),timeout=25,headers={'User-Agent':'Tidehaven local offline map importer'})
                r.raise_for_status();f.write_bytes(r.content);return
            except requests.RequestException:
                time.sleep(k+1)
        print('unavailable',i,j,flush=True)
    batch=cells()
    print('Tiles',len(batch),flush=True)
    with ThreadPoolExecutor(5) as pool:
        for i,_ in enumerate(pool.map(download,batch)):
            if i%100==0:print(i,flush=True)
if __name__=='__main__' and 'fetch' in sys.argv:fetch()

# Same origin and height conventions as the 5.city survey. Each feature
# has one owner chunk. Clip tile buffers and remove the central survey.
def convert(pair):
    import shapely as shp, numpy as np, mapbox_vector_tile as vt, mapbox_earcut as ear
    from mapbox_vector_tile.Mapbox import vector_tile_pb2 as pb
    from collections import defaultdict
    i,j=pair
    dst=source/f'{i}-{j}.sections'
    if dst.exists():return
    p=pb.tile()
    raw=source/f'{i}-{j}.pbf'
    if not raw.exists():return
    p.ParseFromString(raw.read_bytes())
    for k in reversed(range(len(p.layers))):
        if p.layers[k].name not in ('transportation','building','water','landcover'):del p.layers[k]
    data=vt.decode(p.SerializeToString())
    x=4088+(i-cx)*step;z=4088+(cy-j-1)*step
    top=z+step;right=x+step
    core=shp.box(-8,-8,8184,8184)
    clip=shp.box(x,z,right,top).difference(core)
    cells=defaultdict(bytearray)
    roads=dict(motorway=12.8,trunk=11.7,primary=10.3,secondary=8.8,tertiary=7.6,minor=6.1,service=3.9,living_street=4.5,residential=5.6,unclassified=5.6)
    def parts(g,t):
        if g.is_empty:return
        if g.geom_type==t:yield g
        elif hasattr(g,'geoms'):
            for part in g.geoms:yield from parts(part,t)
    def emit(kind,points,rings=(),faces=(),height=0,base=0):
        if len(points)<2 or len(points)>65535:return
        a,b=points[0]
        u,v=math.floor(a/512),math.floor(b/512)
        buf=cells[u,v]
        buf.extend(struct.pack('<BHHHHI',kind,min(65535,round(height*10)),round(base*10),len(points),len(rings),len(faces)))
        buf.extend(np.rint((np.asarray(points)-[u*512,v*512])*16).astype('<i2').tobytes())
        if rings:
            buf.extend(np.asarray(rings,dtype='<u2').tobytes())
            buf.extend(faces.astype('<u2').tobytes())
    if not clip.is_empty:
        for layer,rec in data.items():
            ratio=step/rec['extent']
            def local(seq):return [(x+a*ratio,z+b*ratio) for a,b in seq]
            for item in rec['features']:
                p=item['properties'];g=item['geometry'];c=p.get('class');t=g['type']
                if p.get('brunnel')=='tunnel' or p.get('indoor') or p.get('hide_3d'):continue
                multi=g['coordinates'] if t.startswith('Multi') else [g['coordinates']]
                if layer=='transportation':
                    if not t.endswith('LineString'):continue
                    if c in roads:kind=2;w=roads[c]*(.74 if p.get('oneway') else 1)
                    elif c in ('rail','transit') and p.get('subclass')!='subway':kind=4;w=2.4
                    elif c=='path' and p.get('subclass') in ('pedestrian','cycleway','footway'):kind=5;w=2.4
                    else:continue
                    for seq in multi:
                        if len(seq)<2:continue
                        for line in parts(shp.LineString(local(seq)).intersection(clip),'LineString'):
                            if line.length<(9 if kind==5 else .3):continue
                            pts=list(line.simplify(.45).coords)
                            for k in range(0,len(pts)-1,18):emit(kind,pts[k:k+19],height=w)
                elif t.endswith('Polygon'):
                    if layer=='building':kind=1
                    elif layer=='water' and c!='swimming_pool':kind=6
                    elif layer=='landcover' and c in ('wood','grass'):kind=3
                    else:continue
                    for rings in multi:
                        if not rings or len(rings[0])<4:continue
                        poly=shp.Polygon(local(rings[0]),[local(r) for r in rings[1:] if len(r)>3])
                        if not poly.is_valid:poly=shp.make_valid(poly)
                        if not clip.contains(poly):poly=poly.intersection(clip)
                        for body in parts(poly,'Polygon'):
                            if body.area<(12 if kind==1 else 32):continue
                            body=body.simplify(.38 if kind==1 else .9)
                            rows=[list(r.coords)[:-1] for r in [body.exterior,*body.interiors]]
                            pts=[q for row in rows for q in row]
                            if len(pts)<3:continue
                            ends=np.cumsum([len(row) for row in rows],dtype=np.uint32)
                            faces=ear.triangulate_float64(np.asarray(pts),ends)
                            h=float(p.get('render_height') or 0);base=max(0,float(p.get('render_min_height') or 0))
                            if len(faces):emit(kind,pts,[0]+list(ends[:-1]),faces,max(h,base+1) if h>1 else 7,base)
    with dst.open('wb') as f:
        for (u,v),buf in cells.items():f.write(struct.pack('<iiI',u,v,len(buf)));f.write(buf)

def build(background=False):
    from concurrent.futures import ProcessPoolExecutor
    from collections import defaultdict
    files=cells()
    with (ThreadPoolExecutor(3) if background else ProcessPoolExecutor(6)) as pool:
        for k,_ in enumerate(pool.map(convert,files)):
            if k%100==0:print('compiled',k,flush=True)
    blocks=defaultdict(bytearray)
    for i,j in files:
        with (source/f'{i}-{j}.sections').open('rb') as f:
            while header:=f.read(12):
                a,b,n=struct.unpack('<iiI',header)
                blocks[a,b].extend(f.read(n))
    with (out/'ParisWorld.bin').open('wb') as f:
        f.write(struct.pack('<II',0x57504d31,len(blocks)))
        for (a,b),buf in blocks.items():f.write(struct.pack('<iiI',a,b,len(buf)))
        for buf in blocks.values():f.write(buf)
        print(len(blocks),'chunks',f.tell(),'bytes')
if __name__=='__main__' and 'build' in sys.argv:build()
