using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Open the playable branch for a visit. QA also checks the unmodified city and Live mode.
        IEnumerator UnionSquareVisit(bool capture)
        {
            if(capture){
                Open(Panel.New);mappedPicker=true;citySelection=UnionCity;
                yield return LiveShot("picker");
                Close();
            }
            yield return LaunchRegion(6,true);
            if(RealRegion.Current?.unionSquare!=true){
                Debug.LogError("Union Square could not load");
                if(capture)Application.Quit(1);
                yield break;
            }
            rate=0;
            hideUI=true;
            Debug.Log(city+" · Union Square playable · "+branch);
            if(!capture){
                var opts=System.Environment.GetCommandLineArgs();
                if(System.Array.IndexOf(opts,"-meshReview")>=0){
                    bool test=System.Array.IndexOf(opts,"-meshQA")>=0;
                    diagnostic|=test;
                    BeginMeshStudy(test);
                }
                yield break;
            }
            var pilot=RealRegion.Current;
            yield return LiveShot("reconstruction");
            hideUI=false;
            yield return LiveShot("city");
            {
                string temp=System.IO.Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid()+".tide");
                try{
                    WriteSave(temp,SnapshotNow());
                    var saved=ReadSave(temp);
                    if(city!=UnionCityName||saved.source?.unionSquare!=true||saved.city!=city||
                       string.IsNullOrEmpty(branch)||HasSlot(FileName())||HasSlot(FileName(true)))
                        throw new System.Exception("Union Square save isolation failed");
                    Debug.Log("Union Square save round trip passed · "+branch);
                }finally{System.IO.File.Delete(temp);}
                yield return LaunchRegion(6);
                rate=0;
                if(RealRegion.Current.unionSquare||city!=Regions[1]||branch!=""){
                    Debug.LogError("Original San Francisco changed");
                    Application.Quit(1);yield break;
                }
                Debug.Log("Original San Francisco separate");
                LiveLook(pilot.focal,pilot.distance,pilot.angle,pilot.tilt);
                hideUI=true;
                yield return LiveShot("original");
                hideUI=false;
            }
            yield return LaunchLiveParis(6,unionSquare:true);
            if(liveParis==null||!RealRegion.Current.unionSquare){
                if(capture)Application.Quit(1);
                yield break;
            }
            Debug.Log(city+" · Union Square reconstruction active");
            var square=RealRegion.Current.focal;
            liveParis.daylight=true;
            liveParis.collapsed=true;
            hideUI=true;
            for(int i=0;i<75;i++)yield return null;
            yield return LiveShot("square");
            LiveLook(square-Vector3.up*3,372,0,48);
            yield return LiveShot("reference");
            LiveLook(square,254,-9.2f,76);
            yield return LiveShot("plan");
            LiveLook(square+new Vector3(-4,10,25),80,-14,20);
            yield return LiveShot("post");
            LiveLook(square+new Vector3(-38,12,-5),99,-96,22);
            yield return LiveShot("powell");
            LiveLook(square+new Vector3(7,10,-34),95,166,21);
            yield return LiveShot("geary");
            LiveLook(square+new Vector3(35,10,6),98,74,21);
            yield return LiveShot("stockton");
            LiveLook(square+Vector3.up*12,71,39,18);
            yield return LiveShot("monument");
            LiveLook(square+new Vector3(4,2,0),188,144,54);
            yield return LiveShot("terrace");
            LiveLook(square+new Vector3(23,4,48),66,12,12);
            yield return LiveShot("store");
            Debug.Log("Union Square views complete");
            ExitLiveParis();
            if(RealRegion.Current.unionSquare||city!=Regions[1])Debug.LogError("Failed to restore original SF");
            Application.Quit();
        }
    }
}
