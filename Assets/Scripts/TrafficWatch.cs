using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A shortcut to actual intersections on this map. Repeat to cycle
        // between distinct junctions, leaving the time of day untouched.
        int lastCrossing=-1;
        void WatchJunction(){
            var network=traffic.Signals(FastRouteRevision);
            int best=-1;
            float score=float.PositiveInfinity;
            for(int i=0;i<network.Arms.Count;){
                var arm=network.Arms[i];int end=i+1;
                while(end<network.Arms.Count&&network.Arms[end].id==arm.id)end++;
                var delta=arm.center-focus;
                float rank=delta.sqrMagnitude;
                if(end-i<4)rank+=3300;
                if(!arm.mapped)rank-=tiles[arm.id].traffic*19;
                if(arm.id==lastCrossing && delta.sqrMagnitude<26*26)rank+=120000;
                if(rank<score){best=i;score=rank;}
                i=end;
            }
            if(best<0){Notify("No signalized junctions yet");return;}
            var picked=network.Arms[best];
            lastCrossing=picked.id;
            PickTool(0);following=false;vessel=-1;fastDays=false;
            goal=picked.center+Vector3.up*1.1f;
            goalDistance=68;
            // Score sight lines to each stop line, not just the centre.
            // This is a one-off search when the shortcut is pressed.
            float lowest=float.PositiveInfinity;
            float reference=picked.mapped?Atan2(picked.approach.x,picked.approach.z)*Rad2Deg:0;
            for(int angleIndex=0;angleIndex<8;angleIndex++)
            for(int pitchIndex=0;pitchIndex<3;pitchIndex++){
                float yaw=reference+90*(angleIndex/2)+((angleIndex&1)==0?-21:21);
                float pitch=(picked.mapped?52:47)+pitchIndex*9;
                Vector3 eye=goal-Quaternion.Euler(pitch,yaw,0)*Vector3.forward*goalDistance;
                float cost=pitchIndex*1.45f+Abs(DeltaAngle(angle,yaw))*.005f;
                for(int j=best;j<network.Arms.Count&&network.Arms[j].id==picked.id;j++){
                    var leg=network.Arms[j];
                    for(int k=0;k<=2;k++){
                        var p=leg.center-leg.approach*(leg.stop+k*6)+Vector3.up*1.3f;
                        for(int n=1;n<=12;n++){
                            var sample=Vector3.Lerp(p,eye,n/13f);
                            if(view.heights[MappedStreets.TileAt(sample)]>sample.y){
                                cost+=3-k;break;
                            }
                        }
                    }
                }
                if(cost<lowest){lowest=cost;goalTilt=pitch;goalAngle=yaw;}
            }
            if(rate!=0)SetSpeed(1);
            Notify("Intersection   ·   Click a car to follow");
        }
    }
}
