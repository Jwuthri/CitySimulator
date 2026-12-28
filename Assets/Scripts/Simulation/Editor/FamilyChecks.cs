using System;
using Unity.Mathematics;
using UnityEngine;

namespace Haven
{
    public static class FamilyChecks
    {
        static void Check(bool ok,string reason){
            if(!ok)throw new InvalidOperationException("Family check failed. "+reason);
        }

        public static void Run(){
            const int size=16,a=7*size+5,work=a+1,b=a+2,c=b+1;
            var lots=new Tile[size*size];
            for(int j=2;j<13;j++)lots[8*size+j].kind=Kind.Road;
            lots[a]=new Tile{kind=Kind.Homes,mapped=true,level=4,people=2};
            lots[b]=new Tile{kind=Kind.Homes,mapped=true,level=4,people=1};
            lots[c]=new Tile{kind=Kind.Homes,mapped=true,level=4,people=1};
            lots[work]=new Tile{kind=Kind.Shops,mapped=true,level=3};
            lots[a+2*size].kind=Kind.Power;lots[b+2*size].kind=Kind.Water;
            int oldAge=81+(int)(math.hash(new uint2(4u,71u))%17);
            CitizenRecord Person(int id,int home,int born,int job)=>new CitizenRecord{
                Id=id,Home=home,BirthDay=born,Work=job,Health=96,Leisure=83};
            var state=new CityState{Day=17,SocialStarted=true,
                Citizens=new[]{Person(2,a,-30*360,work),Person(4,a,19-oldAge*360,-1),
                    Person(3,b,-31*360,work),Person(5,c,18-65*360,work)},
                Bonds=new[]{new SocialBond{A=2,B=3,Partner=true,Days=17,LastDay=17,Score=100}},
                Families=new[]{new FamilyMember{Id=4,FirstChild=3},new FamilyMember{Id=3,Parent=4}}};
            using var initial=new CitySim(lots,size,state);
            var snapshot=initial.CaptureState();
            snapshot.Accounts[0].Savings=12000;
            snapshot.Accounts[1].Savings=10000;
            using var city=new CitySim((Tile[])lots.Clone(),size,snapshot);
            city.Step();city.Conversation(2,3);
            Check(city.Relation(2,3).Married&&city.Family(3).Spouse==2&&city.Family(2).Spouse==3,"wedding");
            Check(city.TryCitizen(5,out var retiree)&&retiree.Age==65&&retiree.Work<0&&city.State.Milestones.Retirements==1,"retirement");
            var save=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            using var replay=new CitySim((Tile[])city.Tiles.Clone(),size,save);
            city.Step();replay.Step();
            Check(city.TryResident(a,1,out var baby)&&baby.BirthDay==19&&baby.Age==0&&baby.Work<0,"new baby");
            Check(city.State.Milestones.LatestBirth==baby.Id&&city.State.Milestones.LatestWedding>0,"family shortcuts");
            Check(city.Family(baby.Id).Parent==2&&city.Family(baby.Id).OtherParent==3&&city.Family(3).FirstChild==baby.Id,"parents");
            Check(!city.TryCitizen(4,out _)&&city.State.Milestones.Deaths==1&&city.State.Milestones.Births==1,"turnover");
            Check(city.Family(3).Inherited==6000&&city.TryCitizen(3,out var heir)&&city.TryHousehold(heir,out var account)&&account.Savings==16000,"inheritance");
            Check(city.TryCitizen(2,out var partner)&&city.TryHousehold(partner,out var debit)&&debit.Savings==6000,"estate debit");
            replay.Refresh();
            Check(replay.Family(baby.Id).Parent==2&&replay.Family(3).Inherited==6000&&replay.State.Milestones.Weddings==1,"replay and refresh");
            Debug.Log("Family checks passed. Marriage, birth, retirement, estates and save replay.");
        }
    }
}
