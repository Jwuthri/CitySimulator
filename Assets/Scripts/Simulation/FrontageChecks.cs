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
            t.wings.site=default;t.wings.site.floors=3;
            for(int x=8;x<15;x++)t.wings.site[x,2]=SiteUse.Building;
            var sealedDoor=new ParkingLot(id,t,street,0);
            Check(sealedDoor.bays.Count==0&&sealedDoor.fromStreet==null,"Obstructed door without parking");
        }

        public static void Run()
        {
            CheckSiteAccess();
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
