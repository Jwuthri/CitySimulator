using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using K=Haven.Kind;

namespace Haven
{
    public static partial class Architecture
    {
        internal static int InteriorModelLevel(Tile tile)=>ModelLevel(tile);
    }

    internal sealed partial class FloorPlan
    {
        // A survey is evidence for the shell, not for a particular internal
        // partition. Keep the source contour alongside the usable floor plate.
        public Vector2[] Outline;
        public int[] Rings;
        public int MainWing;
        // Wings and WingFloors are shell data relative to the main wing.
        // Each preview owns its rooms and labels. Switching back to the main
        // wing restores the occupant's original assignment and pitch.
        FloorPlan primary,assigned;
        int[] order;
        float sourcePitch;
        public int WingCount=>order?.Length??1;
        public int WingIndex{get;private set;}
        public string PlanLabel=>Surveyed!=null?"Surveyed":Schematic?"Adapted fit":"Generated";
        public FloorPlan NextWing()=>ForWing((WingIndex+1)%WingCount);
        public FloorPlan ForWing(int index)
        {
            var main=primary??this;
            if((uint)index>=WingCount||index==0)return main;
            if(index==WingIndex)return this;
            if(main.assigned!=null&&main.assigned.WingIndex==index)return main.assigned;
            int wing=order[index];
            Rect body=Wings[wing];
            var p=(FloorPlan)main.MemberwiseClone();
            p.primary=main;p.assigned=null;p.WingIndex=index;p.platformShift=p.portal=0;
            p.Origin=main.World(new Vector3(body.center.x,0,body.center.y));
            p.Width=body.width;p.Depth=body.height;
            p.Pitch=sourcePitch;p.Floors=WingFloors[wing];p.Schematic=false;
            p.seed=unchecked(main.seed+wing*7919+3571);
            p.Stairs=p.Elevator=default;
            p.Layout(default,0);
            return p;
        }
        int Pick(int salt,int n)=>Haven.Lot.Hash(seed,salt)%n;

        void Measure(Tile t,float height)
        {
            Origin=Footprint.At(Lot,t).Center;
            bool sideways=RoundToInt(Yaw)%180!=0;
            float w=t.SiteWidth(RoundToInt(Yaw)),d=t.SiteDepth(RoundToInt(Yaw));
            if(Mapped&&RealRegion.Active&&Survey(RealRegion.Current))return;
            if(t.wings.Custom){Designed(t,w,d);return;}
            if(Architecture.CustomModel(t)&&!Architecture.Outdoor(t)){
                int floors=Architecture.Storeys(t);
                Pitch=Kind==K.Industry?5.2f+Max(0,t.level-1)*.64f:3.22f;
                float span=w-3,run=d-4,back=d*.5f-1.45f;
                float bar=run*(t.layout==0?.88f:t.layout==1?.51f:.44f);
                float side=span*(t.layout==1?.38f:.27f);
                portal=t.layout==1?side*.5f:0;
                var wings=new List<Rect>{new Rect(-span/2,back-bar,span,bar)};
                var levels=new List<int>{floors};
                for(int i=0;i<Min(2,t.layout);i++){
                    wings.Add(new Rect(i==0?-span/2:span/2-side,back-run,side,run-bar));
                    levels.Add(Max(1,floors-1));
                }
                SetWings(wings,levels,0);return;
            }
            if(Mapped){
                Schematic=true;
                float pitch=Kind==K.Industry?4.5f:Kind==K.Homes?3.12f:3.47f;
                int floors=Max(1,RoundToInt(height/pitch));
                Plate(12,11,0,0,floors,height>2?height/floors:pitch);return;
            }
            if(Architecture.Outdoor(t))Schematic=true;
            var plate=CompactPlate(t,seed);
            var body=plate.body;
            Plate(body.width,body.height,body.center.x,body.center.y,plate.floors,plate.pitch);
        }

