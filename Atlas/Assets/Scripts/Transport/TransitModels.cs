using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    // Small reusable meshes, modelled at real scale with local +Z forward.
    // Materials and per-instance draws are shared across the entire city.
    internal static class TransitModels
    {
        public const int Pedestrian = 8;
        public const int Sail = Pedestrian + 8;
        public const int Ferry = Sail + 2;
        public const int Count = Ferry + 1;

        static readonly int[] Paint = {
            0xf8f2e2, 0xe55d42, 0x4b839a, 0xd8ddda, 0xe9a733, 0x334958,
            0xf3efe0, 0xf4d3a2
        };
        static readonly Color32 White=C(0xfff7e3);
        static readonly Color32 Alloy=C(0xabb3b1);
        static readonly Color32 Glass=C(0x274354);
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
                if (i<Pedestrian) Vehicle(g,i);
                else if (i<Sail) Walker(g,i-Pedestrian);
                else Boat(g,i-Sail);
                result[i]=g.Bake();
                result[i].name="Transit "+i;
                result[i].UploadMeshData(true);
            }
            return result;
        }

        static void Vehicle(Geo g,int variant)
        {
            bool cab=Bay.World==7 && (variant==3 || variant==4);
            Color32 paint=cab?C(0xffbc12):C(Paint[variant]);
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
                Color32 stripe=variant==6?C(0xe5703a):C(0x477e84);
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
                    g.Box((w*.5f-.075f)*s,r,axle*j,.23f,2*r,r*1.87f,Tyre);
                    g.Box((w*.5f+.043f)*s,r,axle*j,.042f,1.09f*r,1.09f*r,Alloy);
                }
            }
        }

        static readonly int[] Shirts={0xef7d48,0xf7edce,0x32978c,0x456282};
        static readonly int[] Skin={0xbb7753,0x8a5439,0xe9ac81,0xf3c397};
        static void Walker(Geo g,int k)
        {
            int style=k>>1;
            Color32 shirt=C(Shirts[style]);
            int stride=(k&1)==0?-1:1;
            g.Box(0,1.045f,0,.42f,.62f,.277f,shirt);
            g.Box(0,1.528f,.015f,.304f,.355f,.303f,C(Skin[style]));
            g.Box(0,1.67f,0,.327f,.152f,.336f,style==0?White:Tyre);
            for(int side=-1;side<=1;side+=2)
            {
                float t=.142f*side*stride;
                g.Beam(new Vector3(side*.11f,.78f,0),new Vector3(side*.125f,.018f,t),.16f,Tyre);
                g.Beam(new Vector3(side*.24f,1.32f,0),new Vector3(side*.274f,.77f,-t),.124f,shirt);
            }
        }

        static void Boat(Geo g,int kind)
        {
            bool ferry=kind==2;
            float w=ferry?2.31f:1.28f;
            float l=ferry?6.41f:4.05f;
            float y=ferry?1.08f:.66f;
            Color32 trim=C(kind==0?0x368c9b:kind==1?0xc3835a:0x1d6680);
            // Tapered bow and bright gunwale.
            g.Box(0,(y-.4f)*.5f,-l*.22f,w*2,y+.4f,l*1.56f,White);
            g.Box(0,y*.43f,-l*.22f,w*2+.03f,.19f,l*1.56f+.03f,trim);
            g.Box(0,y,-l*.22f,w*1.84f,.054f,l*1.46f,C(0xdea575));
            Vector3 bow=new Vector3(0,y,l);
            Vector3 left=new Vector3(-w,y,l*.56f),right=new Vector3(w,y,l*.56f);
            g.Tri(left,bow,right,White);
            Vector3 drop=Vector3.down*(y+.4f);
            g.Quad(left,left+drop,bow+drop,bow,White);
            g.Quad(bow,bow+drop,right+drop,right,White);
            if(ferry)
            {
                g.Box(0,y+.6f,-1,3.9f,1.2f,8.62f,White);
                g.Box(0,y+1.6f,-1,3.83f,1.09f,8.44f,Glass);
                g.Box(0,y+2.15f,-1,4.18f,.29f,8.88f,White);
                g.Box(0,y+2.86f,1.24f,3.12f,1.16f,2.9f,Glass);
                g.Box(0,y+3.45f,1.24f,3.31f,.23f,3.06f,White);
                g.Box(0,y+2.87f,-2.64f,1.32f,1.28f,1.44f,C(0xeb6535));
                g.Box(0,y+3.55f,-2.64f,1.36f,.23f,1.48f,Tyre);
                for(int j=-2;j<=2;j++)
                    g.Box(0,y+1.6f,1.69f*j-1,3.88f,1.09f,.14f,White);
            }
            else
            {
                g.Box(0,y+.22f,-.56f,1.66f,.54f,2.73f,White);
                g.Box(0,y+.485f,-.56f,1.41f,.235f,2.43f,Glass);
                g.Box(0,y+.62f,-.56f,1.54f,.13f,2.53f,White);
                g.Box(0,5.01f,.51f,.106f,9.46f,.106f,Alloy);
                Vector3 tack=new Vector3(0,2.17f,.51f);
                Vector3 clew=new Vector3(kind==0?1.93f:-1.88f,2.17f,-3.48f);
                Vector3 peak=new Vector3(0,9.42f,.51f);
                Vector3 reef=Vector3.Lerp(clew,peak,.25f);
                Vector3 lower=Vector3.Lerp(tack,peak,.25f);
                g.Beam(tack,clew,.079f,Alloy);
                g.Quad(tack,clew,reef,lower,trim); g.Quad(lower,reef,clew,tack,trim);
                g.Tri(lower,reef,peak,White); g.Tri(peak,reef,lower,White);
                Vector3 front=new Vector3(0,.94f,3.91f);
                Vector3 jib=new Vector3(.77f,1.52f,.77f);
                g.Tri(jib,front,peak,White); g.Tri(peak,front,jib,White);
            }
            // Three broken strokes of foam either side of the stern.
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<3;i++)
                {
                    float x=side*(w*(.96f+i*.52f));
                    float z=-l*(.32f+i*.74f);
                    Vector3 a=new Vector3(x,.07f,z);
                    Vector3 b=new Vector3(x+w*.422f*side,.07f,z-l*.63f);
                    Vector3 t=Vector3.right*(.16f+(2-i)*.073f);
                    g.Quad(a,a+t,b+t,b,C(i==0?0xe8fffa:0xabe0db));
                }
            }
        }
    }
}
