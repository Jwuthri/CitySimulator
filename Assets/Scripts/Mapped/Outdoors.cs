using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        static readonly int[] Flowers={0xff4568,0xff9942,0xe84484,0xffcc28,0xd34bac,0xff573c};
        static readonly int[] Canvas={0xea3934,0xfbb423,0x00a28c,0xe64669,0x008eaf,0xf16a24};

        static void Palm(Geo g,Vector3 p,float height,uint seed,int lod)
        {
            var up=Vector3.up;
            var crown=p+up*(height*.82f)+Compass[seed%60]*(height*.046f);
            if(g.plants!=null)g.plants.Wood(p,crown,height*.032f,height*.022f,lod==Mid?4:6);
            else Stem(g,p,crown,height*.032f,height*.022f,lod==Mid?4:6,C(0xa46b3d));
            int count=lod==Mid?9:15;
            for(int i=0;i<count;i++)
            {
                var dir=Compass[(seed+(uint)(i*23))%60];
                var tip=crown+dir*(height*(.28f+.047f*(i%3)))+up*(height*(.14f-.31f*i/count));
                var bend=(tip+crown)*.5f+up*(height*.135f);
                var side=Right(dir)*(height*.068f);
                var leaf=i%2==0?C(0x458945):C(0x65ab47);
                if(g.plants!=null){
                    g.plants.Frond(crown,bend,tip,side,leaf);
                    continue;
                }
                var baseTone=C(0x256b49);
                g.Tri(crown,bend-side,bend+side,baseTone,leaf,leaf);
                g.Tri(tip,bend+side,bend-side,C(0xb1cc53),leaf,leaf);
                if(lod==Close){
                    g.Tri(crown,bend+side,bend-side,baseTone);
                    g.Tri(tip,bend-side,bend+side,leaf);
                }
            }
        }

        static bool ClearTable(Planting site,Vector3 p,Vector3 x,Vector3 z)
        {
            return site.Free(p) && site.Free(p-x*1.45f) && site.Free(p+x*1.45f)
                && site.Free(p-z*1.45f) && site.Free(p+z*1.45f);
        }

        static void Parasol(Geo g,Vector3 p,Vector3 x,Vector3 z,uint seed,int lod)
        {
            var up=Vector3.up;
            var peak=p+up*3.28f;
            var dye=C(Canvas[(seed>>5)%Canvas.Length]);
            var rim=p+up*2.47f;
            for(int i=0;i<10;i++){
                var a=rim+Compass[i*6]*1.62f;
                var b=rim+Compass[(i*6+6)%60]*1.62f;
                var cloth=(i&1)==0 ? dye:Trim;
                g.Tri(peak,a,b,cloth);
                if(lod!=Close)continue;
                g.Tri(peak,b,a,cloth);
                g.Quad(a-up*.18f,b-up*.18f,b,a,cloth);
            }
            Stem(g,p,peak,.074f,.05f,4,Dark);
            if(lod!=Close)return;
            g.Cylinder(p+up*.79f,.67f,.099f,Trim,8);
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            for(int k=-1;k<=1;k+=2)
            {
                var chair=p+x*(k*.94f);
                g.Box(chair+up*.27f,new Vector3(.42f,.54f,.45f),Copper,yaw);
                g.Box(chair+up*.71f+x*(k*.21f),new Vector3(.087f,.66f,.51f),dye,yaw);
                if(k==1 && (seed&1)==1)continue;
                Seated(g,chair+up*.52f,-k*x,z,seed+(uint)(k+1));
                g.Cylinder(p+up*.89f+x*(k*.37f),.1f,.17f,dye,6);
            }
        }

        static void Seated(Geo g,Vector3 seat,Vector3 face,Vector3 side,uint seed)
        {
            var up=Vector3.up;
            float yaw=Atan2(face.x,face.z)*Rad2Deg;
            var skin=(seed%3) switch {0=>C(0xbf7146),1=>C(0xffbd87),_=>C(0x8e5035)};
            var shirt=C(Canvas[seed%Canvas.Length]);
            g.Box(seat+up*.33f,new Vector3(.46f,.65f,.34f),shirt,yaw);
            g.Box(seat+up*.82f+face*.036f,new Vector3(.32f,.36f,.33f),skin,yaw);
            g.Box(seat+up*.99f,new Vector3(.35f,.15f,.36f),seed%4==1?Copper:Dark,yaw);
            for(int k=-1;k<=1;k+=2)
            {
                var knee=seat+face*.43f+side*(k*.135f);
                g.Beam(seat+side*(k*.13f),knee,.18f,Dark);
                g.Beam(knee,knee-up*.40f,.16f,Dark);
                var arm=seat+side*(k*.26f)+up*.51f;
                g.Beam(arm,arm+face*.29f-up*.27f,.14f,shirt);
            }
        }

        // Alternate bedding colors in long drifts, with individual blooms up close.
        static void FlowerBed(Geo g,Vector3 p,Vector3 x,float length,uint seed,int lod)
        {
            var z=Right(x);
            var up=Vector3.up;
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            var color=C(Flowers[seed%Flowers.Length]);
            if(g.plants!=null)g.plants.Row(p,x*length,.44f,1.34f,seed);
            else g.Box(p+up*.216f,new Vector3(length,.44f,1.34f),C(0x31804c),yaw);
            var a=p+up*.48f-x*(length*.46f);
            var b=a+x*(length*.92f);
            var v=z*.51f;
            g.Quad(a-v,b-v,b+v,a+v,color);
            if(lod!=Close)return;
            for(int i=0;i<12;i++)
            {
                var r=Hash(seed+(uint)i);
                var at=Vector3.Lerp(a,b,(i+.5f)/12)+v*((r%21-10f)*.073f);
                g.Blob(at,new Vector3(.28f,.18f,.25f),i%4==0?C(0xffdea0):color,r);
            }
        }

        static void GardenLife(Geo g,Vector3 p,Vector3 x,Vector3 z,Planting site,uint seed,int lod)
        {
            if(!ClearTable(site,p,x,z))return;
            switch((seed>>18)%7)
            {
                case 0:case 1: FlowerBed(g,p,x,3.75f,seed,lod);return;
                case 2: Parasol(g,p,x,z,seed,lod);return;
            }
            var up=Vector3.up;
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            var seat=p+up*.55f;
            g.Box(seat,new Vector3(2.9f,.16f,.67f),Copper,yaw);
            g.Box(seat-z*.31f+up*.41f,new Vector3(2.9f,.5f,.14f),Copper,yaw);
            if(lod!=Close)return;
            for(int k=-1;k<=1;k+=2){
                g.Box(p+up*.27f+x*(k*1.17f),new Vector3(.16f,.54f,.51f),Dark,yaw);
                if(k<0 || (seed&1)==1)Seated(g,seat+up*.09f+x*(k*.52f),z,x,seed+(uint)(k+1));
            }
        }
    }
}
