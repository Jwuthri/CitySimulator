using UnityEngine;
namespace Haven {
    public sealed partial class CityState {
        // Withheld percentages leave earlier cities unrestricted.
        public byte educationCut,healthCut,policeCut,fireCut;
        internal byte DepartmentCut(Kind k)=>k switch{
            Kind.School=>educationCut,Kind.Clinic=>healthCut,Kind.Police=>policeCut,Kind.Fire=>fireCut,_=>0
        };
    }
    [System.Serializable] public struct SpendingWindow {
        public Kind kind;
        public int projected,days;
        public long accrued;
    }
    public sealed partial class CityState { public SpendingWindow spending; }
    public sealed partial class CitySim {
        void AccrueDepartment(){
            ref var w=ref State.spending;
            if(w.kind==Kind.Empty||w.days>=30)return;
            for(int j=0;j<BuildingCount;j++){
                var t=Tiles[BuildingId(j)];
                if(t.kind==w.kind&&!t.mapped&&Catalog.StaffLimited(t))w.accrued+=Catalog.Upkeep(t);
            }
            w.days++;
        }
    }
    public sealed partial class Mayor {
        Kind pendingDepartment;
        byte proposedCut;
        int cutPage;
        void StageCut(Kind k,int cut){
            pendingDepartment=k;cutPage=0;proposedCut=(byte)Mathf.Clamp(cut,0,100);
        }
        void ConfirmCut(){
            var k=pendingDepartment;
            if(k==Kind.School)wallet.educationCut=proposedCut;
            else if(k==Kind.Clinic)wallet.healthCut=proposedCut;
            else if(k==Kind.Fire)wallet.fireCut=proposedCut;
            else if(k==Kind.Police)wallet.policeCut=proposedCut;
            else return;
            int total=0;
            for(int j=0;j<sim.BuildingCount;j++){
                var t=tiles[sim.BuildingId(j)];
                if(t.kind!=k||t.mapped)continue;
                t.departmentCut=proposedCut;total+=Catalog.Upkeep(t);
            }
            wallet.spending=new SpendingWindow{kind=k,projected=total};
            pendingDepartment=Kind.Empty;sim.Refresh();RefreshMap();
        }
        void CutSheet(float x,float y){
            var k=pendingDepartment;
            Txt(R(x,y,400,36),$"{k}   ·   {100-proposedCut}% limit",20,White,true);
            if(Button(R(x+528,y,82,34),"−10%"))StageCut(k,proposedCut+10);
            if(Button(R(x+620,y,82,34),"+10%"))StageCut(k,proposedCut-10);
            int count=0,risk=0,saving=0;
            int Capacity(Tile t)=>k==Kind.School?t.jobs*Catalog.PupilsPerTeacher:k==Kind.Clinic?
                Catalog.OnDuty(t,(int)(localTime*60)):t.jobs*Catalog.UnitsPerWorker(k);
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];if(t.kind!=k||t.mapped||t.build>0)continue;
                var next=t;next.departmentCut=proposedCut;next.jobs=Mathf.Min(t.jobs,Catalog.JobCapacity(next));
                int change=Catalog.Upkeep(t)-Catalog.Upkeep(next);
                saving+=change;risk+=t.jobs-next.jobs;
                int row=count++-cutPage*5;if(row<0||row>=5)continue;
                float at=y+84+row*44;
                if(Button(R(x,at,236,34),Location(id)+"  ›")){pendingDepartment=Kind.Empty;InspectLot(id);GoToLot(id);return;}
                Txt(R(x+252,at,455,34),$"{Catalog.Funding(t)} → {Catalog.Funding(next)}%    ·    {t.jobs-next.jobs} at risk    ·    {Capacity(t)} → {Capacity(next)} capacity",14,Pearl);
            }
            Txt(R(x,y+43,710,29),$"{count} sites   ·   {risk} filled posts at risk   ·   Estimated savings {Money(saving)}/month",16,Gold,true);
            if(cutPage>0&&Button(R(x,y+309,80,30),"Previous"))cutPage--;
            if(count>(cutPage+1)*5&&Button(R(x+89,y+309,80,30),"Next"))cutPage++;
            Txt(R(x,y+345,705,25),"Current staffing. Applying starts a new 30-day cost comparison.",14,Muted);
            if(Button(R(x,y+388,160,38),"Cancel"))pendingDepartment=Kind.Empty;
            if(PrimaryButton(R(x+465,y+388,242,38),"Apply limit"))ConfirmCut();
        }
        bool showDepartments;
        void DepartmentSheet(){
            float x=W-806,y=100;
            Card(R(x,y,784,523));x+=24;y+=20;
            if(pendingDepartment!=Kind.Empty){CutSheet(x,y);return;}
            if(Button(R(x,y,146,35),"‹   City budget")){showDepartments=false;return;}
            Txt(R(x+168,y,310,35),"Department budgets",21,White,true);
            if(DesignButton(R(x+500,y,175,35),"Trends & reserves","See city accounts")){showDepartments=false;showAccounts=true;return;}
            if(Sym(R(x+696,y,36,35),24,"Close")){Close();return;}
            Txt(R(x,y+59,724,25),"Each site uses the lower of its local budget and department limit.",16,Pearl);
            Txt(R(x,y+87,720,25),"Lowering a limit can release staff. Restoring it opens posts for hiring.",14,Muted);
            void Row(Kind k,string title,ref byte cut){
                int offices=0,jobs=0,limit=0,cost=0;
                for(int j=0;j<sim.BuildingCount;j++){
                    var t=tiles[sim.BuildingId(j)];if(t.kind!=k||t.build>0)continue;
                    offices++;jobs+=t.jobs;limit+=Catalog.JobCapacity(t);cost+=Catalog.Upkeep(t);
                }
                Fill(R(x,y,732,1),Line);
                Txt(R(x,y+12,220,29),title,17,White,true);
                Txt(R(x,y+42,340,24),$"{offices} sites   ·   {jobs} / {limit} staff",14,Muted);
                Txt(R(x+245,y+16,205,29),Money(cost)+" / month",15,Gold,true);
                int delta=Button(R(x+520,y+17,42,36),"−")?10:Button(R(x+686,y+17,42,36),"+")?-10:0;
                Txt(R(x+564,y+17,120,36),(100-cut)+"% limit",16,Mint,true,1);
                if(delta!=0){
                    StageCut(k,cut+delta);
                }
                y+=80;
            }
            y+=134;
            Row(Kind.School,"Education",ref wallet.educationCut);
            Row(Kind.Clinic,"Health care",ref wallet.healthCut);
            Row(Kind.Police,"Police",ref wallet.policeCut);
            Row(Kind.Fire,"Fire",ref wallet.fireCut);
            var w=wallet.spending;
            if(w.kind!=Kind.Empty)Txt(R(x,y,725,26),$"{w.kind}   ·   Day {w.days}/30   ·   Accrued {Money((int)(w.accrued/30))}   ·   Expected by now {Money((int)((long)w.projected*w.days/30))}",14,Mint,true);
        }
    }
}
