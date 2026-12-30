using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    public enum RoofStyle : byte { Auto, Solar, Gravel, Garden, Hip }
    public enum Facade : byte { Auto, Ribbon, Piers, Frames }

    public struct BuildingStyle
    {
        // Preserve the street kit's wall, trim and roof byte. The optional
        // second byte holds three 2-bit floor treatments and the hip override.
        internal byte finish,bands;
        // Only set on the renderer's copy. Never persisted in a tile or paid finish.
        [System.NonSerialized] internal byte fromPack;
        internal bool Automatic=>Key==0||fromPack!=0;
        public int Key=>finish | bands<<8;
        public bool Valid=>wall<=Lot.Masonry.Length && trim<=Lot.Joinery.Length &&
            ((bands&64)==0 || finish<64);
        public bool plain{get=>(bands&128)!=0;set=>bands=(byte)(value?bands|128:bands&127);}
        public byte wall{get=>(byte)(finish&7);set=>finish=(byte)(finish&~7 | value);}
        public byte trim{get=>(byte)((finish>>3)&7);set=>finish=(byte)(finish&~56 | value<<3);}
        public RoofStyle roof{
            get=>(bands&64)!=0?RoofStyle.Hip:(RoofStyle)(finish>>6);
            set{
                finish=(byte)(finish&63 | ((int)value&3)<<6);
                bands=(byte)(bands&191 | (value==RoofStyle.Hip?64:0));
            }
        }
        public Facade ground{get=>(Facade)(bands&3);set=>bands=(byte)(bands&~3 | (int)value);}
        public Facade middle{get=>(Facade)((bands>>2)&3);set=>bands=(byte)(bands&~12 | (int)value<<2);}
        public Facade top{get=>(Facade)((bands>>4)&3);set=>bands=(byte)(bands&~48 | (int)value<<4);}
        public Facade Floor(int i,int count)=>i==0?ground:i==count-1?top:middle;
        internal void Colours(ref Color32 body,ref Color32 accent){
            if(wall!=0)body=Lot.Masonry[wall-1];
            if(trim!=0)accent=Lot.Joinery[trim-1];
        }
    }

    internal readonly partial struct Lot
    {
        // Single-tile models use the existing floor survey, including regional
        // variations. Never add a wing or modify a household to restyle a lot.
        public void StyledSingle(Tile t){
            var plate=FloorPlan.CompactPlate(t,seed);
            var r=plate.body;
            Color32 wall=plaster,band=accent;
            t.style.Colours(ref wall,ref band);
            B(0,-.22f,0,15.96f,.51f,15.96f,t.kind==Kind.Homes?Lawn:Paving);
            float door=Min(3.65f,r.width*.31f);
            Wing(t,r.center.x,r.center.y,r.width,r.height,plate.floors,plate.pitch,
                wall,band,true,0,r.width,door);
            Portal(t,r.center.x,r.yMin,door,plate.pitch*plate.floors,band);
            Forecourt(t,r.center.x,r.yMin,door,r.width,16,16,band);
        }

        // Work in face-local coordinates so entrances, cutouts and painted
        // extensions can all use the same window modules.
        void StyledFloor(Facade finish,Vector3 o,int face,float radius,float left,float right,
                         float bottom,float pitch,int tag,Color32 band){
            float span=right-left,mid=(left+right)*.5f;
            if(span<.45f)return;
            bool ribbon=finish==Facade.Ribbon,piers=finish==Facade.Piers;
            float h=pitch*(ribbon?.54f:piers?.84f:.67f);
            float y=bottom+pitch*.51f;
            int count=Max(1,RoundToInt(span/(ribbon?2.25f:piers?2.85f:3.65f)));
            float bay=span/count;
            if(ribbon){
                Trim(o,face,mid,y-h*.5f-.13f,radius+.12f,span,.25f,.39f,band);
                Panel(o,face,mid,y,radius+.02f,span,h+.04f,Ink);
            }
            for(int i=0;i<count;i++){
                float u=left+bay*(i+.5f);
                float w=bay*(ribbon?.96f:piers?.72f:.62f);
                if(!ribbon&&!piers){
                    if(Fine)Trim(o,face,u,y,radius+.09f,w+.28f,h+.32f,.28f,band);
                    else Panel(o,face,u,y,radius+.06f,w+.28f,h+.32f,band);
                }
                Window(o,face,u,y,radius+(ribbon||piers?.05f:.24f),w,h,Pane(tag+i));
                if(Fine)Panel(o,face,u,y,radius+.26f,.066f,h,Ink);
                if(!piers)continue;
                float edge=u-bay*.5f+.14f*bay;
                if(Fine)Trim(o,face,edge,bottom+pitch*.5f,radius+.17f,bay*.19f,pitch,.42f,band);
                else Panel(o,face,edge,bottom+pitch*.5f,radius+.07f,bay*.19f,pitch,band);
            }
        }

        void StyledRoof(Tile t,float x,float z,float w,float d,float y,Color32 wall,Color32 band){
            var style=t.style.roof;
            if(style==RoofStyle.Solar||style==RoofStyle.Gravel){
                StreetRoof(t,V(x,0,z),w,d,y,wall,band);
                return;
            }
            float side=Min(w,d);
            if(style==RoofStyle.Hip && side>1){
                // Cover the projecting window frames. Keep adjoining painted
                // sections flush so their eaves stay inside the same plot.
                float reveal=t.wings.site.Units>0?-.68f:0;
                Hip(x,y+.16f,z,w+reveal,d+reveal,Min(4.2f,side*.22f),band);
                return;
            }
            // Painted roof patches may be less than one metre across.
            bool garden=style==RoofStyle.Garden;
            if(!garden||side<2.2f)B(x,y+.12f,z,w,.26f,d,band);
            if(side<.8f)return;
            if(garden && side>=2.2f){
                Parapet(x,y+.14f,z,w,d,band);
                Top(x,y+.32f,z,w-.54f,d-.54f,Lawn);
            }else Top(x,y+.255f,z,w-.54f,d-.54f,garden?Lawn:Concrete);
            if(!garden){
                if(side>5)RoofCore(x-w*.17f,z+d*.14f,y+.27f,Min(5,w*.36f),Min(4,d*.36f),band);
                return;
            }
            if(w>=9 && d>=6)Terrace(V(x,y+.33f,z),Min(w-1.8f,18),Min(d-1.8f,10),band);
            else if(side>=3)Tree(x,z,Min(3,side*.6f),805,y+.33f);
        }
    }
}
