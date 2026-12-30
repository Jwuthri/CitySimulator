"""Compile the three Seine itineraries against the actual 4 m Paris shoreline."""
from pathlib import Path
import json
import math
import struct

import numpy as np
from scipy.ndimage import gaussian_filter1d, map_coordinates, label, convolve1d
from shapely import STRtree
from shapely.geometry import LineString, Point

from live_transit import world
from regions import out

REGION = out if out.is_absolute() else Path(__file__).resolve().parents[2] / out
# Station entrances published on https://www.batobus.com/fr/parcours
STATIONS = [(2.2932566,48.8599183),(2.31376,48.86312),(2.32241,48.862041),
            (2.33542,48.85771),(2.35,48.85181),(2.36431,48.84452),
            (2.35548,48.85418),(2.3315098669726,48.860550426525),(2.31456,48.86423)]
# Signed shore distance stored in 5.city. Match RealRegion.Shore's pixel centres.
water = 128-np.memmap(REGION/"5.city",np.uint8,"r",36,(2048,2048)).astype(float)
# Match the two filtering passes in RegionalBanks.cs, including the subpixel bias.
for axis in (0,1):
    water=convolve1d(water,np.array([1,4,6,4,1])/16,axis=axis,mode='nearest')
water-=63/256
components,_=label(water>0)
river=components==np.bincount(components.ravel())[1:].argmax()+1


def depth(pts):
    return map_coordinates(water, ((pts[:,::-1]+6)/4).T,order=1)


def bridge_decks():
    # Match the THA1 reader in RealRegion.cs. Bank-side entrances can sit on
    # bridges. Leave the complete hull clear of roads, rails and footbridges
    # while moored, including separate pavement meshes alongside a road.
    decks=[]
    with (REGION/"5.city").open("rb") as f:
        assert f.read(4)==b"THA1"
        f.seek(36+2048*2048+512*512*17)
        def count():
            return struct.unpack("<i",f.read(4))[0]
        for _ in range(count()):
            f.seek(f.read(5)[-1],1)
        header=struct.Struct("<Bii3fHHi")
        for _ in range(count()):
            typ,_,_,height,_,width,n,rings,faces=header.unpack(f.read(header.size))
            if typ in (2,4,5) and height>0 and n>=2:
                pts=np.frombuffer(f.read(n*8),dtype="<f4").reshape(-1,2)
                decks.append(LineString(pts).buffer(width*.5+1.5))
            else:
                f.seek(n*8,1)
            f.seek((rings+faces)*2,1)
    if not decks:
        raise ValueError("Missing Paris bridge geometry")
    return STRtree(decks)


bridges=bridge_decks()


def gap(p):
    point=Point(p)
    return bridges.geometries[bridges.nearest(point)].distance(point)


def lane(a,b,north,offset,berths=()):
    # At each section use the appropriate bank. The opening between the two
    # islands is not an invitation to cut across to the other channel.
    x = np.arange(min(a,b),max(a,b)+1,4)
    z = []
    for u in x:
        rows = np.flatnonzero(river[:,round((u+6)/4)])
        rows = rows[(rows>630)&(rows<1200)]
        lo,hi = rows.min()*4-6,rows.max()*4-6
        split = np.split(rows,np.flatnonzero(np.diff(rows)>1)+1)
        if 5060<=u<=6600:
            bank = max((s for s in split if len(s)>2),key=lambda s:s[-1] if north else -s[0])
            lo,hi = bank[0]*4-6,bank[-1]*4-6
            if north and 5940<u<6110:lo=hi-82
            if not north and 6010<u<6130:hi=lo+45
            if north and u>=6580:lo=hi-61
        if north and 6600<u<6700:
            hi=3260-(u-6600)*3.8
            lo=hi-82
        if not north and 6600<u<6700:hi=lo+110
        if north and 4890<u<5060:lo=hi-116
        if not north and 4890<u<5060:hi=lo+74
        margin=min(19,(hi-lo)*.5)
        target=np.clip((lo+hi)/2+offset,lo+margin,hi-margin)
        for pier,side in berths:
            delta=abs(u-pier)
            if delta<185:
                berth=hi-12 if side>0 else lo+18
                target+=(berth-target)*(.5+.5*math.cos(delta/185*math.pi))
        z.append(target)
    result=np.stack((x,gaussian_filter1d(np.array(z),4)),axis=1)
    return result if b>a else result[::-1]