        internal static (Rect body,int floors,float pitch) CompactPlate(Tile t,int seed){
            int Pick(int salt,int n)=>Haven.Lot.Hash(seed,salt)%n;
            bool Mixed=Catalog.Mixed(t);
            var Kind=t.kind;
            int design=t.design,income=t.income;
            (Rect,int,float) result=default;
            void Plate(float w,float d,float x,float z,int levels,float step)=>
                result=(new Rect(x-w*.5f,z-d*.5f,w,d),levels,step);
            // Match the procedural exterior's stateless design salts and
            // physical dimensions. Roof equipment is not an occupied level.
            int level=Architecture.InteriorModelLevel(t);
            float sy=t.lotWidth!=0&&t.design!=0&&!Mixed?1+.095f*Max(0,t.level-1):1;
            if(!Architecture.Civic(t) && Kind!=K.Industry && !(Kind==K.Homes&&level<=2) && Architecture.CanFinish(t)){
                var kit=new Haven.Lot(null,seed,level,design,income).Plate(t);
                Plate(kit.width,kit.depth,0,kit.z,kit.floors,kit.pitch*sy);
            }else if(Mixed){
                int floors=level*2+Pick(462,2)+1;
                Plate(14.36f,10.8f,0,.56f,floors,3.03f+1.42f/floors);
            }else if(Kind==K.Homes){
                if(Bay.World==1&&level==3)Plate(14.91f,11.82f,0,0,4+Pick(319,2),3.38f*sy);
                else if(Bay.World==4&&level<=2)Plate(15.11f,9.44f,0,1.03f,level+1,3.06f*sy);
                else if(Bay.World==2&&level<=2||Bay.World==3&&level==3){
                    bool west=Bay.World==2;
                    int salt=west?335:422;
                    Plate(west?13.35f:14.98f,10.4f,0,.72f,(west?2:3)+Max(Pick(salt,2),Pick(salt+1,2)),2.98f*sy);
                }else if(level<=2&&Architecture.CanFinish(t)&&!Architecture.CustomModel(t)&&!t.district.historic&&!t.retainShell){
                    // Vary the garden setback independently of the depth. Keep
                    // the door centred on the path and the east drive clear.
                    int form=Pick(13741,5);
                    float w=7.89f+form*.527f+.096f*Pick(13742,3);
                    float d=10.43f-form*.659f+.155f*Pick(13743,4);
                    float front=Min(-4.89f+.346f*Pick(13744,7),5.96f-d);
                    Plate(w,d,-.58f,front+d*.5f,level,3.04f*sy);
                }else if(level<=2)Plate(level==2?10.5f:8.6f+.55f*Pick(51,4),7.8f+.5f*Pick(52,4),
                    -.58f,.67f+Pick(53,3)*.26f,level,3.04f*sy);
                else{
                    int floors=(level==3?3+Pick(17,2):level==4?5+Pick(17,3):9+Pick(17,5))+(design==3?2:0);
                    Plate(11.3f+Pick(18,3)*.54f,10.25f+Pick(19,3)*.58f,0,.45f,floors,2.9f*sy);
                }
            }else if(Kind==K.Shops||Kind==K.Offices){
                if(level<=2)Plate(10.7f+.8f*Pick(731,3),9.7f,0,1.5f,level,(level==1?4.16f:3.625f)*sy);
                else if(level==3)Plate(12.43f,11,0,.86f,5+Pick(276,3),3.04f*sy);
                else Plate(11.98f,11.54f,0,.38f,level==5?15+Pick(591,9):8+Pick(591,5),3.34f*sy);
            }else if(Kind==K.School||Kind==K.Clinic){
                bool clinic=Kind==K.Clinic;
                if(design==1||design==3)Plate(design==3?12:10,9,0,1.7f,design==1?1:clinic?7:4,3.32f);
                else if(clinic)Plate(12.82f,10.42f,0,1.61f,4,3.28f);
                else Plate(13.39f,8.48f,0,2.34f,2,3.16f);
            }else if(Kind==K.Industry){
                bool tanks=design==3||design==0&&(level>=3||Pick(51,3)==1);
                Plate(tanks?9.18f:13.32f,10,tanks?-2.11f:0,2.1f,1,(3.62f+level*1.13f)*sy);
            }else{
                Plate(8,7,0,0,1,3.1f);
            }
            return result;
        }

