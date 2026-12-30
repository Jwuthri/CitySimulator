using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    internal static class ShopAccess {
        // At most 85 addresses within six links. Use the same search for
        // the proposed walking leg and the daily freight allocation.
        internal static int Walk(int front,int road,NativeArray<Tile> map,int size,out FixedList64Bytes<int> path){
            path=default;
            if((uint)front>=map.Length||(uint)road>=map.Length||Journey.Blocks(front,road,size)>6||
                map[front].kind!=Kind.Road||map[front].submergedRoad)return -1;
            FixedList512Bytes<int> q=default,parent=default;
            q.Add(front);parent.Add(-1);
            int head=0;
            for(int d=0;d<=6;d++){
                int end=q.Length;
                while(head<end){
                    int i=head++,at=q[i];
                    if(at==road){
                        for(;i>=0;i=parent[i])path.Add(q[i]);
                        return d;
                    }
                    if(d==6)continue;
                    for(int k=0;k<4;k++){
                        int next=at+(k==0?1:k==1?-1:k==2?size:-size);
                        if((uint)next>=map.Length||Journey.Blocks(at,next,size)!=1||map[next].kind!=Kind.Road||map[next].submergedRoad)continue;
                        int j=0;while(j<q.Length&&q[j]!=next)j++;
                        if(j==q.Length){q.Add(next);parent.Add(i);}
                    }
                }
            }
            return -1;
        }
        internal static int Receive(int lot,int front,NativeArray<Site> sites,NativeArray<Tile> map,int size,out int steps){
            int road=map[lot].serviceCurb-1;
            if((uint)road<map.Length){
                var t=map[road];int mate=t.loadingMate-1;
                if((uint)mate<map.Length&&CurbWindow.Pair(road,t,mate,map[mate],size)&&
                    CurbWindow.Serves(road,t.loadingSide,lot,size)&&Journey.VehicleGroup(road,sites,map)!=0&&
                    Journey.VehicleGroup(mate,sites,map)==Journey.VehicleGroup(road,sites,map)&&
                    (steps=Walk(front,road,map,size,out _))>=0)return road;
            }
            return Journey.Loading(front,sites,map,size,out steps);
        }
    }
    public sealed partial class CitySim {
        internal int CurbWalk(int lot,int road,out FixedList64Bytes<int> path)=>ShopAccess.Walk(Frontage(lot),road,map,size,out path);
    }
    public sealed partial class Mayor {
        int receivingShop=-1,curbChoice;
        int receivingFrom=6,receivingUntil=13;
        readonly List<int> receivingOptions=new();
        bool OfferCurb(int lot,int road,out bool flip){
            int side=Streets.CurbDirection(tiles,road);
            flip=side>=0&&!CurbWindow.Serves(road,side,lot,N);
            if(side<0||!CurbWindow.Serves(road,flip?side^2:side,lot,N))return false;
            bool old=otherCurb;otherCurb=flip;
            string error=CurbQuote(road,out int mate,out int dir);otherCurb=old;
            var t=tiles[road];
            return error==null&&(t.loadingMate==0||t.loadingSide==dir&&CurbWindow.Pair(road,t,mate,tiles[mate],N))&&sim.CurbWalk(lot,road,out _)>0;
        }
        void BrowseCurb(int lot){
            receivingShop=lot;curbChoice=0;receivingFrom=6;receivingUntil=13;receivingOptions.Clear();
            int front=sim.Frontage(lot);if(front<0)return;
            for(int d=1;d<=6;d++)for(int y=-d;y<=d;y++)for(int x=-d;x<=d;x++){
                int r=front+x+y*N;
                if((uint)r<Count&&Journey.Blocks(front,r,N)==d&&CurbWindow.Ordinary(tiles[r])&&OfferCurb(lot,r,out _))receivingOptions.Add(r);
            }
        }
        void ChooseCurb(int lot,int road){
            if(!OfferCurb(lot,road,out bool flip)){BrowseCurb(lot);return;}
            int prior=selected,a=curbStart,b=curbEnd;bool old=otherCurb;
            selected=road;otherCurb=flip;curbStart=receivingFrom;curbEnd=receivingUntil;
            ApplyCurb(false,lot);
            selected=prior;otherCurb=old;curbStart=a;curbEnd=b;receivingShop=-1;
        }
        void ReceivingCard(float x,float y,int lot){
            if(Button(R(x,y+277,104,33),"Back")){receivingShop=-1;return;}
            if(receivingOptions.Count==0){
                Txt(R(x,y+95,304,52),"Need two clear 16 m bays within six walking links. Avoid stops and drives.",13,Gold);
                return;
            }
            int r=receivingOptions[curbChoice];
            if(!OfferCurb(lot,r,out bool flip)){BrowseCurb(lot);return;}
            var t=tiles[r];bool installed=t.loadingMate>0;
            int a=installed?t.loadingStart:receivingFrom,b=installed?t.loadingEnd:receivingUntil;
            bool old=otherCurb;otherCurb=flip;CurbQuote(r,out int mate,out _);otherCurb=old;
            int lost=traffic.Parking.Displaced(r,mate,a*60,b*60,out _);
            int steps=sim.CurbWalk(lot,r,out var path);
            Vector2 At(int id)=>Project(Curves.Center(tiles,id));
            DesignLine(At(mate),At(r),9,Gold);
            for(int i=1;i<path.Length;i++)DesignLine(At(path[i-1]),At(path[i]),4,Mint);
            var plan=tiles[lot];ParcelBook.For(tiles).sites.TryGetValue(lot,out var site);
            var entrance=SurveyAccessForRow(lot,plan,sim.Frontage(lot),site?.fit.yaw??view.LotFacing(lot,plan),site);
            if(entrance.fromStreet==null){Txt(R(x,y+92,304,25),"Restore the entrance first",14,Gold);return;}
            var last=At(path[path.Length-1]);
            foreach(var point in entrance.fromStreet.points){
                var next=Project(point);DesignLine(last,next,4,Mint);last=next;
            }
            if(!installed&&Button(R(x+111,y+277,193,33),"Shift window +1 hour")){
                receivingFrom=(receivingFrom+1)%18;receivingUntil=receivingFrom+7;
            }
            Txt(R(x,y+92,304,25),$"Bay {curbChoice+1} / {receivingOptions.Count}    ·    "+Location(r),14,Mint,true);
            Txt(R(x,y+120,304,25),$"{a:00}:00 – {b:00}:00    ·    {steps} links to entrance",13,White);
            Txt(R(x,y+148,304,25),installed?"Existing reservation":$"2 spaces reserved   ·   {lost} stays displaced",13,White);
            Txt(R(x,y+176,304,25),"Parking resumes when the window ends",13,Pearl);
            if(Button(R(x,y+206,132,37),"Next pair"))curbChoice=(curbChoice+1)%receivingOptions.Count;
            if(PrimaryButton(R(x+139,y+206,165,37),installed?"Use this pair":"Reserve   $"+CurbWindow.Price))ChooseCurb(lot,r);
        }
    }
}
