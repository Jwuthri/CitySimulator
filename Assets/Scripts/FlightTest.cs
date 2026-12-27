using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        const string DenseName="Eastbank";
        Snapshot Eastbank()
        {
            int oldWorld=Bay.World;
            bool oldDelta=Bay.Delta;
            try{
                Bay.World=0;Bay.Delta=true;
                Tile[] map=DenseScenario.Create(out BusLine[] routes,out int at);
                var state=new CityState{Money=325000,Tax=10,Filters=true,Awards=7};
                foreach(var t in map)if(t.kind==Kind.Homes)state.MonthStartPopulation+=t.people;
                return new Snapshot{city=DenseName,tiles=map,lines=routes,delta=true,state=state,
                    focus=Pos(at%N,at/N)+Vector3.up*14,angle=-25,tilt=39,distance=475,clock=10.5f,localTime=7.92f};
            }
            finally{Bay.World=oldWorld;Bay.Delta=oldDelta;}
        }

        IEnumerator DenseFlight()
        {
            int startCount=sim.Stats.Population;
            Debug.Log($"Dense start {startCount:N0} residents, {sim.Stats.Employed:N0} workers, {sim.Stats.BusRiders:N0} bus commuters, {sim.Stats.MetroRiders:N0} metro commuters, {sim.Market.Households:N0} households, {sim.Stats.Unserved:N0} unserved, {sim.Stats.Disconnected:N0} isolated.");
            if(startCount!=100000||sim.Stats.BusRiders==0||sim.Stats.MetroRiders==0||sim.Market.Households==0)Debug.LogError("Dense scenario check failed");
            for(int i=0;i<4;i++)if(!metro.Lines[i].Active)Debug.LogError("Dense metro route failed "+(i+1));
            for(int i=0;i<BusNetwork.LineCount;i++)if(buses.Lines[i].Broken)Debug.LogError("Dense bus route failed "+(i+1));
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            const int n=360;
            for(int pass=0;pass<3;pass++)
            {
                rate=pass==0?1:3;fastDays=pass==2;
                quick=pass==2;
                view.quality=!quick;QualitySettings.antiAliasing=quick?2:4;
                angle=-25;distance=475;PlaceCamera();
                for(int i=0;i<55;i++)yield return null;
                if(pass==0){
                    yield return new WaitForEndOfFrame();
                    var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);shot.Apply();
                    File.WriteAllBytes(dir+"Eastbank.png",shot.EncodeToPNG());
                    Destroy(shot);
                    for(int i=0;i<8;i++)yield return null;
                }
                float[] ms=new float[n];
                int day=wallet.Day;
                float start=Time.realtimeSinceStartup;
                for(int i=0;i<n;i++)
                {
                    angle+=1;
                    distance=475+245*Mathf.Sin(i*Mathf.PI/90);
                    PlaceCamera();
                    yield return null;
                    ms[i]=1000*Time.unscaledDeltaTime;
                }
                float fps=n/(Time.realtimeSinceStartup-start);
                Array.Sort(ms);
                Debug.Log($"Dense flight {(quick?"Fast":"High")} {Pace}x {Screen.width}x{Screen.height}, {sim.Stats.Population:N0} people, {wallet.Day-day} days, {fps:F1} FPS, p95 {ms[341]:F1} ms, p99 {ms[356]:F1} ms, worst {ms[359]:F1} ms");
            }
            if(!CheckRideSeats())Debug.LogError("Dense reservation check failed");
            Debug.Log("Dense flight finished");
            Application.Quit();
        }
    }
}
