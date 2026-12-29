using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        // A private Port Azure run, including actual IMGUI interactions. All
        // mutations below belong to this diagnostic process and its temp save.
        IEnumerator StreetSurveyFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string title){
                if(ok)Debug.Log("Survey passed "+title);
                else Debug.LogError("Survey failed "+title);
            }
            void Look(int id,float range,float pitch=38,float yaw=-23){
                focus=goal=Pos(id%N,id/N)+Vector3.up*5;
                tilt=goalTilt=pitch;angle=goalAngle=yaw;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            SetSpeed(0);cycle=hideUI=false;clock=10.5f;localTime=7.92f;
            int a=-1,b=-1,school=-1,curved=-1;
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);var t=tiles[id];
                if(!CardLot(id)||t.build>0)continue;
                if(t.kind==Kind.School)school=id;
                if(t.kind==Kind.Shops&&!Catalog.Office(t)){
                    if(t.parcel.Active&&(curved<0||t.parcel.Width>tiles[curved].parcel.Width))curved=id;
                    if(a<0)a=id;
                    else if(b<0||(SearchPosition(id)-SearchPosition(a)).sqrMagnitude<(SearchPosition(b)-SearchPosition(a)).sqrMagnitude)b=id;
                }
            }
            Check(a>=0&&b>=0&&school>=0,"two open shops and a school");
            if(a<0||b<0||school<0)yield break;
            Look(a,155);yield return null;
            StreetCard(a);
            var box=AddressRect(0,a);
            yield return Press(box.x+145,box.y+68);
            yield return Press(box.x+240,box.y+25);
            Check(ShowingCards&&compareLot==a&&addressTab==1,"pin retains the Activity tab");
            StreetCard(b);
            var prior=focus;
            yield return photo("SurveyCards");
            Check(ShowingCards&&compareLot==a&&selected==b&&addressTab==1,"two persistent addresses");
            var rhs=AddressRect(0,b);var lhs=AddressRect(1,a);
            Check(!rhs.Overlaps(lhs)&&rhs.y==lhs.y,"pinned and selected cards align");
            yield return Press(rhs.x+155,rhs.y+283);
            Check(panel==Panel.Layers&&layer==Layer.Employment,"employment button opens the map");
            yield return photo("SurveyJobs");
            Check(observations.Count>0&&observations.TrueForAll(o=>insights[o.id].Score(layer)==o.value),"employed adults and workplace columns match records");
            yield return Press(343,129);
            Check(ShowingCards&&selected==b&&compareLot==a&&addressTab==1&&focus==prior,"map returns to both addresses and camera");
            yield return Press(lhs.x+265,lhs.y+68);
            var near=NearbyTransit(b);
            Check(addressTab==2&&near.line>=0&&near.stop>=0&&near.metres>0,"shared Access tab shows scheduled service");
            yield return photo("SurveyAccess");
            if(near.line>=0){
                yield return Press(rhs.x+145,rhs.y+176);
                Check(panel==Panel.Buses||panel==Panel.Metro||panel==Panel.Rail,"open the nearest scheduled line");
            }
            Close();compareLot=-1;noticeEnd=0;
            var balance=new ConstructionDemand();
            var openHome=new Tile{kind=Kind.Homes,level=1,connected=true,power=true,water=true};
            var newOffice=new Tile{kind=Kind.Offices,level=5,build=10};
            var unfunded=new Tile{kind=Kind.Shops,level=0};
            balance.AddSupply(openHome);balance.AddSupply(unfunded);balance.AddSupply(newOffice);balance.Balance(0);
            Check(balance.supply.x==Catalog.Capacity(openHome)&&balance.supply.z==0&&balance.building.z==Catalog.JobCapacity(newOffice)&&
                balance.building.y==0,"funded construction separated from vacancies and vacant land");
            Check(balance.Gap.z==-16&&balance.PlannedGap.z==Catalog.JobCapacity(newOffice)-16&&balance.plannedTarget.x>balance.target.x,
                "signed supply gaps and housing target respond to planned jobs");
            yield return Press(DialKey(0));yield return Press(220,BarTop-457);
            Check(demandPinned&&supplyTab,"open supply comparison");
            yield return Press(126,BarTop-292);
            Check(demandFocus==2,"compare office vacancies");
            yield return photo("SurveySupply");
            yield return Press(126,BarTop-102);
            Check(panel==Panel.Layers&&layer==Layer.Power,"supply comparison opens utility map");
            DismissLayers();Close();supplyTab=false;
            Look(Index(54,56),376);
            yield return null;
            Check(AuditFrontages(),"model audit reached supplied and generated geometry");
            Look(school,238);CardLayer(Layer.Education);
            yield return photo("SurveySchool");
            Check(observations.Exists(o=>o.id==school&&o.value==100*tiles[school].jobs/Max(1,Catalog.Posts(tiles[school]))),"school staff ratio");
            var at=cam.WorldToScreenPoint(SearchPosition(school));
            int hit=PickObservation(at);
            Check(hit>=0&&observations[hit].id==school,"school pick resolves the right address");
            Look(school,1100);yield return null;yield return null;
            Check(observations.Count==0&&Shader.GetGlobalFloat("_ColumnActive")==0,"city scale keeps the lot colors");
            Look(school,238);yield return null;yield return null;
            Check(observations.Count>0,"returning to the street restores columns");
            Look(Index(54,56),376);
            layer=Layer.Noise;extraLayers=true;RefreshMap();yield return photo("SurveyNoise");
            Check(fieldCount>0&&fieldCount==insights.Count&&Shader.GetGlobalFloat("_FieldActive")==1,"noise field address count");
            layer=Layer.Pollution;extraLayers=false;RefreshMap();yield return photo("SurveyAir");
            Check(fieldCount>0&&fieldTexture.filterMode==FilterMode.Bilinear,"continuous pollution field");
            yield return Press(W*.5f-195,BarTop-126);
            Check(!LayerArt,"lot-only toggle");
            yield return Press(W*.5f-195,BarTop-126);
            Check(LayerArt,"restore field");
            Look(Index(54,56),170);layer=Layer.Traffic;RefreshMap();SetSpeed(1);
            for(int j=0;j<36;j++)yield return null;
            yield return photo("SurveyFlow");
            Check(observations.Count>0&&observations.Count<=traffic.LaneSamples&&observations.TrueForAll(o=>o.value>=0&&o.value<=100),"flow from sampled drivers");
            bool picked=false;
            for(int i=0;i<observations.Count&&!picked;i++){
                var o=observations[i];var pixel=cam.WorldToScreenPoint((o.from+o.to)*.5f);
                if(pixel.z<=0||pixel.x<0||pixel.x>Screen.width||pixel.y<0||pixel.y>Screen.height)continue;
                int index=PickObservation(pixel);
                picked=index>=0&&observations[index].id==o.id&&observations[index].value==o.value;
            }
            Check(picked,"lane hover resolves a measured vehicle");
            motion=false;yield return photo("SurveyArrows");
            Check(observations.Count==directionBins.Count,"reduced motion one arrow per approach");
            motion=true;SetSpeed(0);DismissLayers();
            Check(Shader.GetGlobalFloat("_FieldActive")==0,"ordinary map has no field");
            for(int i=0;i<4;i++){
                var n=Quaternion.Euler(0,i*90,0)*Vector3.left;
                Check(Vector3.Dot(n,Lot.SocketNormal(n*3,i*90))>.999f,"stored orientation "+i);
            }
            Check(Lot.SocketNormal(Vector3.right*3,0).x>.99f,"inward socket is corrected");
            var clinic=new Tile{kind=Kind.Clinic,level=1,power=true,jobs=3};
            var staff=new Operations{Crew=new Workforce{Day=1,Night=1,Evening=1}};
            var lit=HarborView.WindowLight(clinic,staff);
            Check(lit.r==7&&lit.a>161,"three clinic shifts reach the renderer");
            clinic.power=false;
            Check(HarborView.WindowLight(clinic,staff).a==161,"unpowered clinic has zero lit fraction");
            clinic.mapped=true;
            Check(HarborView.WindowLight(clinic,staff).a==0&&!CanStyle(clinic),"mapped architecture bypasses managed windows");
            int house=Array.FindIndex(tiles,t=>t.kind==Kind.Homes&&t.level==3&&t.lotParent==0&&t.power&&t.people>0&&!Catalog.Mixed(t)&&t.Area>1);
            Check(house>=0&&HarborView.WindowLight(tiles[house],default).a>1,"multi-lot homes participate in lighting");
            hideUI=true;
            int street=curved>=0?curved:a;
            var sign=Lot.TradeName(tiles[street],StyleSeed(street%N,street/N));
            var frontage=tiles[street].parcel;
            if(curved>=0){
                var site=ParcelBook.For(tiles).sites[street];
                var forward=Quaternion.Euler(0,site.fit.yaw,0)*Vector3.forward;
                focus=goal=site.Portal+forward*3+Vector3.up*3.4f;
                tilt=goalTilt=9;angle=goalAngle=site.fit.yaw-18;distance=goalDistance=18;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }else Look(street,34,15,view.LotFacing(street,tiles[street])-21);
            Debug.Log($"Survey retail {street} {sign} width {frontage.Width} yaw {frontage.yaw} shifts {sim.Report(street).firstShift} to {sim.Report(street).lastShift}");
            var shift=sim.Report(street);
            Check(shift.firstShift<shift.lastShift&&Transit.Shutter(tiles[street],shift,shift.firstShift*.25f)==0&&
                  Transit.Shutter(tiles[street],shift,shift.lastShift*.25f)==1,"retail lights and shutters share staffed hours");
            yield return photo("SurveyRetail");
            clock=17.5f;yield return photo("SurveyDusk");
            yield return SurveyTiming("retail at dusk");
            clock=22;yield return photo("SurveyNight");
            if(house>=0){Look(house,48,20,view.LotFacing(house,tiles[house])-24);yield return photo("SurveyHomes");}
            clock=10.5f;hideUI=false;Look(Index(54,56),295);
            hideUI=true;clock=17.5f;yield return SurveyTiming("district at dusk");
            clock=10.5f;hideUI=false;
            ReadAlerts();SelectBulletin();
            yield return photo("SurveyNews");
            if(bulletin>=0){
                int topic=(int)problems[bulletin].issue;
                yield return Press(MetricKey(1).center.x+171,BarTop-29);
                Check(quietUntil[topic]==wallet.Day+7&&(bulletin<0||(int)problems[bulletin].issue!=topic),"mute duplicate stories");
            }
            int fire=problems.FindIndex(p=>p.issue==BuildingIssue.Fire);
            Check(fire>=0,"fire coverage gap");
            if(fire>=0){
                int id=problems[fire].lot;CompareResponse(id,Kind.Fire);
                yield return null;
                var first=journal[0];int before=first.initial;
                FollowAlert(id,BuildingIssue.Fire);
                Check(journal.Count==1&&before>0&&first==journal[0]&&!first.closed,"forecast keeps the live case open");
                ReturnToIssue();Close();
                var path=System.IO.Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                Snapshot restored;
                int hold=(int)BuildingIssue.Power;
                quietUntil[hold]=wallet.Day+7;
                try{WriteSave(path,SnapshotNow());restored=ReadSave(path);}
                finally{if(System.IO.File.Exists(path))System.IO.File.Delete(path);}
                Begin(false,restored);SetSpeed(0);Close();
                Check(journal.Count==1&&journal[0].initial==before&&journal[0].lots.Length==first.lots.Length,"saved alert cohort");
                Check(quietUntil[hold]==wallet.Day+7,"muted topic expires on the saved day");
                var loaded=tiles[street].parcel;
                Check(sign==Lot.TradeName(tiles[street],StyleSeed(street%N,street/N))&&loaded.yaw==frontage.yaw&&
                      loaded.span==frontage.span&&loaded.Center==frontage.Center,"saved shop identity and footprint");
                var outcome=journal[0];MeasureCase(outcome);
                Check(!outcome.closed,"missing coverage after reload");
                // Keep the controlled check distinct from the 30-day run.
                // A change of use during the latter is a real outcome.
                var recovered=first.Copy();
                var original=Array.ConvertAll(first.lots,lot=>tiles[lot].coverage[2]);
                foreach(int lot in first.lots)tiles[lot].coverage[2]=Catalog.ServiceDemand(tiles[lot],Kind.Fire);
                MeasureCase(recovered);
                Check(recovered.closed&&recovered.current==0&&recovered.removed==0,"recovery requires coverage at tracked addresses");
                var removed=first.Copy();var priorKind=tiles[id].kind;tiles[id].kind=Kind.Empty;
                MeasureCase(removed);tiles[id].kind=priorKind;
                Check(removed.removed>0,"removed site distinguished from recovery");
                for(int k=0;k<first.lots.Length;k++)tiles[first.lots[k]].coverage[2]=original[k];
                CompareResponse(id,Kind.Fire);
                yield return Press(180,428);
                int place=-1;
                for(int r=1;r<=10&&place<0;r++)
                for(int z=-r;z<=r&&place<0;z++)
                for(int x=-r;x<=r;x++){
                    if(Max(Abs(x),Abs(z))!=r)continue;
                    var site=new Footprint(id%N+x,id/N+z,1,1);
                    if(CheckSite(site)!=null||sim.SiteGroup(site)!=tiles[id].group)continue;
                    place=site.Address;break;
                }
                Check(place>=0&&tool==(int)Kind.Fire,"connected fire station site");
                if(place>=0&&tool==(int)Kind.Fire){
                    hover=place;Preview();Commit();Close();
                    Check(tiles[place].kind==Kind.Fire&&outcome.station==place&&outcome.projected>=0&&!outcome.closed,"order records forecast and keeps unmet demand open");
                    for(int j=0;j<30;j++)AdvanceCityDay();
                    int total=0;
                    foreach(int lot in outcome.lots)
                        if(tiles[lot].kind!=Kind.Empty)total+=Shortfall(tiles[lot],Kind.Fire);
                    Debug.Log($"Survey day {wallet.Day} fire {before} to {outcome.current} missing on {outcome.remaining} addresses, removed {outcome.removed}, live {total}");
                    Check(tiles[place].build==0&&outcome.initial==before&&outcome.current<before&&
                        (outcome.closed?outcome.current==0:outcome.current==total),"completed station changes coverage over 30 days");
                    Open(Panel.Goals);reportTab=1;showJournal=true;
                    yield return photo("SurveyHistory");Close();
                }

            }
            Debug.Log("Survey finished");
        }
    }
}
