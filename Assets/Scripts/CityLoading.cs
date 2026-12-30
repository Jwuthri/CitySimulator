using System;
using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        string loadStage,loadTitle;
        void LoadWithStages(bool automatic,string prior,string key){
            bool backup=false,auto=false;
            StartCoroutine(StageCity(key==""?"Main city":key,false,
                ()=>ReadSlot(automatic,prior,out backup,out auto,key),validating:true,done:()=>{
                    branch=key;
                    Notify(unavailablePack?"Local style unavailable. City originals restored.":
                        (prior!=null?"Imported ":"Loaded ")+city+(backup?" from backup":auto?" from autosave":""));
                }));
        }
        IEnumerator StageCity(string title,bool starter,Func<Snapshot> read,bool delta=false,int world=0,
                            RealRegion region=null,bool validating=false,Action done=null){
            if(loadStage!=null)yield break;
            FinishMidnight();FinishSave();
            loadTitle=title;loadStage=validating?"Validating the save and map":"Preparing the city map";
            try{
                yield return null;
                Snapshot data=null;Exception error=null;
                try{data=read?.Invoke();}catch(Exception e){error=e;}
                if(error==null){
                    loadStage="Preparing buildings and residents";
                    yield return null;
                    var stages=BuildCity(starter,data,delta,world,region);
                    while(true){
                        bool more;
                        try{more=stages.MoveNext();}catch(Exception e){error=e;break;}
                        if(!more)break;
                        loadStage=(string)stages.Current;
                        yield return null;
                    }
                }
                if(error!=null){
                    Debug.LogWarning(error.Message);
                    Notify("Could not open this city. Your saves are unchanged.");if(sim!=null)Close();
                    yield break;
                }
                done?.Invoke();
            }finally{loadStage=null;}
        }
        void LoadingSheet(){
            if(Event.current.type!=EventType.Repaint)return;
            label??=new GUIStyle{clipping=TextClipping.Clip,richText=false};
            scale=Min(2.5f,Min(Screen.width/1440f,Screen.height/840f));
            W=Screen.width/scale;H=Screen.height/scale;
            var saved=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            Fill(R(0,0,W,H),Solid(0x0c1821));
            float x=(W-474)/2,y=H/2-70;
            Card(R(x,y,474,140),18);
            Txt(R(x+24,y+20,426,40),loadTitle,23,White,true,1);
            Fill(R(x+157,y+73,160,2),Mint);
            Txt(R(x+20,y+89,434,30),loadStage,15,Pearl,true,1);
            GUI.matrix=saved;
        }
    }
}
