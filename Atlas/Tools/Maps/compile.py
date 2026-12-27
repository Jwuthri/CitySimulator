"""Convert licensed OpenFreeMap vector extracts to offline Tidehaven map databases.
Run from the project root after regions.py. Each database is ODbL 1.0.
"""
from regions import *
from concurrent.futures import ProcessPoolExecutor
from PIL import Image,ImageDraw
import mapbox_vector_tile as vector
from mapbox_vector_tile.Mapbox import vector_tile_pb2 as pb
from scipy import ndimage
import mapbox_earcut as earcut
import numpy as np
import shapely as shp
import struct,sys,io,collections,random,os
roads=dict(motorway=12.8,trunk=11.7,primary=10.3,secondary=8.8,tertiary=7.6,minor=6.1,service=3.9,living_street=4.5,residential=5.6,unclassified=5.6)
def layer_features(filename):
    p=pb.tile();p.ParseFromString(filename.read_bytes())
    for i in range(len(p.layers)-1,-1,-1):
        if p.layers[i].name not in ('transportation','water','landcover','building','transportation_name'): del p.layers[i]
    return vector.decode(p.SerializeToString())
def shapes(g,allowed):
    if g.geom_type==allowed:
        if not g.is_empty:yield g
    elif hasattr(g,'geoms'):
        for sub in g.geoms:yield from shapes(sub,allowed)
def selection_groups(bodies,outlines,seams):
    # Source features can be multipolygons batched by height, so sharing a
    # feature ID, wall or lot does not establish that two homes belong together.
    # Join wings covered by one hidden 3D outline and matching clipped edges.
    parent=list(range(len(bodies)))
    def root(i):
        while parent[i]!=i:
            parent[i]=parent[parent[i]]
            i=parent[i]
        return i
    containers={}
    if outlines:
        index=shp.STRtree(outlines)
        areas=shp.area(outlines)
        for i,j in index.query(bodies,predicate='covered_by').T:
            if i not in containers or areas[j]<areas[containers[i]]:containers[i]=j
        first={}
        for i,j in containers.items():
            parent[i]=first.setdefault(j,i)
    for matches in seams.values():
        if len(matches)==2:
            a,b=matches
            parent[root(b)]=root(a)
    building=collections.defaultdict(list)
    for i in range(len(parent)):
        building[root(i)].append(i)
    return [group for group in building.values() if len(group)>1]

def record_seams(seams,i,corners,height,base,bounds):
    x0,z0,x1,z1=bounds
    for j,(x,z) in enumerate(corners):
        u,v=corners[j-1]
        if (x==u and x in (x0,x1)) or (z==v and z in (z0,z1)):
            a,b=sorted(((round(x,3),round(z,3)),(round(u,3),round(v,3))))
            if a!=b:seams[(a,b,height,base)].append(i)

def dry_parks(features,water):
    # A landcover polygon can include an ornamental basin or part of a river.
    # Reserve a narrow stone margin for the smoothed four-metre shoreline.
    index=shp.STRtree(water)
    for rec in features:
        typ,k,h,base,width,points,starts,faces=rec
        if typ!=3:
            yield rec
            continue
        rings=[points[i:j] for i,j in zip(starts,starts[1:]+[len(points)])]
        lawn=shp.Polygon(rings[0],rings[1:])
        nearby=index.query(lawn,predicate='dwithin',distance=4)
        if not len(nearby):
            yield rec
            continue
        banks=shp.union_all([water[i] for i in nearby]).buffer(4,quad_segs=2)
        for piece in shapes(lawn.difference(banks),'Polygon'):
            if piece.area<12:continue
            poly=piece.simplify(.28)
            outlines=[list(r.coords)[:-1] for r in (poly.exterior,*poly.interiors)]
            ends=np.cumsum([len(r) for r in outlines],dtype=np.uint32)
            vertices=[pt for ring in outlines for pt in ring]
            if len(vertices)>65535:raise ValueError('park exceeds mesh index range')
            triangles=earcut.triangulate_float64(np.asarray(vertices),ends)
            if len(triangles):
                yield [typ,k,h,base,width,vertices,[0]+list(ends[:-1]),triangles]

