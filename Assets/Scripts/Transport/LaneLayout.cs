using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Slots run left to right looking along the construction stroke. Four
    // three-metre bands leave a continuous two-metre sidewalk at either edge.
    // Zero is reserved for the original eight road profiles in old saves.
    internal static class LaneLayout
    {
        internal const int Walk=1,Down=2,Up=3,Bike=4,Park=5,Green=6;
        internal const ushort Default=0x1321;
        internal static int At(int packed,int n)=>(packed>>(n*4))&15;
        internal static ushort Set(int packed,int n,int type)=>(ushort)((packed&~(15<<(n*4)))|(type<<(n*4)));
        internal static float Center(int n)=>3*n-4.5f;
        internal static float Boundary(in Tile t,int index)=>t.corridor==6?(index-2)*1.5f:t.corridor==12?(index==0?-4.5f:index==4?4.5f:3*(index-2)):
            (index-2)*(t.corridor==20?3.5f:3f);
        internal static float Middle(in Tile t,int i)=>(Boundary(t,i)+Boundary(t,i+1))*.5f;
        internal static float Platform(in Tile t)=>t.corridor==6?2.1f:t.corridor==12?4.92f:t.corridor==20?8.3f:6.22f;
        internal static string WidthError(int lanes,int width){
            if(width==6)return lanes==0x1111?null:"6 m is for walking only";
            if(width!=12)return null;
            for(int i=0;i<4;i+=3){
                int edge=At(lanes,i);
                if(edge!=Walk&&edge!=Bike)return "12 m needs walking or cycling edges";
            }
            return null;
        }
        internal static int Count(int packed,int kind){
            int count=0;
            for(int i=0;i<4;i++)if(At(packed,i)==kind)count++;
            return count;
        }
        internal static int Cars(int p)=>Count(p,Up)+Count(p,Down);
        internal static bool Backwards(int p)=>Count(p,Down)>0&&Count(p,Up)==0;
        internal static ushort Mirror(int p){
            ushort result=0;
            for(int i=0;i<4;i++){
                int kind=At(p,i);
                result=Set(result,3-i,kind==Down?Up:kind==Up?Down:kind);
            }
            return result;
        }
        internal static int Design(int p)=>Cars(p)==0?Catalog.Pedestrian:Count(p,Down)==0||Count(p,Up)==0?Catalog.OneWay:0;
        internal static string Error(int p){
            bool up=false;
            for(int i=0;i<4;i++){
                int k=At(p,i);
                if(k<Walk||k>Green)return "Invalid lane";
                if((k==Park||k==Bike)&&i!=0&&i!=3)return "Place bikes or parking on an outside edge";
                if(k==Down&&up)return "Keep opposing traffic on the left";
                if(k==Up)up=true;
            }
            if(Count(p,Park)>1)return "One parking strip fits on this street";
            if(At(p,0)==Park&&At(p,1)!=Down||At(p,3)==Park&&At(p,2)!=Up)return "Parking needs an adjacent travel lane";
            if(Cars(p)==0&&Count(p,Green)==4)return "Keep a walking or cycling route";
            return null;
        }
        internal static int Price(int p)=>12+Cars(p)*10+Count(p,Bike)*8+Count(p,Green)*6+Count(p,Park)*5;
        internal static int Flow(int p)=>Cars(p)*48;
        internal static int Upkeep(int p)=>1+Cars(p)/2+Count(p,Green);
        internal static int Heading(in Tile t,int slot)=>((t.turns&3)+(slot<2?2:0))&3;
        internal static int SideIndex(in Tile t,int dir)=>dir==(t.turns&3)||dir==(t.turns>>2)?3:0;
        internal static bool BikeFor(in Tile t,int dir)=>t.lanes==0?CycleTracks.Active(t):At(t.lanes,SideIndex(t,dir))==Bike;
        internal static int Bay(in Tile t)=>At(t.lanes,0)==Park?Heading(t,0):At(t.lanes,3)==Park?Heading(t,3):-1;
        internal static float Lateral(in Tile t,int dir,float lane,bool bike,int stream){
            if(t.lanes==0||t.Median!=0||lane<=0)return lane;
            bool forward=SideIndex(t,dir)==3;
            if(lane>4)return bike&&BikeFor(t,dir)?Middle(t,3):t.RoadWidth*.5f-(t.furniture!=0?1.62f:1.08f);
            int wanted=forward?Up:Down,num=Count(t.lanes,wanted);
            if(num==0)return lane;
            int pick=(stream&int.MaxValue)%num;
            for(int j=0;j<4;j++){
                int i=forward?3-j:j;
                if(At(t.lanes,i)==wanted&&pick--==0)return Middle(t,i)*(forward?1:-1);
            }
            return lane;
        }
    }
}
