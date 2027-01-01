using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Enamel plates and departure boards share a small matrix alphabet.
    // A run of lit cells is a single quad, legible from either street or rail.
    internal sealed class MetroDisplay
    {
        const string Alphabet="0123456789MESINOTX>:-WRABCDL";
        static readonly int[] Glyphs={
            0x699996,0x262227,0x69124f,0xe1611e,0x99f111,
            0xf8e11e,0x68e996,0xf12444,0x696996,0x699716,
            0x9ff999,0xf8e88f,0x78e11e,0x722227,0x9ddbb9,0x699996,
            0xf22222,0x996699,0x842248,0x020020,0x00f000,0x999ff9,
            0xe99ea9,0x699f99,0xe9e99e,0x698896,0xe9999e,0x88888f
        };
        internal static void Text(Geo g,Vector3 center,Vector3 right,float pixel,string text,Color32 color)
        {
            var up=Vector3.up*pixel;
            var step=right*pixel;
            var start=center+up*3-step*((text.Length*5-1)*.5f);
            for(int i=0;i<text.Length;i++){
                int index=Alphabet.IndexOf(text[i]);
                if(index<0)continue;
                for(int row=0;row<6;row++){
                    int bits=Glyphs[index]>>(20-4*row);
                    for(int x=0;x<4;x++){
                        if((bits&(8>>x))==0)continue;
                        int last=x;
                        while(last<3&&(bits&(4>>last))!=0)last++;
                        var a=start+step*(5*i+x)-up*row;
                        var b=a+step*(last-x+.94f);
                        g.Quad(a,b,b-up*.96f,a-up*.96f,color);
                        x=last;
                    }
                }
            }
        }

        const float Height=2.93f, Z=-10.8f;
        static readonly Color32 Ivory=C(0xfff8df,100),Gold=C(0xffbc41,180);
        internal static void Board(Geo g,Color32 paint,string line,int stop,int destination)
        {
            var enamel=C(0x0b2341);
            bool exit=stop==destination;
            g.Box(7.13f,Height,Z,.17f,1.01f,5.08f,C(0xd2c8ad));
            g.Box(7.13f,Height,Z,.21f,.92f,4.98f,enamel);
            g.Box(7.01f,Height,Z+1.94f,.045f,.75f,.83f,paint);
            var face=Vector3.back;
            Text(g,new Vector3(6.98f,Height,Z+1.94f),face,.073f,line,C(0x0e2533));
            Text(g,new Vector3(7,Height,Z+.66f),face,.086f,exit?"EXIT":"> "+(destination+1).ToString("00"),Ivory);
            if(!exit)g.Box(7.01f,Height,Z-1.21f,.06f,.71f,2.31f,C(0x111b20));
            g.Box(7.44f,Height,Z,.16f,.92f,4.98f,enamel);
            Text(g,new Vector3(7.54f,Height,Z),Vector3.forward,.099f,line+"  "+(stop+1).ToString("00"),Ivory);
            g.Box(7.537f,Height-.376f,Z,.021f,.08f,4.89f,paint);
        }

        internal static int Minutes(ServicePattern service,float minute,int stop,int side)
        {
            if(service==null)return -1;
            int last=service.stops.Length-1;
            if(side==1&&stop==0||side==0&&stop==last)return -1;
            int visit=side==0||stop==last?stop:2*last-stop;
            int run=service.RunAt(visit,minute);
            if(minute<service.Arrival(run,visit)+service.Dwell(run,visit))return 0;
            return Clamp(CeilToInt(service.Arrival(run+1,visit)-minute),1,99);
        }

        readonly Mesh[] times=new Mesh[100];
        readonly Mesh[] stairs=new Mesh[2];
        readonly Geo geo=new Geo();
        Mesh Digits(int wait)
        {
            if(times[wait])return times[wait];
            geo.Clear();
            Text(geo,Vector3.zero,Vector3.back,.064f,wait==0?"NOW":wait+" MIN",Gold);
            var m=geo.Bake();
            m.name="Next metro";m.UploadMeshData(true);
            return times[wait]=m;
        }
        const int Treads=39;
        Mesh Steps(MetroLanding side)
        {
            int key=side.High?1:0;
            if(stairs[key])return stairs[key];
            geo.Clear();
            float rise=(MetroLanding.Floor-side.Street)/Treads,step=2*MetroLanding.Run/Treads;
            for(int i=0;i<Treads;i++){
                float z=-MetroLanding.Run+i*step;
                geo.Box(0,i*rise-.118f,z,.81f,.234f,step,C(0x556572));
                geo.Box(0,i*rise,z-step*.41f,.805f,.022f,.036f,C(0xffd267,45));
            }
            var m=geo.Bake();m.name="Escalator";m.UploadMeshData(true);
            return stairs[key]=m;
        }

        internal void Draw(Camera camera,MetroProfile profile,ServicePattern service,float minute,Material city,Material plan)
        {
            if(profile==null)return;
            var eye=camera.transform.position;
            for(int i=0;i<profile.landings.Length;i++){
                var s=profile.landings[i];
                if(!s.High&&!plan||s.forward.sqrMagnitude<.5f||(s.origin-eye).sqrMagnitude>175*175)continue;
                var ink=plan?plan:city;
                int wait=Minutes(service,minute,i/2,i%2);
                if(wait>=0){
                    var p=s.At(6.965f,Height,Z-1.21f);
                    Graphics.DrawMesh(Digits(wait),Matrix4x4.TRS(p,Quaternion.LookRotation(s.forward),Vector3.one),
                        ink,0,camera,0,null,ShadowCastingMode.Off,false);
                }
                if(s.facing==0)continue;
                float phase=Repeat(minute*60*1.47f,1)/Treads;
                var belt=s.At(MetroLanding.Escalator,Lerp(s.Street,MetroLanding.Floor,phase),s.shift+phase*2*MetroLanding.Run*s.facing);
                Graphics.DrawMesh(Steps(s),Matrix4x4.TRS(belt,Quaternion.LookRotation(s.forward*s.facing),Vector3.one),
                    ink,0,camera,0,null,ShadowCastingMode.Off,false);
            }
        }
        internal void Dispose(){
            foreach(var m in times)if(m)Object.Destroy(m);
            foreach(var m in stairs)if(m)Object.Destroy(m);
        }
    }
}
