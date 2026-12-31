using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Index once on opening and periodically while the overview is visible.
        readonly int[] destinations=new int[6],destinationCounts=new int[6];
        int highest,busiest,attraction,largestWorkforce;
        float nextOverview;
        static int DestinationGroup(Tile t)=>Catalog.Venue(t)?t.design-3:0;
        void IndexOverview(){
            nextOverview=Time.unscaledTime+2;
            highest=busiest=attraction=-1;largestWorkforce=0;
            float height=0;
            int fairground=-1,largestPark=0;
            // Keep the next stop for each category across periodic refreshes.
            for(int j=0;j<destinations.Length;j++){
                int id=destinations[j];
                if(id<0)continue;
                ref var t=ref tiles[id];
                if(t.kind!=Kind.Park||t.lotParent!=0||t.build>0||view.fair.Has(id)||DestinationGroup(t)!=j)destinations[j]=-1;
            }
            System.Array.Clear(destinationCounts,0,destinationCounts.Length);
            for(int i=0;i<Count;i++){
                ref var t=ref tiles[i];
                if(t.lotParent!=0||t.kind<Kind.Homes||t.build>0)continue;
                if(t.kind==Kind.Park){
                    if(view.fair.Has(i)){if(fairground<0)fairground=i;continue;}
                    int group=DestinationGroup(t);
                    destinationCounts[group]++;
                    if(destinations[group]<0)destinations[group]=i;
                    if(t.Area>largestPark){largestPark=t.Area;attraction=i;}
                }
                if(view.heights[i]>height && t.kind!=Kind.Park){highest=i;height=view.heights[i];}
                int jobs=Catalog.FilledJobs(t);
                if(jobs>largestWorkforce){busiest=i;largestWorkforce=jobs;}
            }
            if(fairground>=0)attraction=fairground;
        }
        void AerialView(){
            Home();
            goalTilt=56;
            goalDistance=Clamp(goalDistance*1.65f,1000,14000);
        }
        void ShowOverview(){
            Open(Panel.Overview);
            if(panel!=Panel.Overview)return;
            following=false;vessel=-1;
            AerialView();
            IndexOverview();
        }
        void VisitHighlight(int id){
            GoToLot(id,Max(145,view.heights[id]*2.8f));
            goalTilt=34;
        }
        void OverviewSheet(){
            if(Time.unscaledTime>=nextOverview)IndexOverview();
            float x=W-408,y=100;
            Card(R(x,y,386,594));
            x+=18;
            var s=sim.Stats;
            Txt(R(x,y+12,292,30),city+"   /   Overview",19,White,true);
            if(Sym(R(x+316,y+10,34,34),24,"Close overview")){Close();return;}
            void Stat(int j,string name,string value,Color color){
                float u=x+118*j;
                Fill(R(u,y+52,113,59),Soft,9);
                Txt(R(u+11,y+58,98,18),name,12,Muted,true);
                Txt(R(u+11,y+76,98,29),value,17,color,true);
            }
            Stat(0,"Residents / mo",Signed(s.PopulationChange),s.PopulationChange<0?Rose:Mint);
            Stat(1,"Transit riders",s.TransitRiders.ToString("N0"),White);
            Stat(2,"Park access",s.ParkCoverage+"%",Mint);
            Txt(R(x,y+124,272,23),"City highlights",16,White,true);
            if(Button(R(x+247,y+118,102,30),"Aerial view")){AerialView();}
            void Highlight(int row,int id,string title,string value){
                var r=R(x,y+155+row*36,350,34);
                if(id>=0&&r.Contains(mouseUI))Fill(r,Soft,7);
                Txt(R(x+5,r.y,155,34),title,14,Muted);
                Txt(R(x+156,r.y,167,34),id>=0?value:"—",14,White,true,2);
                if(id<0)return;
                Icon(27,x+338,r.center.y,15,Mint);
                if(Action(r,"Fly to "+title.ToLowerInvariant()))VisitHighlight(id);
            }
            Highlight(0,highest,"Tallest building",highest>=0?RoundToInt(view.heights[highest])+" m":"");
            Highlight(1,busiest,"Largest workplace",largestWorkforce.ToString("N0")+" workers");
            bool landmark=Bay.World>=1&&Bay.World<=4;
            int sight=landmark?WorldCities.Landmark(Bay.World):attraction;
            Highlight(2,sight,"Local attraction",landmark?LandmarkName:sight<0?"":view.fair.Has(sight)?"Fairground":Catalog.Venue(tiles[sight])?Catalog.Choice(Kind.Park,tiles[sight].design):"Park");
            Fill(R(x,y+270,350,1),Line);
            Txt(R(x,y+280,240,27),"Parks & venues",16,White,true);
            Txt(R(x+222,y+281,128,26),"Completed sites",12,Muted,false,2);
            for(int j=0;j<6;j++){
                int d=j==0?2:j+3;
                int n=destinationCounts[j];
                float top=y+312+37*j;
                string title=j==0?"Parks & courts":Catalog.Choice(Kind.Park,d);
                Txt(R(x+4,top,140,32),title,14,White,true);
                Txt(R(x+143,top,41,32),n.ToString(),14,n>0?Mint:Muted,true,2);
                if(n>0 && Button(R(x+196,top,71,31),j==0?"Visit":j==1?"Match":"Events")){
                    int id=destinations[j];
                    if(j==0)VisitHighlight(id);else OpenEvent(id);
                    if(n>1)for(int k=1;k<Count;k++){
                        int i=(id+k)%Count;
                        ref var t=ref tiles[i];
                        if(t.kind==Kind.Park&&t.build==0&&t.lotParent==0&&!view.fair.Has(i)&&DestinationGroup(t)==j){destinations[j]=i;break;}
                    }
                }
                if(Button(R(x+275,top,74,31),"Build")){
                    design[5]=d;preferredSize[5]=default;PickTool(5);return;
                }
            }
            if(Button(R(x,y+544,114,34),"City statistics"))Open(Panel.Census);
            if(Button(R(x+118,y+544,114,34),"City goals"))Open(Panel.Goals);
            if(Button(R(x+236,y+544,114,34),"City history"))OpenHistory();
        }
    }
}
