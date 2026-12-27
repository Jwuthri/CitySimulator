using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    static class MetroArt
    {
        static readonly Color32 Navy=C(0x112d41), Iron=C(0x354e61), Frost=C(0xeaf4f0), Silver=C(0x91abb2);
        static readonly Color32 Tile=C(0xc9c8b9),Glass=C(0x2d5a76),White=C(0xe9ffff,242);
        static readonly Color32 Safety=C(0xffca52,147),Light=C(0xffeda6,235),Coral=C(0xf35648,173);

        internal static void Letter(Geo g,Vector3 origin,float r,Color32 ink)
        {
            var a=origin+new Vector3(-r,-r,0);
            var b=origin+new Vector3(-r,r,0);
            var c=origin+new Vector3(0,-r*.18f,0);
            var d=origin+new Vector3(r,r,0);
            var e=origin+new Vector3(r,-r,0);
            float w=r*.39f;
            g.Beam(a,b,w,ink);g.Beam(b,c,w,ink);g.Beam(c,d,w,ink);g.Beam(d,e,w,ink);
        }

        public static void Entrance(Geo g,Color32 color,bool corner,Color32 secondary)
        {
            color.a=75;
            float d=corner?1.39f:2.47f;
            g.Box(0,.12f,0,2.94f,.17f,2*d,Tile);
            g.Box(0,.214f,.08f,2.31f,.06f,d*1.82f,Navy);
            // Descending steps darken below the headhouse canopy.
            for(int j=0;j<6;j++){
                float z=-d*.81f+d*.24f*j;
                g.Box(0,.36f-.021f*j,z,2,.052f,d*.22f,Color32.Lerp(Silver,Navy,j/5f));
                g.Box(0,.39f-.021f*j,z-.10f,2,.02f,.048f,j==0?Safety:Iron);
            }
            for(int s=-1;s<=1;s+=2){
                float x=s*1.19f;
                g.Box(x,.54f,0,.18f,.76f,2*d,Iron);
                g.Box(x,.89f,0,.23f,.17f,2*d+.08f,Silver);
                g.Box(x,1.55f,.25f*d,.088f,1.27f,1.41f*d,Glass);
                g.Box(x,2.31f,.22f*d,.15f,.25f,1.5f*d,color);
                for(int j=0;j<3;j++) g.Box(x,1.56f,(j*.87f-.83f)*d,.125f,2.85f,.12f,Frost);
                g.Beam(new Vector3(s*.92f,1.12f,-d),new Vector3(s*.92f,.75f,.36f*d),.079f,Light);
                g.Box(x,.79f,-d-.013f,.16f,.74f,.14f,color);
            }
            g.Box(0,1.49f,d-.13f,2.39f,2.57f,.14f,Navy);
            g.Box(0,2.61f,d-.27f,1.78f,.16f,.11f,Light);
            // Glazed folded roof with cream perimeter trim and a lit fascia.
            g.Box(0,2.91f,0,2.91f,.22f,2*d+.51f,Navy);
            g.Box(0,3.045f,0,2.73f,.1f,2*d+.25f,C(0x67bfc3));
            for(int i=-2;i<=2;i++)g.Box(0,3.109f,i*d*.50f,2.94f,.08f,.075f,Frost);
            for(int s=-1;s<=1;s+=2){
                g.Box(1.45f*s,2.87f,0,.052f,.17f,d*2+.51f,color);
                g.Box(0,2.87f,(d+.253f)*s,2.91f,.17f,.065f,color);
                g.Box(0,2.76f,(d+.156f)*s,2.33f,.072f,.14f,Light);
                g.Box(s*.49f,3.39f,-.47f,.094f,.69f,.094f,Iron);
            }
            g.Box(0,4.21f,-.47f,2.07f,1.81f,.26f,Navy);
            for(int s=-1;s<=1;s+=2){
                g.Box(0,4.21f,-.47f+.14f*s,1.90f,1.63f,.04f,color);
                Letter(g,new Vector3(0,4.21f,-.47f+s*.219f),.525f,White);
            }
            if(secondary.a>0){
                secondary.a=61;
                g.Box(0,3.25f,-.47f,1.93f,.19f,.26f,secondary);
            }
        }

        public static void Car(Geo g,Color32 trim,bool cab)
        {
            trim.a=0;
            // Local +Z faces the lead cab. Wheelsets sit on separate bogies.
            g.Box(0,.52f,0,2.54f,.64f,10.33f,Navy);
            g.Box(0,1.81f,0,2.92f,2.55f,10.24f,Frost);
            g.Box(0,2.23f,0,2.96f,1.12f,10.26f,Glass);
            g.CappedBox(2.995f,0,2.92f,.406f,10.32f,.17f,.218f,Silver);
            g.CappedBox(3.38f,0,2.44f,.071f,10.11f,.22f,.056f,Frost);
            g.Box(0,1.27f,0,2.98f,.59f,10.32f,trim);
            g.Box(0,2.18f,-5.33f,2.39f,2.17f,.52f,Iron);
            for(int i=0;i<3;i++)g.Box(0,2.19f,-5.19f-i*.18f,2.5f,2.26f,.061f,Navy);
            if(cab){
                g.Box(0,1.61f,5.06f,2.78f,1.89f,.57f,trim);
                g.Box(0,2.33f,5.27f,2.59f,1.28f,.26f,Navy);
                var a=new Vector3(-1.16f,1.77f,5.535f);
                var b=new Vector3(1.16f,1.77f,5.535f);
                var rake=new Vector3(0,.862f,-.125f);
                var sky=C(0x8ec5d2);
                g.Quad(a,b,b+rake,a+rake,Navy,Navy,sky,sky);
                g.Beam(a,b,.09f,Navy);
                g.Beam(a,a+rake,.095f,Navy);
                g.Beam(b,b+rake,.095f,Navy);
                g.Beam(a+rake,b+rake,.086f,Navy);
                g.Box(0,2.79f,5.416f,1.16f,.11f,.056f,Light);
                g.Box(0,3.03f,5.08f,2.66f,.16f,.57f,Frost);
                g.Box(0,.76f,5.25f,2.53f,.26f,.37f,Iron);
            }
            else g.Box(0,2.04f,5.35f,2.49f,2.44f,.49f,Navy);
            for(int s=-1;s<=1;s+=2){
                var lower=new Vector3(s*1.484f,1.68f,-s*5.07f);
                var up=Vector3.up*1.101f;
                var span=Vector3.forward*(s*10.14f);
                var skyTint=C(0x72a3bb);
                g.Quad(lower,lower+up,lower+up+span,lower+span,Navy,skyTint,skyTint,Navy);
                if(cab)g.Box(s*.91f,1.32f,5.375f,.48f,.22f,.13f,White);
                g.Box(0,.32f,s*3.45f,2.75f,.51f,1.6f,Iron);
                g.Box(s*1.41f,3.06f,0,.13f,.20f,10.24f,trim);
                for(int j=-2;j<=2;j++)g.Box(s*1.48f,2.22f,j*2.33f,.07f,1.18f,.095f,Navy);
                for(int door=-1;door<=1;door+=2){
                    float z=door*2.78f;
                    g.Box(s*1.513f,1.80f,z,.055f,2.4f,1.52f,Navy);
                    g.Box(s*1.529f,2.876f,z,.034f,.079f,1.33f,Light);
                    g.Box(s*1.528f,.735f,z,.045f,.102f,1.37f,Safety);
                }
                g.CappedBox(3.42f,s*2.65f,1.78f,.19f,2.57f,.18f,.115f,Silver);
                for(int i=-2;i<=2;i++)g.Box(0,3.63f,s*2.65f+i*.38f,1.44f,.06f,.18f,Iron);
            }
            g.Box(0,3.45f,0,2.47f,.14f,1.39f,trim);
        }

        public static void Platform(Geo g,Color32 trim,int index,bool terminal)
        {
            trim.a=0;
            float d=terminal?2.55f:4.26f;
            for(int s=-1;s<=1;s+=2){
                float x=d*s;
                g.Box(x+1.43f*s,.04f,0,3.01f,1.16f,36,Iron);
                g.Box(x+1.43f*s,.71f,0,3.01f,.17f,36,Tile);
                g.Box(x+.15f*s,.825f,0,.28f,.048f,36,Safety);
                g.Box(x+2.96f*s,.40f,0,.33f,2.1f,36,Navy);
                g.Box(x+2.96f*s,1.52f,0,.36f,.18f,36,trim);
                // Backlit tiled columns and benches.
                for(int j=-2;j<=2;j++){
                    g.Box(x+2.68f*s,2,j*7.74f,.51f,2.69f,.58f,Iron);
                    g.Box(x+2.68f*s,3.41f,j*7.74f,.71f,.34f,.72f,White);
                    if(j!=2){
                        g.Box(x+2.23f*s,.99f,j*7.74f+3.7f,.87f,.4f,3.54f,Navy);
                        g.Box(x+2.18f*s,1.25f,j*7.74f+3.7f,.96f,.19f,3.59f,trim);
                    }
                }
                // Platform edge lights and a route-color information panel.
                // Passenger meshes come from the actual boarding manifest.
                for(int j=-5;j<=5;j++)
                    g.Box(x+.19f*s,.86f,j*3.17f,.14f,.037f,.34f,Light);
                g.Box(x+2.7f*s,2.47f,3.88f,.2f,.92f,4.55f,Navy);
                g.Box(x+2.58f*s,2.58f,3.88f,.05f,.094f,4.18f,trim);
                for(int j=-2;j<=2;j++)
                    g.Box(x+2.54f*s,2.58f,3.88f+j*.86f,.04f,.213f,.213f,White);
            }
        }

        public static void Badge(Geo g,Color32 tint)
        {
            void Disc(float r,float z,Color32 c){
                Vector3 center=new Vector3(0,0,z),last=center+Vector3.up*r;
                for(int j=1;j<=24;j++){
                    var a=j*(PI/12);
                    var p=center+new Vector3(Sin(a)*r,Cos(a)*r,0);
                    g.Tri(center,last,p,c);
                    last=p;
                }
            }
            Disc(1,0,C(0x102435,255));
            Disc(.91f,-.018f,White);
            Disc(.79f,-.039f,tint);
            Letter(g,Vector3.back*.11f,.405f,C(0x11273c,255));
        }
    }
}
