using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Draws another day's map. Only blocks with a changed lot are meshed again,
    // nearest first and a few milliseconds a frame.
    public sealed partial class HarborView
    {
        Tile[] present;
        CitySim presentStaff;
        int[] scaffolds;
        readonly float[] blockKeys=new float[Chunks];
        readonly int[] blockQueue=new int[Chunks];
        internal bool InPast=>present!=null;

        internal void EnterPast(Tile[] past){
            present=map;map=past;region?.Show(past);
            presentStaff=staffReports;staffReports=null;
            // Today's scaffolds do not belong on yesterday's houses.
            scaffolds=HomeWorks.ToArray();HomeWorks.Clear();
            ShowLots(scaffolds);
        }
        internal void LeavePast(List<int> lots){
            map=present;present=null;region?.Show(map);
            staffReports=presentStaff;presentStaff=null;
            HomeWorks.UnionWith(scaffolds);
            lots.AddRange(scaffolds);scaffolds=null;
            ShowLots(lots);
        }
        internal void ShowLots(IReadOnlyList<int> lots){
            if(lots.Count==0)return;
            Changed(false,null,lots);
            foreach(int lot in lots)InvalidateBlock(BlockId(lot),false);
            lastMirror=-1;
        }

        // Returns how many visible blocks still show another day.
        internal int RebuildPast(double milliseconds){
            var eye=cam.transform.position;
            if(dirtyBlocks==0){Rebuild();return 0;}
            GeometryUtility.CalculateFrustumPlanes(cam,motionPlanes);
            int n=0;
            for(int i=0;i<Chunks;i++){
                if(!dirty[i])continue;
                immediate[i]=false;
                var center=Pos(i%Across*Block+Block/2,i/Across*Block+Block/2)+Vector3.up*40;
                bool seen=true;
                for(int k=0;k<6&&seen;k++)seen=motionPlanes[k].GetDistanceToPoint(center)>-Block*Size*1.5f;
                if(!seen)continue;
                blockQueue[n]=i;blockKeys[n++]=(center-eye).sqrMagnitude;
            }
            if(n==0){Rebuild();return 0;}
            Array.Sort(blockKeys,blockQueue,0,n);
            double deadline=Time.realtimeSinceStartupAsDouble+milliseconds*.001;
            if(staging>=0&&(stagingObsolete||scratch.low!=NeedsCoarse(staging,eye,out _))){
                scratch.plants=null;
                if(!scratch.low&&coarse[staging])plantingPlans[staging]=null;
                if(plants!=null)plants.capture=null;
                staging=-1;
            }
            if(staging>=0&&!FinishBlock(deadline))return n;
            int left=n;
            for(int k=0;k<n&&Time.realtimeSinceStartupAsDouble<deadline;k++){
                int i=blockQueue[k];
                if(!dirty[i]){left--;continue;}
                bool low=NeedsCoarse(i,eye,out float distance);
                StartBlock(i,low,PlantLevel(i,distance,low));
                if(!FinishBlock(deadline))break;
                left--;
            }
            pending=true;
            return left;
        }
    }
}
