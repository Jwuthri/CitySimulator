using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class DistrictLife
    {
        sealed class Block {
            internal float parking,charge,cabs,delivery,twoWheel,retail,visits,meter,toll,commute,orders;
            internal Vector3 taxi;
        }
        readonly Block[] blocks=new Block[16384];
        internal bool Orders(Vector3 p)=>blocks[Cell(p)].orders>.1f;
        internal float Foot(Vector3 p)=>blocks[Cell(p)].visits;
        internal float Capacity(int e){
            ref var s=ref graph.spans[e>>1];
            var r=rules[e>>1];
            return r.lanes>0?Clamp(r.lanes/(r.allowed==0&&s.oneWay==0?2f:1f),.65f,3):Clamp(s.half/3,.5f,2);
        }
        internal float Volume(int e){
            var p=graph.Origin(e);
            var b=blocks[Cell(p)];
            float state=State(e) switch {1=>.8f,3=>1.28f,4=>1.65f,5=>2,6=>0,_=>1};
            return state*(holiday?.78f:1)*Clamp(1+.34f*b.visits+.12f*b.parking+.14f*b.cabs+b.toll,.6f,2.4f);
        }
        static void Spread(Vector3 p,int radius,Action<int,float> put){
            int n=Cell(p),u=n%128,v=n/128;
            for(int y=Max(0,v-radius);y<=Min(127,v+radius);y++)
            for(int x=Max(0,u-radius);x<=Min(127,u+radius);x++){
                float d=((x-u)*(x-u)+(y-v)*(y-v))/(float)(radius*radius);
                if(d<1)put(x+128*y,1-d);
            }
        }
        void Prepare(){
            for(int j=0;j<blocks.Length;j++)blocks[j]=new Block();
            foreach(var list in props)if(list!=null)foreach(var s in list){
                if((s.kind<15&&s.kind!=8)||s.kind==17)continue;
                if(city==11&&s.kind==15)samples.Add(new Profile{p=s.p});
                Spread(s.p,3,(idx,w)=>{
                    var b=blocks[idx];
                    switch(s.kind){
                        case 8:case 16:b.parking+=w*Min(.6f,.14f+s.cap*.001f);break;
                        case 18:b.charge+=w*.4f;break;
                        case 19:b.cabs+=w*.5f;break;
                        case 20:b.twoWheel+=w*.32f;break;
                        case 21:b.delivery+=w*.5f;break;
                    }
                });
            }
            if(city==6)foreach(var r in samples)
                Spread(r.p,2,(idx,w)=>blocks[idx].meter+=w*r.id/850);
        }
        internal int rate,slot,revision;
        bool morning,evening,day;
        internal void Update(DateTimeOffset t,LiveAtlas atlas){
            int weekday=((int)t.DayOfWeek+6)%7;
            int h=t.Hour;
            slot=weekday*48+h*2+t.Minute/30;
            Calendar(t);
            morning=!holiday&&!holiday&&weekday<5&&h>=6&&h<=10;evening=!holiday&&weekday<5&&h>=16&&h<=20;
            day=h>=8&&h<19;
            open=0;revision++;
            for(int i=0;i<blocks.Length;i++){
                var b=blocks[i];b.orders=b.retail=b.toll=0;
                if(city==7){b.cabs=0;b.taxi=Vector3.zero;}
                var p=new Vector3(i%128*64+24,0,i/128*64+24);
                float residents=Clamp01(atlas.People(p)/27000f);
                float work=jobs[i]/255f;
                b.commute=morning?work-residents:evening?residents-work:0;
                b.visits=day&&weekday<5?.68f*work:.22f*residents;
            }
            Activity(t);
            foreach(var shop in hours)if((shop.mask[slot>>3]&(1<<(slot&7)))!=0){
                open++;
                Spread(shop.p,2,(i,w)=>blocks[i].retail+=.075f*w);
            }
            foreach(var b in blocks)b.visits+=Min(1.8f,b.retail);
            if(city==8){
                int type=weekday==0?0:weekday<=3?1:weekday-2;
                int q=type*96+h*4+t.Minute/15;
                foreach(var row in samples)
                    Spread(row.p,4,(i,w)=>blocks[i].visits+=w*Min(4,row.values[q]/900f));
            }
            if(city==7)foreach(var row in samples){
                float v=row.values[h]/3900f;
                if(v==0)continue;
                Vector3 direction=(row.to-row.p).normalized;
                Spread(row.p,10,(i,w)=>{blocks[i].cabs+=v*w;blocks[i].taxi+=direction*(v*w);});
            }
            if(city==11){
                rate=h is >=1 and <6?0:weekday!=6&&h is >=6 and <10 or >=16 and <20?6:4;
                foreach(var row in samples)Spread(row.p,6,(i,w)=>blocks[i].toll=w*(rate==6?.3f:rate==4?.04f:-.19f));
            }
        }
        internal int Fleet(Vector3 p,int id,out bool scooter){
            var b=blocks[Cell(p)];
            float v=Geo.Hash((uint)id+81)%10000*.0001f;
            scooter=v<.012f+.09f*Clamp01(b.orders)+.078f*Clamp01(b.twoWheel);
            if(scooter)return 0;
            if((v-=(city==7?.058f:.032f)+.19f*Clamp01(b.cabs))<0)return 4;
            if((v-=.028f+.12f*Clamp01(b.charge))<0)return 5;
            if(day&&(v-=.045f+.06f*Clamp01(b.delivery+b.orders))<0)return 6;
            if(v<.04f+(day?.08f:0)+.08f*Clamp01(b.retail))return 7;
            return StreetVehicles.PrivateModel(id);
        }
        internal float Preference(int e,int model){
            var p=graph.Origin(e);var dir=graph.Dir(e);
            var b=blocks[Cell(p+dir*155)];
            float preference=.55f*b.commute+.08f*Min(2,b.parking);
            if(model==4)preference+=1.2f*Vector3.Dot(dir,blocks[Cell(p)].taxi.normalized);
            if(model>=6)preference+=.3f*Min(2,b.retail+b.delivery+b.orders);
            return preference;
        }
        internal readonly List<Matrix4x4> parked=new();
        internal readonly List<int> parallel=new();
        internal void Park(int k){
            ref var s=ref graph.spans[k];
            if(parked.Count>=360||s.underpass||s.y>.14f||s.length<12||s.half<5.06f||s.half>7||rules[k].limit>55||rules[k].allowed==2)return;
            var b=blocks[Cell(s.origin)];
            int tags=Features(k);
            if((tags&(Cycle|Express|Circle|Link|1024|64))!=0)return;
            bool signed=(tags&CurbLane)!=0;
            if(!signed&&b.parking==0&&b.meter==0)return;
            float chance=(signed?.43f:.11f)+.25f*Clamp01(b.parking)+.22f*Clamp01(b.visits)+.32f*Clamp01(b.meter)*(day?1:.35f);
            for(int e=k*2;e<=k*2+1;e++){
                if(!graph.CanDrive(e)||!Permitted(e))continue;
                Vector3 dir=graph.Dir(e);
                for(int j=0;6.5f+j*6<s.length-5;j++){
                    uint key=Geo.Hash((uint)(e*83+j));
                    if(Geo.Hash(key+(uint)(slot/2))%1000>chance*1000)continue;
                    var p=graph.Origin(e)+dir*(6.5f+j*6)+MappedStreets.Right(dir)*(graph.side*(s.half-1));
                    if(bays.Contains(MappedStreets.TileAt(p))||NoParking(k,p)||Crossing(p)||InBuilding(p))continue;
                    p.y=s.y+.01f;
                    if((tags&CurbLane)!=0&&j==0&&s.length>16&&key%4==0)parallel.Add(parked.Count);
                    parked.Add(Matrix4x4.TRS(p,Quaternion.LookRotation(dir),Vector3.one));
                    if(parked.Count>=360)return;
                }
            }
        }
    }
}
