using System;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Grid;
using static UnityEngine.Mathf;
using static Haven.BusLine;
using Object = UnityEngine.Object;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        // At most 576 queued plus 320 boarding figures, under one 1023-instance batch.
        const int CrowdSize=3;
        readonly Geo builder=new Geo();
        readonly Mesh[] coaches=new Mesh[LineCount];
        readonly Mesh[] guides=new Mesh[LineCount];
        readonly Matrix4x4[] vehicles=new Matrix4x4[MaxFleet];
        readonly Matrix4x4[] panels=new Matrix4x4[MaxFleet*4];
        readonly Matrix4x4[] passengers=new Matrix4x4[LineCount*(MaxStops*CrowdSize+MaxFleet)];
        readonly int[] shelterAt=new int[Count];
        readonly Plane[] planes=new Plane[6];
        Mesh shelters,person,proposal,door;
        Material street,normal,muted,highlight;
        int peopleCount,previewLine=-1,previewTile=-1;
        Vector3 eye;

        static Vector3 Side(Vector3 dir) => new Vector3(dir.z,0,-dir.x);
        static Vector3 Axis(int dir) => dir==0 ? Vector3.forward : dir==1 ? Vector3.right :
                                          dir==2 ? Vector3.back : Vector3.left;

        Platform Locate(Leg leg)
        {
            var forward=Axis(leg.enter);
            Vector3 point=Curves.Center(tiles,leg.tile);
            if(measured!=null && tiles[leg.tile].mapped)
            {
                SampleLeg(leg,leg.arrival,Lane,out point,out forward);
                int edge=leg.edgeId-1;
                if(edge<0)edge=measured.Closest(point,forward,out _);
                float step=edge<0?4.5f:measured.spans[edge>>1].half+1.56f-measured.side*measured.Offset(edge,false,0);
                point+=Side(forward)*(step*measured.side);
            }
            else if(Curves.Curved(tiles[leg.tile]))
            {
                SampleLeg(leg,leg.arrival,Lane,out point,out forward);
                point.y=0;
                point+=Side(forward)*4.5f;
            }
            else
            {
                point+=Side(forward)*6.22f;
                if(leg.arrival<.4f) point-=forward*5.93f;
            }
            return new Platform { center=point, heading=forward };
        }

        void InitRendering(Material material)
        {
            street=material;
            var shader=Resources.Load<Shader>("BusGuide");
            normal=new Material(shader);
            muted=new Material(shader) { renderQueue=3019 };
            muted.SetFloat("_Opacity",.46f);
            highlight=new Material(shader) { renderQueue=3021 };
            for(int i=0;i<LineCount;i++)
            {
                builder.Clear();
                BusArt.Coach(builder,i);
                coaches[i]=builder.Bake();
                coaches[i].name="Bus "+(i+1);
                coaches[i].UploadMeshData(true);
                guides[i]=new Mesh { name="Route "+(i+1) };
            }
            shelters=new Mesh { name="Shelters" };
            proposal=new Mesh { name="Planned route" };
            builder.Clear();
            BusArt.Person(builder);
            person=builder.Bake();
            person.name="Waiting commuter";
            person.UploadMeshData(true);
            builder.Clear();
            BusArt.Door(builder);
            door=builder.Bake();
            door.name="Sliding bus door";
            door.UploadMeshData(true);
        }

        // A stroke on the same lane geometry used by a coach. Subdivide only
        // where the vehicle turns, preserving long straight runs as one quad.
        void Ribbon(Leg leg,int index,bool ghost)
        {
            float half=ghost ? .81f : 1.24f;
            float lane=1.16f+index*.12f;
            int steps=leg.edgeId!=0?5:leg.enter==leg.exit && !Curves.Curved(tiles[leg.tile]) ? 1 :
                      (leg.enter^2)==leg.exit ? 16 : 6;
            var ink=Color(index);
            if(ghost) ink=Color32.Lerp(ink,Geo.C(0xffffff),.41f);
            SampleLeg(leg,0,lane,out var p,out var dir);
            p.y=.31f;
            Vector3 normalA=Side(dir)*half;
            for(int j=1;j<=steps;j++)
            {
                SampleLeg(leg,j/(float)steps,lane,out var q,out var t);
                q.y=.31f;
                Vector3 normalB=Side(t)*half;
                builder.Quad(p-normalA,q-normalB,q+normalB,p+normalA,ink);
                p=q;
                normalA=normalB;
            }
            if(steps!=1 || leg.stop>=0 || ghost || (leg.tile%N+leg.tile/N)%4!=1) return;
            Vector3 center=p-dir*6;
            center.y=.37f;
            builder.Tri(center-dir*1.71f-normalA*.81f,center+dir*1.43f,
                        center-dir*1.71f+normalA*.81f,Geo.C(0xffffff));
        }

        void Disk(Vector3 c,float radius,Color32 ink)
        {
            Vector3 p=c+Vector3.forward*radius;
            for(int i=1;i<=16;i++)
            {
                float theta=i*(PI/8);
                var q=c+new Vector3(Sin(theta)*radius,0,Cos(theta)*radius);
                builder.Tri(c,p,q,ink);
                p=q;
            }
        }

        void Marker(int id,Color32 ink,bool first)
        {
            Vector3 p=Curves.Center(tiles,id);
            p.y=.45f;
            float r=first ? 5.35f : 4.28f;
            Disk(p,r,Geo.C(0x153649));
            Disk(p+Vector3.up*.025f,r-.48f,Geo.C(0xffffff));
            Disk(p+Vector3.up*.05f,r-1.54f,ink);
            if(first) Disk(p+Vector3.up*.075f,1.27f,Geo.C(0xffffff));
        }

        void RebuildMeshes()
        {
            previewLine=previewTile=-1;
            Array.Clear(shelterAt,0,shelterAt.Length);
            for(int i=0;i<LineCount;i++)
            {
                builder.Clear();
                var line=Lines[i];
                if(line.Active)
                    foreach(var step in line.route) Ribbon(step,i,false);
                var ink=line.Broken ? Geo.C(0xf33b54) : Color(i);
                for(int j=0;j<line.stops.Length;j++) Marker(line.stops[j],ink,j==0);
                builder.Write(guides[i]);
            }
            builder.Clear();
            for(int i=0;i<LineCount;i++)
            {
                var line=Lines[i];
                if(!line.Active) continue;
                for(int j=0;j<line.stops.Length;j++)
                {
                    int id=line.stops[j];
                    Platform p=line.platforms[j];
                    int bit=1<<((RoundToInt(Atan2(p.heading.x,p.heading.z)*2/PI)+4)&3);
                    // Two lines serving the same curb share the shelter.
                    if((shelterAt[id]&bit)!=0) continue;
                    shelterAt[id]|=bit;
                    builder.origin=p.center;
                    builder.yaw=Atan2(p.heading.x,p.heading.z)*Rad2Deg+(measured?.side<0?180:0);
                    bool corner=(p.center-Curves.Center(tiles,id)).sqrMagnitude>55;
                    BusArt.Stop(builder,i,corner);
                }
            }
            builder.Write(shelters);
        }

        void Preview(int index,int hover)
        {
            if(index==previewLine && hover==previewTile) return;
            previewLine=index;
            previewTile=hover;
            proposal.Clear();
            if((uint)index>=LineCount || !ValidRoad(hover)) return;
            var line=Lines[index];
            if(Array.IndexOf(line.stops,hover)>=0) return;
            builder.Clear();
            bool valid=Check(index,hover)==null;
            if(valid && line.stops.Length>0)
            {
                cells.Clear();
                // Reuse the committed path up to the final stop, then replace
                // only its closing segment with a detour via the hovered tile.
                int last=line.stops.Length-1;
                if(line.Active)
                {
                    foreach(var leg in line.route)
                    {
                        if(leg.stop==last) break;
                        cells.Add(leg.tile);
                    }
                }
                int start=cells.Count;
                if(Walk(line.stops[last],hover,cells) && Walk(hover,line.stops[0],cells))
                    for(int j=start;j<cells.Count;j++) Ribbon(Segment(j,-1),index,true);
            }
            Marker(hover,valid ? Color(index) : Geo.C(0xf23953),false);
            builder.Write(proposal);
        }

        void QueuePeople(Platform p,int waiting,int line)
        {
            if((p.center-eye).sqrMagnitude>410*410) return;
            var right=Side(p.heading)*(measured?.side??1);
            for(int i=0;i<Min(waiting,CrowdSize);i++)
            {
                Vector3 pos=p.center+p.heading*((i-1)*.59f+line*.061f)
                    -right*(1.36f+(i%2)*.39f)+Vector3.up*.085f;
                passengers[peopleCount++]=Matrix4x4.TRS(pos,Quaternion.LookRotation(-right),Vector3.one);
            }
        }

        void Doors(Coach bus,Vector3 p,Vector3 forward,Quaternion rot,ref int count)
        {
            if((p-eye).sqrMagnitude>410*410) return;
            Vector3 side=Side(forward)*(measured?.side??1);
            if(measured?.side<0)rot*=Quaternion.Euler(0,180,0);
            float elapsed=bus.dwellSpan-bus.dwell;
            float slide=SmoothStep(.267f,.81f,Clamp01(Min(elapsed,bus.dwell)*4));
            for(int pair=-1;pair<=1;pair+=2)
            {
                Vector3 center=p+side*1.278f+forward*(pair>0 ? 3.34f : -1.36f);
                panels[count++]=Matrix4x4.TRS(center+forward*slide,rot,Vector3.one);
                panels[count++]=Matrix4x4.TRS(center-forward*slide,rot,Vector3.one);
            }
            if(bus.dwell<=.23f || elapsed<=.23f || bus.entering+bus.leaving==0) return;
            float phase=(elapsed-.23f)/Max(.1f,bus.dwellSpan-.46f);
            bool both=bus.entering>0 && bus.leaving>0;
            bool exit=bus.leaving>0 && (bus.entering==0 || phase<.5f);
            if(both) phase=exit ? phase*2 : phase*2-1;
            Vector3 step=p+side*1.38f+forward*(exit ? -1.36f : 3.34f)+Vector3.up*.26f;
            Vector3 footpath=p+side*3.72f+forward*(exit ? -2.22f : 1.42f);
            var location=Vector3.Lerp(step,footpath,exit ? phase : 1-phase);
            Vector3 facing=exit ? side-forward*.32f : -side+forward*.61f;
            passengers[peopleCount++]=Matrix4x4.TRS(location,Quaternion.LookRotation(facing),Vector3.one);
        }

        void Instances(Camera cam,Mesh mesh,Matrix4x4[] matrices,int count)
        {
            if(count==0) return;
            if(SystemInfo.supportsInstancing && street.enableInstancing)
            {
                var rp=new RenderParams(street) {
                    camera=cam, shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,
                    motionVectorMode=MotionVectorGenerationMode.ForceNoMotion,lightProbeUsage=LightProbeUsage.Off
                };
                Graphics.RenderMeshInstanced(rp,mesh,0,matrices,count);
            }
            else for(int j=0;j<count;j++) Graphics.DrawMesh(mesh,matrices[j],street,0,cam);
        }

        static void Show(Camera cam,Mesh mesh,Material ink)
        {
            if(mesh.vertexCount==0) return;
            Graphics.DrawMesh(mesh,Matrix4x4.identity,ink,0,cam,0,null,ShadowCastingMode.Off,false);
        }

        void Render(Camera cam,bool overlay,int activeLine,int hover)
        {
            if(shelters.vertexCount>0) Graphics.DrawMesh(shelters,Matrix4x4.identity,street,0,cam);
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            for(int i=0;i<LineCount;i++)
            {
                BusLine line=Lines[i];
                if(overlay) Show(cam,guides[i],activeLine<0 || i==activeLine ? normal : muted);
                if(!line.Active) continue;
                int count=0,doorCount=0;
                foreach(var bus in line.vehicles)
                {
                    var leg=line.route[bus.leg];
                    SampleLeg(leg,bus.t,Lane,out var p,out var forward);
                    if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*10))) continue;
                    var rot=Quaternion.LookRotation(forward);
                    vehicles[count++]=Matrix4x4.TRS(p,rot,Vector3.one);
                    Doors(bus,p,forward,rot,ref doorCount);
                }
                Instances(cam,coaches[i],vehicles,count);
                Instances(cam,door,panels,doorCount);
            }
            Instances(cam,person,passengers,peopleCount);
            if(overlay && activeLine>=0 && hover>=0)
            {
                Preview(activeLine,hover);
                Show(cam,proposal,highlight);
            }
        }

        public void Dispose()
        {
            if(street==null) return;
            foreach(var mesh in coaches) Object.Destroy(mesh);
            foreach(var mesh in guides) Object.Destroy(mesh);
            Object.Destroy(shelters);
            Object.Destroy(proposal);
            Object.Destroy(person);
            Object.Destroy(door);
            Object.Destroy(normal);
            Object.Destroy(muted);
            Object.Destroy(highlight);
        }
    }
}
