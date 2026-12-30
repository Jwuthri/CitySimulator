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
        IEnumerator ExploreFlight(Func<string,IEnumerator> shot){
            int checks=0,failed=0;
            void Check(bool ok,string title){
                checks++;
                if(ok)Debug.Log("Explore passed "+title);
                else{failed++;Debug.LogError("Explore failed "+title);}
            }
            void Pose(int id,float zoom,float pitch=52,float yaw=-12){
                focus=goal=Pos(id%N,id/N)+Vector3.up*2;
                distance=goalDistance=zoom;angle=goalAngle=yaw;tilt=goalTilt=pitch;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            PickTool(0);SetSpeed(0);cycle=hideUI=false;clock=12;showTestLessons=true;
            yield return null;
            Check(AzureCity&&catalog.Count>=4&&activePack==null,"Port Azure starter catalogue and original appearance");
            string test="Harbor "+Guid.NewGuid().ToString("N").Substring(0,7);
            string scratch=Path.Combine(Application.temporaryCachePath,test);
            Directory.CreateDirectory(scratch);
            branch=test;
            try{
                Pose(Index(54,55),113,32,148);
                Open(Panel.City);yield return shot("ExploreCity");
                float top=(H-CityMenuHeight)*.5f;
                yield return Press(W/2+91,top+106);
                yield return Press(W/2,top+547);
                Check(panel==Panel.Preferences,"reach shortcuts through settings");
                if(panel!=Panel.Preferences)OpenPreferences();
                yield return Press(W/2-52,H/2-116);
                Check(bindingIndex==2,"select curved street action");
                bindingIndex=2;AssignKey(KeyCode.W);Check(bindingIndex==2&&Shortcut("R")=="R","reserve movement keys");
                AssignKey(KeyCode.V);
                Check(Shortcut("R")=="V"&&Shortcut("V")=="R"&&ShortcutHint("Buses [V]")=="Buses [R]","swap conflicting keys in hints and commands");
                LoadControls();
                Check(Shortcut("R")=="V","reload remapped shortcuts");
                yield return shot("ExploreKeys");
                preferenceTab=1;yield return shot("ExploreLessons");
                preferenceTab=2;
                FindTracks(scratch);Check(tracks.Count==0,"no playback controls without local recordings");
                ChangeLevel(0,45);ChangeLevel(1,70);ChangeLevel(2,25);ReadLevels();SetSound(true);UpdateSound();
                Check(levels[0]==45&&levels[1]==70&&levels[2]==25&&!feedback.mute,"independent mixer settings");
                yield return shot("ExploreAudio");
                // A half second of digital silence exercises local decoding.
                using(var file=new BinaryWriter(File.Create(Path.Combine(scratch,"Diagnostic silence.wav")))){
                    file.Write(0x46464952);file.Write(8036);file.Write(0x45564157);file.Write(0x20746d66);
                    file.Write(16);file.Write((short)1);file.Write((short)1);file.Write(8000);file.Write(16000);
                    file.Write((short)2);file.Write((short)16);file.Write(0x61746164);file.Write(8000);file.Write(new byte[8000]);
                }
                File.WriteAllText(Path.Combine(scratch,"ignored.txt"),"");
                FindTracks(scratch);
                Check(tracks.Count==1&&!music.clip,"local extension filter and no autoplay");
                ToggleTrack();
                for(int k=0;k<180&&loadingTrack!=null;k++)yield return null;
                Check(music.clip&&music.clip.samples==4000&&music.loop,"decode local WAV");
                ToggleTrack();Check(trackPaused,"pause local recording");
                ToggleTrack();StopTrack();SetSound(false);
                Check(!music.clip&&!trackPaused&&music.mute,"stop and release local recording");
                Close();
                string fileName=Path.Combine(scratch,"pack.json");
                var source=new LocalStyle{version=1,id="test-style",title="Test style",wall=4,trim=3,middle=1};
                File.WriteAllText(fileName,JsonUtility.ToJson(source));
                File.WriteAllText(Path.Combine(scratch,"repeat.json"),JsonUtility.ToJson(source));
                source.wall=257;source.id="oversize";
                File.WriteAllText(Path.Combine(scratch,"invalid.json"),JsonUtility.ToJson(source));
                var local=new List<LocalStyle>();int rejected=0;
                LocalStyle.ReadFolder(scratch,local,ref rejected);
                Check(local.Count==1&&rejected==2,"validate data packs and skip duplicate IDs and out-of-range values");
                Pose(Index(53,55),61,27,145);OpenStyles();
                Check(panel==Panel.Styles&&styleLots>0,"open style preview "+styleLots);
                yield return shot("ExploreOriginal");
                int lot=Array.FindIndex(tiles,t=>LocalStyle.Eligible(t));
                Check(lot>=0,"eligible local building");
                if(lot<0)yield break;
                int before=wallet.Money,original=tiles[lot].style.Key;
                PreviewStyle(1);view.Rebuild(true);
                Check(view.Dressed(tiles[lot]).style.Key!=original&&tiles[lot].style.Key==original&&
                    wallet.Money==before&&SnapshotNow().stylePack==null,"preview without changing city or save");
                var custom=tiles[lot];custom.style=new BuildingStyle{wall=4};
                Check(view.Dressed(custom).style.wall==4,"painted finish protected");
                custom=tiles[lot];custom.district.historic=true;
                Check(!LocalStyle.Eligible(custom),"historic protection");
                custom=tiles[lot];custom.mapped=true;
                Check(!LocalStyle.Eligible(custom),"surveyed model protection");
                custom=tiles[lot];custom.wings.a=1;
                Check(!LocalStyle.Eligible(custom),"custom wings protected");
                yield return shot("ExploreBrick");
                FinishStyle(false);view.Rebuild(true);
                Check(view.localStyle==null&&activePack==null&&view.Dressed(tiles[lot]).style.Key==original,"cancel preview");
                OpenStyles();PreviewStyle(2);FinishStyle(true);
                Check(Unsaved&&activePack=="riviera","apply per-city style");
                Check(Save()&&!Unsaved&&lastWritten!=default&&File.Exists(BranchFile(test)),"manual save completion timestamp");
                LoadCity(false);SetSpeed(0);showTestLessons=true;
                Check(AzureCity&&activePack=="riviera"&&view.localStyle?.id=="riviera"&&!Unsaved&&
                    lastWritten!=default&&tiles[lot].style.Key==original,"round trip style without painting parcels");
                OpenStyles();PreviewStyle(0);FinishStyle(true);Save();LoadCity(false);SetSpeed(0);
                Check(activePack==null&&view.localStyle==null&&tiles[lot].style.Key==original,"deactivate and reopen originals");
                var missing=ReadSave(BranchFile(test));missing.stylePack="uninstalled";
                Begin(false,missing);SetSpeed(0);
                Check(unavailablePack&&view.localStyle==null&&SnapshotNow().stylePack==null,"missing style falls back safely");
                PickTool(CurveTool);Pose(Index(51,74),248,61,-8);
                hover=lot;ClickCurve();Check(problem!=null&&firstPoint<0&&lessonMask==0,"rejected first click keeps lesson");
                hover=Index(43,73);ClickCurve();hover=Index(51,77);ClickCurve();
                hover=Index(60,73);Preview();
                Check(firstPoint>=0&&bend>=0&&lessonMask==0&&problem==null,"curve lesson progresses before purchase "+problem);
                yield return shot("ExploreCurve");
                ClickCurve();Check((lessonMask&1)!=0&&Curves.Curved(tiles[Index(51,75)]),"completed bend retires lesson");
                UndoEdit();Check(tiles[Index(51,75)].kind==Kind.Empty,"undo curved street");
                PickTool(1);yield return Press(W/2+192,121);
                Check((lessonMask&4)!=0,"dismiss straight street lesson");
                TracePark();Pose(Index(50,74),133,62,-8);
                CompleteOutline();Check(garden==null&&(lessonMask&2)==0,"incomplete boundary keeps park lesson");
                outlineIssue=null;
                var origin=new Vector2(49*16-8,73*16-8);
                foreach(var v in new[]{new Vector2(0,0),new Vector2(48,0),new Vector2(48,30),new Vector2(26,48),new Vector2(0,48)})outlinePoints.Add(origin+v);
                yield return shot("ExploreBoundary");
                CompleteOutline();Check(garden!=null&&garden.Error==null,"custom park opens in designer "+(outlineIssue??garden?.Error));
                if(garden==null)yield break;
                int park=garden.address;
                FinishGarden(true);
                Check(tiles[park].garden>0&&(lessonMask&2)!=0,"commissioning retires park lesson "+gardenNote);
                Save();LoadCity(false);SetSpeed(0);LoadControls();
                Check((lessonMask&7)==7&&Shortcut("R")=="V"&&tiles[park].garden>0,"reopen with retired lessons, custom park and binding");
                OpenPreferences();preferenceTab=1;yield return Press(W/2+267,H/2-103);
                Check(tool==CurveTool&&(lessonMask&1)==0,"replay a retired lesson");
                PickTool(0);SetSpeed(0);
                Save(true);cityEdits++;FinishSave();
                Check(lastAutomatic&&Unsaved,"late autosave keeps later changes dirty");
                bool proceeded=false;
                LeaveCity("Quit",()=>proceeded=true);
                Check(leaveAction!=null&&!proceeded&&Pace==0,"guard a dirty exit");
                yield return shot("ExploreGuard");
                yield return Press(W/2-174,H/2+68);
                Check(leaveAction==null&&!proceeded&&Unsaved,"cancel keeps changes");
                LeaveCity("Start",()=>proceeded=true);
                DecideLeave(true);Check(proceeded&&!Unsaved&&!lastAutomatic,"save before replacing a city");
                Pose(Index(53,54),145,38,70);
                SetSpeed(2);int prior=rate;
                var eye=cam.transform.position;float fov=cam.fieldOfView;double start=cityHours;
                StartWalk();
                Check(onFoot&&Pace==0&&rate==prior&&sim.Geometry.Check(foot,foot),"landing at a safe curb");
                if(!onFoot)yield break;
                view.Rebuild(true);yield return shot("ExploreWalk");
                var old=foot;
                MoveFeet(Quaternion.Euler(0,walkYaw,0)*Vector3.forward*1.5f);SetWalkEye();
                Check((foot-old).magnitude>1&&walkMetres<1.6f,"swept walking motion");
                yield return null;
                Check(start==cityHours&&Pace==0,"no clock drift on foot");
                var shore=Pos(66,59);
                int sea=Array.FindIndex(tiles,t=>t.land==Land.Sea&&t.kind==Kind.Empty);
                if(sea>=0)shore=Pos(sea%N,sea/N);
                Check(!WalkLanding(shore,out _,out _),"refuse a landing on open water");
                int bridge=Array.FindIndex(tiles,t=>t.land==Land.Sea&&t.kind==Kind.Road);
                if(bridge>=0){
                    var p=Pos(bridge%N,bridge/N);
                    Check(Footing(ref p),"bridge deck supports walking");
                }
                int curb=MappedStreets.TileAt(foot);
                earth.pools[curb]=new Pool{id=curb,depth=.42f};
                var sample=foot;
                Check(!Footing(ref sample),"flood surface blocks travel");
                earth.pools.Remove(curb);
                var plan=Gardens.For(tiles).Get(tiles[park].garden);
                int entrance=Array.IndexOf(plan.cells,GardenPlan.Gate);
                Check(entrance>=0,"public garden entrance");
                if(entrance>=0){
                    var gate=plan.Center+plan.Local(entrance);
                    var inward=gate-GardenPlan.Dir(plan.Edge(entrance))*.1f;
                    int build=tiles[park].build;
                    tiles[park].build=0;
                    Check(sim.Geometry.Visit(gate,inward),"walk through a public garden gate");
                    plan.privateGate=true;
                    Check(!sim.Geometry.Visit(gate,inward),"private garden gate blocks visitors");
                    plan.privateGate=false;
                    tiles[park].build=build;
                }
                var field=new Tile[Count];int place=Index(19,18);
                field[place]=new Tile{kind=Kind.Homes,level=1};
                var geometry=new WalkField(field,null);
                Check(!geometry.Visit(Pos(18,18),Pos(20,18)),"cannot tunnel through a building");
                field[place]=new Tile{land=Land.Sea};
                Check(!geometry.Visit(Pos(18,18),Pos(20,18)),"cannot jump across a channel");
                EndWalk();Check(!onFoot&&rate==prior&&Pace>0&&start==cityHours&&
                    (cam.transform.position-eye).sqrMagnitude<.001f&&Abs(cam.fieldOfView-fov)<.001f,"restore zoom, orbit, speed and clock");
                SetSpeed(0);StartWalk();
                yield return Press(W/2+304,H-61);
                Check(!onFoot&&Pace==0&&rate==0,"return to a paused map from HUD");
                Open(Panel.City);yield return shot("ExploreSaved");
                cityEdits++;OpenBranches();
                yield return Press(W/2,H/2+9);
                Check(leaveAction!=null&&Unsaved,"warn before reloading over a dirty branch");
                if(leaveAction!=null)DecideLeave(false);
                Check(!Unsaved&&branch==test,"explicit branch discard reloads saved city");
                SetSpeed(0);
                Close();
            }finally{
                FinishSave();StopTrack();
                foreach(bool auto in new[]{false,true})
                    foreach(string ext in new[]{"",".bak",".preview",".tmp"})File.Delete(BranchFile(test,auto)+ext);
                Directory.Delete(scratch,true);
            }
            Debug.Log($"Explore finished {checks} checks, {failed} failures");
        }
    }
}
