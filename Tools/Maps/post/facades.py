"""Post Street study. All UV ties use top-down pixels in the local survey.
Cut out reveals and doorways with geometry, keeping exactly one layer of glass.
"""
from union_materials import textured


class Wall:
    def __init__(self, trim, pixels, bounds, size, color):
        self.pixels = pixels
        self.points, self.faces, self.coords = [], [], []
        self.x0, x1, z0, self.z1 = bounds
        self.w, self.h = size
        self.dx = (x1-self.x0)/self.w
        self.dz = (self.z1-z0)/self.h
        # Close the seam between the survey cut and the new front.
        trim.box((self.x0+x1)/2,64.15,(z0+self.z1)/2,x1-self.x0,2.15,self.z1-z0,color)

    def x(self,u):
        return self.x0+u*self.dx

    def z(self,v):
        return self.z1-v*self.dz

    def part(self,l,t,r,b,depth=0,uv=None,back=None):
        a,c,e,f = uv or (l,t,r,b)
        assert l<r and t<b and 0<=min(a,e)<=max(a,e)<=self.w and 0<=c<f<=self.h
        y = 62.10+depth
        x0,x1,z0,z1 = self.x(l),self.x(r),self.z(b),self.z(t)
        front=[(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)]
        tex=[(a,f),(e,f),(e,c),(a,c)]
        self.quad(front,tex)
        if back is not None:
            for j in range(4):
                i=j-1
                self.quad([front[j],front[i],(front[i][0],62.10+back,front[i][2]),
                           (front[j][0],62.10+back,front[j][2])],
                          [tex[j],tex[i],tex[i],tex[j]])

    def quad(self,points,uv):
        i=len(self.points)
        self.points.extend(points)
        self.faces.extend(((i,i+1,i+2),(i,i+2,i+3)))
        self.coords.extend((uv[k][0]/self.w,1-uv[k][1]/self.h) for k in (0,1,2,0,2,3))

    def finish(self,name):
        return textured("Post Street • "+name,self.points,self.faces,self.coords,self.pixels[::-1])


def flagship(g,data):
    wall=Wall(g,data['tiffany'],(-13.58,8.96,.45,8.25),(1280,448),0xb6b5b0)
    p=wall.part
    # The Atlas clock, house number and transoms stay aligned with the entrance.
    p(0,0,1280,54,-.095,(16,0,1280,53),.0)
    bays=[(38,193),(228,377),(415,560),(595,738),(774,909),(945,1080),(1115,1249)]
    edge=0
    for i,(a,b) in enumerate(bays):
        l=34+i*178
        r=l+144
        p(edge,54,l,448,0,(197,55,222,448) if i in (2,3,4,5) else
          [(0,55,34,448),(195,55,223,448),None,None,None,None,(1086,55,1109,448)][i],.70)
        edge=r
        if i in (0,6):
            h=310 if i==0 else 289
            if i==0:
                p(l,54,r,281,.10,(a,54,b,h))
                p(l,281,r,448,.63,(a,h,b,444),.10)
            else:
                # Keep the gate clear of the small curbside parking sign.
                p(l,54,r,252,.10,(a,54,b,262))
                p(l,252,r,281,.10,(a,266,1175,h))
                p(l,281,r,448,.63,(1119,307,1200,438),.10)
        elif i==3:
            p(l,54,r,262,.085,(a,54,b,262))
            p(l,262,r,289,-.18,(587,262,712,289),.085)
            # The real threshold is obscured. Continue the double doors below
            # the visible header, with two separate bronze pulls.
            p(l,289,r,316,.47,(596,290,714,315),.085)
            p(l,316,r,448,.47,(614,315,714,349),.085)
            x=wall.x((l+r)/2)
            g.box(x,62.54,1.62,.044,.085,2.28,0x483e32)
            for sign in (-1,1):
                g.box(x+sign*.109,62.46,1.56,.031,.068,.79,0xbda887)
            g.box(x,62.30,.526,2.53,.57,.04,0x8f8a82)
        else:
            h=[0,222,220,0,214,213][i]
            p(l,54,r,218,.11,(a,54,b,h))
            # Use the full unblocked lower pane for the two inside bays.
            if i in (2,4):
                p(l,218,r,399,.14,(1079,215,948,401) if i==2 else (948,215,1079,401))
            else:
                p(l,218,r,338,.14,(a,h,b,338))
                # Use the visible showcase for panes behind the parked SUV.
                p(l,338,r,399,.14,(1080,340,949,401) if i<3 else (949,340,1080,401))
            p(l,399,r,448,.015,(951,404,1081,442),.14)
    p(edge,54,1280,448,0,(1256,55,1279,447),.70)
    yield wall.finish("350 and 360 Post")

    wall=Wall(g,data['upper'],(-13.58,8.96,8.25,44.2),(512,768),0xbcbab6)
    p=wall.part
    # Overhead lines cross two levels of the scan. Use clear windows from
    # neighbouring storeys here so wires don't stick to the facade.
    p(0,0,512,49)
    for i,t in enumerate((49,131,214,297,380,462,545,628,710)):
        b=t+(53 if i==0 else 58)
        source={5:214,6:297}.get(i,t)
        end=0
        for col in range(7):
            l=16+71*col
            r=l+52
            p(end,t,l,b,0,(end,source,l,source+b-t),.25)
            p(l,t,r,b,.18,(l,source,r,source+b-t))
            end=r
        p(end,t,512,b,0,(end,source,512,source+b-t),.25)
        if b<768:
            nxt=[131,214,297,380,462,545,628,710][i]
            p(0,b,512,nxt,0,(0,359,512,376) if 4<=i<=6 else None,.25)
    yield wall.finish("Tiffany tower")