def convert(key):
    t0=time.time()
    name,lat,lon,flat,flon,angle,tilt,dist=regions[key]
    size,x0,y0,tiles=config(key)
    ground=Image.new("L",(2048,2048));flood=ImageDraw.Draw(ground)
    cover=Image.new("L",(512,512));grass=ImageDraw.Draw(cover)
    mask=Image.new("L",(1024,1024));block=ImageDraw.Draw(mask)
    addresses={};streets={};buildings=[];features=[];widths={};count=collections.Counter()
    focusx,focusz=mercator(flat,flon)
    fx=4088+(focusx-x0)*size;fz=4088+(y0-focusz)*size
    water=[];bodies=[];outlines=[];seams=collections.defaultdict(list)
    def ix(x,z):return max(0,min(int((x+8)//16),511))+512*max(0,min(int((z+8)//16),511))
    def putroad(k,u,v,w):
        if k not in streets or widths[k]<w:streets[k]=(u,v);widths[k]=w
    def route(points,width,label=''):
        for a,b in zip(points,points[1:]):
            dx=b[0]-a[0];dz=b[1]-a[1];n=1+int(math.hypot(dx,dz)/3.5)
            prev=ix(*a)
            for j in range(n+1):
                u=a[0]+dx*j/n;v=a[1]+dz*j/n;k=ix(u,v)
                if label:addresses[k]=label
                else:
                    if abs(k-prev) in (511,513):putroad(prev//512*512+k%512,u,v,width)
                    putroad(k,u,v,width)
                prev=k
    for a,b in tiles:
        layers=layer_features(path(a,b))
        ox=4088+(a-x0)*size;oz=4088+(y0-b-1)*size
        left=max(-8,ox);bottom=max(-8,oz);right=min(8184,ox+size);top=min(8184,oz+size)
        if left>=right or bottom>=top:continue
        bounds=shp.box(left,bottom,right,top)
        for layer,record in layers.items():
            scale=size/record['extent']
            def local(coords):return [(ox+u*scale,oz+v*scale) for u,v in coords]
            for item in record['features']:
                p=item['properties'];g=item['geometry'];c=p.get('class')
                coords=g['coordinates'];shape=g['type']
                if layer.startswith('transportation'):
                    if shape not in ('LineString','MultiLineString') or p.get('brunnel')=='tunnel' or p.get('indoor'):continue
                    label=''
                    if layer=='transportation_name':
                        label=p.get('name:en') or p.get('name:latin') or p.get('name_int') or p.get('name') or p.get('ref')
                        if not label or c not in roads:continue
                        label=str(label)
                    if c in roads:kind=2;w=roads[c] * (.74 if p.get('oneway') and c!='service' else 1)
                    elif c in ('rail','transit') and p.get('subclass')!='subway':kind=4;w=2.4
                    elif c=='path' and p.get('subclass') in ('pedestrian','footway','cycleway'):kind=5;w=2.4
                    else:continue
                    for seq in ([coords] if shape=='LineString' else coords):
                        if len(seq)<2:continue
                        line=shp.LineString(local(seq))
                        for part in shapes(shp.clip_by_rect(line,left,bottom,right,top),'LineString'):
                            if part.length<1:continue
                            v=list(part.simplify(.53).coords)
                            if label:route(v,0,label);continue
                            if kind==2 and c!='service':route(v,w)
                            if kind==5 and part.length<9:continue
                            for j in range(0,len(v)-1,65):
                                pts=v[j:j+66];k=ix(*pts[len(pts)//2])
                                direction=int(p.get('oneway',0) or 0) if kind==2 else 0
                                features.append([kind,k,.14 if p.get('brunnel')=='bridge' else 0,direction,w,pts,[],[]])
                                count[kind]+=1
                    continue
                if shape not in ('Polygon','MultiPolygon'):continue
                if layer=='building':
                    hidden_outline=p.get('hide_3d')
                    typ=1
                elif layer=='water':
                    if c=='swimming_pool' or p.get('brunnel')=='tunnel':continue
                    typ=6
                elif layer=='landcover' and c in ('grass','wood'):typ=3
                else:continue
                for rings in ([coords] if shape=='Polygon' else coords):
                    if not rings or len(rings[0])<4:continue
                    shell=local(rings[0])
                    poly=shp.Polygon(shell,[local(r) for r in rings[1:] if len(r)>=4])
                    if not poly.is_valid:poly=shp.make_valid(poly)
                    rect=poly.bounds
                    if rect[0]<left or rect[1]<bottom or rect[2]>right or rect[3]>top:
                        poly=shp.intersection(poly,bounds)
                    for body in shapes(poly,'Polygon'):
                        if typ==1 and hidden_outline:
                            outlines.append(body)
                            continue
                        if body.area<(12 if typ==1 else 45):continue
                        poly=body.simplify(.32 if typ==1 else .65)
                        if poly.is_empty:continue
                        corners=list(poly.exterior.coords)[:-1]
                        def draw(dest,res):
                            dest.polygon([((u+8)/res,(v+8)/res) for u,v in corners],fill=1)
                            for hole in poly.interiors:
                                dest.polygon([((u+8)/res,(v+8)/res) for u,v in hole.coords],fill=0)
                        if typ==6:draw(flood,4);water.append(poly);continue
                        if typ==3:draw(grass,16)
                        else:draw(block,8)
                        localrings=[corners]+[list(r.coords)[:-1] for r in poly.interiors]
                        points=[pt for ring in localrings for pt in ring]
                        ends=np.cumsum([len(r) for r in localrings],dtype=np.uint32)
                        faces=earcut.triangulate_float64(np.asarray(points),ends)
                        if not len(faces) or len(points)>65535:continue
                        pt=poly.representative_point();k=ix(pt.x,pt.y)
                        h=float(p.get('render_height',0) or 0);base=max(0,float(p.get('render_min_height',0) or 0))
                        data=[typ,k,max(h,base+1) if typ==1 else 0,base,0,points,[0]+list(ends[:-1]),faces]
                        if typ==1:
                            buildings.append(data)
                            record_seams(seams,len(bodies),corners,h,base,(left,bottom,right,top))
                            bodies.append(body)
                        else:features.append(data)
                        count[typ]+=1
    wet=np.array(ground,dtype=bool)
    field=ndimage.distance_transform_edt(~wet)-ndimage.distance_transform_edt(wet)
    shore=np.clip(np.rint(128+field*4),0,255).astype('u1')
    land=(wet[2::4,2::4].flatten()*1).astype('u1')
    kinds=np.zeros(512**2,dtype='u1');height=np.zeros_like(kinds,dtype='f4')
    hidden=np.array(mask).reshape(512,2,512,2).sum(axis=(1,3)).flatten()>0
    for k in streets:kinds[k]=1
    frees=(land==0)&(kinds==0)&hidden
    _,indices=ndimage.distance_transform_edt(~frees.reshape(512,512),return_indices=True)
    owners=(indices[0]*512+indices[1]).flatten().astype('<i4')
    for rec in buildings:
        k=rec[1];owner=int(owners[k]);rec[1]=owner
        height[owner]=max(height[owner],rec[2])
        if rec[2]<=1:rec[2]=float(5+((owner*7)%5))
    occupied=np.unique([v[1] for v in buildings])
    randomizer=np.random.default_rng(211+key);randomizer.shuffle(occupied)
    # Preserve each feature, but pool imported households and workplaces by lot.
    for j,k in enumerate(occupied):
        kinds[k]=2 if j%20<14 else 3 if j%20<19 else 4
    levels=np.zeros_like(kinds);levels[kinds!=0]=1
    design=np.zeros_like(kinds);design[occupied]=1
    people=np.zeros_like(kinds)
    homes=(kinds==2);population=min(115000,max(31000,int(homes.sum()*2.7)))
    per=min(4.,population/homes.sum())
    people[homes]=np.clip(randomizer.uniform(per-.55,per+1.55,homes.sum()).astype(int),1,4)
    # A small number of sites house civic services. Addresses & uses are simulated.
    for i,k in enumerate(occupied[::67]):
        kinds[k]=[9,8,5,8,5,9][i%6];design[k]=2;people[k]=0
    kinds[(kinds==0)&(np.asarray(cover).flatten()>0)&(land==0)&(np.arange(len(kinds))%27==0)]=5
    levels[kinds!=0]=1
    roadxy=np.zeros((512*512,2),dtype='<f4')
    for k in streets:roadxy[k]=streets[k]
    # Reserving each covered cell prevents new construction from clipping existing frontages.
    owners[~hidden]=-1
    names={k:s for k,s in addresses.items() if k in streets}
    subset=list(names.items());rng=random.Random(975+key)
    preview=np.zeros((512**2,3),dtype='u1');preview[:]=[117,149,130]
    preview[hidden]=[182,188,160];preview[kinds==5]=[95,137,91];preview[land==1]=[38,93,125];preview[kinds==1]=[246,232,192]
    Image.fromarray(preview.reshape(512,512,3)[::-1]).save(out/f'{key}.png')
    # Keep the procedural building and street seeds stable when lawns split.
    feature_seeds=[rng.randrange(1,2**30) for _ in features]
    building_seeds=[rng.randrange(1,2**30) for _ in buildings]
    revised=list(dry_parks(features,water))
    original_seeds={id(rec):seed for rec,seed in zip(features,feature_seeds)}
    seeds=[original_seeds.get(id(rec)) or rng.randrange(1,2**30) for rec in revised]+building_seeds
    features=revised
    file=out/f'{key}.city'
    with file.open('wb') as f:
        def w(fmt,*values):f.write(struct.pack('<'+fmt,*values))
        w('4siff5f','THA1'.encode(),key,lat,lon,fx,fz,angle,tilt,dist)
        for arr in (shore,land,kinds,levels,design,people,owners,roadxy):f.write(arr.tobytes())
        w('i',len(subset))
        for k,v in subset:
            value=v.encode('utf8')[:180];w('iB',k,len(value));f.write(value)
        w('i',len(features)+len(buildings))
        for (typ,k,h,base,width,points,rings,faces),seed in zip(features+buildings,seeds):
            w('Bii3fHHi',typ,k,seed,h,base,width,len(points),len(rings),len(faces))
            f.write(np.asarray(points,dtype='<f4').tobytes())
            if rings:f.write(np.asarray(rings,dtype='<u2').tobytes())
            if len(faces):f.write(faces.astype('<u2').tobytes())
        groups=selection_groups(bodies,outlines,seams)
        w('4sI',b'BLD1',len(groups))
        for group in groups:
            w('I',len(group))
            f.write(np.asarray(group,dtype='<u4').tobytes())
    stats=dict(name=name,buildingGroups=len(groups),city=key,buildings=len(buildings),roadLines=count[2],railLines=count[4],parks=sum(f[0]==3 for f in features),footpaths=count[5],occupiedLots=len(occupied),roadLots=len(streets),roadLabels=len(set(names.values())),residents=int(people.sum()),bytes=file.stat().st_size,center=[lat,lon],maxHeight=float(height.max()))
    print(stats,round(time.time()-t0,1),flush=True);return stats
if __name__=='__main__':
    with ProcessPoolExecutor(max_workers=4) as pool:
        rows=list(pool.map(convert,[int(i) for i in sys.argv[1:]] or [9,10,11,5,6,7,8]))
    (out/'regions.json').write_text(json.dumps({'source':json.loads((cache/'planet.json').read_text())['tiles'][0],'license':'ODbL 1.0','regions':rows},indent=2))
