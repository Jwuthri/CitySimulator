using UnityEngine;
namespace Haven {
    public sealed partial class CityState {
        // Withheld percentages leave earlier cities unrestricted.
        public byte educationCut,healthCut,policeCut,fireCut;
        internal byte DepartmentCut(Kind k)=>k switch{
            Kind.School=>educationCut,Kind.Clinic=>healthCut,Kind.Police=>policeCut,Kind.Fire=>fireCut,_=>0
        };
    }
    public sealed partial class Mayor {
        bool showDepartments;
        void DepartmentSheet(){
            float x=W-806,y=100;
            Card(R(x,y,784,523));x+=24;y+=20;
            if(Button(R(x,y,146,35),"‹   City budget")){showDepartments=false;return;}
            Txt(R(x+168,y,454,35),"Department budgets",21,White,true);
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
                    cut=(byte)Mathf.Clamp(cut+delta,0,100);sim.Refresh();RefreshMap();
                }
                y+=80;
            }
            y+=134;
            Row(Kind.School,"Education",ref wallet.educationCut);
            Row(Kind.Clinic,"Health care",ref wallet.healthCut);
            Row(Kind.Police,"Police",ref wallet.policeCut);
            Row(Kind.Fire,"Fire",ref wallet.fireCut);
        }
    }
}
