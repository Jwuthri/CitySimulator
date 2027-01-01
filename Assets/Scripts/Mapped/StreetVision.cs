using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Photo measurements and classifications are baked offline. The city
    // index can page in a measured wall, never inference or network requests.
    internal static partial class StreetVision
    {
        [System.Serializable]
        internal sealed class Site {
            public int seed;
            public float width;
            [System.NonSerialized] internal bool city;
            public int vertices,edge,upper_floors,bays,long_balcony_floor,door_bay;
            public float startX,startZ,eave,ground;
            public bool arched_ground,top_balcony;
            public string key,address,wall,masonry,roof,dormers,shutters,frames,window_shape,
                railings,ornament,groundUse,shop_trim,awning,door_color,occlusion;
            public string[] places;
            public float[] centres;
            public Floor[] rows;
            public Opening[] openings;
            public string cornice,joints;
            public bool pilasters;
            public int[] tint;
            public string skin;
            public int panels,bands;
            public int[] film;
            public int surface; // One-based material pair in the optional street trial.
            internal float Top=>eave+4.75f;
        }
        internal readonly struct View {
            internal readonly string key;
            internal readonly Vector3 eye,aim;
            internal readonly float fov;
            internal View(string key,Vector3 eye,Vector3 aim,float fov){
                this.key=key;this.eye=eye;this.aim=aim;this.fov=fov;
            }
        }
        internal static Site Lookup(MapFeature f){
            if(f==null||!sites.TryGetValue(f.seed,out var m)||f.points.Length!=m.vertices)return null;
            Vector3 a=f.points[0];
            return Abs(a.x-m.startX)<.01f&&Abs(a.z-m.startZ)<.01f?m:null;
        }
        // Keep synthetic boulevard furniture off narrow surveyed lanes.
        internal static bool Narrow(Vector3 p){
            var d=new Vector2(p.x,p.z)-midpoint;
            return Abs(Vector2.Dot(d,axis))<halfLength&&Abs(d.x*axis.y-d.y*axis.x)<6.5f;
        }
        static Color32 Pigment(string s)=>C(s switch{
            "white plaster" or "white"=>0xf3eee4,"cream render" or "cream"=>0xe2d1b7,
            "pale limestone"=>0xe5d8c1,"sandstone"=>0xcdb08d,"pink render"=>0xdebba8,
            "red brick"=>0xaf654c,"brown brick"=>0x966954,"gray stone"=>0xb0aaa1,
            "black"=>0x1e2022,"charcoal"=>0x363b40,"blue"=>0x233b59,"green"=>0x29483e,
            "red"=>0x8a3034,"brown"=>0x5a392a,"gold"=>0xbc9559,"gray"=>0x828282,
            "terracotta"=>0xa9563c,"slate"=>0x3e4853,"zinc"=>0x7c858e,
            "flat"=>0x878179,_=>0x535d68});
        internal static void Draw(Geo g,MapFeature f,Site m,int lod){
            var p=f.points;
            float h=m.eave,rise=m.roof=="flat"?.22f:m.roof=="mansard"?3.66f:2.82f;
            var roof=Pigment(m.roof);var stone=Pigment(m.wall);
            var ridge=new Vector3[p.Length];
            int end=f.rings.Length>1?f.rings[1]:p.Length;
            for(int ring=0;ring<Max(1,f.rings.Length);ring++){
                int lo=ring==0?0:f.rings[ring],hi=ring+1<f.rings.Length?f.rings[ring+1]:p.Length;
                for(int j=lo;j<hi;j++){
                    int prev=j==lo?hi-1:j-1,next=j+1==hi?lo:j+1;
                    Vector3 a=(p[j]-p[prev]).normalized,b=(p[next]-p[j]).normalized;
                    var inset=Vector3.Cross(Vector3.up,a+b)*(1.26f/Max(.25f,1+Vector3.Dot(a,b)));
                    ridge[j]=p[j]+Vector3.up*(h+rise)+(m.roof=="flat"?Vector3.zero:Vector3.ClampMagnitude(inset,1.8f));
                }
                for(int j=lo;j<hi;j++){
                    int k=j+1==hi?lo:j+1;
                    var a=p[k];var b=p[j];var u=a+Vector3.up*h;var v=b+Vector3.up*h;
                    g.Quad(a,u,v,b,stone);
                    g.Quad(u,ridge[k],ridge[j],v,roof);
                }
            }
            for(int j=0;j<f.triangles.Length;j+=3){
                var a=ridge[f.triangles[j]];var b=ridge[f.triangles[j+1]];var c=ridge[f.triangles[j+2]];
                if(Vector3.Cross(b-a,c-a).y>0)g.Tri(a,b,c,roof);else g.Tri(a,c,b,roof);
            }
            if(lod<2)new Wall(g,m,p[(m.edge+1)%end],p[m.edge],lod==0,f.seed).Build();
        }
        sealed partial class Wall {
            readonly Geo g;
            readonly Site s;
            readonly Vector3 origin,right,front;
            readonly float length,yaw,bay,pitch;
            readonly int seed;
            readonly bool fine;
            readonly Color32 stone,frame,trim;
            static readonly Color32 iron=C(0x23282b),cream=C(0xede6d8),shadow=C(0x807469),
                gold=C(0xb69664),glass=C(0x384655),dark=C(0x192329);
            internal Wall(Geo g,Site s,Vector3 a,Vector3 b,bool fine,int seed){
                this.g=g;this.s=s;this.fine=fine;this.seed=seed;
                origin=a;right=(b-a).normalized;front=Vector3.Cross(Vector3.up,right);
                length=(b-a).magnitude;yaw=Atan2(-right.z,right.x)*Rad2Deg;
                bay=length/s.bays;pitch=(s.eave-s.ground-.25f)/Max(1,s.upper_floors);
                stone=Pigment(s.wall);trim=Pigment(s.shop_trim);frame=Pigment(s.frames);
            }
            Vector3 P(float x,float y,float d)=>origin+right*x+Vector3.up*y+front*d;
            void Panel(float x,float y,float w,float h,float d,Color32 c){
                float a=x-w/2,b=x+w/2;
                g.Quad(P(a,y,d),P(a,y+h,d),P(b,y+h,d),P(b,y,d),c);
            }
            void Box(float x,float y,float w,float h,float d,float thickness,Color32 c)=>
                g.Box(P(x,y+h*.5f,d),new Vector3(w,h,thickness),c,yaw);
            void Band(float y,float h,float depth,Color32 col)=>Box(length/2,y,length+.024f,h,depth/2,depth,col);
            void Arch(float x,float y,float radius,float rise,float d,Color32 c){
                for(int j=0;j<16;j++){
                    float a=j*PI/16,b=(j+1)*PI/16;
                    Vector3 A(float t,float extra)=>P(x+(radius+extra)*Cos(t),y+(rise+extra)*Sin(t),d);
                    g.Tri(P(x,y,d-.01f),A(b,0),A(a,0),glass);
                    g.Quad(A(b,0),A(b,.105f),A(a,.105f),A(a,0),c);
                    if(j%4==0&&j>0)g.Beam(P(x,y,d+.02f),A(a,0),.035f,c);
                }
            }
            void Balustrade(float centre,float y,float width,float d){
                Panel(centre,y,width,.065f,d,iron);Box(centre,y+.82f,width,.063f,d,.085f,iron);
                if(!fine)return;
                Panel(centre,y+.68f,width,.028f,d,iron);
                int bars=Max(3,RoundToInt(width/.131f));
                for(int j=0;j<=bars;j++){
                    float x=centre-width*.5f+width*j/bars;
                    Panel(x,y,.028f,.83f,d,iron);
                    if(j%2==1&&s.ornament=="ornate"){
                        for(int n=0;n<8;n++){
                            float a=n*PI/4,b=a+PI/4;
                            Vector3 A(float t,float e)=>P(x+(.106f+e)*Cos(t),y+.37f+(.24f+e)*Sin(t),d+.018f);
                            g.Quad(A(b,0),A(b,.023f),A(a,.023f),A(a,0),iron);
                        }
                    }
                }
            }
            void Window(int i,int floor,float x,float y,float w,float h,bool full){
                var pane=((seed%17+i*3+floor*7)%5) switch{0=>C(0x66747f),1=>C(0x3d484a,119),
                    2=>C(0x475b69),3=>C(0x293134,105),_=>glass};
                Panel(x,y-.06f,w+.18f,h+.15f,.062f,shadow);
                Panel(x,y,w,h,.08f,pane);
                Panel(x,y,.066f,h,.13f,frame);Panel(x,y+h*.72f,w,.055f,.131f,frame);
                if(!fine)return;
                bool shut=s.shutters!="none";
                for(int j=-1;j<=1;j+=2){
                    Box(x+j*(w/2+.075f),y-.04f,.105f,h+.13f,.084f,.125f,cream);
                    Panel(x+j*(w/2-.036f),y,.065f,h,.135f,frame);
                    if(shut){
                        float sw=Min(.44f*w,(bay-w)*.35f);
                        float sx=x+j*(w*.5f+.11f+sw*.5f);
                        Box(sx,y,sw,h,.102f,.084f,Pigment(s.shutters));
                        for(int k=1;k<14;k++)Panel(sx,y+h*k/14,sw,.016f,.15f,shadow);
                    }else if((seed+i+floor)%4==1){
                        Panel(x+j*w*.39f,y,w*.15f,h,.09f,C(0xa99d8c));
                    }
                }
                for(int j=1;j<=3;j++)Panel(x,y+h*.18f*j,w,.025f,.125f,frame);
                Box(x,y-.10f,w+.38f,.105f,.14f,.28f,cream);
                if(s.ornament!="minimal")Box(x,y+h+.06f,w+.33f,.113f,.13f,.26f,cream);
                if(s.ornament=="ornate"){
                    Box(x,y+h+.17f,w+.48f,.061f,.17f,.32f,stone);
                    Box(x,y+h-.065f,.26f,.24f,.19f,.22f,cream);
                }
                if(!full&&s.railings is "individual" or "both")Balustrade(x,y-.015f,w+.23f,.30f);
            }
            void Ground(int i,float x){
                bool door=i+1==s.door_bay;
                bool retail=s.groundUse is "shops" or "cafe" or "hotel" or "gallery";
                float w=bay*(retail?.925f:door?.74f:.56f),top=s.ground-.59f;
                float arc=s.arched_ground?Min(w*.45f,.83f):0;
                float baseY=door?.09f:retail?.29f:.76f;
                var outline=door?Pigment(s.door_color):retail?trim:cream;
                float sill=top-arc;
                Box(x,baseY,w,sill-baseY,.09f,.16f,outline);
                Panel(x,baseY+.08f,w*.91f,sill-baseY-.19f,.176f,door?outline:glass);
                if(arc>0)Arch(x,sill,w/2,arc,.189f,outline);
                if(!fine)return;
                if(door){
                    for(int j=-1;j<=1;j+=2){
                        float cx=x+j*.23f*w;
                        Panel(cx,.21f,w*.398f,sill-.46f,.19f,dark);
                        Panel(cx,.27f,w*.35f,sill-.61f,.20f,outline);
                        Panel(cx,sill*.51f,w*.29f,sill*.37f,.219f,glass);
                        Box(x+j*.082f,1.14f,.044f,.31f,.247f,.075f,gold);
                    }
                    Box(x,.065f,w+.18f,.1f,.22f,.47f,stone);
                }else{
                    Panel(x,baseY,.083f,sill-baseY,.20f,outline);
                    Panel(x,sill*.77f,w,.073f,.21f,outline);
                    if(retail){
                        Panel(x,.31f,w*.88f,.36f,.19f,trim);
                        for(int j=-1;j<=1;j+=2){
                            float cx=x+j*w*.225f;
                            Panel(cx,.67f,w*.38f,sill*.51f,.183f,C(0x283237));
                            Panel(cx,.79f,w*.24f,sill*.38f,.186f,s.groundUse=="gallery"?C(0xc9bda6):C(0x968369,112));
                            Panel(cx,.88f,w*.19f,sill*.30f,.188f,C(0x524743,122));
                        }
                    }else for(int j=1;j<=2;j++)Panel(x,baseY+(sill-baseY)*.24f*j,w,.034f,.213f,outline);
                }
                if(retail){
                    Box(x,top,w,.46f,.16f,.27f,trim);
                    if(i<s.places.Length){
                        string label=BuildingNames.Sign(s.places[i],22);
                        if(!string.IsNullOrEmpty(label))MappedArt.Letters(g,label,P(x-w*.425f,top+.115f,.30f),right,front,w*.85f,.24f,s.shop_trim is "cream" or "white"?iron:cream);
                    }
                }
                if(!door&&s.awning!="none"){
                    var canvas=Pigment(s.awning);
                    float a=x-w/2,b=x+w/2;
                    var p=P(a,top,.31f);var q=P(b,top,.31f);
                    var r=P(b,top-.48f,1.32f);var t=P(a,top-.48f,1.32f);
                    g.Quad(p,q,r,t,canvas);g.Quad(t,r,q,p,canvas);
                    Panel(x,top-.66f,w,.185f,1.32f,canvas);
                    g.Beam(P(a,top-.83f,.14f),t,.04f,iron);
                    g.Beam(P(b,top-.83f,.14f),r,.04f,iron);
                }
            }
            internal void Build(){
                if(s.rows!=null&&(s.city||s.rows.Length>0)){BuildRelief();return;}
                float h=s.eave;
                Band(.015f,.25f,.12f,shadow);
                Band(s.ground-.06f,.14f,.28f,cream);
                Band(h-.32f,.19f,.29f,stone);Band(h-.12f,.16f,.41f,cream);
                if(fine){
                    float hMax=s.masonry=="smooth"?s.ground-.2f:h-.42f;
                    for(float y=.39f;y<hMax;y+=s.masonry=="brick"?.14f:.42f)
                        Panel(length*.5f,y,length,.014f,.026f,shadow);
                    if(s.ornament=="ornate")
                        for(float x=.28f;x<length;x+=.47f)Box(x,h-.45f,.16f,.18f,.2f,.25f,cream);
                    Box(.107f,.085f,.085f,h-.31f,.21f,.095f,C(0x707273));
                }
                for(int j=1;j<=s.upper_floors;j++){
                    bool full=s.long_balcony_floor==j||s.top_balcony&&j==s.upper_floors;
                    float y=s.ground+(j-1)*pitch+.27f;
                    if(full){
                        Band(y-.17f,.135f,.85f,cream);Balustrade(length/2,y-.02f,length,.78f);
                    }else if(s.ornament!="minimal")Band(y-.25f,.07f,.14f,stone);
                    float w=Min(1.94f,bay*(s.window_shape=="wide"?.68f:s.window_shape=="tall"?.455f:.52f));
                    float t=pitch-(s.window_shape=="tall"?.61f:s.window_shape=="wide"?1.12f:.88f);
                    for(int i=0;i<s.bays;i++)
                        Window(i,j,length*s.centres[i],y,w,t,full);
                }
                for(int i=0;i<s.bays;i++){
                    float x=s.centres[i]*length;
                    Ground(i,x);
                    RoofBay(i,x,h);
                }
            }
            void RoofBay(int i,float x,float h){
                if(s.dormers!="none"&&s.roof!="flat"){
                    float w=Min(1.29f,bay*.56f);
                    Box(x,h+.04f,w+.32f,1.71f,-.47f,1.17f,stone);
                    Panel(x,h+.17f,w,1.42f,.14f,glass);
                    Panel(x,h+.17f,.07f,1.42f,.16f,cream);
                    Panel(x,h+1.1f,w,.065f,.16f,cream);
                    if(s.dormers=="arched")Arch(x,h+1.59f,w*.5f,.38f,.17f,cream);
                    else Box(x,h+1.75f,w+.51f,.12f,-.38f,1.22f,Pigment(s.roof));
                }
                if(fine&&s.roof!="flat"&&i%5==1){
                    Box(x,h+2.15f,1.06f,1.99f,-1.66f,.67f,stone);
                    Box(x,h+4.08f,1.24f,.13f,-1.66f,.83f,shadow);
                    for(int j=-1;j<=1;j++)g.Cylinder(P(x+.31f*j,h+4.2f,-1.66f),.11f,.36f,C(0x905842),8);
                }
            }
        }
    }
}
