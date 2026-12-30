import numpy as np, struct, os
from PIL import Image,ImageDraw
from numba import njit
from pathlib import Path
@njit
def project(xyz,uv,tri,img,canvas,buf):
 for face in tri:
  a,b,c=face
  x,y,z=xyz[a];xx,yy,zz=xyz[b];xxx,yyy,zzz=xyz[c]
  ymin=max(0,int(min(y,yy,yyy)));ymax=min(buf.shape[0],int(max(y,yy,yyy))+1)
  xmin=max(0,int(min(x,xx,xxx)));xmax=min(buf.shape[1],int(max(x,xx,xxx))+1)
  den=(yy-yyy)*(x-xxx)+(xxx-xx)*(y-yyy)
  if abs(den)<.0001 or ymin>=ymax or xmin>=xmax:continue
  for i in range(ymin,ymax):
   for j in range(xmin,xmax):
    s=((yy-yyy)*(j-xxx)+(xxx-xx)*(i-yyy))/den
    t=((yyy-y)*(j-xxx)+(x-xxx)*(i-yyy))/den
    r=1-s-t
    if min(s,t,r)<-1e-5:continue
    height=z*s+zz*t+zzz*r
    if height<=buf[i,j]:continue
    buf[i,j]=height
    u=min(img.shape[1]-1,max(0,int((uv[a,0]*s+uv[b,0]*t+uv[c,0]*r)*img.shape[1])))
    v=min(img.shape[0]-1,max(0,int((uv[a,1]*s+uv[b,1]*t+uv[c,1]*r)*img.shape[0])))
    canvas[i,j,:]=img[v,u,:]
def render(name,s,wide,deep,side,edited):
 canvas=np.zeros((deep*s,wide*s,3),np.uint8);buf=np.full(canvas.shape[:2],-1000.,np.float32)
 with open(Path(os.environ['MODEL'])/'square.usq','rb') as f:
  _,n=struct.unpack('<4sI',f.read(8))
  for i in range(n):
   w,h,nv,ni=struct.unpack('<4I',f.read(16));img=np.fromfile(f,np.uint8,w*h*3).reshape(h,w,3)
   a=np.fromfile(f,'<f4',nv*6).reshape(2,nv,3)[int(edited)]
   uv=np.fromfile(f,'<f4',nv*2).reshape(-1,2); t=np.fromfile(f,'<i4',ni).reshape(-1,3)
   X,Z,Y=a.T;X+=1.65;Y-=.83;x=.98714*X+.15988*Y;y=-.15988*X+.98714*Y
   if side=='E':x,y,Z=y,Z-deep/2,-x; t=t[Z[t].max(1)<-70]
   elif side=='W':x,y,Z=-y,Z-deep/2,x; t=t[Z[t].max(1)<-70]
   elif side=='N':x,y,Z=x,Z-deep/2,-y; t=t[Z[t].max(1)<-48]
   elif side=='S':x,y,Z=-x,Z-deep/2,y; t=t[Z[t].max(1)<-47]
   pos=np.column_stack(((x+wide/2)*s,(deep/2-y)*s,Z))
   project(pos,uv,t,img,canvas,buf)
 im=Image.fromarray(canvas)
 if not side:np.savez_compressed(Path(os.environ["MODEL"])/"pavement.npz",rgb=canvas,z=buf)
 draw=ImageDraw.Draw(im,'RGBA')
 for j in range(0,wide,10):
  for i in range(0,deep,10):
   if j==0:draw.text((4,i*s),str(int(deep/2-i) if not side else deep-i),fill='yellow')
   if i==0:draw.text((j*s+3,2),str(int(j-wide/2)),fill='yellow')
   draw.ellipse((j*s-1,i*s-1,j*s+1,i*s+1), fill='yellow')
 im.save(os.environ['QA']+'/'+name+'.png'); np.save(os.environ['QA']+'/'+name+'.npy',buf)
if __name__=='__main__':
 render('plaza',8,180,140,'',False)
 for a in 'ENWS':render('front'+a,8,180,60,a,False)
