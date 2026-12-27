using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // A deterministic game clock lets a match resume at any speed, including
    // after a load or a jump over half-time. Positions are in stadium metres.
    internal readonly struct Football
    {
        readonly int seed,play,side;
        readonly float second;
        readonly bool secondHalf;
        internal readonly int home,away;
        internal readonly float elapsed;
        internal readonly bool playing,half,goal;
        internal Football(VenueEvent e,float minute){
            seed=e.Seed;
            float wall=minute-e.start;
            secondHalf=wall>=60;
            half=wall>=45&&wall<60;
            playing=wall>=0&&wall<105&&!half;
            elapsed=Clamp(wall-(secondHalf?15:half?wall-45:0),0,90);
            play=Min(89,FloorToInt(elapsed));
            second=(elapsed-play)*60;
            side=(play%2==0?1:-1)*(secondHalf?-1:1);
            home=away=0;goal=false;
            for(int i=0;i<=play;i++){
                if(i==play&&second<57)break;
                if(!Scores(seed,i))continue;
                if(i%2==0)home++;else away++;
                if(i==play&&playing)goal=true;
            }
        }
        static bool Scores(int seed,int index)=>Geo.Hash(unchecked((uint)(seed+index*197)))%32==0;
        static readonly int[] Passing={0,2,4,5,7,6,8,10,9};
        int Receiver(int step){
            int n=Passing[step];
            if(step==0&&(play==0||play==45||Scores(seed,play-1)))return 9;
            if((Geo.Hash((uint)(seed+play))&1)!=0){
                if(n>=1&&n<=4)n=5-n;
                else if(n>=5&&n<=7)n=12-n;
                else if(n==8||n==10)n=18-n;
            }
            return n;
        }
        Vector3 Formation(int number,float sec){
            int role=number%11;
            int direction=(number<11?1:-1)*(secondHalf?-1:1);
            float phase=sec/60,advance=SmoothStep(-1,1,phase);
            float x=role==0?-21:role<5?-9:role<8?0:9;
            float z=role==0?0:role<5?(role-2.5f)*6.6f:role<8?(role-6)*9:(role-9)*8;
            float clock=(play+sec/60)*60;
            float wave=Sin(clock*.24f+seed%71);
            if(role==0)return new Vector3(x*direction,0,wave*1.5f);
            x+=direction*side*advance*8;
            z+=wave*2.4f;
            x+=Sin(clock*.59f+number*31)*1.6f;
            z+=Cos(clock*.67f+number*11)*1.4f;
            if(role==9&&direction==side&&(play==0||play==45||Scores(seed,play-1))){
                float a=SmoothStep(0,1,sec/6);x*=a;z*=a;
            }
            return new Vector3(direction*x,0,Clamp(z,-14,14));
        }
        internal Vector3 Player(int n)=>Formation(n,second);
        internal Vector3 Heading(int n)=>Formation(n,second+.12f)-Player(n);
        internal Vector3 Ball(){
            if(!playing)return Vector3.zero;
            int team=play%2*11;
            int step=Min(8,(int)(second/6.5f));
            float into=second-step*6.5f;
            var foot=Vector3.right*(side*.46f);
            int carrier=team+Receiver(step);
            if(step==8){
                bool scored=Scores(seed,play);
                var start=Formation(carrier,54)+foot;
                var target=scored?new Vector3(side*24.65f,.48f,Sin(play+seed%37)*1.15f):Formation(11-team,57)-foot;
                if(second<54)return Formation(carrier,second)+foot;
                if(second>=57)return scored?new Vector3(target.x,0,target.z):Formation(11-team,second)-foot;
                float t=(second-54)/3;
                return Vector3.Lerp(start,target,t)+Vector3.up*(Sin(PI*t)*.66f);
            }
            if(into<3.5f)return Formation(carrier,second)+foot;
            float f=(into-3.5f)/3;
            return Vector3.Lerp(Formation(carrier,step*6.5f+3.5f),Formation(team+Receiver(step+1),(step+1)*6.5f),f)
                +foot+Vector3.up*(Sin(PI*f)*(step%3==1?1.85f:.18f));
        }
    }
}
