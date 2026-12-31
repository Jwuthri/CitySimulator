import math, json, time, requests
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
# region anchor, opening focus and viewpoint. Local X east, local Z north.
regions={
5:("Paris",48.8590,2.3260,48.85835,2.29449, 25,36,600),
6:("San Francisco",37.7849,-122.4116,37.7946,-122.3964,-40,36,1060),
7:("New York",40.747,-73.986,40.74845,-73.98564,35,34,1380),
8:("London",51.5102,-0.1076,51.50073,-0.12462,110,33,680),
9:("Tokyo",35.6811,139.7561,35.68135,139.7659, -42,34,1040),
10:("Barcelona",41.3939,2.1648,41.40358,2.17436,35,36,700),
11:("Dubai",25.198,55.273,25.1972,55.2744,-41,31,1790),
12:("Amsterdam",52.3728,4.8936,52.3731,4.8925,22,36,820)}
cache=Path("Build/inputs")
out=Path("Assets/StreamingAssets/Regions")
N=512
def mercator(lat,lon):
    return (lon/360+.5)*16384,(.5-math.asinh(math.tan(math.radians(lat)))/(2*math.pi))*16384
def config(key):
    name,lat,lon,*_=regions[key]
    size=40075016.6856*math.cos(math.radians(lat))/16384
    x,z=mercator(lat,lon)
    span=4108/size
    tiles=[(a,b) for a in range(int(x-span),int(x+span)+1) for b in range(int(z-span),int(z+span)+1)]
    return size,x,z,tiles
def path(a,b):return cache/f'{a}_{b}.pbf'
if __name__=='__main__':
    cache.mkdir(exist_ok=True,parents=True);out.mkdir(exist_ok=True,parents=True)
    metadata=cache/'planet.json'
    if not metadata.exists():
        r=requests.get("https://tiles.openfreemap.org/planet",timeout=30);r.raise_for_status();metadata.write_bytes(r.content)
    url=json.loads(metadata.read_text())['tiles'][0]
    print(url,flush=True)
    def fetch(tile):
        a,b=tile;p=path(a,b)
        if p.exists():return
        for i in range(4):
            try:
                r=requests.get(url.format(z=14,x=a,y=b),timeout=35,headers={'User-Agent':'Tidehaven city map importer / local offline extracts'})
                r.raise_for_status(); p.write_bytes(r.content);return
            except Exception as e:
                if i==3:raise
                time.sleep(1+i)
    with ThreadPoolExecutor(max_workers=4) as pool:
        for key in (9,10,11,5,6,7,8):
            tiles=config(key)[-1]
            list(pool.map(fetch,tiles))
            print(key,regions[key][0],len(tiles), sum(path(*t).stat().st_size for t in tiles),flush=True)
