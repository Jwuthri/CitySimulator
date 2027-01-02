"""Find horizontal runs of high-contrast glyphs without guessing a transcription."""
import numpy as np,cv2
from hybrid_replay import H,T,J,read,save

def lines(strip):
    l=cv2.cvtColor(strip,cv2.COLOR_BGR2GRAY)
    results=[]
    for light in (True,False):
        a=l if light else 255-l
        signal=cv2.morphologyEx(a,cv2.MORPH_TOPHAT,np.ones((17,17),'uint8'))
        for level in [22,48,85]:
            _,_,stats,_=cv2.connectedComponentsWithStats(np.uint8(signal>level))
            comp=np.array([(x,y,w,h) for x,y,w,h,area in stats if 11<=h<=52 and
                           1<=w<=2*h and area>=h*1.4 and area/(w*h)>.10 and y>7 and y+h<352])
            if len(comp)<4: continue
            for x,y,w,h in comp:
                same=comp[(np.abs(comp[:,1]+comp[:,3]*.5-y-h*.5)<.31*h)&
                          (abs(comp[:,3]-h)<.39*h)]
                same=same[np.argsort(same[:,0])]
                for word in np.split(same,np.where(np.diff(same[:,0])-same[:-1,2]>h*1.85)[0]+1):
                    if len(word)<4 or not np.any(word[:,0]==x): continue
                    left=int(word[:,0].min());right=int((word[:,0]+word[:,2]).max())
                    cy=int(np.median(word[:,1]+word[:,3]*.5))
                    height=int(np.median(word[:,3]))
                    if right-left<2.2*height or cy>330: continue
                    band=a[cy-height//2:cy+height//2,left:right]
                    delta=float(np.percentile(band,95)-np.percentile(band,26))
                    if delta<23:continue
                    area=signal[cy-height//2:cy+height//2,left:right]
                    if (area>level).mean()>.57:continue
                    score=min(20,len(word))*(height**.65)*(min(delta,125)**.55)
                    results.append((score,left,right,cy,height,light,len(word)))
    return results

def signs(s):
    strip=cv2.imread(str(T/(s['key']+'-strip.png')))
    linesFound=lines(strip)
    shops=[o for o in s['wall']['openings'] if o['kind'] in ('display','shutter')]
    taken=[]
    for o in shops:
        l=450+o['left']*s['width']*150
        r=450+o['right']*s['width']*150
        width=r-l
        choices=[]
        for score,left,right,y,h,positive,n in linesFound:
            overlap=(min(right,r)-max(left,l))/(right-left)
            dx=abs((left+right-l-r)/2)/width
            if y<72 or h<17 or n<5 or (not positive and dx>.27) or overlap<.65 or dx>.46 or right-left>width*.98:continue
            if any(a<(left+right)/2<b for a,b in taken):continue
            choices.append((score*(1-dx)*overlap,left,right,y,h,positive,n))
        if not choices:
            yield None,{}
            continue
        score,left,right,y,h,positive,n=max(choices)
        # Extend a partial word only through columns with the same
        # polarity and cap height. Reject unresolved fragments across jambs.
        mid=strip[y-h//2:y+h//2]
        lum=cv2.cvtColor(mid,cv2.COLOR_BGR2GRAY).astype('f')
        if not positive:lum=255-lum
        baseline=np.percentile(lum[:,left:right],26)
        ink=np.percentile(lum[:,left:right],95)-baseline
        mark=(lum>baseline+.42*ink).mean(0)
        active=(mark>.12)&(mark<.98)
        def extend(start,step):
            edge=start
            for t in range(start+step,0 if step<0 else len(mark)-1,step):
                if abs(t-edge)>h*2.55:break
                if active[t]:edge=t
                if abs(t-start)>width*.65:break
            return edge
        a,b=extend(left,-1),extend(right,1)
        if a>=l-width*.17 and left-a<=(h if positive else width*.25):left=a
        if b<=r+width*.17 and right<b and right-left>6*h and b-right<(right-left)*1.65 and (right-left)>7*h:right=b
        if left<l-width*.18 or right>r+width*.18 or right-left>width*1.17:
            yield None,{}
            continue
        # Keep runs with adequate margins and plausible glyph density.
        # A dark shop panel may have a projecting illuminated letter beside it.
        margin=max(4,int(.44*h))
        near_edge=min(left-l,r-right)<.07*width
        if (not .18*width<right-left<1.1*width
            or (n<7 and right-left<width*.45) or (n<9 and b>right+2*h)
            or (right-left)>n*h*4.2
            or n<.45*len((o.get('inscription') or '').replace(' ',''))
            or abs((left+right-l-r)/2)>width*.36
            or (near_edge and (a<left-h or b>right+h))
            or (active[left-margin:left-2].mean()>.5 or active[right+3:right+1+margin].mean()>.5)):
            yield None,{}
            continue
        taken.append((left,right))
        # Keep lettering aspect and spacing on an enamel board with padded edges.
        extent=round(h*.89)
        region=strip[max(0,y-extent):y+extent,max(0,left-h//2):right+h//2]
        bg=np.median(region,axis=(0,1))
        coeff=min(1.7,1+65/(np.std(region)+58))
        enhanced=bg+(region-bg)*coeff
        enhanced+=.54*(enhanced-cv2.GaussianBlur(enhanced,(0,0),1.15))
        # Fade seams and surrounding trim into a continuous painted fascia.
        offset=np.arange(len(region))[:,None,None]-len(region)*.5
        enhanced=bg+(enhanced-bg)*np.clip((.88*h-abs(offset))/(.27*h),0,1)
        scale=min(474/region.shape[1],47/region.shape[0])
        w,hh=round(region.shape[1]*scale),round(region.shape[0]*scale)
        board=np.empty((54,492,3),np.float32)
        board[:]=bg
        board[(54-hh)//2:(54-hh)//2+hh,(492-w)//2:(492-w)//2+w]=cv2.resize(enhanced,(w,hh),interpolation=cv2.INTER_CUBIC)
        b,g,r=map(int,bg)
        yield np.uint8(np.clip(board,0,255)),dict(bounds=[left,right,y,h],components=n,paint=(r<<16)+(g<<8)+b)

if __name__=='__main__':
    meta=[]
    for s in read(H/'sites.json'):
        for i,(board,info) in enumerate(signs(s)):
            if board is not None:
                k=s['key']+'-'+str(i)
                cv2.imwrite(str(T/(k+'.png')),board)
                meta.append(dict(key=k,**info))
    save(J/'signs.json',meta)
    print(len(meta))
