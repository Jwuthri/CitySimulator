"""Fit the glass leaves behind the three-sided aluminium portal at 300 Post."""
import sys
from pathlib import Path
import numpy as np

def prepare(manifest):
    from post.survey import panorama,camera,wall
    view=camera(panorama(manifest),1930,300,825,545)
    glass=wall(view,2048,836,[(572,357),(1158,297),(577,594),(1167,583)])
    return glass

def build(g,data):
    from post.survey import Front
    left,right,face=27.08,60.85,61.33
    top=13.30
    # The deep soffit surrounds a recessed glass wall. Keep the existing scan
    # behind the street cut and close the small stepped joint to the garage.
    w=right-left
    middle=(left+right)/2
    g.box(middle,face+1.55,top-.12,w,3.10,.24,0xc0c2c3)
    g.box(middle,face+1.55,.165,w,3.10,.35,0x858684)
    for x in (left+.095,right-.095):
        g.box(x,face+1.55,6.66,.19,3.10,12.99,0xa6a8a8)
    for x in np.linspace(left+.3,right-.3,16):
        g.box(x,face+.78,top-.25,.020,1.55,.02,0x77797b)
    plane=face+1.42
    glazing=Front(g,data['glass'],'N',left+.19,right-.19,plane,.33,top-.25,(1024,418))
    p=glazing.part
    # Use the photographed joints as boundaries so the real shadows and
    # the modeled tracks coincide. The central sliding leaves sit in front.
    p(0,0,250,418,.11,back=.42)
    for l,r in [(250,263),(470,494),(701,715)]:
        p(l,0,r,418,-.13,back=.25)
    p(263,0,470,418,-.025,back=.19)
    p(494,0,701,381,-.025,back=.19)
    p(494,381,591,418,-.025)
    p(591,381,629,418,-.025,(553,381,591,418))
    p(629,381,701,418,-.025)
    p(715,0,1024,418,.11,back=.42)
    g.box(middle,plane-.02,.455,w-.38,.40,.25,0x444749)
    yield glazing.finish('Post Street • 300 Post sliding glass')

if __name__=='__main__':
    sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
    np.savez(Path(sys.argv[2])/'apple-street.npz',glass=prepare(sys.argv[1]))

