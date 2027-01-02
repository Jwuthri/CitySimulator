using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Exercise actual HUD controls. A provider outage is a valid display state.
        IEnumerator DataHealthFlight(LiveParisSession s){
            bool failed=false,fromGame=s.playing;
            void Check(bool pass,string message){
                if(!pass){failed=true;Debug.LogError("Data health QA failed · "+message);}
            }
            var v=s.health;
            int id=s.place.id;
            string name="health-"+id;
            Check(DataHealth.Expired(100,301,195)&&!DataHealth.Expired(100,295,195)&&
                  DataHealth.Expired(500,300,195),"timestamp boundaries");
            // Map and shader setup can consume the first frame before the
            // client has even polled HTTP. Start the time budget after startup.
            for(int j=0;j<5;j++)yield return null;
            float until=Time.realtimeSinceStartup+12;
            while(Time.realtimeSinceStartup<until&&(s.weather.feed.received<=0||s.data.airStamp<=0||
                (id==5&&(s.velib?.reported==0||s.data.counts.Busy||fromGame&&s.power.feed.Busy))))yield return null;
            if(fromGame)yield return Press(W-694,(CityBarVisible?16:88)+22);
            else yield return Press(W-275,H-36);
            for(int j=0;j<10&&!LiveViewer;j++)yield return null;
            Check(LiveViewer&&v.open,"open health");
            int activity=s.tab;
            float x=W-HealthWidth-16;
            for(int i=0;i<(id==5?5:3);i++){
                if(i>0)yield return Press(HealthTab(x,i));
                yield return null;
                v.Read(s,traffic?.gauge,true);
                Check(v.group==i&&v.rows.Count is >0 and <=10,"group "+i);
                if(i==0)Check(v.rows.Exists(r=>r.label=="Aircraft")&&v.rows.Exists(r=>r.label=="Airport weather"),"common rows");
                if(id==5&&i==1)Check(v.rows.Exists(r=>r.label=="IDFM disruptions"),"optional service");
                if(id==5&&i==2)Check(v.rows.Exists(r=>r.label=="Mainline rail"),"rail edition");
                if(id==5&&i==3)Check(v.rows.Exists(r=>r.label=="Pompiers"),"emergency sources");
                if(id==5&&i==4)Check(v.rows.Exists(r=>r.label=="Bélib’ reports"),"charging coverage");
                if(v.rows.Count>1){
                    yield return Press(x+100,220+Mathf.Min(48,(H-415)/10)*1.5f);
                    Check(v.selected==1,"inspect a source");
                }
                if(i==0||id==5)yield return LiveShot(name+"-"+i);
                foreach(var r in v.rows)Debug.Log($"Data health · {id} · {r.label} · {r.state} · {r.age} · {r.next} · {r.detail} · {r.stamp}");
            }
            yield return Press(W-76,119);
            Check(!v.open&&s.tab==activity,"close and preserve activity");
            yield return Press(W-275,H-36);
            Check(v.open,"footer reopens");
            yield return Press(W-275,H-36);
            Check(!v.open,"footer closes");
            if(fromGame){
                yield return Press(W-135,44);
                for(int j=0;j<10&&!s.playing;j++)yield return null;
                Check(s.playing&&!v.open,"resume game");
            }
            Debug.Log($"Data health QA · {id} · "+(failed?"failed":"passed"));
            Application.Quit(failed?1:0);
        }
    }
}
