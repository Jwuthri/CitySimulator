using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        static Snapshot Crossbay()
        {
            int world=Bay.World;
            bool delta=Bay.Delta;
            try
            {
                Bay.World=0; Bay.Delta=false;
                Tile[] map=Bay.Generate(false);
                var state=new CityState{Money=185000,Tax=10,Filters=true,Awards=7};
                void Street(int x,int z,int u,int v)
                {
                    int count=Abs(u-x)+Abs(v-z);
                    for(int j=0;j<=count;j++){
                        ref var t=ref map[Index(x+(u-x)*j/count,z+(v-z)*j/count)];
                        t.kind=Kind.Road;t.level=1;
                    }
                }
                void Block(int x,int z,int width,int depth)
                {
                    for(int i=0;i<=width;i+=4)Street(x+i,z,x+i,z+depth);
                    for(int j=0;j<=depth;j+=4)Street(x,z+j,x+width,z+j);
                }
                // Garden suburb, two banks of the central station district,
                // then a lower waterfront and a cluster of eastern offices.
                Block(24,52,12,12);
                Block(48,54,12,12);
                Block(73,54,8,12);
                Block(94,50,12,12);
                Street(36,56,52,56);Street(36,60,52,60);
                Street(48,58,106,58);
                Street(56,66,77,66);
                Street(81,54,94,54);
                Street(41,56,41,60);Street(87,54,87,58);

                var arc=new List<int>();
                void Greenway(int x,int z,int cx,int cz,int u,int v)
                {
                    int a=Index(x,z),control=Index(cx,cz),b=Index(u,v);
                    arc.Clear();
                    if(!Curves.Plan(map,a,control,b,arc,out _))return;
                    foreach(int i in arc)if(map[i].land!=Land.Plain)return;
                    Curves.Apply(map,arc,a,control,b);
                }
                Greenway(28,64,36,75,48,66);
                Greenway(81,62,87,69,94,62);
                Greenway(36,52,42,48,48,54);

                void Utility(int x,int z,Kind k,int design=2)
                {
                    int i=Index(x,z);
                    if(map[i].kind==Kind.Empty&&map[i].land==Land.Plain&&!Curves.Reserved(map,i))
                        map[i]=new Tile{kind=k,level=1,design=design};
                }
                Utility(25,53,Kind.Water,3);Utility(105,61,Kind.Water,3);
                Utility(59,65,Kind.Power,3);Utility(105,51,Kind.Power,3);
                Utility(29,57,Kind.School,3);Utility(51,59,Kind.School,3);
                Utility(74,60,Kind.School,2);
                Utility(33,59,Kind.Clinic,3);Utility(55,57,Kind.Clinic,3);Utility(78,57,Kind.Clinic,3);
                Utility(31,55,Kind.Park,2);Utility(27,61,Kind.Park,3);
                Utility(35,63,Kind.Park);Utility(99,55,Kind.Park,3);
                for(int z=54;z<=65;z++){
                    Utility(61,z,Kind.Park,1);Utility(72,z,Kind.Park,1);
                }
                for(int z=55;z<58;z++)for(int x=42;x<46;x++)
                    if(z==55||z==57)Utility(x,z,Kind.Park,1);

                // A courtyard, a small forecourt and two side wings. Keep
                // the surrounding streets open for curbside overflow.
                void Campus(int x,int z,bool housing)
                {
                    var box=new Footprint(x,z,3,3);
                    for(int n=0;n<box.Area;n++){
                        int j=box.Cell(n);
                        if(map[j].land!=Land.Plain||map[j].kind!=Kind.Empty||Curves.Reserved(map,j))return;
                    }
                    var w=new WingPlan{site=new SiteGrid{floors=1,parkingAngle=1}};
                    w[0]=new BuildingWing(0,10,16,6,7);
                    w[1]=new BuildingWing(0,4,6,6,4);
                    w[2]=new BuildingWing(10,4,6,6,5);
                    for(int u=0;u<16;u++)for(int v=0;v<4;v++)
                        w.site[u,v]=u<7||u>8?SiteUse.Parking:SiteUse.Paving;
                    for(int v=4;v<10;v++){w.site[7,v]=SiteUse.Paving;w.site[8,v]=SiteUse.Paving;}
                    var tile=box.SizeTile(new Tile{kind=housing?Kind.Homes:Kind.Shops,level=4,
                        age=110,income=2,design=housing?4:2,wings=w},box.Address);
                    if(housing){tile.people=Catalog.Capacity(tile)*82/100;state.MonthStartPopulation+=tile.people;}
                    box.Place(map,box.Address,tile);
                }
                Campus(53,59,true);
                Campus(95,55,false);
                Campus(99,59,false);

                bool Front(int i)=>map[i-1].kind==Kind.Road||map[i+1].kind==Kind.Road||
                    map[i-N].kind==Kind.Road||map[i+N].kind==Kind.Road;
                for(int z=49;z<=67;z++)
                for(int x=23;x<=107;x++){
                    int i=Index(x,z);
                    if(map[i].kind!=Kind.Empty||map[i].land!=Land.Plain||!Front(i)||Curves.Reserved(map,i))continue;
                    uint hash=Geo.Hash((uint)i+401u);
                    if(hash%11==0)continue;
                    int h=(int)(hash>>14);
                    Tile t=new Tile{age=25+h%118,income=1+h%3};
                    if(x<=37){
                        t.kind=Kind.Homes;
                        bool center=x>=27&&x<=35&&z>=54&&z<=62;
                        t.level=center?2+h%3:1+h%2;
                        t.design=center?(h%5==0?3:2):h%2;
                    }else if(x>=93){
                        bool dock=z<=53&&x>=101;
                        int radius=Abs(x-99)+Abs(z-57);
                        t.kind=dock?Kind.Industry:Kind.Shops;
                        t.level=dock?2:Clamp(5-radius/3-h%2,1,5);
                        t.design=dock?2:radius<=5?2:h%3==0?3:1;
                    }else if(x>=47&&x<=60||x>=73&&x<=82){
                        bool core=Abs(z-58)<5;
                        t.kind=Kind.Homes;
                        t.level=core?2+h%3:1+h%2;
                        t.design=core&&h%3==0?4:h%2==0?2:1;
                        if(h%9==0)t=new Tile{kind=Kind.Park,level=1,design=2};
                    }else continue;
                    if(t.kind==Kind.Homes){
                        t.people=Max(1,Catalog.Capacity(t)*(80+h%19)/100);
                        state.MonthStartPopulation+=t.people;
                    }
                    map[i]=t;
                }

                // Leave an actual two-block promenade between platforms.
                // The outer districts lie beyond the regional walking radius.
                var bus=new BusLine{stops=new[]{Index(24,56),Index(30,56),Index(36,56),
                    Index(50,56),Index(52,58),Index(50,60),Index(35,60),Index(29,60),Index(24,60)}};
                var trains=new RailLine[RailNetwork.LineCount];
                trains[RailNetwork.Modes]=new RailLine{minutes=4,stops=new[]{Index(54,58),Index(77,58)}};
                var metro=new MetroLine{stops=new[]{Index(79,58),Index(87,54),Index(96,54),Index(100,58),Index(104,58)}};
                return new Snapshot{city="Crossbay",world=0,delta=false,tiles=map,state=state,
                    lines=new[]{bus},railLines=trains,subway=new[]{metro},focus=Pos(65,58)+Vector3.up*12,
                    angle=-19,tilt=38,distance=675,clock=10.5f,localTime=7.78f};
            }
            finally{Bay.World=world;Bay.Delta=delta;}
        }
    }
}
