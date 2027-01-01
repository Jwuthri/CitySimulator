using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class Passengers
    {
        internal MetroLanding CrowdPlatform(int network,int visit){
            var t=lines[network];
            int stop=PlatformIndex(t.stops.Length,visit);
            return metro.Lines[network-M].track.Profile.landings[2*stop+(visit>=t.stops.Length-1?1:0)];
        }
    }

    public sealed partial class Transit
    {
        // Seated trips skip the expensive street route pool. For nearby
        // trains reuse the same manifest as the interior camera, including
        // coach, outfit, boarding doorway and exact transfer time.
        readonly List<Ticket> carTickets=new List<Ticket>(162);
        readonly List<int> extraSeats=new List<int>(162);
        readonly Matrix4x4[][] riders=new Matrix4x4[8][];
        readonly Vector4[][] riderPose=new Vector4[8][];
        readonly int[] riderCounts=new int[8];
        internal int VisibleRiders{get;private set;}

        void DrawMetroRiders(Camera camera)
        {
            VisibleRiders=0;
            if(!LocalTraffic&&Cutaway<0)return;
            for(int n=Passengers.M;n<Passengers.R;n++){
                var t=passengers.lines[n];
                if(t==null)continue;
                bool plan=Cutaway==n;
                void Upright(Vector3 foot,Vector3 facing,int id){
                    int style=id%8;
                    if(riderCounts[style]>=512||facing.sqrMagnitude<.01f)return;
                    var people=riders[style]??=new Matrix4x4[512];
                    var motion=riderPose[style]??=new Vector4[512];
                    motion[riderCounts[style]]=StreetModels.Resident(-1,id);
                    people[riderCounts[style]++]=Matrix4x4.TRS(foot,Quaternion.LookRotation(facing),Vector3.one);
                    VisibleRiders++;
                }
                if(t.platform!=null)for(int j=0;j<t.platform.Length;j++){
                    if(t.platform[j]==0)continue;
                    var p=passengers.CrowdPlatform(n,j);
                    if((!plan&&!p.High)||(p.origin-eye).sqrMagnitude>125*125)continue;
                    // Leave the tactile strip and stairwell clear. The panel
                    // retains the full count when the visible platform fills.
                    for(int q=0;q<Min(t.platform[j],88);q++){
                        int id=Passengers.EntryLook(n,j,q);
                        var foot=p.At(p.edge+.76f+q/44*.66f,MetroLanding.Floor,
                            ((q*17)%44-21.5f)*.74f+(id%9-4)*.022f);
                        Upright(foot,Vector3.Cross(p.forward,Vector3.up)+p.forward*((id%11-5)*.08f),id);
                    }
                }
                for(int vehicle=0;vehicle<t.fleet;vehicle++){
                    if(t.load[vehicle]==0)continue;
                    var center=passengers.Pose(new Ticket{network=n,vehicle=vehicle,seat=t.seats/2},hour*60).center;
                    if((center-eye).sqrMagnitude>125*125||
                        !GeometryUtility.TestPlanesAABB(planes,new Bounds(center,Vector3.one*39)))continue;
                    passengers.VisitOnboard(n,vehicle,carTickets);
                    if(t.standing!=null)for(int r=0;r<t.standing[vehicle];r++){
                        int cars=t.seats/54,car=r%cars;
                        var pose=passengers.Pose(new Ticket{network=n,vehicle=vehicle,seat=car*54+27},hour*60);
                        if(!plan&&MetroProfile.Underground(n,pose.center.y))continue;
                        var side=Vector3.Cross(Vector3.up,pose.forward);
                        var middle=passengers.Pose(new Ticket{network=n,vehicle=vehicle,seat=car*54+26},hour*60);
                        int slot=(r/cars*7+vehicle)%Passengers.Aisle;
                        var foot=(pose.center+middle.center)*.5f+pose.forward*((slot-8.5f)*.52f);
                        Upright(foot,(slot&2)==0?side:-side,Passengers.EntryLook(n,vehicle,162+r));
                    }
                    passengers.EntrySeats(n,vehicle,carTickets,extraSeats);
                    foreach(int seat in extraSeats){
                        var pose=passengers.Pose(new Ticket{network=n,vehicle=vehicle,seat=seat},hour*60);
                        if(!plan&&MetroProfile.Underground(n,pose.center.y))continue;
                        int id=Passengers.EntryLook(n,vehicle,seat),style=id%8;
                        if(riderCounts[style]>=512)continue;
                        var seats=riders[style]??=new Matrix4x4[512];
                        var motion=riderPose[style]??=new Vector4[512];
                        var facing=Vector3.Cross(Vector3.up,pose.forward)*((seat&2)==0?1:-1);
                        if(facing.sqrMagnitude<.01f)continue;
                        motion[riderCounts[style]]=StreetModels.Dress(new Vector4(.1f*Sin(id%31+hour*2988),.052f,1,-10),id);
                        seats[riderCounts[style]++]=Matrix4x4.TRS(pose.center,Quaternion.LookRotation(facing),Vector3.one);
                        VisibleRiders++;
                    }
                    foreach(var ticket in carTickets){
                        var pose=passengers.Pose(ticket,hour*60);
                        if(!plan&&MetroProfile.Underground(n,pose.center.y))continue;
                        if(!sim.TravelerAt(ticket.home,ticket.member,out var c)||c.Id!=ticket.id)continue;
                        int style=StreetActor.Look(c);
                        if(riderCounts[style]>=512)continue;
                        var seats=riders[style]??=new Matrix4x4[512];
                        var along=pose.forward;
                        var across=new Vector3(along.z,0,-along.x).normalized;
                        float enter=hour*60-ticket.aboard,leave=ticket.exit-hour*60;
                        float t0=SmoothStep(0,1,Min(enter,leave)/.056f);
                        // Keep the exit door on the arrival platform side even
                        // when a terminus reverses the cab during the dwell.
                        var door=pose.door;
                        if(leave<.056f&&hour*60>=ticket.arrive)door=passengers.Pose(ticket,ticket.exit).door;
                        var inset=door-across*Sign(Vector3.Dot(door-pose.center,across))*.59f;
                        var foot=t0<.34f?Vector3.Lerp(door,inset,t0/.34f):
                            Vector3.Lerp(inset,pose.center,(t0-.34f)/.66f);
                        var dir=t0<1?(enter<leave?1:-1)*(t0<.34f?inset-door:pose.center-inset):
                            across*((ticket.seat&2)==0?1:-1);
                        if(dir.sqrMagnitude<.01f)dir=along;
                        var motion=riderPose[style]??=new Vector4[512];
                        // Use the same ticket clock in reverse before exit.
                        // Turn into the seat before folding the knees. Keep
                        // passenger counts and the door schedule unchanged.
                        float elapsed=Min(enter,leave);
                        float sit=SmoothStep(0,1,InverseLerp(.049f,.061f,elapsed));
                        float look=.124f*Sin(c.Id%31+hour*3600*.83f);
                        var facing=Quaternion.LookRotation(dir);
                        if(t0<1&&elapsed>.036f){
                            var seatFacing=across*((ticket.seat&2)==0?1:-1);
                            if(seatFacing.sqrMagnitude>.01f)
                                facing=Quaternion.Slerp(facing,Quaternion.LookRotation(seatFacing),
                                    SmoothStep(0,1,InverseLerp(.036f,.055f,elapsed)));
                        }
                        int frame=(int)((enter<leave?t0:1-t0)*84)%48;
                        motion[riderCounts[style]]=elapsed<.049f?StreetModels.Resident(frame,c.Id):
                            StreetModels.Dress(new Vector4(look,.052f,sit,-10),c.Id);
                        seats[riderCounts[style]++]=Matrix4x4.TRS(foot,facing,Vector3.one);
                        VisibleRiders++;
                    }
                }
                var ink=plan?platformMaterial:material;
                for(int style=0;style<8;style++){
                    int count=riderCounts[style];
                    if(count==0)continue;
                    if(!plan){
                        streetLibrary.Actors(new RenderParams(ink){camera=camera,shadowCastingMode=ShadowCastingMode.Off,
                            receiveShadows=false,lightProbeUsage=LightProbeUsage.Off},
                            TransitModels.PersonDetail+style*StreetPeople.WalkFrames,riders[style],count,riderPose[style]);
                        riderCounts[style]=0;continue;
                    }
                    var model=models[TransitModels.Standing+style];
                    if(ink.enableInstancing&&SystemInfo.supportsInstancing)
                        Graphics.RenderMeshInstanced(new RenderParams(ink){camera=camera,
                            shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
                            lightProbeUsage=LightProbeUsage.Off},model,0,riders[style],count);
                    else for(int i=0;i<count;i++)Graphics.DrawMesh(model,riders[style][i],ink,0,camera);
                    riderCounts[style]=0;
                }
            }
        }
    }
}
