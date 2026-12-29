#if UNITY_EDITOR
using System;
using static Haven.Grid;

namespace Haven
{
    // Run the preview, simulation, facing and walking checks on the same grid.
    public static class FrontageChecks
    {
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Residential frontage check failed. "+message);
        }

        static void CheckSiteAccess(){
            var box=new Footprint(50,59,3,3);
            int id=box.Address,street=Index(51,58);
            var t=box.SizeTile(new Tile{kind=Kind.Homes},id);
            t.wings[0]=new BuildingWing(8,3,7,5,3);
            t.wings.site.floors=3;t.wings.site.parkingAngle=2;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                if(t.wings.Owner(x,z)<0)t.wings.site[x,z]=x<6&&z>=3&&z<8?SiteUse.Parking:SiteUse.Paving;
            var open=new ParkingLot(id,t,street,0);
            Check(open.usable>0&&open.fromStreet!=null,"Open parking and entrance");
            for(int z=0;z<3;z++)for(int x=0;x<16;x++)t.wings.site[x,z]=SiteUse.Grass;
            var cut=new ParkingLot(id,t,street,0);
            Check(!open.Matches(street,0,t)&&cut.usable==0&&cut.noDrive==open.bays.Count&&
                !cut.driveway&&cut.fromStreet!=null,"Grass must stop cars, not pedestrians");
            Check(new SiteScore(open,null).access==30 && new SiteScore(cut,null).access==30,
                "A failed driveway should not reduce walking access.");
            t.wings.site=default;t.wings.site.floors=3;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)t.wings.site.PlantAt(x,z,PlantChoice.Clear);
            var bare=new SiteScore(new ParkingLot(id,t,street,0),null);
            for(int z=0;z<16;z++)for(int x=0;x<2;x++)t.wings.site.PlantAt(x,z,PlantChoice.Tree);
            var planted=new SiteScore(new ParkingLot(id,t,street,0),null);
            Check(bare.access==30 && planted.access==30 && bare.layout==planted.layout &&
                planted.Total-bare.Total==30 && planted.Mood>bare.Mood && planted.Mood<=3 &&
                planted.Value>bare.Value && planted.Value<=4,"Planting bonus without private bays");
            for(int x=8;x<15;x++)t.wings.site[x,2]=SiteUse.Building;
            var sealedDoor=new ParkingLot(id,t,street,0);
            Check(sealedDoor.bays.Count==0&&sealedDoor.fromStreet==null&&new SiteScore(sealedDoor,null).access==0,"Obstructed door without parking");
        }

        static void CheckOpenings(){
            const int n=N;
            var map=new Tile[n*n];
            for(int x=1;x<=17;x++)map[5*n+x].kind=Kind.Road;
            map[4*n+2].kind=Kind.Power;
            map[4*n+3].kind=Kind.Water;
            int first=6*n+2;
            var house=new Tile{kind=Kind.Homes,design=1,income=1};
            using var sim=new CitySim(map,n);
            sim.SetTax(0,40);
            var row=new System.Collections.Generic.Dictionary<int,ZoneDemand>();
            int fits=0;
            for(int i=0;i<9;i++){
                var state=sim.SurveyPermit(house,new Footprint(2+i,6,1,1),out _,out _,out _,row);
                if(state==Permit.Review)fits++;
                else Check(state==Permit.Size,"Row blocked by unexpected permit");
            }
            Check(fits>0&&fits<9,"Weak demand must limit the row");
            for(int i=0;i<9;i++)map[first+i]=house;
            map[first+9]=new Tile{kind=Kind.Homes,design=1,income=2};
            sim.Refresh();
            for(int i=0;i<9;i++)Check(sim.WaitingOn(first+i,out _)==(i<fits?Permit.Review:Permit.Size),"Row allocation changed");
            for(int i=0;i<9;i++){
                int id=first+i;
                var state=sim.Replacement(id,id,map[id].group,map[id],out int available);
                Check(available==sim.Openings(id)&&state==sim.WaitingOn(id,out _),"Revising a listing must not compete with itself");
            }
            Check(sim.WaitingOn(first+9,out _)==Permit.Review,"Unrelated market blocked");
            map[first+8].level=1;map[first+8].build=3;
            sim.Refresh();
            Check(sim.WaitingOn(first+fits-1,out _)==Permit.Size,"Construction should have priority");
        }

        static void CheckProgression(){
            var learner=new Citizen{Age=17,School=1,Work=-1};
            Career enrolled=default,waiting=default;
            for(int day=0;day<360;day++){
                learner.School=1;enrolled.Complete(learner);
                learner.School=-1;waiting.Complete(learner);
            }
            enrolled=UnityEngine.JsonUtility.FromJson<Career>(UnityEngine.JsonUtility.ToJson(enrolled));
            enrolled.Assign(Kind.Shops,18,7);waiting.Assign(Kind.Shops,18,7);
            Check(enrolled.Practice==10&&waiting.Practice==0,"First job attendance credit");
            enrolled.Assign(Kind.Offices,18,7);
            Check(enrolled.Practice==0,"No repeat credit on a new career");
            var state=new CityState{Tax=10};
            state.TaxOffsets.Offices=-3;
            var rates=state.Rates;
            Check(rates[4]==17&&rates[7]==17,"Existing office taxes");
            TaxBands basis=default;
            basis.AddBusiness(new Tile{kind=Kind.Offices},203);
            basis.AddBusiness(new Tile{kind=Kind.Homes,design=4,income=3},49);
            Check(basis.Offices==102&&basis.AdvancedOffices==101&&basis.AdvancedShops==49&&
                basis.Collect(rates).Total==(203*17+49*20)/200,"Mixed storefront and unrestricted tax rounding");
            using var sim=new CitySim(new Tile[256],16,state);
            sim.SetTax(7,18);
            Check(sim.State.Rates[7]==18&&sim.State.Rates[4]==17,"Independent advanced office rate");
        }

        public static void Run()
        {
            CheckSiteAccess();
            CheckOpenings();
            CheckProgression();
            Mayor.VerifyPlanningChanges();
            var map=new Tile[Count];
            var house=new Tile{kind=Kind.Homes,level=1};
            int rear=Index(53,52),host=rear+N,street=host+N;
            map[rear]=map[host]=house;
            map[street].kind=map[rear-N+1].kind=Kind.Road;
            var box=new Footprint(66,50,3,3);
            int edge=Index(69,52);
            map[edge].kind=Kind.Road;
            using var city=new CitySim(map,N);
            var plan=new Tile{kind=Kind.Homes};
            Check(city.SurveyPermit(plan,Footprint.At(rear,house),out _,out int front)==Permit.Road&&
                front<0&&city.Frontage(rear)<0,"A diagonal street or the front neighbor supplied access.");
            Check(city.SurveyPermit(plan,box,out _,out front)!=Permit.Road&&front==edge,
                "Preview missed a street at one end of a long edge.");
            box.Place(map,box.Address,house);
            city.Refresh();
            Check(city.Frontage(box.Address)==edge&&HomeFronts.Street(map,box.Address,box)==edge&&
                HomeFronts.Yaw(box,edge)==-90,"Facing and access disagree on a large lot.");

            // A well-supplied district must not mask an isolated street.
            map[edge+1].kind=Kind.Power;
            map[edge+2].kind=Kind.Road;
            map[edge+3].kind=Kind.Water;
            city.Refresh();
            var isolated=new UtilityRoom(city,map[box.Address].group);
            Check(city.Stats.WaterCapacity>city.Stats.WaterUsed&&isolated.waterLeft<0&&isolated.Residents==0,
                "Citywide surplus leaked across a gap.");
            map[edge+1]=new Tile{kind=Kind.Road};
            map[edge+2+N].kind=Kind.Power;
            city.Refresh();
            var linked=new UtilityRoom(city,map[box.Address].group);
            Check(linked.Residents>0&&linked.Residents%UtilityRoom.people==0&&map[box.Address].water,
                "New connection did not support whole homes.");

            HomeFronts.RetainHomes(map);
            city.Refresh();
            Check(city.Frontage(rear)==street&&HomeFronts.Rear(map[rear])&&map[host].walkEdges==2,
                "Legacy home has no reserved side passage.");
            var field=new WalkField(map,null);
            HomeFronts.Points(rear,0,out var door,out var bend,out var curb);
            Check(field.Doorstep(rear,street)==door&&field.Check(door,bend)&&field.Check(bend,curb),
                "The legacy path is blocked.");
            map[street]=default;
            city.Refresh();
            Check(city.Frontage(rear)<0&&map[host].walkEdges==0&&map[rear].walkEdges==0,
                "A passage still leads to a removed street.");
            map[rear-1].kind=Kind.Road;
            city.Refresh();
            Check(city.Frontage(rear)==rear-1&&!HomeFronts.Rear(map[rear]),"A new direct road was ignored.");
        }
    }
}
#endif
