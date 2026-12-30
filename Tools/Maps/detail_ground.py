"""Keyless signed range reads of ESA WorldCover and USGS Landsat L2 thermal scenes."""
import requests,math,certifi,sys,struct,gzip,datetime as dt
import numpy as np
from regions import regions,out
from concurrent.futures import ThreadPoolExecutor
from scipy.ndimage import gaussian_filter,distance_transform_edt
service='https://planetarycomputer.microsoft.com/api/'
def query(path,**kw):
    r=requests.get(service+path,params=kw,timeout=50)
    r.raise_for_status()
    return r.json()
def ground(i):
    import rasterio
    from rasterio.warp import reproject,Resampling
    from rasterio.transform import from_bounds
    _,lat,lon,*_=regions[i]
    dy=4096/111319.49;dx=dy/math.cos(math.radians(lat))
    bb=(lon-dx,lat-dy,lon+dx,lat+dy)
    search=dict(bbox=','.join(f'{n:.6f}' for n in bb))
    def tile(asset,token,n):
        with rasterio.Env(GDAL_DISABLE_READDIR_ON_OPEN='EMPTY_DIR',CURL_CA_BUNDLE=certifi.where(),GDAL_HTTP_TIMEOUT='35',GDAL_HTTP_MAX_RETRY='1'):
            with rasterio.open(asset['href']+'?'+token) as src:
                data=np.zeros((n,n),np.uint16)
                reproject(source=rasterio.band(src,1),destination=data,dst_crs='EPSG:4326',dst_transform=from_bounds(*bb,n,n),
                          resampling=Resampling.nearest,dst_nodata=0)
                return data[::-1]
    token=query('sas/v1/token/ai4edataeuwest/esa-worldcover')['token']
    cover=np.zeros((512,512),np.uint8)
    for row in query('stac/v1/search',collections='esa-worldcover',**search)['features']:
        if '2021' not in row['id']:continue
        a=tile(row['assets']['map'],token,512)
        cover[a>0]=a[a>0]
    if (cover>0).mean()<.91:raise ValueError('Land cover gaps')
    now=dt.date.today()
    token=query('sas/v1/token/landsateuwest/landsat-c2')['token']
    items=query('stac/v1/search',collections='landsat-c2-l2',limit=100,datetime=f'{now.year-2}-01-01T00:00:00Z/..',**search)['features']
    options=[]
    for row in items:
        if 'lwir11' not in row['assets']:continue
        props=row['properties'];month=int(props['datetime'][5:7])
        if month not in range(4,11):continue
        options.append((props.get('eo:cloud_cover',100),row))
    for _,row in sorted(options,key=lambda x:x[0])[:7]:
        try:
            st=tile(row['assets']['lwir11'],token,256)
            qa=tile(row['assets']['qa_pixel'],token,256)
            temp=st*.00341802+149-273.15
            good=(st>0)&((qa&63)==0)&(temp>-6)&(temp<75)
            if good.mean()<.73:continue
            values=temp[tuple(distance_transform_edt(~good,return_indices=True,return_distances=False))]
            rel=gaussian_filter(values,1.15)-np.median(temp[good])
            heat=np.clip(128+rel*8,0,255).astype('u1')
            stamp=int(row['properties']['datetime'][:10].replace('-',''))
            print(i,stamp,'coverage',round(good.mean(),2),flush=True)
            return gzip.compress(b'ENV1'+struct.pack('<i',stamp)+cover.tobytes()+heat.tobytes(),3)
        except Exception as exc:print(i,type(exc).__name__,str(exc).split('?')[0][:85],flush=True)
    raise ValueError('No sufficiently clear thermal scene')
if __name__=='__main__':
    def run(i):
        try:(out/f'Climate{i}.bin').write_bytes(ground(i))
        except Exception as exc:print(i,type(exc).__name__,str(exc).split('?')[0][:130],flush=True)
    with ThreadPoolExecutor(3) as pool:list(pool.map(run,list(map(int,sys.argv[1:])) or regions))
