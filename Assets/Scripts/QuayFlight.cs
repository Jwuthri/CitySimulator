using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator QuayFlight(){
            // A Unity exception normally stops only the coroutine. Fail the
            // standalone test as well so it cannot strand the shared player.
            Application.logMessageReceived+=QuayFailure;
            void QuayFailure(string message,string stack,LogType kind){
                if(kind==LogType.Exception||kind==LogType.Assert)Application.Quit(2);
            }
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Quay"));
            // On macOS dataPath is the app's Contents directory.
            var args=System.Environment.GetCommandLineArgs();
            int log=System.Array.IndexOf(args,"-logFile");
            if(log>=0&&log+1<args.Length&&Path.IsPathRooted(args[log+1]))
                folder=Path.GetDirectoryName(args[log+1]);
            Directory.CreateDirectory(folder);
            string file=Path.Combine(folder,System.Guid.NewGuid().ToString("N")+".tide");
            int failures=0;
            bool Check(bool ok,string test){
                if(!ok)failures++;
                Debug.Log("QUAY "+(ok?"PASS ":"FAIL ")+test);return ok;
            }
            IEnumerator Photo(string tag){
                // Diagnostics suppress live input, including camera easing.
                // Settle the very same targets that the player's controls use.
                focus=goal;tilt=goalTilt;angle=goalAngle;distance=goalDistance;PlaceCamera();
                for(int j=0;j<6;j++)yield return null;
                yield return new WaitForEndOfFrame();
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                img.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);img.Apply();
                File.WriteAllBytes(Path.Combine(folder,tag+"-"+Screen.width+".png"),img.EncodeToPNG());
                Destroy(img);
            }
            IEnumerator StartMode(int mode){
                if(!quayLobby)QuayWelcome();
                yield return null;
                yield return Press(Mathf.Max(56,W*.065f)+170,(H-642)/2+235+90*(mode-1));
                while(loadStage!=null)yield return null;
                SetSpeed(0);
                yield return null;
                Check(QuaySimple&&wallet.quay.mode==mode&&branch.Length>0,"start "+mode+" "+city+" pop "+sim.Stats.Population);
            }
            yield return Photo("title");
            yield return StartMode(1);
            yield return Photo("town");
            Check(sim.Stats.Population>0&&wallet.quay.resident>0,"living starter and recurring resident");
            yield return Press(W-355,50);
            Check(quayHelp&&frozen,"guide pauses time");yield return Press(W/2,H/2+165);
            yield return Press(W-89,H-58);
            Check(quayFull,"advanced tools");yield return Photo("classic");yield return Press(W/2,115);
            Check(QuaySimple,"return to districts");
            int original=wallet.Money;
            for(int j=0;j<6;j++){
                int plan=QuayPlan(wallet.quay);
                if(!Check(!wallet.quay.council&&plan==j&&QuayAvailable(plan)&&(j==5||!QuayAvailable(j+1)),"unlock "+j))break;
                yield return Press(185,255);
                if(!Check(quayKit==j&&quayIssue==null,"plan "+j+" "+quayIssue))break;
                if(j==0){
                    var old=QuayDraft;
                    yield return Press(W/2-115,H-139);
                    Check(quayCorner&&QuayCell(QuayDraft,3)!=QuayCell(old,3),"bend the street");
                    yield return Press(W/2-115,H-139);
                    yield return Press(W/2+40,H-247);
                    Check(quayFlip&&QuayCell(QuayDraft,4)==QuayCell(old,5),"mirror frontage");
                    yield return Press(W/2+40,H-247);
                    for(int h=0;h<4;h++)yield return Press(W/2-219,H-139);
                    Check(quayTurn==old.heading&&quaySpot==old.anchor&&quayIssue==null,"four rotations");
                    int cash=wallet.Money;wallet.Money=0;QuayBuild();wallet.Money=cash;
                    Check(history.Count==0&&quayKit==0,"reject unaffordable order");
                    yield return Photo("preview");
                    yield return Press(W/2+192,H-139);
                    Check(wallet.Money==original-quayCost&&history.Count==1,"single price and transaction");
                    yield return Press(W-204,H-56);
                    Check(wallet.Money==original&&wallet.quay.wards.Length==0&&QuayCheck(old)==null,"undo street, lots and budget");
                    yield return Press(185,255);
                }
                if(j==1){
                    int small=quayCost;
                    yield return Press(W/2-185,H-247);
                    Check(quayStyle==1&&quayCost>small&&Catalog.Mixed(quayLots[5]),"high street mixed-use alternative");
                    yield return Photo("high-street");
                    yield return Press(W/2-306,H-247);
                }
                yield return Press(W/2+192,H-139);
                if(!Check(wallet.quay.wards.Length==j+1&&quayKit<0,"commit "+j+" cash "+wallet.Money))break;
                if(j==0)yield return Photo("site");
                if(j==1){
                    int resident=wallet.quay.resident;
                    WriteSave(file,SnapshotNow());
                    try{Begin(false,ReadSave(file));}
                    catch(System.Exception e){Check(false,"reload "+e);break;}
                    finally{File.Delete(file);}
                    SetSpeed(0);
                    Check(wallet.quay.chapter==1&&wallet.quay.wards.Length==2&&wallet.quay.resident==resident&&wallet.TransitPass,"mid-build save and reload");
                }
                if(j==0){
                    yield return Press(110,H-57);
                    int day=wallet.Day;
                    for(int tick=0;tick<190&&wallet.Day==day;tick++)TickClock(.1f);
                    QuayTick();
                    Check(wallet.Day==day+1,"normal-speed clock advances from map view");
                    yield return Press(240,255);
                    Check(rate==3&&quayRestoreSpeed==1,"watch opening from normal speed");
                }
                for(int d=0;d<8&&!wallet.quay.council;d++){AdvanceCityDay();QuayTick();yield return null;}
                if(!Check(wallet.quay.council&&QuayRemaining(wallet.quay.wards[j])==0,"opened "+j+" day "+wallet.Day+" pop "+sim.Stats.Population+" jobs "+sim.Stats.Employed)){
                    for(int n=0;n<8;n++){
                        var tile=tiles[QuayCell(wallet.quay.wards[j],n)];
                        Debug.Log($"QUAY tile {tile.kind} connected {tile.connected} level {tile.level} build {tile.build} people {tile.people}");
                    }
                    break;
                }
                if(j==0){Check(rate==1,"restore chosen speed after opening");SetSpeed(0);}
                if(j==0||j==5)yield return Photo(j==0?"council":"election");
                yield return Press(W/2,H/2+(j==5?90:-6));
            }
            Check(wallet.quay.chapter==6&&wallet.quay.result>=50&&!wallet.quay.missed&&wallet.Outreach&&wallet.Filters,
                "full term and timely response cash "+wallet.Money+" vote "+wallet.quay.result+"%");
            goal=Grid.Pos(49,60);goalDistance=560;goalTilt=52;
            yield return Photo("districts");
            if(wallet.quay.chapter==6){
                yield return Press(196,207);
                Check(panel==Panel.Goals&&reportTab==6,"continue into city charter");
                Close();
            }
            yield return Press(W-70,50);
            Check(leaveAction!=null&&!quayLobby,"protect unsaved city before switching");leaveAction=null;
            quayDifficulty=2;
            yield return StartMode(2);
            yield return Press(185,255);
            Check(quayKit==1&&quayIssue==null,"mayor market start");
            yield return Photo("mayor");
            if(quayKit==1&&quayIssue==null){
                yield return Press(W/2+192,H-139);
                for(int d=0;d<4&&!wallet.quay.council;d++){AdvanceCityDay();QuayTick();yield return null;}
                Check(wallet.quay.council,"mayor opening");
                yield return Press(W/2,H/2+90);
                Check(wallet.quay.chapter==1&&!wallet.TransitPass&&QuayPlan(wallet.quay)==0,"normal fares and next housing project");
            }
            // Play out the other agenda on tight funding. Decline all
            // spending, let the actual deadline expire, then recover.
            for(int chapter=1;chapter<6;chapter++){
                if(wallet.quay.chapter!=chapter)break;
                if(chapter==3){
                    int deadline=wallet.quay.deadline;
                    for(int n=0;n<10&&wallet.Day<deadline;n++){AdvanceCityDay();QuayTick();yield return null;}
                    Check(wallet.Day==deadline&&!wallet.quay.missed,"deadline inclusive");
                    AdvanceCityDay();int prior=wallet.Money;QuayTick();quayDay=-1;QuayTick();
                    Check(wallet.quay.missed&&wallet.Money==prior-2500,"relief bill once");
                    yield return Photo("relief");
                }
                yield return Press(185,255);
                if(!Check(quayKit==QuayPlan(wallet.quay)&&quayIssue==null,"mayor site "+chapter+" "+quayIssue))break;
                yield return Press(W/2+192,H-139);
                for(int day=0;day<8&&!wallet.quay.council;day++){AdvanceCityDay();QuayTick();yield return null;}
                if(!Check(wallet.quay.council,"mayor agenda "+chapter+" day "+wallet.Day+" cash "+wallet.Money))break;
                if(chapter==5)yield return Photo("ballot");
                yield return Press(W/2,H/2+90);
            }
            Check(wallet.quay.chapter==6&&wallet.quay.missed&&wallet.quay.result>0,
                "tight-budget term after relief vote "+wallet.quay.result+"%");
            Check(!wallet.TransitPass&&!wallet.Filters&&!wallet.Outreach,"alternate policies");
            QuayCancel();
            // Compare the same starting village on either side of Standard.
            // Keep the same street type. On tight funding, spend on services,
            // meet the shorter clinic deadline and take the school grant.
            foreach(int difficulty in new[]{0,2}){
                quayDifficulty=difficulty;
                yield return StartMode(1);
                int low=wallet.Money;
                for(int j=0;j<6;j++){
                    QuayChoose(j);
                    if(quayIssue!=null||wallet.Money<quayCost)break;
                    QuayBuild();low=Mathf.Min(low,wallet.Money);
                    for(int d=0;d<8&&!wallet.quay.council;d++){AdvanceCityDay();QuayTick();yield return null;}
                    if(!wallet.quay.council)break;
                    QuayVote(j<5&&(difficulty==0||j!=2&&j!=4));
                    if(wallet.quay.council)QuayVote(false);
                }
                Check(wallet.quay.chapter==6&&low>=0&&!wallet.Insolvent,
                    QuayLevels[difficulty]+" village low "+low+" finish "+wallet.Money+" vote "+wallet.quay.result+"%");
            }
            yield return StartMode(3);
            int before=wallet.Money;
            yield return Press(W/2+106,H-57);
            yield return Press(W/2-72,H-247);
            Check(quayStyle==2&&quayLots[0].design==Catalog.Avenue&&quayCost==0,"sandbox boulevard");
            yield return Press(W/2+192,H-139);
            Check(wallet.quay.wards.Length==1&&wallet.quay.wards[0].plan==5&&wallet.Money==before,"sandbox civic square free");
            yield return Photo("sandbox");
            yield return Press(W/2+205,H-60);
            Check(tool==1,"road shortcut");
            PickTool(0);yield return null;
            yield return Press(W/2+404,H-60);
            Check(tool==10,"demolition shortcut");
            PickTool(0);yield return null;
            var invalid=new QuayTerm{mode=1,wards=new[]{new QuayWard{anchor=-1}}};
            bool refused=false;
            try{ValidateQuay(invalid);}catch(InvalidDataException){refused=true;}
            Check(refused,"reject invalid saved district");
            Application.logMessageReceived-=QuayFailure;
            Debug.Log("QUAY FINISHED failures="+failures);
            Application.Quit(failures==0?0:1);
        }
    }
}
