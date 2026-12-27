using UnityEngine;
using static Haven.Geo;
using static Haven.Grid;
using static UnityEngine.Mathf;
using System.Collections.Generic;

namespace Haven
{
    // Four contiguous park plots share one fairground. Clear any corner to
    // revert the remaining park plots to neighborhood gardens.
    public sealed class Fair
    {
        readonly int[] owners=new int[Count];
        readonly List<Vector3> hubs=new List<Vector3>();
        readonly Mesh rim,redCar,blueCar;
        static readonly Color32 Snow=C(0xfffcf0), Red=C(0xed543b), Teal=C(0x22859a), Brass=C(0xffae42,124);
        const int Cabins=16;
        const float radius=12.5f;
        static Vector3 Point(int i,float r,float z=0)
        {
            float a=i*(PI*2/Cabins);
            return new Vector3(Cos(a)*r,Sin(a)*r,z);
        }
        public Fair()
        {
            var g=new Geo();
            for(int i=0;i<Cabins;i++){
                for(int sign=-1;sign<=1;sign+=2){
                    float z=sign*1.34f;
                    g.Beam(Point(i,radius,z),Point(i+1,radius,z),.32f,Snow);
                    g.Beam(Point(i,radius-1,z),Point(i+1,radius-1,z),.18f,Red);
                    g.Beam(Point(i,radius,z),Point(i+1,radius-1,z),.125f,Red);
                    g.Beam(Point(i,radius,z),Point(0,0,z),.115f,Snow);
                    g.Box(Point(i,radius,z),Vector3.one*.44f,Brass);
                }
                g.Beam(Point(i,radius,1.4f),Point(i,radius,-1.4f),.17f,Red);
            }
            rim=g.Bake();
            Mesh Car(Color32 c){
                g.Clear();
                g.Box(0,-2.11f,0,2.08f,.8f,2.1f,c);
                g.Box(0,-1.29f,0,1.91f,.94f,1.97f,C(0x245e73,124));
                g.Box(0,-.72f,0,2.16f,.24f,2.14f,Snow);
                g.Box(0,-.37f,0,.24f,.76f,.32f,Red);
                for(int j=-1;j<=1;j+=2)g.Box(j*.46f,-1.23f,0,.09f,1,2.05f,Snow);
                return g.Bake();
            }
            redCar=Car(Red);blueCar=Car(Teal);
        }
        public void Dispose(){
            Object.Destroy(rim);Object.Destroy(redCar);Object.Destroy(blueCar);
        }
        public void Update(Tile[] map)
        {
            System.Array.Clear(owners,0,owners.Length);hubs.Clear();
            for(int z=0;z<N-1;z++)for(int x=0;x<N-1;x++){
                int i=Index(x,z);
                if(!Ready(map[i])||!Ready(map[i+1])||!Ready(map[i+N])||!Ready(map[i+N+1]))continue;
                if(owners[i]!=0||owners[i+1]!=0||owners[i+N]!=0||owners[i+N+1]!=0)continue;
                owners[i]=owners[i+1]=owners[i+N]=owners[i+N+1]=i+1;
                hubs.Add(Pos(x,z)+new Vector3(8,16.6f,9));
            }
        }
        static bool Ready(Tile t)=>t.kind==Kind.Park && t.lotParent==0 && t.Area==1 && (t.design==0||t.design==2) && t.build==0;
        public bool Has(int i)=>owners[i]!=0;
        public void Draw(Geo g,int i)
        {
            if(owners[i]!=i+1)return;
            g.origin+=new Vector3(8,0,8);
            g.Box(0,.047f,0,31.93f,.19f,31.93f,C(0xe6cfac));
            g.Box(0,.2f,1,11,.2f,13,C(0xb47a54));
            for(int s=-1;s<=1;s+=2){
                g.Beam(new Vector3(0,16.6f,1+s*2.3f),new Vector3(-4.65f,.3f,1+s*3.63f),.64f,Teal);
                g.Beam(new Vector3(0,16.6f,1+s*2.3f),new Vector3(4.65f,.3f,1+s*3.63f),.64f,Teal);
                g.Box(0,16.6f,1+s*2.44f,2.4f,2.4f,.6f,Red,0);
                g.Box(0,16.6f,1+s*2.8f,1.2f,1.2f,.3f,Brass);
                for(int j=-1;j<=1;j+=2){
                    g.Box(s*10,.25f,j*11,5,.24f,4,C(0xc69775));
                    g.Box(s*10,1.03f,j*11,3.72f,1.44f,2.9f,Snow);
                    g.Box(s*10,2.23f,j*11,3.57f,1.3f,2.76f,C(0x344652,153));
                    for(int k=0;k<7;k++)g.Box(s*10+(k-3)*.63f,3,j*11,.63f,.55f,3.8f,k%2==0?(s==j?Red:Teal):Snow);
                    g.Tree(new Vector3(s*14,.2f,j*13),6.7f,i+j+s);
                    g.Tree(new Vector3(s*14,.2f,j*7),5.1f,i+3*j+s);
                    var bed=new Vector3(s*4,.143f,j*13);
                    if(g.low)g.Box(bed+Vector3.up*.33f,new Vector3(4,.66f,1.89f),C(0x599456));
                    else{
                        MappedArt.HedgeRow(g,bed,4,.75f,1.39f,(uint)(i+s*5+j));
                        for(int k=-2;k<=2;k++)
                            MappedArt.Tuft(g,bed+new Vector3(k*.744f,0,-j*.878f),.56f,(uint)(i+32+k+j*7),true);
                    }
                    g.Cylinder(new Vector3(s*5,.15f,j*9),.1f,4,C(0x375161));
                    g.Box(s*5,4.28f,j*9,.61f,.78f,.61f,C(0xffdb9a,250));
                }
            }
            g.Box(0,16.6f,1,1.55f,1.55f,5.2f,Teal);
        }
        public void Animate(Material mat,Camera cam,float phase)
        {
            Quaternion spin=Quaternion.AngleAxis(phase,Vector3.forward);
            foreach(Vector3 hub in hubs){
                if((cam.transform.position-hub).sqrMagnitude>1800*1800)continue;
                Graphics.DrawMesh(rim,hub,spin,mat,0,cam);
                for(int i=0;i<Cabins;i++)
                    Graphics.DrawMesh((i&1)==0?redCar:blueCar,hub+spin*Point(i,radius),Quaternion.identity,mat,0,cam);
            }
        }
    }
}
