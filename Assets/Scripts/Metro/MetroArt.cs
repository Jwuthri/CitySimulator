using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    static class MetroArt
    {
        static readonly Color32 Navy=C(0x112d41), Iron=C(0x354e61), Frost=C(0xeaf4f0), Silver=C(0x91abb2);
        static readonly Color32 Tile=C(0xc9c8b9),Glass=C(0x2d5a76),White=C(0xe9ffff,242);
        static readonly Color32 Safety=C(0xffca52,147),Light=C(0xffeda6,235);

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

        public static void Entrance(Geo g,Color32 color,bool corner,Color32 secondary,string symbol=null)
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
                var face=new Vector3(0,4.21f,-.47f+s*.219f);
                if(symbol==null)Letter(g,face,.525f,White);
                else MetroDisplay.Text(g,face,Vector3.left*s,.17f,symbol,White);
            }
            if(secondary.a>0){
                secondary.a=61;
                g.Box(0,3.25f,-.47f,1.93f,.19f,.26f,secondary);
            }
        }

        // A through passage with separate window bays. There is no fixed
        // wall behind the moving door leaves. Both fleets use the same
        // openings as ShuttleClock and SlidingDoors.
        internal static void Saloon(Geo g,Color32 trim,bool local,bool windows=false)
        {
            float x=local?1.447f:1.378f,z=local?2.78f:3.06f,end=local?5.12f:4.85f;
            float gap=local?.732f:.691f,top=local?2.987f:2.6f;
            var ceiling=C(0xd4c6aa,166);
            var seat=C(0x296673,61);
            if(!windows){
                g.Box(0,.707f,0,x*2,.177f,2*end,C(0x676765,76));
                g.Box(0,top+.047f,0,x*2,.097f,2*end,ceiling);
                g.Box(0,top-.02f,0,.27f,.056f,1.96f*end,Light);
            }
            for(int sign=-1;sign<=1;sign+=2){
                float side=x*sign;
                void Bay(float a,float b,int panes){
                    float mid=(a+b)*.5f;
                    if(windows){
                        float dx=side+sign*.037f;
                        var u=new Vector3(dx,1.58f,a);
                        var v=new Vector3(dx,1.58f,b);
                        var h=Vector3.up*(top-1.71f);
                        g.Quad(u,u+h,v+h,v,C(0x396883,75));
                        return;
                    }
                    g.Box(side,1.17f,mid,.079f,.82f,b-a,Frost);
                    g.Box(side+sign*.048f,1.26f,mid,.039f,.55f,b-a,trim);
                    g.Box(side,top-.048f,mid,.085f,.16f,b-a,Frost);
                    for(int k=0;k<=panes;k++)g.Box(side,(top+1.54f)*.5f,Lerp(a,b,k/(float)panes),.096f,top-1.49f,.089f,Navy);
                    g.Box(side,1.578f,mid,.083f,.089f,b-a,Navy);
                    if(panes>1){
                        g.Box(side*.79f,1.19f,mid,.456f,.15f,b-a-.19f,seat);
                        g.Box(side*.926f,1.42f,mid,.094f,.424f,b-a-.19f,seat);
                        for(int e=-1;e<=1;e+=2)g.Box(side*.61f,(top+.8f)*.5f,mid+e*((b-a)*.5f-.13f),.049f,top-.79f,.049f,C(0xffbe4d,81));
                    }
                }
                Bay(-end,-z-gap,1);
                Bay(-z+gap,z-gap,3);
                Bay(z+gap,end,1);
                if(windows)continue;
                for(int d=-1;d<=1;d+=2){
                    g.Box(side,top-.03f,d*z,.134f,.13f,2*gap,Light);
                    g.Box(side,.755f,d*z,.216f,.099f,2*gap,Safety);
                }
            }
        }

        public static void Car(Geo g,Color32 trim,bool cab)
        {
            trim.a=0;
            // Local +Z faces the lead cab. Wheelsets sit on separate bogies.
            g.Box(0,.52f,0,2.54f,.64f,10.33f,Navy);
            Saloon(g,trim,true);
            g.CappedBox(2.995f,0,2.92f,.406f,10.32f,.17f,.218f,Silver);
            g.CappedBox(3.38f,0,2.44f,.071f,10.11f,.22f,.056f,Frost);
            g.Box(0,1.89f,-5.19f,2.76f,2.27f,.27f,Iron);
            for(int i=0;i<3;i++)g.Box(0,2.19f,-5.19f-i*.18f,2.5f,2.26f,.061f,Navy);
            if(cab){
                g.Box(0,1.75f,5.06f,2.78f,2.26f,.57f,trim);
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
                g.Box(0,.32f,s*3.45f,2.75f,.51f,1.6f,Iron);
                g.Box(s*1.41f,3.06f,0,.13f,.20f,10.24f,trim);
                g.CappedBox(3.42f,s*2.65f,1.78f,.19f,2.57f,.18f,.115f,Silver);
                for(int i=-2;i<=2;i++)g.Box(0,3.63f,s*2.65f+i*.38f,1.44f,.06f,.18f,Iron);
            }
            g.Box(0,3.45f,0,2.47f,.14f,1.39f,trim);
        }

        public static void Badge(Geo g,Color32 tint,string symbol=null)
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
            if(symbol==null)Letter(g,Vector3.back*.11f,.405f,C(0x11273c,255));
            else MetroDisplay.Text(g,Vector3.back*.11f,Vector3.right,.155f,symbol,White);
        }
    }
}
