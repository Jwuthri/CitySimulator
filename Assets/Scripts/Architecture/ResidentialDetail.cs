using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Detached homes share the simulation's entry, storey heights and ground
        // plate. Pick the massing once per address so distant roofs match.
        bool Dwelling(Tile t,Rect body,int floors,float pitch,float apron,float margin){
            float w=body.width,d=body.height;
            if(t.kind!=Kind.Homes||Catalog.Mixed(t)||floors>2||!AutomaticLowRise(t)||
               w<7.3f||d<6.3f||apron<1.28f||margin<.36f||t.style.Key!=0&&!t.style.Automatic)return false;
            float x=body.center.x,z=body.center.y,f=body.yMin,h=pitch*floors;
            int plan=Pick(6043,8);
            if(plan==0||plan==2||plan==3||plan==5){
                GardenVilla(t,body,floors,pitch,apron,plan);
                return true;
            }
            int type=Pick(3201,5);
            bool hip=type==2||type==4;
            bool pair=w>=13&&type!=1&&type!=3;
            int hand=Pick(3213,2)==0?-1:1;
            float wing=Clamp(w*.32f,2.43f,5.36f);
            float offset=w*.5f-wing*.5f-.23f;
            float extension=Min(apron-.42f,type==3?1.46f:.83f+Pick(3221,4)*.17f);
            float rise=Clamp(d*(hip?.206f:.265f),1.84f,3.65f);
            var stone=C(0xb7a994);
            var brick=FinishPaint(Pick(3202,5) switch{
                0=>0x8f5340,1=>0x975f49,2=>0x78493e,3=>0x965944,_=>0x9a6d55},25);
            var boards=FinishPaint(Pick(3203,6) switch{
                0=>0xbac1b9,1=>0xc9b89d,2=>0x8d9992,3=>0x939f9f,4=>0xe1d9c8,_=>0xcac7b8},21);
            var render=FinishPaint(type==2?0xd6c9af:0xe0d5be,22);
            var baseWall=type==2?render:type==3?boards:brick;
            var feature=type==0||type==3?brick:type==1?boards:render;
            var rail=C(type==1?0x383c3b:0xe4dccb);
            var sash=C(type==3?0x37444a:0xe6dfcd);
            if(StreetCharacter.Local(t))StreetCharacter.Finish(t,g.origin,ref baseWall,ref sash);
            var slate=FinishPaint(type==2?0x99553d:Pick(3205,4) switch{
                0=>0x484c4e,1=>0x45484b,2=>0x554d46,_=>0x514e4c},(byte)(type==2?12:23));
            var zinc=C(0x424747);
            B(x,.24f,z,w+.12f,.46f,d+.12f,C(0x756d60));
            B(x,.49f,z,w+.17f,.098f,d+.16f,stone);
            B(x,(h+.52f)*.5f,z,w,h-.52f,d,baseWall);
            if(floors==2&&type!=2){
                B(x,pitch*1.5f,z,w+.048f,pitch,d+.048f,boards);
                B(x,pitch,z,w+.16f,.17f,d+.16f,rail);
            }
            var o=V(x,0,z);
            for(int face=0;face<4;face++){
                float span=(face&1)==0?w:d;
                float r=((face&1)==0?d:w)*.5f;
                if(Fine){
                    Trim(o,face,0,h-.16f,r+.04f,span+.18f,.26f,.16f,Shade(rail,.61f));
                    for(int j=-1;j<=1;j+=2){
                        float u=(span*.5f-.14f)*j;
                        Trim(o,face,u,h*.5f,r+.088f,.1f,h-.19f,.108f,zinc);
                        Trim(o,face,u,h-.27f,r+.168f,.1f,.12f,.26f,zinc);
                    }
                }
                if(face==0)continue;
                int n=Clamp(FloorToInt(span/3.1f),2,6);
                for(int k=0;k<floors;k++)for(int i=0;i<n;i++){
                    float u=((i+.5f)/n-.5f)*span;
                    bool bath=face!=2&&i==0;
                    if(face==2&&i==n/2&&k==0){
                        Sash(o,face,u,1.54f,r,Min(2.26f,span/n-.55f),2.1f,sash,2,542);
                        continue;
                    }
                    Sash(o,face,u,k*pitch+(bath?1.96f:1.65f),r,bath?.86f:1.38f,bath?.91f:1.58f,sash,1,50*face+7*k+i);
                }
            }
            if(hip)Hip(x,h,z,w-.12f,d-.12f,rise,slate);
            else Gable(x,h,z,w-.12f,d-.12f,rise,slate,baseWall,true);
            // A projecting cross gable dies into the main slope. The intersection
            // runs right up to the ridge; the valley stays closed from any angle.
            for(int j=-1;j<=1;j+=2){
                float cx=x+j*offset;
                bool project=j==hand||pair;
                float outBy=project?extension:0;
                float span=project?wing:Min(w*.32f,4.65f);
                if(project){
                    float length=outBy+.18f,cz=f+length*.5f-outBy;
                    B(cx,.238f,cz,span+.08f,.46f,length,C(0x75695b));
                    B(cx,.486f,cz,span+.13f,.102f,length+.096f,stone);
                    B(cx,(h+.52f)*.5f,cz,span,h-.52f,length,feature);
                    float join=hip?Min(1,(w*.5f+.3f-offset)/Min(w*.5f+.3f,d*.5f+.3f)):1;
                    float peak=Min(rise*join-.19f,span*(type==3?.66f:.53f));
                    CrossRoof(cx,f-outBy,h,span,peak,d*.5f+outBy+.12f,slate,boards,rail);
                    if(Fine&&peak>1.13f){
                        float wid=Min(.72f,span*.188f);
                        Panel(o,0,j*offset,h+peak*.33f,d*.5f+outBy+.026f,wid,.56f,zinc);
                        for(int l=0;l<6;l++)
                            Panel(o,0,j*offset,h+peak*.33f-.22f+l*.09f,d*.5f+outBy+.04f,wid+.086f,.036f,rail);
                    }
                }
                for(int k=0;k<floors;k++){
                    float y=k*pitch+1.65f;
                    float width=Min(span*.72f,2.89f);
                    int count=width>2.35f?3:2;
                    float u=j*offset,r=d*.5f+outBy;
                    Sash(o,0,u,y,r,width,1.63f,sash,count,300+k*2+j);
                    if(!Fine)continue;
                    if(type==1||type==2){
                        for(int s=-1;s<=1;s+=2){
                            float at=u+s*(width*.5f+.245f);
                            Trim(o,0,at,y,r+.095f,.318f,1.72f,.088f,C(0x34473d));
                            for(int l=-1;l<=1;l+=2)Panel(o,0,at,y+l*.37f,r+.15f,.233f,.64f,C(0x28382f));
                        }
                    }
                    if(!g.assemblingFacade&&k==0&&Pick(4012+j,3)!=0){
                        Trim(o,0,u,.764f,r+.234f,width-.06f,.24f,.375f,C(0x70513c));
                        for(int l=0;l<6;l++){
                            float a=(l/5f-.5f)*(width-.21f);
                            MappedArt.Tuft(g,o+Local(0,u+a,.86f,r+.247f),.27f+.034f*(l%3),(uint)Hash(seed,l+231+j),true);
                        }
                    }
                }
                if(Fine&&!g.assemblingFacade){
                    float available=apron-outBy;
                    float bed=Min(.99f,available-.12f);
                    if(bed>.36f){
                        Top(cx,.091f,f-outBy-bed*.5f,span+.15f,bed,C(0x554538));
                        for(int p=0;p<7;p++){
                            float px=cx+(p/6f-.5f)*(span-.35f);
                            float pz=f-outBy-bed*(p%2==0?.59f:.36f);
                            uint salt=(uint)Hash(seed,582+p+10*j);
                            if(p%3==1)g.Blob(V(px,.39f,pz),V(.48f,.46f,.392f),C(p==1?0x466133:0x617538),salt);
                            else MappedArt.Tuft(g,V(px,.093f,pz),.39f+.066f*(salt%4),salt,true);
                        }
                    }
                }
            }
            if(floors==2){
                int n=w>=12?2:1;
                for(int i=0;i<n;i++)Sash(o,0,(i-(n-1)*.5f)*1.74f,pitch+1.59f,d*.5f,1.26f,1.53f,sash,1,461+i);
            }else if(!hip&&d>7.5f&&w>8.65f){
                int n=w>13?2:1;
                for(int i=0;i<n;i++){
                    float cx=x+(i-(n-1)*.5f)*2.51f;
                    float front=f+d*.105f;
                    float sill=h+rise*.205f;
                    float ht=Min(1.26f,rise*.518f);
                    B(cx,sill+ht*.5f-.11f,front+d*.19f,1.71f,ht+.22f,d*.38f,boards);
                    CrossRoof(cx,front,sill+ht,1.73f,Min(.63f,rise*.237f),d*.394f,slate,boards,rail);
                    Sash(V(cx,0,front),0,0,sill+ht*.48f,0,1.14f,ht*.78f,sash,2,761+i);
                }
            }
            if(!Fine)return true;
            float stack=x-hand*w*.238f;
            float sy=h+rise+.84f;
            B(stack,sy-1.39f,z+.52f,.838f,2.78f,.64f,brick);
            B(stack,sy-.15f,z+.52f,.938f,.12f,.76f,brick);
            B(stack,sy,z+.52f,1.04f,.16f,.84f,stone);
            for(int j=-1;j<=1;j+=2){
                var point=V(stack+j*.224f,sy+.08f,z+.52f);
                g.Cylinder(point,.138f,.388f,C(0x885439),9,.117f);
                g.Cylinder(point+Vector3.up*.33f,.16f,.084f,C(0x995e48),9);
                g.Cylinder(point+Vector3.up*.414f,.11f,.012f,C(0x262626),9);
            }
            Porch(x,f,Min(apron-.16f,2.12f),Min(4.3f,(offset-wing*.5f)*2-.21f),pitch,type,rail);
            return true;
        }

        Color32 FinishPaint(int rgb,byte tag)=>C(rgb,g.urbanSurfaces?tag:(byte)0);

        void Sash(Vector3 o,int face,float u,float mid,float r,float w,float h,Color32 joinery,int n,int id){
            Panel(o,face,u,mid,r+.052f,w+.21f,h+.16f,C(0x302e2b));
            if(!Fine){Panel(o,face,u,mid,r+.073f,w,h,C(0x435261));return;}
            var sill=C(0xc9beab);
            Trim(o,face,u,mid-h*.5f-.092f,r+.132f,w+.33f,.123f,.306f,sill);
            Trim(o,face,u,mid+h*.5f+.088f,r+.10f,w+.306f,.153f,.176f,sill);
            for(int i=0;i<n;i++){
                float center=u+((i+.5f)/n-.5f)*w;
                Window(o,face,center,mid,r+.064f,w/n-.024f,h,Pane(2000+id*11+i));
                Panel(o,face,center,mid+h*.211f,r+.086f,w/n,.052f,joinery);
            }
            for(int i=0;i<=n;i++){
                float at=u+w*(i/(float)n-.5f);
                Trim(o,face,at,mid,r+.096f,i==0||i==n?.09f:.073f,h+.087f,.11f,joinery);
            }
            for(int j=-1;j<=1;j+=2)
                Trim(o,face,u,mid+j*h*.5f,r+.093f,w,.067f,.108f,joinery);
        }
    }
}