def compile_path(parts,berths,beam,length):
    # Smooth the hairpins and keep the rounded profile in the water.
    rough=LineString(np.vstack(parts))
    path=np.array([rough.interpolate(t).coords[0] for t in np.arange(0,rough.length,2)])
    smoothed=gaussian_filter1d(path,10,axis=0,mode="wrap")
    smoothed=np.vstack((smoothed,smoothed[0]))
    route=LineString(smoothed).simplify(.42)
    points=np.array(route.coords).round(1)
    route=LineString(points)
    # Stop offsets follow the appropriate half of the loop. The published
    # coordinates are street entrances, so project them onto the near-bank lane.
    print(" launch",points[0].astype(int),"bridge distance",round(gap(points[0]),1))
    if gap(points[0])<length*.5+8:
        raise ValueError("Launch berth obscured by bridge")
    calls=[0.]
    at=np.r_[0,np.linalg.norm(np.diff(points,axis=0),axis=1).cumsum()]

    def positions(t):
        return np.array([np.interp(np.mod(t,route.length),at,p) for p in points.T]).T

    for k,p in enumerate(berths):
        d=np.linalg.norm(points-p,axis=1)
        d[(at<calls[-1]+180)|((at>route.length*.55) if k<5 else (at<route.length*.48))]=np.inf
        for j in d.argsort():
            if gap(points[j])>=length*.5+8:
                break
        if not d[j]<125 or gap(points[j])<length*.5+8:
            raise ValueError("No clear berth near pier "+str(k+1))
        calls.append(float(at[j]))
        print(" pier",k+1,"quay",points[j].astype(int),"entrance distance",round(d[j]),
              "bridge distance",round(gap(points[j]),1))
    calls.append(route.length)
    # Check the outline of the largest representative hull on each course
    # at 2 m intervals, including its overhang through each turn.
    t=np.arange(0,route.length,2)
    f=positions(t+length*.38)-positions(t-length*.38)
    f/=np.linalg.norm(f,axis=1)[:,None]
    right=np.column_stack((f[:,1],-f[:,0]))
    clearance=np.minimum.reduce([depth(positions(t)+f*along*length+right*side*beam*.5)
                  for along in (-.5,-.25,0,.25,.5) for side in (-1,1)])
    print(round(route.length),"m",len(points),"points, minimum shore clearance",round(min(clearance),2),
          "at",positions(t)[clearance.argmin()].astype(int),"dry samples",sum(clearance<0))
    if min(clearance)<0:
        print(positions(t)[clearance<0][::20].astype(int).tolist()[:20])
        raise ValueError("Hull intersects land")
    result=dict(xz=points.ravel().tolist(),calls=np.round(calls,2).tolist())
    if len(berths):
        # Batobus always calls on the starboard side. Find the actual bank
        # along that normal so the ramp meets the quay even in a bend.
        result["quay"]=[]
        for m in calls[:-1]:
            f=positions(m+9.5)-positions(m-9.5)
            side=np.array([f[1],-f[0]])/np.linalg.norm(f)
            lengths=np.arange(0,65,.25)
            shore=np.flatnonzero(depth(positions(m)+side*lengths[:,None])<=0)
            if not len(shore) or lengths[shore[0]]<10:
                raise ValueError("Invalid Batobus pier access")
            result["quay"].append(float(lengths[shore[0]]))
    return result


def main():
    entrances=world(STATIONS)
    # Batobus runs east along the left bank, rounds the Jardin des Plantes
    # and returns past Hôtel de Ville on the right bank.
    shuttle=compile_path([
        lane(1690,6566,False,-19,[(x,-1) for x,z in entrances[:5]]),
        [(6660,2882),(6810,2700),(6930,2563),(6980,2528),(7013,2535),
         (7017,2570),(6962,2647),(6840,2794),(6720,2900),(6660,2988),(6630,3108)],
        lane(6626,1510,True,23,[(x,1) for x,z in entrances[6:]]),
        [(1450,4055),(1400,3989),(1395,3970),(1432,3964),(1489,4035),(1594,4158)],
        lane(1642,1690,False,-19,[(1690,-1)])[:-1]],entrances[1:],7.8,25)
    # Sightseeing boats turn beyond Île Saint-Louis. The upstream leg
    # passes Hôtel de Ville and the return uses the Notre-Dame side.
    cruises=[]
    for launch,side,shift in [(2550,1,0),(1800,-1,9)]:
        docks=[(launch,side)]
        cruises.append(compile_path([
            lane(launch,6626,True,-12+shift,docks),
            [(6648,3052),(6696,2968),(6757,2848),(6726,2801),(6673,2860),(6638,2903)],
            lane(6602,1510,False,9+shift),
            [(1444,4052),(1386,3977),(1376,3959),(1411,3917),(1466,3976),(1529,4066)],
            lane(1562,launch,True,-12+shift,docks)[:-1]],[],11,49))
    (REGION/"ParisSeine.json").write_text(json.dumps(dict(routes=[shuttle]+cruises),separators=(',',':'))+'\n')


if __name__=="__main__":
    main()
