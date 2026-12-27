"""Offline building uses. All spatial joins use the same projection as compile.py."""
from collections import Counter,defaultdict
import math
import numpy as np
import shapely as shp
from regions import config,path,regions,mercator
import mapbox_vector_tile as vector
from mapbox_vector_tile.Mapbox import vector_tile_pb2 as pb

# Same game population budgets as the original seven maps. Preserve enough
# home slots for the resident roster when loading an existing city.
POPULATION={5:111019,6:69672,7:73555,8:88489,9:108927,10:94095,11:41499}

# (Kind, Catalog design, optional finer use for the inspector and architecture)
HOUSE=(2,1,0); FLAT=(2,2,0); MIXED=(2,2,16)
RETAIL=(3,1,0); OFFICE=(3,2,0); HOTEL=(3,3,0)
WORKSHOP=(4,1,0); WAREHOUSE=(4,2,0); FACTORY=(4,3,0)
PRIMARY=(8,1,0); SCHOOL=(8,2,0); COLLEGE=(8,3,0)
CLINIC=(9,1,0); HOSPITAL=(9,2,0)
STATION=(3,2,1); WORSHIP=(3,2,2); MUSEUM=(3,2,3); LIBRARY=(8,2,4)
CIVIC=(3,2,5); SPORTS=(3,2,6); THEATRE=(3,2,7); GARAGE=(3,1,8)
FOOD=(3,1,10); MALL=(3,1,11); BANK=(3,2,12); FIRE=(3,2,13); POLICE=(3,2,14)
LAND={
    'school':SCHOOL,'education':SCHOOL,'college':COLLEGE,'university':COLLEGE,
    'kindergarten':PRIMARY,'hospital':HOSPITAL,'library':LIBRARY,'industrial':WAREHOUSE,
    'retail':RETAIL,'commercial':OFFICE,'bus_station':STATION,'stadium':SPORTS,
    'music_venue':THEATRE,'community_centre':CIVIC,'garages':GARAGE,'residential':FLAT,
}
PLACES={}
def register(use,tags):
    for tag in tags.split():PLACES[tag]=use
register(RETAIL,'shop clothing_store grocery hairdresser bakery alcohol_shop supermarket convenience pharmacy books furniture electronics market marketplace florist hardware beauty shoes bicycle clothes department_store cosmetics optician jewelry gift laundry mobile_phone pet butcher greengrocer kiosk chemist dry_cleaning travel_agency computer furniture car_repair car')
register(FOOD,'restaurant bar cafe fast_food food_court pub ice_cream beer biergarten')
register(MALL,'mall shopping_centre department_store')
register(HOTEL,'hotel hostel motel guest_house lodging resort')
register(OFFICE,'office company insurance accountant lawyer estate_agent coworking_space')
register(BANK,'bank')
register(SCHOOL,'school language_school music_school')
register(PRIMARY,'kindergarten childcare')
register(COLLEGE,'university college')
register(LIBRARY,'library')
register(CLINIC,'clinic doctors dentist healthcare')
register(HOSPITAL,'hospital')
register(CIVIC,'townhall courthouse embassy public_building government community_centre post_office')
register(FIRE,'fire_station')
register(POLICE,'police')
register(SPORTS,'stadium sports_centre')
register(MUSEUM,'museum')
register(WORSHIP,'place_of_worship')
register(THEATRE,'theatre cinema opera concert_hall')
register(STATION,'bus_station')
register(FACTORY,'factory works industrial')
register(WORKSHOP,'workshop craft')
register(WAREHOUSE,'warehouse')

