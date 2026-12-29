using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        PlantChoice groundTool;
        bool GroundBrush=>tool==(int)Kind.Park&&groundTool!=PlantChoice.Auto;
        readonly HashSet<Vector2Int> groundStroke=new();
        Vector2Int lastPlant;
        bool paintingGround;

        static Vector2Int PlantCell(Vector3 p)=>new(FloorToInt((p.x+8)/4),FloorToInt((p.z+8)/4));
        static int PlantId(Vector2Int c)=>Index(c.x/4,c.y/4);
        bool OpenGround(Vector2Int c){
            if((uint)c.x>=4*N||(uint)c.y>=4*N)return false;
            int id=PlantId(c);
            ref var t=ref tiles[id];
            return t.kind==Kind.Empty&&t.land==Land.Plain&&!t.mapped&&t.walkEdges==0&&!Bay.Protected(id)&&
                (!RealRegion.Active||RealRegion.Current.owners[id]<0)&&!ParcelBook.For(tiles).Occupied(id)&&
                !Curves.Reserved(tiles,id)&&!metro.Overhead(id)&&!rail.Overhead(id)&&!view.fair.Has(id);
        }
        void GroundInput(Vector3 mouse,bool ui){
            hover=anchor=-1;
            var cell=PlantCell(Ground(mouse));
            if(Input.GetMouseButtonDown(0)&&!ui){paintingGround=true;lastPlant=cell;groundStroke.Clear();}
            if(!paintingGround)return;
            if(!ui&&Input.GetMouseButton(0)){
                var d=cell-lastPlant;
                int steps=Clamp(Max(Abs(d.x),Abs(d.y)),1,4*N);
                for(int k=1;k<=steps;k++){
                    var c=Vector2Int.RoundToInt(Vector2.Lerp(lastPlant,cell,(float)k/steps));
                    if(OpenGround(c))groundStroke.Add(c);
                }
            }
            lastPlant=cell;
            if(!Input.GetMouseButton(0)){
                if(!ui)ApplyGround();
                paintingGround=false;groundStroke.Clear();
            }
        }
        void ApplyGround(){
            var edit=new Edit();
            var changed=new HashSet<int>();
            foreach(var c in groundStroke){
                if(!OpenGround(c))continue;
                int id=PlantId(c),shift=2*((c.x&3)+4*(c.y&3));
                ref var t=ref tiles[id];
                uint next=(t.groundPlants&~(3u<<shift))|((uint)groundTool<<shift);
                if(next==t.groundPlants)continue;
                if(changed.Add(id)){edit.ids.Add(id);edit.before.Add(t);}
                t.groundPlants=next;
            }
            if(edit.ids.Count==0)return;
            Record(edit);ApplyEdit(edit);
        }
        void GroundPalette(){
            LotCard(R(22,100,343,151));
            Txt(R(40,111,260,28),"Public planting",18,White,true);
            if(Sym(R(320,108,34,34),24,"Back to parks")){PickTool((int)Kind.Park);return;}
            for(int i=0;i<3;i++){
                var plant=(PlantChoice)(i+1);
                if(LotTab(R(40+i*104,151,99,34),i==0?"Trees":i==1?"Shrubs":"Erase",groundTool==plant))groundTool=plant;
            }
            Txt(R(40,193,314,24),"Drag across open land. Release to apply.",14,White);
            Txt(R(40,217,314,22),"Undo restores the previous planting.",13,Muted);
            if(Event.current.type!=EventType.Repaint)return;
            void Dot(Vector2Int c,Color tint){
                var world=new Vector3(c.x*4-6,.2f,c.y*4-6);
                if(cam.WorldToScreenPoint(world).z<=0)return;
                var p=Project(world);
                Fill(R(p.x-5,p.y-5,10,10),Ink,5);
                Fill(R(p.x-3,p.y-3,6,6),tint,3);
            }
            foreach(var c in groundStroke)Dot(c,groundTool==PlantChoice.Clear?Gold:Mint);
            if(!diagnostic&&!OverHud(Input.mousePosition)){
                var c=PlantCell(Ground(Input.mousePosition));Dot(c,OpenGround(c)?White:Rose);
            }
        }
    }

    public sealed partial class HarborView
    {
        void DrawPlanting(Geo g,int id,uint cells){
            for(int i=0;i<16;i++){
                var plant=(PlantChoice)((cells>>(2*i))&3);
                var p=new Vector3((i%4)*4-6,.03f,(i/4)*4-6);
                p.y+=earth.Offset(id%N+p.x/16,id/N+p.z/16);
                int seed=StyleSeed(id%N,id/N)+i*17;
                if(plant==PlantChoice.Tree)g.Tree(p,6.4f+(Geo.Hash((uint)seed)%17)*.1f,seed);
                else if(plant==PlantChoice.Shrub)g.Blob(p+Vector3.up*.54f,new Vector3(1.47f,1.06f,1.39f),Geo.C(0x538840),(uint)seed);
            }
        }
    }
}
