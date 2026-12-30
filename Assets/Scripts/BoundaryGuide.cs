using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.FrontageStudy;
using System.Collections.Generic;

namespace Haven {
    public static partial class Curves {
        internal static Vector3 CurbPoint(Tile road,int side,float progress){
            var arc=new Arc(road);
            float u=Lerp(road.curveFrom,road.curveTo,progress);
            return arc.Point(u)+Side(arc.Tangent(u))*(side*PropertyOffset(road.corridor));
        }
    }
    public sealed partial class Mayor {
        readonly HashSet<CurveParcel> nearbyPlots=new();
        void Boundaries(int x0,int z0,int x1,int z1,System.Action<Vector3,Vector3,string> edge,bool drawing=false){
            nearbyPlots.Clear();
            var book=ParcelBook.For(tiles);
            for(int z=Max(0,z0-1);z<=Min(N-1,z1+1);z++)
            for(int x=Max(0,x0-1);x<=Min(N-1,x1+1);x++){
                int id=Index(x,z);
                if(book.At(id,out var list))foreach(var plot in list)if(nearbyPlots.Add(plot))
                    for(int j=0;j<plot.ring.Length;j++)edge(plot.Point(j),plot.Point((j+1)%plot.ring.Length),"Property");
                if(tiles[id].kind!=Kind.Road||drawing&&(tiles[id].mapped||tiles[id].land!=Land.Plain))continue;
                if(Curves.Curved(tiles[id])){
                    for(int sign=-1;sign<=1;sign+=2){
                        var a=Curves.CurbPoint(tiles[id],sign,0);
                        for(int j=1;j<=8;j++){
                            var b=Curves.CurbPoint(tiles[id],sign,j/8f);
                            edge(a,b,"Bend");a=b;
                        }
                    }
                }else for(int j=0;j<4;j++){
                    int dx=j==0?1:j==1?-1:0,dz=j==2?1:j==3?-1:0;
                    if(At(tiles,x+dx,z+dz)==Kind.Road)continue;
                    var mid=Pos(x,z)+new Vector3(dx,0,dz)*(tiles[id].RoadWidth*.5f);
                    var half=new Vector3(dz,0,-dx)*8;
                    edge(mid-half,mid+half,"Curb");
                }
            }
        }
        bool SnapBoundary(Vector3 point,out Vector2Int target){
            float best=Clamp(distance*.012f,1,3);
            Vector3 hit=point;point.y=0;
            void Consider(Vector3 p,string label,float bias){
                p.y=0;float gap=Vector3.Distance(point,p)+bias;
                if(gap>=best)return;
                best=gap;hit=p;snapName=label;
            }
            int x=hover%N,z=hover/N;
            Boundaries(x,z,x,z,(a,b,label)=>{
                var v=b-a;
                if(v.sqrMagnitude<.0001f)return;
                if(label=="Property")Consider(a,"Corner",-.7f);
                Consider(a+v*Clamp01(Vector3.Dot(point-a,v)/v.sqrMagnitude),label,label=="Property"?-.2f:0);
            });
            target=Cm(hit);return snapName!=null;
        }

        // Retain both ends of the paid street edge. Clip only where the actual
        // neighboring segment reaches inside the rear part of this rectangle.
        CurveParcel FitBoundary(Tile plan,Vector2Int start,Vector2Int along,Vector2Int back,int w,int d,int street){
            var far=start+along*w+back*d;
            var box=CurveParcel.Rectangle(start,along,back,w,d,street);
            CurveParcel best=null;
            Boundaries(Min(start.x,far.x)/16,Min(start.y,far.y)/16,Max(start.x,far.x)/16,Max(start.y,far.y)/16,(a,b,label)=>{
                var u=Cm(a);var v=Cm(b);
                long Side(Vector2Int pt)=>Cross(u,v,pt);
                var r=box.ring;
                long f=Side(r[0]),g=Side(r[1]);
                if(f==0&&g==0||f<0&&g>0||f>0&&g<0)return;
                int sign=f+g>0?1:-1;
                if(Side(r[2])*sign>=0&&Side(r[3])*sign>=0)return;
                var points=new List<Vector2Int>(5);
                bool touches=false;
                for(int i=0;i<4;i++){
                    var p=r[i];var q=r[(i+1)%4];
                    long l=Side(p)*sign,h=Side(q)*sign;
                    if(l>=0)points.Add(p);
                    if(l<0&&h>0||l>0&&h<0){
                        var cut=p+Vector2Int.RoundToInt((Vector2)(q-p)*(l/(float)(l-h)));
                        if(Vector2.Dot(cut-u,cut-v)<=1)touches=true;
                        points.Add(cut);
                    }
                }
                if(!touches||points.Count<4)return;
                var site=new CurveParcel{free=true,ring=points.ToArray(),street=street};
                if(EndFits(site,plan)&&(best==null||site.fit.area>best.fit.area))best=site;
            });
            return best;
        }
        bool EndFits(CurveParcel p,Tile plan){
            if(p.SurveyShape()!=null||!Curves.AttachShape(tiles,p)||AllocateParcel(p,ParcelBook.For(tiles))!=null)return false;
            var model=p.DistrictModel(tiles,plan);
            return model.wings.Valid()&&model.rules.Allows(model.wings)&&
                PolicyIssue(p.address,p,model,p.street,p.fit.yaw)==null&&
                new ParkingLot(p.address,model,p.street,p.fit.yaw,p,entranceOnly:true).fromStreet!=null;
        }
    }
}
