using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Partition contiguous paint into non-overlapping rectangles. Use the
    // identical packing pass for the HUD and for the finished parking stripes.
    public struct SitePatches
    {
        SiteGrid remaining;
        readonly float dx,dz;
        int cursor;
        bool fine;
        public SitePatches(SiteGrid grid,float width,float depth){
            remaining=grid;dx=(width-2)/16;dz=(depth-2)/16;cursor=0;fine=false;
        }
        public bool Next(SiteUse use,out Rect rect){
            if(cursor==0)fine=use==SiteUse.Building&&remaining.MissingQuarters>0;
            int n=fine?32:16;
            for(;cursor<n*n;cursor++){
                int x=cursor%n,z=cursor/n;
                if(fine?!remaining.BuiltAt(x,z):remaining[x,z]!=use)continue;
                int bestW=0,bestD=0,span=n-x;
                for(int j=z;j<n && span>0;j++){
                    int run=0;
                    while(run<span && (fine?remaining.BuiltAt(x+run,j):remaining[x+run,j]==use))run++;
                    span=run;
                    if(span*(j-z+1)>bestW*bestD){bestW=span;bestD=j-z+1;}
                }
                for(int j=z;j<z+bestD;j++)for(int i=x;i<x+bestW;i++){
                    if(fine)remaining.PaintQuarter(i,j,false);else remaining[i,j]=SiteUse.Grass;
                }
                float sx=fine?dx*.5f:dx,sz=fine?dz*.5f:dz;
                rect=new Rect((x-n/2)*sx,(z-n/2)*sz,bestW*sx,bestD*sz);
                cursor++;return true;
            }
            rect=default;return false;
        }
    }

    public readonly struct ParkingRows
    {
        public readonly int columns,rows;
        public readonly bool sideways;
        public readonly float width,depth;
        public const float Length=4.6f,MinWidth=2.45f,Aisle=4.2f;
        static int Rows(float d)=>FloorToInt(d/(Length*2+Aisle))*2+
            (d%(Length*2+Aisle)>=Length?1:0);
        public ParkingRows(Rect r,byte angle){
            int x=FloorToInt(r.width/MinWidth),z=FloorToInt(r.height/MinWidth);
            int a=Rows(r.width),b=Rows(r.height);
            sideways=angle==2 || angle==0 && z*a>x*b;
            width=sideways?r.height:r.width;depth=sideways?r.width:r.height;
            columns=sideways?z:x;rows=sideways?a:b;
        }
        public float Step=>Min(3.12f,width/columns);
        public float Offset(int i)=>(i-columns*.5f)*Step;
        public float SignFor(int row)=>rows==1 || (row&1)!=0?1:-1;
        public float RowZ(int row)=>rows==1?0:(row+.5f)*Length+
            (depth-rows*Length)/(rows/2)*((row+1)/2)-depth/2;
        public static int Count(SiteGrid grid,float w,float d){
            if(!grid.Active)return 0;
            var areas=new SitePatches(grid,w,d);
            int spots=0;
            while(areas.Next(SiteUse.Parking,out var rect)){
                var p=new ParkingRows(rect,grid.parkingAngle);spots+=p.columns*p.rows;
            }
            return spots;
        }
    }

    internal readonly partial struct Lot
    {
        void MotorCourt(Rect area,byte angle){
            var parking=new ParkingRows(area,angle);
            var origin=g.origin;float yaw=g.yaw;
            g.origin+=Quaternion.Euler(0,yaw,0)*V(area.center.x,0,area.center.y);
            if(parking.sideways)g.yaw+=90;
            float w=parking.width,d=parking.depth;
            Top(0,.078f,0,w,d,C(0x56606a));
            if(parking.columns>0 && parking.rows>0){
                float step=parking.Step;
                float edge=step*parking.columns*.5f;
                for(int row=0;row<parking.rows;row++){
                    float sign=parking.SignFor(row),z=parking.RowZ(row);
                    Top(0,.089f,z+sign*2.2f,edge*2,.12f,White);
                    for(int i=0;i<=parking.columns;i++){
                        float x=parking.Offset(i);
                        Top(Clamp(x,-edge+.06f,edge-.06f),.09f,z,.12f,4.45f,White);
                        if(i==parking.columns)break;
                        float cx=x+step/2;
                        if(Fine)B(cx,.163f,z+sign*2.06f,1.43f,.15f,.18f,Concrete);
                    }
                }
            }
            g.origin=origin;g.yaw=yaw;
        }
        internal static bool HasTree(in WingPlan plan,int seed,int x,int z,float dx,float dz,bool parcel){
            var item=plan.site.At(x,z);
            return item==PlantChoice.Auto?YardTree(seed,x,z,dx,dz)||parcel&&GardenTree(plan,seed,x,z,dx,dz):item==PlantChoice.Tree;
        }
        internal static bool YardTree(int seed,int x,int z,float dx,float dz)=>
            Min(dx,dz)>2.1f && Hash(seed,x+z*241+29)%10<2;
        // A deep rear garden may have narrow paint cells. Reserve a clear
        // grass patch for the crown and share the trunks with route planning.
        internal static bool GardenTree(in WingPlan plan,int seed,int x,int z,float dx,float dz){
            if((x!=2&&x!=13&&x!=8)||z!=14||Min(dx,dz)>2.1f||dz<1.15f||
                x==8&&(dx<1.04f||Hash(seed,14)%2==0))return false;
            for(int j=12;j<=15;j++)for(int i=x-2;i<=x+2;i++)
                if(plan.Owner(i,j)>=0||plan.site[i,j]!=SiteUse.Grass)return false;
            return true;
        }
        bool Cultivar(SiteGrid site,int x,int z,float px,float pz,float spacing,int tag){
            int choice=site.Variety(x,z);
            if(choice==0)return false;
            if(site.At(x,z)==PlantChoice.Tree){
                uint bits=Geo.Hash((uint)(seed+tag));
                uint roll=choice==1?3u:choice==2?83u:97u;
                bits=(((bits>>8)/100*100+roll)<<8)|(bits&255);
                MappedArt.Plant(g,new Vector3(px,.07f,pz),Clamp(spacing*2,2.4f,5.5f),bits,PlantingSite.Garden);
            }else if(site.At(x,z)==PlantChoice.Shrub){
                float r=Min(1,spacing*.43f);
                if(choice==1)B(px,.4f,pz,r,.7f,r,Hedge);
                else g.Blob(V(px,.08f+r*.44f,pz),V(r,r*.79f,r),choice==2?C(0x84997b):C(0xb55c62),(uint)Hash(seed,tag));
            }else return false;
            return true;
        }
        void PaintedYard(Tile t,float width,float depth,float pitch,Color32 wall,Color32 band,CurveParcel parcel){
            var plan=t.wings;
            var style=t.style;
            var grid=plan.site;
            float dx=(width-2)/16,dz=(depth-2)/16;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(parcel?.Editable(x,z)==false||plan.Owner(x,z)>=0 || grid[x,z]!=SiteUse.Grass)continue;
                float px=(x-7.5f)*dx,pz=(z-7.5f)*dz;
                int tag=x+z*241;
                Top(px,.069f,pz,dx,dz,Pick(tag,4)==0?C(0x99bf66):Lawn);
                var plant=grid.At(x,z);
                if(plant==PlantChoice.Clear)continue;
                if(Cultivar(grid,x,z,px,pz,Min(dx,dz),tag))continue;
                if(plant==PlantChoice.Tree)Tree(px,pz,Clamp(Min(dx,dz)*1.85f,2.4f,7),tag,.07f);
                else if(plant==PlantChoice.Shrub){
                    float r=Min(1.25f,Min(dx,dz)*.43f);
                    g.Blob(V(px,.08f+r*.44f,pz),V(r,r*.79f,r),C(0x538840),(uint)Hash(seed,tag));
                }
                else if(t.parcel.Active&&GardenTree(plan,seed,x,z,dx,dz))Tree(px,pz,4.35f+.33f*Pick(tag,5),tag,.07f);
                else if(YardTree(seed,x,z,dx,dz))Tree(px,pz,Min(5,Min(dx,dz)*1.18f),tag,.07f);
                else if(Fine && Pick(tag+57,13)==0)
                    MappedArt.Tuft(g,V(px,.07f,pz),Min(.52f,Min(dx,dz)*.41f),(uint)Hash(seed,tag+93),true);
            }
            var fields=new SitePatches(grid,width,depth);
            while(fields.Next(SiteUse.Parking,out var area)){
                if(t.kind!=Kind.Homes||t.wings.Tallest>2||Catalog.Mixed(t)||!AutomaticLowRise(t)||area.width>6.5f){
                    MotorCourt(area,grid.parkingAngle);
                    continue;
                }
                // Private drives keep their simulated spaces. The finish is
                // poured in slabs with edge restraints instead of stall paint.
                float cx=area.center.x,cz=area.center.y;
                Top(cx,.078f,cz,area.width,area.height,C(0xcac5b5));
                if(!Fine)continue;
                for(int side=-1;side<=1;side+=2){
                    Top(cx+side*(area.width*.5f-.079f),.087f,cz,.152f,area.height,C(0x726e63));
                    if(area.width>2.45f)Top(cx+side*.79f,.081f,cz,.39f,area.height,C(0xb7b3a8,4));
                }
                for(float at=area.yMin+2.3f;at<area.yMax-.14f;at+=2.3f)
                    Top(cx,.092f,at,area.width-.27f,.029f,C(0x716e67));
            }
            if(grid.Units==0)return;
            // Merge roof plates, then glaze only the exposed perimeter. A
            // painted L or courtyard has continuous walls and no internal trim.
            float h=grid.floors*pitch;
            var roofs=new SitePatches(grid,width,depth);
            while(roofs.Next(SiteUse.Building,out var roof)){
                if(style.roof!=RoofStyle.Auto){
                    StyledRoof(t,roof.center.x,roof.center.y,roof.width,roof.height,h+.15f,wall,band);
                    continue;
                }
                Top(roof.center.x,h+.15f,roof.center.y,roof.width,roof.height,Concrete);
                if(roof.width>5 && roof.height>4)Plant(roof.xMin+1.8f,h+.18f,roof.center.y);
                if(roof.width>11 && roof.height>5)Solar(roof.xMax-3,h+.20f,roof.center.y,1);
            }
            Rect entry=plan.HandDrawn?plan.Entrance(width,depth):default;
            int n=grid.MissingQuarters>0?32:16;
            if(n==32){dx*=.5f;dz*=.5f;}
            bool Wall(int x,int z)=>n==32?grid.BuiltAt(x,z):grid.Is(x,z,SiteUse.Building);
            for(int face=0;face<4;face++){
                bool alongX=face%2==0;
                int sideX=face==1?1:face==3?-1:0,sideZ=face==2?1:face==0?-1:0;
                for(int row=0;row<n;row++){
                    int start=-1;
                    for(int j=0;j<=n;j++){
                        int x=alongX?j:row,z=alongX?row:j;
                        if(Wall(x,z) && !Wall(x+sideX,z+sideZ)){
                            if(start<0)start=j;
                            continue;
                        }
                        if(start<0)continue;
                        float mid=(start+j)*.5f-n*.5f;
                        float span=(j-start)*(alongX?dx:dz);
                        var origin=V((alongX?mid:row-(n-1)*.5f+sideX*.5f)*dx,0,(alongX?row-(n-1)*.5f+sideZ*.5f:mid)*dz);
                        Panel(origin,face,0,(h+.16f)*.5f,0,span,h+.16f,wall);
                        Trim(origin,face,0,h+.20f,0,span+.08f,.27f,.18f,White);
                        for(int k=0;k<grid.floors;k++){
                            if(k==0&&plan.HandDrawn&&face==0&&Abs(origin.z-entry.yMin)<.01f&&Abs(origin.x-entry.center.x)<span*.5f){
                                float gap=Min(2.15f,entry.width*.35f)+.2f;
                                for(int side=-1;side<=1;side+=2){
                                    float length=span*.5f+(origin.x-entry.center.x)*side-gap;
                                    if(length>1.2f)Glaze(origin+Vector3.right*(side*(span-length)*.5f),face,0,length-.35f,.79f,1.76f,Max(1,RoundToInt(length/2.43f)),.78f,161);
                                }
                                continue;
                            }
                            var finish=style.Floor(k,grid.floors);
                            if(finish!=Facade.Auto){
                                StyledFloor(finish,origin,face,0,-span*.5f,span*.5f,k*pitch,pitch,161+k*11,band);
                                continue;
                            }
                            float bottom=k*pitch+.79f;
                            if(span>1.4f)Glaze(origin,face,0,span-.4f,bottom,1.76f,Max(1,RoundToInt(span/2.43f)),.78f,161+k*11);
                            else Window(origin,face,0,bottom+.88f,.03f,span*.59f,1.74f,Glass);
                            Trim(origin,face,0,bottom-.14f,.05f,span,.20f,.14f,band);
                        }
                        start=-1;
                    }
                }
            }
        }
    }
}
