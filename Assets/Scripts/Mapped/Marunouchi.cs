using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // A strip around Tokyo Station's surveyed brick frontage. Use the
        // original building parts for selection and redevelopment, domes included.
        static bool StationFront(Vector3 center,float top)
        {
            float x=center.x-4988,z=center.z-4118;
            return top>=19 && top<=36 && Abs(x*.955f-z*.297f)<18 && Abs(x*.297f+z*.955f)<157;
        }

        static void StationLantern(Geo g,Vector3 seat)
        {
            var slate=C(0x23424d);
            g.Cylinder(seat,9.8f,2.4f,slate,16,8.85f);
            g.Cylinder(seat+Vector3.up*2.4f,8.85f,3.5f,slate,16,5.65f);
            g.Cylinder(seat+Vector3.up*5.9f,5.65f,1.8f,Metal,16,1.3f);
            g.Cylinder(seat+Vector3.up*7.7f,1.3f,1.9f,C(0xebbe72,156),8,.43f);
        }
    }

    sealed partial class RegionView
    {
        // These are scenic trains at Tokyo Station. Only player routes carry
        // simulated passengers. Each car follows the track on its own bogies.
        internal sealed class PlatformTrain
        {
            public readonly Mesh carriage;
            readonly Vector3[] points;
            readonly float[] meters;
            readonly float offset;
            const int Cars=7;
            const float Pitch=18.6f;
            readonly Matrix4x4[] poses=new Matrix4x4[Cars];
            public PlatformTrain(MapFeature rail,int paint,float phase)
            {
                points=rail.points;
                offset=phase;
                meters=new float[points.Length];
                for(int i=1;i<points.Length;i++)meters[i]=meters[i-1]+Vector3.Distance(points[i-1],points[i]);
                var g=new Geo();
                var stripe=C(paint);
                var shell=C(0xebece4);
                var window=C(0x244558,128);
                g.Box(0,.5f,0,2.72f,.76f,17.6f,C(0x374557));
                g.Box(0,1.96f,0,3.12f,2.76f,18.12f,shell);
                g.Box(0,1.37f,0,3.17f,.61f,18.17f,stripe);
                g.Box(0,2.36f,0,3.16f,1.13f,18.18f,window);
                g.Box(0,3.34f,0,3.15f,.24f,18.12f,stripe);
                for(int j=-4;j<=4;j++)g.Box(0,2.36f,j*2,3.2f,1.22f,.27f,shell);
                for(int s=-1;s<=1;s+=2)g.Box(0,3.54f,4.6f*s,2,.27f,3.26f,C(0xabb9bc));
                carriage=g.Bake();
                carriage.UploadMeshData(true);
            }
            internal Vector3 Point(float d)
            {
                int i=1,last=meters.Length-1;
                while(i<last){
                    int middle=(i+last)/2;
                    if(meters[middle]<d)i=middle+1;else last=middle;
                }
                return Vector3.Lerp(points[i-1],points[i],InverseLerp(meters[i-1],meters[i],d));
            }
            public void Draw(RenderParams draw,float time,bool instance)
            {
                float length=meters[meters.Length-1];
                float leg=(length-Cars*Pitch)*.5f;
                if(leg<20)return;
                float duration=leg/11;
                float stop=PingPong((time+offset)/(duration+4),2);
                float start=Pitch*.5f+leg*(Floor(stop)+SmoothStep(0,1,(stop-Floor(stop))*(duration+4)/duration));
                DrawAt(draw,start,instance);
            }
            internal Vector3 Berth=>Point(78);
            internal void Depart(Camera camera,Material city,float elapsed){
                float run=meters[meters.Length-1]-Cars*Pitch;
                float travelled=elapsed<=0?0:elapsed<12?.42f*elapsed*elapsed:10.08f*(elapsed-6);
                if(travelled>run)return;
                var draw=new RenderParams(city){camera=camera,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,
                    lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                DrawAt(draw,Pitch*.5f+travelled,city.enableInstancing&&SystemInfo.supportsInstancing);
            }
            void DrawAt(RenderParams draw,float start,bool instance){
                for(int i=0;i<Cars;i++)
                {
                    float d=start+i*Pitch;
                    var a=Point(d-6.4f);
                    var b=Point(d+6.4f);
                    var position=(a+b)*.5f+Vector3.up*.12f;
                    var rotation=Quaternion.LookRotation(b-a);
                    if(instance)poses[i]=Matrix4x4.TRS(position,rotation,Vector3.one);
                    else Graphics.DrawMesh(carriage,position,rotation,draw.material,0,draw.camera);
                }
                if(instance)Graphics.RenderMeshInstanced(draw,carriage,0,poses,Cars);
            }
        }

        readonly PlatformTrain[] platforms=new PlatformTrain[3];
        float stationTime;
        void FindPlatforms()
        {
            // Match endpoints of three separate rail centrelines in the offline
            // extract. A changed or absent track simply omits its service.
            foreach(var list in source.regions)
            {
                if(list==null)continue;
                foreach(var f in list)
                {
                    if(f.type!=4 || f.points.Length<2)continue;
                    var p=f.points[0];
                    if((p-f.points[f.points.Length-1]).sqrMagnitude<440*440)continue;
                    if(platforms[0]==null && (p-new Vector3(4946,0,3708)).sqrMagnitude<3)
                        platforms[0]=new PlatformTrain(f,0x2da564,6);
                    if(platforms[1]==null && (p-new Vector3(5162,0,4412)).sqrMagnitude<3)
                        platforms[1]=new PlatformTrain(f,0xff712c,22);
                    if(platforms[2]==null && (p-new Vector3(5170,0,4341)).sqrMagnitude<3)
                        platforms[2]=new PlatformTrain(f,0x2382cd,34);
                }
            }
        }
        public void StationTraffic(Camera cam,Material city,float seconds)
        {
            if(source.world!=9)return;
            stationTime+=seconds;
            if((cam.transform.position-source.focal).sqrMagnitude>2400*2400)return;
            // One batch per livery, with Unity culling each consist as a
            // group and preserving its shadow outside the camera frustum.
            bool instance=city.enableInstancing && SystemInfo.supportsInstancing;
            var draw=new RenderParams(city){
                camera=cam,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,
                lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            foreach(var train in platforms)train?.Draw(draw,stationTime,instance);
        }
    }
}
