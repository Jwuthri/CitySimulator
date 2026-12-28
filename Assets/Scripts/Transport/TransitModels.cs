using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    // Small reusable meshes, modelled at real scale with local +Z forward.
    // Materials and per-instance draws are shared across the entire city.
    internal static class TransitModels
    {
        public const int Pedestrian = 8;
        public const int CarDetail = Pedestrian + 16, PersonDetail=CarDetail+8, WalkFrames=StreetPeople.WalkFrames, Standing=PersonDetail+8*WalkFrames, Ambulance=Standing+8, Groceries=Ambulance+1, Flask=Groceries+1, Cycle=Flask+1, Pedals=8, Count=Cycle+Pedals;

        static readonly int[] Paint = {
            0xd4d1c9, 0x96332d, 0x455e6b, 0xb9bec0, 0xe9a023, 0x28445d,
            0xd8d5c9, 0x8f989a
        };
        static readonly Color32 White=C(0xfff7e3);
        static readonly Color32 Alloy=C(0xabb3b1);
        static readonly Color32 Glass=C(0x1e2c36,3);
        static readonly Color32 Tyre=C(0x26343c);
        static readonly Color32 Headlamp=C(0xffefbe,235);
        static readonly Color32 Tail=C(0xee492f,170);

        public static Mesh[] Build()
        {
            var result = new Mesh[Count];
            var g = new Geo();
            for(int i=0;i<Count;i++)
            {
                g.Clear();
                if(i>=Cycle)CycleModel.Build(g,i-Cycle);
                else if(i==Groceries)MarketBag(g);
                else if(i==Flask)TrailBottle(g);
                else if(i==Ambulance){
                    Vehicle(g,6);
                    g.Box(0,1.55f,-.86f,2.1f,1.65f,3.54f,White);
                    g.Box(0,1.1f,-.86f,2.13f,.22f,3.57f,C(0xe44443));
                    g.Box(0,2.4f,-.86f,.36f,.05f,1.5f,C(0xe44443));
                    g.Box(0,2.4f,-.86f,1.5f,.05f,.36f,C(0xe44443));
                    g.Box(-.46f,2.21f,1.55f,.81f,.22f,.38f,C(0xff3042,245));
                    g.Box(.46f,2.21f,1.55f,.81f,.22f,.38f,C(0x309aff,245));
                }
                else if(i>=Standing)StreetPeople.Build(g,i-Standing,StreetPeople.Standing);
                else if(i>=PersonDetail){
                    int pose=i-PersonDetail;
                    StreetPeople.Build(g,pose/WalkFrames,pose%WalkFrames);
                }
                else if(i>=CarDetail)StreetVehicles.Build(g,i-CarDetail);
                else if (i<Pedestrian) Vehicle(g,i);
                else Walker(g,i-Pedestrian);
                result[i]=g.Bake();
                result[i].name="Transit "+i;
                result[i].UploadMeshData(true);
            }
            return result;
        }

        // Small instanced attachments. The origin is the right-hand grip,
        // and the equipment stays inside the pedestrian clearance envelope.
        static void MarketBag(Geo g)
        {
            var kraft=C(0xda9b53);var edge=C(0xffdb8f);
            g.Box(.045f,-.275f,0,.166f,.298f,.302f,kraft);
            g.Box(.045f,-.143f,0,.176f,.04f,.312f,edge);
            g.Box(.045f,-.121f,0,.151f,.012f,.279f,C(0x804b2d));
            for(int i=-1;i<=1;i+=2){
                var end=new Vector3(.045f,-.126f,.097f*i);
                g.Beam(end,new Vector3(0,.005f,i*.037f),.017f,edge);
                g.Cylinder(new Vector3(.135f,-.271f,i*.028f),.027f,.043f,C(0x449466),6,.013f);
            }
            g.Beam(new Vector3(.086f,-.137f,-.072f),new Vector3(.102f,.059f,-.132f),.064f,C(0xefaf45));
            for(int i=0;i<3;i++){
                float y=-.036f+.031f*i;
                g.Box(.128f,y,-.106f-.009f*i,.016f,.012f,.048f,edge);
            }
            for(int i=-1;i<=1;i+=2)
                g.Beam(new Vector3(.046f,-.13f,.064f),new Vector3(.061f+.042f*i,-.045f,.094f+.039f*i),.055f,C(i<0?0x69a443:0x91c54c));
        }
        static void TrailBottle(Geo g)
        {
            var neck=C(0xf2e6ce);
            g.Cylinder(new Vector3(0,-.205f,0),.053f,.176f,C(0x007d87),8);
            g.Cylinder(new Vector3(0,-.191f,0),.054f,.026f,C(0x78dcd4),8);
            g.Cylinder(new Vector3(0,-.029f,0),.053f,.028f,neck,8,.031f);
            g.Cylinder(new Vector3(0,-.002f,0),.031f,.065f,neck,8);
            g.Cylinder(new Vector3(0,.061f,0),.036f,.028f,C(0xe65b37),8);
        }

        static bool Taxi(int variant)=>Bay.World==7 && (variant==3 || variant==4);
        static Color32 Body(int variant)=>Taxi(variant)?C(0xe69b19):C(Paint[variant]);
        static Color32 Stripe(int variant)=>variant==6?C(0x925437):C(0x477e84);
        static void Vehicle(Geo g,int variant,bool tagged=false)
        {
            bool cab=Taxi(variant);
            Color32 paint=tagged?C(0,32):Body(variant);
            bool commercial=variant>=6;
            bool compact=variant==0 || variant==2 || variant==4;
            float w=commercial?2.03f:1.79f;
            float l=commercial?5.32f:compact?3.86f:4.41f;
            float h=commercial?.98f:.81f;
            float r=commercial?.39f:.306f;
            float axle=l*.322f;
            g.Box(0,.26f,0,w*.86f,.24f,l*.95f,Tyre);
            g.Box(0,(.23f+h)*.5f,0,w,h-.23f,l,paint);
            g.Box(0,.39f,0,w+.015f,.135f,l+.054f,commercial?Alloy:paint);
            if(commercial)
            {
                Color32 stripe=tagged?C(0,64):Stripe(variant);
                g.Box(0,1.51f,-.86f,w+.04f,1.68f,3.48f,paint);
                g.Box(0,1.65f,-.86f,w+.055f,.38f,3.5f,stripe);
                g.Box(0,1.49f,1.54f,w*.937f,1.08f,1.35f,Glass);
                g.Box(0,2.02f,1.55f,w*.953f,.16f,1.42f,paint);
                g.Box(0,1.5f,-2.618f,.092f,1.45f,.04f,Alloy);
            }
            else
            {
                // Raked windscreen and rear glass, with a longer roof on hatchbacks.
                float baseX=w*.468f, roofX=w*.409f;
                float aft=compact?-1.64f:-1.57f;
                float back=compact?-1.38f:-.91f;
                float top=compact?1.5f:1.34f;
                Vector3 a=new Vector3(-baseX,h,aft), b=new Vector3(baseX,h,aft);
                Vector3 c=new Vector3(-baseX,h,1.19f), d=new Vector3(baseX,h,1.19f);
                Vector3 e=new Vector3(-roofX,top,back), f=new Vector3(roofX,top,back);
                Vector3 j=new Vector3(-roofX,top,.53f), k=new Vector3(roofX,top,.53f);
                g.Quad(a,e,f,b,Glass); g.Quad(d,k,j,c,C(0x537584));
                g.Quad(a,c,j,e,Glass); g.Quad(b,f,k,d,Glass);
                g.Box(0,top,(back+.53f)/2,roofX*2+.045f,.097f,.55f-back,paint);
                g.Box(0,(h+top)*.5f,-.34f,baseX*2-.065f,top-h,.12f,paint);
                if(cab){
                    g.Box(0,top+.17f,-.28f,.78f,.26f,.42f,Headlamp);
                    g.Box(0,.66f,0,w+.02f,.105f,1.92f,Tyre);
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                float x=w*.344f*s;
                g.Box(x,h-.165f,l*.5f,w*.182f,.185f,.065f,Headlamp);
                g.Box(x,h-.165f,-l*.5f,w*.175f,.18f,.075f,Tail);
                for(int j=-1;j<=1;j+=2)
                {
                    // Octagonal tyre and hub use the same 24 triangles as two boxes.
                    var hub=new Vector3((w*.5f+.054f)*s,r,axle*j);
                    var last=Vector3.up*r;
                    for(int k=1;k<=8;k++){
                        float a=k*Mathf.PI*.25f;
                        var next=new Vector3(0,Mathf.Cos(a)*r,Mathf.Sin(a)*r*s);
                        g.Quad(hub+last*.49f,hub+last,hub+next,hub+next*.49f,Tyre);
                        g.Tri(hub,hub+last*.49f,hub+next*.49f,Alloy);
                        last=next;
                    }
                }
            }
        }

        static readonly int[] Shirts={0x987246,0x934742,0x43675f,0x27364a,0xb5b5aa,0x694756,0x528177,0x865744};
        static readonly int[] Skin={0xda8e62,0x99593e,0xffc59a,0xd89467,0x8b4f38,0xeda27c,0xbf754d,0xf2bb8a};
        // Distant meshes differ only in shape and palette. Keep both cab
        // shapes in New York, including the roof sign and trim. The walker
        // variants each share two stride meshes across all eight outfits.
        internal const int ProxyShapes=7;
        internal static int ProxyShape(int distant){
            if(distant>=Pedestrian)return 5+(distant&1);
            if(distant>=6)return 2;
            return Taxi(distant)?distant:distant&1;
        }
        internal static Vector4[] ProxyPalette(){
            var colors=new Vector4[48];
            for(int i=0;i<8;i++){
                colors[3*i]=(Color)Body(i);
                colors[3*i+1]=(Color)Stripe(i);
                colors[24+3*i]=(Color)C(Shirts[i]);
                colors[24+3*i+1]=(Color)C(Skin[i]);
                colors[24+3*i+2]=(Color)(i==7?Alloy:Tyre);
            }
            return colors;
        }
        internal static void BuildProxies(Mesh[] meshes,int start){
            var g=new Geo();
            for(int shape=0;shape<ProxyShapes;shape++){
                if((shape==3||shape==4)&&!Taxi(shape))continue;
                g.Clear();
                if(shape<5)Vehicle(g,shape==2?6:shape,true);
                else Walker(g,shape-5,true);
                var mesh=meshes[start+shape]=g.Bake();
                mesh.name="Traffic proxy "+shape;
                mesh.UploadMeshData(true);
            }
        }
        static void Walker(Geo g,int k,bool tagged=false)
        {
            int style=k>>1;
            Color32 shirt=tagged?C(0,32):C(Shirts[style]);
            Color32 skin=tagged?C(0,64):C(Skin[style]);
            Color32 hair=tagged?C(0,96):(style==7?Alloy:Tyre);
            int stride=(k&1)==0?-1:1;
            g.Box(0,1.045f,0,.42f,.62f,.277f,shirt);
            g.Box(0,1.528f,.015f,.221f,.268f,.224f,skin);
            g.Box(0,1.644f,0,.233f,.096f,.247f,hair);
            for(int side=-1;side<=1;side+=2)
            {
                float t=.142f*side*stride;
                g.Beam(new Vector3(side*.11f,.78f,0),new Vector3(side*.125f,.018f,t),.16f,Tyre);
                g.Beam(new Vector3(side*.24f,1.32f,0),new Vector3(side*.274f,.77f,-t),.124f,shirt);
            }
        }

    }
}