def department_store(g,data):
    wall=Wall(g,data['saks'],(-61.8,-13.58,.52,30.4),(800,520),0xc9c3b9)
    p=wall.part
    # Use unobstructed sections of the matching stone bays at the edges
    # of the capture. These display windows are covered in the survey.
    p(0,0,800,16,-.42,(4,11,322,20),.02)
    for i,(a,b) in enumerate([(0,114),(114,228),(228,342),(342,456),(456,570),(570,683),(683,800)]):
        if i==3:
            p(a,16,b,82,.34,(352,149,452,211))
            p(a,82,b,420,.34,(350,82,452,420))
            p(a,420,b,520,.54,(349,420,452,515))
            continue
        x=[0,114,228,0,456,570,683][i]
        s=114 if i==5 else x
        p(a,16,b,115,0,(s,16,s+113,115),.35)
        p(a,115,b,315,0,(x,115,x+113,315),.35)
        if i==6:  # Banner on a foreground pole covers the last column.
            p(a,315,b-20,412,0,(683,315,776,412),.35)
            p(b-20,315,b,412,0,(777,205,796,302),.35)
        else:
            p(a,315,b,412,0,(x,315,x+113,412),.35)
        if i==6:
            p(a,412,b,485,.06,(685,415,794,483),.12)
            p(a,485,b,520,.06,(685,449,794,478),.12)
        else:
            s=456 if i%2==0 else 569
            p(a,412,b,520,.08,(s,412,s+112,513),.56)
    yield wall.finish("Department store")


def neighbours(g,data):
    wall=Wall(g,data['arches'],(8.96,20.42,.39,18.65),(576,816),0xccc8be)
    p=wall.part
    p(0,0,576,96,-.23,back=.05)
    p(0,96,576,266)
    p(0,266,576,302)
    p(0,302,576,371)
    edge=0
    for l in (56,230,403):
        p(edge,371,l,526,0,back=.19)
        p(l,371,l+105,526,.14)
        edge=l+105
    p(edge,371,576,526,0,back=.19)
    p(0,526,576,585,-.06,back=.12)
    p(0,585,576,646,.05)
    p(0,646,576,692,-1.08,(129,648,572,681),.42)
    p(0,692,576,750,.39,(0,697,574,744),.4)
    p(0,750,576,816,.39,(0,702,574,708),.4)
    yield wall.finish("Arched gallery")

    wall=Wall(g,data['garage'],(20.42,27.09,.33,18.80),(352,856),0xdedbd6)
    p=wall.part
    p(0,0,352,183,0,(8,182,349,355))
    p(0,183,352,649,0,(6,183,350,649),.82)
    p(0,649,62,856,0,(4,659,55,796),.82)
    p(62,649,315,856,.74,(63,651,313,852))
    p(315,649,352,856,0,(318,649,350,800),.82)
    yield wall.finish("Garage")


def build(g,data):
    yield from flagship(g,data)
    yield from department_store(g,data)
    yield from neighbours(g,data)

