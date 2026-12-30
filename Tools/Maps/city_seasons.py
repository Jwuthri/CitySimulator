"""Sample rendered GIBS products on the same grid as LiveAtlas."""
import io,re,requests,datetime as dt,struct
import numpy as np
from scipy.ndimage import gaussian_filter,distance_transform_edt
from scipy.spatial import cKDTree
from PIL import Image
from concurrent.futures import ThreadPoolExecutor
from regions import config,regions,out,cache

def sample(i):
    raw=requests.get('https://gibs.earthdata.nasa.gov/colormaps/v1.0/MODIS_NDVI.xml',timeout=20)
    raw.raise_for_status()
    palette={tuple(map(int,rgb.split(','))):float(v) for rgb,v in re.findall(r'rgb="([0-9,]+)" transparent="false" value="\[([0-9.]+),',raw.text)}
    colors=cKDTree(list(palette))
    scale=np.array(list(palette.values()))
    size,cx,cy,_=config(i)
    axis=(np.arange(128)-63.5)*64/size
    px=((cx+axis)*4).astype(int);py=((cy-axis)*4).astype(int)
    def image(date,veg):
        layer='VIIRS_NOAA20_'+('NDVI_8Day' if veg else 'GapFilled_BRDF_Corrected_DayNightBand_Radiance')
        field=np.full((128,128),np.nan)
        for a in np.unique(px//256):
            for b in np.unique(py//256):
                url=f'https://gibs.earthdata.nasa.gov/wmts/epsg3857/best/{layer}/default/{date}/GoogleMapsCompatible_Level8/8/{b}/{a}.png'
                r=requests.get(url,timeout=25)
                if not r.ok:continue
                im=np.array(Image.open(io.BytesIO(r.content)).convert('RGBA'))
                x=np.where(px//256==a)[0];y=np.where(py//256==b)[0]
                p=im[np.ix_(py[y]%256,px[x]%256)]
                vals=scale[colors.query(p[:,:,:3])[1]] if veg else p[:,:,0]/255.
                field[np.ix_(y,x)]=np.where(p[:,:,3]>0,vals,np.nan)
        return field
    today=dt.date.today()
    def mosaic(k):
        choices=[]
        for j in range(4):
            if k<0:date=today-dt.timedelta(days=7+j*10)
            else:
                d=dt.date(today.year,1+3*k,15)
                if (today-d).days<29:d=d.replace(year=d.year-1)
                date=d-dt.timedelta(days=(d.timetuple().tm_yday-1)%8)+dt.timedelta(days=(0,8,-8,16)[j])
            a=image(date,k>=0)
            if np.isfinite(a).sum()>90:choices.append(a)
            if len(choices)>=2 and np.isfinite(np.fmax.reduce(choices)).mean()>.7:break
        if not choices:raise ValueError(f'No VIIRS data {i} {k}')
        import warnings
        with warnings.catch_warnings():
            warnings.simplefilter('ignore',RuntimeWarning)
            a=np.nanmedian(choices,axis=0)
        a=a[tuple(distance_transform_edt(np.isnan(a),return_distances=False,return_indices=True))]
        a=gaussian_filter(a,2.2)
        if k<0:
            lo,hi=np.percentile(a,[4,97])
            a=.27*a+.72*np.clip((a-lo)/max(.036,hi-lo),0,1)
        return np.clip(a*255,0,255).astype('u1')
    with ThreadPoolExecutor(3) as pool:months=list(pool.map(mosaic,range(-1,4)))
    print('VIIRS',i,[(round(x.mean()),x.max().item()) for x in months],flush=True)
    return b'SAT1'+b''.join(x.tobytes() for x in months)
if __name__=='__main__':
    import sys,traceback
    for i in list(map(int,sys.argv[1:])) or regions:
        try:(out/f'Season{i}.bin').write_bytes(sample(i))
        except Exception:traceback.print_exc()
