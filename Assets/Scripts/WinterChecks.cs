using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Pure source checks also run in the weather player flight.
    internal static class WinterChecks
    {
        internal static int Run(){
            int count=0;
            void Check(bool ok,string name){
                if(!ok)throw new InvalidOperationException("Winter check failed "+name);
                count++;
            }
            var s=new SurfaceSeason();
            s.Advance(85500,0,1,0,0);
            s.Advance(87300,1,1,1,0);
            Check(s.snow>.35f&&s.snow<.39f&&s.water==0,"snow through midnight");
            var held=s;
            s.Advance(87300,0,0,0,1);
            Check(s.snow==held.snow&&s.water==0,"paused");
            s.Advance(87360,0,0,0,1);
            Check(s.snow>0&&s.snow<held.snow&&s.water>0,"thaw");
            s.Advance(99000,0,0,0,1);
            Check(s.snow==0,"melt");
            s.Advance(100800,1,0,1,0);
            Check(s.water>.85f,"rain");
            s.Advance(119800,0,0,0,1);
            Check(s.water<.01f,"drained");
            s.Advance(12,0,0,0,0);
            Check(s.water==0&&s.snow==0,"replay seek");
            Check(new CityState{pavement=held}.Copy().pavement.snow==held.snow,"snapshot");
            var route=new CleaningBook.Run{start=28200};
            Check(route.RouteTime(30005,true)==28205&&route.RouteTime(30005,false)==30005,"winter rotation");
            var ink=new SnowPrints();
            var f=Vector3.forward;
            ink.Begin(Vector3.zero,1,1,1,0);
            ink.Trace(45,Vector3.zero,f,true);
            ink.Begin(Vector3.zero,2,1,1,.2);
            ink.Trace(45,f*1.6f,f,true);
            Check(ink.steps==2&&ink.Read(new Vector3(.11f,0,.67f)).r>0,"alternating footfalls");
            ink.Trace(83,Vector3.zero,f,false,false,true);
            Check(ink.tyres>0&&ink.Read(new Vector3(.74f,0,-1.3f)).r>0,"tyres");
            Check(ink.blades>0&&ink.Read(f*2.4f).g>0&&ink.Read(new Vector3(1.45f,0,2.4f)).b>0,"plough and bank");
            ink.Begin(new Vector3(8,0,-9),3,1,1,.4);
            Check(ink.Read(f*2.4f).g>0,"scroll forward");
            ink.Begin(Vector3.zero,4,1,1,.6);
            Check(ink.Read(f*2.4f).g>0,"scroll back");
            ink.Begin(Vector3.zero,4,1,1,.7);
            Check(!ink.taking,"pause");
            ink.Begin(Vector3.zero,280,1,1,.8);
            Check(ink.Read(f*2.4f).g==0,"fresh snow");
            ink.Begin(Vector3.zero,281,1,1,1,true);
            ink.Trace(75,Vector3.zero,f,false);
            var tyre=new Vector3(.74f,0,-1.3f);
            Check(ink.Read(tyre).r>0,"wet tread");
            ink.Begin(new Vector3(-8,0,7),283,1,1,1.5,true);
            Check(ink.inspected>0&&ink.inspected<120&&ink.Read(tyre).r>0,"sparse wet tread fade after camera move");
            ink.Begin(Vector3.zero,291,1,1,2,true);
            Check(ink.Read(tyre).r==0,"rain refills tread");
            ink.Begin(Vector3.zero,293,1,1,3,true);
            Check(ink.inspected==0,"empty field skips pixel scan");
            var fast=held;var slow=held;
            fast.Advance(94500,0,0,0,1);
            for(int i=1;i<=120;i++)slow.Advance(87300+i*60,0,0,0,1);
            Check(fast.snow==0&&Abs(fast.water-slow.water)<.0001f,"melt and drain at any speed");
            var cover=new WeatherCover();
            cover.Begin(Vector3.zero,1,true);
            cover.Roof(Vector3.up*3,f,1,3);
            Check(cover.Under(Vector3.right*2)&&!cover.Under(f*2),"rotated shelter");
            for(int j=0;j<18;j++)cover.Umbrella(Vector3.right*j,.6f);
            Check(cover.UmbrellaCount==10&&cover.RoofCount==1,"reserve shelters");
            cover.Begin(Vector3.zero,.6f,true);
            for(int j=0;j<12;j++)cover.Umbrella(Vector3.right*j,.6f);
            Check(cover.UmbrellaCount==5&&cover.RoofCount==0,"reduce distant parasols");
            cover.Begin(Vector3.up*50,1,true);
            cover.Roof(Vector3.up*3,f,1,3);
            Check(!cover.Active&&cover.RoofCount==0,"map view");
            Check(ShopPose.LabelHand(0)==ShopPose.LabelHand(1)&&ShopPose.LabelHand(.5f).y>1.3f,"shelf pickup");
            Check(ShopPose.Tray(.5f).y<.85f&&ShopPose.Tray(1)==ShopPose.Tray(0),"tray placement");
            Check(ShopPose.WindowWalk(5,out var atRest)==1&&atRest==0&&
                ShopPose.WindowWalk(10,out var back)<1&&back<0,"pause and return");
            var bent=new CurveParcel{ring=new Vector2Int[]{new(0,0),new(450,78),new(900,0),
                new(900,1200),new(450,1280),new(0,1200)},fit=new ParcelFit{x=450,z=600,span=900,run=1200}};
            for(int i=0;i<=bent.Last;i++){
                var joint=Lot.WalkJoint(bent,i,.76f);
                Check(Lot.InApron(bent,joint)&&joint.z>bent.Point(i).z,"inside arc "+i);
            }
            Check(!Lot.InApron(bent,new Vector3(4.5f,0,.2f)),"outside concavity");
            var free=new CurveParcel{free=true,winding=-1,fit=bent.fit,ring=new Vector2Int[]{
                new(860,55),new(0,0),new(105,1100),new(800,900)}};
            for(int i=0;i<2;i++)Check(Lot.InApron(free,Lot.WalkJoint(free,i,.76f)),"clockwise inset "+i);
            var hand=MarketPose.Hand(.5f);
            Check(hand.y>1.3f&&hand.z<.4f&&MarketPose.Hand(0)==MarketPose.Hand(1),"produce inspection");
            Check(StreetDetailBudget.CrowdDistance(12*12,.48f,55)==1,"near camera protected");
            float far=StreetDetailBudget.CrowdDistance(100*100,1,55);
            Check(StreetDetailBudget.CrowdDistance(100*100,.48f,55)>far,"earlier distant proxy");
            Check(StreetDetailBudget.CrowdDistance(100*100,1,55)==far,"stable citizen distance");
            int recovery=0;
            float q=1;
            for(int j=0;j<100;j++)q=StreetDetailBudget.Advance(q,.013f,ref recovery);
            Check(Abs(q-.74f)<.01f,"adaptive street detail");
            for(int j=0;j<140;j++)q=StreetDetailBudget.Advance(q,.01f,ref recovery);
            Check(q==1,"detail restored");
            return count;
        }
    }
}
