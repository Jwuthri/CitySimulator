using System;
using System.Collections;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    // Grows a town for six years, rewinds it through the real HUD and compares
    // the present before and after. ./Tools/mac.sh history
    public sealed partial class Mayor
    {
        IEnumerator HistoryFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){if(!ok)Debug.LogError("History failed "+what);}
            Close();SetSpeed(0);localTime=13;wallet.Money=500000000;compactHud=true;
            float facing=angle;
            int cx=(int)(focus.x/Size),cz=(int)(focus.z/Size);
            // Three rounds of building beside the streets, two years apart.
            void Zone(int round){
                int k=0;
                for(int z=Math.Max(1,cz-16);z<Math.Min(N-1,cz+16);z++)for(int x=Math.Max(1,cx-16);x<Math.Min(N-1,cx+16);x++){
                    int i=Index(x,z);
                    if(tiles[i].kind!=Kind.Empty||tiles[i].land!=Land.Plain||tiles[i].spanRoot!=0)continue;
                    if(!new[]{i-1,i+1,i-N,i+N}.Any(j=>tiles[j].kind==Kind.Road&&tiles[j].land==Land.Plain)||(++k+round)%3!=0)continue;
                    tiles[i]=new Tile{kind=k%7==0?Kind.Park:k%5<3?Kind.Homes:k%5==3?Kind.Shops:Kind.Offices,connections=tiles[i].connections};
                }
                sim.Refresh();
            }
            for(int round=0;round<3;round++){
                Zone(round);
                for(int d=0;d<720;d++){sim.Step();if(d%10==0)yield return null;}
            }
            view.Changed();RefreshMap();
            goal=focus=new Vector3((cx+.5f)*Size,0,(cz+.5f)*Size);goalAngle=angle=facing;goalDistance=distance=430;goalTilt=tilt=48;PlaceCamera();
            for(int i=0;i<240;i++)yield return null;
            noticeEnd=0;yield return photo("1Present");
            ShowOverview();yield return photo("2Overview");Close();
            goal=focus=new Vector3((cx+.5f)*Size,0,(cz+.5f)*Size);goalDistance=distance=430;goalTilt=tilt=48;goalAngle=angle=facing;PlaceCamera();

            var raw=MemoryMarshal.AsBytes(tiles.AsSpan()).ToArray();
            string state=JsonUtility.ToJson(sim.CaptureState());int edits=history.Count;
            yield return Press(HistoryKey);
            Check(rewind!=null,"to open from the date");
            if(rewind==null)yield break;
            IEnumerator Settle(){for(int i=0;i<600&&(i<10||rewind!=null&&rewind.backlog>0||returning);i++)yield return null;}
            IEnumerator Go(float share){
                yield return Press(HistoryTrack.x+HistoryTrack.width*share,HistoryTrack.center.y);
                yield return Settle();
                Check(Math.Abs(rewind.city.Day-Mathf.Lerp(rewind.city.First,rewind.city.Last,share))<8,"to reach "+share);
            }
            yield return Settle();yield return photo("3Opened");
            yield return Go(.02f);yield return photo("4First");
            yield return Go(.4f);yield return photo("5Middle");
            yield return Go(.75f);yield return photo("6Late");
            PickStory(new Vector3(Screen.width*.5f,Screen.height*.5f));
            Check(rewind.zone>=0,"to pick a neighborhood");
            yield return photo("7Story");
            if(rewind.zone>=0&&rewind.milestones.Count>0){
                yield return Press(W-250,100+218+106+28+20);yield return Settle();
                Check(rewind.city.Day==Math.Max(rewind.milestones[0].day,rewind.city.First),"to follow a milestone");
                yield return photo("8Milestone");
            }
            CloseStory();
            // Play all six years and time it.
            yield return Go(0);
            rewind.speed=2;
            yield return Press(HistoryPlay);
            Check(rewind.playing,"to play");
            float start=Time.realtimeSinceStartup,worst=0;int frames=0;
            while(rewind.playing&&Time.realtimeSinceStartup-start<120){yield return null;worst=Math.Max(worst,Time.unscaledDeltaTime);frames++;}
            float took=Time.realtimeSinceStartup-start;
            Debug.Log(FormattableString.Invariant($"History played {(rewind.city.Last-rewind.city.First)/360f:F1} years in {took:F1} s, {frames/took:F0} frames a second, slowest frame {worst*1000:F0} ms"));
            Check(rewind.city.Day==rewind.city.Last,"to play to the end");
            // Save while the map shows another year.
            yield return Go(.2f);
            Check(JsonUtility.ToJson(sim.CaptureState())==state,"a save taken in the past");
            yield return Press(HistoryLeave);
            Check(rewind==null,"to leave");
            yield return Settle();
            Check(!returning&&!view.InPast,"to restore the view");
            Check(MemoryMarshal.AsBytes(tiles.AsSpan()).SequenceEqual(raw)&&JsonUtility.ToJson(sim.CaptureState())==state&&history.Count==edits,"to return the same present");
            for(int i=0;i<120;i++)yield return null;
            noticeEnd=0;yield return photo("9After");
            for(int i=0;i<3;i++)sim.Step();
            Debug.Log($"History finished with {sim.Past.Changes().Length:N0} changes and {sim.Past.Pack().Length>>10} KB in the save");
        }
    }
}
