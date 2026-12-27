using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    public sealed partial class MetroNetwork
    {
        Material street,active,background,high,ghost,marker;
        Mesh entrances,proposal;
        SlidingDoors doorSet;
        readonly Geo form=new Geo();
        readonly MetroTrack[] rendered=new MetroTrack[LineCount];
        readonly Mesh[] beds=new Mesh[LineCount], cab=new Mesh[LineCount], car=new Mesh[LineCount], badges=new Mesh[LineCount];
        readonly Matrix4x4[] engines=new Matrix4x4[MetroTrack.MaxTrains*2], trailers=new Matrix4x4[MetroTrack.MaxTrains], labels=new Matrix4x4[MaxStops];
        readonly Plane[] planes=new Plane[6];
        readonly int[] entrancesAt=new int[LineCount*MaxStops];
        int previewLine=-1,previewStop=-1;
        bool previewAllowed;
        static Vector3 Forward(Vector3 right)=>new Vector3(-right.z,0,right.x);
        static float Facing(Vector3 forward)=>Atan2(forward.x,forward.z)*Rad2Deg;
        static Color32 Shade(Color32 color,float t)=>Color32.Lerp(C(0x0c2232,255),color,t);
        static readonly Color32 Bed=C(0x193143,230),Tie=C(0x496073,203),Steel=C(0xa5c3cf,194);

        void InitView(Material material)
        {
            street=material;
            doorSet=new SlidingDoors(true,MetroTrack.MaxTrains*3);
            var shader=Resources.Load<Shader>("MetroRail");
            Material Ink(int queue,float opacity,bool solid){
                var m=new Material(shader){renderQueue=queue,enableInstancing=true};
                m.SetFloat("_Opacity",opacity);m.SetFloat("_DepthWrite",solid?1:0);
                return m;
            }
            background=Ink(3021,.55f,true);
            active=Ink(3022,.98f,true);
            high=Ink(3024,1,true);
            ghost=Ink(3026,.83f,false);
            marker=Ink(3027,1,true);
            Mesh Bake(string name){
                Mesh m=form.Bake();m.name=name;m.UploadMeshData(true);form.Clear();return m;
            }
            for(int i=0;i<LineCount;i++)
            {
                var tint=Color(i);
                beds[i]=new Mesh{name="Metro track "+(i+1)};
                MetroArt.Car(form,tint,true);cab[i]=Bake("Metro cab");
                MetroArt.Car(form,tint,false);car[i]=Bake("Metro carriage");
                MetroArt.Badge(form,tint);badges[i]=Bake("Metro map symbol");
            }
            entrances=new Mesh{name="Metro entrances"};
            proposal=new Mesh{name="Tunnel preview"};
            proposal.MarkDynamic();
        }
        void Band(Vector3 a,Vector3 b,Vector3 r,Vector3 s,float x1,float x2,float y,Color32 color)
        {
            a.y=b.y=y;
            form.Quad(a+x1*r,b+x1*s,b+x2*s,a+x2*r,color);
        }
        void BedMesh(int index)
        {
            var t=Lines[index].track;
            Color32 tint=Color(index);
            var siding=Shade(tint,.52f);
            int last=t.Points.Length-1;
            for(int k=0;k<last;k++)
            {
                Vector3 a=t.Points[k],b=t.Points[k+1],r=t.Right[k],s=t.Right[k+1];
                if(k==0)a-=Forward(r)*17;
                if(k==last-1)b+=Forward(s)*17;
                Band(a,b,r,s,-5.15f,5.15f,-.81f,Bed);
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side<0?-5.11f:4.15f;
                    Band(a,b,r,s,x,x+.96f,-.61f,siding);
                    Band(a,b,r,s,x+.23f,x+.73f,-.33f,tint);
                    float w0=t.Lane(t.Distance[k])*side,w1=t.Lane(t.Distance[k+1])*side;
                    if(w0==0 && w1==0 && side==1)continue;
                    var u=a+w0*r;var v=b+w1*s;
                    Band(u,v,r,s,-.98f,-.78f,-.09f,Steel);
                    Band(u,v,r,s,.78f,.98f,-.09f,Steel);
                    if(k%2==1)Band(u,v,r,s,-.08f,.08f,-.11f,tint);
                    if((b-a).sqrMagnitude>2.9f)
                    {
                        float length=(b-a).magnitude;
                        int n=Min(9,CeilToInt(length/1.61f));
                        for(int j=0;j<n;j++){
                            float q=(j+.5f)/n;
                            Vector3 normal=Vector3.Lerp(r,s,q);
                            Vector3 mid=Vector3.Lerp(u,v,q),forward=Forward(normal);
                            Band(mid-.17f*forward,mid+.17f*forward,normal,normal,-1.36f,1.36f,-.27f,Tie);
                        }
                    }
                }
            }
            for(int j=0;j<t.Keys.Length;j++)
            {
                int k=t.Keys[j];
                form.origin=t.Points[k];
                form.yaw=Facing(Forward(t.Right[k]));
                MetroArt.Platform(form,tint,j,j==0||j==t.Keys.Length-1);
            }
        }

        void SurfaceEntrance(int id,int line,Color32 other)
        {
            var center=Center(id);
            int links=Streets.Links(tiles,id%N,id/N);
            bool junction=links!=5&&links!=10;
            if(Curves.Curved(tiles[id]))
            {
                ref Tile t=ref tiles[id];
                var a=Curves.Position(t.curveA,t.curveC,t.curveB,t.curveFrom);
                var b=Curves.Position(t.curveA,t.curveC,t.curveB,t.curveTo);
                Vector3 tangent=(b-a).normalized;
                form.origin=center+new Vector3(tangent.z,0,-tangent.x)*5.76f;
                form.yaw=Facing(tangent);
                junction=true;
            }
            else if(!junction)
            {
                bool side=links==10;
                form.origin=center+(side?Vector3.back:Vector3.right)*5.88f;
                if(tiles[id].busMask!=0){
                    junction=true;
                    form.origin+=(side?Vector3.right:Vector3.forward)*4.95f;
                }
                form.yaw=side?90:0;
            }
            else
            {
                // Avoid the two signal posts and preserve the complete crossing.
                bool north=(links&9)!=0;
                form.origin=center+new Vector3(north?-5.92f:5.92f,0,north?5.92f:-5.92f);
                form.yaw=north?0:180;
            }
            MetroArt.Entrance(form,Color(line),junction,other);
        }

        void RebuildView()
        {
            previewLine=previewStop=-1;
            int count=0;
            for(int i=0;i<LineCount;i++){
                if(rendered[i]==Lines[i].track)continue;
                rendered[i]=Lines[i].track;
                form.Clear();
                if(Lines[i].Active)BedMesh(i);
                form.Write(beds[i]);
            }
            form.Clear();
            for(int i=0;i<LineCount;i++)
            {
                var l=Lines[i];
                if(l.Broken)continue;
                foreach(int tile in l.stops)
                {
                    if(Array.IndexOf(entrancesAt,tile,0,count)>=0)continue;
                    entrancesAt[count++]=tile;
                    Color32 second=default;
                    for(int k=i+1;k<LineCount;k++)
                        if(!Lines[k].Broken && Array.IndexOf(Lines[k].stops,tile)>=0){second=Color(k);break;}
                    SurfaceEntrance(tile,i,second);
                }
            }
            form.Write(entrances);
        }

        void Preview(int index,int hover)
        {
            var l=Lines[index];
            bool remove=Array.IndexOf(l.stops,hover)>=0;
            bool allowed=!remove && Check(index,hover)==null;
            if(index==previewLine && previewStop==hover && previewAllowed==allowed)return;
            previewLine=index;previewStop=hover;previewAllowed=allowed;
            proposal.Clear();
            if(!remove&&!Road(hover))return;
            form.Clear();
            var p=Center(hover);
            Color32 color=allowed ? Color(index):C(0xff5b64,255);
            if(allowed && l.stops.Length>0)
            {
                var start=Center(l.stops[l.stops.Length-1]);
                var dir=(p-start).normalized;
                var right=new Vector3(dir.z,0,-dir.x);
                int chunks=Clamp(CeilToInt(Vector3.Distance(start,p)/10),1,192);
                for(int j=0;j<chunks;j++)
                    Band(Vector3.Lerp(start,p,j/(float)chunks),Vector3.Lerp(start,p,(j+.74f)/chunks),right,right,-1.65f,1.65f,1.97f,color);
            }
            if(Road(hover))PreviewWalk(hover,color);
            form.Cylinder(p+Vector3.up*2.13f,5,.17f,color,18);
            form.Cylinder(p+Vector3.up*2.34f,2,.19f,C(0xf8ffff,255),18);
            form.Write(proposal);
        }

        // Trace the actual eight-block walking area. A waterfront station
        // reaches across the river only if a foot route fits the budget.
        void PreviewWalk(int tile,Color32 tint)
        {
            Array.Clear(walks,0,walks.Length);
            int tail=1;
            walks[tile]=1;
            frontier[0]=tile;
            for(int j=0;j<tail;j++)
            {
                int p=frontier[j];
                if(walks[p]>AccessRadius)continue;
                for(int d=0;d<4;d++){
                    int q=Neighbour(p,d);
                    if(q<0 || walks[q]!=0)continue;
                    frontier[tail++]=q;
                    walks[q]=(byte)(walks[p]+1);
                }
            }
            for(int j=0;j<tail;j++)
            {
                int p=frontier[j];
                Vector3 c=Pos(p%size,p/size);
                for(int d=0;d<4;d++){
                    int q=Neighbour(p,d);
                    if(q>=0 && walks[q]!=0)continue;
                    Vector3 n=d==0?Vector3.forward:d==1?Vector3.right:d==2?Vector3.back:Vector3.left;
                    var side=new Vector3(n.z,0,-n.x);
                    Band(c+n*6.82f,c+n*8,side,side,-8,8,1.98f,tint);
                }
            }
        }

        void Instances(Camera cam,Mesh mesh,Material ink,Matrix4x4[] poses,int count)
        {
            if(count==0)return;
            if(SystemInfo.supportsInstancing)
            {
                var rp=new RenderParams(ink){camera=cam,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
                    motionVectorMode=MotionVectorGenerationMode.ForceNoMotion,lightProbeUsage=LightProbeUsage.Off};
                Graphics.RenderMeshInstanced(rp,mesh,0,poses,count);
            }
            else for(int i=0;i<count;i++)Graphics.DrawMesh(mesh,poses[i],ink,0,cam);
        }
        static void Show(Camera cam,Mesh mesh,Material ink)
        {
            if(mesh.vertexCount>0)
                Graphics.DrawMesh(mesh,Matrix4x4.identity,ink,0,cam,0,null,ShadowCastingMode.Off,false);
        }

        internal readonly StreetIndex RollingStock=new StreetIndex(LineCount*MetroTrack.MaxTrains*3);
        void Trains(Camera cam,int index,Vector3 level,bool here)
        {
            var l=Lines[index];var track=l.track;
            int heads=0,bodies=0;
            for(int k=0;k<l.Fleet;k++)
            {
                int direction;
                float doors=0;
                float center=clocked[index] && services[index]!=null?
                    ShuttleClock.Position(services[index],minuteNow[index],k,track.Station,out direction,out _,out doors):
                    track.Position(l.phase+k/(float)l.Fleet,out direction);
                Vector3 p=track.Rail(center,direction);
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*40)))continue;
                int ends=track.Length<41?0:1;
                for(int j=-ends;j<=ends;j++)
                {
                    Vector3 position=MetroCoach(track,center,direction,j,out var tangent)+level;
                    if(tangent.sqrMagnitude<.0001f)continue;
                    if((position-cam.transform.position).sqrMagnitude<420*420)doorSet.Add(position,tangent,doors);
                    var rotation=Quaternion.LookRotation(j*direction<0?-tangent:tangent);
                    var pose=Matrix4x4.TRS(position,rotation,Vector3.one);
                    RollingStock.Add(new StreetActor{Kind=StreetKind.Train,Line=index,Key=k,Position=position,Forward=tangent});
                    if(j==0 && ends>0)trailers[bodies++]=pose;
                    else engines[heads++]=pose;
                }
            }
            Instances(cam,cab[index],here?high:background,engines,heads);
            Instances(cam,car[index],here?high:background,trailers,bodies);
            doorSet.Flush(cam,here?high:background);
        }
        void DrawView(Camera cam,bool overlay,int selected,int hover)
        {
            RollingStock.Count=0;
            if(!overlay){
                if(entrances.vertexCount>0) Graphics.DrawMesh(entrances,Matrix4x4.identity,street,0,cam);
                return;
            }
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            for(int i=0;i<LineCount;i++)
            {
                var l=Lines[i];
                bool here=selected==i || selected<0;
                if(l.Active)
                {
                    // Explode the cutaway vertically around the chosen route so
                    // crossing trains on other lines pass beneath its platform.
                    var level=here?Vector3.zero:Vector3.down*(6.4f+i*1.1f);
                    Graphics.DrawMesh(beds[i],Matrix4x4.Translate(level),here?active:background,0,cam,0,null,ShadowCastingMode.Off,false);
                    Trains(cam,i,level,here);
                }
                int n=0;
                foreach(int tile in l.stops)
                {
                    if(!here && (uint)selected<LineCount && Array.IndexOf(Lines[selected].stops,tile)>=0)continue;
                    Vector3 p=Center(tile);
                    float dist=Vector3.Distance(cam.transform.position,p);
                    float r=Clamp(dist*.0118f,1.45f,19f)*(here?1:.74f);
                    Vector3 top=p+Vector3.up*5.8f+cam.transform.up*(r+2.9f);
                    labels[n++]=Matrix4x4.TRS(top,cam.transform.rotation,Vector3.one*r);
                }
                Instances(cam,badges[i],here?marker:background,labels,n);
            }
            if((uint)selected<LineCount && (uint)hover<tiles.Length)
            {
                Preview(selected,hover);
                Show(cam,proposal,ghost);
            }
        }

        public void Dispose()
        {
            if(street==null)return;
            foreach(var array in new[]{beds,cab,car,badges})foreach(var mesh in array)Object.Destroy(mesh);
            doorSet?.Dispose();
            Object.Destroy(entrances);Object.Destroy(proposal);
            Object.Destroy(active);Object.Destroy(background);Object.Destroy(high);
            Object.Destroy(ghost);Object.Destroy(marker);
            street=null;
        }
    }
}