def geo_data(key):
    size,x0,y0,tiles=config(key)
    points=[];venues=[];polys=[];zones=[]
    for a,b in tiles:
        raw=pb.tile();raw.ParseFromString(path(a,b).read_bytes())
        ox=4088+(a-x0)*size;oz=4088+(y0-b-1)*size
        for layer in raw.layers:
            if layer.name!='poi':continue
            # Decode only class and subclass, never labels or contact information.
            keys={j:n for j,n in enumerate(layer.keys) if n in ('class','subclass','layer')}
            values=[q.string_value or q.int_value or q.sint_value for q in layer.values]
            unit=size/layer.extent
            for f in layer.features:
                if f.type!=1 or len(f.geometry)!=3:continue
                tags=f.tags
                p={keys[tags[j]]:values[tags[j+1]] for j in range(0,len(tags),2) if tags[j] in keys}
                cls=p.get('class');sub=p.get('subclass')
                use=PLACES.get(sub) or PLACES.get(cls)
                if not use or p.get('layer',0) in (-1,-2,-3):continue
                # MVT MoveTo deltas are zigzag encoded in top-down tile space.
                _,u,v=f.geometry
                u=(u>>1)^-(u&1);v=(v>>1)^-(v&1)
                if 0<=u<layer.extent and 0<=v<layer.extent:
                    points.append((ox+u*unit,oz+size-v*unit));venues.append(use)
        for j in range(len(raw.layers)-1,-1,-1):
            if raw.layers[j].name!='landuse':del raw.layers[j]
        data=vector.decode(raw.SerializeToString()).get('landuse')
        if data is None:continue
        unit=size/data['extent']
        for f in data['features']:
            zone=LAND.get(f['properties'].get('class'))
            g=f['geometry']
            if not zone or g['type'] not in ('Polygon','MultiPolygon'):continue
            for poly in [g['coordinates']] if g['type']=='Polygon' else g['coordinates']:
                rings=[[(ox+x*unit,oz+y*unit) for x,y in r] for r in poly if len(r)>=4]
                if not rings:continue
                geom=shp.Polygon(rings[0],rings[1:])
                if not geom.is_valid:geom=shp.make_valid(geom)
                if geom.area>10:polys.append(geom);zones.append(zone)
    return points,venues,polys,zones

def choose(city,zone,inside,h,area):
    # An incidental cafe or cash desk does not change a hospital or a school.
    if zone and zone[0] in (8,9):return zone,2
    for use in (HOSPITAL,COLLEGE,SCHOOL,PRIMARY,WORSHIP,MUSEUM,STATION,FIRE,POLICE,THEATRE,SPORTS,MALL,HOTEL,LIBRARY):
        if inside[use]:return use,3
    if zone in (CIVIC,STATION,SPORTS,THEATRE,GARAGE):return zone,2
    if zone==WAREHOUSE:
        if inside[FACTORY]:return FACTORY,3
        return (WORKSHOP if area<420 else WAREHOUSE),2
    if zone==RETAIL:return (MALL if area>4000 else RETAIL),2
    offices=inside[OFFICE]+inside[BANK]+inside[CIVIC]
    shops=inside[RETAIL]+inside[FOOD]
    if inside[CLINIC] and (not offices+shops or inside[CLINIC]>offices+shops) and (h<24 or inside[CLINIC]>1):
        return CLINIC,3
    if zone==OFFICE and not (shops and h<14 and not offices):return OFFICE,2
    if inside[FACTORY] or inside[WORKSHOP] or inside[WAREHOUSE]:
        return max((FACTORY,WORKSHOP,WAREHOUSE),key=inside.__getitem__),3
    if offices and offices>=shops and (zone!=FLAT or offices>1 or h>=35 or inside[CIVIC] or inside[BANK] and h<12):
        return max((OFFICE,BANK,CIVIC),key=inside.__getitem__),3
    if shops:
        if h>=12 and (zone==FLAT or h<=38 and city in (5,8,10) or h<=24 and shops==1):
            return MIXED,3
        if h>50 and area>500 and city in (6,7,8,9):return OFFICE,1
        return (FOOD if inside[FOOD]>inside[RETAIL] else RETAIL),3
    if h>=70 and area>600 and zone==FLAT and city==5:return OFFICE,1
    if zone==FLAT:return (HOUSE if h<11 and area<200 else FLAT),2
    # The source omits most residential building types. Explicitly mark these estimates.
    if h>=65 and area>480 and city in (5,6,7,8,9,10):return OFFICE,1
    if city==9 and area>750 and h>=25:return OFFICE,1
    if city==6 and h>=150:return OFFICE,1
    if h>=135 and area>1300 and city==11:return OFFICE,1
    if h<11 and area<200:return HOUSE,1
    return FLAT,1

