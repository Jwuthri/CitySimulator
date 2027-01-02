using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly List<(int lot, BuildingIssue issue, int amount)> problems = new();
        bool problemsDirty;
        static readonly string[] IssueTitles = {
            "No street access", "No power or water", "Power outage", "Water outage",
            "School at capacity", "Treatment delays", "Parking shortage", "Looking for work", "Short of staff",
            "Waste piling up", "Patrol shortage", "Fire risk"
        };
        static readonly int[] IssueIcons = { 1, 45, 6, 7, 8, 9, 42, 44, 19, 49, 50, 51 };
        static Color IssueColor(BuildingIssue issue) => issue <= BuildingIssue.Water || issue==BuildingIssue.Waste ? Rose : Gold;

        sealed class ProblemPin
        {
            public Vector2 point;
            public int lot, count, kinds;
            public BuildingIssue primary;
            public readonly List<(int lot, BuildingIssue issue, int amount)> members=new();
            public readonly int[] totals = new int[IssueTitles.Length];
            public readonly int[] amounts = new int[IssueTitles.Length];
        }

        readonly List<ProblemPin> pins = new();
        int[] pinCells = System.Array.Empty<int>();

        void ReadAlerts(){
            if(!problemsDirty || midnightPending)return;
            centersDirty=true;
            sim.ReadProblems(problems, traffic.Parking.missedByAddress);
            if(openIssues!=null&&remedyLot<0){
                // Keep a list open across days but refresh the actual needs.
                int same=-1;
                for(int i=openIssues.members.Count-1;i>=0;i--){
                    var (lot,issue,_)=openIssues.members[i];
                    int gap=CardLot(lot)?RemainingAt(lot,issue):0;
                    if(gap<=0){openIssues.members.RemoveAt(i);if(same>=0)same--;continue;}
                    openIssues.members[i]=(lot,issue,gap);
                    if(lot==selected&&i==issueIndex)same=i;
                }
                if(same<0)openIssues=null;else issueIndex=same;
            }
            problemsDirty=false;
        }

        // Footprints change on edits and day transitions. Mesh uploads can
        // change height independently, so always read that part live.
        bool centersDirty=true;
        int centerRevision;
        Vector3[] alertCenters=System.Array.Empty<Vector3>();
        readonly List<(int lot,BuildingIssue issue,int amount)> visibleAlerts=new();
        List<(int lot,BuildingIssue issue,int amount)> VisibleAlerts(){
            if(centersDirty||centerRevision!=view.FootprintRevision){
                if(alertCenters.Length<problems.Count)alertCenters=new Vector3[problems.Count];
                for(int i=0;i<problems.Count;i++){
                    int lot=problems[i].lot;
                    alertCenters[i]=Footprint.At(lot,tiles[lot]).Center;
                }
                centerRevision=view.FootprintRevision;
                centersDirty=false;
            }
            visibleAlerts.Clear();
            var m=cam.projectionMatrix*cam.worldToCameraMatrix;
            for(int i=0;i<problems.Count;i++){
                var issue=problems[i];
                var p=alertCenters[i];
                p.y+=view.heights[issue.lot]+1;
                if(verifyTestPins&&!p.Equals(SearchPosition(issue.lot)))pinMisses++;
                float w=m.m30*p.x+m.m31*p.y+m.m32*p.z+m.m33;
                // Reject only beyond the side planes with a world-space margin.
                // Keep the original ordering, projection and grouping for survivors.
                if(w>=-1&&Mathf.Abs(m.m00*p.x+m.m01*p.y+m.m02*p.z+m.m03)<=w+1&&
                   Mathf.Abs(m.m10*p.x+m.m11*p.y+m.m12*p.z+m.m13)<=w+1)
                    visibleAlerts.Add(issue);
                else if(verifyTestPins){
                    var v=cam.WorldToScreenPoint(SearchPosition(problems[i].lot));
                    float x=v.x/scale,y=H-v.y/scale-22;
                    if(v.z>0&&x>=24&&x<=W-49&&y>=112&&y<=H-145)pinMisses++;
                }
            }
            if(tokyoProfiling){
                checkedFrames++;pinChecks+=problems.Count;pinKept+=visibleAlerts.Count;
            }
            return visibleAlerts;
        }

        System.Action returnFromClose;
        CityState closeOwner;
        void ProblemPins()
        {
            if(ComparingJobs||CrimeVisible||LocalVisible||EmergencyVisible)return;
            if(returnFromClose!=null){
                if(closeOwner!=wallet||panel!=Panel.Budget&&panel!=Panel.Inspect&&
                    !(doorLot>=0&&panel==Panel.Projects&&watchLot==doorLot)){returnFromClose=null;closeOwner=null;}
                else if(Button(R(20,88,196,34),"‹ Return to city close")){
                    var back=returnFromClose;returnFromClose=null;closeOwner=null;back();return;
                }
            }
            if(remedyLot>=0&&panel==Panel.Inspect&&detail<0&&profile==ProfilePage.Summary){
                ResponseOptions();return;
            }
            if(openIssues!=null){
                if(openIssues.members[issueIndex].lot!=selected||panel!=Panel.Inspect)openIssues=null;
                else{
                    if(detail<0&&profile==ProfilePage.Summary)IssueList();
                    return;
                }
            }
            if ((Event.current.type != EventType.Repaint && Event.current.type != EventType.MouseDown) ||
                panel != Panel.None || tool != 0 || dockMenu >= 0 || typing || query != null || tourPlan != null) return;
            // Wait for today's parking assignments. At midnight the native tables
            // belong to the next day's jobs, so only replay an existing snapshot.
            if (problemsDirty)
            {
                if (midnightPending) return;
                ReadAlerts();
            }
            if (problems.Count == 0) return;

            // Bucket by projected roof, so tilting the camera also groups distant rows.
            // Check neighboring cells to avoid overlapping badges across cell boundaries.
            float spacing = Lerp(54, 168, InverseLerp(155, 1050, distance));
            int columns = CeilToInt(W / spacing) + 2;
            int cells = columns * (CeilToInt(H / spacing) + 2);
            if (pinCells.Length < cells) pinCells = new int[cells];
            else System.Array.Clear(pinCells, 0, pinCells.Length);
            int used = 0;
            foreach (var p in referencePins ? problems : VisibleAlerts())
            {
                var v = cam.WorldToScreenPoint(SearchPosition(p.lot));
                float x = v.x / scale, y = H - v.y / scale - 22;
                if (v.z <= 0 || x < 24 || x > W-49 || y < 112 || y > H-145) continue;
                var bounds = R(x-19,y-19,65,45);
                if (!CityBarVisible && x < 210 && y > H-310) continue;
                bool covered = false;
                for (int h = 0; h < hitCount; h++)
                    if (hits[h].Overlaps(bounds)) { covered = true; break; }
                if (covered) continue;

                int cell = 1 + (int)(x / spacing) + (1 + (int)(y / spacing)) * columns;
                ProblemPin pin = null;
                for (int row = cell-columns; row <= cell+columns && pin == null; row += columns)
                for (int k = row-1; k <= row+1; k++)
                {
                    if (pinCells[k] == 0) continue;
                    var near = pins[pinCells[k]-1];
                    if (Abs(x-near.point.x) < spacing && Abs(y-near.point.y) < spacing) { pin = near; break; }
                }
                if (pin == null)
                {
                    if (pins.Count == used) pins.Add(new ProblemPin());
                    pin = pins[used++];
                    pinCells[cell] = used;
                    pin.point = new Vector2(x,y);
                    pin.lot = p.lot;
                    pin.count = pin.kinds = 0;
                    pin.primary = p.issue;
                    pin.members.Clear();
                    System.Array.Clear(pin.totals,0,pin.totals.Length);
                    System.Array.Clear(pin.amounts,0,pin.amounts.Length);
                }
                if (p.issue < pin.primary) { pin.primary = p.issue; pin.lot=p.lot; }
                if (pin.totals[(int)p.issue]++ == 0) pin.kinds++;
                pin.amounts[(int)p.issue] += p.amount;
                pin.members.Add(p);
                pin.count++;
            }

            ProblemPin hovered = null;
            for (int i = 0; i < used; i++)
            {
                var pin = pins[i];
                float x = pin.point.x, y = pin.point.y;
                var color = IssueColor(pin.primary);
                float extra = pin.count == 1 ? 0 : pin.count < 10 ? 17 : pin.count < 100 ? 23 : 32;
                var r = R(x-16,y-16,32+extra,32);
                if (ShowingMayorDesk && R(r.x,r.y,r.width,42).Overlaps(MayorBounds)) continue;
                bool over = r.Contains(mouseUI);
                BlockInput(r);
                if (over) hovered = pin;
                if(Action(r)){
                    if(pin.totals[(int)BuildingIssue.Waste]>0)ExpandWastePin(pin);
                    pin.members.Sort((a,b)=>a.issue!=b.issue?a.issue.CompareTo(b.issue):a.lot.CompareTo(b.lot));
                    VisitIssue(pin,Mathf.Max(0,pin.members.FindIndex(m=>m.issue==BuildingIssue.Waste)));
                    return;
                }
                Icon(37,x,y+17,15,Ink);
                Fill(r,Ink,16);
                if (over) Outline(r,White,16);
                Outline(R(x-14,y-14,28,28),color,14);
                Icon(IssueIcons[(int)pin.primary],x,y,18,color);
                if (extra > 0) Txt(R(x+12,y-15,extra+1,30),pin.count > 999 ? "999+" : pin.count.ToString(),12,White,true,1);
            }
            if (hovered != null) ProblemTip(hovered);
        }

        // Pins are pooled. While inspecting one, its address list stays
        // fixed even if the camera moves. Discard it at the next census.
        ProblemPin openIssues;
        int issueIndex;
        void VisitIssue(ProblemPin pin,int index){
            int lot=pin.members[index].lot;
            InspectLot(lot);
            if(panel==Panel.Inspect&&CityBarVisible){
                profile=ProfilePage.Summary;openIssues=pin;issueIndex=index;
            }
            if(pin.members[index].issue!=BuildingIssue.Waste)GoToLot(lot,Max(96,view.heights[lot]*3));
        }
        ProblemPin parkingReturn;
        int parkingIndex;
        bool ParkingRepair=>parkingReturn!=null&&Editing&&!Placing&&parkingReturn.members[parkingIndex].lot==selected;
        string ParkingLock(int id){
            var t=tiles[id];
            if(!CanEdit(id)||t.district.historic||t.protectedSite||t.mapped)return "Protected building";
            if(t.condition.daysLeft>0||t.build>0)return "Work in progress";
            if(Architecture.Outdoor(t)||t.garden!=0||!Grid.Zoned(t.kind)&&!Catalog.ServiceSite(t.kind))
                return "No editable yard";
            return null;
        }
        void EditParking(ProblemPin group,int index){
            var saved=new ProblemPin();saved.members.AddRange(group.members);
            RememberCardCamera();parkingCamera=cardCamera;
            OpenDesigner(true);
            if(!Designing)return;
            parkingReturn=saved;parkingIndex=index;openIssues=null;
            siteTool=SiteUse.Parking;planView=true;FrameDesign();
        }
        (Vector3,Vector3,float,float,float,float,float,float) parkingCamera;
        void DiscardRenovation(){
            bool restore=ParkingRepair;
            var group=parkingReturn;parkingReturn=null;
            InspectLot(selected);
            if(!restore)return;
            openIssues=group;issueIndex=parkingIndex;profile=ProfilePage.Summary;problemsDirty=true;
            cardCamera=parkingCamera;ResumeCardCamera();
        }
        void IssueList(){
            const int page=5;
            var group=openIssues;
            int count=group.members.Count,start=issueIndex/page*page,rows=Min(page,count-start);
            if(Event.current.type==EventType.Repaint&&group.members[issueIndex].issue==BuildingIssue.Waste){
                foreach(var member in group.members){
                    if(member.issue!=BuildingIssue.Waste)continue;
                    var pos=cam.WorldToScreenPoint(SearchPosition(member.lot));
                    if(pos.z<=0)continue;
                    float px=pos.x/scale,py=H-pos.y/scale;
                    if(px<16||px>W-16||py<104||py>H-116)continue;
                    bool focus=member.lot==group.members[issueIndex].lot;
                    float r=focus?15:8;
                    Outline(R(px-r,py-r,r*2,r*2),focus?Gold:Rose,r);
                }
            }
            const float x=39;
            float y=122;
            LotCard(R(x-17,y-16,385,234+rows*38));
            Txt(R(x,y,224,26),count==1?"Building alert":$"Nearby alerts   ·   {start+1}–{start+rows} of {count}",17,White,true);
            var active=group.members[issueIndex];
            bool tracked=journal.Exists(c=>!c.closed&&c.issue==active.issue&&System.Array.IndexOf(c.lots,active.lot)>=0);
            if(Button(R(x+229,y-5,80,34),tracked?"Tracked":"Track",tracked)){
                if(tracked){Open(Panel.Goals);reportTab=1;showJournal=true;return;}
                FollowAlert(active.lot,active.issue);
            }
            if(Sym(R(x+316,y-5,34,34),24,"Dismiss alert list")){openIssues=null;return;}
            y+=37;
            for(int i=start;i<start+rows;i++,y+=38){
                var member=group.members[i];
                int kind=(int)member.issue;
                var r=R(x,y,351,36);
                Highlight(r,i==issueIndex);
                Icon(IssueIcons[kind],x+16,y+17,18,IssueColor(member.issue));
                string label=member.issue==BuildingIssue.Waste&&!midnightPending?PickupLabel(sim.PickupAt(member.lot,out _)):IssueTitles[kind];
                Txt(R(x+33,y,198,36),label,14,White,true);
                Txt(R(x+226,y,114,36),Location(member.lot),13,Pearl,false,2);
                if(Action(r)){VisitIssue(group,i);return;}
            }
            var current=group.members[issueIndex];
            var (cause,fix)=ProblemAdvice(current.issue,current.lot,current.amount);
            Txt(R(x,y+8,351,26),cause,13,White);
            Txt(R(x,y+34,351,26),fix,13,Mint,true);
            int link=current.issue switch{
                BuildingIssue.Road=>0,BuildingIssue.Power or BuildingIssue.Both=>1,
                BuildingIssue.Water=>2,BuildingIssue.School=>4,BuildingIssue.Clinic=>5,_=>-1
            };
            if(current.issue==BuildingIssue.Jobs||current.issue==BuildingIssue.Staff){
                bool homes=current.issue==BuildingIssue.Jobs;
                if(PrimaryButton(R(x,y+70,351,35),homes?"Find work":"Find staff"))BeginJobs(current.lot,homes);
            }else if(link>=0){
                if(Button(R(x,y+70,351,35),"Check local "+LocalViews[link].ToLowerInvariant()+" access"))LocalView(link);
            }else if(current.issue>=BuildingIssue.Waste){
                Kind kind=(Kind)((int)Kind.Waste+(current.issue-BuildingIssue.Waste));
                if(Button(R(x,y+70,169,35),"Coverage map")){ShowCoverage(kind);return;}
                if(PrimaryButton(R(x+177,y+70,174,35),"Compare fixes")){CompareResponse(selected,kind);return;}
            }else if(current.issue==BuildingIssue.Parking){
                string reason=ParkingLock(current.lot);
                if(reason!=null)Txt(R(x,y+70,171,35),reason,12,Gold);
                else if(PrimaryButton(R(x,y+70,168,35),"Edit this lot")){
                    EditParking(group,issueIndex);return;
                }
                if(Button(R(x+174,y+70,177,35),"Public parking"))PickTool(12);
            }else if(Button(R(x,y+70,351,35),"Open building facts"))profile=ProfilePage.Facts;
            if(count>1){
                if(Button(R(x,y+114,170,32),"‹  Previous"))VisitIssue(group,(issueIndex+count-1)%count);
                if(Button(R(x+181,y+114,170,32),"Next  ›"))VisitIssue(group,(issueIndex+1)%count);
            }else if(current.issue!=BuildingIssue.Staff&&sim.Report(current.lot).Crew.Positions>0){
                if(Button(R(x,y+114,351,32),"Find staff"))BeginJobs(current.lot,false);
            }else Txt(R(x,y+114,351,32),"One address in this group",12,Pearl,false,1);
        }

        void ProblemTip(ProblemPin pin)
        {
            bool single = pin.count == 1;
            const float width = 374;
            float row = Min(84,(H-290)/pin.kinds);
            float height = 46 + pin.kinds * row;
            float x = pin.point.x + (single ? 27 : 58);
            if (x + width > W-84) x = pin.point.x - width - 27;
            float y = Clamp(pin.point.y - 32, 100, H - height - 142);
            if (showSearch && x < SearchBar.xMax + 8) y = Max(y,SearchBar.yMax + 8);
            var box = R(x,y,width,height);
            Fill(box,Solid(0x102838,249),14);
            Outline(box,Solid(0xd3eef6,146),14);
            string header = single ? LotTitle(pin.lot) + "   ·   " + Location(pin.lot) : $"{pin.count:N0} buildings nearby";
            Txt(R(x+17,y+5,width-34,30),header,13,Muted,true);
            y += 37;
            for (int i = 0; i < pin.totals.Length; i++)
            {
                int count = pin.totals[i];
                if (count == 0) continue;
                var kind = (BuildingIssue)i;
                var color = IssueColor(kind);
                Fill(R(x+16,y,width-32,1),Line);
                float line = row / 3;
                Icon(IssueIcons[i],x+26,y+line*.6f,20,color);
                Txt(R(x+45,y+line*.1f,252,line),IssueTitles[i],16,color,true);
                if (pin.kinds > 1) Txt(R(x+287,y+line*.1f,69,line),count.ToString("N0"),15,White,true,2);
                var (cause, fix) = ProblemAdvice(kind,single ? pin.lot : -1,pin.amounts[i]);
                Txt(R(x+17,y+line,340,line),cause,14,White);
                Txt(R(x+17,y+line*1.9f,340,line),fix,14,Mint,true);
                y += row;
            }
        }

        (string cause, string fix) ProblemAdvice(BuildingIssue issue, int lot, int amount)
        {
            // The passive HUD can repaint while the next day's native reports are being written.
            bool live = lot >= 0 && !midnightPending;
            switch (issue)
            {
                case BuildingIssue.Waste:
                    return PickupAdvice(lot,amount);
                case BuildingIssue.Police:
                    return (amount+" units outside patrol coverage.","Build or expand a police station nearby.");
                case BuildingIssue.Fire:
                    return (amount+" units without fire protection.","Build or expand a nearby fire station.");
                case BuildingIssue.Road:
                    return ("No street is within reach over dry land.", Remedy(Permit.Road,Kind.Empty));
                case BuildingIssue.Both:
                    return ("This grid cannot supply either utility.", Remedy(Permit.Both,Kind.Empty));
                case BuildingIssue.Power:
                case BuildingIssue.Water:
                    bool power = issue == BuildingIssue.Power;
                    string cause = power ? "Demand exceeds local power generation." : "Demand exceeds the local water supply.";
                    if (live)
                    {
                        sim.CapacityAt(lot,power ? Kind.Power : Kind.Water,out int used,out int supply);
                        cause = $"Local demand is {used:N0} units. Supply is {supply:N0}.";
                    }
                    return (cause, power ? "Connect a power plant to these streets." : "Add a water facility on this network.");
                case BuildingIssue.School:
                    return (amount == 1 ? "One pupil has no seat." : $"{amount:N0} pupils have no seats.",
                        live && sim.Report(lot).Crew.Vacancies > 0 ? "Hire teachers to open more classrooms." :
                        live && Catalog.Funding(tiles[lot])<100 ? "Raise the staff budget to hire more teachers." : "Expand the school or build one nearby.");
                case BuildingIssue.Clinic:
                    return (amount == 1 ? "One patient faces a harmful wait." : $"{amount:N0} patients face harmful waits.",
                        live && Catalog.Funding(tiles[lot])<100 ? "Raise the staff budget and cover more shifts." : "Staff more shifts or add a nearby clinic.");
                case BuildingIssue.Parking:
                    return (amount == 1 ? "One driver found no suitable space." : $"{amount:N0} drivers found no suitable space.",
                        "Add parking here or a public lot nearby.");
                case BuildingIssue.Jobs:
                    return (amount == 1 ? "One adult here has no job." : $"{amount:N0} adults here have no job.",
                        "Compare openings, pay and travel time.");
                case BuildingIssue.Staff:
                    return (lot < 0 ? $"Open positions across these sites   {amount:N0}" :
                        $"Open positions   {amount:N0} of {Catalog.JobCapacity(tiles[lot]):N0}",
                        live && sim.Report(lot).ManualHiring ? "Hire staff or switch to automatic hiring." : "Check local applicants and travel time.");
                default: throw new System.ArgumentOutOfRangeException(nameof(issue));
            }
        }
    }
}
