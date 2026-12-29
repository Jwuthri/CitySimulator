using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int modelDay,modelTurns,modelKey;
        float nextModelDay;
        bool modelPlaying;
        void ToggleStudy()
        {
            if (panel==Panel.Study){Close();return;}
            Open(Panel.Study);
            modelKey=-1;
            modelTurns=0;
        }

        void StudySheet(float x,float y)
        {
            if(!ChooseType){Close();return;}
            Tile t=Choice();
            int duration=Catalog.Duration(t);
            int key=1000*tool+t.design*10+t.income;
            if(key!=modelKey){
                modelKey=key;
                modelDay=0;
                modelPlaying=true;
                nextModelDay=Time.unscaledTime+.85f;
            }
            if(modelPlaying&&Time.unscaledTime>=nextModelDay){
                modelDay=Min(duration,modelDay+1);
                nextModelDay=Time.unscaledTime+Max(.46f,4.8f/duration);
                if(modelDay==duration)modelPlaying=false;
            }
            t.build=duration-modelDay;
            int stage=Catalog.Stage(t);
            Card(R(x,y,351,573));
            Icon(35,x+32,y+32,24,Gold);
            Txt(R(x+54,y+14,232,36),"Build preview",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close preview")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=75;
            Txt(R(x,y,307,29),ProjectName(t),17,White,true,1);
            y+=39;
            Fill(R(x,y,307,236),Soft,14);
            if(Event.current.type==EventType.Repaint){
                Texture art=cards.Study(t,modelTurns);
                GUI.DrawTexture(R(x+33,y+4,241,227),art,ScaleMode.ScaleToFit,true);
            }
            if(Sym(R(x+4,y+194,37,37),26,"Turn left"))modelTurns=(modelTurns+7)%8;
            if(Sym(R(x+266,y+194,37,37),36,"Turn right"))modelTurns=(modelTurns+1)%8;
            y+=246;
            Txt(R(x,y,191,27),Catalog.Phase(t),16,stage==4?Mint:Gold,true);
            Txt(R(x+180,y,127,27),$"Day {modelDay} / {duration}",14,White,true,2);
            y+=38;
            for(int step=0;step<5;step++){
                var r=R(x+63*step,y,55,35);
                Color32 color=step==stage?Mint:r.Contains(mouseUI)?Muted:Soft;
                Fill(r,color,8);
                Txt(r,(step+1).ToString(),14,color.Equals(Soft)?White:Ink,true,1);
                if(Action(r,Catalog.Phase(t,step))){
                    modelPlaying=false;
                    // Pick a representative day inside the stage. A tall frame is
                    // easiest to recognize on the last day before finishing.
                    var sample=t;
                    for(int d=0;d<=duration;d++){
                        sample.build=duration-d;
                        if(Catalog.Stage(sample)==step){modelDay=d;if(step!=2)break;}
                    }
                }
            }
            y+=48;
            if(Button(R(x,y,79,37),"Back")){modelPlaying=false;modelDay=Max(0,modelDay-1);}
            if(PrimaryButton(R(x+88,y,131,37),modelPlaying?"Pause model":modelDay==duration?"Replay":"Play model")){
                if(modelDay==duration)modelDay=0;
                modelPlaying=!modelPlaying;
                nextModelDay=Time.unscaledTime+.55f;
            }
            if(Button(R(x+228,y,79,37),"Next")){modelPlaying=false;modelDay=Min(duration,modelDay+1);}
            y+=49;
            Txt(R(x,y,307,23),"Pick a stage or step through each day.",13,Muted,false,1);
            Txt(R(x,y+21,307,23),"Previewing a model costs nothing.",13,Muted,false,1);
        }
    }
}
