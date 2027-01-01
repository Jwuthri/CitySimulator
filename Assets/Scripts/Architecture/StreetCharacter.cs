using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal static class StreetCharacter
    {
        internal static bool Local(in Tile t)=>Bay.World==0&&Grid.Zoned(t.kind)&&t.kind!=Kind.Industry&&
            !t.protectedSite&&!t.district.Active&&!t.district.continuous&&t.district.style==0&&
            t.finish==0&&t.facade==0&&Lot.StreetRenovation(t);

        // Same 32-tile grid as the local housing market. Keep a family of
        // colours in common, without repeating an entire building.
        internal static int Palette(Vector3 centre){
            int x=RoundToInt(centre.x/Grid.Size)/32,z=RoundToInt(centre.z/Grid.Size)/32;
            return (x+3*z+(x*z>>1))&3;
        }

        internal enum State { Normal, Thriving, Faded, Restored }
        internal static State Upkeep(in Tile t){
            if(t.condition.damage>0||t.condition.closed>0||t.distress>=30)return State.Faded;
            if(t.condition.repaired&&t.condition.finishMonths<12)return State.Restored;
            return t.level>=3&&t.value>=75?State.Thriving:State.Normal;
        }
        internal static void Finish(in Tile t,Vector3 centre,ref Color32 wall,ref Color32 trim){
            byte wallTag=wall.a,trimTag=trim.a;
            int area=Palette(centre);
            var stone=C(area==0?0xe3c7a2:area==1?0xb06f56:area==2?0xd5d6cc:0xc3b49d);
            var wood=C(area==0?0x344c53:area==1?0x56342e:area==2?0x315449:0x464150);
            wall=Color32.Lerp(wall,stone,t.constructionEra==3?.22f:.42f);
            trim=Color32.Lerp(trim,wood,.47f);
            switch(Upkeep(t)){
                case State.Faded:
                    wall=Color32.Lerp(wall,C(0x756e61),.48f);
                    trim=Color32.Lerp(trim,C(0x867e72),.63f);break;
                case State.Restored:
                    wall=Color32.Lerp(wall,C(0xfff6dc),.28f);
                    trim=Color32.Lerp(trim,C(0xf3eddc),.68f);break;
                case State.Thriving:
                    trim=Color32.Lerp(trim,C(0x153839),.64f);
                    wall=Color32.Lerp(wall,C(0xf8e4bf),.16f);break;
            }
            wall.a=wallTag;trim.a=trimTag;
        }

        internal static bool Compact(in Tile t)=>t.lotParent==0&&!t.parcel.Active&&t.walkEdges==0&&
            t.level>0&&t.build==0&&!Architecture.CustomModel(t)&&Local(t)&&Architecture.CanFinish(t)&&
            (t.kind!=Kind.Homes||Architecture.ModelLevel(t)>=3);

        internal static int Joins(Tile[] map,int address,int yaw,Tile t){
            if(map==null||map.Length!=Grid.Count||!Compact(t))return 0;
            var dir=Quaternion.Euler(0,yaw,0)*Vector3.right;
            int dx=RoundToInt(dir.x),dz=RoundToInt(dir.z),sides=0;
            for(int sign=-1;sign<=1;sign+=2){
                int x=address%Grid.N+sign*dx,z=address/Grid.N+sign*dz;
                if(!Grid.Inside(x,z))continue;
                int id=Grid.Index(x,z);
                ref var next=ref map[id];
                if(Compact(next)&&(HarborView.SiteFacing(map,id,next)-yaw)%360==0)
                    sides|=sign>0?2:8;
            }
            return sides;
        }
    }

    internal readonly partial struct Lot
    {
        // Each address supplies only its half of a shared garden gate or
        // glazed arcade. A common building line accommodates unequal setbacks.
        void StreetEnds(Tile t,StreetPlate p,int sides,int joins,Color32 wall,Color32 trim){
            float half=p.width*.5f,front=p.z-p.depth*.5f;
            for(int sign=-1;sign<=1;sign+=2){
                int bit=sign>0?2:8;
                if((joins&bit)!=0){
                    float gap=8-half,x=sign*(half+gap*.5f);
                    B(x,2.64f,-2.68f,gap,.29f,.94f,wall);
                    B(x,2.82f,-2.68f,gap,.09f,1.02f,trim);
                    B(sign*7.87f,1.27f,-2.68f,.26f,2.54f,.43f,wall);
                    B(x,1.12f,-2.68f,gap,2.24f,.12f,t.kind==Kind.Homes?trim:Pane(1783+sign));
                    if(Fine){
                        B(x,2.27f,-2.68f,gap,.08f,.22f,trim);
                        int bays=CeilToInt(gap/.58f);
                        for(int i=1;i<bays;i++)B(sign*(half+gap*i/bays),1.28f,-2.76f,.053f,2.48f,.08f,trim);
                    }
                }else if((sides&bit)!=0){
                    // Turn the cornice and corner pier onto the cross street.
                    float lip=Min(.78f,7.92f-half),height=p.pitch-.34f;
                    B(sign*(half-.08f),height*.5f,front+.06f,.39f,height,.41f,wall);
                    B(sign*(half+lip*.5f),height,front+1.86f,lip,.17f,4.12f,trim);
                    B(sign*(half-1.38f),height,front-.2f,2.76f,.17f,.4f,trim);
                    if(Fine){
                        B(sign*(half+.19f),height*.5f,front+3.76f,.17f,height,.21f,trim);
                        B(sign*(half+lip-.04f),height-.11f,front+1.86f,.08f,.09f,4.12f,Stone);
                    }
                }
            }
        }
    }
}
