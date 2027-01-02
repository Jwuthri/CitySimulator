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
                    if(Pick(916+cell,3)==0&&dz>=1.1f){
                        // Keep bins on the grass behind the fence, off the gate.
                        float u=mid,zBin=front+1.39f;
                        B(u,.53f,zBin,.56f,.86f,.58f,C(0x384849));
                        B(u,.99f,zBin,.63f,.09f,.66f,Pick(917,2)==0?Gold:C(0x31836f));
                        B(u,.74f,zBin-.3f,.19f,.13f,.018f,Ivory);
                        for(int wheel=-1;wheel<=1;wheel+=2)
                            B(u+wheel*.255f,.15f,zBin+.21f,.095f,.18f,.18f,Ink);
                        continue;
                    }
                    for(float u=l+.41f;u<r-.29f;u+=1.23f)
                        MappedArt.Tuft(g,V(u,.08f,front+1.31f),.45f+.05f*Pick(362+RoundToInt(u*5),4),
                            (uint)Hash(seed,RoundToInt(u*47)),true);
                }
            }
        }

        // Rear garden furniture lives in parcel coordinates. Keep a continuous
        // route from the drive to the house and reserve the last strip for planting.
        internal static bool TerraceSpace(BlockEnvelope shell,in Tile t,CurveParcel p,out float start){
            start=0;
            if(p==null||!p.streetLot||p.painted||p.FrontMetres>12||t.kind!=Kind.Homes||
               t.retainShell||t.style.plain||shell.court||t.district.historic||t.mapped)return false;
            float rear=p.RearMetres*.5f-.3f;
            start=-rear;
            foreach(var v in shell.roof)start=Max(start,v.y+.64f);
            var site=t.wings.site;
            float dz=(t.parcel.Depth-2)/16;
            for(int row=0;row<16;row++)for(int col=0;col<16;col++){
                if(site.At(col,row)!=PlantChoice.Auto)return false;
                if(site[col,row]!=SiteUse.Grass)start=Max(start,(row-7)*dz+.32f);
            }
            return rear-start>=5.3f;
        }
        internal static float GardenWalk(int hand,float side,float step)=>
            -hand*(.31f+.19f*Sin(step*.87f)+Max(0,4-side));
        bool TerraceGarden(BlockEnvelope shell,Tile t,CurveParcel p){
            if(!TerraceSpace(shell,t,p,out float start))return false;
            float rear=p.RearMetres*.5f-.3f,side=p.FrontMetres*.5f-.25f;
            // Stagger the activity groups along the curb. Adjacent eight-
            // metre titles cannot all roll the same furniture.
            var curb=p.Portal;
            int group=FloorToInt((curb.x+curb.z)/8)%3;
            int theme=group+3*Pick(38513,2),hand=Pick(38549,2)==0?-1:1;
            float depth=rear-start,mid=(rear+start)*.5f;
            var timber=Pick(3822,2)==0?C(0x96684a):C(0x695446);
            var leaf=C(Pick(8112,2)==0?0x506b3c:0x718642);
            var petal=C(Pick(3322,3) switch{0=>0xeea2a0,1=>0xffcb58,_=>0xc898cf});
            // Each title owns its left fence and back boundary.
            bool hedge=Pick(38510,3)==0;
            float fence=hedge?1.03f:.79f;
            B(-side,fence*.5f+.06f,mid,hedge?.38f:.092f,fence,depth,hedge?leaf:timber);
            B(0,.55f,rear,2*side,1,.14f,timber);
            if(Fine){
                B(0,1.08f,rear,2*side+.15f,.09f,.21f,Shade(timber,1.18f));
                for(float u=-side;u<=side;u+=1.58f)B(u,.65f,rear,.13f,1.24f,.16f,timber);
                for(float v=start;v<rear;v+=1.54f)B(-side,.59f,v,.15f,1.15f,.15f,timber);
            }
            float radius=Min(1.64f,side*.38f);
            float treeX=-hand*(side-radius-.24f),treeZ=rear-radius-.36f;
            Tree(treeX,treeZ,3.42f+Pick(17265,5)*.38f,1729);
            float areaX=hand*(side-2.02f),areaZ=start+1.64f;
            // Keep at least 2.1 metres across the activity pad.
            if(theme<2)Backyard(areaX,areaZ,theme);
            else if(theme==2){
                for(int i=-1;i<=1;i+=2){
                    float u=areaX+i*.73f;
                    B(u,.22f,areaZ,1.14f,.34f,2.42f,timber);
                    Top(u,.41f,areaZ,1.01f,2.28f,C(0x544337));
                    for(int k=-2;k<=2;k++)g.Blob(V(u,.55f,areaZ+k*.43f),V(.43f,.3f,.27f),k%2==0?leaf:C(0x8b9a4d),(uint)Hash(seed,145+k+i));
                }
            }else{
                Top(areaX,.104f,areaZ,3.19f,2.98f,C(0xbea381));
                if(Fine)for(int k=-4;k<=4;k++)Top(areaX,.11f,areaZ+k*.312f,3.17f,.018f,timber);
                g.Cylinder(V(areaX,.11f,areaZ),.105f,.66f,Lead);
                g.Cylinder(V(areaX,.77f,areaZ),.74f,.09f,Ivory,12);
                for(int i=-1;i<=1;i+=2){
                    float u=areaX+i*1.08f;
                    B(u,.51f,areaZ,.52f,.09f,.62f,timber);
                    B(u+i*.23f,.78f,areaZ,.072f,.59f,.62f,timber);
                    if(Fine)for(int j=-1;j<=1;j+=2)B(u,.3f,areaZ+j*.23f,.4f,.4f,.055f,Steel);
                }
                if(theme==3){
                    g.Cylinder(V(areaX,.86f,areaZ),.038f,1.62f,Steel);
                    g.Cylinder(V(areaX,2.24f,areaZ),1.36f,.44f,C(0xcd6542),10,.11f);
                }
            }
            // A curved stepping path, a planted border and a potting shed.
            for(int i=0;i<FloorToInt((depth-1.5f)/.68f);i++){
                float z=start+.36f+i*.68f;
                Top(GardenWalk(hand,side,i),.086f,z,.51f,.42f,Stone);
            }
            if(depth>7.4f&&theme!=2&&theme!=4){
                float x=hand*(side-1.63f),z=rear-1.54f;
                B(x,1.05f,z,2.19f,2,1.94f,theme==1?C(0x567d77):timber);
                Gable(x,2.05f,z,2.11f,1.86f,.52f,Lead,timber);
                B(x-.38f,.94f,z-.99f,.88f,1.82f,.09f,Shade(timber,.72f));
                B(x+.55f,1.31f,z-.99f,.7f,.64f,.1f,Ivory);
                B(x+.55f,1.31f,z-1.05f,.58f,.52f,.04f,Glass);
            }
            if((theme==2||theme==4)&&depth>6.5f){
                float u=hand*(side-1.84f),v=rear-1.34f;
                Planter(u,.095f,v,2.56f,1.21f);
                if(Fine)for(int k=-1;k<=1;k++)g.Cylinder(V(u+k*.72f,.95f,v),.19f,.17f,petal,6);
            }
            if(!Fine)return true;
            float bedX=-hand*(side-.8f);
            for(int j=0;j<Min(8,FloorToInt((depth-2)/.73f));j++){
                float z=start+.48f+j*.73f;
                g.Blob(V(bedX,.41f,z),V(.51f,.36f,.49f),leaf,(uint)Hash(seed,j+321));
                for(int k=-1;k<=1;k++)g.Cylinder(V(bedX+.19f*k,.67f+.05f*k,z+.11f*k),.095f,.12f,petal,5);
            }
            return true;
        }

        // All roof treatments start on the surveyed wall plate. Street-facing
        // gables, transverse ridges and dormers share the same address seed.
        void TerraceRoof(float x,float z,float y,float width,float depth,int profile,Color32 wall,Color32 trim){
            var slate=C(Pick(4026,6) switch{
                0=>0x934936,1=>0x414b54,2=>0x647373,3=>0xb66242,4=>0x67504a,_=>0x424750});
            float rise=Min(3.46f,Min(width,depth)*(.243f+.033f*profile));
            float front=z-depth*.5f;
            if(profile==0||profile==4){
                Hip(x,y,z,width-.72f,depth-.72f,rise,slate);
                if(profile==4&&width>=7&&depth>=6)Dormer(x,y,front,slate);
            }else{
                bool cross=profile==2||profile==5;
                B(x,y-.065f,z,width-.04f,.15f,depth-.04f,trim);
                Gable(x,y,z,width-.76f,depth-.76f,rise,slate,wall,cross);
                if(!cross){
                    float face=front+.36f;
                    B(x,y+.77f,face,1.25f,1.07f,.095f,trim);
                    B(x,y+.77f,face-.058f,1.06f,.91f,.046f,Glass);
                    B(x,y+.77f,face-.1f,.072f,.92f,.044f,trim);
                    B(x,y+.28f,face-.12f,1.43f,.107f,.34f,Stone);
                    if(profile==3&&Fine){
                        for(int i=-1;i<=1;i+=2)
                            g.Beam(V(x+i*width*.43f,y+.05f,face-.044f),V(x,y+rise-.03f,face-.044f),.15f,trim);
                    }
                }else if(width>7&&depth>5.9f){
                    Dormer(x-width*.21f,y,front,slate);
                    if(profile==5)Dormer(x+width*.21f,y,front,slate);
                }
            }
            if(profile!=2){
                float u=x+(Pick(4027,2)==0?-1:1)*width*.24f;
                float h=rise+.63f;
                B(u,y+h*.5f,z+.81f,.69f,h,.65f,C(0x895342));
                B(u,y+h,z+.81f,.86f,.17f,.8f,Stone);
                if(Fine)for(int i=-1;i<=1;i+=2)
                    g.Cylinder(V(u+i*.174f,y+h+.08f,z+.81f),.128f,.34f,C(0x995841),8);
            }
        }

        // Centred in a checked 3.2 x 2.8 m grass patch.
        void Backyard(float x,float z,int scene){
            if(scene==0){
                for(int s=-1;s<=1;s+=2)B(x+s*1.41f,.97f,z,.074f,1.87f,.074f,Steel);
                B(x,1.83f,z,2.84f,.024f,.024f,Lead);
                for(int i=0;i<4;i++){
                    float u=x-.99f+i*.66f,h=.63f+.11f*Pick(1602+i,4);
                    var cloth=Clapboard[Pick(1612+i,Clapboard.Length)];
                    B(u,1.84f-h*.5f,z,.55f,h,.035f,cloth);
                    if(Fine){
                        B(u,1.93f-h,z,.56f,.074f,.044f,Ivory);
                        for(int s=-1;s<=1;s+=2)B(u+s*.21f,1.84f,z,.04f,.1f,.061f,Stone);
                    }
                }
            }else{
                Top(x,.11f,z,2.8f,2.35f,C(0xdab77a));
                for(int s=-1;s<=1;s+=2){
                    B(x,.19f,z+s*1.14f,2.88f,.23f,.12f,C(0xa16243));
                    B(x+s*1.38f,.19f,z,.12f,.23f,2.25f,C(0xa16243));
                    g.Beam(V(x+s*.97f,.12f,z-.88f),V(x+s*.97f,2.08f,z),.1f,C(0x328890));
                    g.Beam(V(x+s*.97f,.12f,z+.88f),V(x+s*.97f,2.08f,z),.1f,C(0x328890));
                    g.Beam(V(x+s*.31f,.61f,z),V(x+s*.31f,2.08f,z),.032f,Lead);
                }
                B(x,2.08f,z,2.26f,.11f,.11f,Gold);
                B(x,.61f,z,.72f,.09f,.35f,C(0xda5338));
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
            int scene=depot?4:Pick(1601,4);
            int nx=CeilToInt((depot?4.6f:scene<2?3.2f:5.2f)/dx),nz=CeilToInt(2.8f/dz);
            for(int j=16-nz;j>=7;j--)for(int i=0;i+nx<=16;i++){
                bool clear=true;
                for(int u=i;u<i+nx&&clear;u++)for(int v=j;v<j+nz;v++)
                    if(plan.Owner(u,v)>=0||plan.site[u,v]!=SiteUse.Grass||HasTree(plan,seed,u,v,dx,dz,true)){clear=false;break;}
                if(!clear)continue;
                float x=(i+nx*.5f-8)*dx,z=(j+nz*.5f-8)*dz;
                if(scene<2){Backyard(x,z,scene);return;}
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
