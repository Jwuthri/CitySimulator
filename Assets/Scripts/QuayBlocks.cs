using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // The first four addresses extend the road. The final four face it,
        // leaving the intersection and the far end available for future turns.
        static readonly Kind[,] QuayMix={
            {Kind.Homes,Kind.Homes,Kind.Homes,Kind.Shops},
            {Kind.Shops,Kind.Homes,Kind.Offices,Kind.Shops},
            {Kind.Park,Kind.Park,Kind.Homes,Kind.Park},
            {Kind.Clinic,Kind.Park,Kind.Homes,Kind.Shops},
            {Kind.School,Kind.Homes,Kind.Park,Kind.Homes},
            {Kind.Fire,Kind.Park,Kind.Police,Kind.Park}
        };
        static readonly int[] QuaySteps={1,N,-1,-N};
        static readonly string[] QuayCompass={"East","North","West","South"};
        static readonly string[] QuayStyles={"Cottages","High street","Boulevard"};
        int quayKit=-1,quaySpot=-1,quayTurn,quayCost,quayStyle,quayCapacity,quayPosts,quayUpkeep;
        bool quayFlip,quayCorner;
        string quayIssue;
        readonly Tile[] quayLots=new Tile[8];
        readonly List<int> quaySites=new List<int>(4);
        readonly List<Tile> quayModels=new List<Tile>(4);
        QuayWard QuayDraft=>new QuayWard{anchor=quaySpot,heading=quayTurn,plan=quayKit,day=wallet.Day,style=quayStyle,flipped=quayFlip,corner=quayCorner};
        static int QuayCell(QuayWard w,int n){
            int step=QuaySteps[w.heading],side=QuaySteps[(w.heading+1)%4];
            if(w.flipped)side=-side;
            if(w.corner){
                // Two lengths of two road tiles, four outside frontages.
                if(n<2)return w.anchor+(n+1)*step;
                if(n<4)return w.anchor+2*step+(n-1)*side;
                if(n<6)return w.anchor+(n-3)*step-side;
                return w.anchor+3*step+(n-5)*side;
            }
            return w.anchor+(n<4?(n+1)*step:(n/2)*step+((n&1)==0?side:-side));
        }
        static Vector3 QuayPoint(int i)=>Pos(i%N,i/N);
        bool QuayAvailable(int plan){
            var t=wallet.quay;
            return t.mode==3||plan<=t.chapter||t.mode==2&&plan==1;
        }
        string QuayCheck(QuayWard w){
            int i=w.anchor;
            if(i<0||i>=Count||tiles[i].kind!=Kind.Road||tiles[i].land!=Land.Plain||tiles[i].slip!=0)
                return "Select a street on dry land";
            if(i%N<4||i%N>=N-4||i/N<4||i/N>=N-4)return "Too close to the map edge";
            for(int n=0;n<8;n++){
                int id=QuayCell(w,n);
                ref var old=ref tiles[id];
                if(old.kind!=Kind.Empty)return "Occupied land. Rotate or find a site.";
                if(old.district.Active||old.spanRoot!=0||old.garden!=0||old.metroStop||old.groundPlants!=0||earth.grades.ContainsKey(id))
                    return "Reserved land. Choose another street.";
                string problem=CheckSite(new Footprint(id%N,id/N,1,1));
                if(problem!=null)return problem;
            }
            return null;
        }
        // Validate all coordinates before they can reach the map or HUD.
        static void ValidateQuay(QuayTerm t){
            if(t.mode==0)return;
            if(t.mode<1||t.mode>3||t.difficulty<0||t.difficulty>2||t.chapter<0||t.chapter>6||t.chapter==6&&t.council||
                t.wards?.Length>Count/8)
                throw new System.IO.InvalidDataException("Invalid council term");
            if(t.wards==null)return;
            foreach(var w in t.wards){
                int i=w.anchor;
                if(i<0||i>=Count||i%N<4||i%N>=N-4||i/N<4||i/N>=N-4||
                    (uint)w.style>=QuayStyles.Length||(uint)w.plan>=QuayPlans.Length||(uint)w.heading>=4)
                    throw new System.IO.InvalidDataException("Invalid district plan");
            }
        }
        void QuayQuote(){
            quayCost=quayCapacity=quayPosts=quayUpkeep=0;
            for(int n=0;n<8;n++){
                Kind k=n<4?Kind.Road:QuayMix[quayKit,n-4];
                // Each street type actually changes road speed, architecture,
                // capacity and construction. Never put an office facade on a shop.
                int style=quayStyle;
                int model=k switch{
                    Kind.Road=>style==0?1:style==1?0:Catalog.Avenue,
                    Kind.Homes=>style==0?1:style==1?4:3,
                    Kind.Shops=>style==0?1:style==1?3:4,
                    Kind.Offices=>style==2?5:2,
                    Kind.Park=>style==0?1:style==1?2:3,
                    _=>style==2?3:2
                };
                Tile t=new Tile{kind=k,level=style==2&&Zoned(k)?2:1,design=model,
                    build=n<4?0:(quayKit>=3?4:2)+style};
                quayLots[n]=t;
                quayCost+=Catalog.Price(t)+(Zoned(k)?550+style*320:0);
                if(k==Kind.Homes)quayCapacity+=Catalog.Capacity(t);
                quayPosts+=Catalog.JobCapacity(t);
                quayUpkeep+=Catalog.FullUpkeep(t);
            }
            if(wallet.quay.mode==3)quayCost=0;
            else quayCost+=QuayWorks(wallet.quay);
            quayIssue=QuayCheck(QuayDraft);
            Preview();
        }
        void QuayOverlay(){
            view.HidePlan();
            quaySites.Clear();quayModels.Clear();
            Array.Clear(preview,0,Count);
            if(quaySpot>=0){
                var w=QuayDraft;
                for(int n=0;n<8;n++){
                    int id=QuayCell(w,n);
                    if(n>=4&&quayIssue==null){quaySites.Add(id);quayModels.Add(quayLots[n]);}
                    if((uint)id<Count)preview[id]=quayIssue!=null?Solid(0xff715a,190):
                        n<4?Solid(0xffd275,215):Solid(0x4bf5c2,202);
                }
            }
            if(quaySites.Count>0)view.ShowPlan(default,quayModels[0],pinInk,row:quaySites,models:quayModels,buildings:true);
            Shader.SetGlobalFloat("_ShowGrid",1);
            Shader.SetGlobalFloat("_OverlayActive",1);
            view.overlay.SetPixels32(preview);view.overlay.Apply(false);
        }
        void QuayCancel(){
            if(quayKit<0)return;
            quayKit=quaySpot=-1;quayIssue=null;Preview();
        }
        void QuayChoose(int kit){
            if(!QuayAvailable(kit)){Notify("Complete the current district to unlock more designs");return;}
            bool alternate=quayKit==kit;
            int prior=quaySpot;
            PickTool(0);quayKit=kit;quayWard=-1;
            if(!alternate)quayFlip=quayCorner=false;
            QuaySnap(Index(Clamp(RoundToInt(goal.x/Size),0,N-1),Clamp(RoundToInt(goal.z/Size),0,N-1)),26,true,alternate?prior:-1);
        }
        // Prefer free frontage facing the pointer. Clicking a busy street still
        // gives a useful conflict preview, never a silent relocation across town.
        void QuaySnap(int at,int radius,bool guide,int exclude=-1){
            int bx=at%N,bz=at/N,nearest=-1,best=-1,turn=0;
            float near=float.MaxValue,score=float.MaxValue;
            for(int x=Max(4,bx-radius);x<=Min(N-5,bx+radius);x++)
            for(int z=Max(4,bz-radius);z<=Min(N-5,bz+radius);z++){
                int i=Index(x,z);
                if(i==exclude||tiles[i].kind!=Kind.Road)continue;
                float d=(x-bx)*(x-bx)+(z-bz)*(z-bz);
                if(d<near){near=d;nearest=i;}
                for(int j=0;j<4;j++){
                    int h=(quayTurn+j)%4;
                    var w=new QuayWard{anchor=i,heading=h,plan=quayKit,corner=quayCorner,flipped=quayFlip};
                    float s=d+(QuayPoint(QuayCell(w,1))-QuayPoint(at)).sqrMagnitude/(Size*Size)*.4f;
                    if(s>=score||QuayCheck(w)!=null)continue;
                    best=i;turn=h;score=s;
                }
            }
            if(best<0&&exclude>=0){QuaySnap(at,radius,guide);return;}
            quaySpot=best>=0?best:nearest;quayTurn=turn;QuayQuote();
            if(guide&&best>=0)QuayLook(QuayDraft);
            else if(best<0)Notify("Choose a road with room for four new lots");
        }
        void QuayLook(QuayWard w){
            goal=(QuayPoint(QuayCell(w,1))+QuayPoint(QuayCell(w,2)))*.5f;
            goalTilt=51;goalDistance=264;
        }
        void QuayRotate(){quayTurn=(quayTurn+1)%4;QuayQuote();}
        void QuayBuild(){
            if(quayKit<0||!QuayAvailable(quayKit))return;
            QuayQuote();
            if(quayIssue!=null||wallet.Money<quayCost){Notify(quayIssue??"Insufficient funds");return;}
            var w=QuayDraft;
            var edit=new Edit{street=true,price=quayCost,quayBlock=true};
            for(int n=0;n<8;n++){
                int id=QuayCell(w,n);
                edit.ids.Add(id);edit.before.Add(tiles[id]);
                var lot=quayLots[n];lot.metroMask=tiles[id].metroMask;
                tiles[id]=lot;
            }
            var wards=wallet.quay.wards??Array.Empty<QuayWard>();
            quayWard=wards.Length;
            Array.Resize(ref wards,quayWard+1);wards[quayWard]=w;wallet.quay.wards=wards;
            QuayCancel();wallet.ApplyCash(-edit.price);
            Record(edit);ApplyEdit(edit);PlayBuild();quayDay=-1;
            Notify(QuayName(w,quayWard)+"   ·   Construction started");
        }
        void QuayUndoWard(){
            var wards=wallet.quay.wards;
            if(wards==null||wards.Length==0)return;
            Array.Resize(ref wards,wards.Length-1);wallet.quay.wards=wards;
            quayWard=wards.Length-1;quayDay=-1;
        }
        // A demolition, severed street or abandoned lot cannot satisfy a brief.
        int QuayRemaining(QuayWard w){
            if(tiles[w.anchor].kind!=Kind.Road)return -1;
            int days=0;
            for(int n=0;n<8;n++){
                var t=tiles[QuayCell(w,n)];
                if(t.kind!=(n<4?Kind.Road:QuayMix[w.plan,n-4])||n>=4&&(!t.connected||t.level<1&&t.build==0))return -1;
                days=Max(days,t.build);
            }
            return days;
        }
        int QuayFind(int plan,bool complete){
            var list=wallet.quay.wards;
            if(list!=null)for(int j=list.Length-1;j>=0;j--){
                var w=list[j];
                if(w.plan!=plan)continue;
                int days=QuayRemaining(w);
                if(days==0||days>0&&!complete)return j;
            }
            return -1;
        }
        void QuayPlant(){
            int j=QuayFind(4,true);
            if(j<0)return;
            var w=wallet.quay.wards[j];
            int center=QuayCell(w,3);
            var edit=new Edit();
            foreach(int dir in QuaySteps){
                int id=center+dir;
                if((uint)id>=Count||Abs(id%N-center%N)>1||tiles[id].district.Active||earth.grades.ContainsKey(id)||
                    CheckSite(new Footprint(id%N,id/N,1,1))!=null)continue;
                edit.ids.Add(id);edit.before.Add(tiles[id]);
                tiles[id]=new Tile{kind=Kind.Park,level=1,design=1,metroMask=tiles[id].metroMask};
                if(edit.ids.Count==2)break;
            }
            if(edit.ids.Count>0){Record(edit);ApplyEdit(edit);}
            else {QuayCash(2000);wallet.quay.support-=5;Notify("No park land left. Investment returned.");}
        }
    }
}
