using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct SiteMachine
    {
        static readonly Color32 Tire=C(0x30343a), Tread=C(0x545859), Rim=C(0x848581),
            Trim=C(0xfbc04a), Shade=C(0x9f5615), Seal=C(0x253037),
            Pane=C(0x385b6b), Glint=C(0x608593), Chrome=C(0xb1b7b3);

        // Local X is the axle. A capsule-shaped chain runs over the end wheels.
        static Vector3 ChainPoint(float x,int n,int steps,float radius,float half){
            float a;
            if(n<=steps){a=PI*n/steps;return V(x,.34f+radius*Cos(a),half+radius*Sin(a));}
            a=PI+PI*(n-steps-1)/steps;
            return V(x,.34f+radius*Cos(a),-half+radius*Sin(a));
        }
        static void TrackSet(Geo g,bool crane){
            float half=crane?1.13f:.99f;
            for(int side=-1;side<=1;side+=2){
                float x=.79f*side;
                float inner=x-.235f,outer=x+.235f;
                int steps=g.low?3:7, count=2*(steps+1);
                for(int j=0;j<count;j++){
                    int k=(j+1)%count;
                    var a=ChainPoint(inner,j,steps,.322f,half);
                    var b=ChainPoint(inner,k,steps,.322f,half);
                    var c=ChainPoint(outer,k,steps,.322f,half);
                    var d=ChainPoint(outer,j,steps,.322f,half);
                    g.Quad(a,b,c,d,Tire);
                    for(int s=-1;s<=1;s+=2){
                        float sx=x+s*.235f;
                        var p=ChainPoint(sx,j,steps,.322f,half);
                        var q=ChainPoint(sx,k,steps,.322f,half);
                        var r=ChainPoint(sx,k,steps,.222f,half);
                        var u=ChainPoint(sx,j,steps,.222f,half);
                        if(s>0)g.Quad(p,q,r,u,Tread);else g.Quad(q,p,u,r,Tread);
                    }
                }
                g.Box(x,.35f,0,.38f,.35f,half*2,Tire);
                if(g.low)continue;
                for(int j=0;j<5;j++){
                    float z=Lerp(-half,half,j/4f);
                    float r=j==0||j==4?.224f:.174f;
                    Tube(g,V(x-.24f,.34f,z),V(x+.24f,.34f,z),r,r,Seal,10);
                    float face=x+side*.25f;
                    Tube(g,V(face-side*.017f,.34f,z),V(face+side*.019f,.34f,z),r*.64f,r*.64f,Rim,8);
                    Tube(g,V(face+side*.02f,.34f,z),V(face+side*.039f,.34f,z),r*.28f,r*.28f,Shade,6);
                }
                // Flat shoes and their raised grousers along the two straight runs.
                int shoes=crane?12:10;
                for(int j=0;j<shoes;j++){
                    float z=Lerp(-half,half,(j+.5f)/shoes);
                    g.Box(x,.659f,z,.51f,.048f,.15f,Tread);
                    g.Box(x,.692f,z,.5f,.031f,.054f,Rim);
                    g.Box(x,.025f,z,.50f,.046f,.15f,Tread);
                }
                for(int end=-1;end<=1;end+=2)for(int j=1;j<6;j++){
                    float a=PI*j/6;
                    var p=V(x-.25f,.34f+.331f*Cos(a),end*(half+.331f*Sin(a)));
                    var q=p+Vector3.right*.50f;
                    g.Beam(p,q,.048f,Tread);
                }
            }
            g.Box(0,.46f,0,1.43f,.25f,1.18f,Seal);
        }

        // Cylinders along arbitrary axes for wheel hubs, pins and hydraulic rods.
        static void Tube(Geo g,Vector3 a,Vector3 b,float r,float end,Color32 color,int sides){
            var dir=b-a;
            if(dir.sqrMagnitude<.00001f)return;
            dir.Normalize();
            var u=Vector3.Cross(dir,Abs(dir.y)>.85f?Vector3.forward:Vector3.up).normalized;
            var v=Vector3.Cross(dir,u);
            var p=a+u*r;var q=b+u*end;
            for(int j=1;j<=sides;j++){
                float angle=2*PI*j/sides;
                var radial=u*Cos(angle)+v*Sin(angle);
                var pp=a+radial*r;var qq=b+radial*end;
                g.Quad(p,pp,qq,q,color);
                g.Tri(a,pp,p,color);g.Tri(b,q,qq,color);
                p=pp;q=qq;
            }
        }

        // Four-sided tapered steel section. Local X stays across the boom.
        static void Section(Geo g,Vector3 a,Vector3 b,float w0,float d0,float w1,float d1,Color32 c){
            var dir=(b-a).normalized;
            var right=Vector3.right;
            var up=Vector3.Cross(dir,right).normalized;
            var a0=a-right*w0*.5f-up*d0*.5f;
            var a1=a+right*w0*.5f-up*d0*.5f;
            var a2=a+right*w0*.5f+up*d0*.5f;
            var a3=a-right*w0*.5f+up*d0*.5f;
            var b0=b-right*w1*.5f-up*d1*.5f;
            var b1=b+right*w1*.5f-up*d1*.5f;
            var b2=b+right*w1*.5f+up*d1*.5f;
            var b3=b-right*w1*.5f+up*d1*.5f;
            g.Quad(a0,a1,b1,b0,c);g.Quad(a1,a2,b2,b1,c);
            g.Quad(a2,a3,b3,b2,c);g.Quad(a3,a0,b0,b3,c);
            g.Quad(a3,a2,a1,a0,c);g.Quad(b0,b1,b2,b3,c);
        }

        static Vector3 CabCorner(float x,float y,float z)=>new Vector3(x,y,z);
        static void UpperHouse(Geo g,bool crane){
            g.Box(0,1.03f,-.18f,1.93f,.43f,2.13f,Yellow);
            // Faceted rear counterweight and its safety stripe.
            g.Box(0,1.26f,-1.05f,1.82f,.49f,.54f,Yellow);
            g.Box(0,1.25f,-1.35f,1.53f,.31f,.09f,Shade);
            g.Box(0,1.07f,-1.38f,1.57f,.065f,.065f,Seal);
            if(!g.low){
                for(int s=-1;s<=1;s+=2){
                    g.Box(s*.73f,1.31f,-1.415f,.22f,.12f,.058f,Red);
                    g.Box(s*.84f,1.02f,-.22f,.12f,.14f,.77f,Shade);
                    for(int j=0;j<3;j++)g.Box(s*.93f,1.05f,-.43f+j*.22f,.11f,.07f,.12f,Trim);
                }
            }
            // Right-hand power pack with recessed slats and exhaust stack.
            g.Box(.48f,1.42f,-.57f,.92f,.39f,1.28f,Yellow);
            g.Box(.49f,1.64f,-.68f,.80f,.07f,.93f,Trim);
            if(!g.low){
                g.Box(.953f,1.42f,-.62f,.036f,.31f,.97f,Seal);
                for(int j=0;j<7;j++)g.Box(.977f,1.43f,-1.02f+j*.135f,.036f,.24f,.046f,Shade);
                Tube(g,V(.69f,1.67f,-.92f),V(.69f,2.12f,-.92f),.054f,.045f,Seal,7);
                g.Box(.69f,2.13f,-.96f,.12f,.075f,.16f,Seal);
            }
            // Raked windscreen and narrower roof. The lower sill stays opaque.
            float left=-.94f,right=-.07f;
            float zl=-.62f,zf=crane?.62f:.72f;
            g.Box(-.505f,1.43f,.04f,.91f,.30f,1.33f,Yellow);
            var a=CabCorner(left,1.58f,zl);var b=CabCorner(left,1.58f,zf);
            var c=CabCorner(right,1.58f,zf);var d=CabCorner(right,1.58f,zl);
            var e=CabCorner(left+.035f,2.46f,zl+.035f);var f=CabCorner(left+.035f,2.46f,zf-.23f);
            var h=CabCorner(right-.025f,2.46f,zf-.23f);var i=CabCorner(right-.025f,2.46f,zl+.035f);
            g.Quad(a,b,f,e,Pane);g.Quad(b,c,h,f,Glass);
            g.Quad(c,d,i,h,Pane);g.Quad(d,a,e,i,Glass);
            g.Quad(e,f,h,i,Yellow);
            g.Box(-.505f,2.49f,.005f,.98f,.115f,1.31f,Yellow);
            if(g.low)return;
            g.Beam(a,e,.065f,Yellow);g.Beam(b,f,.071f,Yellow);
            g.Beam(c,h,.071f,Yellow);g.Beam(d,i,.062f,Yellow);
            g.Beam(f,h,.073f,Trim);g.Beam(a,b,.062f,Shade);
            g.Beam(b,c,.062f,Shade);g.Beam(c,d,.062f,Shade);
            // Door surround, latch, mirror, windscreen wiper and work lights.
            float sx=left-.009f;
            g.Beam(V(sx,1.62f,-.24f),V(sx+.032f,2.42f,-.22f),.043f,Yellow);
            g.Box(sx-.023f,1.70f,-.33f,.052f,.052f,.17f,Seal);
            g.Beam(V(left,2.19f,zf-.12f),V(left-.19f,2.20f,zf-.01f),.036f,Seal);
            g.Box(left-.20f,2.18f,zf-.01f,.09f,.24f,.15f,Seal);
            g.Beam(V(-.49f,1.66f,zf+.007f),V(-.27f,2.13f,zf-.105f),.027f,Seal);
            g.Box(-.80f,2.51f,.64f,.17f,.105f,.10f,White);
            g.Box(-.22f,2.51f,.64f,.17f,.105f,.10f,White);
            g.Box(.65f,1.73f,-.54f,.15f,.09f,.16f,C(0xff8a16,112));
            // Front step and handrail on the cab side.
            g.Box(-1.00f,1.01f,.35f,.22f,.10f,.46f,Seal);
            g.Beam(V(-1.03f,1.15f,.55f),V(-1.03f,1.63f,.55f),.035f,Trim);
        }

        // Stay inside the pad at rail height. The 2.03 m setback includes
        // the boom's half-width and the 37 cm lateral offset of the hinge.
        internal static Vector3 MobileTip(Vector3 joint,float deck,float time){
            float run=3.98f+.39f*Sin(time*.87f)-.32f*InverseLerp(3.5f,6,deck);
            float slope=(deck+1.16f-joint.y)/1.31f;
            return V(joint.x,Max(deck+5.35f,joint.y+slope*(run-joint.z)),run);
        }

        static void MobileBoom(Geo g,Vector3 root,float deck,float time){
            var joint=root+V(0,.11f,-.08f);
            var tip=MobileTip(joint,deck,time);
            Section(g,joint,Vector3.Lerp(joint,tip,.55f),.54f,.57f,.44f,.47f,Yellow);
            Section(g,Vector3.Lerp(joint,tip,.50f),Vector3.Lerp(joint,tip,.80f),.38f,.39f,.32f,.34f,Shade);
            Section(g,Vector3.Lerp(joint,tip,.77f),tip,.27f,.29f,.23f,.25f,Chrome);
            var ram=Vector3.Lerp(root,tip,.45f);
            Ram(g,root+V(0,-.13f,.57f),ram+V(0,-.17f,.02f));
            if(!g.low){
                for(int s=-1;s<=1;s+=2){
                    var off=Vector3.right*(s*.28f);
                    Tube(g,joint+off-Vector3.right*.04f,joint+off+Vector3.right*.04f,.13f,.13f,Rim,8);
                    g.Box(Vector3.Lerp(joint,tip,.52f)+Vector3.right*(s*.24f),V(.08f,.23f,.28f),Seal);
                }
                g.Beam(joint+V(.31f,.1f,0),Vector3.Lerp(joint,tip,.52f)+V(.24f,.1f,0),.038f,Seal);
            }
            g.Box(tip,V(.48f,.40f,.43f),Yellow);
            if(!g.low){
                Tube(g,tip+V(-.26f,0,0),tip+V(.26f,0,0),.16f,.16f,Seal,10);
                Tube(g,tip+V(-.29f,0,0),tip+V(.29f,0,0),.064f,.064f,Rim,8);
            }
            // Keep the pallet above the guardrail throughout the lift.
            float hookY=deck+3.57f-.55f*Sin(time*1.38f);
            g.origin=g.WorldPoint(Hook(g,tip,tip.y-hookY));
            Slings(g);Pallet(g);
        }
    }
}
