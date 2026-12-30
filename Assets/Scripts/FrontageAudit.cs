using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        internal readonly Dictionary<string,int> rejected=new();
        internal readonly List<string> records=new();
        internal readonly Dictionary<string,int> placedProps=new();
        string surface,source,requested,resolved;
        internal void Prop(string request,string actual,bool placed){
            if(placed)placedProps[actual]=placedProps.GetValueOrDefault(actual)+1;
            records.Add($"{actual.Split('/')[0]},{actual},{request},0,ground,{(placed?request==actual?"placed":"style override":"missing slot")}");
        }
        internal void Reject(string kind,string reason){
            records.Add($"{kind},{source},{requested},{resolved},{surface},{reason}");
            string key=kind+"/"+reason;
            rejected[key]=rejected.GetValueOrDefault(key)+1;
        }
        internal readonly List<string> sequence=new();
        internal int modules,substitutions,missing,bays;
        internal void Attempt(string kind,string target="wall"){
            surface=target;offered[kind]=offered.GetValueOrDefault(kind)+1;
        }
        internal void Placed(string kind){
            installed[kind]=installed.GetValueOrDefault(kind)+1;
            records.Add($"{kind},{source},{requested},{resolved},{surface},placed");
        }
        internal void Module(string name,string request,string slot,CityKits.Part part,CityKits.Kit kit,bool far){
            source=name;requested=request;
            resolved=part==null?"":slot+(far&&kit.parts.TryGetValue(slot+"~",out var lod)&&lod==part?"~":"");
            records.Add($"module,{source},{requested},{resolved},assembly,{(part==null?"missing":request==slot?"selected":"empty or placeholder slot")}");
            if(part==null){missing++;return;}
            modules++;
            if(request!=slot)substitutions++;
            string suffix=far&&kit.parts.TryGetValue(slot+"~",out var distant)&&part==distant?"~":"";
            choices.Add(name+"/"+(request!=slot?request+"->":"")+slot+suffix);
        }
    }

    public sealed partial class HarborView
    {
        // Unity visibility is for the parent district, not a pixel test on a lot.
        internal string DistrictPass(int id){
            int i=BlockId(id);
            if(!filters[i]||!blocks[i]||blocks[i].vertexCount==0)return "pending";
            var r=filters[i].GetComponent<MeshRenderer>();
            return (coarse[i]?"far":"near")+(r&&r.isVisible?" visible":" culled");
        }
    }

    // Created only during a diagnostic flight. Count a bus by line and vehicle
    // and a car by its owner's actor identity. One row per observed state.
    internal sealed class FleetAudit
    {
        public static FleetAudit current;
        readonly Dictionary<(int id,string state,string model),string> observed=new();
        internal static string Identity(StreetActor a,int model)=>a.Scooter?"E-scooter":a.CargoCycle?"Cargo cycle":a.Bicycle?"Bicycle":
            a.Special!=0||model<0?a.VehicleName:ImportedFleet.Names[model];
        internal void Observe(StreetActor a,int model,float range){
            string state=a.Scooter?"scooter":a.Bicycle?"cycle":a.Special!=0?"special "+a.Special:a.Urgent?"response":a.Collecting?"collection":
                a.Kind==StreetKind.Parked?"parked":a.Freight?"delivery":a.Taxi?"taxi":"moving";
            if(a.Bicycle||a.Special!=0)model=-1;
            Add(a.Id,state,model,Identity(a,model),range,ImportedFleet.Paint(a.CarOwner,model),a.CarOwner);
        }
        internal void Add(int id,string state,int model,string name,float range,int paint,int? owner=null){
            string key=state.StartsWith("line ")?$"coach/{state}/{id}":$"{state}/{owner??id}/{name}";
            observed.TryAdd((id,state,key),$"{id},{state},{name},{(model>=0?"supplied":"original")},{RoundToInt(range)},{paint},{key},{owner??id}");
        }
        internal int Save(string destination=null){
            string path=destination??Path.Combine(Path.GetDirectoryName(Application.dataPath),"..","SurveyFleet.csv");
            using var file=new StreamWriter(path);
            file.WriteLine("actor,state,model,source,first_distance_m,paint,model_key,owner");
            foreach(var record in observed.Values)file.WriteLine(record);
            return observed.Count;
        }
    }

    public sealed partial class Mayor
    {
        // Re-run the mesh builder for the camera's candidate lots in both
        // detail modes. This measures emitted geometry before occlusion.
        Dictionary<string,int> proofProps;
        int surveyHome=-1,nearBays,farBays,windowBays,doorRejects;
        // Regional structures are already assembled by the map renderer.
        // Record their status without invoking a different procedural builder.
        IEnumerator SurveyMapped(string mode){
            int center=-1;
            for(int j=0;j<sim.BuildingCount;j++){
                int lot=sim.BuildingId(j);
                if(tiles[lot].mapped&&CardLot(lot)){center=lot;break;}
            }
            if(center<0){Debug.LogError("Survey failed missing regional building "+mode);yield break;}
            RememberCardCamera();
            foreach(int range in new[]{33,125,376}){
                focus=goal=Footprint.At(center,tiles[center]).Center+Vector3.up*5;
                tilt=goalTilt=38;angle=goalAngle=-23;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);yield return null;
                AuditFrontages("Survey"+mode+range);
                if(!Bay.AzureStreets||nearBays!=0||farBays!=0)Debug.LogError("Survey failed regional style leak "+mode);
                else Debug.Log($"Survey regional {mode} at {range} m retained mapped architecture");
            }
            ResumeCardCamera();view.Rebuild(true);
        }
        bool AuditFrontages(string report="SurveyModels",string folder=null){
            surveyHome=-1;nearBays=farBays=0;
            windowBays=doorRejects=0;
            float bestAngle=-1;
            string path=Path.Combine(folder??Path.Combine(Path.GetDirectoryName(Application.dataPath),".."),report+".csv");
            using var details=new StreamWriter(Path.ChangeExtension(path,"details.csv"));
            details.WriteLine("lot,role,detail,parent,kind,family,requested,resolved,surface,result");
            using var output=new StreamWriter(path);
            output.WriteLine("lot,use,distance_m,detail,parcel_width_m,renderer,vertices,modules,substitutions,missing,slots,attempted_and_installed,city,form,selection,street_bays,parent_renderer,rejected,sequence");
            var planes=GeometryUtility.CalculateFrustumPlanes(cam);
            var probe=new Geo();
            var placements=new List<StreetPlacement>();
            int kits=0,blocks=0,addresses=0,allPlaced=0;
            for(int j=0;j<sim.BuildingCount;j++){
                int lot=sim.BuildingId(j);var t=tiles[lot];
                if(!CardLot(lot)||t.build>0)continue;
                var p=Footprint.At(lot,t).Center;
                float h=Max(1,view.heights[lot]);
                float w=t.parcel.Active?t.parcel.Width:t.Width*Size;
                float d=t.parcel.Active?t.parcel.Depth:t.Depth*Size;
                var span=new Vector3(Max(w,d),h,Max(w,d));
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(p+Vector3.up*h*.5f,span)))continue;
                addresses++;
                if(t.mapped){
                    details.WriteLine($"{lot},{t.kind},regional,{view.DistrictPass(lot)},building,mapped,,,regional,protected geometry");
                    int metres=RoundToInt(Vector3.Distance(p,cam.transform.position));
                    output.WriteLine($"{lot},{t.kind},{metres},regional,,mapped,,0,0,0,,,{city},{t.kind},protected,0,{view.DistrictPass(lot)},regional geometry,");
                    continue;
                }
                bool block=t.parcel.Active&&ParcelBook.For(tiles).sites.TryGetValue(lot,out var plan)&&plan.Envelope(t)!=null;
                if(block)blocks++;
                for(int pass=0;pass<2;pass++){
                    probe.Clear();placements.Clear();
                    var audit=probe.survey=new FrontageAudit();
                    probe.low=pass==1;probe.urbanSurfaces=!probe.low;
                    probe.streetLibrary=probe.low?null:view.streetLibrary;probe.placements=placements;
                    probe.origin=p;probe.yaw=view.LotFacing(lot,t);
                    Architecture.Draw(probe,view.Dressed(t,lot),StyleSeed(lot%N,lot/N),tiles);
                    if(pass==0&&audit.modules>0)kits++;
                    var metrics=new List<string>();
                    foreach(var pair in audit.offered){
                        int count=audit.installed.GetValueOrDefault(pair.Key);
                        allPlaced+=count;
                        metrics.Add($"{pair.Key} {pair.Value}/{count}");
                    }
                    string renderer=probe.buildingKit??(block?"perimeter":Architecture.CustomModel(t)?"site plan":"local");
                    if(pass==0){
                        windowBays+=audit.installed.GetValueOrDefault("Display");
                        doorRejects+=audit.rejected.GetValueOrDefault("Display/entrance");
                    }
                    if(audit.bays>0){
                        if(pass==0){
                            nearBays+=audit.bays;
                            float angle=Abs(DeltaAngle(0,Repeat(t.parcel.yaw+45,90)-45));
                            if(block&&angle>bestAngle){surveyHome=lot;bestAngle=angle;}
                        }else farBays+=audit.bays;
                    }
                    string form=Catalog.Mixed(t)?"mixed":t.kind!=Kind.Homes?t.kind.ToString():
                        t.wings.Tallest>=9?"tower":t.wings.Tallest>2?"apartment":t.wings.Tallest==0&&Architecture.InteriorModelLevel(t)>2?"apartment":"house";
                    string selection=audit.bays>0?"fitted wall":probe.buildingKit!=null?"assembled kit":
                        t.district.historic||t.retainShell?"protected":t.style.Key!=0?"custom finish":
                        Architecture.RegionalHome(t,Bay.World)?"regional":block?"perimeter shell":
                        Catalog.Mixed(t)?"mixed base":Architecture.CustomModel(t)?"site plan":"original design";
                    int range=RoundToInt(Vector3.Distance(p,cam.transform.position));
                    string detail=pass==0?"near":"far";
                    string prefix=$"{lot},{t.kind},{detail},{view.DistrictPass(lot)},";
                    details.WriteLine(prefix+$"building,{renderer},,,{form},{selection}");
                    foreach(var entry in audit.records)details.WriteLine(prefix+entry);
                    if(pass==0&&proofProps!=null)foreach(var pair in audit.placedProps)
                        proofProps[pair.Key]=proofProps.GetValueOrDefault(pair.Key)+pair.Value;
                    string width=w.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
                    output.WriteLine($"{lot},{t.kind},{range},{detail},{width},{renderer},{probe.Count},{audit.modules},{audit.substitutions},{audit.missing},{string.Join(" | ",audit.choices)},{string.Join(" | ",metrics)},{city},{form},{selection},{audit.bays},{view.DistrictPass(lot)},{string.Join(" | ",audit.rejected.Select(x=>x.Key+" "+x.Value))},{string.Join(" | ",audit.sequence)}");
                }
            }
            Debug.Log($"Survey models {addresses} camera candidates, {kits} assembled near kits, {blocks} measured blocks, {allPlaced} socket details across both passes");
            Debug.Log($"Survey fitted {nearBays} near and {farBays} far apartment modules. Street sample {surveyHome} bearing offset {bestAngle:F1}");
            return kits>0&&blocks>0&&allPlaced>0;
        }
        IEnumerator SurveyTiming(string label,int frames=90){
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
