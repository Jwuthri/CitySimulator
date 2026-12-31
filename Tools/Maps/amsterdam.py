"""Add Amsterdam without overwriting previously compiled maps or counts."""
import json
import time
from concurrent.futures import ThreadPoolExecutor
import requests
import mapbox_vector_tile as vector
from mapbox_vector_tile.Mapbox import vector_tile_pb2 as pb
import regions
from regions import out
from compile import convert

def landmarks():
    # Activity anchors use the local map projection and the same place kinds
    # as world_streets. This map ships without a bike-share network.
    size,x,y,tiles=regions.config(12)
    categories={'railway':0,'station':0,'bus':1,'ferry_terminal':1,'subway':0,'shop':2,
                'restaurant':3,'cafe':3,'bar':3,'office':4,'college':4,'attraction':5,
                'museum':5,'theatre':5,'art_gallery':5,'hospital':6,'park':7}
    places={}
    for a,b in sorted(tiles):
        raw=pb.tile()
        raw.ParseFromString(regions.path(a,b).read_bytes())
        for n in reversed(range(len(raw.layers))):
            if raw.layers[n].name!='poi':del raw.layers[n]
        data=vector.decode(raw.SerializeToString()).get('poi')
        if not data:continue
        extent=data['extent']
        for f in data['features']:
            p=f['properties']
            kind=categories.get(p.get('class'))
            name=p.get('name_en') or p.get('name:latin') or p.get('name')
            if not name or kind is None or f['geometry']['type']!='Point':continue
            u,v=f['geometry']['coordinates']
            px=round(4088+size*(a+u/extent-x),1)
            pz=round(4088+size*(y-b-1+v/extent),1)
            if min(px,pz)>=0 and max(px,pz)<8176:
                places[name,round(px),round(pz)]=dict(name=name[:65],kind=kind,x=px,z=pz)
    if not places:raise ValueError('No mapped places')
    (out/'Places12.json').write_text(json.dumps(dict(places=list(places.values())),ensure_ascii=False,separators=(',',':')))
    print(len(places),'places')

def main():
    path=out/'regions.json'
    metadata=json.loads(path.read_text())
    source=metadata['source']
    regions.cache=regions.cache/'Amsterdam'
    regions.cache.mkdir(exist_ok=True,parents=True)
    def fetch(pair):
        x,y=pair
        dest=regions.path(x,y)
        if dest.is_file() and dest.stat().st_size>0:return
        for i in range(4):
            try:
                r=requests.get(source.format(z=14,x=x,y=y),timeout=35,
                    headers={'User-Agent':'Tidehaven city map importer / Amsterdam extract'})
                r.raise_for_status()
                if not r.content:raise ValueError("empty tile")
                dest.write_bytes(r.content)
                return
            except (requests.RequestException,ValueError):
                if i==3:raise
                time.sleep(i+1)
    with ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(fetch,regions.config(12)[3]))
    landmarks()
    result=convert(12)
    metadata['regions']=[r for r in metadata['regions'] if r['city']!=12]+[result]
    path.write_text(json.dumps(metadata,indent=2))

if __name__=='__main__':main()
