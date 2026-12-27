using System.Collections;
using System.IO;
using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        Vector2? hudTestClick;
        IEnumerator Press(float x,float y){
            hudTestClick=new Vector2(x,y);
            for(int j=0;j<4&&hudTestClick.HasValue;j++)yield return null;
            yield return null;
        }
        IEnumerator Capture()
        {
            rate=1;
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            Debug.Log("QA writing to "+dir);
            IEnumerator Photo(string name){
                for(int j=0;j<5;j++)yield return null;
                yield return new WaitForEndOfFrame();
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                img.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);img.Apply();
                File.WriteAllBytes(dir+name+".png",img.EncodeToPNG());Destroy(img);
            }
            yield return Photo("Arrival");
            quick=true;yield return Photo("Fast"); quick=false;rate=1;
            float before=Time.realtimeSinceStartup;
            for(int i=0;i<90;i++)yield return null;
            Debug.Log("QA average fps "+90/(Time.realtimeSinceStartup-before)+" at "+Screen.width+" by "+Screen.height);
            float[] times=new float[450];
            rate=3;
            before=Time.realtimeSinceStartup;
            for(int j=0;j<times.Length;j++){
                angle+=.8f;distance=357+167*Mathf.Sin(j*.022f);PlaceCamera();
                yield return null;times[j]=Time.unscaledDeltaTime;
            }
            System.Array.Sort(times);
            Debug.Log("QA flyover (8x sim) fps "+times.Length/(Time.realtimeSinceStartup-before)+", p99 frame ms "+times[445]*1000);
            rate=0;
            noticeEnd=0;angle=-24;tilt=27;distance=142;focus=Grid.Pos(55,53)+Vector3.up*7;PlaceCamera();
            yield return Photo("Center");
            clock=17.25f;angle=-24;tilt=26;distance=188;focus=Grid.Pos(57,49)+Vector3.up*12;PlaceCamera();
            yield return Photo("Fair");
            clock=22;angle=34;tilt=37;distance=296;focus=Grid.Pos(54,55)+Vector3.up*8;PlaceCamera();
            yield return Photo("Moonlight");
            clock=10.5f;angle=-12;tilt=55;distance=658;focus=Grid.Pos(61,58);PlaceCamera();
            noticeEnd=0;
            Open(Panel.Budget);
            yield return Photo("Ledger");
            Close();
            Open(Panel.Goals);
            yield return Photo("Goals");Close();
            Open(Panel.Census);
            yield return Photo("Stats");Close();
            Open(Panel.New);yield return Photo("Cities");Close();
            PickTool(2);
            yield return Press(22+16+90*2+45,189);
            yield return Press(22+16+90*3+45,100+58+124+37);
            if(design[2]!=2||tier[2]!=3)Debug.LogError("Design picker failed");
            yield return Photo("Housing");
            int moneyBefore=wallet.Money;
            yield return Press(296,126);
            yield return Press(W-198,514);
            Tile sample=Choice();sample.build=Catalog.Duration(sample)-modelDay;
            if(panel!=Panel.Study || Catalog.Stage(sample)!=2 || modelPlaying)
                Debug.LogError("Build preview stage failed");
            yield return Photo("Preview");
            yield return Press(W-198,514);
            yield return Press(W-67,426);
            if(modelTurns!=1||wallet.Money!=moneyBefore)Debug.LogError("Build preview rotation or cost failed");
            yield return Press(W-72,514);
            if(modelDay!=Catalog.Duration(sample))Debug.LogError("Build preview completion failed");
            yield return Photo("PreviewComplete");
            for(int k=3;k<=9;k++){PickTool(k);yield return null;yield return null;}
            PickTool(0);
            Open(Panel.Buses);
            angle=-12;tilt=57;distance=142;focus=Grid.Pos(54,54)+Vector3.up*4;PlaceCamera();
            yield return Photo("Buses");
            busIndex=2;
            ChangeStop(Grid.Index(54,54));ChangeStop(Grid.Index(56,54));
            if(!buses.Lines[2].Active)Debug.LogError("New bus line failed");
            ChangeStop(-1);UndoEdit();
            if(!buses.Lines[2].Active)Debug.LogError("Bus undo failed");
            UndoEdit();UndoEdit();busIndex=0;
            noticeEnd=0;Open(Panel.People);yield return Photo("People");Browse(true);
            if(!sim.TryCitizen(personId,out var rider))Debug.LogError("Bus rider lookup failed");
            else {
                localTime=(rider.StartMinute-rider.Commute*.72f)/60;
                focus=PersonPosition();angle=14;distance=260;tilt=50;PlaceCamera();
                yield return Photo("Resident");
            }
            int identity=personId;
            Close();Region();angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;PlaceCamera();
            yield return Photo("Region");
            focus=Grid.Pos(41,49);distance=214;tilt=49;angle=15;PlaceCamera();
            yield return Photo("Boulevard");
            angle=-12;tilt=55;distance=658;focus=Grid.Pos(61,58);PlaceCamera();
            tool=1;anchor=Grid.Index(40,73);hover=Grid.Index(51,77);Preview();
            yield return Photo("Road");
            Commit();
            if(tiles[Grid.Index(40,73)].kind!=Kind.Road)Debug.LogError("Construction failed");
            UndoEdit();
            if(tiles[Grid.Index(40,73)].kind!=Kind.Empty)Debug.LogError("Undo failed");
            PickTool(0);Open(Panel.Help);yield return Photo("Guide");Close();
            Open(Panel.Inspect);selected=Grid.Index(55,57);yield return Photo("Info");Close();
            Save();Save();Save();
            int saved=sim.Stats.Population,day=wallet.Day;
            Begin(false);yield return null;
            if(sim.Stats.Population!=0)Debug.LogError("Empty city failed");
            Close();PickTool(11);
            int a=Grid.Index(43,63),b=Grid.Index(41,50),end=Grid.Index(56,55);
            hover=a;ClickCurve();hover=b;ClickCurve();hover=end;Preview();
            angle=-8;tilt=58;distance=412;focus=Grid.Pos(48,56);PlaceCamera();
            yield return Photo("Curve");
            ClickCurve();
            if(tiles[a].kind!=Kind.Road||tiles[end].kind!=Kind.Road)Debug.LogError("Curve construction failed");
            UndoEdit();
            if(tiles[a].kind!=Kind.Empty)Debug.LogError("Curve undo failed");
            void Place(int kind,int x,int z,int length=1){
                PickTool(kind);anchor=Grid.Index(x,z);hover=Grid.Index(x+length-1,z);
                Preview();Commit();anchor=-1;
            }
            Place(1,46,58,14);Place(6,46,59);Place(7,47,59);
            design[2]=3;tier[2]=3;Place(2,50,59,4);
            design[3]=2;Place(3,55,59,3);
            PickTool(0);
            noticeEnd=0;
            yield return Press(94,H-211);
            if(panel!=Panel.Projects||building.Count!=2||waiting.Count!=7)Debug.LogError("Project index failed");
            yield return Press(W-125,190);
            yield return Photo("Waiting");
            yield return Press(W-230,252);
            if(watchLot<0||sim.WaitingOn(watchLot,out _)!=Permit.Both)Debug.LogError("Waiting site status failed");
            yield return Photo("Utilities");
            int priorDay=wallet.Day;
            yield return Press(W-270,626);
            if(wallet.Day!=priorDay+1||rate!=0)Debug.LogError("Construction single day failed");
            Close();
            Open(Panel.Inspect);selected=Grid.Index(51,59);Preview();
            int levels=0;
            angle=-24;tilt=28;distance=84;focus=Grid.Pos(51,59)+Vector3.up*6;PlaceCamera();
            noticeEnd=0;
            for(int t=0;t<72;t++){
                sim.Step();view.Changed();view.Rebuild(true);
                var project=tiles[selected];
                if(project.level==0)continue;
                int stage=Catalog.Progress(project);
                int m=stage<20?0:stage<40?1:stage<77?2:stage<100?3:4;
                if(m==levels && (m!=2||stage>=62)){
                    yield return Photo("Stage"+m);
                    if(m==2){
                        int inspected=selected;
                        OpenProjects();
                        yield return Photo("Projects");
                        Watch(inspected);
                        yield return Photo("Watch");
                        int remaining=tiles[inspected].build;
                        Save(true);FinishSave();
                        Snapshot progress=ReadSave(FileName(true));
                        if(progress.tiles[inspected].build!=remaining || progress.tiles[inspected].income!=3)
                            Debug.LogError("Mid-build persistence failed");
                        yield return Press(W-270,626);
                        if(tiles[inspected].build!=remaining-1||rate!=0)Debug.LogError("Watching project failed");
                        Close();
                        Open(Panel.Inspect);selected=inspected;Preview();
                    }
                    levels++;
                    if(levels==5)break;
                }
            }
            if(levels!=5||tiles[selected].design!=3||tiles[selected].income!=3)Debug.LogError("Building stages failed at "+levels);
            else Debug.Log("QA three-click road, undo, bus editor, income and all construction stages passed");
            Debug.Log("QA construction list, permit, day control, staged preview and mid-build save checks finished");
            Save(true);FinishSave();
            LoadCity(false);
            if(sim.Stats.Population!=saved||wallet.Day!=day||!sim.TryCitizen(identity,out _)||!buses.Lines[0].Active)Debug.LogError("Save and load failed");
            else Debug.Log("QA save round trip passed");
            yield return null;
            yield return Press(264,53);
            bool ok=rate==0;
            yield return Press(W-437,53);
            ok &= panel==Panel.Budget;
            yield return Press(W-65,100+394);
            ok &= wallet.TransitPass && sim.Stats.Policies>0;
            yield return Press(W-437,53);
            ok &= panel==Panel.None;
            yield return Press(W/2-320,H-77);
            ok &= tool==1;
            yield return Press(120,49);
            ok &= panel==Panel.City;
            yield return Press(W/2,H/2+20);
            ok &= panel==Panel.New;
            if(!ok)Debug.LogError("QA failed HUD controls, rate "+rate+", panel "+panel+", tool "+tool+", transit "+wallet.TransitPass);
            else Debug.Log("QA toolbar, budget, transit and menu clicks passed");
            Close();
            var args=System.Environment.GetCommandLineArgs();
            int file=System.Array.IndexOf(args,"-havenLegacyTest");
            if(file>=0&&file+1<args.Length){
                var old=ReadSave(args[file+1]);
                Begin(false,old);rate=0;
                Debug.Log("QA imported v1 copy, population "+sim.Stats.Population+" at day "+wallet.Day);
                yield return null;
            }
            for(int id=1;id<=4;id++){
                float start=Time.realtimeSinceStartup;
                Begin(true,null,false,id);rate=1;
                float init=Time.realtimeSinceStartup-start;
                yield return Photo("City"+id);
                start=Time.realtimeSinceStartup;
                for(int f=0;f<75;f++)yield return null;
                float fps=75/(Time.realtimeSinceStartup-start);
                Debug.Log("QA "+city+" "+sim.Stats.Population+" residents, "+sim.Stats.BusRiders+" bus commuters, init "+init.ToString("F2")+"s, fps "+fps.ToString("F1")+", unserved "+sim.Stats.Unserved+" / isolated "+sim.Stats.Disconnected);
                if(!buses.Lines[0].Active||!buses.Lines[1].Active||sim.Stats.Population<=0||view.heights[WorldCities.Landmark(id)]<22)Debug.LogError("City check failed for "+city);
                int at=WorldCities.Landmark(id);
                focus=Grid.Pos(at%Grid.N,at/Grid.N)+Vector3.up*(id==2?15:43);distance=id==2?294:228;tilt=23;PlaceCamera();
                noticeEnd=0;yield return Photo("Landmark"+id);
                if(id==4){
                    rate=0;Save();LoadCity(false);
                    if(Bay.World!=id||!buses.Lines[0].Active)Debug.LogError("World reload failed");
                }
            }
            Begin(false,null,true);Close();rate=0;yield return Photo("Delta");
            if(!Bay.Delta||Bay.World!=0||sim.Stats.Population!=0)Debug.LogError("Delta start failed");
            Open(Panel.New);
            yield return Press(W/2+234,H/2-251);
            yield return Press(W/2+270,H/2+105);
            if(citySelection!=7)Debug.LogError("Eastbank selection failed");
            yield return Press(W/2+252,H/2+245);
            rate=0;
            if(city!=DenseName||sim.Stats.Population!=100000)Debug.LogError("Eastbank startup failed");
            yield return Photo("Eastbank");
            int resident=-1;
            for(int i=0;i<tiles.Length;i++)if(sim.TryResident(i,0,out var occupant)){resident=occupant.Id;break;}
            int savedPopulation=sim.Stats.Population;
            float saveStart=Time.realtimeSinceStartup;
            Save(true);FinishSave();
            float seconds=Time.realtimeSinceStartup-saveStart;
            LoadCity(true);
            bool restored=city==DenseName&&sim.Stats.Population==savedPopulation&&sim.TryCitizen(resident,out _);
            foreach(var line in buses.Lines)restored&=line.Active;
            if(!restored)Debug.LogError("Eastbank round trip failed");
            else Debug.Log($"QA Eastbank menu, 100k save, resident lookup and eight lines passed. Save incl IO {seconds:F2}s");
            Debug.Log("QA finished");
            Application.Quit();
        }
    }
}
