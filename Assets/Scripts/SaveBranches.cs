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
        bool pauseOnLoad,autosaveEnabled=true;
        GUIStyle branchField;
        string BranchStem=>liveControl?"Agent":"Fusion";
        string BranchFile(string name,bool automatic=false)=>Path.Combine(SaveFolder,
            BranchStem+(string.IsNullOrEmpty(name)?"":"--"+name)+(automatic?"-auto":"")+".tide");
        static bool BranchTitle(string s){
            if(string.IsNullOrWhiteSpace(s)||s.Length>24||s.EndsWith("-auto",StringComparison.OrdinalIgnoreCase))return false;
            foreach(char c in s)if(!char.IsLetterOrDigit(c)&&c!=' '&&c!='-'&&c!='_')return false;
            return true;
        }
        void OpenBranches(){
            FinishSave();branches.Clear();branches.Add("");
            string prefix=BranchStem+"--";
            try{
                if(Directory.Exists(SaveFolder))foreach(var path in Directory.GetFiles(SaveFolder,prefix+"*.tide")){
                    var key=Path.GetFileNameWithoutExtension(path).Substring(prefix.Length);
                    if(BranchTitle(key))branches.Add(key);
                }
            }catch(IOException e){Notify(e.Message);return;}catch(UnauthorizedAccessException e){Notify(e.Message);return;}
            branches.Sort(StringComparer.OrdinalIgnoreCase);
            branchIndex=Max(0,branches.IndexOf(branch));
            branchNote=null;branchDraft="";
            ReadCard(BranchFile(branches[branchIndex]));Open(Panel.Branches);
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
                branch=key;Close();Notify("Now saving to "+key);
            }catch(Exception e){Debug.LogWarning(e.Message);branchNote="Could not create this save.";}
        }
        void BranchSheet(){
            float x=W/2-214,y=H/2-302;
            Card(R(x,y,428,604));x+=25;
            Txt(R(x,y+19,325,38),"Save branches",22,White,true);
            if(Sym(R(x+345,y+20,33,33),24,"Back")){Open(Panel.City);return;}
            Txt(R(x,y+59,372,26),"Current save    ·    "+(branch==""?"Main city":branch),14,Muted,true);
            if(Button(R(x,y+95,41,35),"‹")){branchIndex=(branchIndex+branches.Count-1)%branches.Count;branchNote=null;}
            if(Button(R(x+337,y+95,41,35),"›")){branchIndex=(branchIndex+1)%branches.Count;branchNote=null;}
            string key=branches[branchIndex];
            string file=BranchFile(key);
            if(slotPath!=file)ReadCard(file);
            Txt(R(x+44,y+95,289,35),(key==""?"Main city":key)+"   ·   "+(branchIndex+1)+" / "+branches.Count,15,White,true,1);
            if(slot!=null)SlotCard(x,y+148);
            else Txt(R(x,y+150,378,127),HasSlot(file)?"No thumbnail available":"No manual save here yet",16,Muted,true,1);
            if(HasSlot(file)&&Button(R(x,y+292,378,39),"Load this save"+(slot!=null&&slot.version>0?"   ·   v"+slot.version:""),true)){
                try{
                    var data=ReadSave(file);
                    Begin(false,data);branch=key;Notify("Loaded "+(key==""?"main city":key));return;
                }catch(Exception e){branchNote="Could not load this save.";Debug.LogWarning(e.Message);}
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
            if(Button(R(x,y+536,378,42),"Create & switch",true))NewBranch();
        }
    }
}
