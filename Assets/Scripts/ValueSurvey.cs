using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Primary address + use + raw value. Invalidate on replacement even if the new use matches.
        [Serializable] sealed class ValueBase { public int day;public int[] entries; }
        readonly Dictionary<int,int> priorValues=new();
        int valueDay=-1,valueMode;
        bool holdNoise;
        static readonly string[] valueModes={"Actual","Relative","Change"};
        static readonly string[] RankLabels={"D1–2","D3–4","D5–6","D7–8","D9–10"};
        static readonly string[] ChangeLabels={"≤ −10","−9 to −1","Same","+1 to +9","≥ +10"};
        readonly Dictionary<Kind,int[]> cohorts=new();
        readonly Dictionary<int,int> noisePoints=new();
        readonly List<int> hatchLots=new();
        bool OccupiedValue(int id,Tile t)=>t.lotParent==0&&Zoned(t.kind)&&t.build==0&&!Catalog.ForSale(t)&&
            (t.kind==Kind.Homes?t.people:Catalog.FilledJobs(t))>0;
        bool ProtectedValue(int id,Tile t)=>t.mapped||t.retainShell||t.district.historic||Bay.Protected(id)||Architecture.RegionalHome(t,Bay.World);
        void RecordValues(){
            priorValues.Clear();valueDay=wallet.Day;cityEdits++;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(OccupiedValue(id,t))priorValues[id]=(int)t.kind*128+Clamp(t.value,0,100);
            }
            valueMode=2;RefreshMap();
        }
        ValueBase SaveValues(){
            if(valueDay<0)return null;
            int[] entries=new int[priorValues.Count*2];int i=0;
            foreach(var pair in priorValues){entries[i++]=pair.Key;entries[i++]=pair.Value;}
            return new ValueBase{entries=entries,day=valueDay};
        }
        void LoadValues(ValueBase saved){
            priorValues.Clear();valueDay=-1;valueMode=finderKind=0;holdNoise=false;
            if(saved?.entries==null||saved.day<0||saved.day>wallet.Day||saved.entries.Length>2*Count)return;
            valueDay=saved.day;
            for(int i=0;i+1<saved.entries.Length;i+=2){
                int id=saved.entries[i],n=saved.entries[i+1];
                if((uint)id<Count&&n/128==(int)tiles[id].kind&&n%128<=100)priorValues[id]=n;
            }
        }
        void RankValues(){
            cohorts.Clear();noisePoints.Clear();hatchLots.Clear();
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);var t=tiles[id];
                if(!Zoned(t.kind)||t.lotParent!=0)continue;
                if(OccupiedValue(id,t)){
                    if(!cohorts.TryGetValue(t.kind,out var bins))cohorts[t.kind]=bins=new int[102];
                    bins[Clamp(t.value,0,100)]++;
                }
                if(holdNoise&&t.kind==Kind.Homes){
                    ExposureReading.NoiseAt(tiles,N,id,out int roads,out int works,out int rail);
                    noisePoints[id]=Min(100,roads+works+rail);
                }
                if(holdNoise?!noisePoints.ContainsKey(id):valueMode!=0&&(!OccupiedValue(id,t)||valueMode==2&&!priorValues.ContainsKey(id)))
                    hatchLots.Add(id);
            }
            foreach(var b in cohorts.Values)for(int i=1;i<=101;i++)b[i]+=b[i-1];
        }
        // Strictly lower count gives identical scores the same decile.
        static int Decile(int[] b,int score)=>1+(score<=0?0:(int)(10L*b[Min(100,score)-1]/Max(1,b[101])));
        int ValueBand(int id,Tile t,out string reading){
            reading="No sample";
            if(holdNoise){
                if(!noisePoints.TryGetValue(id,out int noise))return -1;
                reading=noise+" noise pts";return BandIndex(noise);
            }
            if(valueMode==0){reading=t.value+" / 100";return BandIndex(t.value);}
            if(!OccupiedValue(id,t))return -1;
            if(valueMode==1){
                if(!cohorts.TryGetValue(t.kind,out var b))return -1;
                int d=Decile(b,t.value);reading="D"+d+" · "+t.value+"/100";return (d-1)/2;
            }
            if(!priorValues.TryGetValue(id,out int n))return -1;
            int delta=t.value-n%128;reading=WatchSigned(delta)+" · "+t.value+"/100";
            return delta<=-10?0:delta<0?1:delta==0?2:delta<10?3:4;
        }
        Color32 ValueInk(int id,Tile t){
            if(t.kind==Kind.Road||valueMode!=0&&!Zoned(t.kind))return default;
            int band=ValueBand(id,t,out _);
            return band<0?Solid(0x656f7d,168):MapColor((holdNoise?PollutionScale:ValueScale)[band],t);
        }
        string ValueReading(int id,Tile t){ValueBand(id,t,out string reading);return reading;}
        string ValueSource(int id,Tile t){
            string tag=ProtectedValue(id,t)?"Protected · ":"";
            return tag+(valueMode==1&&!holdNoise&&cohorts.TryGetValue(t.kind,out var b)?
                $"{Names[(int)t.kind]} · {b[101]:N0} citywide":Location(id)+" · Day "+wallet.Day);
        }
        string ValueSummary()=>valueMode==0?layerSummary??"Raw points":valueMode==1?"Citywide by use · Day "+wallet.Day:
            valueDay<0?"Record a baseline first":$"Day {valueDay} to {wallet.Day} · points";
        void ValueControls(){
            const float x=384,y=100;
            Card(R(x,y,386,153));
            for(int i=0;i<3;i++)if(LotTab(R(x+10+i*123,y+10,119,34),valueModes[i],valueMode==i)){
                valueMode=i;RefreshMap();
            }
            if(Button(R(x+10,y+52,180,34),valueDay<0?"Record baseline":"Replace day "+valueDay))RecordValues();
            var r=R(x+196,y+52,176,34);
            LotTab(r,"Hold for noise",holdNoise);
            bool held=r.Contains(mouseUI)&&Input.GetMouseButton(0);
            if(held!=holdNoise){holdNoise=held;RefreshMap();}
            Txt(R(x+14,y+91,360,24),holdNoise?"Estimated noise at homes":valueMode==1?"D1–10 · occupied lots of the same use":ValueSummary(),13,White,true);
            Txt(R(x+14,y+116,360,24),"///  No sample    ·    Hover for protection and score",13,Pearl);
        }
        void HatchValues(){
            if(Event.current.type!=EventType.Repaint||hatchLots.Count==0)return;
            int count=0;
            foreach(int id in hatchLots){
                var p=cam.WorldToScreenPoint(SearchPosition(id));
                if(p.z<=0||p.x<0||p.x>Screen.width||p.y<0||p.y>Screen.height)continue;
                var at=new Vector2(p.x/scale,H-p.y/scale);
                for(int i=-1;i<=1;i++)DesignLine(at+new Vector2(i*5-3,5),at+new Vector2(i*5+3,-5),2,Pearl);
                if(++count==300)break;
            }
        }
    }
}
