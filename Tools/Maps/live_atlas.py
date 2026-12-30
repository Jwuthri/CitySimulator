"""Build metre-scale canopy and neighbourhood grids independently of Unity."""
from regions import config, regions, out, cache
from concurrent.futures import ThreadPoolExecutor
import requests, certifi, math, io, struct, sys
import numpy as np
import rasterio
from rasterio.windows import from_bounds
from rasterio.enums import Resampling
from PIL import Image
from scipy.ndimage import maximum_filter, gaussian_filter

work=cache/'LiveAtlas'
work.mkdir(exist_ok=True, parents=True)
POP='https://jrc-ghsl.s3.amazonaws.com/ghs-pop/r2023a/4326/3asec/2025/GHS_POP_E2025_GLOBE_R2023A_4326_3ss_V1_0.tif'
CHM='https://dataforgood-fb-data.s3.amazonaws.com/forests/v2/global/dinov3_global_chm_v2_ml3/chm/'
LIGHT='https://gibs.earthdata.nasa.gov/wmts/epsg3857/best/VIIRS_CityLights_2012/default/GoogleMapsCompatible_Level8/8/'
def raster(url, bounds, shape):
    with rasterio.Env(GDAL_DISABLE_READDIR_ON_OPEN='EMPTY_DIR',CURL_CA_BUNDLE=certifi.where(),GDAL_HTTP_TIMEOUT='45',GDAL_HTTP_MAX_RETRY='2',GDAL_HTTP_MULTIRANGE='SERIAL'):
        with rasterio.open(url) as d:
            w=from_bounds(*bounds,transform=d.transform)
            return d.read(1,window=w,out_shape=shape,resampling=Resampling.bilinear,out_dtype='float32',masked=True).filled(0)[::-1]
def layers(i):
    name,lat,lon,*_=regions[i]
    size,cx,cy,_=config(i)
    # Zoom 10 Web Mercator quadkeys. Arrays start at southwest.
    u,v=cx/16,cy/16
    m=size*16
    def limits(c,n=2048):
        return c+(np.arange(n)+.5-n/2)*(8192/n/m)
    east,north=limits(u),limits(-v)
    ch=np.zeros((2048,2048),np.float32)
    for a in np.unique(east.astype(int)):
        for b in np.unique((-north).astype(int)):
            x=np.where(east.astype(int)==a)[0]
            y=np.where((-north).astype(int)==b)[0]
            key=''.join(str((a>>k&1)+2*(b>>k&1)) for k in range(9,-1,-1))
            scale=40075016.6856/1024
            bounds=((east[x[0]]-512-2/m)*scale,(north[y[0]]+512-2/m)*scale,
                    (east[x[-1]]-512+2/m)*scale,(north[y[-1]]+512+2/m)*scale)
            ch[np.ix_(y,x)]=raster(CHM+key+'.tif',bounds,(len(y),len(x)))
    print(name,'canopy',ch.max(),(ch>3).sum(),flush=True)
    delta=4096/111319.49
    dx=delta/math.cos(math.radians(lat))
    pop=raster(POP,(lon-dx,lat-delta,lon+dx,lat+delta),(128,128))
    # People per km² from inhabitants per 3 arcsecond source cell.
    pop=gaussian_filter(np.maximum(pop,0),.9)*1e6/((111319.49/1200)**2*math.cos(math.radians(lat)))
    lights=np.zeros_like(pop)
    px=limits(u,128)*64
    py=-limits(-v,128)*64
    for a in np.unique((px//256).astype(int)):
        for b in np.unique((py//256).astype(int)):
            r=requests.get(f'{LIGHT}{b}/{a}.jpg',timeout=30)
            r.raise_for_status()
            img=np.asarray(Image.open(io.BytesIO(r.content)).convert('L'))
            x=np.where(px//256==a)[0]
            y=np.where(py//256==b)[0]
            lights[np.ix_(y,x)]=img[np.ix_(py[y].astype(int)%256,px[x].astype(int)%256)]
    if not lights.max() or not pop.max():raise ValueError(name)
    np.savez_compressed(work/f'atlas{i}',ch=ch,pop=pop,lights=gaussian_filter(lights,2))
def write(i):
    src=work/f'atlas{i}.npz'
    if not src.exists():layers(i)
    with np.load(src) as f:ch,pop,lights=f['ch'],f['pop'],f['lights']
    rng=np.random.default_rng(i)
    rank=ch+rng.random(ch.shape)*.85
    y,x=np.where((rank==maximum_filter(rank,3)) & (ch>=3.0) & (ch<60))
    heights=np.clip(ch[y,x]*1.18,3,28)
    print(i,len(x),'trees',int(pop.max()),'people/km²',lights.min(),lights.max(),flush=True)
    with (out/f'Live{i}.bin').open('wb') as f:
        f.write(b'ATL1')
        f.write(np.clip(pop/3,0,65535).astype('<u2').tobytes())
        low,high=np.percentile(lights,[5,95])
        if high<=low:raise ValueError('Flat night image')
        f.write(np.clip((lights-low)*255/(high-low),0,255).astype('u1').tobytes())
        f.write(struct.pack('<i',len(x)))
        f.write(np.stack((x*4+2,y*4+2,heights*10),axis=1).astype('<u2').tobytes())
if __name__=='__main__':
    with ThreadPoolExecutor(3) as pool:
        list(pool.map(write,list(map(int,sys.argv[1:])) or regions))
