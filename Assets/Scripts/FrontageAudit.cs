using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Geo
    {
        // Set only on a private survey mesh. Real district workers and
        // selection meshes share no counters or mutable global state.
        internal FrontageAudit survey;
    }

    internal sealed class FrontageAudit
    {
        internal readonly Dictionary<string,int> offered=new(),installed=new();
        internal readonly HashSet<string> choices=new();
        internal int modules,substitutions,missing;
        internal void Attempt(string kind)=>offered[kind]=offered.GetValueOrDefault(kind)+1;
        internal void Placed(string kind)=>installed[kind]=installed.GetValueOrDefault(kind)+1;
        internal void Module(string name,string request,string slot,CityKits.Part part,CityKits.Kit kit,bool far){
            if(part==null){missing++;return;}
            modules++;
            if(request!=slot)substitutions++;
            string suffix=far&&kit.parts.TryGetValue(slot+"~",out var distant)&&part==distant?"~":"";
            choices.Add(name+"/"+(request!=slot?request+"->":"")+slot+suffix);
        }
    }

    public sealed partial class Mayor
    {
        // Re-run the mesh builder for the camera's candidate lots in both
        // detail modes. This measures emitted geometry before occlusion.
        bool AuditFrontages(){
            string path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"..","SurveyModels.csv");
            using var output=new StreamWriter(path);
            output.WriteLine("lot,use,distance_m,detail,parcel_width_m,renderer,vertices,modules,substitutions,missing,slots,attempted_and_installed");
            var planes=GeometryUtility.CalculateFrustumPlanes(cam);
            var probe=new Geo();
            var placements=new List<StreetPlacement>();
            int kits=0,blocks=0,addresses=0,allPlaced=0;
            for(int j=0;j<sim.BuildingCount;j++){
                int lot=sim.BuildingId(j);var t=tiles[lot];
                if(!CardLot(lot)||t.build>0||t.mapped)continue;
                var p=Footprint.At(lot,t).Center;
                float h=Max(1,view.heights[lot]);
                float w=t.parcel.Active?t.parcel.Width:t.Width*Size;
                float d=t.parcel.Active?t.parcel.Depth:t.Depth*Size;
                var span=new Vector3(Max(w,d),h,Max(w,d));
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(p+Vector3.up*h*.5f,span)))continue;
                addresses++;
                bool block=t.parcel.Active&&ParcelBook.For(tiles).sites.TryGetValue(lot,out var plan)&&plan.Envelope(t)!=null;
                if(block)blocks++;
                for(int pass=0;pass<2;pass++){
                    probe.Clear();placements.Clear();
                    var audit=probe.survey=new FrontageAudit();
                    probe.low=pass==1;probe.urbanSurfaces=!probe.low;
                    probe.streetLibrary=probe.low?null:view.streetLibrary;probe.placements=placements;
                    probe.origin=p;probe.yaw=view.LotFacing(lot,t);
                    Architecture.Draw(probe,t,StyleSeed(lot%N,lot/N),tiles);
                    if(pass==0&&audit.modules>0)kits++;
                    var metrics=new List<string>();
                    foreach(var pair in audit.offered){
                        int count=audit.installed.GetValueOrDefault(pair.Key);
                        allPlaced+=count;
                        metrics.Add($"{pair.Key} {pair.Value}/{count}");
                    }
                    string renderer=probe.buildingKit??(block?"perimeter":Architecture.CustomModel(t)?"site plan":"local");
                    int range=RoundToInt(Vector3.Distance(p,cam.transform.position));
                    string detail=pass==0?"near":"far";
                    string width=w.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
                    output.WriteLine($"{lot},{t.kind},{range},{detail},{width},{renderer},{probe.Count},{audit.modules},{audit.substitutions},{audit.missing},{string.Join(" | ",audit.choices)},{string.Join(" | ",metrics)}");
                }
            }
            Debug.Log($"Survey models {addresses} camera candidates, {kits} assembled near kits, {blocks} measured blocks, {allPlaced} socket details across both passes");
            return kits>0&&blocks>0&&allPlaced>0;
        }
        IEnumerator SurveyTiming(string label){
            const int frames=90;
            var times=new float[frames];var gpu=new double[frames];int written=0;
            bool timed=FrameTimingManager.IsFeatureEnabled();
            using var calls=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Draw Calls Count");
            for(int i=-20;i<frames;i++){
                if(timed)FrameTimingManager.CaptureFrameTimings();
                yield return null;
                if(i<0)continue;
                times[i]=Time.unscaledDeltaTime*1000;
                if(timed&&FrameTimingManager.GetLatestTimings(1,frameTiming)>0&&frameTiming[0].gpuFrameTime>0)
                    gpu[written++]=frameTiming[0].gpuFrameTime;
            }
            Array.Sort(times);Array.Sort(gpu,0,written);
            string gpu95=written>0?gpu[CeilToInt(written*.95f)-1].ToString("0.0")+" ms":"unavailable";
            string draw=calls.Valid&&calls.Count>0?calls.LastValue.ToString():"unavailable";
            Debug.Log($"Survey timing {label} {cam.pixelWidth}x{cam.pixelHeight} {frames} frames, P95 {times[CeilToInt(frames*.95f)-1]:F1} ms, GPU P95 {gpu95}, last draws {draw}, Unity memory {Profiler.GetTotalAllocatedMemoryLong()/1048576} MiB");
        }
    }
}
