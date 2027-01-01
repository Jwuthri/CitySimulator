using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    internal static class StreetDetailBudget
    {
        internal static float CrowdDistance(float sq,float quality,int id){
            // Gradually move far walkers onto the indirect proxy path under
            // load. The per-person offset stays fixed even after reordering.
            if(sq<32*32)return 1;
            float blend=InverseLerp(32*32,72*72,sq);
            float jitter=(Geo.Hash((uint)id)&255)/255f-.5f;
            return 1+blend*(.16f*jitter+.85f*(1-quality));
        }
        internal static float Advance(float current,float cost,ref int recovery){
            if(cost>.020f){recovery=0;return Max(.48f,current-.022f);}
            // Protect the nearest actors. Ease down secondary animation,
            // reflections and weather before falling below 90 Hz for long.
            if(cost>.0111f){recovery=0;return current>.74f?Max(.74f,current-.006f):Min(.74f,current+.003f);}
            if(cost<.01025f&&++recovery>36){recovery=36;return Min(1,current+.008f);}
            return current;
        }
    }

    public sealed partial class Transit
    {
        // Point sampled, one texel per parcel root. Keep the district map separate
        // from the citywide light texture used by the construction and data views.
        const int RoomSide=24;
        readonly Color32[] rooms=new Color32[RoomSide*RoomSide];
        Texture2D roomMap;
        int roomX=-100,roomZ,roomTime=-1,roomRevision=-1,roomCursor;
        internal int SampledHomes,OccupiedHomes;
        static readonly int roomAtlas=Shader.PropertyToID("_RoomAtlas"),
            roomArea=Shader.PropertyToID("_RoomArea"),streetAir=Shader.PropertyToID("_StreetAir"),
            sweepPose=Shader.PropertyToID("_SweepPose"),sweepCount=Shader.PropertyToID("_SweepCount");
        float streetQuality=1;
        int detailRecovery;
        internal static float Budget(float current,float cost,ref int recovery)=>
            StreetDetailBudget.Advance(current,cost,ref recovery);
        internal float StreetQuality=>streetQuality;
        internal int BrushCount{get;private set;}
        void LocalConditions(Vector3 target){
            streetQuality=Budget(streetQuality,frameCost,ref detailRecovery);
            if(streetLibrary!=null)streetLibrary.streetBudget=streetQuality;
            float seconds=hour*3600;
            Shader.SetGlobalVector(streetAir,new Vector4(seconds,streetQuality,Rain,Snow));
            bool near=Cutaway<0&&eye.y<165&&sim.Tiles.Length==Count;
            if(!near){
                Shader.SetGlobalVector(roomArea,Vector4.zero);
                return;
            }
            // Steep views centre on the pavement. For a horizontal walking
            // camera, look only a few lots ahead of the viewer.
            var centre=Vector3.MoveTowards(eye,target,110);
            int x=Clamp(RoundToInt(centre.x/Size)-RoomSide/2,0,N-RoomSide);
            int z=Clamp(RoundToInt(centre.z/Size)-RoomSide/2,0,N-RoomSide);
            int stamp=FloorToInt(hour*12);
            if(Abs(x-roomX)>2||Abs(z-roomZ)>2){
                roomX=x;roomZ=z;roomTime=-1;
                System.Array.Clear(rooms,0,rooms.Length);
            }
            if(roomTime<0||roomCursor>=rooms.Length&&(stamp!=roomTime||roomRevision!=sim.Revision)){
                roomTime=stamp;roomRevision=sim.Revision;
                roomCursor=SampledHomes=OccupiedHomes=0;
            }
            // Spread schedule queries over multiple frames. Never enumerate all
            // citizens in a tower, including after a jump or a camera teleport.
            if(roomCursor<rooms.Length){
                int limit=streetQuality<.7f?12:32;
                for(;roomCursor<rooms.Length;roomCursor++){
                    int k=roomCursor;
                    int lot=Index(roomX+k%RoomSide,roomZ+k/RoomSide);
                    ref var t=ref sim.Tiles[lot];
                    rooms[k]=default;
                    if(t.lotParent!=0||t.kind<Kind.Homes||t.build>0||t.kind==Kind.Park||t.kind==Kind.Parking)continue;
                    int type=t.kind==Kind.Homes?(Catalog.Mixed(t)?7:1):Catalog.Office(t)?2:
                        t.kind==Kind.Shops?(t.level==3?4:t.design==4?6:3):t.kind==Kind.Industry?5:8;
                    // Upper nibble of the existing room byte. Zero keeps a
                    // bespoke exterior unchanged. 1..12 identify the decor,
                    // 13 is a vacant unit and 14/15 are repair phases.
                    bool changeable=(t.kind==Kind.Homes||t.kind==Kind.Shops||t.kind==Kind.Offices)&&Adaptable(t);
                    int decor=changeable&&t.kind==Kind.Homes&&t.people==0?13:0;
                    float presence=0;
                    if(t.kind==Kind.Homes&&t.people>0){
                        int sample=Min(8,(int)t.people),home=0,known=0;
                        for(int j=0;j<sample;j++){
                            if(!sim.TryResident(lot,j*t.people/sample,out var c)||c.Id<=0)continue;
                            if(known==0&&changeable)decor=1+(int)(Geo.Hash((uint)c.Id)%12);
                            known++;
                            if(c.Destination(hour)==lot&&!StreetTrip(ref c,hour,out _,out _,out _,out _))home++;
                        }
                        if(known>0){
                            presence=(float)home/known;
                            SampledHomes++;if(home>0)OccupiedHomes++;
                        }
                    }else if(t.kind!=Kind.Homes){
                        var shift=sim.Report(lot);
                        if(changeable){
                            if(ShopChange(shift,sim.State.Day)<0)decor=13;
                            else if(shift.Home!=0)decor=1+(int)(Geo.Hash((uint)shift.Brand)%12);
                        }
                        int jobs=Catalog.FilledJobs(t);
                        float open=1-Shutter(t,shift,hour);
                        presence=jobs>0?Clamp01(1-(float)shift.Crew.Absent/jobs)*open:0;
                    }
                    float upkeep=Clamp01(.48f+.12f*t.quality-.005f*t.distress-.004f*t.condition.damage);
                    if(changeable){
                        if(t.kind==Kind.Homes&&t.people>0){
                            var tenancy=sim.Property(lot);
                            upkeep=Clamp01(upkeep-.00155f*Clamp(tenancy.Stress,0,100));
                        }
                        if(t.condition.daysLeft>0){
                            float progress=RenewalProgress(t);
                            decor=progress<.58f?14:15;
                            upkeep=Lerp(upkeep,.92f,progress);
                        }else if(t.condition.repaired&&t.condition.relief>0)
                            upkeep=Lerp(upkeep,.91f,t.condition.relief/90f);
                        if(decor==13){presence=0;upkeep*=.8f;}
                    }
                    rooms[k]=new Color32((byte)(type+16*decor),(byte)RoundToInt(255*presence),(byte)RoundToInt(255*upkeep),
                        (byte)(t.power?255:0));
                    if(--limit==0){roomCursor++;break;}
                }
                if(!roomMap)roomMap=new Texture2D(RoomSide,RoomSide,TextureFormat.RGBA32,false,true){
                    filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,name="Local occupancy"};
                roomMap.SetPixels32(rooms);roomMap.Apply(false,false);
            }
            Shader.SetGlobalTexture(roomAtlas,roomMap);
            Shader.SetGlobalVector(roomArea,new Vector4(roomX,roomZ,RoomSide,1f/RoomSide));
        }

        internal void LiveConditions(Camera cam,Vector3 surface,float localHour){
            eye=cam.transform.position;
            hour=localHour;
            frameCost=Lerp(frameCost,Min(.05f,Time.unscaledDeltaTime),.045f);
            LocalConditions(surface);
            Shader.SetGlobalFloat("_StreetSeconds",localHour*3600%3600);
            Shader.SetGlobalInteger(sweepCount,0);
        }
        void PublishBrushes(){
            float nearest=82*82;
            Vector4 brush=default;
            BrushCount=0;
            for(int i=0;i<Street.Count;i++){
                ref var a=ref Street.Items[i];
                if(a.Special!=3)continue;
                float distance=(eye-a.Position).sqrMagnitude;
                if(distance>=nearest)continue;
                nearest=distance;
                var tip=a.Position+a.Forward*2;
                brush=new Vector4(tip.x,tip.z,a.Forward.x,a.Forward.z);
                BrushCount=1;
            }
            Shader.SetGlobalInteger(sweepCount,BrushCount);
            if(BrushCount>0)Shader.SetGlobalVector(sweepPose,brush);
        }
    }
}
