#if UNITY_EDITOR
using System;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        internal static void VerifyPlanningChanges(){
            void Check(bool ok,string message){
                if(!ok)throw new InvalidOperationException("Planning check failed. "+message);
            }
            var history=new EarningsHistory();
            history.Settle(3200,0);history.Settle(4100,0);
            Check(history.Crossing==0,"Incomplete wage history");
            history.Settle(4500,0);Check(history.Crossing==1,"Sustained gain");
            history.Settle(3000,0);Check(history.Crossing==0,"Isolated loss");
            history.Settle(3100,50000);Check(history.Crossing==-1,"Wages independent of assets");

            var line=new BusLine{stops=new[]{10,21}};
            int original=RouteKey(line);
            line.stops[1]++;
            Check(original!=RouteKey(line),"Adjacent stops have distinct histories");
            var record=new LineDay();
            record.Accrue(0,0,300);record.Accrue(720,40,600);
            record=JsonUtility.FromJson<LineDay>(JsonUtility.ToJson(record));
            record.Accrue(720,40,600);record.Accrue(1080,55,600);
            Check(record.costMinutes==432000&&record.minutes==1080&&record.observed==55,"Time-weighted bus costs");
            // A same-day trip replay must not advance costs, reset the
            // fare baseline, or make the autosave unreadable.
            record.Accrue(120,2,900);
            record.Accrue(900,50,900);
            record.Accrue(1140,61,600);
            Check(record.minutes==1140&&record.observed==61&&record.costMinutes==468000,"Replayed bus service billed twice");
            var rows=new[]{new LineDay{samples=7,day=1,line=0,priorMinute=367,minutes=1973,costMinutes=200000,
                observed=2029,boarded=750,peak=14},new LineDay{samples=4,day=1,line=1,priorMinute=504,minutes=300,
                costMinutes=90000,observed=159}};
            ValidateLineDays(rows,1);
            Check(rows[0].minutes==0&&rows[0].costMinutes==0&&rows[0].observed==0&&rows[0].peak==14&&
                rows[0].boarded==750&&rows[1].minutes==300&&rows[1].observed==159&&rows[1].costMinutes==90000,
                "Overcounted service should only reset the damaged cost totals");
            rows[0].minutes=-1;
            bool rejected=false;
            try{ValidateLineDays(rows,1);}catch(System.IO.InvalidDataException){rejected=true;}
            Check(rejected,"Negative service duration accepted");
            var site=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,64,56,Index(51,58));
            site.streetLot=false;site.painted=true;site.ring[2].x-=1600;
            Check(site.SurveyShape()==null&&site.PrepareBrush(),"Survey a tapered depot");
            site.Assign(Index(51,60));
            var depot=new Tile{kind=Kind.Parking,design=3,decks=1,level=1};
            Check(Catalog.DepotSlots(depot)==4,"Legacy depot");
            depot=site.YardPlan(depot);
            Check(site.FitsPlan(depot.wings)&&Catalog.DepotSlots(depot)>0,"Surveyed depot stands");
            for(int i=0;i<16;i++)depot.wings.site[i,0]=SiteUse.Grass;
            Check(Catalog.DepotSlots(depot)==0,"Missing apron");

            var code=new DistrictPlan{min=1,max=4,bays=12};
            var proposal=new Tile{kind=Kind.Homes,rules=LotRules.Preset(1),district=code};
            proposal.wings=proposal.rules.Layout(1,1);
            Check(PolicyIssue(Index(50,59),null,proposal,Index(50,58),0)!=null,"Insufficient district parking");
            proposal.district.bays=0;
            Check(PolicyIssue(Index(50,59),null,proposal,Index(50,58),0)==null,"Legal proposal");
            Debug.Log("Planning changes checks passed. District parking, wage crossings, depot access and bus costs.");
        }
    }
}
#endif
