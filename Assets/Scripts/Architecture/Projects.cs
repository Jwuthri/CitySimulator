using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        public void Site(Tile t)
        {
            int p=Catalog.Progress(t);
            var ochre=C(0xc59156); var ground=C(0xb98451);var hazard=C(0xffba37);
            bool tall=Catalog.Mixed(t)||level>2||t.kind==Kind.Power||t.kind==Kind.Water||t.kind==Kind.Clinic||t.kind==Kind.School;
            float deck=tall?11:8.7f;
            int stories=Catalog.Mixed(t)?ApartmentFloors+1:!tall?1:t.kind==Kind.Shops&&level==4?7:level==4?5:3;
            if(t.rules.Planned)stories=t.wings.Tallest;
            bool outdoor=t.kind==Kind.Park||t.kind==Kind.Power||t.kind==Kind.Water;
            if(outdoor&&p>=20) OutdoorSite(t);
            else if(Catalog.Stage(t)==3)
            {
                t.build=0;
                // Show the commissioned shell under the scaffold during inspection.
                if(Architecture.CanFinish(t))Architecture.Draw(g,t,seed);
                else Architecture.DrawModel(g,t,seed);
                // A scaffold faces the street until the inspection is finished.
                for(int j=0;j<=stories;j++){
                    float y=.5f+j*2.8f;
                    B(0,y,-6.01f,12.6f,.16f,.87f,ochre);
                    B(0,y+.88f,-6.45f,12.6f,.07f,.095f,hazard);
                }
                for(int j=-3;j<=3;j++)B(2.04f*j,1.42f*stories+.79f,-6.49f,.12f,2.8f*stories+1.6f,.12f,Steel);
            }else{
                Yard(C(0xc69c6b));
                Top(0,.06f,.84f,deck+1,10.8f,ground);
                if(Fine&&p<20){
                    // Stepped cut with shoring and spoil around the bucket.
                    for(int i=0;i<4;i++){
                        Top(2.7f,.08f+.014f*i,1.18f,4.4f-i*.5f,6.4f-i*.68f,
                            i==0?C(0xa47d53):i==1?C(0x8b613e):i==2?C(0x694932):C(0x4a392e));
                    }
                    for(int j=-2;j<=2;j++)B(4.91f,.39f,1.18f+j*1.4f,.18f,.71f,.19f,Steel);
                    B(4.91f,.53f,1.18f,.12f,.21f,6.1f,ochre);
                }
                if(p>=20){
                    B(0,.21f,.84f,deck,.37f,9.65f,Concrete);
                    for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
                        B(i*(deck*.5f-.3f),.62f,.84f+j*4.45f,.65f,.63f,.65f,Stone);
                }else{
                    for(int j=0;j<4;j++)g.Blob(V(-4.65f,0,j*2.24f-2.61f),V(1.7f,1.17f,1.42f),ochre,(uint)(seed+j));
                    B(.54f,.56f,-.42f,2.4f,.95f,3.3f,hazard);
                    B(.52f,1.37f,-1.16f,1.92f,1.31f,1.56f,Ink);
                    B(.52f,2.04f,-1.16f,1.97f,.2f,1.61f,hazard);
                    for(int j=-1;j<=1;j+=2)B(.54f+j*1.27f,.46f,-.42f,.48f,.84f,3.3f,Lead);
                    g.Beam(V(.82f,1,.84f),V(.8f,3.54f,2.4f),.42f,hazard);
                    g.Beam(V(.8f,3.54f,2.4f),V(.9f,1.11f,4.22f),.31f,hazard);
                    B(.9f,.78f,4.22f,1.84f,.91f,1.04f,Steel);
                }
                if(p>=40){
                    int staged=Clamp(1+(p-40)*stories/34,1,stories);
                    for(int j=0;j<staged;j++){
                        float y=.38f+j*2.91f;
                        for(int m=-1;m<=1;m++)for(int n=-1;n<=1;n++)
                            B(m*(deck*.5f-.3f),y+1.46f,.84f+n*4.45f,.29f,2.92f,.29f,Steel);
                        B(0,y+2.9f,.84f,deck,.26f,9.74f,Stone);
                        if(j<staged-1||p>65)B(0,y+1.4f,4.63f,deck-.8f,2.63f,1.68f,plaster);
                        if(j<staged-1)B(0,y+1.45f,-3.49f,deck-.52f,2.64f,.17f,Glass);
                        for(int m=-1;m<=1;m+=2)g.Beam(V(m*(deck*.5f-.3f),y,-3.61f),V(m*(deck*.5f-.3f),y+2.89f,.84f),.14f,Red);
                    }
                }
                if(tall&&p>=20){
                    float top=stories*3+5.85f;
                    B(-6.61f,top*.5f,2,1,top,1,hazard);
                    for(int i=1;i<top-1;i+=2){
                        B(-6.6f,i,2,1.05f,.36f,1.05f,Ink);
                        if(Fine)g.Beam(V(-7.18f,i,1.43f),V(-6.09f,i+2,1.43f),.12f,White);
                    }
                    B(-2.29f,top-2.8f,2,11.1f,.57f,.86f,hazard);
                    B(-6.61f,top-3.48f,2,1.63f,1.26f,1.57f,Steel);
                    g.Beam(V(-6.6f,top,2),V(2.9f,top-2.48f,2),.09f,Lead);
                    B(2.8f,top-4.6f,2,.089f,3.43f,.089f,Lead);
                    B(2.8f,top-6.14f,2,.38f,.61f,.52f,Red);
                }
            }
            for(int i=-1;i<=1;i+=2){
                B(5.02f*i,.74f,-7.73f,5.66f,1.44f,.12f,Teal);
                B(i*7.79f,.71f,0,.12f,1.38f,15.68f,Lead);
                for(int j=-2;j<=2;j++)B(5.02f*i+j,1.29f,-7.82f,.49f,.24f,.09f,hazard);
                g.Cylinder(V(i*1.6f,.1f,-7.26f),.35f,.88f,Red,6,.041f);
                g.Cylinder(V(i*1.6f,.36f,-7.26f),.29f,.19f,White,6,.207f);
            }
        }

        // A site acquires the foundations and equipment of its actual service.
        // Safety fences in Site remain until the last day, even on open land.
        void OutdoorSite(Tile t)
        {
            int stage=Catalog.Stage(t);
            var dirt=C(0xb8895e);
            if(stage==3){
                t.build=0;Architecture.DrawModel(g,t,seed);
                return;
            }
            bool frame=stage==2;
            int d=t.design;
            Yard(dirt);
            if(t.kind==Kind.Park){
                if(d==3){
                    Top(0,.06f,0,12.4f,15.7f,Concrete);
                    if(frame){
                        Top(0,.09f,0,10.3f,14,C(0xbd7059));
                        for(int j=-1;j<=1;j+=2)B(0,1.61f,j*6.89f,.14f,3.2f,.14f,White);
                    }
                }else{
                    Path(0,0,2,16);Path(0,0,16,2);
                    for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                        Top(i*4,.07f,j*4,5.8f,5.8f,frame?Lawn:Stone);
                        if(frame)Tree(i*5.6f,j*5.6f,3.2f,i*20+j);
                    }
                    if(d!=1)g.Cylinder(V(0,.09f,0),4.6f,.09f,Concrete,14);
                }
            }else if(t.kind==Kind.Power&&d==1){
                for(int j=-2;j<=2;j++)if(j!=0){
                    B(j*3.13f,.24f,.47f,.43f,.41f,12,Concrete);
                    if(frame){
                        B(j*3.13f,.67f,.47f,.17f,1.33f,12,Ink);
                        if(j<0)Solar(j*3.13f,1.42f,-4.53f,6);
                    }
                }
            }else if(t.kind==Kind.Power&&d!=3){
                g.Cylinder(V(0,.06f,1.41f),2.04f,.58f,Stone,12);
                if(frame){
                    float h=8+Clamp01((Catalog.Progress(t)-40)/33f)*13;
                    g.Cylinder(V(0,.62f,1.41f),1.06f,h,White,12,.65f);
                    g.Cylinder(V(0,.62f,1.41f),1.1f,2.65f,Teal,12,1);
                    B(-4.8f,.47f,1,1.35f,.85f,7.25f,White);
                }
            }else if(t.kind==Kind.Power){
                B(0,.21f,3.97f,14,.38f,6.3f,Stone);
                for(int j=-1;j<=1;j+=2)
                    g.Cylinder(V(3.61f*j,.06f,-2.36f),3.41f,frame?6:.39f,Stone,16,frame?2.16f:3.41f);
            }else if(d==3){
                for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                    var p=V(3.72f*i,0,3.72f*j);
                    g.Cylinder(p,3.64f,frame?1.78f:.28f,Steel,16);
                    if(frame)g.Cylinder(p+Vector3.up*1.78f,3.15f,.02f,Dark,16);
                }
            }else if(d==1){
                B(0,.21f,3,8.72f,.38f,5.71f,Concrete);
                g.Cylinder(V(0,0,-2),1.85f,frame?1.28f:.28f,White,10);
                if(frame){
                    for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                        B(4*i,1.6f,3+2.5f*j,.38f,3.2f,.38f,Steel);
                    B(0,3.23f,3,8.72f,.24f,5.71f,Ivory);
                }
            }else{
                Vector3 center=V(-2.34f,0,1.66f);
                g.Cylinder(center,3.89f,.36f,Concrete,12);
                if(frame){
                    for(int i=0;i<6;i++){
                        float a=i*PI/3,b=(i+1)*PI/3;
                        Vector3 v=V(Sin(a),0,Cos(a)),w=V(Sin(b),0,Cos(b));
                        g.Beam(center+v*3.26f,center+v*2.68f+Vector3.up*8.55f,.52f,Ivory);
                        g.Beam(center+v*3.26f,center+w*2.68f+Vector3.up*8.55f,.18f,Steel);
                    }
                    g.Cylinder(center+Vector3.up*7.1f,1.44f,2.31f,Ivory,12,4.31f);
                }
            }
            if(Fine){
                for(int k=0;k<4;k++)B(4.6f,.15f+k*.25f,-6.4f,3.76f,.23f,1.08f,k%2==0?Deck:Stone);
            }
        }

        public void Leisure(bool large)
        {
            Yard(Lawn);
            if(!large){
                Path(0,0,1.77f,16);Path(0,0,16,1.77f);
                for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                    Tree(i*5.6f,j*5.6f,5.6f+Pick(i+j,4),i*20+j);
                    Planter(i*3.94f,.05f,j*2.41f,4,1.37f);
                    if(Fine)Bench(V(i*3.48f,.08f,j*3.97f),0);
                }
                GardenLamp(1.42f,1.42f);return;
            }
            Top(0,.06f,0,12.4f,15.7f,C(0x5d8f98));
            Top(0,.075f,0,10.3f,14,C(0xbd7059));
            Top(0,.09f,0,10.3f,.12f,White);
            g.Cylinder(V(0,.098f,0),1.66f,.02f,White,16);
            g.Cylinder(V(0,.122f,0),1.51f,.02f,Teal,16);
            for(int i=-1;i<=1;i+=2){
                Top(0,.1f,i*5.16f,4.62f,3.68f,Teal);
                B(0,1.61f,i*6.89f,.14f,3.2f,.14f,White);
                B(0,3.47f,i*6.61f,1.98f,1.19f,.11f,White);
                g.Cylinder(V(0,2.84f,i*6.08f),.39f,.1f,Red,8);
                Tree(i*6.78f,4.57f*i,5.1f,6+i);
                GardenLamp(i*6.63f,-5.46f*i);
                Bench(V(i*6.69f,.1f,0),1);
            }
        }
        public void NewPower(bool large)
        {
            Yard(large?Concrete:Lawn);
            if(!large){
                Path(0,0,1.47f,16);
                for(int i=-2;i<=2;i++)if(i!=0){
                    B(i*3.13f,.67f,.47f,.17f,1.33f,12,Ink);
                    Solar(i*3.13f,1.42f,-4.53f,6);
                }
                B(0,1.3f,-6.08f,3.16f,2.6f,2.36f,White);
                B(0,2.61f,-6.08f,3.4f,.26f,2.58f,Teal);
                PowerCabinet(-4.77f,-6.84f);PowerCabinet(4.77f,-6.84f);return;
            }
            B(0,2,3.97f,14,4,6.3f,Steel);
            for(int j=-1;j<=1;j+=2){
                var p=V(3.61f*j,.1f,-2.36f);
                g.Cylinder(p,3.41f,6,Stone,16,2.16f);
                g.Cylinder(p+Vector3.up*6,2.16f,3,White,16,2.54f);
                g.Cylinder(p+Vector3.up*9,2.62f,.51f,Teal,16);
                g.Cylinder(p+Vector3.up*9.52f,2.24f,.09f,Dark,16);
                B(j*5.61f,4.82f,4.92f,.56f,1.69f,3.8f,Gold);
                Plant(j*2.37f,4.11f,4.01f);
            }
            B(0,1,-6.4f,13,1.88f,1.3f,Teal);
        }
        public void Waterworks(bool large)
        {
            Yard(large?Paving:Lawn);
            Path(0,-5,3,6);
            if(!large){
                B(0,1.59f,3,8.72f,3.18f,5.71f,Ivory);
                Gable(0,3.2f,3,8.72f,5.71f,1.9f,Teal,White,false);
                g.Cylinder(V(0,0,-2),1.85f,1.28f,White,10);
                g.Cylinder(V(0,1.28f,-2),1.57f,.07f,Pool,10);
                Tree(-5,-4,6.8f,18);Tree(6,3,5.7f,55); return;
            }
            for(int j=-1;j<=1;j+=2)for(int i=-1;i<=1;i+=2){
                var p=V(3.72f*i,0,3.72f*j);
                g.Cylinder(p,3.64f,1.78f,Steel,16);
                g.Cylinder(p+Vector3.up*1.78f,3.59f,.46f,White,16);
                g.Cylinder(p+Vector3.up*2.24f,3.16f,.08f,i==j?Pool:Teal,16);
                IntakeBridge(p,3.31f,2.32f);
                g.Cylinder(p+Vector3.up*2.31f,.58f,.76f,Gold,8);
            }
        }
        public void Campus(bool large,bool medical)
        {
            var tone=medical?Teal:Red;
            int floors=large?(medical?7:4):1;
            Yard(medical?Paving:Lawn);
            float h=3.32f*floors;
            float w=large?12:10;
            var o=V(0,0,1.7f);
            B(0,h*.5f,1.7f,w,h,9,medical?White:Stucco);
            for(int j=0;j<floors;j++)for(int f=0;f<4;f++)
            {
                float span=f%2==0?w:9,r=f%2==0?4.5f:w*.5f;
                Glaze(o,f,r,span-.73f,3.32f*j+1,1.96f,5,.73f,51+j*4);
                Trim(o,f,0,3.32f*j+.48f,r+.075f,span,.43f,.19f,tone);
            }
            if(medical){
                Parapet(0,h,1.7f,w,9,White);
                B(-2.65f,h*.5f,-3.2f,3,h+1,.95f,Teal);
                B(-2.65f,h-1,-3.73f,.53f,2.13f,.14f,White);
                B(-2.65f,h-1,-3.73f,2.12f,.53f,.14f,White);
                Plant(2.4f,h+.2f,2.22f);
            }else{
                Hip(0,h,1.7f,w,9,2.17f,Red);
                Flag(4.38f,0,-5.7f,Blue);
            }
            ShopWindows(1,-2.82f,3.3f,2,tone);
            B(1,3.04f,-3.67f,4.64f,.29f,2.07f,tone);
            Path(1,-5.4f,4,5.2f);Tree(-5,-5.3f,5.4f,10);Tree(6,-4.7f,5.6f,19);
            if(Fine)Bench(V(-3.9f,.15f,-6.76f),0);
        }
    }
}
