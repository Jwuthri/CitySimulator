using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        public void Housing(bool driveway)
        {
            if(Bay.World==1 && level==3){ParisBlock();return;}
            if(Bay.World==4 && level<=2){LondonTerrace();return;}
            if(Bay.World==2 && level<=2){Rowhouse(true);return;}
            if(Bay.World==3 && level==3){Rowhouse(false);return;}
            if (level <= 2) Villa(driveway);
            else Apartments();
        }

        internal static bool HasDrivewayCar(int height,int seed)
            => height<=2 && Bay.World!=4 && Bay.World!=2 && Hash(seed,146)%3==0;

        void Villa(bool driveway)
        {
            bool duplex = level == 2;
            bool terrace = income==3||income!=1&&Pick(70,5)==0;
            float w = duplex ? 10.5f : 8.6f + .55f*Pick(51,4);
            float d = 7.8f + .5f*Pick(52,4);
            float x = -.58f;
            float z = .67f + Pick(53,3)*.26f;
            float r = d*.5f;
            float front = z-r;
            float h = 3.04f*level+.38f;
            var o = V(x,0,z);

            Yard(Pick(64,2)==0 ? Lawn : C(0xa0bd68));
            Path(x,(front-8)*.5f,1.58f,8+front);
            if(driveway)Path(5.86f,-4.8f,3.06f,6.4f);
            Top(x,.052f,z,w+1.3f,d+1.2f,C(0x749452));

            B(x,.22f,z,w+.22f,.44f,d+.22f,Stone);
            B(x,(h+.4f)*.5f,z,w,h-.4f,d,plaster);

            for (int floor=0;floor<level;floor++)
            {
                float y = 1.24f + floor*3.04f;
                if (floor==0)
                {
                    for (int j=-1;j<=1;j+=2)
                        Glaze(o+Vector3.right*(j*w*.305f),0,r,w*.34f,y,1.54f,1,.55f,151+j,true);
                }
                else
                {
                    Glaze(o,0,r,w*.92f,y,1.52f,3,.51f,29,true);
                    B(x,y-.99f,z,w+.13f,.16f,d+.13f,White);
                }
                Glaze(o,2,r,w*.94f,y,1.58f,3,.56f,62+floor*4);
                Glaze(o,1,w*.5f,d*.92f,y,1.48f,2,.44f,87+floor*4);
                Glaze(o,3,w*.5f,d*.91f,y,1.48f,2,.44f,77+floor*4);
            }

            // Recessed porch with tiled canopy and contrasting front door.
            B(x,.28f,front-.76f,2.8f,.52f,1.64f,Stucco);
            B(x,.14f,front-1.76f,2.9f,.28f,.5f,Stone);
            Panel(o,0,0,1.58f,r+.045f,1.28f,2.18f,Ink);
            Panel(o,0,0,1.53f,r+.065f,1.09f,2.07f,accent);
            B(x,2.95f,front-.68f,3.47f,.25f,2.04f,terrace?White:roof);
            for (int j=-1;j<=1;j+=2) B(x+j*1.14f,1.58f,front-1.32f,.18f,2.64f,.18f,White);
            if (Fine)
            {
                Porch(x,front,h,w,terrace);
                Window(o,0,0,2.12f,r+.09f,.74f,.54f,Pane(12));
                B(x+.86f,2.32f,front-.1f,.19f,.32f,.19f,Light);
                for (int j=0;j<3;j++) Top(x,.076f,-7.46f+j*.82f,1.52f,.09f,Stone);
            }

            // A mix of tiled gables, hipped roofs and walkable roof terraces.
            if (terrace)
            {
                Parapet(x,h,z,w,d,White);
                B(x-2.1f,h+1.12f,z+1.65f,3.47f,2f,3.6f,plaster);
                B(x-2.1f,h+2.16f,z+1.65f,3.7f,.2f,3.82f,White);
                Planter(x+1.42f,h+.17f,front+.9f,3.86f,.7f);
                Solar(x+1.88f,h+.19f,z+.84f,1);
                if (Fine)
                {
                    Top(x-1.42f,h+.19f,z-1.86f,4.1f,2.9f,Deck);
                    Parasol(x-2.2f,h+.21f,z-1.86f,accent);
                }
            }
            else
            {
                bool hip = Pick(24,3)==0;
                if (hip)
                    Hip(x,h,z,w,d,1.75f,roof);
                else
                {
                    bool along = Pick(25,2)==0;
                    Gable(x,h,z,w,d,1.76f,roof,plaster,along);
                    if (along && Fine && Pick(266,3)!=0)
                        Dormer(x,h,front,roof);
                    if (!along && Fine)
                    {
                        Panel(V(x,h,z),0,0,.6f,r+.044f,.76f,.62f,Ink);
                        Panel(V(x,h,z),2,0,.6f,r+.044f,.76f,.62f,Ink);
                        for(int i=0;i<4;i++)
                            Panel(V(x,h,z),0,0,.39f+i*.14f,r+.082f,.7f,.064f,Stone);
                        B(x,h+.23f,front-.09f,1.05f,.12f,.32f,Ivory);
                    }
                }
                if (Pick(54,4)!=0)
                {
                    B(x+w*.29f,h+1.16f,z+d*.18f,.72f,2.42f,.87f,Stucco);
                    B(x+w*.29f,h+2.35f,z+d*.18f,.89f,.18f,1.04f,Dark);
                }
            }

            // Low garden walls and street trees break up the repeating setbacks.
            Tree(-5.8f,-5.27f,4.5f+Pick(7,3),17);
            if (Pick(8,4)>0) Tree(5.92f,5.61f,5.4f+Pick(79,3),98);
            if (!Fine) return;
            MappedArt.HedgeRow(g,V(-4.56f,.028f,-7.31f),6.08f,.85f,.83f,(uint)Hash(seed,101));
            MappedArt.HedgeRow(g,V(2.34f,.028f,-7.31f),3.58f,.71f,.78f,(uint)Hash(seed,102));
            MappedArt.HedgeRow(g,V(-7.34f,.028f,.11f),.64f,.94f,14.22f,(uint)Hash(seed,103));
            MappedArt.HedgeRow(g,V(-1,.028f,7.34f),13.28f,.8f,.7f,(uint)Hash(seed,104));
            MappedArt.HedgeRow(g,V(x+3.08f,.028f,front-.51f),2.62f,.75f,.81f,(uint)Hash(seed,105));
            for(int j=0;j<6;j++){
                var pos=V(-6.45f+j*.791f,.031f,-6.51f+.11f*(j%2));
                MappedArt.Tuft(g,pos,.37f+.044f*Pick(643+j,5),(uint)Hash(seed,737+j),j%3!=1);
            }
            if (driveway&&HasDrivewayCar(level,seed))
            {
                StreetVehicles.Parked(g,V(5.87f,.062f,-5.64f),-1,Accents[Pick(92,Accents.Length)]);
            }
        }

        void Hip(float x,float y,float z,float w,float d,float rise,Color32 tile)
        {
            float hw = w*.5f+.36f, hd = d*.5f+.36f;
            var a = V(x-hw,y,z-hd);
            var b = V(x-hw,y,z+hd);
            var c = V(x+hw,y,z+hd);
            var e = V(x+hw,y,z-hd);
            // Face the short gables towards the ends of the longer span.
            // Rotate the corner order too, so all four hips keep their winding.
            if(hd>hw)(a,b,c,e)=(b,c,e,a);
            float inset=Mathf.Min(.48f,Mathf.Min(hw,hd)/(2*Mathf.Max(hw,hd)));
            var r=Vector3.Lerp((a+b)*.5f,(c+e)*.5f,inset)+Vector3.up*rise;
            var s=Vector3.Lerp((c+e)*.5f,(a+b)*.5f,inset)+Vector3.up*rise;
            if(g.assemblingFacade)g.RecordRoof(a,b,c,e,r,s);
            var surface=tile;
            if(g.urbanSurfaces&&surface.a!=23)surface.a=12;
            var shade=Shade(surface,.76f);
            g.Quad(a,r,s,e,shade,surface,surface,shade);
            g.Quad(b,c,s,r,shade,shade,surface,surface);
            g.Tri(a,b,r,shade,shade,surface);
            g.Tri(s,c,e,surface,shade,shade);
            B(x,y-.08f,z,w+.71f,.18f,d+.71f,Shade(tile,.86f));
            if (Fine){
                g.Beam(r,s,.17f,tile);
                g.Beam(a,r,.13f,tile); g.Beam(b,r,.13f,tile);
                g.Beam(c,s,.13f,tile); g.Beam(e,s,.13f,tile);
                B(x,y-.206f,z,w+.64f,.099f,d+.64f,Ivory);
            }
        }

        void Apartments()
        {
            int style = design==3?2:design==2?1:Pick(442,3);
            int floors = level==3 ? 3+Pick(17,2) : level==4 ? 5+Pick(17,3) : 9+Pick(17,5);
            if(design==3)floors+=2;
            float w = 11.3f + Pick(18,3)*.54f;
            float d = 10.25f + Pick(19,3)*.58f;
            float z = .45f;
            float front = z-d*.5f;
            float storey = 2.9f;
            float height = floors*storey+.5f;
            var o = V(0,0,z);
            var body = style==2 ? Ivory : plaster;
            var line = style==1 ? Pine : White;
            var cladding = style==2 ? accent : Shade(plaster,.78f);

            Yard(Paving);
            Top(0,.05f,z,w+1.24f,d+1.5f,Stone);
            B(0,height*.5f,z,w,height,d,body);

            for (int face=0;face<4;face++)
            {
                bool end = face%2==0;
                float r = (end?d:w)*.5f;
                float span = end?w:d;
                bool balcony = end || style==2;
                // A strip of render at the lift cores frames the stacked balconies.
                if (!end) Trim(o,face,0,height*.5f,r+.07f,1.68f,height,.24f,cladding);
                for (int j=0;j<floors;j++)
                {
                    float y = j*storey+.32f;
                    if (j==0 && face==0) continue;
                    Glaze(o,face,r,span-.64f,y+.62f,1.79f,4,
                          balcony ? .71f : .56f,10*j);
                    if (j==0 || !balcony) continue;
                    float width = style==0 ? span-.28f : span*.43f;
                    float u = style==0?0:(face==0?1:-1)*span*.234f;
                    if (style==2 && j%2==0) u = -u;
                    if (!Fine)
                    {
                        Panel(o,face,u,y+.31f,r+.67f,width,.55f,line);
                        continue;
                    }
                    Trim(o,face,u,y,r+.44f,width,.19f,1.06f,line);
                    var rail = (style==0 || level==5) ? C(0x75afba) : White;
                    BalconyRail(o,face,u,y,r,width,rail,j);
                    Trim(o,face,u,y+.91f,r+.96f,width,.075f,.15f,line);
                    for (int side=-1;side<=1;side+=2)
                        Panel(o,face+side,
                            -side*(r+.49f),y+.49f,side*u+width*.5f,.93f,.79f,rail);
                    if (Pick(230+face*64+j,5)==0)
                        Trim(o,face,u-width*.23f,y+.95f,r+.71f,1.18f,.32f,.36f,Hedge);
                }
            }

            // Lobby glazing, canopy and approach.
            for(int i=-1;i<=1;i++)
            {
                if(i==0 && Fine)continue;
                Window(o,0,i*3.1f,1.53f,d*.5f+.06f,2.8f,2.45f,Pane(32+i));
                if(Fine)
                {
                    Panel(o,0,i*3.1f,1.53f,d*.5f+.085f,.085f,2.45f,line);
                    Panel(o,0,i*3.1f,2.28f,d*.5f+.085f,2.8f,.092f,line);
                }
            }
            B(0,2.96f,front-.8f,5.31f,.18f,2.06f,g.urbanSurfaces?C(0x34424a):cladding);
            B(0,.17f,front-.73f,4.9f,.32f,1.84f,Stucco);
            if (Fine)
            {
                Lobby(0,front,.33f,2.56f,line);
                if(g.urbanSurfaces){
                    // Thin oak reveals in the gap between lobby doors and side lights.
                    for(int side=-1;side<=1;side+=2){
                        Panel(o,0,side*1.515f,1.58f,d*.5f+.112f,.39f,2.5f,C(0xb57848));
                        g.Glazing(9);
                    }
                    Panel(o,0,1.52f,1.59f,d*.5f+.121f,.19f,.32f,Dark);
                    Panel(o,0,1.52f,1.66f,d*.5f+.124f,.13f,.07f,C(0x95dce4,95));
                    Panel(o,0,1.52f,1.51f,d*.5f+.124f,.08f,.034f,Gold);
                    Panel(o,0,0,2.91f,d*.5f+1.842f,5.25f,.032f,C(0xffcc87,124));
                }
                B(0,.148f,front-1.96f,3.49f,.19f,.62f,Stone);
                for(int side=-1;side<=1;side+=2)
                {
                    B(side*1.86f,1.61f,front-1.31f,.16f,2.62f,.16f,cladding);
                    B(side*1.86f,2.24f,front-1.416f,.126f,.64f,.057f,Light);
                }
                B(0,2.81f,front-.54f,3.8f,.09f,.15f,Light);
            }
            Planter(-4.41f,.05f,-6.62f,4.92f,1.8f);
            Planter(4.41f,.05f,-6.62f,4.92f,1.8f);
            Tree(-5.78f,-6.53f,4.16f,147);
            if (Pick(259,3)>0) Tree(5.82f,-6.32f,5.6f,132);

            if (level==3 && style==1)
            {
                Hip(0,height,z,w+.2f,d+.77f,2.16f,roof);
                return;
            }

            Parapet(0,height,z,w,d,line);
            // Roof apartment with a slatted shade or communal pool.
            B(-1.78f,height+1.49f,z+1.74f,5.92f,2.66f,5.43f,body);
            B(-1.78f,height+2.88f,z+1.74f,6.32f,.23f,5.88f,line);
            Plant(-3.22f,height+3.02f,z+2.5f);
            if (Fine)
            {
                Panel(V(-1.78f,height,z+1.74f),0,0,1.47f,2.75f,5.03f,2.08f,Glass);
                Top(0,height+.19f,front+2.18f,w-1.2f,3.18f,Deck);
            }
            Planter(-3.1f,height+.18f,front+.92f,4.1f,.92f);
            if (design==3 || level==5 || income==3 || income!=1 && Pick(168,3)==0)
            {
                B(3.44f,height+.34f,z,3.28f,.45f,d-2.75f,White);
                Top(3.44f,height+.58f,z,2.78f,d-3.21f,Pool);
                if (Fine) Parasol(.14f,height+.21f,front+2.14f,accent);
            }
            else
            {
                Solar(3.42f,height+.19f,z-.26f,3);
                if (Fine) Parasol(1.08f,height+.2f,front+1.99f,accent);
            }
        }

        void Parasol(float x,float y,float z,Color32 c)
        {
            B(x,y+1.01f,z,.095f,2.02f,.095f,White);
            g.Cylinder(V(x,y+1.92f,z),1.23f,.48f,c,8,.09f);
            g.Cylinder(V(x,y+1.83f,z),1.24f,.1f,White,8);
            g.Cylinder(V(x,y+.66f,z),.72f,.1f,White,8);
        }
    }
}
