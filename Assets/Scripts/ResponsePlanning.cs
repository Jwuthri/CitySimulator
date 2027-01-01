using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Keep a location, never a pooled pin. Pins are rebuilt when the camera
        // moves, and a new day can resolve an issue during the comparison.
        int remedyLot=-1,remedySource=-1;
        Kind remedyKind;
        Layer remedyOrigin;
        int[] forecastSupply;
        int coverageGains,coverageLosses,coverageAtLot,coverageSites;
        bool hasCoverage;
        int watchResponse=-1,watchStation=-1,watchGap;
        Kind watchKind,watchUse;
        string responseNews;
        int newsAddress=-1;
        int fixRevision=-1,fixAfter,staffAfter;

        void ResetResponse(){
            remedyLot=remedySource=watchResponse=watchStation=newsAddress=-1;
            responseNews=null;
        }
        void LeaveResponse(){
            if(remedyLot<0)return;
            remedyLot=remedySource=-1;
            if(layer!=remedyOrigin){layer=remedyOrigin;RefreshMap();}
        }
        static int Shortfall(Tile t,Kind kind)=>Max(0,Catalog.ServiceDemand(t,kind)-t.coverage[kind-Kind.Waste]);

        void CompareResponse(int id,Kind kind){
            if(!Catalog.Response(kind)||id<0||Shortfall(tiles[id],kind)==0&&!(kind==Kind.Waste&&tiles[id].refuse>0))return;
            FollowAlert(id,BuildingIssue.Waste+(kind-Kind.Waste));
            PickTool(0);
            remedyOrigin=layer;
            InspectLot(id);profile=ProfilePage.Summary;
            remedyLot=id;remedyKind=kind;openIssues=null;
            if(kind==Kind.Waste)sim.PickupAt(id,out remedySource);
            else remedySource=ClosestStation(id,kind);
            fixRevision=-1;
            layer=Layer.Waste+(kind-Kind.Waste);
            RefreshMap();
            if(kind!=Kind.Waste)GoToLot(id,238);
        }
        int ClosestStation(int id,Kind kind){
            int best=-1,score=int.MaxValue;
            for(int j=0;j<sim.BuildingCount;j++){
                int source=sim.BuildingId(j);
                ref var station=ref tiles[source];
                if(station.kind!=kind)continue;
                int dx=2*(id%N-source%N+station.west)-station.Width+1;
                int dz=2*(id/N-source/N+station.south)-station.Depth+1;
                int range=Catalog.Reach(station,wallet.Outreach);
                int distance=dx*dx+dz*dz;
                if(station.group!=tiles[id].group)distance+=12000000;
                else if(!sim.ServiceRoute(source,id))distance+=6000000;
                if(!Catalog.InRange(dx,dz,range))distance+=4000000;
                if(distance<score){score=distance;best=source;}
            }
            return best;
        }
        string StationLimit(int source,int id){
            if(source<0)return "No facility in this city";
            var t=tiles[source];
            if(t.build>0)return "Under construction  ·  "+t.build+" days left";
            if(!t.connected)return "Needs a road connection";
            if(t.group!=tiles[id].group)return "On a separate road network";
            if(!sim.ServiceRoute(source,id))return "No vehicle route there and back";
            if(t.kind==Kind.Waste&&Catalog.Landfill(t)&&t.refuse>=Catalog.Storage(t))return "Storage full · divert waste";
            if(!t.power||!t.water)return !t.power?"Restore power to this facility":"Restore water to this facility";
            if(Catalog.Funding(t)==0)return "Reopen the facility in its budget";
            int dx=2*(id%N-source%N+t.west)-t.Width+1,dz=2*(id/N-source/N+t.south)-t.Depth+1;
            if(!Catalog.InRange(dx,dz,Catalog.Reach(t,wallet.Outreach)))return "Outside the current service radius";
            if(t.jobs<Catalog.JobCapacity(t))return $"Short of staff   ·   {t.jobs} / {Catalog.JobCapacity(t)} hired";
            if(Catalog.Funding(t)<100)return $"Staff budget limited to {Catalog.Funding(t)}%";
            return Catalog.ReadyCapacity(t)==t.coverage[t.kind-Kind.Waste]?"All available capacity is in use":"Check current coverage";
        }
        void ReturnToIssue(){
            int id=remedyLot;
            PickTool(0);
            if(id<0||!Zoned(tiles[id].kind))return;
            InspectLot(id);profile=ProfilePage.Summary;
            GoToLot(id,172);
            RestoreIssue(id);
        }
        void RestoreIssue(int id){
            ReadAlerts();
            foreach(var entry in problems)if(entry.lot==id){
                openIssues=new ProblemPin();openIssues.members.Add(entry);issueIndex=0;break;
            }
        }

        string yardHiring;
        readonly System.Collections.Generic.List<Citizen> yardCandidates=new();
        void ResponseOptions(){
            const float x=40,y=123;
            var lot=tiles[remedyLot];
            int gap=Shortfall(lot,remedyKind);
            LotCard(R(x-18,y-17,394,remedySource>=0?531:467));
            Txt(R(x,y,306,21),Names[(int)remedyKind].ToUpperInvariant()+"    /    "+Location(remedyLot),12,Gold,true);
            if(Sym(R(x+323,y,34,33),24,"Back to the building")){ReturnToIssue();return;}
            Txt(R(x,y+28,353,33),remedyKind==Kind.Waste?$"{gap} missed today · {lot.refuse:N0} waiting":gap==0?"This address is covered":$"{gap:N0} units without cover",20,White,true);
            int source=remedySource;
            Fill(R(x,y+75,357,124),Recess,10);
            Txt(R(x+13,y+83,328,23),source<0?"Existing facilities":"Existing facility   /   "+Location(source),14,Pearl,true);
            Txt(R(x+13,y+108,328,23),StationLimit(source,remedyLot),14,Gold,true);
            if(source>=0){
                Tile next=tiles[source];
                if(fixRevision!=sim.Revision){
                    fixRevision=sim.Revision;
                    forecastSupply??=new int[Count];
                    if(remedyKind==Kind.Waste){
                        sim.Candidates(source,false,yardCandidates);
                        if(yardCandidates.Count==0)sim.Candidates(source,true,yardCandidates);
                        if(yardCandidates.Count!=0){
                            var worker=yardCandidates[0];
                            var hire=next;hire.jobs++;
                            var model=new CollectionStudy(sim,N,wallet.Outreach){
                                candidate=(source,hire,sim.Frontage(source)),transferFrom=worker.Work
                            };
                            model.groups.Add(hire.group);model.Collect();
                            int served=lot.group==hire.group?model.Supply(remedyLot):lot.coverage.x;
                            string action=worker.Work<0?"Hire":"Transfer";
                            yardHiring=$"{action} {worker.Name} · {served} here · +{Money(Catalog.Upkeep(hire)-Catalog.Upkeep(next))}/mo";
                        }else yardHiring=next.jobs>=Catalog.JobCapacity(next)?"No funded vacancy · review budget or site":"No local hire · inspect staff for transfers";
                    }
                    Tile staffed=next;staffed.jobs=Catalog.JobCapacity(staffed);
                    sim.ProjectCoverage(source,staffed,forecastSupply,wallet.Outreach);
                    staffAfter=lot.group==staffed.group?forecastSupply[remedyLot]:lot.coverage[remedyKind-Kind.Waste];
                    if(staffed.quality<3)staffed.quality++;
                    staffed.jobs=Catalog.JobCapacity(staffed);
                    sim.ProjectCoverage(source,staffed,forecastSupply,wallet.Outreach);
                    fixAfter=lot.group==staffed.group?forecastSupply[remedyLot]:lot.coverage[remedyKind-Kind.Waste];
                }
                int need=Catalog.ServiceDemand(lot,remedyKind);
                Txt(R(x,y+433,355,24),$"At funded staffing     {staffAfter} / {need} covered here",14,Pearl,true);
                if(next.quality<3)
                    Txt(R(x,y+462,355,24),$"After expansion        {fixAfter} / {need} covered here",14,Mint,true);
                string gain="Fully expanded";
                if(next.quality<3){
                    int old=Catalog.Posts(next);next.quality++;
                    gain=$"Expand ${UpgradeCost(next):N0}   ·   +{(Catalog.Posts(next)-old)*Catalog.UnitsPerWorker(next.kind)} max";
                }
                Txt(R(x+13,y+146,211,34),gain,13,White,true);
                if(Button(R(x+229,y+145,115,35),"Inspect  ›")){
                    TrackResponse(source);
                    PickTool(0);InspectLot(source);profile=ProfilePage.Facts;GoToLot(source);
                    return;
                }
            }else Txt(R(x+13,y+145,332,32),"Choose a site on the same road network.",13,Pearl);
            Txt(R(x,y+210,350,23),"COMPARE NEW SITES    /    BASE SIZE",12,Gold,true);
            for(int i=1;i<=3;i++){
                var t=new Tile{kind=remedyKind,design=i,level=1};
                var r=R(x,y+238+(i-1)*53,357,48);
                ListRow(r);
                Txt(R(x+12,r.y+2,208,23),Catalog.Choice(t.kind,i),15,White,true);
                Txt(R(x+12,r.y+23,230,22),$"{Catalog.Posts(t)} staff   ·   {Catalog.Reach(t,wallet.Outreach)*Size} m reach",13,Pearl);
                Txt(R(x+212,r.y+2,130,23),$"${Catalog.Price(t):N0}",15,Mint,true,2);
                Txt(R(x+242,r.y+23,100,22),$"${Catalog.FullUpkeep(t):N0} / mo",12,Muted,true,2);
                if(Action(r,"Try this facility on the map")){
                    int id=remedyLot;var kind=remedyKind;
                    PickTool((int)kind);
                    design[tool]=i;preferredSize[tool]=Vector2Int.one;
                    remedyLot=id;remedyKind=kind;remedyOrigin=layer;
                    Preview();return;
                }
            }
            Txt(R(x,y+403,357,24),remedyKind==Kind.Waste&&source>=0?yardHiring:"Choose a design to test it before building.",13,Muted);
        }

        // Called during Preview(), never on an ordinary repaint.
        void ForecastService(){
            hasCoverage=false;
            if(!(SingleLot||FreeLot)||!Catalog.Response((Kind)tool)||problem!=null||brush.Count==0||hover<0)return;
            var station=ServicePreview();
            int id=station.parcel.Active?station.parcel.address:previewLot.Address;
            station.group=ServiceGroup(station,previewLot);
            station.connected=station.group!=0;
            station.power=station.water=true;
            station.jobs=Catalog.JobCapacity(station);
            forecastSupply??=new int[Count];
            int front=station.parcel.Active?station.parcel.street:sim.SiteFront(previewLot);
            sim.ProjectCoverage(id,station,forecastSupply,wallet.Outreach,front);
            int channel=station.kind-Kind.Waste;
            coverageGains=coverageLosses=coverageAtLot=coverageSites=0;
            hasCoverage=true;
            for(int j=0;j<sim.BuildingCount;j++){
                int address=sim.BuildingId(j);
                ref var lot=ref tiles[address];
                if(lot.group!=station.group||!Zoned(lot.kind))continue;
                int after=forecastSupply[address];
                if(address==remedyLot)coverageAtLot=after;
                int change=after-lot.coverage[channel];
                if(change==0)continue;
                if(change>0){coverageGains+=change;coverageSites++;}
                else coverageLosses-=change;
                ShadeSite(Footprint.At(address,lot),MapColor(change>0?0x58ffd0:0xff906a,lot));
            }
            if(remedyLot>=0){
                var t=tiles[remedyLot];
                if(station.group!=t.group)coverageAtLot=t.coverage[channel];
                ShadeSite(Footprint.At(remedyLot,t),MapColor(coverageAtLot>=Catalog.ServiceDemand(t,station.kind)?0x58ffd0:0xffba52,t));
            }
        }

        // Candidate search never edits the map. A utility district can contain several
        // vehicle networks. Require a return route and replay actual capacity order.
        int SuggestedStation(int target,Kind kind,int model){
            var lot=tiles[target];
            int route=sim.VehicleGroup(sim.Frontage(target));
            if(route==0)return -1;
            var plan=new Tile{kind=kind,design=model,level=1,connected=true,power=true,water=true,
                group=lot.group,departmentCut=wallet.DepartmentCut(kind)};
            plan.jobs=Catalog.JobCapacity(plan);
            sim.SiteSupply(lot.group,out int power,out int water);
            if(power<Catalog.PowerLoad(plan)||water<Catalog.WaterLoad(plan))return -1;
            int radius=Catalog.Reach(plan,wallet.Outreach),best=-1,bestGain=0;
            var supply=new int[Count];
            for(int r=1;r<=radius;r++)
            for(int z=-r;z<=r;z++)
            for(int x=-r;x<=r;x++){
                if(Max(Abs(x),Abs(z))!=r||x*x+z*z>radius*radius)continue;
                var b=new Footprint(target%N+x,target/N+z,1,1);
                if(CheckSite(b)!=null||sim.SiteGroup(b)!=lot.group)continue;
                int front=sim.SiteFront(b);
                if(sim.VehicleGroup(front)!=route||earth.grades.ContainsKey(b.Address))continue;
                sim.ProjectCoverage(b.Address,plan,supply,wallet.Outreach,front);
                int gain=supply[target]-lot.coverage[kind-Kind.Waste];
                if(gain<=bestGain)continue;
                bestGain=gain;best=b.Address;
                if(gain>=Shortfall(lot,kind))return best;
            }
            return best;
        }

        void CoverageCard(){
            float x=40,y=514;
            LotCard(R(x-18,y-16,472,remedyLot>=0?211:167));
            Txt(R(x,y,422,24),"IF FULLY STAFFED AND SUPPLIED",12,Gold,true);
            if(hasCoverage){
                var t=ServicePreview();int group=ServiceGroup(t,previewLot);
                sim.SiteSupply(group,out int power,out int water);
                Txt(R(x,y+31,430,29),$"+{coverageGains:N0} units   ·   {coverageSites:N0} sites gain   ·   {coverageLosses:N0} lost",17,Mint,true);
                int p=power-Catalog.PowerLoad(t),w=water-Catalog.WaterLoad(t);
                int district=sim.VehicleGroup(t.parcel.Active?t.parcel.street:sim.SiteFront(previewLot));
                Txt(R(x,y+65,432,24),group==0?"Disconnected from the road network":
                    district==0?"This facility needs a street open to vehicles":
                    $"Spare after opening     Power {p:+#;-#;0}    /    Water {w:+#;-#;0}",14,group==0||district==0||p<0||w<0?Rose:Pearl,true);
                Txt(R(x,y+94,430,24),$"{Catalog.JobCapacity(t)} posts   ·   ${wallet.Money-price:N0} left after construction",14,White);
                Txt(R(x,y+118,430,23),"Mint gains protection    /    Coral loses protection",13,Muted);
            }else{
                Txt(R(x,y+36,433,31),problem??"Point to a clear site near a street.",16,White,true);
                Txt(R(x,y+79,433,44),"The map shows current service until you pick a valid site.",14,Pearl);
            }
            if(remedyLot<0)return;
            var target=tiles[remedyLot];
            int need=Catalog.ServiceDemand(target,remedyKind);
            string covered=hasCoverage?$"{target.coverage[remedyKind-Kind.Waste]} → {coverageAtLot} / {need}":"Check this address";
            Txt(R(x,y+150,179,31),Location(remedyLot)+"  ·  "+covered,13,Gold,true);
            if(Button(R(x+180,y+148,115,34),"Find site")){
                int site=SuggestedStation(remedyLot,remedyKind,design[tool]);
                if(site<0)Notify(sim.VehicleGroup(sim.Frontage(remedyLot))==0?
                    "Restore vehicle access at "+Location(remedyLot):"No improving site with spare utilities in range");
                else{
                    preferredSize[tool]=Vector2Int.one;GoToLot(site,108);
                    Notify("Suggested site "+Location(site)+"   ·   Check the staffed forecast before buying");
                }
                return;
            }
            if(Button(R(x+301,y+148,138,34),"Compare fixes")){
                int id=remedyLot;var kind=remedyKind;CompareResponse(id,kind);
            }
        }

        void TrackResponse(int station){
            if(remedyLot<0)return;
            FollowAlert(remedyLot,BuildingIssue.Waste+(remedyKind-Kind.Waste));
            if(journal.Count>0&&journal[0].Service&&journal[0].Facility==remedyKind){
                var c=journal[0];
                c.station=station;
                int need=Catalog.ServiceDemand(tiles[remedyLot],remedyKind);
                int supplied=station==remedySource&&fixRevision==sim.Revision?staffAfter:hasCoverage?coverageAtLot:-1;
                if(c.lots[0]==remedyLot&&supplied>=0)c.projected=Max(0,need-supplied);
            }
            watchResponse=remedyLot;watchKind=remedyKind;watchStation=station;
            watchUse=tiles[remedyLot].kind;watchGap=Shortfall(tiles[remedyLot],watchKind);
            newsAddress=remedyLot;responseNews=null;
        }
        void CheckResponse(){
            if(watchResponse<0)return;
            var t=tiles[watchResponse];var facility=tiles[watchStation];
            if(t.kind!=watchUse||t.lotParent!=0||facility.kind!=watchKind){
                watchResponse=newsAddress=-1;responseNews=null;return;
            }
            int gap=Shortfall(t,watchKind);
            if(Catalog.ServiceDemand(t,watchKind)==0){watchResponse=newsAddress=-1;responseNews=null;return;}
            string state=gap==0?"Covered":facility.build>0?$"{facility.build} days to open":StationLimit(watchStation,watchResponse);
            responseNews=$"Gap {watchGap} → {gap}     {state}";
            if(gap!=watchGap){Notify(Names[(int)watchKind]+"   ·   "+Location(watchResponse)+"   /   "+responseNews);watchGap=gap;}
            if(gap==0)watchResponse=-1;
        }
    }
}
