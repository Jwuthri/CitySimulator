using System;
using Unity.Mathematics;

namespace Haven
{
    // Zero bounds preserve catalogue models and every pre-planning save.
    [Serializable]
    public struct LotRules
    {
        public byte minFloors,maxFloors,building,parking,bands;
        public bool parkingSpecified;
        internal readonly bool AutoTerrace=>!parkingSpecified&&minFloors==1&&maxFloors==3&&building==35&&parking==25;
        public bool Planned=>maxFloors!=0;
        public int Levels=>Planned?math.min(5,maxFloors-minFloors+1):5;
        public static LotRules Preset(int density)=>density switch{
            1=>new LotRules{minFloors=1,maxFloors=3,building=35,parking=25},
            2=>new LotRules{minFloors=3,maxFloors=8,building=50,parking=20},
            3=>new LotRules{minFloors=8,maxFloors=24,building=70,parking=10},
            _=>default
        };
        public int Floors(int level){
            int steps=Levels-1;
            return steps==0?minFloors:minFloors+((maxFloors-minFloors)*math.clamp(level-1,0,steps)+steps/2)/steps;
        }
        // A zero mask retains the old mixed / single income field.
        public int Tier(uint seed){
            if(bands==0)return 1+(int)(seed%3);
            int index=(int)(seed%math.countbits((uint)bands));
            for(int k=0;k<3;k++)if((bands&(1<<k))!=0 && index--==0)return k+1;
            return 2;
        }
        public bool Allows(WingPlan plan){
            if(!Planned)return true;
            if(!plan.Custom||minFloors<1||maxFloors>BuildingWing.MaxFloors||minFloors>maxFloors||
               building<15||building>80||building+parking>90)return false;
            for(int i=0;i<plan.Count;i++)
                if(plan[i].floors<minFloors||plan[i].floors>maxFloors)return false;
            return plan.site.Units==0 || plan.site.floors>=minFloors && plan.site.floors<=maxFloors;
        }

        // Pack a contiguous motor court along one edge. Choose the closest
        // floor plate on the existing 16 x 16 site, preferring compact wings.
        public WingPlan Layout(int floors,int style,bool mirror=false,int widthCm=0,int depthCm=0,bool compact=false){
            var plan=new WingPlan();
            int bays=(parking*256+50)/100;
            int strip=bays==0?0:math.max(3,(bays+15)/16);
            int target=(building*256+50)/100;
            // Measured sites can be much deeper than wide. Keep the same
            // number of parking cells but make the lane wide enough for a car
            // where the requested building coverage leaves enough room.
            bool measured=widthCm>200&&depthCm>200;
            if(measured&&strip!=0){
                int minLane=(245*16+widthCm-201)/(widthCm-200);
                int spare=16-(target+15)/16;
                strip=math.max(strip,math.min(minLane,spare));
                // A single sideways row needs a clear lane beside the parked cars.
                // Widen the court, keeping the same painted area and building share.
                int drive=(1040*16+widthCm-201)/(widthCm-200);
                if(compact&&widthCm<=2400&&depthCm<=2800){
                    // A long driveway can generate two rows facing a central
                    // aisle with no route to the road. Use one street-facing
                    // row and keep the requested number of parking cells.
                    for(int columns=strip;columns<=spare;columns++){
                        int lane=columns*(widthCm-200)/16;
                        int length=(bays/columns)*(depthCm-200)/16;
                        if(lane<350||length<520||length>1100)continue;
                        strip=columns;
                        plan.site.parkingAngle=1;
                        break;
                    }
                }
                if(plan.site.parkingAngle==0&&strip*(widthCm-200)>=460*16 && drive<=spare && drive<=bays/2){
                    strip=math.max(strip,drive);
                    // Point bays across the lane. A packed transverse row
                    // across the street end would seal off the whole aisle.
                    plan.site.parkingAngle=2;
                }
            }
            int room=16-strip;
            int best=int.MaxValue,width=0,depth=0,notch=0;
            for(int w=3;w<=room;w++)
            for(int d=3;d<=16;d++)
            for(int cut=0;cut<=(w>=7&&style!=1?math.min(6,d-3):0);cut++){
                int shape=measured?math.abs(w*(widthCm-200)-d*(depthCm-200))/200:math.abs(w-d);
                int score=math.abs(w*d-3*cut-target)*8+shape+(cut==0?4:0);
                if(score<best){best=score;width=w;depth=d;notch=cut;}
            }
            int x=(room-width)/2,z=(17-depth)/2;
            if(measured&&depthCm>widthCm&&z>1)z=math.min(z,1+3200/(depthCm-200));
            plan[0]=new BuildingWing(x,z,width-(notch>0?3:0),depth,floors);
            if(notch>0)plan[1]=new BuildingWing(x+width-3,z+notch,3,depth-notch,math.max((int)minFloors,floors-1));
            plan.site.floors=minFloors;
            int Column(int column)=>mirror?15-column:column;
            for(int i=0;i<bays;i++)plan.site[Column(15-i%strip),i/strip]=SiteUse.Parking;
            // A side aisle connects the rows to the street without taking
            // cells away from either the floor plate or the parking share.
            if(strip>0 && x+width<room)
                for(int j=0;j*strip<bays;j++)plan.site[Column(room-1),j]=SiteUse.Paving;
            for(int j=0;j<z;j++)for(int i=0;i<3;i++)
                plan.site[Column(x+(plan[0].w-3)/2+i),j]=SiteUse.Paving;
            if(mirror)for(int i=0;i<plan.Count;i++){
                var wing=plan[i];wing.x=16-wing.Right;plan[i]=wing;
            }
            return plan;
        }

        // Both the daily growth pass and paid renovations use the same storeys.
        public void SetHeight(ref WingPlan plan,int level){
            int floors=Floors(level);
            if(plan.HandDrawn)plan.site.floors=(byte)math.max((int)plan.site.floors,floors);
            for(int i=0;i<plan.Count;i++){
                var wing=plan[i];
                wing.floors=math.max((int)minFloors,floors-(i==0?0:1));
                plan[i]=wing;
            }
        }
    }
}
