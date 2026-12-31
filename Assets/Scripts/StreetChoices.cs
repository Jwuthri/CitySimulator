using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        static readonly Kind[] streetUses={Kind.Homes,Kind.Shops,Kind.Offices,Kind.Industry};
        int choiceLot=-1,applicantRevision=-1;
        readonly Dictionary<int,int> applicantsByGroup=new();
        CitySim applicantCity;
        int AvailableApplicants(int group){
            if(group<=0)return 0;
            if(applicantCity!=sim||sim.Revision!=applicantRevision){
                applicantCity=sim;applicantRevision=sim.Revision;applicantsByGroup.Clear();
            }
            if(!applicantsByGroup.TryGetValue(group,out int count))applicantsByGroup[group]=count=sim.LocalApplicants(group);
            return count;
        }
        Tile Alternative(Tile old,Kind use,CurveParcel p){
            var t=old;
            if(t.kind!=use){
                t.kind=use;t.design=use==Kind.Homes&&t.district.shops>0?4:0;
                t.style=default;t.blockForm=0;t.income=0;
                if(old.kind==Kind.Homes||use==Kind.Homes)t.rules.bands=0;
                if(!t.wings.Custom)t.wings=t.rules.Layout(t.rules.minFloors,t.design);
                else FitFloors(ref t,t.rules.minFloors);
            }else if(use==Kind.Homes&&t.rules.minFloors>Mathf.Max(1,(int)t.district.min)){
                t.rules.minFloors--;FitFloors(ref t,t.rules.minFloors);
            }
            return p==null?t:p.Measure(t);
        }
        string UseIssue(int id,Tile t,CurveParcel p){
            if(t.district.historic||t.mapped||Bay.Protected(id)||tiles[id].kind!=Kind.Empty&&!CanEdit(id))return "Protected";
            if(!t.wings.Valid()||!t.rules.Allows(t.wings)||p!=null&&!p.FitsPlan(t.wings))return "Plan does not fit";
            int road=p?.street??sim.SiteFront(Footprint.At(id,t));
            if(road<0)return "No street";
            return PolicyIssue(id,p,t,road,p?.fit.yaw??view.LotFacing(id,t));
        }
        int ApplicantRoom(int group,int id){
            bool linked=IncludesWorks&&orderQuote.groups.Contains(group);
            int left=linked?0:AvailableApplicants(group);
            if(linked)foreach(int g in orderQuote.groups)left+=AvailableApplicants(g);
            for(int i=0;i<reviewTiles.Count;i++){
                if(RowRank(i)>=RowRank(rowIndex)||!Eligible(QuotePermit(i)))continue;
                if(linked?!orderQuote.groups.Contains(PlanGrid(i)):PlanGrid(i)!=group)continue;
                var t=reviewTiles[i];t.level=1;
                left=Mathf.Max(0,left-Catalog.JobCapacity(t));
            }
            return left;
        }
        void CompareUses(float x,float y,int id,Tile old,CurveParcel p,bool draft){
            int group=draft?PlanGrid(rowIndex):old.group;
            int available=draft?ApplicantRoom(group,id):AvailableApplicants(group);
            var ink=draft?TypeInk:White;var accent=draft?AccentInk:Mint;
            Txt(R(x,y,302,23),(draft&&IncludesWorks?"After works":"Local")+" · "+available+" applicants · estimate",14,accent,true);
            Txt(R(x,y+24,302,22),"Local demand   /   local fit   /   opening size",13,ink);
            var order=new List<int>();
            if(draft){
                for(int j=0;j<reviewTiles.Count;j++)if(j!=rowIndex)order.Add(j);
                order.Sort((a,b)=>RowRank(a).CompareTo(RowRank(b)));
            }
            for(int k=0;k<streetUses.Length;k++){
                var use=streetUses[k];var t=Alternative(old,use,p);int fits;
                Permit permit;int demand;
                if(draft){
                    drafts.Clear();ulong turn=DraftRank(t,id);
                    foreach(int j in order){
                        if(RowRank(j)>=turn)break;
                        var prior=reviewTiles[j];
                        DraftPermit(prior,Footprint.At(RowId(j),prior),out _,out _,out _,IncludesWorks,IncludesWorks);
                    }
                    permit=DraftPermit(t,Footprint.At(id,t),out demand,out _,out fits,IncludesWorks,IncludesWorks);
                }else{
                    permit=sim.Replacement(id,id,group,t,out fits);
                    demand=sim.DemandAt(id,group,t);
                }
                string issue=draft&&FixedTitle(rowIndex)?"Pinned or painted":UseIssue(id,t,p);
                int need=CitySim.OpeningSize(t);
                if(!t.rules.Planned)issue??="Set floor rules first";
                var live=t;live.level=1;
                int jobs=Catalog.JobCapacity(live);
                float top=y+51+55*k;
                var box=R(x,top,92,39);
                string label=Names[(int)use];
                bool select=draft?PlannerButton(box,label):Button(box,label);

                Txt(R(x+101,top,198,22),$"{demand}%   /   {fits}   /   {need}",14,ink,true);
                string reason=issue??(permit switch{
                    Permit.Both=>"No utilities",Permit.Power=>"No power",Permit.Water=>"No water",
                    Permit.Demand=>"Low demand",Permit.Size=>"Too large",Permit.Road=>"No access",_=>Short(permit)});
                if(issue==null&&jobs>0&&Eligible(permit))reason+=!draft&&sim.Report(id).ManualHiring?" · manual hiring":" · "+Mathf.Min(available,jobs)+"/"+jobs+" staff possible";
                Txt(R(x+101,top+22,199,22),reason,12,issue==null&&Eligible(permit)?accent:ink);
                if(!select)continue;
                if(issue!=null){Notify(issue);return;}
                if(draft){ChangeDraftUse(use);return;}
                Revise(id);revisionUse=use;revisionRules=t.rules;choiceLot=-1;return;
            }
            if(!draft)return;
            var state=QuotePermit(rowIndex);
            if(state==Permit.Power||state==Permit.Water||state==Permit.Both||state==Permit.Road){
                if(PlannerButton(R(x,y+272,300,29),"Check connections  ›"))blockTab=4;
            }else Txt(R(x,y+274,300,23),rowDetail,13,ink);
            if(PlannerButton(R(x,y+305,145,35),"‹  Stage"))blockTab=6;
            if(PlannerButton(R(x+151,y+305,149,35),"Divide in two"))DivideDraft();
        }
        void ChangeDraftUse(Kind use){
            if(FixedTitle(rowIndex)){Notify("Keep pinned and painted plans");return;}
            var p=reviewSites[rowIndex];
            var next=Alternative(reviewTiles[rowIndex],use,p);
            string error=UseIssue(RowId(rowIndex),next,p);
            if(error!=null){Notify(error);return;}
            RememberStreet();reviewTiles[rowIndex]=next;ReviewQuote();blockTab=6;
        }
        void DivideDraft(){
            if(FixedTitle(rowIndex)){Notify("Keep pinned and painted plans");return;}
            var t=reviewTiles[rowIndex];var p=reviewSites[rowIndex];
            if(t.district.historic){Notify("Protected");return;}
            int old=revisionId,pct=division;revisionId=RowId(rowIndex);division=50;
            ChildSite a=default,b=default;string error;
            try{
                error=ChildPlan(t,t,p,false,-1,out a)??ChildPlan(t,t,p,true,a.Id,out b);
            }finally{revisionId=old;division=pct;}
            if(error==null&&p!=null&&(a.shape.Overlaps(b.shape)||Mathf.Abs(a.shape.fit.area+b.shape.fit.area-p.fit.area)>2))error="Move the seam first";
            if(error==null&&skipped.Exists(s=>{int id=s.site?.address??s.box.Address;return id==a.Id||id==b.Id;}))error="Address used by deferred lot";
            if(error==null)for(int i=0;i<reviewTiles.Count;i++)
                if(i!=rowIndex&&(RowId(i)==a.Id||RowId(i)==b.Id))error="Both addresses must be free";
            if(error!=null){Notify(error);return;}
            RememberStreet();
            if(gridReview){reviewBoxes[rowIndex]=a.box;reviewBoxes.Insert(rowIndex+1,b.box);}
            reviewSites[rowIndex]=a.shape;reviewSites.Insert(rowIndex+1,b.shape);
            reviewTiles[rowIndex]=a.plan;reviewTiles.Insert(rowIndex+1,b.plan);
            ReviewQuote();blockTab=6;
            if(rowError!=null){string reason=rowError;undoStreet();Notify(reason);}
        }
    }
}
