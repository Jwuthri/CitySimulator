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

        void Attach(CityKits.Socket[] fittings,Vector3 center,float angle,bool roof,bool keepGlass,bool door,int salt){
            var rotation=Quaternion.Euler(0,angle,0);
            int featured=0;
            for(int i=0;i<fittings.Length;i++){
                var a=fittings[i];
                Vector3 p=rotation*a.at;
                if(a.kind=="Roof"){
                    if(!roof||featured>0||a.size<1||Abs(p.x)>2.25f||Abs(p.z)>2.25f||Pick(salt+i,4)!=0)continue;
                    float span=Min(1.75f,a.size*.72f);
                    var o=center+p;
                    g.Box(o+Vector3.up*.24f,V(span,.5f,span*.76f),Steel);
                    g.Box(o+Vector3.up*.51f,V(span*.91f,.062f,span*.68f),Lead);
                    if(Fine)for(int j=-2;j<=2;j++)g.Box(o+V(span*j*.15f,.56f,0),V(.054f,.056f,span*.6f),Stone);
                    featured++;continue;
                }
                if(!Fine||!keepGlass||roof)continue;
                bool side=Abs(p.x)>Abs(p.z);
                int face=side?(p.x>0?1:3):(p.z>0?2:0);
                float along=side?Abs(p.z):Abs(p.x);
                if(Max(Abs(p.x),Abs(p.z))<2.5f||along>2.35f||door&&face==0&&p.y<3.2f)continue;
                p.x=Clamp(p.x,-3.06f,3.06f);p.z=Clamp(p.z,-3.06f,3.06f);
                Vector3 point=center+p;
                if(a.kind=="Balcony"){
                    float span=Min(2.4f,Min(5.6f-2*along,1.32f+.4f*a.size));
                    Trim(point,face,0,.045f,.06f,span,.12f,.68f,Stone);
                    Trim(point,face,0,.89f,.35f,span,.075f,.08f,Ink);
                    for(int j=-2;j<=2;j++)Trim(point,face,j*(span-.08f)/4,.48f,.35f,.044f,.83f,.05f,Ink);
                    for(int j=-1;j<=1;j+=2)Trim(point,face,j*(span-.05f)/2,.89f,.1f,.05f,.075f,.5f,Ink);
                }else if(a.kind=="BrandSign"&&a.size>=3&&p.y>=2.6f&&along<.75f&&featured==0&&!door){
                    Trim(point,face,0,0,.075f,3.43f,.78f,.19f,Pick(salt,2)==0?Teal:Red);
                    Vector3 o=point+Local(face,0,0,.185f);
                    StoreSign(o.x,o.y,o.z,Pick(salt,2)==0?"CAFE":"MARKET",.113f,face);
                    featured++;
                }else if((a.kind=="Flowers"||a.kind=="Flora")&&Pick(salt+i,3)==0){
                    Trim(point,face,0,.1f,.16f,.84f,.25f,.3f,ClayPot);
                    Trim(point,face,0,.31f,.16f,.75f,.24f,.32f,Hedge);
                }else if(a.kind=="Facade"&&p.y>2&&Pick(salt+i,8)==0){
                    Trim(point,face,0,0,.14f,.83f,.44f,.26f,Stone);
                    for(int j=0;j<3;j++)Trim(point,face,0,.1f-.1f*j,.28f,.65f,.04f,.024f,Lead);
                }
            }
        }
        static readonly Color32 ClayPot=Geo.C(0xa05f46);
    }
}
