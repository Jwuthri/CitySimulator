using System;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Pair the write with the exact revision that was captured. A background
        // save finishing after another edit must never clear that newer change.
        readonly struct CityMark
        {
            readonly CitySim owner;
            readonly int version,edits,day;
            readonly double hours;
            readonly long money;
            public CityMark(Mayor m){
                owner=m.sim; version=m.sim.Revision; edits=m.cityEdits;
                hours=m.cityHours; day=m.wallet.Day; money=m.wallet.Money;
            }
            public bool Matches(Mayor m)=>owner==m.sim&&version==m.sim.Revision&&edits==m.cityEdits&&
                day==m.wallet.Day&&hours==m.cityHours&&money==m.wallet.Money;
        }
        int cityEdits;
        CityMark checkpoint,writing;
        DateTime lastWritten;
        bool lastAutomatic,allowQuit;
        System.Action leaveAction;
        string leaveLabel,leaveError;
        bool Unsaved=>sim!=null&&!checkpoint.Matches(this);
        string SaveStatus=>saveTask!=null?"Saving a copy…":lastWritten==default?"No save yet":
            (lastAutomatic?"Autosaved ":"Saved ")+lastWritten.ToString(lastWritten.Date==DateTime.Today?"HH:mm:ss":"d MMM HH:mm");
        void Saved(CityMark mark,DateTime when,bool automatic){
            checkpoint=mark;lastWritten=when;lastAutomatic=automatic;
        }
        void RestoreSaveStatus(Snapshot data){
            cityEdits=0;
            Saved(new CityMark(this),data?.written??default,data?.automatic??false);
            if(data?.resumeDirty==true)cityEdits++;
        }
        void LeaveCity(string label,System.Action next){
            FinishSave();
            if(!Unsaved){next();return;}
            leaveLabel=label;leaveAction=next;leaveError=null;
        }
        bool WantsQuit(){
            if(allowQuit||diagnostic||liveControl||sim==null)return true;
            if(liveParis?.playable==true){
                if(LiveViewer)ResumeParis(liveParis);
                FinishMidnight();FinishSave();
                if(Unsaved){hideUI=false;LeaveCity("Quit",QuitGame);return false;}
            }
            if(liveParis!=null)ExitLiveParis();
            LeaveHistory();
            FinishSave();
            if(!Unsaved)return true;
            hideUI=false;
            LeaveCity("Quit",QuitGame);
            return false;
        }
        void QuitGame(){
            if(ParisPlaying&&liveParis.previous.resumeDirty){
                ExitLiveParis();
                LeaveCity("Quit",QuitGame);
                return;
            }
            allowQuit=true;Application.Quit();
        }
        void DecideLeave(bool save){
            if(save){
                if(onFoot)EndWalk();
                if(!Save()){
                    leaveError="Save failed. Check free space and try again.";
                    return;
                }
            }
            var next=leaveAction;
            leaveAction=null;
            next?.Invoke();
        }
        void LeaveSheet(){
            float x=(W-504)/2,y=(H-256)/2;
            Card(R(x,y,504,256),22);
            x+=26;
            Txt(R(x,y+21,446,35),"Unsaved changes",23,White,true);
            Txt(R(x,y+65,446,26),city+"   /   "+(branch==""?"Main city":branch),15,Mint,true);
            Txt(R(x,y+94,450,26),lastWritten==default?"Leaving without saving will discard your changes.":SaveStatus+"   ·   Later changes will be lost.",14,Pearl);
            Txt(R(x,y+122,450,24),leaveError??(panel==Panel.Branches&&!branchAuto&&branches[branchIndex]==branch?"Reload the last manual save on this branch?":"Save to this branch before you leave?"),14,leaveError==null?Muted:Rose);
            if(Button(R(x,y+178,102,44),"Cancel"))leaveAction=null;
            if(HudLink(R(x+107,y+178,174,44),"Discard & "+leaveLabel.ToLowerInvariant(),Rose))DecideLeave(false);
            if((panel!=Panel.Branches||branchAuto||branches[branchIndex]!=branch)&&PrimaryButton(R(x+288,y+178,164,44),"Save & "+leaveLabel.ToLowerInvariant()))DecideLeave(true);
        }
    }
}
