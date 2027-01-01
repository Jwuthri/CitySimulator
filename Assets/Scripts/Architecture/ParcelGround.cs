using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Draw the surveyed strip as adjacent trapezoids. A fan from the
        // centre would fill land outside the concave edge of an inside bend.
        internal void ParcelGround(CurveParcel p,Tile t,bool preview=false,bool clearing=false){
            var saved=g.origin;float savedYaw=g.yaw;
            g.origin=Vector3.zero;g.yaw=0;
            int n=p.ring.Length,last=p.Last;
            var block=clearing?null:p.Envelope(t);
            bool vacant=Catalog.ForSale(t);
            bool survey=preview&&!clearing&&Grid.Zoned(t.kind);
            var stripe=clearing?C(0xff6049):survey?C(0xf2f6fc):preview?C(0x8dffdc):SaleColour(t.kind);
            var grass=clearing?C(0xe58061):survey?SurveyLot:preview?C(0x438679):vacant?C(0x96b56d):C(0x82975d);
            Vector3 lift=Vector3.up*(preview?.19f:.016f);
            if(p.free){
                foreach(var f in p.triangles)g.Tri(p.Point(f.x)+lift,p.Point(f.z)+lift,p.Point(f.y)+lift,grass);
            }else for(int i=0;i<last;i++){
                var a=p.Point(i)+lift;var b=p.Point(i+1)+lift;
                var c=p.Point(n-i-2)+lift;var d=p.Point(n-i-1)+lift;
                if(Vector3.Cross(b-a,d-a).y>0)g.Quad(a,b,c,d,grass);
                else g.Quad(a,d,c,b,grass);
            }
            bool paved=!preview&&!clearing&&!vacant&&t.build==0&&Grid.Zoned(t.kind)&&
                !t.mapped&&!t.district.historic&&!t.retainShell&&Bay.World!=1&&!Architecture.CustomModel(t);
            if(paved)WalkApron(p,block);
            for(int i=0;i<n;i++){
                if(paved&&i<last)continue;
                var a=p.Point(i);var b=p.Point((i+1)%n);var dir=b-a;
                var inward=new Vector3(-dir.z,0,dir.x).normalized;
                var middle=(a+b)*.5f;
                if(p.free?p.winding<0:Vector3.Dot(p.fit.Center-middle,inward)<0)inward=-inward;
                var angle=Atan2(dir.x,dir.z)*Rad2Deg;
                float w=survey?.13f:preview?.41f:vacant?.26f:.15f;
                g.Box(middle+inward*w*.5f+Vector3.up*(preview?.44f:.075f),
                    new Vector3(w,preview?.16f:.13f,dir.magnitude),preview||vacant?stripe:Stone,angle);
                // Retaining masonry follows only the rear of a levelled bend.
                // No front edge, garage mouth or shared side receives a barrier.
                if(!p.free&&i>last&&i<n-1&&t.benchCut!=0&&!t.wings.site.HasParking&&
                   (block==null||block.garageRight<=block.garageLeft)&&Bay.World!=1&&
                   !t.mapped&&!t.retainShell&&!t.district.historic&&dir.magnitude>.29f){
                    float h=.16f+Min(1.35f,Abs(t.benchCut)*.01f);
                    var mid=middle+inward*.23f;
                    g.Box(mid+Vector3.up*(h*.5f),V(.34f,h,dir.magnitude-.13f),preview?Gold:Stone,angle);
                    g.Box(mid+Vector3.up*h,V(.4f,.09f,dir.magnitude-.11f),preview?Gold:Ivory,angle);
                }
                if(preview)continue;
                bool end=i==last||i==n-1;
                if(vacant&&(p.free||end||i==0||i==last+1||i%3==0)){
                    g.Box(a+inward*.16f+Vector3.up*.61f,new Vector3(.17f,1.22f,.17f),Ivory,angle);
                    g.Box(a+inward*.16f+Vector3.up*1.13f,new Vector3(.2f,.27f,.2f),stripe,angle);
                }
                if(block==null&&!vacant&&t.build==0&&i>=last&&t.kind!=Kind.Industry){
                    float h=end?.57f:.78f;
                    g.Box(middle+inward*.26f+Vector3.up*(h*.5f),new Vector3(.43f,h,dir.magnitude+.015f),
                        end?C(0x60794a):C(0x516e45),angle);
                }
            }
            // Plant leftover garden pockets without crossing a boundary or
            // entering the fitted building and parking court.
            if(!clearing&&p.gardenPoints!=null){
                for(int i=0;i<p.gardenPoints.Length;i++){
                    var point=p.gardenPoints[i];byte mark=p.YardAt(i);
                    if(mark==0)continue;
                    if(preview)g.Cylinder(point+Vector3.up*.36f,1.1f,.03f,C(0x7bd795));
                    else if(mark==1)Tree(point.x,point.z,4.1f,i+1);
                    else g.Cylinder(point+Vector3.up*.35f,.79f,.72f,C(0x5b8744));
                }
            }
            if(p.yardOrigin==null&&block==null && p.free && !preview && !vacant && t.build==0 && t.kind!=Kind.Industry){
                var local=Quaternion.Euler(0,-p.fit.yaw,0);
                foreach(int cell in p.cells){
                    var point=Grid.Pos(cell%Grid.N,cell/Grid.N);
                    var delta=local*(point-p.fit.Center);
                    if(Abs(delta.x)<p.fit.Width*.5f+3 && Abs(delta.z)<p.fit.Depth*.5f+3)continue;
                    if(p.Contains(point)&&!p.NearEdge(point,3))Tree(point.x,point.z,5+Pick(cell,4),cell);
                }
            }
            g.origin=saved;g.yaw=savedYaw;
            if(vacant&&!preview)return;
            if(block!=null){
                Top(block.doorX,preview?.21f:.052f,block.doorZ-.36f,1.6f,.72f,survey?PlanEntry(t.kind):preview?Gold:Paving);
                return;
            }
            // Continue the entrance paving to the actual curb at the door's
            // local x, even when the building is offset for a motor court.
            var entry=t.wings.Entrance(p.fit.Width,p.fit.Depth);
            var inv=Quaternion.Euler(0,-p.fit.yaw,0);
            float x=entry.center.x;
            for(int i=0;i<last;i++){
                var a=inv*(p.Point(i)-p.fit.Center);var b=inv*(p.Point(i+1)-p.fit.Center);
                if(x<Min(a.x,b.x)||x>Max(a.x,b.x))continue;
                float edge=Lerp(a.z,b.z,InverseLerp(a.x,b.x,x));
                float len=-p.fit.Depth*.5f-edge;
                if(Catalog.Depot(t)){
                    Top(x,preview?.18f:.056f,edge+(len+1)*.5f,6,len+1.2f,Lead);
                    continue;
                }
                if(len>0)Top(x,preview?.18f:.043f,edge+len*.5f,Min(2.3f,entry.width*.6f),len+.1f,survey?PlanEntry(t.kind):preview?Gold:Paving);
                if(preview)B(x,.28f,edge,1.45f,.26f,.64f,survey?PlanEntry(t.kind):Gold);
                break;
            }
        }

        internal void ParcelBuilding(Tile t,float width,float depth,CurveParcel parcel,Tile[] streets=null){
            if(Catalog.ForSale(t)){
                var origin=g.origin;
                if(parcel?.painted==true)g.origin+=Quaternion.Euler(0,g.yaw,0)*Vector3.right*parcel.FrontX;
                SaleBoard(depth,SaleColour(t.kind));g.origin=origin;return;
            }
            if(t.build>0){BuildingSite(t,width,depth,parcel,streets);return;}
            if(parcel?.Envelope(t) is BlockEnvelope block){BlockBuilding(block,t,false,parcel,streets);return;}
            Designed(t,width,depth,parcel);
            if(Catalog.Depot(t))YardMarkings(t);
        }
    }
}
