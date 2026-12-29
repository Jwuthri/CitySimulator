using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Look for a continuous, unoccupied rectangle behind the house.
        // Keep existing planted cells, parking aisles and custom paint intact.
        void PropertyGrounds(Tile t,float width,float depth,CurveParcel p,Color32 stone,Color32 trim){
            if(p==null||p.painted||!p.RectangleShape||Bay.World==1||!t.rules.Planned||
               t.mapped||Architecture.RegionalHome(t,Bay.World))return;
            bool depot=t.kind==Kind.Industry;
            if(!depot&&t.kind!=Kind.Homes)return;
            var plan=t.wings;
            var generated=p.Plan(t).wings;
            t.rules.SetHeight(ref generated,t.level);
            if(!generated.Same(plan))return;
            var patches=new SitePatches(plan.site,width,depth);
            while(patches.Next(SiteUse.Parking,out var pad)){
                float x=pad.center.x,z=pad.center.y;
                if(pad.width<2.5f||pad.height<5)continue;
                float h=depot?4.8f:2.9f;
                B(x,h,z,pad.width+.24f,.19f,pad.height+.3f,depot?Steel:stone);
                B(x,h-.16f,pad.yMin,pad.width+.18f,.2f,.18f,trim);
                B(x,h*.5f,pad.yMax+.12f,pad.width,h,.13f,stone);
                for(int s=-1;s<=1;s+=2)
                    B(x+s*(pad.width*.5f+.07f),h*.5f,pad.yMin+.1f,.14f,h,.14f,Steel);
                if(Fine&&depot)for(float j=pad.xMin+.4f;j<pad.xMax;j+=.7f)
                    B(j,h-.16f,pad.yMin-.1f,.29f,.2f,.04f,Gold);
            }
            float dx=(width-2)/16,dz=(depth-2)/16;
            int nx=CeilToInt((depot?4.6f:5.2f)/dx),nz=CeilToInt(2.8f/dz);
            for(int j=16-nz;j>=7;j--)for(int i=0;i+nx<=16;i++){
                bool clear=true;
                for(int u=i;u<i+nx&&clear;u++)for(int v=j;v<j+nz;v++)
                    if(plan.Owner(u,v)>=0||plan.site[u,v]!=SiteUse.Grass||HasTree(plan,seed,u,v,dx,dz,true)){clear=false;break;}
                if(!clear)continue;
                float x=(i+nx*.5f-8)*dx,z=(j+nz*.5f-8)*dz;
                Top(x,.105f,z,nx*dx,nz*dz,depot?Concrete:Ivory);
                if(depot){
                    for(int k=-1;k<=1;k++){
                        B(x+k*1.44f,.22f,z,1.36f,.22f,1.88f,Lead);
                        B(x+k*1.44f,.88f,z,1.24f,1.12f,1.72f,k==0?trim:C(0xba895b));
                        if(Fine)B(x+k*1.44f,1.45f,z,.12f,.04f,1.72f,Steel);
                    }
                }else if(Pick(180,3)==0){
                    Top(x,.119f,z,4.68f,2.32f,C(0x278f9f));
                    Top(x,.123f,z,4.31f,1.96f,C(0x54c3cc));
                    if(Fine)for(int k=0;k<3;k++)Top(x-1.91f+k*.3f,.13f,z,.26f,1.87f,C(0xa0dcda));
                }else{
                    Planter(x-1.86f,.11f,z,.94f,2.12f);
                    if(Fine)Bench(V(x+.3f,.11f,z+.54f),0);
                }
                return;
            }
        }
    }
}
