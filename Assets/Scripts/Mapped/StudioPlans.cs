using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Both the offline grammar and the AI service produce the same bounded
    // vocabulary. Keep the result in the save, independent of the provider.
    internal static class StudioPlans
    {
        internal static readonly string[] Styles={"Haussmann","Art Deco","Modern Japanese"};
        static int Count(string s,string unit,int fallback,int max){
            var m=Regex.Match(s,@"\b(\d{1,2}|one|two|three|four|five|six|seven|eight|nine|ten)[ -]*("+unit+@")s?\b");
            if(!m.Success)return Clamp(fallback,1,max);
            string number=m.Groups[1].Value;
            if(!int.TryParse(number,out int n))
                n=System.Array.IndexOf(new[]{"","one","two","three","four","five","six","seven","eight","nine","ten"},number);
            return Clamp(n,1,max);
        }
        internal static PhotoFacade Neutral(MapFeature f,int side,PhotoFacade main){
            var wall=Make(f,side,"plain",false);
            wall.plan.wall=main.plan?.wall??main.wall.ToString("X6");
            return wall;
        }
        internal static PhotoFacade Make(MapFeature f,int side,string text,bool rooms){
            string s=text.Trim().ToLowerInvariant();
            bool paris=s.Contains("hauss")||s.Contains("paris")||s.Contains("french");
            bool japan=s.Contains("japan")||s.Contains("tokyo")||s.Contains("kyoto");
            bool deco=s.Contains("deco");
            bool balcony=(paris||s.Contains("balcon"))&&!s.Contains("no balcon");
            bool arch=(paris||s.Contains("arch"))&&!s.Contains("no arch");
            bool shop=s.Contains("shop")||s.Contains("caf")||s.Contains("store")||paris;
            float width=PhotoFacade.Width(f,side);
            int floors=Count(s,"floor|stor[e]?y|level",RoundToInt((f.height-f.minHeight)/3.45f),14);
            int bays=Count(s,"bay|window",RoundToInt(width/(japan?3.5f:2.95f)),Min(10,145/floors));
            string color=paris?"e5d2b2":japan?"474544":deco?"c1dbd3":"d7d1c4";
            if(s.Contains("brick"))color="ae5944";
            if(s.Contains("timber")||s.Contains("wood"))color="ac7953";
            if(s.Contains("concrete"))color="adaba4";
            if(s.Contains("limestone"))color="ebdcc5";
            if(s.Contains("white"))color="eeeae2";
            if(s.Contains("black"))color="35383a";
            if(s.Contains("blue"))color="60839e";
            if(s.Contains("green"))color="839e86";
            if(s.Contains("yellow"))color="efc473";
            if(s.Contains("red"))color="b75440";
            if(s.Contains("pink"))color="deab9b";
            var hex=Regex.Match(s,"#[a-f0-9]{6}");
            if(hex.Success)color=hex.Value.Substring(1);
            bool hip=(paris||s.Contains("mansard")||s.Contains("hip")||s.Contains("pitched"))&&PhotoFacade.CanPitch(f)&&!s.Contains("flat");
            var plan=new FacadePlan{wall=color,
                material=s.Contains("brick")?"brick":japan||s.Contains("wood")||s.Contains("timber")?"wood":
                    paris||s.Contains("stone")?"stone":s.Contains("concrete")?"concrete":"plaster",
                trim=japan?"bd8d5c":deco?"f3d59c":"f8eedb",
                glass=japan?"263d43":deco?"274859":"3b5865",metal=deco?"926039":japan?"252a2c":"303536",
                roofColor=s.Contains("tile")?"9e503e":"424d5a",roof=hip?"hip":japan||s.Contains("flat")?"flat":"cornice"};
            var parts=new List<FacadePlan.Part>();
            void Add(string kind,int l,int b,int r,int t,int count=1){
                parts.Add(new FacadePlan.Part{kind=kind,left=l,bottom=b,right=r,top=t,count=count});
            }
            int step=1000/floors;
            if(deco){
                Add("pier",22,0,48,1000);Add("pier",952,0,978,1000);
                Add("panel",402,0,598,1000);
                Add("band",365,964,635,984);Add("band",412,984,588,1000);
            }
            if(japan){
                Add("panel",10,0,990,1000);
                for(int j=0;j<7;j++)Add("pier",30+j*12,0,36+j*12,1000);
            }
            for(int i=0;i<floors;i++){
                int y=i*step;
                if(i==0){
                    if(width>4){
                        Add(shop?"storefront":"window",japan?130:75,y+step/10,390,y+step*8/10);
                        Add(shop?"storefront":"window",610,y+step/10,925,y+step*8/10);
                    }
                    Add(arch?"arched_door":"door",width>4?427:250,0,width>4?573:750,step*84/100);
                    if(shop||s.Contains("awning"))Add("awning",65,step*77/100,935,step*9/10);
                }else{
                    int left=bays==1?230:japan?115:55;
                    Add(arch&&i==1?"arched_window":"window",left,y+step*14/100,bays==1?770:945,y+step*83/100,bays);
                    if(balcony&&(i==1||i==floors-1||!paris))
                        Add(s.Contains("curved")?"curved_balcony":"balcony",55,y+step/12,945,y+step*37/100);
                }
                if(i>0&&(paris||deco||japan||s.Contains("band")))Add("band",0,y,1000,y+Max(4,step/18));
            }
            if(paris||deco)Add("band",0,942,1000,958);
            plan.parts=parts.ToArray();
            return new PhotoFacade{face=side,tile=f.tile,seed=f.seed,generated=f.generated,wrap=true,plan=plan,ornate=paris,mansard=paris||s.Contains("mansard"),
                wall=FacadePlan.Color(color),rows=floors,columns=bays,rooms=rooms,brief=text,
                roof=hip?2:plan.roof=="flat"?0:1};
        }
    }
}
