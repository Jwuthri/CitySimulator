#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace Haven {
    public static partial class StreetChecks23 {
        public static void Reuse27(){
            Guard26();
            var host=new GameObject("Inactive reuse check");
            host.SetActive(false);
            try{host.AddComponent<Mayor>().ReuseChecks27();}
            finally{UnityEngine.Object.DestroyImmediate(host);}
        }
        public static void Check27(){
            Guard26();
            var h=new FrontageHistory();
            var row=new BlockSale{lots=new[]{0},fees=new[]{0},kind=Kind.Homes};
            var map=new[]{new Tile{kind=Kind.Homes,level=1,design=4,people=4,jobs=2}};
            h.Close(map,row,30);
            Require(!h.Known(30),"191 legacy baseline");
            map[0].people=0;h.Close(map,row,60);
            Require(h.events.Length==1&&h.events[0].Delta==0,"191 mixed jobs remain");
            var save=JsonUtility.FromJson<FrontageHistory>(JsonUtility.ToJson(h));
            map[0].jobs=0;save.Close(map,row,90);
            Require(save.events[^1].Delta==-Grid.Size&&h.snapshot[0].jobs==2,"191 vacancy after reload");
            map[0].people=3;save.Close(map,row,120);
            Require(save.events[^1].Label=="Reoccupied","191 later occupant");
            row.fees[0]=-1;save.Close(map,row,150);
            Require(save.events[^1].after.state==DoorState.Replaced,"191 address reused");
            for(int day=180;day<=870;day+=30)save.Close(map,row,day);
            Require(!save.Known(150)&&save.events.Length==0,"191 rolling history");
            Reuse27();
            CheckGeometry27();
            FrontageChecks.Run();
            CurveParcelChecks.Run();
            Debug.Log("Phase27 door history, roofs, finish masks, entrance and site checks passed");
        }
        static void CheckGeometry27(){
            int count=0;
            for(int x=50;x<80&&count<5;x++){
                var p=CurveParcel.Rectangle(new Vector2Int(x*16,1128),Vector2Int.right,Vector2Int.up,20,22,Grid.Index(x,70));
                Require(p.SurveyShape()==null,"196 survey");p.Assign(p.cells[0]);
                var t=p.Plan(new Tile{kind=Kind.Homes,design=2,level=1});
                if(p.fit.Width<=11||t.wings.Tallest>3||(p.FrontSeed/5)%5>=2)continue;
                var shape=p.Envelope(t);
                Require(shape!=null&&!shape.court&&shape.RoofSupported(),"196 roof plate");
                var painted=t.Finished(new BuildingStyle{wall=2});
                var restored=JsonUtility.FromJson<Tile>(JsonUtility.ToJson(painted));
                restored.parcel=p.fit;restored.style=painted.style;
                var surface=t;surface.shellSetback=t.ExistingSetback;surface.keepFront=true;surface.retainShell=true;
                var outline=p.Envelope(surface);
                Require(outline!=null&&outline.doorX==shape.doorX&&outline.doorZ==shape.doorZ&&
                    System.Linq.Enumerable.SequenceEqual(shape.roof,outline.roof),"194 surface moved walls");
                foreach(bool far in new[]{false,true}){
                    Vector3[] Roof(Tile tile){
                        var g=new Geo{low=far};
                        new Lot(g,311,1,tile.design).BlockBuilding(p.Envelope(tile),tile,false,p);
                        var mesh=g.Bake();
                        try{return Array.FindAll(mesh.vertices,v=>v.y>WingPlan.Pitch(t.kind)*t.wings.Tallest+.55f);}
                        finally{UnityEngine.Object.DestroyImmediate(mesh);}
                    }
                    var before=Roof(t);
                    Require(before.Length>0&&System.Linq.Enumerable.SequenceEqual(before,Roof(painted))&&
                        System.Linq.Enumerable.SequenceEqual(before,Roof(restored))&&
                        System.Linq.Enumerable.SequenceEqual(before,Roof(painted.Finished(default))),"196 ridge "+x+" far "+far);
                }
                count++;
            }
            Require(count==5,"196 samples "+count);
        }
        public static void All27(){
            Phase27();Check27();Check26();
        }
        public static void Phase27(){
            Guard26();
            var old=Bay.Generated;
            var host=new GameObject("Inactive street checks");
            host.SetActive(false);
            try{
                using var file=new StreamWriter(Path.Combine(Folder,"comparison.csv")){AutoFlush=true};
                file.WriteLine("layout,run,age,cost,road,area,firstOccupancy,cash,debt,occupiedMetres,vsWait,pop,employed,students,roadBill,land,operations,debtPaid,recurring,crew,hires,outages,missDays,growingDays,pile,emergency,residual,streak,firstPass");
                using var doors=new StreamWriter(Path.Combine(Folder,"doors.csv")){AutoFlush=true};
                doors.WriteLine("layout,run,age,row,id,use,status,metres,change,people,jobs,customers,households,stayed,displaced,action,spend,damage");
                var mayor=host.AddComponent<Mayor>();
                foreach(bool homes in new[]{false,true})mayor.FoundBranch26(homes,Folder,file,doors);
            }finally{Bay.Generated=old;UnityEngine.Object.DestroyImmediate(host);}
        }
    }
    public sealed partial class Mayor {
        internal void ReuseChecks27(){
            foreach(var use in new[]{Kind.Shops,Kind.Offices}){
                var map=new Tile[Grid.Count];
                for(int x=41;x<68;x++){
                    map[Grid.Index(x,58)]=new Tile{kind=Kind.Road,level=1};
                    if(x>=52)map[Grid.Index(x,57)]=new Tile{kind=Kind.Homes,level=1,design=1,people=3};
                }
                map[Grid.Index(42,57)]=new Tile{kind=Kind.Power,level=1};
                map[Grid.Index(43,57)]=new Tile{kind=Kind.Water,level=1};
                int id=Grid.Index(51,59);
                var p=CurveParcel.Rectangle(new Vector2Int(808,936),Vector2Int.right,Vector2Int.up,16,16,Grid.Index(51,58));
                p.streetLot=false;p.ring[2].x-=150;
                Verify26(p.SurveyShape()==null&&Curves.AttachShape(map,p),"195 corner survey");
                p.Assign(id);
                var plan=p.Plan(new Tile{kind=use,level=1,design=0,style=new BuildingStyle{trim=2}});
                map[id]=p.Measure(plan);ParcelBook.For(map).Add(map,p);
                var state=CityState.Founded();
                state.rows=new[]{new BlockSale{number=1,kind=use,lots=new[]{id},fees=new[]{0},saleDays=new[]{1}}};
                using var city=new CitySim(map,Grid.N,state);sim=city;earth=EarthField.For(map);
                var parking=new ParkingBook(city,null,null,null);
                var destination=new ParkingLot(id,plan,p.street,p.fit.yaw,p);
                parking.Queue(destination,default);parking.Queue(destination,default);
                parking.missedByAddress[id]=1;
                Verify26(parking.AtDoor(id)==(2,1)&&parking.AtDoor(id+1)==(0,0),"193 missed and absent visits");
                var sample=new BuildingStyle{trim=1,roof=RoofStyle.Solar,top=Facade.Ribbon};
                var group=new Dictionary<int,BuildingStyle>();
                for(int x=52;x<=56;x++){
                    int home=Grid.Index(x,57);
                    group[home]=BrushStyle(tiles[home].style,sample,FinishPart.Trim);
                }
                var painted=PaintFinishes(group);
                foreach(var item in painted.painted){
                    var t=tiles[item.id];
                    Verify26(t.style.trim==1&&t.style.roof==item.style.roof&&t.style.top==item.style.top,"197 trim isolation");
                }
                // This synthetic fixture starts with auto-hiring. Check a live
                // contract first, then use the normal staffing API for vacancy.
                if(city.TryWorker(id,0,out _))Verify26(PriceWork(id,Intervention.Convert).error!=null,"195 live contract");
                for(int i=0;city.TryWorker(id,0,out var employee);i++)
                    Verify26(i<128&&city.Dismiss(id,employee.Id),"195 vacancy setup");
                RestoreFinishes(painted);
                foreach(var item in painted.painted)Verify26(tiles[item.id].style.Key==item.style.Key&&tiles[item.id].keepFront==item.front,"197 grouped undo");
                var before=tiles[id];var bill=PriceWork(id,Intervention.Convert);
                Debug.Log($"Reuse27 {use} {bill.error??"eligible"} cost {bill.cost} jobs {before.people} power {before.power} water {before.water}");
                Verify26(bill.error==null&&bill.plan.kind!=use&&bill.cost>0&&bill.plan.wings.Same(before.wings)&&bill.plan.style.Key==before.style.Key,
                    "195 compatible "+use+" "+bill.error);
                var edit=new Edit{reuse=id,price=bill.cost};
                edit.ids.Add(id);edit.before.Add(before);
                tiles[id]=bill.plan;AccountEdit(edit,false);UpdateTitles(edit,false);city.Refresh();
                Verify26(Footprint.ValidMap(tiles)&&tiles[id].kind==bill.plan.kind&&tiles[id].parcel.Active,"195 post-edit survey");
                Verify26(wallet.rows[0].Use(0)==bill.plan.kind&&wallet.rows[0].fees[0]==0&&wallet.rows[0].saleDays[0]==1,"195 identity");
                tiles[id]=before;UpdateTitles(edit,true);AccountEdit(edit,true);city.Refresh();
                Verify26(wallet.rows[0].Use(0)==use&&wallet.rows[0].budget.direct==0,"195 undo");
                tiles[id].people=1;
                Verify26(PriceWork(id,Intervention.Convert).error!=null,"195 occupied conversion");
                tiles[id]=before;tiles[id].district.historic=true;
                Verify26(PriceWork(id,Intervention.Convert).error!=null,"195 historic conversion");
            }
        }
        sealed class DoorTrial {
            internal int target=-1,spend,last;
            internal string action="None";
            internal HashSet<(int,int)> initial=new();
        }
        // 0, 4 and 16 repeat the prior study. 5 and 6 replay four through
        // the same close before changing one site or just its colour.
        void Measure27(StreamWriter file,DoorTrial trial,string layout,int run,int day,int metres){
            int changeTotal=0;
            foreach(var row in wallet.rows){
                var h=row.frontage;
                Verify26(h.last==wallet.Day,"191 missing monthly reading");
                for(int k=0;k<row.lots.Length;k++){
                    int id=row.lots[k],change=0;
                    var a=h.snapshot[k];
                    foreach(var e in h.events)if(e.day==wallet.Day&&e.title==k)change=e.Delta;
                    changeTotal+=change;
                    int count=0,stayed=0,displaced=0;
                    if(a.use==Kind.Homes){
                        var q=sim.Property(id);
                        for(int i=0;i<q.Households;i++){
                            var family=sim.Account(q.Start+i);
                            if(family.Homeless){displaced++;continue;}
                            count++;
                            if(day==240)trial.initial.Add((id,family.Id));
                            if(trial.initial.Contains((id,family.Id)))stayed++;
                        }
                    }
                    int visits=sim.Report(id).LastMonth.Customers;
                    file.WriteLine($"{layout},{run},{day},{row.number},{id},{a.use},{a.state},{a.metres},{change},{a.people},{a.jobs},{visits},{count},{stayed},{displaced},{(id==trial.target?trial.action:"None")},{(id==trial.target?trial.spend:0)},{a.damage}");
                }
            }
            if(day>30)Verify26(metres-trial.last==changeTotal,"191 frontage reconciliation day "+day);
            trial.last=metres;
            if(day!=240||run!=5&&run!=6)return;
            var sites=wallet.rows[0].lots;
            if(run==6){
                int home=Array.Find(sites,id=>tiles[id].kind==Kind.Homes&&tiles[id].level>0&&tiles[id].build==0);
                Verify26(home>=0,"197 no finished home");
                var style=tiles[home].style;style.trim=(byte)(style.trim==1?2:1);
                sim.Restyle(home,style);trial.target=home;trial.action="Trim";return;
            }
            foreach(int id in sites){
                var t=tiles[id];
                if(t.kind!=Kind.Shops&&t.kind!=Kind.Industry)continue;
                foreach(var action in new[]{Intervention.Convert,Intervention.Reopen,Intervention.Repair}){
                    var q=PriceWork(id,action);
                    Debug.Log($"Trial27 {layout} {id} jobs {Catalog.FilledJobs(t)} {action} {q.error??"eligible"} cost {q.cost}");
                    if(q.error!=null||action==Intervention.Repair&&!t.condition.Active&&t.distress==0)continue;
                    var edit=new Edit{price=q.cost,reuse=action==Intervention.Convert?id:-1};
                    edit.before.Add(t);edit.ids.Add(id);
                    tiles[id]=q.plan;wallet.Money-=q.cost;wallet.editSpend+=q.cost;
                    AccountEdit(edit,false);UpdateTitles(edit,false);sim.Refresh();
                    trial.target=id;trial.spend=q.cost;trial.action=action.ToString();return;
                }
            }
        }
    }
}
#endif
