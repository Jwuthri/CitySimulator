using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // These are snapshots of selected addresses, not the renderer's list
        // of visible lots. An empty or rebuilt site never becomes a recovery.
        [Serializable]
        sealed class StreetReading
        {
            public int id,day,value,residents,jobs,gaps,workDay=-1;
            public int firstResident,firstIncome,firstHousing,firstPupils,firstWorkers;
            public Kind use;
            public bool removed;
            public string work;
            public long baseline,paid;
            public int serviceMask,startTracking;
            public StreetClose[] closes;
            public JobWatch job;
            internal StreetReading Copy(){
                var r=(StreetReading)MemberwiseClone();r.job=job?.Copy();return r;
            }
            internal int Measure(int mode)=>mode switch{1=>residents,2=>jobs,3=>gaps,_=>value};
        }
        const int WatchLimit=8;
        readonly List<StreetReading> streetReadings=new();
        static readonly string[] watchMetrics={"Value","Residents","Jobs","Gaps"};
        static readonly string[] watchModes={"Now","Change","Form","Renewal"};
        static readonly string[] formModes={"Land use","School access"};
        bool watchMap,formSchool,showPinned;
        int watchMode,watchMetric,watchIndex;
        bool WatchOpen=>watchMap&&panel==Panel.Layers;
        (Vector3 focus,Vector3 goal,float tilt,float goalTilt,float angle,float goalAngle,float distance,float goalDistance) cardCamera;
        void RememberCardCamera()=>cardCamera=(focus,goal,tilt,goalTilt,angle,goalAngle,distance,goalDistance);
        void ResumeCardCamera(){
            (focus,goal,tilt,goalTilt,angle,goalAngle,distance,goalDistance)=cardCamera;
            PlaceCamera();
        }
        StreetReading[] CaptureStreet(){
            if(streetReadings.Count==0)return null;
            return streetReadings.ConvertAll(r=>r.Copy()).ToArray();
        }
        void RestoreStreet(StreetReading[] saved){
            searchJobs=null;resumeJob=-1;
            schoolFocus=returnSchool=-1;streetPupil=0;renewalSites.Clear();renewalPage=0;streetReadings.Clear();watchMap=formSchool=showPinned=false;watchMode=watchIndex=watchMetric=0;
            if(saved==null)return;
            foreach(var r in saved){
                if(r==null||(uint)r.id>=Count||r.day<0||r.day>wallet.Day||Watched(r.id)>=0)continue;
                var record=r.Copy();
                var job=record.job;
                if(job!=null&&(job.id<=0||job.lot!=record.id||(uint)job.home>=Count||
                    job.source< -1||job.source>=Count||job.day<0||job.day>wallet.Day))record.job=null;
                if(record.baseline==0||record.startTracking<0||record.startTracking>wallet.Day||
                   record.paid<0||record.closes?.Length>24)StartReading(record);
                if(record.closes!=null){
                    int previous=record.startTracking;
                    foreach(var close in record.closes){
                        if(!close.Valid||close.id!=record.id||close.baseline!=record.baseline||
                           close.day<=previous||close.day>wallet.Day){StartReading(record);break;}
                        previous=close.day;
                    }
                }
                streetReadings.Add(record);
                if(streetReadings.Count==WatchLimit)break;
            }
        }
        int Watched(int lot){
            for(int i=0;i<streetReadings.Count;i++)if(streetReadings[i].id==lot)return i;
            return -1;
        }
        bool SameSite(StreetReading r)=>!r.removed&&CardLot(r.id)&&tiles[r.id].kind==r.use;
        static int StreetGaps(Tile t)=>GapCount(MissingServices(t));
        static int ReadMetric(Tile t,int mode)=>mode switch{
            1=>t.kind==Kind.Homes?t.people:0,2=>Catalog.FilledJobs(t),3=>StreetGaps(t),_=>t.value};
        void TrackStreet(int lot,int slot=0){
            int index=Watched(lot);
            if(index<0&&streetReadings.Count>=WatchLimit){Notify("Eight addresses saved. Remove one in Street first.");return;}
            var t=tiles[lot];
            var r=new StreetReading{id=lot,use=t.kind,day=wallet.Day,value=t.value,residents=ReadMetric(t,1),
                jobs=Catalog.FilledJobs(t),gaps=StreetGaps(t)};
            if(t.kind==Kind.Homes&&sim.TryResident(lot,slot,out var c)&&sim.TryHousehold(c,out var h)){
                r.firstResident=c.Id;r.firstIncome=h.NetIncome;r.firstHousing=h.Housing;r.firstWorkers=h.Workers;
                for(int i=0;i<h.Members;i++)if(sim.TryResident(lot,h.FirstSlot+i,out var m)&&m.School>=0)r.firstPupils++;
            }
            StartReading(r);
            if(index<0){watchIndex=streetReadings.Count;streetReadings.Add(r);}
            else{watchIndex=index;streetReadings[index]=r;}
            cityEdits++;
        }
        void StreetEdit(Edit edit,bool undo){
            CheckTrail(edit,undo);
            if(streetReadings.Count==0)return;
            if(undo){
                if(edit.watchBefore!=null)foreach(var (at,prior) in edit.watchBefore){
                    int i=streetReadings.IndexOf(at);
                    if(i>=0){at.removed=prior.removed;at.workDay=prior.workDay;at.work=prior.work;at.paid=prior.paid;}
                }
                return;
            }
            foreach(var r in streetReadings){
                if(r.removed)continue;
                int nearby=-1;
                foreach(int id in edit.ids){
                    if((uint)id>=Count||Abs(id%N-r.id%N)>4||Abs(id/N-r.id/N)>4)continue;
                    nearby=id;if(id==r.id)break;
                }
                if(nearby<0)continue;
                (edit.watchBefore??=new()).Add((r,r.Copy()));
                if(!SameSite(r))r.removed=true;
                if(nearby==r.id&&edit.ids.Count==1&&!edit.street&&edit.price>0)r.paid+=edit.price;
                r.workDay=wallet.Day;
                r.work=r.removed?"Site cleared":edit.street?"Street work":
                    tiles[nearby].kind==Kind.Empty?"Clearance":Names[(int)tiles[nearby].kind]+" edit";
            }
        }

        void OpenWatch(int lot){
            if(panel!=Panel.Layers)Open(Panel.Layers);
            watchMap=true;watchIndex=Max(0,Watched(lot));
            watchMode=streetReadings.Count==0?2:1;
            SetStreetLayer();
        }
        void SetStreetLayer(){
            layer=watchMode==2?(formSchool?Layer.Education:Layer.Zones):Layer.Value;
            RefreshMap();
        }
        static string WatchSigned(int n)=>n.ToString("+0;-0;0");
        int StreetDelta(StreetReading r)=>ReadMetric(tiles[r.id],watchMetric)-r.Measure(watchMetric);
        int DeltaTint(StreetReading r){
            if(!SameSite(r))return 0x868fa1;
            int d=StreetDelta(r)*(watchMetric==3?-1:1);
            return d>0?0x39dfa9:d<0?0xfa855d:0x90a6bb;
        }
        void PaintStreet(){
            if(!WatchOpen||watchMode==2)return;
            Array.Clear(surface,0,surface.Length);
            if(watchMode==3){
                renewalSites.Clear();
                for(int j=0;j<sim.BuildingCount;j++){
                    int id=sim.BuildingId(j);var tile=tiles[id];
                    if(!Zoned(tile.kind)||!CardLot(id)||tile.build!=0||Viability.Protected(tile)||
                        !tile.condition.Active&&tile.distress==0)continue;
                    renewalSites.Add(id);
                    var tint=MapColor(RenewalColor(tile),tile);
                    var footprint=Footprint.At(id,tile);
                    for(int cell=0;cell<footprint.Area;cell++){
                        int at=footprint.Cell(cell);
                        if((uint)at<Count&&Footprint.Owner(tiles,at)==id)surface[at]=tint;
                    }
                }
                return;
            }
            foreach(var r in streetReadings){
                if(!SameSite(r))continue;
                var t=tiles[r.id];
                var color=MapColor(watchMode==1?DeltaTint(r):0x51c6ed,t);
                surface[r.id]=color;
                var box=Footprint.At(r.id,t);
                for(int j=0;j<box.Area;j++){
                    int id=box.Cell(j);
                    if((uint)id<Count&&Footprint.Owner(tiles,id)==r.id)surface[id]=color;
                }
            }
        }
        readonly List<int> renewalSites=new();
        int renewalPage;
        static int RenewalColor(Tile t)=>t.condition.daysLeft>0?0x59cbed:
            t.condition.closed>0||t.distress>0?0xfa855d:0xf9c96e;
        void RenewalSheet(float x,float y){
            int n=renewalSites.Count,pages=Max(1,(n+7)/8);renewalPage=Clamp(renewalPage,0,pages-1);
            Txt(R(x,y+44,316,27),(n==1?"1 address":n+" addresses")+"    ·    Day "+wallet.Day,15,White,true);
            Txt(R(x,y+72,316,24),"Select a building to see causes and options.",13,Pearl);
            if(n==0)Txt(R(x,y+120,316,87),"No active reviews. A month of low value\nor weak demand triggers a warning.\nOccupied space stays available.",14,Mint);
            for(int j=0;j<8&&renewalPage*8+j<n;j++){
                int id=renewalSites[renewalPage*8+j];var t=tiles[id];var row=R(x,y+105+38*j,313,34);
                Fill(row,row.Contains(mouseUI)?HoverHarbor:Recess,5);
                Txt(R(x+8,row.y,161,34),Names[(int)t.kind]+"   "+Location(id),13,White,true);
                Txt(R(x+167,row.y,137,34),StageLabel(t),13,Solid(RenewalColor(t)),true,2);
                if(Action(row,"Inspect this address")){
                    DismissLayers();StreetCard(id);GoToLot(id,108);addressTab=3;return;
                }
            }
            if(pages>1&&Button(R(x,y+426,189,36),$"Next   ·   {renewalPage+1} / {pages}"))renewalPage=(renewalPage+1)%pages;
            if(Button(R(x+201,y+426,112,36),"Back"))DismissLayers();
        }
        void StreetLegend(float bottom){
            float x=(W-476)/2;
            Card(R(x,bottom-66,476,59));
            if(watchMode==3){
                Txt(R(x+15,bottom-61,449,23),"Building renewal   ·   "+renewalSites.Count+(renewalSites.Count==1?" address":" addresses"),14,White,true);
                Txt(R(x+15,bottom-37,122,24),"Warning",14,Gold,true);
                Txt(R(x+145,bottom-37,188,24),"Stress or closure",14,Solid(0xfa855d),true);
                Txt(R(x+336,bottom-37,128,24),"Work underway",14,Solid(0x59cbed),true);return;
            }
            Txt(R(x+15,bottom-61,450,23),watchMetrics[watchMetric]+"   /   "+watchModes[watchMode]+"    ·    "+streetReadings.Count+" saved addresses",14,White,true);
            if(watchMode==0)Txt(R(x+15,bottom-37,444,24),"Blue buildings are tracked   ·   Select a row for values",13,Mint);
            else{
                Txt(R(x+15,bottom-37,130,24),"↑  Improved",14,Mint,true);
                Txt(R(x+163,bottom-37,143,24),"=  Unchanged",14,Muted,true);
                Txt(R(x+327,bottom-37,139,24),"↓  Worsened",14,Solid(0xfa855d),true);
            }
        }
        void StreetSheet(float x,float y){
            x+=16;
            for(int i=0;i<watchModes.Length;i++){
                if(LotTab(R(x+80*i,y,78,32),watchModes[i],watchMode==i)){watchMode=i;SetStreetLayer();return;}
            }
            if(watchMode==3){RenewalSheet(x,y);return;}
            if(watchMode==2){
                for(int i=0;i<2;i++)if(LotTab(R(x+i*160,y+39,156,30),formModes[i],formSchool==(i==1))){
                    formSchool=i==1;SetStreetLayer();return;
                }
            }else for(int i=0;i<4;i++)if(LotTab(R(x+80*i,y+39,77,30),watchMetrics[i],watchMetric==i)){
                watchMetric=i;PaintStreet();Preview();return;
            }
            int n=streetReadings.Count;
            string note=watchMode==2?"Actual height   ·   Color by "+formModes[formSchool?1:0].ToLowerInvariant():
                watchMetric==3?"Missing services   ·   One per failed check":watchMetric==2?"Filled posts at this address":
                watchMetric==1?"Residents at this address":"Land value   /   100";
            Txt(R(x,y+73,318,24),note,13,Pearl,true);
            if(n==0){
                Txt(R(x,y+122,310,72),"Select a building and choose Why → Track.\nSave up to eight addresses to compare\nthrough repairs and changes.",14,White);
                return;
            }
            watchIndex=Clamp(watchIndex,0,n-1);
            for(int i=0;i<n;i++){
                var r=streetReadings[i];bool live=SameSite(r);
                var row=R(x,y+100+i*31,316,29);
                if(i==watchIndex||row.Contains(mouseUI))Fill(row,HoverHarbor,5);
                int d=live?StreetDelta(r):0;
                string result=!live?(CardLot(r.id)?"Replaced":"Removed"):
                    watchMode==2?RoundToInt(view.heights[r.id])+" m":watchMode==0?ReadMetric(tiles[r.id],watchMetric).ToString():
                    d==0?"=   0":(d*(watchMetric==3?-1:1)>0?"↑  ":"↓  ")+WatchSigned(d);
                Txt(R(x+5,row.y,216,28),Names[(int)r.use]+"    "+Location(r.id),13,i==watchIndex?Mint:White,true);
                Txt(R(x+218,row.y,92,28),result,13,live&&watchMode==1?Solid(DeltaTint(r)):Pearl,true,2);
                if(Action(row,"Locate address")){watchIndex=i;GoToLot(r.id,146);return;}
            }
            var at=streetReadings[watchIndex];
            Fill(R(x,y+351,315,1),Line);
            Txt(R(x,y+354,316,24),$"Day {at.day} → {wallet.Day}    ·    {wallet.Day-at.day} days elapsed",13,Mint,true);
            string reading=watchMode==2&&SameSite(at)?(formSchool?(tiles[at.id].education?"In school reach":"Outside school reach"):Names[(int)at.use]):SameSite(at)?$"{watchMetrics[watchMetric]}   {at.Measure(watchMetric)} → {ReadMetric(tiles[at.id],watchMetric)}":"Site replaced   ·   Excluded";
            Txt(R(x,y+378,316,24),reading,14,White,true);
            Txt(R(x,y+401,316,23),at.workDay<0?"No nearby construction recorded":$"Nearby   ·   {at.work}   /   Day {at.workDay}",12,Pearl);
            if(Button(R(x,y+433,101,36),"Remove")){
                streetReadings.RemoveAt(watchIndex);cityEdits++;SetStreetLayer();return;
            }
            if(SameSite(at)&&Button(R(x+106,y+433,101,36),"Inspect")){
                int id=at.id;DismissLayers();StreetCard(id);GoToLot(id);addressTab=3;return;
            }
            if(Button(R(x+212,y+433,104,36),"Compare")){
                DismissLayers();OpenBranches();OpenComparison();ShowStreetComparison(watchIndex);
            }
        }
    }
}
