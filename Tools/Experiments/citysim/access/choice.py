"""Expected weekday tours. Separate switching, extra outings and vehicle limits."""
from collections import Counter
import numpy as np
from scipy.special import expit
from ..tours.simulate import entries
from ..tours.travel import Travel
from . import TARGETS
from .economy import costs
from .routing import pairs

def extra_tours(prior,after,optional,elasticity=.65):
    if not 0<=elasticity<=2:raise ValueError("Invalid trip elasticity")
    # Latent additional discretionary outings in a population of similar
    # residents. Limit the response to one third of baseline outings.
    initial=np.minimum(90,prior)
    gain=np.maximum(0,initial-np.minimum(90,after))
    return np.where(optional,np.minimum(.33,elasticity*gain/(initial+10)),0.)

def parking(first,mode,weighted,capacity):
    load=np.bincount(first,weights=weighted*(mode==2),minlength=len(capacity))
    scale=np.minimum(1,capacity/np.maximum(load,1e-9))
    return np.where(mode==2,scale[first],1)

def fixed(day,travel,tour):
    # Multi-stop tours, linked escorts and children retain their original plans.
    mode=day["mode"].copy()
    mode[np.concatenate(tour)]=0
    return entries({**day,"mode":mode},travel)

def assign(day,tour,routes,net,largest,bus,spaces,retained,*,feed=True,induce=True,economy=None,exposure=0,elasticity=.65):
    a,b=tour
    r=routes["feeder" if feed else "access"]
    map_ids={k:i for i,k in enumerate(net.keys)}
    to=np.array([map_ids.get(k,-1) for k in largest.keys])
    available=np.isfinite(r.minutes)
    if np.any(available&((to[r.first]<0)|(to[r.last]<0))):raise ValueError("Absent gate")
    prior=((day["mode"][a]==4).astype(float)+(day["mode"][b]==4))*.5
    duration=((day["arrive"][a]-day["depart"][a])+(day["arrive"][b]-day["depart"][b]))*.5
    purpose=day["purpose"][a]
    optional=np.isin(purpose,[3,5,6,8,9])
    mass=day["mass"][day["person"][a]]
    burden=np.zeros(len(a))
    multiplier=np.ones(len(a))
    free=None
    if economy:
        burden,multiplier,free=costs(day,tour,*economy,exposure)
    # Keep inertia around scheduled diary modes. Infeasible travel cannot
    # earn a boarding, even when a survey respondent used rail.
    preference=duration-r.minutes+36*(prior-.5)-burden
    share=expit(preference/6)
    induced=extra_tours(routes["prior"].minutes,r.minutes,optional,elasticity) if induce else np.zeros(len(a))
    base=mass*multiplier
    added=base*share*induced
    normal=base*share
    ratio=parking(r.first,r.mode,normal+added,spaces)
    added*=ratio
    normal*=ratio
    all_weight=normal+added
    out=retained.copy()
    for gate,kind,hour in [(r.first,purpose,r.out_hour),(r.last,day["purpose"][b],r.back_hour)]:
        np.add.at(out,(to[gate[available]],kind[available],hour[available]),all_weight[available])
    if not np.isclose(out.sum()-retained.sum(),2*all_weight.sum()):raise ValueError("Boarding imbalance")
    def mix(mask):
        return np.bincount(r.mode,weights=all_weight*mask,minlength=4).tolist()
    diagnostics=dict(tours=len(a),eligible=int(available.sum()),modes=mix(1),new=float(added.sum()),switched=float((normal*(1-prior)).sum()),lost=float(((base-normal)*prior).sum()),gates={})
    if free is not None:
        diagnostics["spend"]=float(np.average(free,weights=mass))
        diagnostics["pressure"]=float(np.average(multiplier,weights=mass))
    for key in TARGETS:
        if key not in map_ids:continue
        i=largest.keys.index(key)
        at=r.first==i
        counts=Counter()
        for line,v in zip(r.route[at&(r.mode==3)],all_weight[at&(r.mode==3)]):
            if v>0:counts[bus.names[int(line)]]+=float(v)
        diagnostics["gates"][key]=dict(modes=mix(at),new=float(added[at|(r.last==i)].sum()),routes=counts.most_common(4),boardings=float(out[map_ids[key]].sum()))
    return out,diagnostics
