using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Sample genuine bookings and rush-hour trips through the normal street renderer.
        IEnumerator StreetShowcase(){
            var end=new WaitForEndOfFrame();
            int failures=0;
            void Check(bool ok,string what){
                if(ok)return;
                Debug.LogError("Showcase failed "+city+" "+what);
                failures++;
            }
            void Photo(string name){
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(image);
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),name+".png"),image.EncodeToPNG());
                Destroy(image);
            }
            foreach(bool paris in new[]{false,true}){
                if(paris)Begin(true,null,false,1);
                Close();SetSpeed(0);cycle=false;hideUI=true;quick=false;cinematic=true;skyMode=1;
                yield return null;
                string prefix=paris?"Paris":"Azure";
                var present=new HashSet<int>();
                int windows=0,orders=0,checks=0,labels=0;
                for(int phase=0;phase<3;phase++){
                    int sampled=0;
                    for(int i=0;i<sim.Stats.Population&&sampled<24;i++){
                        if(!sim.TryScheduled(i,out var customer,out _)||!customer.Shopping.Valid)continue;
                        var booking=customer.Shopping;int lot=booking.Lot;
                        var shop=tiles[lot];
                        bool cafe=CityPlaces.DiningLot(lot,shop)||shop.parcel.Active&&
                            ParcelBook.For(tiles).sites.TryGetValue(lot,out var parcel)&&parcel.Envelope(shop)?.hasCafe==true;
                        if(cafe!=(phase==1)||booking.End-booking.Start<10)continue;
                        int road=sim.Frontage(lot);
                        if(road<0)continue;
                        if(!traffic.RetailEntry(lot,road,out var entry,out var facing,out bool narrow))continue;
                        var towards=-facing;
                        localTime=clock=(phase==0?booking.Start+1.5f:phase==1?booking.Start+5.99f:booking.End-1.3f)/60;
                        focus=goal=entry+Vector3.up*1.1f;
                        angle=goalAngle=Atan2(towards.x,towards.z)*Rad2Deg+24;
                        distance=goalDistance=10;tilt=goalTilt=13;PlaceCamera();
                        sampled++;
                        for(int k=0;k<5;k++)yield return end;
                        present.Clear();
                        var street=traffic.Street;
                        for(int j=0;j<street.Count;j++){
                            var a=street.Items[j];
                            if(a.Kind==StreetKind.Walker&&a.Id>0)Check(present.Add(a.Id),"duplicate walker "+a.Id);
                        }
                        int subjectId=0;
                        for(int j=0;j<street.Count;j++){
                            var a=street.Items[j];
                            if(a.VisitLot!=lot)continue;
                            if(a.Activity==StreetActivity.Label)labels++;
                            if(phase==0&&(a.Activity==StreetActivity.Menu||a.Activity==StreetActivity.Shopping||
                               a.Activity==StreetActivity.Label)&&a.Id==customer.Id){
                                windows++;subjectId=a.Id;
                            }
                            if(phase==1&&a.Activity==StreetActivity.Serving&&a.TableService||phase==2&&a.Activity==StreetActivity.Cashier){
                                Check(present.Contains(a.Partner)&&sim.TryCitizen(a.Id,out var employee)&&
                                    employee.Working((int)(localTime*60))&&sim.TryCitizen(a.Partner,out var guest)&&
                                    guest.Destination(localTime)==employee.Work,"staff and customer "+a.Id+" "+a.Partner);
                                if(phase==1)orders++;else checks++;
                                subjectId=a.Id;
                            }
                        }
                        if(subjectId==0)continue;
                        for(int j=0;j<street.Count;j++){
                            var a=street.Items[j];
                            if(a.VisitLot!=lot||a.Activity==StreetActivity.None||a.Kind!=StreetKind.Walker)continue;
                            if(a.Id!=subjectId)continue;
                            if(narrow&&!shop.mapped)Check(Vector3.Dot(Curves.Center(tiles,road)-a.Position,facing)>6.6f,"retail on pavement");
                            focus=goal=a.Position+Vector3.up*1.02f+(phase>0?a.Forward*.46f:Vector3.zero);
                            angle=goalAngle=Atan2(towards.x,towards.z)*Rad2Deg+19;
                            distance=goalDistance=5.7f;tilt=goalTilt=19;PlaceCamera();
                            for(int k=0;k<5;k++)yield return end;
                            break;
                        }
                        Photo(prefix+new[]{"Shopping","Lunch","Checkout"}[phase]);break;
                    }
                    Debug.Log($"Showcase {prefix} stage {phase} sampled {sampled}");
                }
                Debug.Log($"Showcase {prefix} visits {windows} meals {orders} checkout {checks} labels {labels}");
                Check(windows>0&&orders>0&&checks>0,"street visits");
                localTime=clock=7.92f;
                if(!paris)focus=goal=Pos(55,55);
                distance=goalDistance=105;tilt=goalTilt=36;angle=goalAngle=25;PlaceCamera();
                for(int k=0;k<12;k++)yield return end;
                var rush=traffic.Street;
                var obstacles=new WeatherCover();
                obstacles.Begin(focus,1,true);
                bool clear=false;
                for(int j=0;j<rush.Count&&!clear;j++){
                    var actor=rush.Items[j];
                    if(actor.Kind!=StreetKind.Walker||actor.Bicycle||actor.Scooter||actor.Id<=0||actor.Stroller||
                       actor.AtEntrance||actor.Speed<.6f||actor.Activity!=StreetActivity.None||actor.Position.y>.6f)continue;
                    obstacles.Begin(actor.Position,1,true);
                    buses?.Roofs(obstacles,actor.Position);
                    if(obstacles.Under(actor.Position))continue;
                    focus=goal=actor.Position+actor.Forward*1.85f+Vector3.up;
                    tilt=goalTilt=11;distance=goalDistance=8;
                    foreach(float yaw in new[]{38f,-38f,8f,76f,-76f}){
                        angle=goalAngle=Atan2(-actor.Forward.x,-actor.Forward.z)*Rad2Deg+yaw;
                        PlaceCamera();
                        var cameraAt=cam.transform.position;
                        if(cameraAt.y>5)continue;
                        cameraAt.y=actor.Position.y;
                        if(!sim.Geometry.Check(actor.Position,cameraAt))continue;
                        bool blocked=false;
                        for(int k=1;k<=18;k++)if(obstacles.Under(Vector3.Lerp(actor.Position,cameraAt,k/18f))){
                            blocked=true;break;
                        }
                        if(blocked)continue;
                        clear=true;break;
                    }
                }
                if(!clear){Check(false,"rush hour walker");continue;}
                foreach(int mode in new[]{3,5,6}){
                    skyMode=mode;PlaceCamera();
                    if(mode==6)cityHours+=.65;
                    else localTime=7.92f;
                    int baseline=(traffic.prints?.steps??0)+(traffic.prints?.tyres??0);
                    int umbrellas=0,marks=0;
                    double start=cityHours;
                    for(int k=0;k<98;k++){
                        cityHours=start+(k+1)*.036/3600;clock=localTime;
                        yield return end;
                        umbrellas=Max(umbrellas,nearbyRoofs.UmbrellaCount);
                        var field=traffic.prints;
                        if(field!=null)marks=Max(marks,field.steps+field.tyres-baseline);
                        if(k==36)Photo(prefix+"Street"+Skies[mode]);
                    }
                    Debug.Log($"Showcase {prefix} {Skies[mode]} umbrellas {umbrellas} marks {marks} film {traffic.Film:F3} snow {traffic.Pack:F3}");
                    Check(mode==6?traffic.Pack<1&&traffic.Pack>0&&traffic.Film>0:marks>0,"surface response "+mode);
                }
            }
            Debug.Log($"Showcase finished {failures} failures");
            Application.Quit(failures==0?0:1);
        }
    }
}
