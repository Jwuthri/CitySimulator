using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Cover only the last bay of a deep drive. Side posts stay outside
        // the marked bays, with an open approach from the sidewalk.
        void GardenCarport(Rect pad,Color32 trim){
            float run=Min(pad.height,6.1f+Pick(490,3)*.64f);
            float x=pad.center.x,z=pad.yMax-run*.5f,w=pad.width+.29f;
            var wood=Pick(792,2)==0?C(0x8b6044):C(0x685141);
            var roof=Pick(790,2)==0?C(0x655f58):C(0x6e7776);
            B(x,2.66f,z,w,.17f,run,roof);
            for(int j=-1;j<=1;j+=2){
                float post=x+j*(pad.width*.5f+.07f);
                B(x,2.54f,z+j*(run*.5f-.19f),w,.19f,.18f,wood);
                for(int i=-1;i<=1;i+=2)
                    B(post,1.31f,z+i*(run*.5f-.19f),.142f,2.62f,.142f,wood);
                if(Fine)B(post,2.72f,z,.14f,.174f,run+.04f,trim);
            }
            if(!Fine)return;
            for(float u=pad.xMin+.33f;u<pad.xMax;u+=.59f)
                B(u,2.756f,z,.038f,.054f,run,Steel);
            B(x,2.69f,pad.yMax,w,.21f,.15f,Lead);
            B(pad.xMax+.07f,1.34f,pad.yMax,.11f,2.64f,.12f,Steel);
            for(int i=0;i<8;i++)B(x,.48f+i*.21f,pad.yMax-.19f,pad.width,.139f,.081f,wood);
        }

        void StreetGarden(WingPlan plan,float width,float depth,Color32 trim,bool crafted){
            var entry=plan.Entrance(width,depth);
            float x=entry.center.x,z=entry.yMin,front=-depth*.5f;
            float walk=crafted?1.85f:Min(4.3f,entry.width*.7f)+.36f;
            if(z-front<2.65f)return;
            if(Fine&&walk>=2.8f){
                B(x,.123f,z-.58f,walk,.125f,1.17f,Concrete);
                B(x,.194f,z-.38f,walk-.19f,.11f,.77f,Stone);
                B(x,.254f,z-.51f,1.18f,.025f,.47f,C(0x594238));
                for(int sign=-1;sign<=1;sign+=2){
                    float u=x+sign*(walk*.5f-.16f);
                    B(u,1.35f,z-.8f,.145f,2.4f,.145f,trim);
                    B(u,.48f,z-.8f,.25f,.55f,.25f,Stone);
                    B(u,2.36f,z-.8f,.23f,.28f,.23f,Stone);
                }
                for(float j=front+.94f;j<z-1.2f;j+=1.17f)Top(x,.084f,j,walk-.03f,.024f,C(0x827e77));
            }
            float dx=(width-2)/16,dz=(depth-2)/16;
            bool mailbox=false;
            int first=-1;
            for(int cell=0;cell<=16;cell++){
                if(cell<16&&plan.Owner(cell,0)<0&&plan.site[cell,0]==SiteUse.Grass&&
                    !HasTree(plan,seed,cell,0,dx,dz,true)){
                    if(first<0)first=cell;
                    continue;
                }
                if(first<0)continue;
                float a=(first-8)*dx+.15f,b=(cell-8)*dx-.15f;
                first=-1;
                for(int side=-1;side<=1;side+=2){
                    float l=side<0?a:Max(a,x+walk*.5f+.29f);
                    float r=side<0?Min(b,x-walk*.5f-.29f):b;
                    if(r-l<1.35f)continue;
                    float gate=side<0?r:l,mid=(l+r)*.5f;
                    float fence=front+.71f;
                    var wood=Pick(541,2)==0?C(0x926949):C(0x674f43);
                    if(Pick(831,3)==0){
                        for(int i=0;i<(Fine?4:1);i++)
                            B(mid,Fine?.28f+.176f*i:.55f,fence,r-l,Fine?.134f:.62f,.096f,wood);
                    }else MappedArt.HedgeRow(g,V(mid,.072f,fence),r-l,.79f,.52f,(uint)Hash(seed,cell));
                    if(!Fine)continue;
                    for(int i=0;i<2;i++){
                        B(i==0?l:r,.559f,fence,.27f,1,.27f,Stone);
                        B(i==0?l:r,1.07f,fence,.33f,.079f,.33f,trim);
                    }
                    if(!mailbox&&Abs(gate-x)<walk*.5f+1.75f){
                        B(gate,1.25f,fence,.47f,.33f,.47f,trim);
                        B(gate,1.42f,fence,.51f,.058f,.51f,Lead);
                        B(gate,1.271f,fence-.243f,.337f,.055f,.03f,Ink);
                        mailbox=true;
                    }
                    if(dz<.85f)continue;
                    for(float u=l+.41f;u<r-.29f;u+=1.23f)
                        MappedArt.Tuft(g,V(u,.08f,front+1.31f),.45f+.05f*Pick(362+RoundToInt(u*5),4),
                            (uint)Hash(seed,RoundToInt(u*47)),true);
                }
            }
        }

        // Look for a continuous, unoccupied rectangle behind the house.
        // Keep existing planted cells, parking aisles and custom paint intact.
        void PropertyGrounds(Tile t,float width,float depth,CurveParcel p,Color32 stone,Color32 trim,bool crafted){
            if(p==null||p.painted||!p.RectangleShape||Bay.World==1||!t.rules.Planned||
               t.mapped||Architecture.RegionalHome(t,Bay.World))return;
            bool depot=t.kind==Kind.Industry;
            if(!depot&&t.kind!=Kind.Homes)return;
            var plan=t.wings;
            var generated=p.Plan(t).wings;
            t.rules.SetHeight(ref generated,t.level);
            if(!generated.Same(plan))return;
            bool cottage=!depot&&plan.Tallest<=2&&AutomaticLowRise(t)&&!Catalog.Mixed(t);
            if(cottage)StreetGarden(plan,width,depth,trim,crafted);
            var patches=new SitePatches(plan.site,width,depth);
            while(patches.Next(SiteUse.Parking,out var pad)){
                float x=pad.center.x,z=pad.center.y;
                if(pad.width<2.5f||pad.height<5)continue;
                if(cottage){GardenCarport(pad,trim);continue;}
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