        void Plate(float width,float depth,float x,float z,int floors,float pitch)
        {
            Width=width;Depth=depth;Pitch=pitch;Floors=floors;
            Origin+=Quaternion.Euler(0,Yaw,0)*new Vector3(x,0,z);
            Wings=new[]{new Rect(-width/2,-depth/2,width,depth)};
            WingFloors=new[]{floors};
        }

        void SetWings(List<Rect> wings,List<int> levels,int main)
        {
            MainWing=main;
            Rect body=wings[main];
            Plate(body.width,body.height,body.center.x,body.center.y,levels[main],Pitch);
            Wings=wings.ToArray();WingFloors=levels.ToArray();
            for(int i=0;i<Wings.Length;i++)Wings[i].position-=body.center;
            sourcePitch=Pitch;
            var browse=new List<int>{main};
            for(int i=0;i<Wings.Length;i++){
                if(i!=main)browse.Add(i);
            }
            order=browse.ToArray();
        }

        void Designed(Tile t,float width,float depth)
        {
            Pitch=WingPlan.Pitch(t.kind);
            var wings=new List<Rect>(t.wings.Count);
            var levels=new List<int>(t.wings.Count);
            for(int i=0;i<t.wings.Count;i++){
                var v=t.wings[i];
                wings.Add(v.Rect(width,depth));levels.Add(v.floors);
            }
            var yard=t.wings.site;
            // Convert painted extensions into nonoverlapping full rectangles.
            if(yard.Units>0)for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(!yard.Is(x,z,SiteUse.Building))continue;
                int right=x+1,end=z+1;
                while(yard.Is(right,z,SiteUse.Building))right++;
                while(end<16){
                    int k=x;while(k<right&&yard.Is(k,end,SiteUse.Building))k++;
                    if(k!=right)break;
                    end++;
                }
                for(int v=z;v<end;v++)for(int u=x;u<right;u++)yard[u,v]=SiteUse.Grass;
                var painted=new BuildingWing(x,z,right-x,end-z,yard.floors).Rect(width,depth);
                if(Min(painted.width,painted.height)<4.5f||painted.width*painted.height<34)continue;
                wings.Add(painted);
                levels.Add(yard.floors);
            }
            // The outdoor model exposes only this front wing's entrance.
            // Side wings and rear painted extensions have interior access.
            int main=0;
            Rect entry=t.wings.Entrance(width,depth);
            for(int i=1;i<t.wings.Count;i++)if(wings[i]==entry){main=i;break;}
            SetWings(wings,levels,main);
        }

