using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        ParisCrime crime;
        Mesh crimeMesh;
        int crimeDistrict,crimeKind,paintedDistrict=-1,paintedKind;
        bool crimeAlerts;

        bool CrimeVisible=>sim.mobility?.crimeOpen==true&&!InteriorBar&&!Designing&&!LiveViewer&&panel==Panel.None&&
            tool==0&&!SearchExpanded&&!RegionActive&&!RidingParis&&inspectArea<0&&!hideUI&&!frozen&&
            !(CityBarVisible&&(dockMenu>=0||demandPinned));

        void DrawParisCrime(){
            if(!CrimeVisible||distance<500)return;
            int kind=crimeAlerts?-1:crimeKind;
            if(!crimeMesh||paintedDistrict!=crimeDistrict||paintedKind!=kind){
                if(!crimeMesh)crimeMesh=new Mesh{name="Paris · recorded crime"};
                crime.Paint(crimeMesh,kind,crimeDistrict);
                paintedDistrict=crimeDistrict;paintedKind=kind;
            }
            Graphics.DrawMesh(crimeMesh,Matrix4x4.identity,surveyInk,0,cam,0,null,ShadowCastingMode.Off,false);
        }
        void CrimeOverview()=>LiveLook(new Vector3(6800,0,3800),14000,0,60);
        void CrimeToggle(ParisMobility p){
            if(p.crimeOpen){p.crimeOpen=false;return;}
            crime=p.Crime;
            if(crime==null){Notify("Paris crime data unavailable");return;}
            p.open=false;p.crimeOpen=true;crimeAlerts=false;
            CrimeOverview();
        }

        Rect CrimeLabel(int i){
            var pt=cam.WorldToScreenPoint(crime.data.districts[i].Center);
            if(pt.z<=0)return default;
            return R(pt.x/scale-17,H-pt.y/scale-14,34,28);
        }
        void CrimeCard(float x,float y){
            var data=crime.data;
            var series=data.series[crimeKind];
            int now=Clamp(FloorToInt(localTime*60),0,1439),latest=-1,recent=0;
            if(crimeAlerts){
                crime.Schedule(sim.State.Day);
                latest=crime.alerts.Count-1;
                while(latest>=0&&crime.alerts[latest].minute>now)latest--;
                for(int j=latest;j>=0&&j>latest-6&&crime.alerts[j].minute>now-1440;j--)
                    recent|=1<<crime.alerts[j].district;
            }
            for(int i=0;i<data.districts.Length&&distance>=500;i++){
                var r=CrimeLabel(i);
                if(r.x<10||r.y<85||r.yMax>H-78||r.xMax>x-6&&r.y<y+462)continue;
                bool selected=i==crimeDistrict;
                var d=data.districts[i];
                BlockInput(r);
                bool reported=(recent&(1<<i))!=0;
                Fill(r,reported?Gold:selected?Mint:Ink,10);
                Txt(r,(i+1).ToString(),15,reported||selected?Ink:White,true,1);
                if(Action(r,crimeAlerts?d.Title:$"{d.Title}   ·   {d.current[crimeKind]:N0} {series.unit}"))crimeDistrict=i;
            }
            var district=data.districts[crimeDistrict];
            Card(R(x,y,355,462),12);x+=14;
            if(Button(R(x,y+6,157,30),"Recorded   ·   "+data.year,!crimeAlerts))crimeAlerts=false;
            if(Button(R(x+162,y+6,165,30),"Simulated alerts",crimeAlerts))crimeAlerts=true;
            if(Button(R(x,y+43,34,30),"‹"))crimeDistrict=(crimeDistrict+19)%20;
            if(Button(R(x+293,y+43,34,30),"›"))crimeDistrict=(crimeDistrict+1)%20;
            Txt(R(x+35,y+43,257,30),district.Title,17,White,true,1);

            if(crimeAlerts)CrimeFeed(x,y+79,now,latest);
            else{
                Txt(R(x,y+78,197,21),"Select a category to map",12,Muted);
                Txt(R(x+201,y+78,58,21),(data.year-1).ToString(),12,Muted,false,2);
                Txt(R(x+266,y+78,56,21),data.year.ToString(),12,Mint,true,2);
                for(int k=0;k<data.series.Length;k++){
                    var row=R(x,y+101+k*28,327,28);
                    bool chosen=crimeKind==k;
                    ListRow(row,chosen);
                    Txt(R(x+9,row.y,193,28),data.series[k].name,13,chosen?Mint:White,chosen);
                    Txt(R(x+201,row.y,58,28),district.previous[k].ToString("N0"),13,Muted,false,2);
                    Txt(R(x+266,row.y,56,28),district.current[k].ToString("N0"),13,White,true,2);
                    if(Action(row,data.series[k].unit+"   ·   "+data.series[k].name))crimeKind=k;
                }
                Txt(R(x,y+333,327,22),$"Paris   ·   {crime.totals[crimeKind]:N0} {series.unit} in {data.year}",14,Mint,true);
                Txt(R(x,y+357,42,22),"0",12,Pearl);
                for(int i=0;i<ParisCrime.palette.Length;i++)
                    Fill(R(x+27+i*46,y+364,45,8),Solid(ParisCrime.palette[i]),2);
                Txt(R(x+259,y+357,68,22),crime.peak[crimeKind].ToString("N0"),12,Pearl,false,2);
                Txt(R(x,y+379,327,20),"Annual counts by arrondissement",12,Muted);
            }
            if(Button(R(x,y+401,160,28),"City overview"))CrimeOverview();
            if(Button(R(x+165,y+401,162,28),"View district"))LiveLook(district.Center,3800,0,72);
            if(HudLink(R(x,y+431,160,26),"SSMSI   ↗",Muted))
                Application.OpenURL("https://www.data.gouv.fr/datasets/bases-statistiques-communale-departementale-et-regionale-de-la-delinquance-enregistree-par-la-police-et-la-gendarmerie-nationales");
            if(HudLink(R(x+165,y+431,162,26),"Ville de Paris   ↗",Muted))
                Application.OpenURL("https://opendata.paris.fr/explore/dataset/arrondissements/");
        }

        void CrimeFeed(float x,float y,int now,int latest){
            Txt(R(x,y,327,22),$"Game clock   {now/60:00}:{now%60:00}    ·    Paris citywide",14,Gold,true);
            Txt(R(x,y+22,327,20),"Fictional reports based on "+crime.data.year+" offence counts",12,Pearl);
            int shown=0;
            for(int j=latest;j>=0&&shown<6;j--){
                var a=crime.alerts[j];
                if(a.minute<=now-1440)break;
                var row=R(x,y+48+shown++*41,327,41);
                ListRow(row,a.district==crimeDistrict);
                Txt(R(x+9,row.y,74,41),$"{now-a.minute}m ago",12,Muted);
                Txt(R(x+85,row.y,222,21),crime.data.series[a.kind].name,14,White,true);
                Txt(R(x+85,row.y+20,222,18),crime.data.districts[a.district].Title,12,Mint);
                Txt(R(x+307,row.y,20,41),"›",19,Muted,true,1);
                if(Action(row,"View simulated report area")){
                    crimeDistrict=a.district;crimeKind=a.kind;
                    LiveLook(crime.data.districts[a.district].Center,3800,0,72);
                }
            }
            if(shown==0)Txt(R(x,y+96,327,35),"No simulated reports yet",14,Muted,false,1);
            int hour=FloorToInt(localTime);
            var plan=sim.mobility;
            string beat=hour>=8&&hour<20&&plan.Patrol(hour)>=0?
                $"Sim patrol priority  ·  district {plan.PatrolDistrict+1}  ·  needs staff":
                "Gold numbers show districts in this feed.";
            Txt(R(x,y+297,327,21),beat,12,Gold);
        }
    }
}