def classify(key,buildings,bodies,groups,kinds,levels,design,people):
    points,venues,polys,zones=geo_data(key)
    shapes=np.array(bodies,dtype=object)
    area=shp.area(shapes)
    roots=np.arange(len(shapes))
    for group in groups:roots[group]=group[0]
    # One vote per contained point, even where the source has stacked floors.
    votes=defaultdict(Counter)
    if points:
        a,b=shp.STRtree(shapes).query(shp.points(points),predicate='covered_by')
        order=np.lexsort((b,area[b],a))
        unique=order[np.r_[True,np.diff(a[order])!=0]]
        for j in unique:votes[roots[b[j]]][venues[a[j]]]+=1
    land=defaultdict(Counter)
    if polys:
        a,b=shp.STRtree(polys).query(shp.point_on_surface(shapes),predicate='covered_by')
        size=shp.area(polys)
        # Small, specific campus boundaries take priority over district zoning.
        priority=np.array([int(zone[0] in (8,9)) for zone in zones])
        order=np.lexsort((b,size[b],-priority[b],a))
        for j in order[np.r_[True,np.diff(a[order])!=0]]:
            land[roots[a[j]]][zones[b[j]]]+=area[a[j]]
    roof=np.zeros(len(shapes));total=np.bincount(roots,weights=area,minlength=len(shapes))
    np.maximum.at(roof,roots,[v[2] for v in buildings])
    # Match just the surveyed structures used for the custom landmark models.
    # Do not assign a landmark to unrelated addresses inside a protection radius.
    custom={}
    size,x0,y0,_=config(key)
    ax,ay=mercator(*regions[key][3:5])
    fx=4088+(ax-x0)*size;fz=4088+(y0-ay)*size
    xy=shp.get_coordinates(shp.centroid(shapes))
    for i in np.flatnonzero(((xy[:,0]-fx)**2+(xy[:,1]-fz)**2)<260**2):
        rec=buildings[i];h=rec[2]
        pts=rec[5][:rec[6][1] if len(rec[6])>1 else len(rec[5])]
        x,z=np.mean(pts,axis=0)
        d=(x-fx)**2+(z-fz)**2
        if key==9:
            dx=x-4988;dz=z-4118
            if 19<=h<=36 and abs(dx*.955-dz*.297)<18 and abs(dx*.297+dz*.955)<157:
                custom[roots[i]]=STATION
        if key==5 and d<68**2 or key==8 and d<13**2 and h>44:custom[roots[i]]=(3,2,9)
        if key==10 and d<47**2 and h>12:custom[roots[i]]=WORSHIP
        if key==11 and h>300 and d<90**2:custom[roots[i]]=(3,2,15)
        if key==7 and h>80 and d<42**2:custom[roots[i]]=OFFICE
    uses={};scores=np.zeros_like(kinds);weights=np.zeros(len(kinds))
    records=bytearray()
    for i,rec in enumerate(buildings):
        r=roots[i]
        if r not in uses:
            zone=land[r].most_common(1)[0][0] if r in land else None
            uses[r]=(custom[r],4) if r in custom else choose(key,zone,votes.get(r,Counter()),roof[r],total[r])
        (kind,d,special),source=uses[r]
        volume=area[i]*max(1,rec[2]-rec[3])
        score=min(255,1+int(9*math.log1p(volume))+(18 if source>1 else 0)+(12 if kind in (8,9) else 0))
        level=1 if d==1 or kind not in (2,3) else min(5,1+int(roof[r]/20))
        records.extend((kind,d,source,special,score,level))
        # Match the runtime shared-lot rule. Stronger evidence and usable floor
        # space decide which activity gets the single simulation address.
        k=rec[1]
        if score>scores[k]:
            kinds[k]=kind;design[k]=d;scores[k]=score
            levels[k]=level
            weights[k]=volume
    homes=np.flatnonzero(kinds==2)
    # Keep each city within its population budget. Larger apartment buildings
    # receive a larger share and detached homes cannot exceed their capacity.
    capacity=np.where(design[homes]==1,4,16+levels[homes].astype(int)*10)
    target=min(POPULATION[key],int(capacity.sum()))
    mass=weights[homes]**.44
    low,high=0,1
    for _ in range(32):
        factor=(low+high)/2
        counts=np.minimum(capacity,1+mass*factor)
        if counts.sum()<target:low=factor
        else:high=factor
    counts=np.minimum(capacity,1+mass*high)
    whole=np.floor(counts).astype(int)
    whole[np.argsort(whole-counts,kind='stable')[:max(0,target-whole.sum())]]+=1
    people[homes]=whole
    counts=Counter(src for _,src in uses.values())
    return records,dict(addresses=len(uses),onsite=counts[3],landUse=counts[2],estimated=counts[1],landmark=counts[4])
