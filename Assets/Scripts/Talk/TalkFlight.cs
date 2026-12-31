using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    // ./Tools/mac.sh talk. A talk from the profile button to a promise that is
    // remembered, with the built-in voice. It never calls a provider: the one
    // failing request goes to a closed port on this Mac.
    public sealed partial class Mayor
    {
        IEnumerator TalkFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){if(!ok)Debug.LogError("Talk failed "+what);}
            while(W==0)yield return null; // The first frame of the HUD measures the window.
            float left=W-351;
            IEnumerator Meet(int id,string name){
                Close();SetSpeed(0);noticeEnd=0;
                OpenConnection(id,false);
                for(int n=0;n<20;n++)yield return null;
                if(name!=null)yield return photo(name+"Profile");
                // The Talk button is on the last row of the profile.
                for(float y=700;y>560&&!TalkOpen;y-=20)yield return Press(left+70,y);
                Check(TalkOpen&&talkId==id,"open from the profile of "+id);
                noticeEnd=0;
            }
            IEnumerator Type(string text){
                yield return Press(left+100,644);yield return null;
                Check(talkFocus,"focus the text field");
                foreach(char letter in text){
                    testDirectoryKey=new Event{type=EventType.KeyDown,character=letter};
                    for(int n=0;n<5&&testDirectoryKey!=null;n++)yield return null;
                }
                Check(talkText==text,"typing, got \""+talkText+"\"");
            }
            IEnumerator Send(){yield return Press(left+273,644);yield return null;}
            int Find(Func<ResidentFacts,bool> which){
                for(int i=0;sim.TryScheduled(i,out var c,out _);i++)
                    if(ResidentFacts.Read(sim,c.Id,localTime) is ResidentFacts f&&which(f))return c.Id;
                return 0;
            }
            cycle=false;clock=localTime=11.2f;
            for(int d=0;d<60;d++){sim.Step();if(d%5==4)yield return null;}
            view.Changed();RefreshMap();

            int worker=Find(f=>f.works&&f.friends.Count>0&&f.Is(Worry.Park)&&f.Worst!=Worry.Homeless);
            if(worker==0)worker=Find(f=>f.works&&f.Worst!=Worry.None);
            Check(worker!=0,"a worker with a worry");
            yield return Meet(worker,"Talk");
            yield return photo("TalkGreeting");
            for(int n=0;n<3;n++)yield return Press(left+150,534+13);
            Check(talkLines.Count==7&&talkVia==0,"three suggested questions");
            yield return photo("TalkAnswers");
            yield return Type("What about a park?");yield return photo("TalkTyped");yield return Send();
            Check(talkLines.Count==9&&talkText=="","a typed question");
            yield return photo("TalkTool");
            yield return Type("I will build a park near you");yield return Send();
            Check(wallet.Talks?.Length>0&&wallet.Talks[0].id==worker&&wallet.Talks[0].promises?.Length==1,"a promise is remembered");
            yield return photo("TalkPromise");
            yield return Type("<b>Hi</b> <size=90>big");yield return Send();
            Check(!talkLines[^2].text.Contains("<"),"tags in typed text");
            yield return photo("TalkPlainText");

            // Who answers, and what each provider gets.
            yield return Press(left+214,131);Check(talkSetup,"open the provider page");
            yield return photo("TalkSetup");
            int back=talkVia;string home=customBase;
            talkVia=(int)SearchBackend.Claude+1;yield return photo("TalkSetupClaude");
            talkVia=(int)SearchBackend.Ollama+1;yield return photo("TalkSetupOllama");
            talkVia=(int)SearchBackend.Codex+1;yield return photo("TalkSetupCli");
            talkVia=(int)SearchBackend.Compatible+1;customBase="http://127.0.0.1:9/v1";yield return photo("TalkSetupCustom");
            talkSetup=false;
            yield return Type("How is your home?");yield return Send();
            for(int n=0;n<600&&talkTask!=null;n++)yield return null;
            Check(talkTask==null&&talkNote!=null&&talkLines[^1].via==0,"a failed provider falls back");
            yield return photo("TalkFallback");
            talkVia=back;customBase=home;talkNote=null;

            // Weeks later the promise comes back.
            CloseTalk();
            for(int d=0;d<30;d++){sim.Step();if(d%5==4)yield return null;}
            view.Changed();RefreshMap();
            if(sim.Anyone(worker,out _)){
                yield return Meet(worker,null);
                Check(talkGreeting.Contains("I will build a park near you"),"the promise comes back: "+talkGreeting);
                yield return photo("TalkRemembers");
                largerText=true;yield return photo("TalkLargeText");largerText=false;
            }
            int child=Find(f=>f.age>=8&&f.age<15);
            if(child!=0){yield return Meet(child,null);yield return Press(left+150,534+13);yield return photo("TalkChild");}
            int renter=Find(f=>f.Is(Worry.Rent)||f.Is(Worry.Arrears));
            if(renter!=0){
                yield return Meet(renter,null);yield return photo("TalkRent");
                yield return Press(left+150,511);
                Check(panel==Panel.Housing&&MarketPage==PolicyPage&&!TalkOpen,"the button opens rent policy");
                yield return photo("TalkRentPolicy");
            }
            Close();
            Debug.Log("Talk finished");
        }
    }
}
