using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    // An optional express link between two existing street ends. The lower
    // street remains a separate edge even at the exact centre of the deck.
    [System.Serializable]
    public struct RaisedSpan
    {
        public byte radius,axis,height,start,end;
        public bool tunnel;
        internal bool Active=>radius>=5&&radius<=9&&axis<2&&height>=10&&height<=20&&start<=4&&end<=4;
        internal int Step=>axis==0?N:1;
        internal int Upkeep=>Active?radius*(tunnel?8:4)+height/2:0;
        internal int DeckCost=>radius*2*(tunnel?420:240);
        internal int PierCost=>(radius-2)*2*((tunnel?180:90)+height*6);
        internal int Walls=>(tunnel?1150:420)+80*(start+end);
        internal int Cost=>DeckCost+PierCost+Walls;
        internal float Grade=>100*Max(Max(start,end)*.5f/16,(height-Min(start,end))*.5f/(16*(radius-2)));
        internal float Clearance=>height*.5f-1;
        internal float Elevation(float at){
            float span=Abs(at),foot=at<0?start:end;
            float rise=span>=radius-1?foot*Clamp01(radius-span):Lerp(height,foot,(span-1)/(radius-2));
            return (tunnel?-.5f:.5f)*rise;
        }
        internal Vector3 Position(int root,float at,int direction){
            var along=axis==0?Vector3.forward:Vector3.right;
            var side=new Vector3(along.z,0,-along.x);
            return Pos(root%N,root/N)+along*(at*Size)+side*(direction*1.74f)+Vector3.up*(Streets.Surface+Elevation(at));
        }
        internal bool Fits(int root){
            int c=axis==0?root/N:root%N;return Active&&c>=radius&&c+radius<N;
        }
        internal void Draw(Geo g,int offset,LocalStyle pack){
            var concrete=C(0x98a1a2);var edge=C(0xd6d5cb);
            var girder=C(pack?.bridges=="oxide@1"?0x904739:pack?.bridges=="navy@1"?0x29475d:0x576b72);
            var pavement=Streets.SurfaceColor(0);
            float yaw=g.yaw;g.yaw=axis*90;
            // Covered portals meet the existing road at grade. The descending
            // bore is hidden below the ground mesh. Keep the crossing intact.
            if(tunnel){
                int segment=radius-Abs(offset);
                float sign=offset<0?-1:1;
                if(segment==0){
                    g.Box(0,.095f,-4*sign,9.4f,.055f,8,pavement);
                    g.Box(0,.14f,-1.9f*sign,.12f,.02f,3.7f,C(0xf4ce78));
                    g.Box(0,5.85f,-4*sign,10.8f,.65f,8,concrete);
                    g.Box(0,2.7f,-7.9f*sign,9.65f,5.6f,.12f,C(0x17232a));
                    for(int side=-1;side<=1;side+=2){
                        g.Box(side*5.04f,2.75f,-4*sign,.72f,5.6f,8,concrete);
                        g.Box(side*4.5f,.33f,-4*sign,.34f,.51f,8,edge);
                        g.Box(side*2.13f,5.59f,.04f*sign,1.65f,.46f,.17f,girder);
                        g.Box(side*2.13f,5.59f,.16f*sign,.39f,.21f,.08f,C(side==sign?0x71e3c0:0xff8d58,132));
                        if(!g.low)for(int lamp=1;lamp<=3;lamp++)
                            g.Box(side*3.8f,5.47f,-lamp*2*sign,.24f,.12f,1.2f,C(0xffedbc,118));
                    }
                }else if(segment>0&&offset!=0){
                    float top=6.2f+Elevation(offset);
                    if(top>.08f){
                        float h=Min(6.2f,top+1);
                        g.Box(0,top-h*.5f,0,10.8f,h,16,concrete);
                        if(!g.low)for(int j=-1;j<=1;j++)g.Box(0,top+.05f,j*4,6,.12f,1.4f,girder);
                    }
                }
                g.yaw=yaw;return;
            }
            float a=Max(-radius,offset-.5f),b=Min(radius,offset+.5f);
            var span=this;
            Vector3 P(float x,float u,float h=0)=>new Vector3(x,span.Elevation(u)+Streets.Surface+h,(u-offset)*16);
            void Strip(float l,float r,float u,float v,float h,Color32 color){
                g.Quad(P(l,u,h),P(l,v,h),P(r,v,h),P(r,u,h),color);
            }
            for(int i=0;i<2;i++){
                float u=i==0?a:offset,v=i==0?offset:b;
                if(v<=u)continue;
                Strip(-4.6f,4.6f,u,v,0,pavement);
                Strip(4.6f,-4.6f,u,v,-.8f,concrete);
                for(int side=-1;side<=1;side+=2){
                    float x=side*4.6f;
                    g.Quad(P(x,u),P(x,v),P(x,v,-.8f),P(x,u,-.8f),girder);
                    g.Quad(P(x,v),P(x,u),P(x,u,-.8f),P(x,v,-.8f),girder);
                    Strip(side*3.6f-.06f,side*3.6f+.06f,u,v,.023f,edge);
                    g.Beam(P(x*.94f,u,.14f),P(x*.94f,v,.14f),.38f,concrete);
                    g.Beam(P(x*.94f,u,1.03f),P(x*.94f,v,1.03f),.12f,girder);
                    if(!g.low)g.Beam(P(x*.94f,u,.59f),P(x*.94f,v,.59f),.078f,girder);
                    for(int k=0;k<3;k++){
                        float z=Lerp(u,v,k/3f);
                        g.Beam(P(x*.94f,z,.28f),P(x*.94f,z,1.03f),.09f,girder);
                    }
                }
                Strip(-.068f,.068f,u,Lerp(u,v,.49f),.025f,C(0xf4ce78));
            }
            if(Abs(offset)>=1&&Abs(offset)<radius-1){
                float h=Elevation(offset);
                g.Box(0,(h-1)*.5f,0,2.45f,Max(.1f,h-1),1.7f,concrete);
                g.Box(0,h-1.09f,0,8.3f,.72f,1.83f,concrete);
                g.Box(0,.25f,0,3.35f,.52f,2.63f,concrete);
            }
            if(Abs(offset)==radius-1){
                float h=Elevation(offset);
                g.Box(0,h*.5f-.16f,0,8.9f,Max(.12f,h-.36f),2,concrete);
            }
            if(!g.low&&offset%2==0&&Abs(offset)<radius){
                float x=offset%4==0?4.32f:-4.32f;
                var pole=P(x,offset);g.Cylinder(pole,.082f,5.8f,girder,7);
                g.Beam(pole+Vector3.up*5.67f,pole+new Vector3(-x*.46f,6,0),.09f,girder);
                g.Box(pole+new Vector3(-x*.46f,5.96f,0),new Vector3(.78f,.13f,.37f),C(0xffedbc,113));
            }
            g.yaw=yaw;
        }
    }
    public sealed partial class HarborView
    {
        bool SpanCell(Geo g,int id,out int anchor){
            anchor=map[id].spanRoot-1;
            if((uint)anchor>=Count||map[anchor].kind!=Kind.Road)return false;
            var plan=map[anchor].raised;
            if(!plan.Fits(anchor)||(id-anchor)%plan.Step!=0||Abs(id-anchor)>plan.radius*plan.Step)return false;
            g.origin=Pos(id%N,id/N);g.yaw=0;
            int prior=g.Count;
            plan.Draw(g,(id-anchor)/plan.Step,PackAt(anchor));
            g.MarkRoad(prior,anchor);
            return true;
        }
    }
}
