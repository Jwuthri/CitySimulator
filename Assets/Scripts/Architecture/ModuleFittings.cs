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

        void Attach(CityKits.Socket[] fittings,Vector3 center,float angle,bool roof,bool keepGlass,bool door,Tile t,int salt){
            var rotation=Quaternion.Euler(0,angle,0);
            int featured=0;
            for(int i=0;i<fittings.Length;i++){
                var a=fittings[i];
                g.survey?.Attempt(a.kind,roof?"roof-classified":keepGlass?"wall":"window band");
                Vector3 p=rotation*a.at;
                float turn=angle+a.turn;
                if(a.kind=="Roof"){
                    if(!roof||featured>0||a.size<1||Abs(p.x)>2.25f||Abs(p.z)>2.25f||Pick(salt+i,4)!=0){g.survey?.Reject(a.kind,!roof?"surface":featured>0?"occupied":a.size<1||Abs(p.x)>2.25f||Abs(p.z)>2.25f?"clearance":"density");continue;}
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
                if(!Fine||!keepGlass||roof){g.survey?.Reject(a.kind,!Fine?"detail level":roof?"roof filter":"surface");continue;}
                if(Max(Abs(p.x),Abs(p.z))<2.5f||Min(Abs(p.x),Abs(p.z))>2.35f){g.survey?.Reject(a.kind,"inside or corner");continue;}
                var normal=SocketNormal(p,turn);
                if(door&&normal.z<-.45f&&p.y<3.25f){g.survey?.Reject(a.kind,"entrance");continue;}
                p.x=Clamp(p.x,-3.06f,3.06f);p.z=Clamp(p.z,-3.06f,3.06f);
                var point=center+p;
                var axis=Vector3.Cross(normal,Vector3.up);
                float yaw=Atan2(-axis.z,axis.x)*Rad2Deg;
                float along=Abs(Vector3.Dot(p,axis));
                float available=2*(2.81f-Min(Abs(p.x),Abs(p.z)));
                if(available<.9f){g.survey?.Reject(a.kind,"width");continue;}
                var mesh=g;
                void Detail(float x,float y,float depth,float w,float h,float d,Color32 color){
                    mesh.Box(point+axis*x+Vector3.up*y+normal*depth,V(w,h,d),color,yaw);
                }
                int before=g.Count;
                if(a.kind=="Balcony"){
                    float span=Min(available,Min(2.4f,1.32f+.4f*a.size));
                    var rail=Pick(salt+i,3)==0?Steel:Ink;
                    Detail(0,.045f,.06f,span,.12f,.68f,Stone);
                    Detail(0,.89f,.35f,span,.075f,.08f,rail);
                    for(int j=-2;j<=2;j++)Detail(j*(span-.08f)/4,.48f,.35f,.044f,.83f,.05f,rail);
                    for(int j=-1;j<=1;j+=2)Detail(j*(span-.05f)/2,.89f,.1f,.05f,.075f,.5f,rail);
                }else if(a.kind=="BrandSign"&&a.size>=2.1f&&p.y>=2.6f&&along<1.25f&&featured==0&&!door&&available>2.15f){
                    Fascia(point+normal*.12f,normal,TradeName(t),Min(available,Min(3.7f,a.size)),.7f);
                    featured++;
                }else if((a.kind=="Flowers"||a.kind=="Flora")&&Pick(salt+i,3)==0){
                    Detail(0,.1f,.16f,.84f,.25f,.3f,ClayPot);
                    Detail(0,.31f,.16f,.75f,.24f,.32f,Hedge);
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
