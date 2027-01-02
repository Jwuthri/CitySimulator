using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    internal static class BusArt
    {
        internal const float FrontDoor=3.13f,RearDoor=-1.36f;
        internal static Vector3 Exit(RidePose pose)=>pose.door+pose.forward*(RearDoor-FrontDoor);
        static readonly Color32 Steel=C(0x3b535c), Glass=C(0x172733,3), Dark=C(0x17212a),
            White=C(0xd4d8d8,2), Silver=C(0xbecbd2), Board=C(0x10171a),
            Light=C(0xbecacb,237), Amber=C(0xffbf47,221), Ruby=C(0xf84e3c,126);
        static readonly byte[] Segments = { 6,91,79,102,109,125,7,127 };

        // Seven-segment line numbers remain legible when looking down a street.
        static void Number(Geo g,int index,Vector3 center,float width,bool side)
        {
            Digit(g,Segments[index],center,width,side);
        }

        static readonly byte[] clockBits={63,6,91,79,102,109,125,7,127,111};
        internal static void Countdown(Geo g,int minutes){
            // Display the departure for the line shown on the pole. A pair
            // of dashes means service has ended, zero means doors are open.
            g.Box(-1.202f,2.19f,0,.091f,.48f,1.34f,Board);
            var ink=minutes==0?Geo.C(0x54fbb6,190):Amber;
            var hub=new Vector3(-1.261f,2.19f,.413f);
            var prior=hub+Vector3.up*.147f;
            for(int i=1;i<=12;i++){
                float angle=i*(Mathf.PI/6);
                var next=hub+new Vector3(0,Mathf.Cos(angle),Mathf.Sin(angle))*.147f;
                g.Beam(prior,next,.024f,ink);prior=next;
            }
            g.Beam(hub,hub+Vector3.up*.101f,.028f,ink);
            g.Beam(hub,hub+new Vector3(0,-.047f,-.065f),.028f,ink);
            for(int k=0;k<2;k++){
                int bits=minutes<0?64:clockBits[k==0?minutes/10:minutes%10];
                Digit(g,bits,new Vector3(-1.26f,2.19f,.077f-.379f*k),.156f,true);
            }
        }

        static void Digit(Geo g,int bits,Vector3 center,float width,bool side){
            if(bits==0)return;
            for(int j=0;j<7;j++)
            {
                if((bits&(1<<j))==0) continue;
                bool horizontal=j==0 || j==3 || j==6;
                float x=horizontal ? 0 : (j==1 || j==2 ? .5f : -.5f);
                float y=j==0?1:j==3?-1:j==6?0:(j==1 || j==5 ? .5f:-.5f);
                float span=(horizontal ? .94f:.24f)*width;
                var offset=side ? new Vector3(0,y,center.x<0?-x:x) : new Vector3(center.z>0 ? -x : x,y,0);
                g.Box(center+offset*width,
                      new Vector3(side ? .039f:span,width*(horizontal ? .24f:.84f),side ? span:.039f),Amber);
            }
        }

        static void Wheel(Geo g,float x,float z,int side)
        {
            const int faces=16;
            Vector3 center=new Vector3(x,.427f,z);
            Vector3 depth=Vector3.right*(side*.27f);
            Vector3 last=Vector3.up*.425f;
            for(int j=1;j<=faces;j++)
            {
                float t=j*2*Mathf.PI/faces;
                Vector3 p=new Vector3(0,Mathf.Cos(t)*.425f,side*Mathf.Sin(t)*.425f);
                g.Quad(center+last,center+p,center+p+depth,center+last+depth,Dark);
                var rim=center+depth;
                g.Quad(rim+last*.55f,rim+last,rim+p,rim+p*.55f,Dark);
                g.Quad(rim+last*.55f,rim+p*.55f,rim+p*.43f,rim+last*.43f,Silver);
                var hub=rim+depth*.09f;
                g.Quad(rim+last*.43f,rim+p*.43f,hub+p*.25f,hub+last*.25f,Steel);
                g.Tri(hub,hub+last*.25f,hub+p*.25f,Silver);
                last=p;
            }
        }

        // Record wheel ranges before the mesh is uploaded. TEXCOORD3 marks the
        // coach and its four wheel groups for both colour and depth passes.
        internal static Mesh CoachMesh(Geo g,int index,int side=1,string display=null,Color32? lineColour=null){
            var ranges=new int[8];
            Coach(g,index,side,display,lineColour,ranges);
            var mesh=g.Bake();
            var tags=new Vector2[mesh.vertexCount];
            for(int i=0;i<tags.Length;i++)tags[i].x=-42;
            for(int j=0;j<4;j++)
                for(int i=ranges[2*j];i<ranges[2*j+1];i++)tags[i].y=(j&1)==0?-1:1;
            mesh.SetUVs(3,tags);
            return mesh;
        }
        public static void Coach(Geo g,int index,int side=1,string display=null,Color32? lineColour=null,int[] ranges=null)
        {
            var route=lineColour??BusNetwork.Color(index);
            bool doubleDeck=Bay.World==8 || Bay.World==4;
            bool ny=Bay.World==7;
            var paint=doubleDeck?C(0xa42321):ny?C(0xd5d8d7):Color32.Lerp(route,Steel,.35f);
            paint.a=2;
            var stripe=ny?C(0x183e65):doubleDeck?route:White;
            g.Box(0,.39f,0,2.18f,.37f,8.06f,Dark);
            g.CappedBox(.325f,0,2.42f,.81f,8.41f,.179f,.064f,paint);
            g.Box(0,1.07f,0,2.44f,.21f,8.44f,stripe);
            g.Box(0,1.81f,0,2.39f,1.28f,8.35f,Glass);
            g.Box(0,1.674f,4.193f,.045f,1.045f,.018f,Dark);
            g.Box(0,2.51f,0,2.43f,.14f,8.43f,White);
            g.CappedBox(2.575f,0,2.45f,.261f,8.44f,.15f,.089f,paint);
            g.CappedBox(2.826f,0,2.25f,.104f,8.18f,.21f,.081f,White);
            if(doubleDeck){
                g.Box(0,2.86f,0,2.46f,.26f,8.44f,paint);
                g.Box(0,3.47f,0,2.38f,1.06f,8.29f,Glass);
                for(int j=-4;j<=4;j++)g.Box(0,3.48f,j*1.014f,2.41f,1.09f,.13f,paint);
                g.Box(0,4.1f,0,2.47f,.26f,8.43f,paint);
                g.Box(0,4.25f,-.74f,1.53f,.09f,1.26f,Silver);
            }
            else{
                g.CappedBox(2.9f,-.66f,1.84f,.31f,4.48f,.27f,.139f,Silver);
                g.CappedBox(3.19f,-.66f,1.51f,.028f,4.14f,.123f,.013f,White);
                g.Box(0,2.94f,2.72f,1.27f,.1f,1.22f,Glass);
                // Twin condenser fans above the saloon, inside the equipment pod.
                for(int j=-1;j<=1;j+=2){
                    var center=new Vector3(0,3.218f,-.19f+j*.69f);
                    g.Cylinder(center,.548f,.062f,Steel,12);
                    g.Cylinder(center+Vector3.up*.061f,.474f,.019f,Dark,12);
                    for(int b=0;b<5;b++)g.Box(center+Vector3.up*.086f,new Vector3(.932f,.016f,.03f),Silver,b*36);
                    g.Cylinder(center+Vector3.up*.09f,.118f,.041f,Silver,8);
                }
                for(int j=-2;j<=2;j++)
                    g.Box(0,3.226f,-2.06f+j*.172f,1.28f,.024f,.098f,Steel);
            }
            // Tinted windscreen, twin wipers and a recessed destination board.
            var sky=C(0x50616a,3);
            var sill=C(0x101d25,3);
            var lintel=C(0x4a626e,3);
            var baseLeft=new Vector3(-1.062f,1.164f,4.181f);
            var baseRight=new Vector3(1.062f,1.164f,4.181f);
            g.Quad(baseLeft,baseRight,baseRight+Vector3.up,baseLeft+Vector3.up,sill,sill,sky,sky);
            for(int j=-3;j<=3;j++)
                g.Box(0,1.81f,j*1.105f,2.42f,1.28f,.105f,Dark);
            for(int j=-1;j<=1;j+=2)
            {
                float x=j*1.199f;
                var a=new Vector3(x,1.175f,-3.96f*j);
                var b=a+Vector3.up*1.26f;
                var span=Vector3.forward*(7.92f*j);
                g.Quad(a,b,b+span,a+span,sill,lintel,lintel,sill);
                g.Box(x,2.192f,0,.026f,.037f,7.91f,Steel);
                g.Box(x,.476f,0,.049f,.081f,4.31f,Steel);
                g.Beam(new Vector3(j*.5f-.387f,1.254f,4.209f),
                       new Vector3(j*.5f+.36f,1.373f,4.203f),.036f,Dark);
                g.Box(j*.85f,.73f,4.209f,.581f,.295f,.059f,Dark);
                for(int k=-1;k<=1;k+=2){
                    int slot=(j+1)*2+k+1;
                    if(ranges!=null)ranges[slot]=g.Count;
                    Wheel(g,.99f*j,2.62f*k,j);
                    if(ranges!=null)ranges[slot+1]=g.Count;
                }
                g.Box(j*.85f,.727f,4.245f,.43f,.112f,.028f,Light);
                g.Box(j*.85f,.727f,4.261f,.032f,.116f,.012f,Steel);
                g.Box(j*.75f,.578f,4.223f,.296f,.046f,.032f,Dark);
                g.Box(j*1.092f,.727f,4.245f,.052f,.175f,.029f,Amber);
                g.Box(j*1.01f,.72f,-4.217f,.21f,.49f,.066f,Ruby);
                g.Box(j*1.128f,1.75f,4.07f,.132f,1.44f,.25f,paint);
                g.Box(j*1.128f,1.75f,-4.07f,.132f,1.44f,.25f,paint);
                g.Box(j*1.31f,2.37f,3.96f,.31f,.095f,.14f,Steel);
                g.Box(j*1.43f,2.21f,3.96f,.111f,.39f,.14f,Dark);
                // Recess for the separate sliding door panels.
                float door=j>0 ? FrontDoor:RearDoor;
                g.Box(side*1.218f,1.44f,door,.058f,2.12f,1.16f,Dark);
                // The moving glazed doors reveal illuminated low-floor entries.
                for(int edge=-1;edge<=1;edge+=2){
                    float line=door+edge*.484f;
                    g.Box(side*1.245f,1.42f,line,.029f,1.92f,.043f,Amber);
                    g.Box(side*1.238f,1.438f,door+edge*.582f,.036f,2.11f,.046f,Steel);
                }
                g.Box(side*1.249f,2.393f,door,.027f,.047f,.911f,Light);
                g.Box(side*1.245f,.421f,door,.042f,.101f,1.12f,Amber);
                g.Box(side*1.246f,.554f,door,.025f,.078f,.926f,Silver);
                // Wing mirror and marker lamps.
                g.Box(j*1.43f,2.21f,3.881f,.094f,.342f,.02f,sky);
                g.Box(j*1.038f,2.736f,4.205f,.106f,.051f,.081f,Amber);
                g.Box(j*1.034f,2.726f,-4.204f,.124f,.053f,.081f,Ruby);
                g.Box(j*.988f,.785f,-4.258f,.126f,.072f,.017f,Amber);
                g.Box(j*.988f,.587f,-4.258f,.126f,.062f,.017f,Light);
                // A swept side stripe and an upper highlight under the glazing.
                var a0=new Vector3(j*1.219f,.658f,-.56f*j);
                var a1=a0+Vector3.up*.174f;
                var band=Vector3.forward*(1.998f*j)+Vector3.up*(.186f*j);
                if(ny){
                    var belt=new Vector3(j*1.224f,.712f,-4.12f*j);
                    var edge=Vector3.forward*(8.24f*j);
                    g.Quad(belt,belt+Vector3.up*.32f,belt+Vector3.up*.32f+edge,belt+edge,stripe);
                    var line=belt-Vector3.up*.064f;
                    g.Quad(line,line+Vector3.up*.043f,line+Vector3.up*.043f+edge,line+edge,C(0x497f9a));
                }else g.Quad(a0,a1,a1+band,a0+band,White);
                g.Box(j*1.216f,2.393f,0,.025f,.055f,7.72f,Silver);
                if(doubleDeck){
                    var a2=new Vector3(j*1.196f,2.98f,-3.96f*j);
                    var upperSky=C(0x89b4c4,64);
                    g.Quad(a2,a2+Vector3.up,a2+Vector3.up+span,a2+span,sill,upperSky,upperSky,sill);
                }
            }
            // Rear ventilation slats and the curb-side destination display.
            g.Box(0,.882f,-4.222f,1.417f,.288f,.052f,Steel);
            for(int j=-1;j<=1;j++)g.Box(0,.882f+j*.077f,-4.254f,1.317f,.032f,.021f,Dark);
            g.Box(-.435f,.527f,-4.235f,.428f,.131f,.039f,Amber);
            g.Box(side*1.216f,1.89f,1.34f,.047f,.52f,.857f,Board);
            if(display==null)Number(g,index,new Vector3(side*1.249f,1.89f,1.34f),.176f,true);
            else RouteDisplay(g,display,new Vector3(side*1.249f,1.89f,1.34f),Vector3.forward*side,.8f);
            g.Box(0,.46f,4.215f,2.27f,.16f,.09f,Dark);
            for(int j=0;j<4;j++){
                var p=new Vector3(-.529f,.89f+j*.045f,4.234f);
                var dx=Vector3.right*1.058f;var dy=Vector3.up*.023f;
                g.Quad(p,p+dx,p+dx+dy,p+dy,Dark);
            }
            g.Box(0,.68f,-4.219f,1.35f,.28f,.069f,Steel);
            g.Box(0,.74f,4.214f,.46f,.15f,.06f,Dark);
            g.Box(0,.74f,4.248f,.411f,.115f,.018f,ny?C(0xd5aa53):White);
            g.Box(0,.74f,4.259f,.283f,.036f,.008f,Steel);
            g.Box(0,1.103f,4.236f,2.26f,.046f,.044f,Silver);
            g.Box(0,2.35f,4.19f,1.92f,.52f,.092f,Board);
            if(display==null)Number(g,index,new Vector3(-.69f,2.35f,4.236f),.176f,false);
            else RouteDisplay(g,display,new Vector3(0,2.35f,4.242f),Vector3.left,1.81f);
            // Local +Z faces the viewer, so lettering advances toward -X.
            string word=display!=null?"":ny?"LOCAL":"CITY";
            for(int i=0;i<word.Length;i++){
                int glyph=Lot.SignGlyph(word[i]);
                for(int p=0;p<15;p++){
                    if((glyph & (1<<(14-p)))==0)continue;
                    var corner=new Vector3(.81f-(4*i+p%3)*(ny?.065f:.074f),2.514f-(p/3)*.068f,4.242f);
                    var dx=Vector3.left*(ny?.055f:.065f);
                    var dy=Vector3.down*.06f;
                    g.Quad(corner,corner+dx,corner+dx+dy,corner+dy,Amber);
                }
            }
            g.Box(.69f,2.19f,-4.19f,.58f,.61f,.09f,Board);
            if(display==null)Number(g,index,new Vector3(.69f,2.19f,-4.24f),.18f,false);
            else RouteDisplay(g,display,new Vector3(.69f,2.19f,-4.245f),Vector3.right,.55f);
        }

        static void RouteDisplay(Geo g,string code,Vector3 center,Vector3 axis,float width){
            int n=Mathf.Min(code.Length,6);
            float step=Mathf.Min(.076f,width/Mathf.Max(1,4*n-1));
            for(int i=0;i<n;i++){
                char c=char.ToUpperInvariant(code[i]);
                int bits=c switch{
                    '0'=>0x7b6f,'1'=>0x2c97,'2'=>0x73e7,'3'=>0x73cf,'4'=>0x5bc9,
                    '5'=>0x79cf,'6'=>0x79ef,'7'=>0x7249,'8'=>0x7bef,'9'=>0x7bcf,
                    _=>Lot.SignGlyph(c)
                };
                for(int p=0;p<15;p++)if((bits&(1<<(14-p)))!=0){
                    var a=center+step*(axis*(4*i+p%3-2*n+1)+Vector3.up*(2.5f-p/3));
                    var x=axis*(step*.88f);var y=Vector3.down*(step*.88f);
                    g.Quad(a,a+x,a+x+y,a+y,Amber);
                }
            }
        }

        // Project each half-row onto a clear pane of the opaque coach. The
        // curb-side gaps accommodate both sliding doors and the route board.
        static readonly float[] StreetRows={3.04f,2.56f,2.09f,1.62f,1.14f,.67f,.19f,-.28f,-.76f,-1.23f,-1.71f,-2.18f,-2.66f,-3.13f,-3.613f};
        static readonly float[] CurbRows={2.40f,2.17f,1.94f,.98f,.753f,.489f,.222f,-.204f,-.397f,-.584f,-2.434f,-2.764f,-3.089f,-3.52f,-3.77f};
        static readonly float[] StreetLower={2.745f,1.85f,.95f,.05f,-.85f,-1.75f,-2.68f,-3.625f};
        static readonly float[] CurbLower={2.40f,1.975f,.70f,.15f,-.406f,-2.455f,-3.059f,-3.65f};

        public static Matrix4x4 WindowSeat(int seat,int curb,out int column)
        {
            // Same four-across seating and deck split as PassengerPose.
            bool decks=Bay.World==8||Bay.World==4;
            bool upper=decks&&seat>=BusNetwork.Seats/2;
            int index=upper?seat-BusNetwork.Seats/2:seat;
            column=index%4;
            int side=column<2?-1:1;
            bool aisle=column==1||column==2;
            int row=index/4;
            bool narrow=side==curb&&!upper;
            float z;
            if(upper)z=2.535f-row*.87f;
            else if(decks)z=(narrow?CurbLower:StreetLower)[row];
            else z=(narrow?CurbRows:StreetRows)[row];
            float width=narrow?(row==0?.56f:decks?.82f:.68f):.96f;
            // Aisle profiles sit slightly behind the window seats. Offset
            // their heads along the glass so a busy row reads as two riders.
            float x=(upper?1.196f:1.199f)+(aisle?.003f:.007f);
            float height=.91f+((seat*7)%11)*.014f+(aisle?.075f:0);
            z+=width*(narrow?(aisle?-.064f:.049f):(aisle?-.087f:.059f));
            return Matrix4x4.TRS(new Vector3(side*x,upper?2.984f:1.178f,z),
                Quaternion.identity,new Vector3(1,height,width));
        }

        // A seated profile in the glass plane. Soft blue highlights suggest
        // reflected sky by day and the overhead cabin lights after dark.
        public static void Rider(Geo g,int column)
        {
            bool left=column<2,aisle=column==1||column==2;
            var coat=aisle?C(0x192d3b,14):C(0x101e2a,4);
            var collar=aisle?C(0x305060,22):C(0x1e3442,12);
            var face=aisle?C(0x324959,28):C(0x253a49,19);
            var hair=aisle?C(0x172c3c,12):C(0x0e1c28,4);
            var rim=aisle?C(0x406475,36):C(0x365266,28);
            void Band(float y,float back,float front,float top,float rear,float brow,Color32 lo,Color32 hi)
            {
                var a=new Vector3(0,y,back);var b=new Vector3(0,top,rear);
                var c=new Vector3(0,top,brow);var d=new Vector3(0,y,front);
                if(left)g.Quad(d,c,b,a,lo,hi,hi,lo);
                else g.Quad(a,b,c,d,lo,hi,hi,lo);
            }
            Band(0,-.174f,.163f,.260f,-.152f,.11f,coat,coat);
            Band(.26f,-.152f,.11f,.345f,-.116f,.064f,coat,collar);
            Band(.345f,-.116f,.064f,.383f,-.062f,.029f,collar,coat);
            Band(.383f,-.062f,.029f,.436f,-.051f,.042f,coat,face);
            float jaw=aisle?-.051f:-.091f,ear=aisle?-.051f:-.097f;
            Band(.436f,-.051f,.087f,.496f,jaw,.102f,face,face);
            Band(.496f,jaw,.137f,.552f,ear,.099f,face,face);
            Band(.552f,ear,.099f,.591f,aisle?-.051f:-.099f,.094f,face,face);
            Band(.591f,-.099f,.094f,.639f,-.077f,.064f,hair,hair);
            Band(.639f,-.077f,.064f,.662f,-.042f,.02f,hair,rim);
            if(aisle)Band(.436f,-.128f,-.051f,.591f,-.099f,-.051f,hair,hair);
        }

        // The distance mesh retains the silhouette, lights, livery and both
        // decks. Every bus on a route shares one mesh at each detail level.
        public static void DistantCoach(Geo g,int index)
        {
            var route=BusNetwork.Color(index);
            bool upper=Bay.World==8||Bay.World==4;
            var paint=upper?C(0xa42321):Bay.World==7?White:Color32.Lerp(route,Steel,.35f);
            g.Box(0,.48f,0,2.29f,.69f,8.21f,Dark);
            g.Box(0,.748f,0,2.43f,.826f,8.42f,paint);
            g.Box(0,1.82f,0,2.39f,1.34f,8.35f,Glass);
            g.Box(0,1.11f,0,2.445f,.145f,8.44f,Bay.World==7?C(0x183e65):upper?route:White);
            g.Box(0,2.65f,0,2.45f,.476f,8.44f,paint);
            for(int j=-1;j<=1;j+=2){
                g.Box(0,.423f,2.62f*j,2.53f,.806f,.705f,Dark);
                g.Box(j*.85f,.73f,4.221f,.41f,.138f,.038f,Light);
                g.Box(j*1.02f,.754f,-4.232f,.165f,.29f,.052f,Ruby);
            }
            g.Box(0,2.345f,4.192f,1.45f,.192f,.045f,Amber);
            if(upper){
                g.Box(0,3.424f,0,2.387f,1.13f,8.34f,Glass);
                g.Box(0,4.098f,0,2.476f,.248f,8.42f,paint);
            }else{
                g.Box(0,2.89f,0,2.25f,.107f,8.16f,White);
                g.Box(0,3.061f,-.66f,1.84f,.31f,4.48f,Silver);
            }
        }

        public static void Door(Geo g,int side=1)
        {
            g.Box(0,1.44f,0,.045f,2.08f,.526f,Dark);
            g.Box(side*.027f,1.53f,0,.025f,1.69f,.43f,C(0x48728a));
            g.Box(side*.043f,1.17f,0,.021f,.083f,.43f,Silver);
            g.Box(side*.041f,.588f,0,.018f,.069f,.417f,Amber);
            g.Box(side*.041f,1.822f,0,.019f,.232f,.086f,Silver);
        }

        public static void Stop(Geo g,int number,bool compact)
        {
            Color32 c=BusNetwork.Color(number);
            float w=compact ? 3.17f : 4.63f;
            g.Box(0,.11f,0,2.04f,.15f,w+.25f,Silver);
            // Queue markers stay flat beside the glass, clear of the front door.
            g.Box(-1.28f,.15f,0,.51f,.07f,w-.18f,Silver);
            for(int slot=0;slot<(compact?3:5);slot++)
                g.Box(-1.28f,.19f,-w*.36f+slot*.67f,.38f,.012f,.13f,c);
            g.Box(-1.52f,.19f,0,.055f,.016f,w-.18f,White);
            g.Box(.82f,1.48f,0,.088f,2.36f,w-.29f,C(0x81b4be));
            g.Box(.79f,1.41f,0,.115f,.09f,w-.29f,White);
            for(int j=-1;j<=1;j+=2)
            {
                g.Box(.79f,1.47f,j*(w*.5f-.15f),.15f,2.72f,.15f,Steel);
                g.Box(0,1.53f,j*(w*.5f-.15f),1.62f,2.17f,.079f,C(0x94c9cc));
                g.Box(-.81f,1.47f,j*(w*.5f-.15f),.14f,2.72f,.15f,Steel);
                g.Box(.39f,.41f,j*w*.19f,.44f,.51f,.09f,Steel);
            }
            g.Box(.35f,.67f,0,.64f,.104f,w-.98f,C(0xc18053));
            g.Box(.65f,.99f,0,.085f,.43f,w-.98f,C(0xc18053));
            g.Box(-.11f,2.79f,0,2.29f,.29f,w+.21f,c);
            g.Box(-.11f,2.98f,0,2.14f,.13f,w+.11f,White);
            g.Box(-.23f,3.07f,0,1.38f,.067f,w-.42f,C(0x3c6881));
            for(int j=-2;j<=2;j++) g.Box(-.23f,3.11f,j*w*.18f,1.39f,.036f,.035f,Silver);
            g.Box(-.21f,2.62f,0,.23f,.1f,w-.71f,Light);
            // Backlit timetable on the outbound end wall.
            g.Box(0,1.55f,w*.5f-.15f,1.19f,1.72f,.12f,Board);
            g.Box(0,1.57f,w*.5f-.15f,1.02f,1.51f,.17f,Geo.C(0xf1e6cc,104));
            for(int j=-2;j<=2;j++) g.Box(.02f,1.54f+j*.249f,w*.5f-.15f,.71f,.072f,.19f,j==2 ? c:Steel);
            g.Box(-1.11f,1.84f,w*.31f,.107f,3.56f,.102f,Steel);
            g.Box(-1.11f,3.56f,w*.31f,.18f,1.06f,.92f,c);
            g.Box(-1.19f,3.56f,w*.31f,.069f,.86f,.72f,Board);
            Number(g,number,new Vector3(-1.23f,3.56f,w*.31f),.313f,true);
        }

        // Close-up furnishings are instanced separately and culled by distance.
        public static void StopDetail(Geo g)
        {
            // Tactile paving on the boarding edge.
            g.Box(-.73f,.19f,0,.356f,.032f,2.744f,C(0xf5bc4d));
            for(int k=-8;k<=8;k++)g.Box(-.73f,.215f,k*.147f,.246f,.021f,.044f,C(0xffdb78));
            for(int j=-1;j<=1;j+=2){
                // Dividers on the timber bench and two ceiling strips.
                g.Box(.314f,.783f,j*.59f,.48f,.046f,.052f,Steel);
                g.Box(.12f,.733f,j*.59f,.058f,.112f,.052f,Steel);
                g.Box(.473f,2.613f,j*.834f,.12f,.052f,.817f,Light);
                g.Box(.35f,.73f,j*1.004f,.65f,.018f,.017f,C(0x805234));
            }
            // Protective rub strip and illuminated route strip in the roof line.
            g.Box(-1.261f,2.79f,0,.036f,.203f,2.46f,Board);
            g.Box(-1.284f,2.79f,0,.02f,.033f,2.21f,Amber);
            for(int j=-2;j<=2;j++)g.Box(-1.295f,2.79f,j*.52f,.03f,.094f,.09f,Light);
            // A contactless validator with a lit display and card reader.
            g.Cylinder(new Vector3(-.14f,.175f,-1.214f),.087f,1.041f,Steel,8);
            g.Box(-.14f,1.292f,-1.214f,.214f,.411f,.314f,Dark);
            g.Box(-.254f,1.364f,-1.214f,.027f,.13f,.22f,C(0x70d5de,179));
            g.Box(-.254f,1.185f,-1.214f,.024f,.079f,.18f,Amber);
            // Framed route diagram on the back wall.
            g.Box(.733f,1.802f,-.33f,.038f,.99f,.757f,Steel);
            g.Box(.708f,1.802f,-.33f,.022f,.914f,.682f,C(0xe4ebe6,94));
            g.Box(.688f,1.813f,-.479f,.018f,.741f,.035f,C(0x118d89));
            for(int i=-2;i<=2;i++){
                g.Box(.675f,1.812f+i*.165f,-.479f,.017f,.074f,.075f,Board);
                g.Box(.682f,1.813f+i*.165f,-.231f,.019f,.032f,.259f,Steel);
            }
        }
    }
}
