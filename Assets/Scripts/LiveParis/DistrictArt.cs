using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class LiveAtlas
    {
        internal sealed class RoofSurvey
        {
            internal Vector3[] p;
            internal ushort[] triangles;
            internal Vector3 center,size;
            internal void Draw(Geo g,Color32 wall,Color32 roof){
                // PLATEAU's ECEF frame changes handedness in the X/up/Z map.
                for(int j=0;j<triangles.Length;j+=3){
                    var a=p[triangles[j]];var b=p[triangles[j+2]];var c=p[triangles[j+1]];
                    var normal=Vector3.Cross(b-a,c-a);
                    if(normal.sqrMagnitude>.000001f)g.Tri(a,b,c,normal.y>.42f*normal.magnitude?roof:wall);
                }
            }
        }
        internal readonly Dictionary<MapFeature,RoofSurvey> models=new();
        Dictionary<int,List<RoofSurvey>> tokyo;
        void LoadTokyo(string folder,string filename="Chiyoda.bin"){
            try{
                using var r=new BinaryReader(File.OpenRead(Path.Combine(folder,filename)));
                if(r.ReadInt32()!=0x31494843)throw new InvalidDataException("PLATEAU");
                tokyo??=new();
                for(int i=r.ReadInt32();i>0;i--){
                    int n=r.ReadInt32(),k=r.ReadInt32();
                    if(n<3||n>65535||k%3!=0||k>2000000)throw new InvalidDataException("Building size");
                    var row=new RoofSurvey{p=new Vector3[n],triangles=new ushort[k]};
                    var lo=Vector3.positiveInfinity;var hi=Vector3.negativeInfinity;
                    for(int j=0;j<n;j++){
                        var p=row.p[j]=new Vector3(r.ReadInt32(),r.ReadInt32(),r.ReadInt32())*.01f;
                        lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);
                    }
                    for(int j=0;j<k;j++)row.triangles[j]=r.ReadUInt16();
                    row.center=(lo+hi)*.5f;row.size=hi-lo;
                    int key=FloorToInt(row.center.x/16)+1024*FloorToInt(row.center.z/16);
                    if(!tokyo.TryGetValue(key,out var rows))tokyo[key]=rows=new();
                    rows.Add(row);
                }
            }catch(Exception e){if(tokyo?.Count==0)tokyo=null;Debug.LogWarning("Tokyo · "+e.Message);}
        }
        void MatchTokyo(MapFeature f,Vector3 c,Vector3 d,int key){
            float best=Clamp(.29f*Min(d.x,d.z),2.2f,7);
            RoofSurvey found=null;
            for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
                if(!tokyo.TryGetValue(key+x+1024*y,out var options))continue;
                foreach(var v in options){
                    float score=Abs(c.x-v.center.x)+Abs(c.z-v.center.z)+.58f*(Abs(d.x-v.size.x)+Abs(d.z-v.size.z));
                    if(score<best){best=score;found=v;}
                }
            }
            if(found!=null)models[f]=found;
        }
    }

    internal sealed partial class DistrictLife
    {
        sealed class Change {
            internal Vector3 center;
            internal float w,d,h;
            internal Vector3[] pts;
            internal int[] roof;
            internal bool overlaps;
        }
        readonly List<Change>[] plans=new List<Change>[RealRegion.Chunks];
        internal readonly HashSet<MapFeature> removed=new();
        internal int dated;
        void ReadChanges(BinaryReader r){
            for(int j=r.ReadInt32();j>0;j--){
                var c=new Change{center=Point(r),w=r.ReadSingle(),d=r.ReadSingle(),h=r.ReadSingle()};
                int n=r.ReadInt32();
                if(n<3||n>50000)throw new InvalidDataException("Invalid outline");
                c.pts=new Vector3[n];
                for(int k=0;k<n;k++)c.pts[k]=Point(r);
                int size=r.ReadInt32();
                if(size<3||size%3!=0||size>3*n)throw new InvalidDataException("Invalid roof");
                c.roof=new int[size];
                for(int k=0;k<size;k++)c.roof[k]=r.ReadInt32();
                (plans[RealRegion.Chunk(MappedStreets.TileAt(c.center))]??=new()).Add(c);
                dated++;
            }
        }
        internal void MatchChanges(MapFeature f,Vector3 p,Vector3 size){
            int tile=RealRegion.Chunk(MappedStreets.TileAt(p));
            for(int j=-1;j<=1;j++)for(int k=-1;k<=1;k++){
                int id=tile+j*RealRegion.Across+k;
                if((uint)id>=plans.Length||plans[id]==null)continue;
                foreach(var c in plans[id]){
                    float dx=Abs(c.center.x-p.x),dz=Abs(c.center.z-p.z);
                    if(c.h<0){
                        if(f.parts==null&&f.height<90&&dx+dz+Abs(c.w-size.x)+Abs(c.d-size.z)<2)removed.Add(f);
                    }else if(dx<(c.w+size.x)*.5f&&dz<(c.d+size.z)*.5f)c.overlaps=true;
                }
            }
        }
        void Buildings(Geo g,int tile){
            if(plans[tile]==null)return;
            foreach(var c in plans[tile]){
                if(c.h<0||c.overlaps)continue;
                var up=Vector3.up*c.h;
                var tint=C(0xb6ae9f,2);
                float signed=0;
                var last=c.pts[^1];
                foreach(var p in c.pts){
                    signed+=Vector3.Cross(last-c.center,p-c.center).y;last=p;
                }
                foreach(var p in c.pts){
                    if(signed>0)g.Quad(last,p,p+up,last+up,tint);
                    else g.Quad(p,last,last+up,p+up,tint);
                    last=p;
                }
                for(int k=0;k<c.roof.Length;k+=3){
                    var a=c.pts[c.roof[k]];var b=c.pts[c.roof[k+1]];var d=c.pts[c.roof[k+2]];
                    if(Vector3.Cross(b-a,d-a).y<0)(d,b)=(b,d);
                    g.Tri(a+up,b+up,d+up,C(0x797f85));
                }
            }
        }
        internal void DrawProps(Geo g,int tile,int lod){
            Buildings(g,tile);
            DrawDetail(g,tile,lod);
            DrawStreet(g,tile,lod);
            Engineering(g,tile,lod);
            if(lod>2||props[tile]==null)return;
            var metal=C(0x47545c);var white=C(0xe6e4d8);var wood=C(0xad784b);
            var yellow=C(0xfbb135);var blue=C(0x2375a4);
            foreach(var spot in props[tile]){
                var p=spot.p;
                int k=spot.kind;
                if(lod>0&&k!=17&&k!=15&&!(lod==1&&k==2))continue;
                void Box(float x,float y,float z,float w,float h,float d,Color32 paint)=>g.Box(p+new Vector3(x,y,z),new Vector3(w,h,d),paint);
                switch(k){
                    case 1:
                        Box(0,.52f,0,1.75f,.12f,.49f,wood);Box(0,.84f,-.22f,1.75f,.33f,.09f,wood);
                        for(int j=-1;j<2;j+=2)Box(.64f*j,.3f,0,.11f,.5f,.36f,metal);
                        break;
                    case 2:
                        if(city==5&&Count(50)>0)break;
                        Box(0,2.94f,0,.092f,5.8f,.092f,metal);
                        Box(0,5.91f,0,.42f,.26f,.33f,C(0xffe2a8,234));break;
                    case 3:case 6:
                        Box(0,.55f,0,.27f,1,.27f,C(0x45726a));
                        Box(0,1,0,.51f,.09f,.51f,white);Box(0,1.06f,0,.4f,.04f,.4f,blue);break;
                    case 4:Box(0,.52f,0,.55f,.96f,.49f,metal);Box(0,1,0,.61f,.08f,.55f,C(0x539977));break;
                    case 5:
                        for(int j=-1;j<=1;j++){
                            Box(.65f*j,.45f,-.34f,.06f,.76f,.06f,metal);Box(.65f*j,.45f,.34f,.06f,.76f,.06f,metal);
                            Box(.65f*j,.85f,0,.06f,.06f,.74f,metal);
                        }break;
                    case 7:
                        Box(0,2.54f,0,3.45f,.1f,1.34f,metal);
                        for(int j=-1;j<=1;j+=2)Box(j*1.45f,1.3f,-.41f,.1f,2.49f,.1f,metal);
                        Box(0,.55f,0,2.6f,.14f,.43f,wood);break;
                    case 9:
                        if(Count(12)>0)break;
                        int index=MappedStreets.TileAt(p);float dist=49,yaw=0,h=0;
                        for(int j=graph.streets[index];j>=0;j=graph.spans[j].link){
                            ref var s=ref graph.spans[j];if(s.path||s.underpass)continue;
                            var v=p-s.origin;
                            float sq=(v-s.dir*Clamp(Vector3.Dot(v,s.dir),0,s.length)).sqrMagnitude;
                            if(sq>=dist)continue;
                            dist=sq;yaw=Atan2(s.dir.x,s.dir.z)*Rad2Deg;h=s.y;
                        }
                        if(dist<25)for(int j=-3;j<=3;j++){
                            var step=Quaternion.Euler(0,yaw,0)*new Vector3(j*.78f,h+.02f,0);
                            g.Box(p+step,new Vector3(.41f,.012f,2.2f),white,yaw);
                        }break;
                    case 8:case 11:case 12:case 14:
                        Box(0,1.3f,0,.07f,2.5f,.07f,metal);
                        Box(0,2.42f,0,.49f,.52f,.1f,k is 11 or 12?C(0xd13430):blue);
                        Box(0,2.42f,0,.35f,.1f,.115f,white);break;
                    case 13:Box(0,.47f,0,.13f,.87f,.13f,metal);Box(0,.88f,0,.14f,.1f,.14f,white);break;
                    case 15:
                        Box(0,3.7f,0,.34f,7.35f,.34f,metal);Box(0,7,0,3.3f,1.15f,.25f,blue);
                        Box(0,6.94f,0,2.6f,.16f,.28f,white);break;
                    case 17:case 22:
                        uint seed=Hash((uint)(p.x*22+p.z*17));
                        if(lod==0){
                            for(int j=-2;j<=2;j++)Box(j*1.35f,.65f,0,1.27f,1.1f,.14f,j%2==0?white:yellow);
                            Box(0,.9f,2.4f,4.7f,1.7f,1.9f,C(0x96735a));
                        }
                        if(k==22||seed%5!=0)break;
                        float top=24+seed%29;
                        Box(0,top/2,0,.89f,top,.89f,yellow);Box(6,top,0,28,.74f,.8f,yellow);
                        Box(-6,top-.88f,0,2.5f,1.24f,1.52f,metal);Box(1,top-1.15f,0,1.42f,1.59f,1.4f,white);
                        Box(15,top-5,0,.071f,10,.071f,metal);
                        g.Beam(p+new Vector3(-7,top,0),p+new Vector3(0,top+4,0),.11f,metal);
                        g.Beam(p+new Vector3(0,top+4,0),p+new Vector3(17,top,0),.11f,metal);
                        break;
                    case 18:Box(0,.73f,0,.38f,1.41f,.32f,white);Box(0,1.2f,0,.41f,.32f,.36f,C(0x389774));break;
                }
            }
        }
    }
}
