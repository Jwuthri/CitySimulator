using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class StreetScene
    {
        const int Bistro=0,Guest=1,Awning=2,Sweeper=3,Refuse=4,Parcel=5,Bird=6;
        static Mesh Model(int id){
            var g=new Geo();
            var iron=C(0x263844);var timber=C(0xac6739);var cream=C(0xffedc2);
            var red=C(0xbf422e);var gold=C(0xffb32e);var blue=C(0x305b79);
            if(id==23){
                g.Box(0,2.57f,.331f,3.36f,.054f,.05f,C(0xffde99,246));
                for(int side=-1;side<=1;side+=2){
                    g.Box(side*.85f,1.33f,.132f,1.46f,1.84f,.015f,C(0x98704a,137));
                    g.Box(side*.85f,1.25f,.15f,1.46f,.067f,.032f,iron);
                }
            }else if(id==Bistro||id==Guest){
                g.Cylinder(Vector3.zero,.21f,.07f,iron);
                g.Cylinder(Vector3.zero,.044f,.73f,iron);
                g.Cylinder(Vector3.up*.73f,.37f,.066f,timber,12);
                g.Cylinder(Vector3.up*.795f,.354f,.015f,cream,12);
                for(int j=-1;j<=1;j+=2){
                    float z=j*.68f;
                    for(int h=-1;h<=1;h+=2){
                        g.Box(h*.18f,.24f,z,.041f,.46f,.33f,iron);
                        g.Box(h*.18f,.65f,j*.865f,.039f,.47f,.034f,iron);
                    }
                    g.Box(0,.46f,z,.41f,.057f,.39f,timber);
                    g.Box(0,.81f,j*.865f,.44f,.23f,.043f,timber);
                    if(id!=Guest)continue;
                    var jacket=j==1?blue:red;var skin=C(j==1?0xdca57f:0xa4694a);
                    g.Box(0,.79f,z,.39f,.54f,.23f,jacket);
                    g.Cylinder(new Vector3(0,1.06f,z),.121f,.235f,skin);
                    g.Cylinder(new Vector3(0,1.23f,z),.136f,.1f,iron,7,.095f);
                    for(int h=-1;h<=1;h+=2){
                        g.Beam(new Vector3(.1f*h,.54f,z),new Vector3(.1f*h,.47f,j*.36f),.13f,iron);
                        g.Beam(new Vector3(.1f*h,.47f,j*.36f),new Vector3(.1f*h,.07f,j*.32f),.11f,iron);
                        g.Beam(new Vector3(.18f*h,.98f,z),new Vector3(.22f*h,.82f,j*.31f),.092f,jacket);
                    }
                    g.Cylinder(new Vector3(.095f,.81f,j*.22f),.053f,.098f,C(0xffffff));
                }
            }else if(id==Awning){
                g.Cylinder(Vector3.up*.8f,.028f,1.8f,timber);
                Vector3 Rim(int k)=>new(Sin(k*PI/6)*1.07f,2.1f,Cos(k*PI/6)*1.07f);
                for(int i=0;i<12;i++){
                    var a=Rim(i);var b=Rim(i+1);var c=i%2==0?cream:red;
                    g.Tri(Vector3.up*2.63f,a,b,c);g.Tri(Vector3.up*2.63f,b,a,c);
                    g.Quad(a,a-Vector3.up*.112f,b-Vector3.up*.112f,b,c);
                }
            }else if(id<Bird){
                float width=id==Sweeper?1.48f:2.04f,length=id==Refuse?6.4f:id==Parcel?4.86f:3.3f;
                float nose=length*.5f;
                var paint=id==Sweeper?gold:id==Parcel?C(0xe8e4da):C(0x279372);
                g.Box(0,.46f,0,width,.39f,length,iron);
                g.Box(0,1.44f,-.69f,width,1.83f,length-1.42f,paint);
                g.Box(0,1.03f,nose-.69f,width,1.08f,1.32f,paint);
                g.Box(0,1.75f,nose-.71f,width*.97f,.76f,1.22f,C(0x324757));
                g.Box(0,2.18f,nose-.73f,width,.12f,1.33f,paint);
                g.Box(0,1.57f,-.62f,width+.035f,.24f,length-1.63f,id==Parcel?blue:cream);
                if(id!=Parcel)g.Box(0,2.34f,nose-.69f,.65f,.16f,.27f,C(0xffa218,225));
                for(int i=-1;i<=1;i+=2){
                    float x=i*width*.41f;
                    for(int j=-1;j<=1;j+=2){
                        var axis=new Vector3(i*width*.5f,.4f,j*nose*.61f);
                        g.Beam(axis-Vector3.right*.117f,axis+Vector3.right*.117f,.69f,C(0x1c2226));
                        g.Beam(axis-Vector3.right*.13f,axis+Vector3.right*.13f,.34f,C(0x929795));
                    }
                    g.Box(x,.84f,nose,.25f,.13f,.09f,C(0xffedbb,210));
                    g.Box(x,1,-nose,.16f,.27f,.06f,C(0xe45532,165));
                    if(id==Sweeper){
                        g.Beam(new Vector3(x,.4f,nose),new Vector3(x*1.42f,.19f,nose+.36f),.095f,iron);
                        g.Cylinder(new Vector3(x*1.42f,.03f,nose+.36f),.42f,.17f,iron,12,.24f);
                    }
                }
                if(id==Refuse)g.Box(0,1.27f,-nose,1.67f,.97f,.32f,iron);
            }else{
                int group=(id-Bird)/3,pose=(id-Bird)%3;
                var feather=C(group switch {1=>0x81624b,2=>0xeeeff1,3=>0x2a2c38,4=>0x8595a1,_=>0x8c6f57});
                g.Box(0,.13f,0,.138f,.14f,.283f,feather);
                g.Cylinder(new Vector3(0,.183f,.115f),.071f,.121f,group==1?C(0x20605a):feather,7,.061f);
                g.Box(0,.229f,.203f,.061f,.033f,.094f,gold);
                g.Box(0,.15f,-.17f,.119f,.025f,.145f,feather);
                for(int j=-1;j<=1;j+=2){
                    if(pose==0)g.Box(.071f*j,.14f,0,.044f,.09f,.22f,feather);
                    else{
                        var a=new Vector3(0,.16f,.1f);var b=new Vector3(.39f*j,pose==1?.41f:.012f,-.09f);var c=new Vector3(0,.18f,-.146f);
                        g.Tri(a,b,c,feather);g.Tri(c,b,a,feather);
                    }
                }
            }
            var mesh=g.Bake();mesh.UploadMeshData(true);return mesh;
        }
    }
}
