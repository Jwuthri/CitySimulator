using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Edges are bits in local -X, +X, -Z, +Z order. Rotation faces
        // openings outward, including on the end of a one-module wing.
        internal static int BayShape(int mask,out int yaw){
            yaw=mask switch{4 or 5 or 7 or 12=>-90,6 or 14 or 2=>180,8 or 10 or 11=>90,_=>0};
            return mask switch{0=>4,1 or 2 or 4 or 8=>3,3 or 12=>2,7 or 11 or 13 or 14=>0,_=>1};
        }

        // The contracts are Z-up. Their default outward axis is -X.
        // After (x,y,z) -> (x,z,-y), positive turns move -X toward +Z.
        internal static Vector3 SocketNormal(Vector3 p,float degrees){
            var outward=Quaternion.Euler(0,degrees,0)*Vector3.left;
            p.y=0;
            if(Vector3.Dot(outward,p)>.5f*p.magnitude)return outward;
            // An unannotated or inward marker must never put text inside a bay.
            return Abs(p.x)>Abs(p.z)?Vector3.right*Sign(p.x):Vector3.forward*Sign(p.z);
        }

        void Attach(CityKits.Socket[] fittings,Vector3 center,float angle,bool roof,bool house,bool replaced,bool keepGlass,bool door,Tile t,int salt,int mask,float entranceX){
            var rotation=Quaternion.Euler(0,angle,0);
            int featured=0;
            for(int i=0;i<fittings.Length;i++){
                var a=fittings[i];
                var s=a.support;
                Vector3 p=rotation*a.at;
                var normal=rotation*SocketNormal(a.at,a.turn);
                bool front=normal.z<-.7f;
                bool ground=center.y==0;
                float gap=front&&ground?Abs(p.x-entranceX)-1.22f:99;
                int side=Abs(normal.x)>Abs(normal.z)?(normal.x<0?1:2):(normal.z<0?4:8);
                bool planting=a.kind=="Flowers"||a.kind=="Flora";
                if(g.survey!=null){
                    string face=a.kind=="Roof"?(s.flat?"deck":"slope or edge"):planting&&ground?"ground":s.span>0?"wall":"unsupported";
                    var n=rotation*s.normal;
                    g.survey.Attempt(a.kind,System.FormattableString.Invariant($"{face} x{p.x:F2} y{p.y:F2} z{p.z:F2} normal{n.x:F2}/{n.y:F2}/{n.z:F2} span{s.span:F2} roofDelta{s.overlap:F2} doorGap{gap:F2}"));
                }
                float turn=angle+a.turn;
                if(a.kind=="Roof"){
                    if(!roof&&(!house||replaced)||!s.flat){g.survey?.Reject(a.kind,replaced?"custom roof":s.tilt<.98f?"slope or void":"deck edge");continue;}
                    p.y=s.deck;
                    if(featured>0||a.size<1||Abs(p.x)>2.25f||Abs(p.z)>2.25f||Pick(salt+i,4)!=0){g.survey?.Reject(a.kind,featured>0?"occupied":a.size<1||Abs(p.x)>2.25f||Abs(p.z)>2.25f?"clearance":"density");continue;}
                    float span=Min(Min(1.75f,a.size*.72f),1.54f*(2.94f-Max(Abs(p.x),Abs(p.z))));
                    var o=center+p;
                    g.Box(o+Vector3.up*.24f,V(span,.5f,span*.76f),Steel,turn);
                    g.Box(o+Vector3.up*.51f,V(span*.91f,.062f,span*.68f),Lead,turn);
                    if(Fine){
                        var across=Quaternion.Euler(0,turn,0)*Vector3.right;
                        for(int j=-2;j<=2;j++)g.Box(o+across*(span*j*.15f)+Vector3.up*.56f,V(.054f,.056f,span*.6f),Stone,turn);
                    }
                    g.survey?.Placed(a.kind);
                    featured++;continue;
                }
                if(!Fine){g.survey?.Reject(a.kind,"detail level");continue;}
                if(!keepGlass){g.survey?.Reject(a.kind,"custom glazing");continue;}
                if(roof&&a.kind!="BrandSign"){g.survey?.Reject(a.kind,"above eaves");continue;}
                if((mask&side)==0){g.survey?.Reject(a.kind,"interior seam");continue;}
                if(ground&&p.y<3.25f&&front&&(door||gap<.5f)){g.survey?.Reject(a.kind,"entrance");continue;}
                if(ground&&front&&p.y<3.25f&&(t.wings.site.HasParking||Catalog.Depot(t)||Catalog.Response(t.kind))){
                    g.survey?.Reject(a.kind,"garage");continue;
                }
                if(replaced&&house&&p.y+.48f>3.18f){g.survey?.Reject(a.kind,"custom eaves");continue;}
                if(planting){
                    if(!ground||!house||front||Abs(Vector3.Dot(p,Vector3.Cross(normal,Vector3.up)))>2.36f){
                        g.survey?.Reject(a.kind,"no clear ground");continue;
                    }
                    p+=normal*(3.28f-Vector3.Dot(p,normal));p.y=.066f;
                }else{
                    if(s.span<.9f){g.survey?.Reject(a.kind,Max(Abs(p.x),Abs(p.z))<2.25f?"recess or opening":"corner or uneven support");continue;}
                    p=rotation*s.wall;
                    float limit=house?.82f:.48f;
                    p.x=Geo.Projection(p.x,limit);p.z=Geo.Projection(p.z,limit);
                }
                var point=center+p;
                var axis=Vector3.Cross(normal,Vector3.up);
                float yaw=Atan2(-axis.z,axis.x)*Rad2Deg;
                float along=Abs(Vector3.Dot(p,axis));
                float available=Min(planting?1:s.span,2*(2.94f-along));
                if(ground&&p.y<3.25f)available=Min(available,2*gap);
                if(available<.9f){g.survey?.Reject(a.kind,"width");continue;}
                var mesh=g;
                void Detail(float x,float y,float depth,float w,float h,float d,Color32 color){
                    mesh.Box(point+axis*x+Vector3.up*y+normal*depth,V(w,h,d),color,yaw);
                }
                int before=g.Count;
                if(a.kind=="Balcony"){
                    if(center.y+p.y<2.35f||available<1.25f){g.survey?.Reject(a.kind,"low sill or narrow bay");continue;}
                    float span=Min(available,Min(2.4f,1.32f+.4f*a.size));
                    var rail=Pick(salt+i,3)==0?Steel:Ink;
                    Detail(0,.045f,.06f,span,.12f,.68f,Stone);
                    Detail(0,.89f,.35f,span,.075f,.08f,rail);
                    for(int j=-2;j<=2;j++)Detail(j*(span-.08f)/4,.48f,.35f,.044f,.83f,.05f,rail);
                    for(int j=-1;j<=1;j+=2)Detail(j*(span-.05f)/2,.89f,.1f,.05f,.075f,.5f,rail);
                }else if(a.kind=="BrandSign"&&a.size>=2.1f&&p.y>=2.6f&&along<1.25f&&featured==0&&!door&&available>2.15f){
                    Fascia(point+normal*.12f,normal,TradeName(t),Min(available,Min(3.7f,a.size)),.7f);
                    featured++;
                }else if(planting){
                    Detail(0,.1f,.16f,.84f,.25f,.3f,ClayPot);
                    Detail(0,.31f,.16f,.75f,.24f,.32f,Hedge);
                }else if(a.kind=="Facade"&&house&&p.y>.22f&&Pick(salt+i,3)!=0){
                    float width=Min(available,1.18f);
                    Detail(0,0,.055f,width,.11f,.19f,Stone);
                    Detail(0,-.09f,.035f,width-.1f,.082f,.11f,Lead);
                    if(p.y>.6f&&width>1&&Pick(salt+i,2)==0){
                        Detail(0,.15f,.135f,.81f,.21f,.25f,ClayPot);
                        Detail(0,.31f,.135f,.73f,.14f,.24f,Hedge);
                    }
                }else if(a.kind=="Facade"&&p.y>2&&Pick(salt+i,8)==0){
                    Detail(0,0,.14f,.83f,.44f,.26f,Stone);
                    for(int j=0;j<3;j++)Detail(0,.1f-.1f*j,.28f,.65f,.04f,.024f,Lead);
                }
                if(g.Count>before)g.survey?.Placed(a.kind);
                else g.survey?.Reject(a.kind,a.kind=="BrandSign"?"sign clearance":"density");
            }
        }
        static readonly Color32 ClayPot=Geo.C(0xa05f46);
    }
}
