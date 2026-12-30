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
        internal bool Active=>radius>=5&&radius<=9&&axis<2&&height>=10&&height<=20&&start<=4&&end<=4;
        internal int Step=>axis==0?N:1;
        internal int Upkeep=>Active?radius*4+height/2:0;
        internal int DeckCost=>radius*2*240;
        internal int PierCost=>(radius-2)*2*(90+height*6);
        internal int Walls=>420+80*(start+end);
        internal int Cost=>DeckCost+PierCost+Walls;
        internal float Grade=>100*Max(Max(start,end)*.5f/16,(height-Min(start,end))*.5f/(16*(radius-2)));
        internal float Clearance=>height*.5f-1;
        internal float Elevation(float at){
            float span=Abs(at),foot=at<0?start:end;
            if(span>=radius-1)return .5f*foot*Clamp01(radius-span);
            return .5f*Lerp(height,foot,(span-1)/(radius-2));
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
