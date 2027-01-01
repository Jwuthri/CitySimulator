using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal int Conduits(int id){
            var net=networks[Tiles[id].group];
            return (net.Generation>0?1:0)|(net.Supply>0?2:0)|(net.WaterCoverage<100?4:0);
        }
    }

    public sealed partial class Mayor
    {
        readonly Geo seasonal=new Geo();
        Mesh festival,trench,performers;
        readonly System.Collections.Generic.List<int> stages=new();
        int lastBeat=-1;
        Material sections;
        CitySim artCity;
        int lastArea=-1,lastSurvey=-1,lastMode=-1;
        void ReleaseSeason(){
            if(festival)Destroy(festival);
            if(performers)Destroy(performers);
            ReleaseFireArt();
            if(trench)Destroy(trench);
            if(sections)Destroy(sections);
        }
        void SeasonView(){
            if(InsideView||distance>330||RegionActive)return;
            bool below=panel==Panel.Metro&&utilitySection;
            if(below&&ParisNetworks)return;
            if(traffic.Cutaway>=0&&!below)return;
            int cx=RoundToInt(focus.x/Size),cz=RoundToInt(focus.z/Size);
            int area=Index(cx,cz);
            int mode=below?2:localTime>=8&&localTime<19?1:0;
            if(!festival){
                performers=new Mesh{name="Park musicians"};performers.MarkDynamic();
                festival=new Mesh{name="Market day"};trench=new Mesh{name="Street section"};
                sections=new Material(Resources.Load<Shader>("MetroRail")){renderQueue=3019};
                sections.SetFloat("_Opacity",.96f);
            }
            if(artCity!=sim||lastArea!=area||lastMode!=mode||lastSurvey!=sim.Revision){
                stages.Clear();lastBeat=-1;artCity=sim;lastArea=area;lastMode=mode;lastSurvey=sim.Revision;
                seasonal.Clear();
                for(int z=Max(0,cz-6);z<=Min(N-1,cz+6);z++)
                for(int x=Max(0,cx-6);x<=Min(N-1,cx+6);x++){
                    int id=Index(x,z);ref var t=ref tiles[id];
                    if(below){
                        if(t.kind!=Kind.Road||t.land!=Land.Plain)continue;
                        if(x<N-1)Conduit(id,id+1);
                        if(z<N-1)Conduit(id,id+N);
                        continue;
                    }
                    if(t.mapped||t.kind!=Kind.Shops&&t.kind!=Kind.Park||t.build!=0||t.lotParent!=0||
                        t.Area!=1||t.parcel.Active||t.garden!=0||sim.Frontage(id)<0)continue;
                    seasonal.origin=Pos(x,z);seasonal.yaw=view.LotFacing(id,t);
                    if(t.kind==Kind.Park&&Citizen.HasPerformer(t)&&mode==1)stages.Add(id);
                    else if(t.kind==Kind.Shops&&t.level>0&&t.condition.closed==0&&t.condition.damage==0&&t.people>0)MarketDay(id,mode);
                }
                seasonal.Write(below?trench:festival);
            }
            var mesh=below?trench:festival;
            if(mesh.vertexCount>0)Graphics.DrawMesh(mesh,Matrix4x4.identity,below?sections:view.material,0,cam);
            if(stages.Count>0){
                int beat=FloorToInt((float)(traffic.CitySecond%3600)*4);
                if(beat!=lastBeat){
                    lastBeat=beat;seasonal.Clear();
                    foreach(int id in stages){
                        int audience=0;bool applause=false;
                        for(int j=0;j<traffic.Street.Count;j++){
                            ref var actor=ref traffic.Street.Items[j];
                            if(actor.VisitLot!=id)continue;
                            if(actor.Activity==StreetActivity.Applauding)applause=true;
                            if(actor.Activity==StreetActivity.Listening)audience++;
                        }
                        seasonal.yaw=view.LotFacing(id,tiles[id]);
                        seasonal.origin=Pos(id%N,id/N)+Quaternion.Euler(0,seasonal.yaw,0)*new Vector3(0,0,-.9f);
                        Busker(audience,applause,beat);
                    }
                    seasonal.Write(performers);
                }
                Graphics.DrawMesh(performers,Matrix4x4.identity,view.material,0,cam);
            }
            if(!below)DrawFireArt();
        }
        void Conduit(int i,int j){
            if(tiles[j].kind!=Kind.Road||tiles[j].land!=Land.Plain||tiles[i].group!=tiles[j].group)return;
            int mask=sim.Conduits(i);
            if((mask&3)==0)return;
            var a=Curves.Center(tiles,i);var b=Curves.Center(tiles,j);
            a.y=b.y=0;
            if((b-a).sqrMagnitude<1||(b-a).sqrMagnitude>32*32)return;
            var side=Vector3.Cross(Vector3.up,(b-a).normalized);
            void Run(float x,float y,float w,Color32 paint){
                var d=side*x+Vector3.up*y;
                seasonal.Beam(a+d,b+d,w,paint);
            }
            Run(0,-4.25f,3.9f,C(0x473933));
            for(int h=-1;h<=1;h+=2){
                Run(h*1.82f,-1.85f,.82f,C(0x966b54));
                Run(h*1.82f,-1.16f,.73f,C(0xbb9468));
                Run(h*1.82f,-.58f,.42f,C(0x566063));
            }
            if((mask&1)!=0)Run(-.65f,-1.17f,.35f,C(0xffb133,195));
            if((mask&2)!=0)Run(.59f,-1.8f,.61f,C((mask&4)!=0?0xf35349:0x27c8ff,150));
            if((mask&4)!=0)seasonal.Cylinder(a+Vector3.down*.75f,.62f,.24f,C(0xff5047,220),10);
            seasonal.Cylinder(a+Vector3.down*2.16f,.51f,1.4f,C(0x929ea3),8);
        }
        void MarketDay(int id,int mode){
            var g=seasonal;
            var paint=C((wallet.Day/90%4) switch{0=>0x37887a,1=>0xda5154,2=>0xe98732,_=>0x478abe});
            var wood=C(0x976441);
            for(int s=-1;s<=1;s+=2)g.Box(4.1f+s*1.55f,1.49f,-7.3f,.08f,2.94f,.08f,wood);
            for(int i=0;i<9;i++){
                float x=2.7f+i*.35f;
                g.Cylinder(new Vector3(x,2.45f+.16f*Abs(i-4)/4,-7.3f),.03f,.35f,i%2==0?paint:C(0xffed9c,180),4,.155f);
            }
            if(mode==0||(id+wallet.Day/7)%3!=0)return;
            for(int i=0;i<7;i++)g.Box(2.75f+i*.45f,2.32f,-7.28f,.45f,.15f,1.36f,i%2==0?paint:C(0xfff6dc));
            g.Box(4.1f,.54f,-7.48f,2.85f,.88f,.76f,wood);
            for(int i=0;i<12;i++)g.Cylinder(new Vector3(2.9f+.215f*i,.98f,-7.52f),.126f,.22f,
                C(i<4?0xffba36:i<8?0xd9412c:0x96be57),6,.084f);
        }
        void Busker(int audience,bool applause,int beat){
            float bow=applause?.23f:0;
            var g=seasonal;
            var ink=C(0x27354a);var coat=C(0xae4838);var gold=C(0xffcb61);
            for(int s=-1;s<=1;s+=2){
                g.Beam(new Vector3(2+s*.16f,.12f,-7),new Vector3(2,.88f,-7),.16f,ink);
                float strum=s<0?.16f*Sin(beat*(audience>0?.91f:.45f)):0;
                var hand=new Vector3(2+s*.29f,1.08f+s*.16f+strum,-7.39f);
                if(applause&&s>0)hand=new Vector3(2.45f,1.83f,-7.24f);
                g.Beam(new Vector3(2+s*.23f,1.41f,-7),hand,.145f,coat);
                g.Blob(hand,Vector3.one*.092f,C(0xc9875b),19u);
            }
            g.Box(2,1.11f,-7,.49f,.65f,.31f,coat);
            g.Cylinder(new Vector3(2,1.44f-bow*.44f,-7-bow),.18f,.34f,C(0xc9875b));
            g.Cylinder(new Vector3(2,1.75f-bow*.44f,-7-bow),.29f,.06f,ink);
            g.Cylinder(new Vector3(2,1.8f-bow*.44f,-7-bow),.2f,.15f,ink);
            g.Blob(new Vector3(1.87f,1,-7.31f),new Vector3(.28f,.34f,.11f),gold,9);
            g.Beam(new Vector3(1.9f,1,-7.35f),new Vector3(2.82f,1.57f,-7.35f),.12f,ink);
            g.Box(2,.14f,-7.72f,1.3f,.12f,.43f,ink);
        }
    }
}
