using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator PavementFlight(System.Func<string,IEnumerator> photo){
            SetSpeed(0);motion=true;cycle=false;Close();hideUI=true;
            int street=-1,peak=0,park=-1,residential=-1,homes=0;
            for(int z=2;z<N-2;z++)for(int x=2;x<N-2;x++){
                int i=Index(x,z);
                if(tiles[i].kind==Kind.Park&&(park<0||tiles[i].design==1))park=i;
                if(tiles[i].kind!=Kind.Road||Streets.Links(tiles,x,z)!=10)continue;
                int score=0,population=0;
                for(int dx=-2;dx<=2;dx++)for(int j=-1;j<=1;j+=2){
                    var t=tiles[Index(x+dx,z+j)];
                    score+=Mathf.Min(65,t.people)+Mathf.Min(25,t.jobs);
                    if(t.kind==Kind.Shops)score+=9;
                    if(t.kind==Kind.Homes&&!t.parcel.Active&&sim.Frontage(Index(x+dx,z+j))==Index(x+dx,z))
                        population+=Mathf.Min(16,t.people);
                }
                if(score>peak){street=i;peak=score;}
                if(population>homes&&tiles[i-1].kind==Kind.Road&&tiles[i-2].kind==Kind.Road){
                    homes=population;residential=i;
                }
            }
            if(street<0){Debug.LogError("Pavement failed to find an occupied street");yield break;}
            int capture=0;
            IEnumerator StreetShot(string name,float hour,int sky,float yaw,float pitch,float metres){
                localTime=hour;clock=name.StartsWith("Garden")?14:hour;skyMode=sky;
                focus=goal=Pos(street%N,street/N)+Vector3.up*1.19f;
                angle=goalAngle=yaw;tilt=goalTilt=pitch;distance=goalDistance=metres;
                PlaceCamera();view.Rebuild(true);
                for(int n=0;n<9;n++)yield return null;
                yield return photo("Pavement"+name);
                int visible=0,people=0;
                var ids=new HashSet<int>();
                for(int j=0;j<traffic.Street.Count;j++){
                    var a=traffic.Street.Items[j];
                    if(!a.Person||a.Id<=0)continue;
                    people++;
                    if(!ids.Add(a.Id))Debug.LogError("Pavement failed repeated resident "+a.Id);
                    var q=cam.WorldToViewportPoint(a.Position+Vector3.up);
                    if(q.z>0&&q.x>0&&q.x<1&&q.y>0&&q.y<1)visible++;
                }
                Debug.Log($"Pavement {name} at {street}, {people} people, {traffic.Promenades} strolling, {visible} in frame, {traffic.ExtraPeople} activities, {view.StreetCaptures-capture} reflection updates");
                capture=view.StreetCaptures;
            }
            yield return StreetShot("Morning",7.92f,1,84,9,26);
            traffic.SkipPromenades=true;
            yield return StreetShot("Before",12.35f,1,84,8,27);
            traffic.SkipPromenades=false;
            yield return StreetShot("Lunch",12.35f,1,84,8,27);
            traffic.SkipPromenades=true;
            yield return StreetShot("Earlier",17.5f,1,81,6,25);
            traffic.SkipPromenades=false;
            yield return StreetShot("Avenue",17.5f,1,81,6,25);
            int previous=SceneDetail.value;
            SceneDetail.value&=~(3<<6);
            yield return StreetShot("RainOff",17.5f,3,81,6,25);
            SceneDetail.value=previous;
            yield return StreetShot("Rain",17.5f,3,81,6,25);
            yield return StreetShot("Dusk",18.65f,3,88,7,25);
            yield return StreetShot("Night",20.4f,3,81,6,25);
            if(view.StreetCaptures==0&&SceneDetail.Reflections(view.quality))Debug.LogError("Pavement failed to capture wet reflections");
            if(residential>=0){
                street=residential;
                traffic.SkipPromenades=true;
                yield return StreetShot("HomeBefore",18.12f,1,87,8,28);
                traffic.SkipPromenades=false;
                yield return StreetShot("Home",18.12f,1,87,8,28);
            }
            float parkTime=13;
            for(int i=0;i<sim.Stats.Population;i++){
                if(!sim.TryScheduled(i,out var c,out _))continue;
                var trip=c.LeisureTrip;
                if(!trip.Valid||trip.Start<540||trip.Start>=1100||tiles[trip.Lot].kind!=Kind.Park||
                   tiles[trip.Lot].garden!=0||tiles[trip.Lot].parcel.Active||tiles[trip.Lot].walkEdges!=0)continue;
                park=trip.Lot;parkTime=(trip.Start+trip.End)/120f;break;
            }
            if(park>=0){
                // Exercise a pocket garden on the diagnostic map only.
                tiles[park].design=1;view.Changed(true);
                street=park;yield return StreetShot("Garden",parkTime,1,-34,37,19);
                yield return StreetShot("GardenPath",parkTime,1,0,17,11);
            }
            Debug.Log("Pavement finished");
        }
    }
}
