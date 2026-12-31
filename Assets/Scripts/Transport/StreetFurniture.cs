using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    public static partial class Streets
    {
        // A single reserved strip between the existing bed and furniture bay.
        // Draw in the pavement frame. Its X axis points away from traffic.
        static void PavementDetail(Geo g,PavementProps props){
            uint k=props.key;
            var dark=C(0x283233);
            var zinc=C(0x83908f);
            var enamel=C((k&32)==0?0x2e514a:0x25435a);
            float x=6.78f;
            var tileOrigin=g.origin;
            if(props.fitting!=0)g.origin=g.WorldPoint(new Vector3(0,0,props.FittingZ));
            switch(props.fitting){
                case 1:{
                    // Bicycle leaned against a Sheffield stand.
                    for(int side=-1;side<=1;side+=2){
                        g.Box(x,.45f,side*.35f,.057f,.78f,.057f,zinc);
                        g.Cylinder(new Vector3(x,.055f,side*.35f),.087f,.05f,Metal,7);
                    }
                    g.Box(x,.842f,0,.057f,.058f,.756f,zinc);
                    var saved=g.origin;
                    g.origin=g.WorldPoint(new Vector3(x-.143f,.055f,0));
                    CycleModel.Build(g,(int)(k%8),true);
                    g.origin=saved;
                    break;
                }
                case 2:{
                    // Post collection box with a lift-up flap, enamel insert and feet.
                    var paint=C((k&256)==0?0x315067:0x884638);
                    for(int j=-1;j<=1;j+=2)g.Box(x,.24f,j*.22f,.32f,.37f,.069f,dark);
                    g.Box(x,.81f,0,.48f,.87f,.69f,paint);
                    g.Box(x,1.25f,0,.53f,.083f,.74f,ShadeMetal(paint));
                    g.Box(x-.247f,1.097f,0,.04f,.095f,.47f,dark);
                    g.Box(x-.298f,1.16f,0,.138f,.045f,.52f,paint);
                    g.Box(x-.247f,.763f,0,.03f,.29f,.24f,Line);
                    for(int i=0;i<3;i++)g.Box(x-.265f,.835f-i*.047f,0,.015f,.018f,.173f,Metal);
                    break;
                }
                case 3:{
                    // Utility cabinet on a short concrete pad.
                    g.Box(x,.133f,0,.62f,.15f,1.24f,C(0x938e82));
                    g.Box(x,.676f,0,.45f,.95f,1.1f,enamel);
                    g.Box(x,1.167f,0,.51f,.072f,1.16f,dark);
                    g.Box(x-.23f,.67f,0,.028f,.905f,.021f,dark);
                    for(int s=-1;s<=1;s+=2){
                        g.Box(x-.241f,.788f,s*.065f,.034f,.14f,.031f,zinc);
                        for(int j=0;j<4;j++)
                            g.Box(x-.234f,.308f+.054f*j,s*.276f,.033f,.022f,.374f,dark);
                    }
                    g.Box(x-.231f,.973f,-.31f,.031f,.092f,.16f,C(0xdeaf4a));
                    break;
                }
                case 4:{
                    // A glazed neighbourhood notice case, facing the clear footway.
                    for(int s=-1;s<=1;s+=2)g.Box(x,.98f,s*.604f,.076f,1.86f,.072f,enamel);
                    g.Box(x,1.44f,0,.139f,1.16f,1.24f,enamel);
                    g.Box(x,2.047f,0,.326f,.086f,1.42f,dark);
                    g.Box(x-.076f,1.44f,0,.024f,.993f,1.09f,C(0x514b40));
                    for(int j=0;j<3;j++){
                        float dz=(j-1)*.342f;
                        g.Box(x-.098f,1.52f,dz,.02f,.62f,.313f,j==0?C(0xb85e42):j==1?C(0xe4dcc1):C(0x47737b));
                        for(int i=0;i<3;i++)
                            g.Box(x-.115f,1.672f-.078f*i,dz,.014f,i==0?.048f:.018f,.215f-i*.025f,j==1?Metal:Line);
                    }
                    break;
                }
                case 5:{
                    // Timber tubs are narrower than the clear pedestrian strip.
                    for(int side=-1;side<=1;side+=2){
                        var basePt=new Vector3(x,.062f,side*.416f);
                        g.Cylinder(basePt,.266f,.479f,C(0x85523d),9,.343f);
                        g.Cylinder(basePt+Vector3.up*.434f,.367f,.083f,C(0xa47258),9);
                        g.Cylinder(basePt+Vector3.up*.509f,.306f,.017f,dark,9);
                        MappedArt.Tuft(g,basePt+Vector3.up*.504f,.618f,k+(uint)(side+1),true);
                    }
                    break;
                }
            }
            g.origin=tileOrigin;
            if(!props.verge)return;
            // Flush utility covers, kerb joints and a few drifts of leaf litter.
            if((k>>8)%3==0){
                float z=props.offset*.61f;
                Flat(g,4.55f,z-.312f,5.14f,z+.312f,.072f,C(0x424b4a));
                Flat(g,4.581f,z-.28f,5.108f,z+.28f,.076f,C(0x73746f));
                for(int v=0;v<4;v++)Flat(g,4.654f,z-.184f+v*.116f,5.026f,z-.158f+v*.116f,.083f,dark);
            }
            for(int j=0;j<8;j++){
                float z=-7+(k%7)*.056f+2*j;
                Flat(g,3.61f,z,3.831f,z+.023f,.185f,C(0x7e7869));
            }
            if(!props.bed)return;
            for(int j=0;j<13;j++){
                uint code=Hash(k+(uint)(37*j));
                float z=props.offset+((code&63)-31f)*.059f;
                var p=new Vector3(3.536f-((code>>8)%9)*.027f,Surface+.009f,z);
                float a=(code%37)*.34f;
                var d=new Vector3(Cos(a),0,Sin(a))*.069f;
                var w=new Vector3(-d.z,0,d.x)*.46f;
                g.Quad(p-d,p+w,p+d,p-w,C((code&8)==0?0x84613b:0x67603c));
            }
        }

        static Color32 ShadeMetal(Color32 paint)=>Color32.Lerp(paint,C(0x252d31),.26f);
    }
}
