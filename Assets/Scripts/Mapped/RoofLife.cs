using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        static void Mansard(Geo g,Vector3 a,Vector3 b,Vector3 upperA,Vector3 upperB,Color32 zinc,int lod)
        {
            zinc.a=23*4;
            Patch(g,a,upperA,upperB,b,zinc);
            var along=(b-a).normalized;
            var front=Right(along);
            var up=Vector3.up;
            var lip=front*.36f+up*.08f;
            g.Quad(a+lip,a,b,b+lip,Trim);
            g.Quad(a+lip-up*.28f,a+lip,b+lip,b+lip-up*.28f,Trim);
            if(lod!=Close)return;
            float length=(b-a).magnitude;
            int count=Clamp(RoundToInt(length/3.82f),1,128);
            var half=along*(length*.268f/count);
            for(int j=0;j<count;j++)
            {
                float t=(j+.5f)/count;
                var eave=Vector3.Lerp(a,b,t);
                var slope=Vector3.Lerp(upperA,upperB,t)-eave;
                var cornice=eave+slope*.85f;
                var brace=front*(.31f+Max(0,-Vector3.Dot(slope,front))*.49f);
                var brow=cornice+brace;
                g.Quad(brow-half,cornice-half,cornice+half,brow+half,Metal);
                g.Quad(brow-half-up*.17f,brow-half,brow+half,brow+half-up*.17f,Trim);
            }
        }

        static void Canopy(Geo g,Vector3 p,Vector3 x,Vector3 z,float width,uint seed,bool setback)
        {
            var cloth=C(Canvas[seed%Canvas.Length]);
            var a=p+Vector3.up*3.27f+z*.05f-x*(width*.5f);
            var b=a+x*width;
            var slope=z*(setback?.29f:1.61f)-Vector3.up*(setback?.22f:.81f);
            if((seed&2)==0)g.Quad(a+slope,a,b,b+slope,cloth);
            else{
                const int panels=11;
                var step=x*(width/panels);
                for(int i=0;i<panels;i++){
                    var q=a+step*i;
                    g.Quad(q+slope,q,q+step,q+step+slope,(i&1)==0?cloth:Trim);
                }
            }
            var drop=slope-Vector3.up*(setback?.156f:.37f);
            g.Quad(a+drop,a+slope,b+slope,b+drop,cloth);
        }

        static void RoofTerrace(Geo g,Vector3 p,Vector3 x,Vector3 z,float room,int lod,uint seed)
        {
            float radius=Min(room,16);
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            var up=Vector3.up;
            g.Box(p+up*.14f,new Vector3(radius*1.38f,.28f,radius*.91f),C(0xce965d),yaw);
            for(int side=-1;side<=1;side+=2)
            {
                var bed=p+z*(radius*.54f*side);
                if(g.plants!=null){
                    g.plants.Row(bed,x*(radius*1.18f),.71f,radius*.18f,seed);
                }else g.Box(bed+up*.35f,new Vector3(radius*1.18f,.71f,radius*.18f),C(0x366649),yaw);
                for(int i=-1;i<=1;i++){
                    var center=bed+x*(i*radius*.42f)+up*.76f;
                    Bough(g,center,radius*.183f,radius*.166f,C(Leaves[(seed+(uint)(i+1))%Leaves.Length]),Hash(seed+(uint)(i+1)),5);
                }
            }
            if(radius>5)Parasol(g,p+up*.28f,x,z,seed,lod);
            else g.Box(p+up*1.02f,new Vector3(2.49f,1.58f,2.13f),Trim,yaw);
        }
    }
}
