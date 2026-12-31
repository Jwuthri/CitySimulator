using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        string branch="",branchDraft="",branchNote;
        readonly List<string> branches=new();
        int branchIndex;
        bool pauseOnLoad,branchAuto,autosaveEnabled=true;
        GUIStyle branchField;
        string BranchStem=>liveControl?"Agent":"Fusion";
        string BranchFile(string name,bool automatic=false)=>Path.Combine(SaveFolder,
            BranchStem+(string.IsNullOrEmpty(name)?"":"--"+name)+(automatic?"-auto":"")+".tide");
        string NewUnionBranch()=>UnusedBranch("SF Google Earth");
        string UnusedBranch(string stem){
            string key=stem;
            for(int n=2;HasSlot(BranchFile(key))||HasSlot(BranchFile(key,true));n++)key=stem+" "+n;
            return key;
        }
        static bool BranchTitle(string s){
            if(string.IsNullOrWhiteSpace(s)||s.Length>24||s.EndsWith("-auto",StringComparison.OrdinalIgnoreCase))return false;
            foreach(char c in s)if(!char.IsLetterOrDigit(c)&&c!=' '&&c!='-'&&c!='_')return false;
            return true;
        }
        void OpenBranches(){
            FinishSave();compareMode=false;branches.Clear();branches.Add("");
            string prefix=BranchStem+"--";
            try{
                // A previous copy or an autosave may be all that survived.
                var found=new HashSet<string>(StringComparer.Ordinal);
                if(Directory.Exists(SaveFolder))foreach(var path in Directory.GetFiles(SaveFolder,prefix+"*.tide*")){
                    var name=Path.GetFileName(path);
                    if(name.EndsWith(".bak",StringComparison.Ordinal))name=name[..^4];
                    if(!name.EndsWith(".tide",StringComparison.Ordinal))continue;
                    var key=name.Substring(prefix.Length,name.Length-prefix.Length-5);
                    if(key.EndsWith("-auto",StringComparison.Ordinal))key=key[..^5];
                    if(BranchTitle(key)&&found.Add(key))branches.Add(key);
                }
            }catch(IOException e){Notify(e.Message);return;}catch(UnauthorizedAccessException e){Notify(e.Message);return;}
            branches.Sort(StringComparer.OrdinalIgnoreCase);
            branchDraft="";ReadRecent();
            SelectBranch(Max(0,branches.IndexOf(branch)));
            Open(Panel.Branches);
        }
        void SelectBranch(int index){
            branchIndex=index;branchNote=null;
            string key=branches[index];
            branchAuto=!HasSlot(BranchFile(key))&&HasSlot(BranchFile(key,true));
            ReadCard(BranchFile(key,branchAuto));
        }
        void NewBranch(){
            string key=branchDraft.Trim();
            if(!BranchTitle(key)){branchNote="Use letters, digits, spaces, dashes or underscores.";return;}
            string path=BranchFile(key);
            if(HasSlot(path)||HasSlot(BranchFile(key,true))){branchNote="This name is already in use.";return;}
            try{
                FinishSave();
                var snapshot=SnapshotNow();
                WriteSave(path,snapshot);StoreCard(path,DescribeSave(snapshot));
                branch=key;Saved(new CityMark(this),DateTime.Now,false);Close();Notify("Now saving to "+key);
            }catch(Exception e){Debug.LogWarning(e.Message);branchNote="Could not create this save.";}
        }
        void BranchSheet(){
            if(compareMode){ComparisonSheet();return;}
            float x=W/2-214,y=H/2-302;
            RecentRow(x,y);
            Card(R(x,y,428,604));x+=25;
            Txt(R(x,y+19,325,38),"Save branches",22,White,true);
            if(Sym(R(x+345,y+20,33,33),24,"Back")){Open(Panel.City);return;}
            if(HudLink(R(x+230,y+52,147,34),"Compare saves",Mint))OpenComparison();
            Txt(R(x,y+59,227,26),"Current save    ·    "+(branch==""?"Main city":branch),14,Muted,true);
            if(Button(R(x,y+95,41,35),"‹"))SelectBranch((branchIndex+branches.Count-1)%branches.Count);
            if(Button(R(x+337,y+95,41,35),"›"))SelectBranch((branchIndex+1)%branches.Count);
            string key=branches[branchIndex];
            bool manual=HasSlot(BranchFile(key)),automatic=HasSlot(BranchFile(key,true));
            if(manual&&automatic&&Button(R(x,y+292,147,39),branchAuto?"View manual":"View autosave")){
                branchAuto=!branchAuto;branchNote=null;
            }
            string file=BranchFile(key,branchAuto);
            if(slotPath!=file)ReadCard(file);
            Txt(R(x+44,y+95,289,35),(key==""?"Main city":key)+"   ·   "+(branchIndex+1)+" / "+branches.Count,15,White,true,1);
            if(slot!=null)SlotCard(x,y+148);
            else Txt(R(x,y+150,378,127),HasSlot(file)?File.Exists(file)?"No thumbnail available":"Previous backup available":"No save here yet",16,Muted,true,1);
            int inset=manual&&automatic?157:0;
            if(HasSlot(file)&&Button(R(x+inset,y+292,378-inset,39),branchAuto?"Load autosave":"Load manual save")){
                LeaveCity("Load",()=>{
                    if(!diagnostic){LoadWithStages(branchAuto,null,key);return;}
                    try{
                        var data=ReadSlot(branchAuto,null,out bool backup,out _,key);
                        Begin(false,data);branch=key;
                        Notify(unavailablePack?"Local style missing. City originals restored.":
                            "Loaded "+(key==""?"main city":key)+(backup?" from backup":branchAuto?" from autosave":""));
                    }catch(Exception e){branchNote="Could not load this save.";Debug.LogWarning(e.Message);}
                });
                return;
            }
            if(Button(R(x,y+349,184,35),pauseOnLoad?"Load paused":"Load running",pauseOnLoad))pauseOnLoad=!pauseOnLoad;
            if(Button(R(x+194,y+349,184,35),autosaveEnabled?"Autosave every 3 min":"Autosave off",autosaveEnabled)){
                autosaveEnabled=!autosaveEnabled;autoTime=Time.unscaledTime+180;
            }
            Fill(R(x,y+406,378,1),Line);
            Txt(R(x,y+421,378,30),"Branch from the current city",16,White,true);
            branchField??=new GUIStyle(GUI.skin.textField){font=normal,fontSize=16,alignment=TextAnchor.MiddleLeft,
                padding=new RectOffset(11,9,0,0),normal={background=null,textColor=White},focused={background=null,textColor=White}};
            var field=R(x,y+457,378,40);Fill(field,Recess,6);
            branchDraft=GUI.TextField(field,branchDraft,24,branchField);
            if(branchDraft=="")Txt(R(x+12,y+457,340,40),"New save name",14,Muted);
            Txt(R(x,y+501,378,28),branchNote??"Each branch has its own save and autosave.",13,branchNote==null?Muted:Rose);
            if(PrimaryButton(R(x,y+536,378,42),"Create & switch"))NewBranch();
        }
    }
}
