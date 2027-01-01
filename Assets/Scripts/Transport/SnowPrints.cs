using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // A single sliding window covering the street around the lens. The red
    // channel is compression, green is cleared road, blue is displaced snow.
    // Surface shading follows the actual road mesh, including bends and slopes.
    internal sealed class SnowPrints : IDisposable
    {
        const int Width=384, Scale=9, Half=Width/2, Capacity=512;
        readonly Color32[] pixels=new Color32[Width*Width];
        // Active span per scanline, right edge exclusive. A sparse set of
        // footsteps should not require scanning all 147456 texels each fade.
        readonly int[] first=new int[Width],last=new int[Width];
        internal int inspected;
        struct Last { internal Vector2 p;internal int id,tick;internal float stride;internal bool left; }
        readonly Last[] paths=new Last[Capacity];
        Texture2D atlas;
        int x,z,tick,budget;
        double previous=-1,fadeAt;
        bool dirty,liquid;
        internal bool taking;
        internal int steps,tyres,blades,uploads;
        static class Uniforms {
            internal static readonly int Area=Shader.PropertyToID("_SnowArea"),Prints=Shader.PropertyToID("_SnowPrints");
        }

        void Shift(int dx,int dz){
            if(Abs(dx)>=Width||Abs(dz)>=Width){
                Array.Clear(pixels,0,pixels.Length);
                Array.Clear(paths,0,paths.Length);
                Array.Clear(last,0,last.Length);
            }else{
                // Copy rows in the direction that never overwrites a source.
                for(int i=0;i<Width;i++){
                    int row=dz<0?Width-1-i:i;
                    int dest=row*Width,source=row+dz;
                    if((uint)source>=Width){Array.Clear(pixels,dest,Width);last[row]=0;continue;}
                    int left=Max(0,first[source]-dx),right=last[source]==0?0:Min(Width,last[source]-dx);
                    first[row]=left;last[row]=right>left?right:0;
                    Array.Copy(pixels,source*Width+Max(0,dx),pixels,dest+Max(0,-dx),Width-Abs(dx));
                    if(dx!=0)Array.Clear(pixels,dest+(dx<0?0:Width-dx),Abs(dx));
                }
            }
            dirty=true;
        }

        internal static void Hide()=>Shader.SetGlobalVector(Uniforms.Area,Vector4.zero);
        internal void Begin(Vector3 center,double now,float quality,float falling,double wall,bool rainOnly=false){
            taking=false;
            int cx=RoundToInt(center.x*Scale),cz=RoundToInt(center.z*Scale);
            int dx=cx-x,dz=cz-z;
            double delta=now-previous;
            if(previous<0||delta<0||delta>240||liquid!=rainOnly){
                liquid=rainOnly;
                Shift(Width,0);x=cx;z=cz;fadeAt=now;delta=1;
            }else if(Abs(dx)>48||Abs(dz)>48){Shift(dx,dz);x=cx;z=cz;}
            if(delta<.075||!dirty&&wall<nextUpdate)return;
            nextUpdate=wall+Lerp(.155f,.073f,quality);
            previous=now;tick++;taking=true;
            budget=RoundToInt(Lerp(36,96,quality));
            if(now-fadeAt>=(liquid?.85:6)){
                // A puddle closes behind tyres much sooner than snow refills.
                int decay=Clamp((int)((now-fadeAt)*(liquid?13+17*falling:.32+falling*1.65)),1,255);
                fadeAt=now;
                inspected=0;
                int street=Max(1,decay/3),bank=Max(1,decay/4);
                for(int row=0;row<Width;row++){
                    if(last[row]==0)continue;
                    int next=Width,end=0,offset=row*Width;
                    inspected+=last[row]-first[row];
                    for(int i=first[row];i<last[row];i++){
                        ref var c=ref pixels[offset+i];
                        if((c.r|c.b|c.g)==0)continue;
                        c.r=(byte)Max(0,c.r-decay);
                        c.g=(byte)Max(0,c.g-street);
                        c.b=(byte)Max(0,c.b-bank);
                        dirty=true;
                        if((c.r|c.b|c.g)==0)continue;
                        if(next>i)next=i;
                        end=i+1;
                    }
                    first[row]=next;last[row]=end;
                }
            }
        }
        double nextUpdate;
        void Stamp(Vector2 point,int radius,int channel){
            int px=RoundToInt(point.x),pz=RoundToInt(point.y);
            if(px<radius||px>=Width-radius||pz<radius||pz>=Width-radius)return;
            for(int row=pz-radius;row<=pz+radius;row++){
                first[row]=last[row]==0?px-radius:Min(first[row],px-radius);
                last[row]=Max(last[row],px+radius+1);
            }
            for(int j=-radius;j<=radius;j++)for(int i=-radius;i<=radius;i++){
                int d=i*i+j*j;
                if(d>radius*radius)continue;
                ref var c=ref pixels[(pz+j)*Width+px+i];
                byte value=(byte)(d==radius*radius?104:255);
                if(channel==0){if(c.r<value)c.r=value;}
                else if(channel==1){if(c.g<value)c.g=value;c.b=0;}
                else if(c.b<value)c.b=value;
            }
            dirty=true;
        }
        internal void Trace(int key,Vector3 position,Vector3 forward,bool walk,bool bike=false,bool blade=false){
            if(!taking||budget<=0&&!blade||position.y<-.25f||position.y>2.1f)return;
            var point=new Vector2(position.x,position.z)*Scale;
            var offset=new Vector2(Half-.5f-x,Half-.5f-z);
            var uv=point+offset;
            if(uv.x<0||uv.y<0||uv.x>=Width||uv.y>=Width)return;
            budget--;
            int id=unchecked(key*7+(walk?1:bike?2:3));
            ref var path=ref paths[Geo.Hash((uint)id)&(Capacity-1)];
            bool fresh=path.tick!=tick-1||path.id!=id||tick==1||(path.p-point).sqrMagnitude>64*Scale*Scale;
            if(fresh)path=new Last{id=id,p=point};
            var f=new Vector2(forward.x,forward.z);
            var right=new Vector2(f.y,-f.x);
            float length=(point-path.p).magnitude;
            if(walk&&length>0){
                const float pace=.66f*Scale;
                for(float t=pace-path.stride;t<=length;t+=pace){
                    path.left=!path.left;
                    var heel=Vector2.Lerp(path.p,point,t/length)+offset+right*(path.left?1:-1);
                    Stamp(heel,1,0);Stamp(heel+f*1.15f,1,0);steps++;
                }
                path.stride=Repeat(path.stride+length,pace);
            }else if(!walk&&(length>.01f||fresh)){
                int n=CeilToInt(length);
                for(int i=0;i<=n;i++){
                    var axle=Vector2.Lerp(path.p,point,i/(float)Max(1,n))+offset-f*(bike?.51f:1.3f)*Scale;
                    if(bike)Stamp(axle,1,0);
                    else{
                        Stamp(axle+right*6.7f,1,0);Stamp(axle-right*6.7f,1,0);tyres++;
                    }
                    if(!blade)continue;
                    var nose=axle+f*3.7f*Scale;
                    for(int r=-10;r<=10;r+=2)Stamp(nose+right*r,2,1);
                    Stamp(nose+right*13,2,2);blades++;
                }
            }
            path.p=point;path.tick=tick;
        }
        internal Color32 Read(Vector3 p){
            int i=RoundToInt(p.x*Scale+Half-.5f-x),j=RoundToInt(p.z*Scale+Half-.5f-z);
            return (uint)i<Width&&(uint)j<Width?pixels[j*Width+i]:default;
        }
        internal void End(){
            taking=false;
            if(!atlas)atlas=new Texture2D(Width,Width,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            if(dirty){atlas.SetPixelData(pixels,0);atlas.Apply(false,false);uploads++;dirty=false;}
            Shader.SetGlobalTexture(Uniforms.Prints,atlas);
            Shader.SetGlobalVector(Uniforms.Area,new Vector4((float)x/Scale,(float)z/Scale,(float)Scale/Width,1));
        }
        internal static void Blade(Geo g){
            var steel=Geo.C(0x3b454c);
            var orange=Geo.C(0xe97418);
            for(int side=-1;side<=1;side+=2){
                g.Beam(new Vector3(side*.42f,.42f,1.56f),new Vector3(side*.75f,.27f,2.43f-side*.13f),.12f,steel);
            }
            float yaw=g.yaw;var origin=g.origin;
            g.origin+=Quaternion.Euler(0,yaw,0)*Vector3.forward*2.55f;
            g.yaw+=11;
            g.Box(0,.36f,0,2.52f,.52f,.12f,orange);
            g.Box(0,.1f,.055f,2.55f,.12f,.14f,steel);
            g.Box(0,.636f,.042f,2.54f,.083f,.17f,orange);
            for(int i=-5;i<=5;i++)g.Box(i*.226f,.526f,.064f,.135f,.087f,.012f,Geo.C(0xffefb6));
            g.yaw=yaw;g.origin=origin;
        }
        public void Dispose(){Hide();if(atlas)UnityEngine.Object.Destroy(atlas);}
    }

    public sealed partial class Transit
    {
        internal float Pack;
        internal SnowPrints prints;
        internal SnowPrints BeginPrints(Camera camera,double now,bool inside){
            var lens=camera.transform;
            bool dry=Pack<=.01f&&Film<.28f;
            if(dry||inside||lens.position.y>(Pack>.01f?36:18)){
                SnowPrints.Hide();
                if(dry&&prints!=null){prints.Dispose();prints=null;}
                return null;
            }
            var center=lens.position+lens.forward*Min(15,Max(7,lens.position.y/Max(.2f,-lens.forward.y)));
            prints??=new SnowPrints();
            prints.Begin(center,now,StreetQuality,Pack>.01f?Snow:Rain,Time.unscaledTimeAsDouble,Pack<=.01f);
            return prints;
        }
        void StreetPrints(Camera camera){
            var field=BeginPrints(camera,sim.State.Day*86400d+CitySecond,Cutaway>=0);
            if(field==null)return;
            if(field.taking)for(int j=0;j<Street.Count;j++){
                ref var a=ref Street.Items[j];
                bool walk=a.Kind==StreetKind.Walker;
                if(!walk&&a.Kind!=StreetKind.Driver&&a.Kind!=StreetKind.Bus||a.AtEntrance||a.GardenSeat)continue;
                field.Trace(a.Id,a.Position,a.Forward,walk&&!a.Bicycle,a.Bicycle||a.Scooter,a.Special==3&&Pack>.15f);
            }
            field.End();
        }
    }
}
