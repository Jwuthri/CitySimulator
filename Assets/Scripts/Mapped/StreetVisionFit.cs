using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven {
    internal static partial class StreetVision {
        // Offline measurements, loaded only by a fresh street QA player.
        // Lengths in metres except normalized horizontal coordinates and widths.
        [System.Serializable] internal sealed class BayFit {
            public float x,w,sill,head,arch,ledge,trim,rail,depth;
            public int cross,leaves;
            public bool pediment;
            public int original;
            public float recess;
            public string crown,shutters,guard;
        }
        [System.Serializable] internal sealed class RowFit {
            public float bottom,top,belt,balLeft,balRight,depth;
            public BayFit[] bays;
        }
        [System.Serializable] internal sealed class WallFit {
            public string key;
            public float ground,crown;
            public float[] left,right,dormerX,dormerW,dormerH;
            public RowFit[] rows;
            public bool terrace,stereo;
        }
        internal static WallFit[] TrialFits;
        internal static System.Collections.Concurrent.ConcurrentDictionary<string,int> TrialFaces;
        sealed partial class Wall {
            WallFit fit;
            float FittedGround=>fit==null?s.ground:fit.ground;
            void MeasuredBay(BayFit b,RowFit floor,float space,bool shared){
                float x=b.x*length,w=b.w*length,y=b.sill,h=b.head-y-b.arch;
                Reveal(x,y,w,h,floor.bottom,floor.top);
                Pane(x,y,w,h,0,false);
                var enamel=Color32.Lerp(frame,cream,.22f);
                Surround(x,y,w,h,.055f,.092f,enamel);
                Panel(x,y,.055f,h,.10f,enamel);
                for(int k=1;k<=b.cross;k++)Panel(x,y+h*k/(b.cross+1),w,.036f,.099f,enamel);
                // Curved heads project in front of the stone lintel.
                if(b.arch>.01f)Arch(x,y+h,w*.5f,b.arch,.207f,highlight);
                float sw=Min(w*.46f,space-.107f);
                if(sw>.115f){
                    if((b.leaves&1)!=0)Louvre(x-w*.5f-.094f-sw*.5f,y,sw,h,"ivory",-1);
                    if((b.leaves&2)!=0)Louvre(x+w*.5f+.094f+sw*.5f,y,sw,h,"ivory",1);
                }
                if(fine){
                    Box(x,y-.078f,w+.198f,.091f,.193f,.23f,highlight);
                    if(b.trim>.015f){
                        for(int j=-1;j<=1;j+=2)Box(x+j*(w+b.trim)*.5f,y,b.trim,h,.187f,.066f,highlight);
                        if(b.arch<=.01f)Box(x,y+h,w+2*b.trim,b.trim,.187f,.066f,highlight);
                    }
                    if(b.ledge>.03f){
                        float top=b.head+.06f;
                        Box(x,top,w+.32f,b.ledge,.204f,.19f,ashlar);
                        Box(x,top+b.ledge,w+.49f,.069f,.273f,.29f,highlight);
                        if(b.pediment){
                            float radius=w*.5f+.248f;
                            top+=b.ledge+.066f;
                            g.Tri(P(x-radius,top,.35f),P(x,top+.28f,.35f),P(x+radius,top,.35f),ashlar);
                            for(int j=-1;j<=1;j+=2)g.Beam(P(x,top+.281f,.363f),P(x+j*radius,top,.363f),.075f,highlight);
                        }
                    }
                }
                if(shared||b.rail<=0)return;
                if(b.depth>.38f){
                    Guard(x,y,w+Min(.68f,space),b.depth,true);
                }else{
                    float d=.30f;
                    Box(x,y+b.rail,w+.1f,.041f,d,.064f,iron);
                    Panel(x,y+.024f,w+.09f,.034f,d,iron);
                    int n=Max(3,RoundToInt(w/(fine?.115f:.22f)));
                    for(int j=0;j<=n;j++)Panel(x+w*(j/(float)n-.5f),y,.022f,b.rail,d,iron);
                }
            }
            void MeasuredFloors(){
                foreach(var row in fit.rows){
                    float end=0;
                    for(int i=0;i<row.bays.Length;i++){
                        var b=row.bays[i];
                        float a=(b.x-.5f*b.w)*length,r=(b.x+.5f*b.w)*length;
                        float next=i+1==row.bays.Length?length:(row.bays[i+1].x-row.bays[i+1].w*.5f)*length;
                        float space=Min(a-end,next-r)*.495f;
                        Pier(end,a,row.bottom,row.top);
                        MeasuredBay(b,row,space,row.depth>0&&b.x>row.balLeft&&b.x<row.balRight);
                        end=r;
                    }
                    Pier(end,length,row.bottom,row.top);
                    if(row.depth>0)Guard(length*(row.balLeft+row.balRight)*.5f,row.bottom+.178f,
                        length*(row.balRight-row.balLeft),row.depth,true);
                    if(row.belt>.01f){
                        float z=row.bottom-.064f;
                        Band(z,row.belt,.32f,highlight);
                        if(fine){
                            Band(z-.083f,.08f,.26f,mortar);
                            if(row.belt>.14f)Band(z-.138f,.053f,.37f,ashlar);
                        }
                    }
                }
                float h=s.eave;
                Band(h-.143f,.15f,.46f,highlight);
                Band(h-fit.crown,fit.crown-.135f,.292f,ashlar);
                Band(h-fit.crown-.042f,.061f,.344f,highlight);
                if(fine&&fit.crown>.43f){
                    for(float x=.16f;x<length-.05f;x+=.30f)
                        Box(x,h-.292f,.125f,.145f,.32f,.134f,highlight);
                }
                if(fine)StreetHardware();
                if(fit.terrace)Guard(length*.5f,h+.02f,length-.12f,.20f,false);
                for(int j=0;j<fit.dormerX.Length;j++){
                    float x=fit.dormerX[j]*length,w=fit.dormerW[j]*length,t=fit.dormerH[j];
                    Box(x,h,w+.23f,t,-.47f,1.17f,ashlar);
                    Panel(x,h+.115f,w,t-.182f,.14f,glass);
                    Surround(x,h+.115f,w,t-.182f,.06f,.158f,cream);
                    Panel(x,h+.115f,.048f,t-.17f,.167f,cream);
                    Box(x,h+t,w+.36f,.115f,-.37f,1.19f,Pigment(s.roof));
                }
            }
        }
    }
}
