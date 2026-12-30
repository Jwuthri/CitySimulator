using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly struct Offer
        {
            internal readonly Footprint box;
            internal readonly int local,market,capacity,room,score;
            internal readonly string issue;
            internal Offer(Footprint b,int demand,int accessible,int need,int fits,int distance,string reason){
                box=b;local=demand;market=accessible;capacity=need;room=fits;issue=reason;
                score=(issue==null?10000:0)+local*5+Min(100,fits)-distance;
            }
        }
        readonly List<Offer> offers=new();
        readonly Dictionary<int,int> vacancies=new();
        int finderKind,finderTier,finderCenter,finderRevision,locatedOffer=-1;
        string finderGroup;
        Tile finderPlan;
        void FindSites(int kind,int group,string label){
            finderKind=kind;finderTier=group;finderGroup=label;locatedOffer=-1;
            finderCenter=Index(Clamp(RoundToInt(goal.x/Size),0,N-1),Clamp(RoundToInt(goal.z/Size),0,N-1));
            RankSites();
        }
        // Each alternative is surveyed independently against the same network snapshot.
        void RankSites(){
            offers.Clear();finderRevision=sim.Revision;
            var rule=lotSettings[finderKind];rule.bands=(byte)(finderTier==0?3:0);
            finderPlan=new Tile{kind=(Kind)finderKind,design=design[finderKind],income=finderTier,rules=rule};
            if(rule.Planned)finderPlan.wings=rule.Layout(rule.minFloors,finderPlan.design,false);
            bool home=finderPlan.kind==Kind.Homes;
            vacancies.Clear();
            if(home)for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var site=tiles[id];
                if(site.group<=0||site.build>0||Catalog.ForSale(site)||site.lotParent!=0||!site.connected)continue;
                int posts=Catalog.JobCapacity(site)-Catalog.FilledJobs(site);
                if(posts>0)vacancies[site.group]=vacancies.GetValueOrDefault(site.group)+posts;
            }
            int cx=finderCenter%N,cz=finderCenter/N;
            for(int z=Max(0,cz-22);z<=Min(N-1,cz+22);z++)
            for(int x=Max(0,cx-22);x<=Min(N-1,cx+22);x++){
                int id=Index(x,z);
                if(tiles[id].kind!=Kind.Empty||tiles[id].land!=Land.Plain)continue;
                int distance=Abs(cx-x)+Abs(cz-z);
                if(distance>22)continue;
                var b=new Footprint(x,z,1,1);
                int road=sim.SiteFront(b);
                // Include the back edge of a street so a lost residential connection is visible.
                if(road<0||Abs(x-road%N)+Abs(z-road/N)>2||CheckSite(b)!=null)continue;
                var t=b.SizeTile(DistrictPlan.Apply(finderPlan,tiles[id].district,id),id);
                var state=sim.SurveyPermit(t,b,out int local,out int front,out int available,null);
                int need=CitySim.OpeningSize(t);
                string issue=state==Permit.Size?$"Fits {available} of {need}":state==Permit.Review||state==Permit.Ready?null:PermitHint(state);
                issue??=PolicyIssue(id,null,t,front,view.LotFacing(id,t));
                int network=front<0?0:sim.SiteGroup(b);
                int availableMarket=home?vacancies.GetValueOrDefault(network):sim.SiteCustomers(network);
                offers.Add(new Offer(b,local,availableMarket,need,available,distance,issue));
            }
            offers.Sort((a,b)=>a.score==b.score?a.box.Address.CompareTo(b.box.Address):b.score.CompareTo(a.score));
            // Reserve one explanatory example if all eight best results are clear.
            if(offers.Count>8){
                int blocked=offers.FindIndex(o=>o.issue!=null);
                if(blocked>=8)offers[7]=offers[blocked];
                offers.RemoveRange(8,offers.Count-8);
            }
        }
        void StageOffer(Offer o){
            if(CheckSite(o.box)!=null||finderRevision!=sim.Revision){RankSites();return;}
            int kind=finderKind;finderKind=0;
            PickTool(kind);tier[kind]=finderTier;lotSettings[kind]=finderPlan.rules;
            paintLots=rowLots=followRoad=false;
            hover=o.box.Address;previewLot=o.box;singleBend=false;
            GoToLot(hover,122);
            // Reuse the editable single-title quote. No construction or money changes here.
            HoldRow(finderPlan);
        }
        void SiteResults(float x,float y){
            if(finderRevision!=sim.Revision)RankSites();
            bool home=finderPlan.kind==Kind.Homes;
            LotCard(R(x,y,728,455));x+=16;
            Txt(R(x,y+10,395,33),Names[finderKind]+"   /   "+finderGroup+"   ·   Day "+wallet.Day,18,White,true);
            if(Button(R(x+458,y+10,128,33),"Search here")){FindSites(finderKind,finderTier,finderGroup);return;}
            if(Button(R(x+593,y+10,103,33),"‹ Groups")){finderKind=0;return;}
            Txt(R(x,y+47,690,25),"Single plots near "+Location(finderCenter)+"   ·   Each tested separately   ·   "+(home?"Unfilled posts on this network":"Potential customers on this network"),13,Pearl);
            void Cell(int left,int w,float top,string value,Color ink)=>Txt(R(x+left,top,w,30),value,13,ink,true);
            Cell(5,95,y+77,"Address",Muted);Cell(104,52,y+77,"City",Muted);Cell(160,52,y+77,"Local",Muted);
            Cell(215,88,y+77,home?"Open jobs":"Residents",Muted);Cell(308,74,y+77,home?"People":"Posts",Muted);
            Cell(384,205,y+77,"Permit check",Muted);
            int i=0;
            foreach(var o in offers){
                float top=y+110+38*i++;
                bool highlight=R(x,top-2,696,34).Contains(mouseUI);
                Fill(R(x,top-2,696,34),highlight?HoverHarbor:locatedOffer==o.box.Address?Selected:Recess,5);
                var tone=o.issue==null?Mint:Gold;
                Cell(5,95,top,Location(o.box.Address),White);Cell(104,52,top,sim.Stats.Demand.For(finderPlan)+"%",Pearl);
                Cell(160,52,top,o.local+"%",tone);Cell(215,88,top,o.market.ToString("N0"),White);
                Cell(308,74,top,o.capacity.ToString(),White);Cell(384,212,top,o.issue??"Ready for review",tone);
                if(highlight||locatedOffer==o.box.Address){
                    var p=cam.WorldToScreenPoint(o.box.Center+Vector3.up*1.5f);
                    float px=p.x/scale,py=H-p.y/scale;
                    if(p.z>0&&py>72&&py<BarTop-10&&px>42&&px<W-42&&(px>x+720||py<y-15)){
                        float left=py<y-15?px-42:Max(px-42,x+718);
                        Fill(R(left,py-39,84,27),DeepHarbor,7);
                        Txt(R(left,py-39,84,27),Location(o.box.Address),13,tone,true,1);
                        Fill(R(px-2,py-12,4,12),tone,2);
                        Fill(R(px-5,py-4,10,10),tone,5);
                    }
                }
                if(Action(R(x,top,595,30),"Locate   ·   Opening market fits "+o.room+"   ·   "+(o.issue??"Review required"))){locatedOffer=o.box.Address;GoToLot(o.box.Address,122);}
                if(LotTab(R(x+600,top-1,91,32),"Quote  ›",false)){StageOffer(o);return;}
            }
            if(i==0)Txt(R(x,y+140,685,36),"No clear plots nearby. Move along a street and search again.",16,Gold,true);
            Txt(R(x,y+415,697,29),"Select a row to locate it. Quote opens a staged plan. Blocked permits must wait for service or demand.",13,Pearl);
        }
    }
}
