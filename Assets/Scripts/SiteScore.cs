using System;

namespace Haven
{
    // Only the editable ground and the route to the door count here.
    // Park coverage, upgrades and parking demand have their own effects.
    internal readonly struct SiteScore
    {
        internal readonly int key;
        internal readonly byte coverage,layout,planting,access;
        internal readonly ushort trees,shrubs;
        internal bool Rated=>key!=0;
        internal int Total=>layout+planting+access;
        internal int Mood=>Total/30;
        internal int Value=>Total/25;
        internal string Advice=>access==0?"Clear a street path to the door.":
            40-layout>30-planting?(coverage<25?"Grow the footprint to 25% of the site.":"Leave 30% of the site open."):
            planting<30?"Plant trees or shrubs on open ground.":"All site goals met.";

        internal SiteScore(ParkingLot lot,CurveParcel parcel,int signature=1){
            key=signature;
            int cells=0,built=0,seed=Grid.StyleSeed(lot.id%Grid.N,lot.id/Grid.N);
            trees=shrubs=0;
            var plan=lot.plan;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(lot.block!=null){
                    if(!lot.block.Plantable(new UnityEngine.Vector2((x-7.5f)*(lot.width-2)/16,(z-7.5f)*(lot.depth-2)/16)))continue;
                    if(plan.site.At(x,z)==PlantChoice.Tree)trees++;
                    if(plan.site.At(x,z)==PlantChoice.Shrub)shrubs++;
                    continue;
                }
                if(parcel?.Editable(x,z)==false)continue;
                cells++;
                if(plan.Owner(x,z)>=0||plan.site[x,z]==SiteUse.Building){built++;continue;}
                if(plan.site[x,z]!=SiteUse.Grass)continue;
                if(Lot.HasTree(plan,seed,x,z,(lot.width-2)/16,(lot.depth-2)/16,parcel!=null))trees++;
                else if(plan.site.At(x,z)==PlantChoice.Shrub)shrubs++;
            }
            if(lot.block!=null){
                cells=256;
                built=Math.Min(cells,(int)Math.Round(cells*lot.block.area/Math.Max(1,(int)parcel.fit.area)));
                if(lot.block.GardenTree)trees++;
            }
            if(parcel?.gardenPoints!=null){
                for(int i=0;i<parcel.gardenPoints.Length;i++){
                    if(parcel.YardAt(i)==1)trees++;
                    if(parcel.YardAt(i)==2)shrubs++;
                }
            }
            cells=Math.Max(1,cells);
            coverage=(byte)(100*(built*4-(lot.block==null?plan.site.MissingQuarters:0))/(cells*4));
            // Full layout credit at 25–70% coverage. One tree per ten
            // editable cells earns full planting credit, or twice as many shrubs.
            layout=(byte)Math.Min(40,Math.Min(40*coverage/25,40*(100-coverage)/30));
            planting=(byte)Math.Min(30,150*(2*trees+shrubs)/cells);
            access=(byte)(lot.fromStreet==null?0:30);
        }
    }

    public sealed partial class Mayor
    {
        SiteScore initialScore,previewScore;
        ParkingLot scoredPlan;
        SiteScore DraftScore(){
            var lot=DraftAccess();
            if(lot!=null && lot!=scoredPlan){
                scoredPlan=lot;
                previewScore=new SiteScore(lot,DraftParcel);
            }
            return previewScore;
        }
        void ScoreCard(float y,SiteScore score,bool preview,bool pending){
            if(!score.Rated)return;
            const float x=22;
            LotCard(R(x,y,300,203));
            Txt(R(x+16,y+9,155,28),preview?"Site preview":"Site design",17,White,true);
            int change=score.Total-initialScore.Total;
            string delta=preview?$"  ({change:+0;-0;0})":"";
            Txt(R(x+161,y+9,123,28),score.Total+"/100"+delta,16,change<0&&preview?Gold:Mint,true,2);
            void Row(int top,string name,string detail,int points,int limit){
                Txt(R(x+16,y+top,85,23),name,14,White);
                Txt(R(x+101,y+top,125,23),detail,13,Muted);
                Txt(R(x+226,y+top,58,23),points+"/"+limit,14,points==limit?Mint:White,true,2);
            }
            Row(43,"Layout",score.coverage+"% built",score.layout,40);
            Row(69,"Planting",$"{score.trees} trees · {score.shrubs} shrubs",score.planting,30);
            Row(95,"Access",score.access==0?"No door route":"Door reachable",score.access,30);
            Fill(R(x+16,y+124,268,1),Line);
            string caption=pending?"On completion":"Site bonuses";
            if(preview && PaintingSite)caption="Release to update";
            else if(preview && initialScore.Rated)
                caption=$"Change   {score.Mood-initialScore.Mood:+0;-0;0} mood    {score.Value-initialScore.Value:+0;-0;0} land value";
            Txt(R(x+16,y+130,270,22),caption,13,Muted);
            Txt(R(x+16,y+150,270,22),$"+{score.Mood} base mood     +{score.Value} land value",15,Mint,true);
            Txt(R(x+16,y+174,273,21),score.Advice,13,score.Total==100?White:Gold);
        }
    }
}
