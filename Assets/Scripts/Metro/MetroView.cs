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
        MetroSurface surfaceView;
        Mesh entrances,proposal;
        SlidingDoors doorSet;
        readonly Geo form=new Geo();
        readonly MetroTrack[] rendered=new MetroTrack[LineCount];
        readonly Mesh[] viaducts=new Mesh[LineCount],beds=new Mesh[LineCount], cab=new Mesh[LineCount], car=new Mesh[LineCount], badges=new Mesh[LineCount];
        readonly Matrix4x4[] engines=new Matrix4x4[MetroTrack.MaxTrains*2], trailers=new Matrix4x4[MetroTrack.MaxTrains], labels=new Matrix4x4[MaxStops];
        readonly Plane[] planes=new Plane[6];
        readonly int[] entrancesAt=new int[LineCount*MaxStops];
        int previewLine=-1,previewStop=-1;
        bool previewAllowed;
        static Vector3 Forward(Vector3 right)=>new Vector3(-right.z,0,right.x);
        static float Facing(Vector3 forward)=>Atan2(forward.x,forward.z)*Rad2Deg;
        void InitView(Material material)
        {
            paris?.Platforms(sim.Region);
            surfaceView=new MetroSurface(material,LineCount,true);
            street=surfaceView.outside;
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
                if(i>=sim.MetroStride)break;
                var tint=Color(i);
                beds[i]=new Mesh{name="Metro track "+(i+1)};
                viaducts[i]=new Mesh{name="Metro viaduct "+(i+1)};
                MetroArt.Car(form,tint,true);cab[i]=Bake("Metro cab");
                MetroArt.Car(form,tint,false);car[i]=Bake("Metro carriage");
                MetroArt.Badge(form,tint,Symbol(i));badges[i]=Bake("Metro map symbol");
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
        void BedMesh(int index,bool surface)
        {
            var t=Lines[index].track;
            Color32 tint=Color(index);
            MetroGuideway.Build(form,t.Profile,t.Points,t.Distance,t,tint,surface,tiles,surfaceView.opening);
            for(int j=0;j<t.Keys.Length;j++)
            {
                if(surface&&!t.Profile.Elevated(j))continue;
                int k=t.Keys[j];
                form.origin=t.Points[k]+Vector3.up*t.Profile.Platform(j);
                form.yaw=Facing(Forward(t.Right[k]));
                MetroStation.Build(form,surface?surfaceView:null,t.Profile,j,index,true,tint,tiles);
            }
        }

        static string Symbol(int line){
            if(line<Editable)return null;
            string code=Name(line);
            return code.StartsWith("RER")?"R":code.StartsWith("T ")?"T":null;
        }

        void SurfaceEntrance(int id,int line,Color32 other)
        {
            var center=Center(id);
            int links=Streets.Links(tiles,id%N,id/N);
            bool junction=links!=5&&links!=10;
            if(RealRegion.Active&&sim.Geometry.MappedEntrance(id,out var curb,out var forward)){
                form.origin=curb;
                form.yaw=Facing(forward);
                junction=true;
            }
            else if(Curves.Curved(tiles[id]))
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
            MetroArt.Entrance(form,Color(line),junction,other,Symbol(line));
        }

        void RebuildView()
        {
            previewLine=previewStop=-1;
            int count=0;
            for(int i=0;i<LineCount;i++){
                if(rendered[i]==Lines[i].track&&Lines[i].elevated==0)continue;
                rendered[i]=Lines[i].track;
                form.Clear();
                if(Lines[i].Active)BedMesh(i,false);
                form.Write(beds[i]);
                form.Clear();
                if(Lines[i].Active&&Lines[i].elevated!=0)BedMesh(i,true);
                surfaceView.Bake(i);
                form.Write(viaducts[i]);
            }
            form.Clear();
            for(int i=0;i<LineCount;i++)
            {
                var l=Lines[i];
                if(l.Broken)continue;
                for(int j=0;j<l.stops.Length;j++)
                {
                    if(l.Active&&l.Elevated(j))continue;
                    int tile=l.stops[j];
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
            if(ink.enableInstancing&&SystemInfo.supportsInstancing)
            {
                var rp=new RenderParams(ink){camera=cam,shadowCastingMode=ink==street?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=ink==street,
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
        void Trains(Camera cam,int index,Vector3 level,Material ink)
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
                Vector3 p=track.Rail(center,direction)+level;
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*40)))continue;
                int ends=track.Length<41?0:1;
                for(int j=-ends;j<=ends;j++)
                {
                    Vector3 position=MetroCoach(track,center,direction,j,out var tangent)+level;
                    if(tangent.sqrMagnitude<.0001f || ink==street && position.y<MetroProfile.Portal)continue;
                    if((position-cam.transform.position).sqrMagnitude<420*420)doorSet.Add(position,tangent,doors);
                    var rotation=Quaternion.LookRotation(j*direction<0?-tangent:tangent);
                    var pose=Matrix4x4.TRS(position,rotation,Vector3.one);
                    RollingStock.Add(new StreetActor{Kind=StreetKind.Train,Line=index,Key=k,Position=position,Forward=tangent,DoorFraction=doors});
                    if(j!=0||ends==0)surfaceView.Lamps(cam,ink,position,tangent,j*direction>=0);
                    if(j==0 && ends>0)trailers[bodies++]=pose;
                    else engines[heads++]=pose;
                }
            }
            Instances(cam,cab[index],ink,engines,heads);
            Instances(cam,car[index],ink,trailers,bodies);
            if(ink==street){
                Instances(cam,surfaceView.windows,surfaceView.glazing,engines,heads);
                Instances(cam,surfaceView.windows,surfaceView.glazing,trailers,bodies);
            }
            doorSet.Flush(cam,ink);
        }
        void DrawView(Camera cam,bool overlay,int selected,int hover)
        {
            RollingStock.Count=0;
            if(entrances.vertexCount>0)Graphics.DrawMesh(entrances,Matrix4x4.identity,street,0,cam);
            bool havePlanes=false;
            for(int i=0;i<LineCount;i++)
            {
                var l=Lines[i];
                bool here=selected==i || selected<0;
                if(l.Active && (overlay || l.elevated!=0))
                {
                    if(!havePlanes){GeometryUtility.CalculateFrustumPlanes(cam,planes);havePlanes=true;}
                    surfaceView.Draw(cam,i);
                    surfaceView.display.Draw(cam,l.track.Profile,services[i],minuteNow[i],street,overlay&&here?active:null);
                    if(viaducts[i].vertexCount>0)Graphics.DrawMesh(viaducts[i],Matrix4x4.identity,street,0,cam);
                    if(!overlay){Trains(cam,i,Vector3.zero,street);continue;}
                    // Explode the cutaway vertically around the chosen route so
                    // crossing trains on other lines pass beneath its platform.
                    var level=here||l.elevated!=0?Vector3.zero:Vector3.down*(6.4f+i*1.1f);
                    Graphics.DrawMesh(beds[i],Matrix4x4.Translate(level),here?active:background,0,cam,0,null,ShadowCastingMode.Off,false);
                    Trains(cam,i,level,here?high:background);
                }
                if(!overlay||l.stops.Length==0)continue;
                int n=0;
                for(int j=0;j<l.stops.Length;j++)
                {
                    int tile=l.stops[j];
                    if(!here && (uint)selected<LineCount && Array.IndexOf(Lines[selected].stops,tile)>=0)continue;
                    Vector3 p=Center(tile);
                    float dist=Vector3.Distance(cam.transform.position,p);
                    float r=Clamp(dist*.0118f,1.45f,19f)*(here?1:.74f);
                    Vector3 top=p+Vector3.up*(l.Elevated(j)?MetroProfile.Deck+4:5.8f)+cam.transform.up*(r+2.9f);
                    labels[n++]=Matrix4x4.TRS(top,cam.transform.rotation,Vector3.one*r);
                }
                Instances(cam,badges[i],here?marker:background,labels,n);
            }
            surfaceView.signals.Flush(cam);
            if(overlay && (uint)selected<Editable && (uint)hover<tiles.Length)
            {
                Preview(selected,hover);
                Show(cam,proposal,ghost);
            }
        }

        public void Dispose()
        {
            sim.Region?.Dispose();
            sim.Region=null;
            if(street==null)return;
            foreach(var array in new[]{beds,viaducts,cab,car,badges})foreach(var mesh in array)Object.Destroy(mesh);
            if(paris?.terminals!=null)foreach(var t in paris.terminals)Object.Destroy(t.train.carriage);
            doorSet?.Dispose();
            surfaceView?.Dispose();
            Object.Destroy(entrances);Object.Destroy(proposal);
            Object.Destroy(active);Object.Destroy(background);Object.Destroy(high);
            Object.Destroy(ghost);Object.Destroy(marker);
            street=null;
        }
    }
}
