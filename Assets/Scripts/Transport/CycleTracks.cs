using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    // Both wheels and paint use the same right-hand offset in metres.
    public static class CycleTracks
    {
        internal const float Offset=4.89f;
        internal static readonly Color32 Green=C(0x387d70),White=C(0xe4ffea);
        internal static bool Active(in Tile t)=>t.kind==Kind.Road && t.design==5 && !t.mapped && t.Median==0 && t.land!=Land.Sea;

        static void Strip(Geo g,float left,float right,float near,float far,float y,Color32 color)
        {
            g.Quad(new Vector3(left,y,near),new Vector3(left,y,far),new Vector3(right,y,far),new Vector3(right,y,near),color);
        }

        internal static void Straight(Geo g,bool access)
        {
            float yaw=g.yaw;
            for(int side=0;side<2;side++){
                g.yaw=yaw+side*180;
                Strip(g,Offset-.79f,Offset+.79f,-8,8,.086f,Green);
                if(g.low)continue;
                Strip(g,Offset+.69f,Offset+.77f,-8,8,.107f,White);
                // Drainage breaks and dropped kerbs at access drives.
                if(!access){
                    for(int k=-1;k<=1;k++){
                        g.Box(3.95f,.124f,k*5,.21f,.15f,4.32f,C(0xe4dcc3));
                        g.Box(3.95f,.207f,k*5+1.78f,.16f,.02f,.24f,C(0xffc440));
                    }
                }
                var a=new Vector3(Offset,.113f,1.34f);
                g.Beam(a,a-Vector3.forward*.97f,.09f,White);
                for(int s=-1;s<=1;s+=2)
                    g.Beam(a,a+new Vector3(.32f*s,0,-.38f),.095f,White);
            }
            g.yaw=yaw;
        }

        internal static void Crossing(Geo g,bool across)
        {
            for(int s=-1;s<=1;s+=2){
                float x=Offset*s;
                Strip(g,x-.79f,x+.79f,5.6f,8,.086f,Green);
            }
            if(g.low||!across)return;
            // Painted crossing at the mouth of the side road. Leave the
            // zebra strip uncovered and break before each corner.
            for(int k=-3;k<=3;k++)
                Strip(g,k-.32f,k+.32f,4.62f,5.12f,.108f,Green);
        }

#if UNITY_EDITOR
        public static void Verify(){
            void Check(bool ok,string reason){
                if(!ok)throw new System.InvalidOperationException("Cycle track check failed. "+reason);
            }
            var map=new Tile[Grid.Count];
            int id=Grid.Index(30,30);
            for(int k=-2;k<=2;k++)map[id+k*Grid.N]=new Tile{kind=Kind.Road,design=5};
            Vector3 At(int tile,int direction,float u,float offset,bool bike=false){
                Curves.Sample(map,tile,direction,direction,u,offset,out var p,out _,bike);
                return p;
            }
            Check(Catalog.LastDesign(Kind.Road)>=5 && Streets.CurbDirection(map,id)<0,"curb reservation");
            for(int d=0;d<=2;d+=2){
                int next=d==0?id+Grid.N:id-Grid.N;
                for(int k=0;k<=12;k++){
                    var a=At(id,d,k/12f,Offset,true);
                    Check(Vector3.Distance(a,At(id,d,k/12f,1.74f))>2.9f,"vehicle clearance");
                    Check(Vector3.Distance(a,At(id,d,k/12f,Offset))>1.32f,"footway clearance");
                }
                Check(Vector3.Distance(At(id,d,1,Offset,true),At(next,d,0,Offset,true))<.002f,"lane join");
                map[next].design=0;
                Check(Vector3.Distance(At(id,d,1,Offset),At(next,d,0,Offset))<.002f,"sidewalk transition");
                map[next].design=5;
            }
            map[id].metroWorks=3;
            Check(!Active(map[id])&&Vector3.Distance(At(id,0,.5f,1.74f),At(id,0,.5f,Offset,true))>1.65f,"metro ramp clearance");
            map[id-Grid.N].metroWorks=2;
            map[id+Grid.N].metroWorks=1;
            for(int d=0;d<=2;d+=2){
                int delta=d==0?Grid.N:-Grid.N;
                foreach(float offset in new[]{1.74f,Offset}){
                    Check(Vector3.Distance(At(id-delta,d,1,offset),At(id,d,0,offset))<.002f,"portal approach");
                    Check(Vector3.Distance(At(id,d,1,offset),At(id+delta,d,0,offset))<.002f,"portal exit");
                }
            }
            RailNetwork.CheckCycleRoute(map,id+6);
            Debug.Log("Cycle track checks passed. Both directions, parking, lane joins, sidewalk and metro ramp clearance.");
        }
#endif
    }
}
