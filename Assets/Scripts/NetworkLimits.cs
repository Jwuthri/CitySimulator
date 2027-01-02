using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Spare supply is local to one street network. Quote whole, fully occupied
    // level-one homes using the same loads as the district census.
    internal readonly struct UtilityRoom
    {
        static readonly Tile home=new Tile{kind=Kind.Homes,level=1};
        internal static readonly int people=Catalog.Capacity(home),electric=Catalog.PowerLoad(home),water=Catalog.WaterLoad(home);
        internal readonly int powerLeft,waterLeft;
        internal readonly bool linked;
        internal UtilityRoom(CitySim sim,int group){
            linked=group!=0;
            sim.SiteSupply(group,out powerLeft,out waterLeft);
        }
        internal int PowerHomes=>powerLeft/electric;
        internal int WaterHomes=>waterLeft/water;
        internal int Residents=>linked?Max(0,Min(PowerHomes,WaterHomes))*people:0;
        internal bool PowerLimits=>powerLeft*water<=waterLeft*electric;
        internal string Constraint=>!linked?"No street connection":powerLeft<0&&waterLeft<0?"Both utilities short":
            PowerLimits?"Power limits growth":"Water limits growth";
        internal static string Basis=>$"Full {people}-person homes · {electric} power + {water} water each";
    }

    public sealed partial class Mayor
    {
        CitySim limitCity;
        int limitRevision=-1;
        readonly int[] bottleneck=new int[13],margin=new int[13];
        readonly int[] servedUnits=new int[3],neededUnits=new int[3];

        // Share one scan across the map buttons, utility gauges and focus actions.
        void ReadLimits(){
            if(limitCity==sim && limitRevision==sim.Revision)return;
            limitCity=sim;limitRevision=sim.Revision;
            System.Array.Fill(bottleneck,-1);System.Array.Fill(margin,int.MaxValue);
            System.Array.Clear(servedUnits,0,3);System.Array.Clear(neededUnits,0,3);
            void RecordLimit(Layer mode,int id,int spare){
                int k=(int)mode;
                if(spare>=margin[k])return;
                margin[k]=spare;bottleneck[k]=id;
            }
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);
                ref var t=ref tiles[id];
                if(t.build>0)continue;
                if(t.kind==Kind.School||t.kind==Kind.Clinic)
                    RecordLimit(t.kind==Kind.School?Layer.Education:Layer.Health,id,t.jobs-Catalog.Posts(t));
                if(!Zoned(t.kind))continue;
                var room=new UtilityRoom(sim,t.group);
                RecordLimit(Layer.Power,id,room.linked?room.powerLeft:-Catalog.PowerLoad(t)-1);
                RecordLimit(Layer.Water,id,room.linked?room.waterLeft:-Catalog.WaterLoad(t)-1);
                if(t.level==0)continue;
                for(int k=0;k<3;k++){
                    neededUnits[k]+=Catalog.ServiceDemand(t,(Kind)((int)Kind.Waste+k));
                    servedUnits[k]+=t.coverage[k];
                }
            }
        }

        static bool Utility(Layer mode)=>mode==Layer.Power||mode==Layer.Water;
        static bool Care(Layer mode)=>mode==Layer.Education||mode==Layer.Health;
        void LayerGauge(Layer mode,Rect r){
            if(mode==Layer.Natural||mode==Layer.Zones)return;
            var s=sim.Stats;
            int k=(int)mode;
            int score;
            string note;
            if(Utility(mode)){
                if(bottleneck[k]<0)return;
                int spare=margin[k];
                var t=tiles[bottleneck[k]];
                score=t.group==0||spare<0?0:spare<(mode==Layer.Power?UtilityRoom.electric:UtilityRoom.water)?50:100;
                note=t.group==0?"No road connection":$"{spare:+0;-0;0} spare on tightest network";
            }else if(mode>=Layer.Waste){
                int i=mode-Layer.Waste;
                if(neededUnits[i]==0)return;
                score=100*servedUnits[i]/neededUnits[i];note=score+"% served";
            }else{
                if(s.Population==0&&mode!=Layer.Traffic)return;
                score=mode switch{
                    Layer.Value=>s.LandValue,Layer.Traffic=>100-s.Traffic,Layer.Pollution=>100-s.Pollution,
                    Layer.Health=>s.HealthCoverage,Layer.Education=>s.EducationCoverage,_=>s.ParkCoverage
                };
                note=mode==Layer.Value?$"Land value {score}/100":mode==Layer.Traffic?$"Traffic {s.Traffic}%":
                    mode==Layer.Pollution?$"Pollution {s.Pollution}%":score+"% resident coverage";
                if(Care(mode)&&margin[k]<0){note+=" · staff gap";score=Min(score,75);}
            }
            var dot=R(r.xMax-17,r.y+15,8,8);
            Fill(R(dot.x-2,dot.y-2,12,12),Ink,6);
            Fill(dot,score>=90?Mint:score>=50?Gold:Rose,4);
            if(r.Contains(mouseUI))tip=note;
        }

        void FocusLimit(int id){
            goal=Pos(id%N,id/N);
            if(RealRegion.Active && tiles[id].mapped){
                var location=RealRegion.Current.centers[id];
                goal=new Vector3(location.x,0,location.y);
            }
            goalDistance=Min(225,Max(130,goalDistance));goalTilt=Max(60,goalTilt);
        }
        int educationView=1;
        void OutcomeCard(float x,float y,int id){
            var s=sim.Stats;
            bool school=layer==Layer.Education;
            LotCard(R(x,y,316,260));
            x+=16;y+=10;
            Txt(R(x,y,284,26),school?"School access":"Clinic access",17,White,true);
            Txt(R(x,y+30,284,23),$"{(school?s.EducationCoverage:s.HealthCoverage)}% of residents in reach",14,Muted);
            Txt(R(x,y+54,284,23),school?$"{s.Students:N0} / {s.SchoolAge:N0} children enrolled":
                s.Population>0?$"Mean resident health   {s.MeanHealth} / 100":"No resident health data",15,Mint,true);
            Fill(R(x,y+84,284,1),Line);
            if(id>=0){
                var t=tiles[id];var report=sim.Report(id);
                Txt(R(x,y+92,284,22),$"{(school?"School":"Clinic")} {Location(id)}   ·   {t.jobs}/{Catalog.Posts(t)} staff",14,
                    t.jobs<Catalog.Posts(t)?Gold:White,true);
                Txt(R(x,y+115,284,22),school?$"{report.Enrollment} enrolled   ·   {report.TurnedAway} turned away":
                    $"{report.Today.Starts} visits   ·   {report.AverageWait} min mean wait",13,White);
                if(Button(R(x,y+142,284,32),t.jobs<Catalog.Posts(t)?"Find staff gap  ›":"Locate facility  ›"))FocusLimit(id);
            }else Txt(R(x,y+96,284,23),school?"No completed school":"No completed clinic",14,Gold);
            if(school){
                Txt(R(x,y+182,284,21),$"{sim.CityLessons().outside:N0} children outside reach",13,Muted);
                for(int i=0;i<3;i++)if(Button(R(x+96*i,y+205,92,32),i==0?"Reach":i==1?"Staff":"Lessons",educationView==i)){
                    educationView=i;plainLayer[(int)layer]=i==0;columnsDirty=true;markedObservation=-1;RefreshMap();
                }
                return;
            }
            Txt(R(x,y+182,284,21),"CITYWIDE   /   WORK AND TRAVEL",11,Muted,true);
            void Insight(float left,Layer mode,string label){
                if(!Button(R(left,y+205,138,32),label))return;
                extraLayers=true;layer=mode;RefreshMap();
            }
            Insight(x,Layer.Employment,s.Adults>0?$"{100L*s.Employed/s.Adults}% employed":"Employment");
            Insight(x+146,Layer.Duration,s.Employed+s.Students>0?$"{s.AverageCommute} min commute":"Travel time");
        }
        void NetworkCard(float x,float y,int id,bool planning){
            var room=new UtilityRoom(sim,tiles[id].group);
            LotCard(R(x,y,316,planning?157:203));
            x+=16;y+=10;
            Txt(R(x,y,284,23),(planning?"Local network":Layers[(int)layer]+" bottleneck")+"   ·   "+Location(id),14,White,true);
            void Row(float top,string name,int spare,int homes){
                Txt(R(x,top,77,23),name,13,Muted);
                Txt(R(x+77,top,207,23),!room.linked?"Disconnected":spare<0?$"{-spare:N0} units short":
                    $"{spare:N0} spare   ·   +{homes*UtilityRoom.people:N0} people",13,room.linked&&spare>=0?White:Rose,true,2);
            }
            Row(y+28,"Power",room.powerLeft,room.PowerHomes);
            Row(y+52,"Water",room.waterLeft,room.WaterHomes);
            Fill(R(x,y+81,284,1),Line);
            Txt(R(x,y+86,284,24),$"+{room.Residents:N0} people   ·   "+room.Constraint,14,room.Residents>0?Mint:Gold,true);
            Txt(R(x,y+111,284,23),UtilityRoom.Basis,12,Muted);
            if(!planning&&Button(R(x,y+143,284,33),"Locate network  ›"))FocusLimit(id);
        }
    }
}