        bool Survey(RealRegion source)
        {
            var district=source.regions[RealRegion.Chunk(Lot)];
            if(district==null)return false;
            MapFeature building=null;
            float best=0;
            foreach(var f in district){
                if(f.type!=1||f.tile!=Lot||f.points.Length<3)continue;
                var s=f.pickBounds.size;
                float score=Max(1,s.x-6)*Max(1,s.z-6)*Max(1,f.height-f.minHeight);
                if(f.apartments)score*=2;
                if(score<=best)continue;
                building=f;best=score;
            }
            if(building==null)return false;
            var points=building.points;
            Rings=building.rings??System.Array.Empty<int>();
            int n=Rings.Length>1?Rings[1]:points.Length;
            int face=0;float span=0,area=0;
            for(int i=0;i<n;i++){
                Vector3 a=points[i]-points[0],b=points[(i+1)%n]-points[0];
                area+=a.x*b.z-a.z*b.x;
                if((a-b).sqrMagnitude>span){face=i;span=(a-b).sqrMagnitude;}
            }
            if((uint)building.frontage<n)face=building.frontage;
            Vector3 edge=points[(face+1)%n]-points[face];
            if(area<0)edge=-edge;
            Yaw=Atan2(-edge.z,edge.x)*Rad2Deg;
            var q=Quaternion.Euler(0,-Yaw,0);
            Vector2 min=default,max=default;
            Outline=new Vector2[points.Length];
            for(int i=0;i<points.Length;i++){
                var local=q*(points[i]-points[0]);
                var p=Outline[i]=new Vector2(local.x,local.z);
                min=Vector2.Min(min,p);max=Vector2.Max(max,p);
            }
            // Largest occupied rectangular bay in a bounded local raster.
            // Holes and rear courts cannot accidentally become a main lobby.
            const int res=20;
            Vector2 cell=(max-min)/res;
            var filled=new bool[res*res];
            for(int z=0;z<res;z++)for(int x=0;x<res;x++){
                var sample=min+new Vector2((x+.5f)*cell.x,(z+.5f)*cell.y);
                filled[z*res+x]=ContainsSurvey(sample);
            }
            // Extract disjoint bays only inside this one building shell.
            // A hard six-bay cap and minimum annex area suppress survey
            // corners, antennae, facade projections and raster artifacts.
            int[] row=new int[res];
            var bays=new List<Rect>(6);
            var levels=new List<int>(6);
            float h=Max(2.76f,building.height);
            float target=Kind==K.Industry?4.65f:Kind==K.Homes?3.12f:3.5f;
            int floors=Clamp(RoundToInt(h/target),1,250);
            int minimum=1;
            for(int k=0;k<6;k++){
                System.Array.Clear(row,0,res);
                int count=0,ax=0,az=0,bx=0,bz=0;
                for(int z=0;z<res;z++)for(int x=0;x<res;x++){
                    row[x]=filled[z*res+x]?row[x]+1:0;
                    int low=row[x];
                    for(int j=x;j>=0&&low>0;j--){
                        low=Min(low,row[j]);
                        int size=low*(x-j+1);
                        if(size<=count||size<minimum)continue;
                        if(k>0&&((x-j+1)*cell.x<4.6f||low*cell.y<4.6f||size*cell.x*cell.y<35))continue;
                        count=size;ax=j;bx=x+1;az=z-low+1;bz=z+1;
                    }
                }
                if(count==0)break;
                if(k==0)minimum=Max(6,CeilToInt(count*.06f));
                bays.Add(new Rect(min.x+ax*cell.x,min.y+az*cell.y,(bx-ax)*cell.x,(bz-az)*cell.y));
                levels.Add(floors);
                for(int z=az;z<bz;z++)for(int x=ax;x<bx;x++)filled[z*res+x]=false;
            }
            if(bays.Count==0){
                bays.Add(Rect.MinMaxRect(min.x,min.y,max.x,max.y));levels.Add(floors);Schematic=true;
            }
            for(int j=0;j<Outline.Length;j++)Outline[j]-=bays[0].center;
            Origin=points[0];Pitch=h/floors;
            SetWings(bays,levels,0);
            return true;
        }

        bool ContainsSurvey(Vector2 point)
        {
            bool inside=false;
            for(int k=0;k<Max(1,Rings.Length);k++){
                int first=k==0?0:Rings[k],last=k+1<Rings.Length?Rings[k+1]:Outline.Length;
                Vector2 a=Outline[last-1];
                for(int i=first;i<last;i++){
                    var b=Outline[i];
                    if((a.y>point.y)!=(b.y>point.y)&&point.x<a.x+(point.y-a.y)*(b.x-a.x)/(b.y-a.y))inside=!inside;
                    a=b;
                }
            }
            return inside;
        }
    }
}
