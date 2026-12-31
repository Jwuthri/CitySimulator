"""Enclose the two Westin light courts behind the new street-level podiums."""
from union_materials import textured


def courts(g,data):
    # The upper return walls are only visible edge-on from Powell. Reuse
    # corresponding courses and sash windows from the central wing.
    pixels=data['p2']
    points,faces,uv=[],[],[]
    def panel(x0,x1,y,z0,z1,rect):
        l,t,r,b=rect
        n=len(points)
        points.extend([(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)])
        faces.extend(((n,n+1,n+2),(n,n+2,n+3)))
        tex=[(l,b),(r,b),(r,t),(l,t)]
        uv.extend((tex[k][0]/512,1-tex[k][1]/1536) for k in (0,1,2,0,2,3))

    for a,b,rear,front in [(-26.4,-15.7,-99.35,-83.25),(.1,10.2,-99.80,-82.90)]:
        width=front-rear
        # The podium has a front and a 95 cm service void of its own.
        # Start the solid roof deck behind the glass and columns.
        g.box((front+rear-1.3)/2,(a+b)/2,4.30,width-1.3,b-a,8.34,0x827a6e)
        for y,sign in ((a,1),(b,-1)):
            plane=y+sign*.016
            g.box((front+rear)/2,y-sign*.34,30.74,width,.62,44.44,0x998e80)
            panel(rear,front,plane,46.35,53,(52,23,464,193))
            panel(rear,front,plane,8.49,10.65,(52,1113,453,1161))
            pitch=(46.35-10.65)/10
            for j in range(10):
                z=10.65+j*pitch
                for i in range(5):
                    x=rear+i*width/5
                    panel(x,x+width/5,plane,z,z+pitch,(197,938,302,1042))
                    g.box(x+width*.10,plane+sign*.056,z+.51,1.62,.21,.09,0xaaa092)
    yield textured('Powell • inner court masonry',points,faces,uv,pixels[::-1])
