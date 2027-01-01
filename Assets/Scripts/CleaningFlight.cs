using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator CleaningFlight(){
            string folder=Path.GetDirectoryName(Application.consoleLogPath);
            var end=new WaitForEndOfFrame();
            bool fail=false;
            bool winter=Array.IndexOf(Environment.GetCommandLineArgs(),"-winterRouteQA")>=0;
            void Check(bool condition,string message){
                if(!condition){fail=true;Debug.LogError("Sweeping failed "+city+" "+message);}
            }
            for(int cityIndex=-1;cityIndex<=11;cityIndex++){
                if(cityIndex==0)Begin(true,Eastbank());
                else if(cityIndex>0)Begin(true,null,false,cityIndex);
                Close();SetSpeed(0);noticeEnd=0;
                if(winter){skyMode=5;cinematic=true;quick=false;hideUI=true;clock=12;cycle=false;}
                yield return null;
                var book=sim.Cleaning;
                Check(book.Planned>0&&book.CountRuns>0,"no dispatch");
                if(winter)Check(traffic.Pack>.9f&&traffic.Snow>.9f,"winter preset");
                int mapped=0;
                CleaningBook.Run longest=null;
                for(int i=0;i<book.CountRuns;i++){
                    var r=book.Route(i);
                    if(r.edges.Count>0)mapped++;
                    if(longest==null||r.cells.Count>longest.cells.Count)longest=r;
                }
                Debug.Log($"Sweeping {cityIndex} {city} runs {book.CountRuns} mapped {mapped} sections {book.Planned}");
                if(cityIndex>=5)Check(mapped!=0,"no measured route");
                if(longest==null||cityIndex!=-1&&cityIndex!=5)continue;
                var run=longest;
                int middle=run.cells.Count/2;
                int id=run.cells[middle];
                localTime=(run.start+middle*CleaningBook.Seconds+4)/3600f;
                focus=goal=Curves.Center(tiles,id);
                distance=goalDistance=49;tilt=goalTilt=38;angle=goalAngle=-30;PlaceCamera();
                StreetActor actor=default;
                for(int j=0;j<30;j++){
                    yield return end;
                    for(int k=0;k<traffic.Street.Count;k++)if(traffic.Street.Items[k].Id==run.Key)actor=traffic.Street.Items[k];
                }
                Check(actor.Special==3&&actor.Through,"missing street vehicle");
                if(actor.Special!=3)continue;
                Meet(actor);FollowStreet();
                focus=goal;angle=goalAngle+62;tilt=19;distance=13;PlaceCamera();
                for(int k=0;k<8;k++)yield return end;
                if(winter){
                    Check(actor.Plow,"plough attachment");
                    for(int k=0;k<80;k++){localTime+=.06f/3600;yield return end;}
                    var field=traffic.prints;
                    Check(field!=null&&field.blades>0&&field.uploads>0,"moving snow blade");
                    Debug.Log($"Winter route {city} blade marks {field?.blades}, tyres {field?.tyres}, steps {field?.steps}, uploads {field?.uploads}");
                }
                var photo=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(photo);
                File.WriteAllBytes(Path.Combine(folder,(cityIndex==5?"Paris":"Azure")+(winter?"Plough.png":"Sweep.png")),photo.EncodeToPNG());
                Destroy(photo);
                Check(subjectVisible&&subject.Id==run.Key&&following,"tracking");
                int due=book.Due[id];
                if(due>0){
                    int dirt=book.Current(id,(due-1)/3600f);
                    Check(book.Current(id,(due+1)/3600f)<dirt,"curb did not clear");
                }
                if(cityIndex==-1){
                    var snapshot=SnapshotNow();
                    int expected=book.Planned;
                    var temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".test");
                    try{WriteSave(temp,snapshot);Begin(false,ReadSave(temp));}
                    finally{File.Delete(temp);}
                    SetSpeed(0);
                    Check(sim.Cleaning.Planned==expected&&sim.Cleaning.Due[id]==due,"save replay");
                    AdvanceCityDay();
                    Check(sim.Cleaning.Serviced==expected&&sim.Cleaning.Removed>0,"offscreen balance");
                    Debug.Log($"Sweeping day closed {sim.Cleaning.Serviced} sections, removed {sim.Cleaning.Removed} points");
                }
            }
            Debug.Log("Sweeping finished");Application.Quit(fail?1:0);
        }
    }
}
