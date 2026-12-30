using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Geo
    {
        internal Vector3? outlet;
    }

    internal readonly partial struct Lot
    {
        // Place the animated part in the very same local frame as the yard.
        // The block builder captures the transformed socket after placement.
        internal void ProcessYard(Tile t){
            if(t.mapped||t.build!=0)return;
            if(t.kind==Kind.Power&&t.design==5){
                var basePoint=V(5.3f,.08f,6.36f);
                g.Cylinder(basePoint,.67f,1.32f,Concrete,12);
                g.Cylinder(basePoint+Vector3.up, .45f,11.3f,C(0xadbdc1),12,.315f);
                for(int n=0;n<3;n++)g.Cylinder(basePoint+Vector3.up*(10.62f+n*.65f),.356f,.29f,C(0xa85044),12);
                g.Cylinder(basePoint+Vector3.up*12.3f,.30f,.02f,C(0x414449),12);
                if(Fine){
                    g.Cylinder(basePoint+Vector3.up*9.55f,.81f,.14f,Steel,16);
                    for(int j=0;j<2;j++)B(4.76f,5.3f,6.36f+(j-.5f)*.46f,.06f,10.4f,.06f,Steel);
                    for(float y=.53f;y<9.6f;y+=.37f)B(4.76f,y,6.36f,.06f,.052f,.51f,Steel);
                    g.Beam(V(5.3f,1.1f,4.55f),basePoint+Vector3.up*1.02f,.42f,C(0xc1c6c2));
                }
                g.outlet=g.WorldPoint(basePoint+Vector3.up*12.32f);
            }else if(t.kind==Kind.Water&&(t.design==0||t.design==3)){
                g.outlet=g.WorldPoint(V(0,.85f,6.46f));
                for(int i=-2;i<=2;i++){
                    var at=V(2.32f*i,.04f,6.46f);
                    g.Cylinder(at,1.05f,.81f,Concrete,16);
                    g.Cylinder(at+Vector3.up*.81f,.948f,.025f,C(0x3b8389),20);
                    g.Cylinder(at+Vector3.up*.825f,.14f,.29f,Steel);
                    if(Fine){
                        B(at.x,1.08f,at.z,.14f,.105f,2,Frame(t));
                        B(at.x,1.18f,at.z,.34f,.16f,.31f,C(0xe5bb58));
                    }
                }
                B(0,.58f,7.55f,11f,.16f,.16f,Steel);
                if(Fine){
                    for(int i=-5;i<=5;i++)B(i*1.1f,.93f,7.56f,.055f,1.73f,.055f,Steel);
                    B(0,1.76f,7.56f,11.1f,.065f,.065f,C(0xffba46));
                }
            }
        }
    }

    public sealed partial class HarborView
    {
        readonly Dictionary<int,(Vector3 point,Vector3 offset)> equipment=new();
        readonly Vector3?[] blockOutlets=new Vector3?[Block*Block];
        Material vapor;
        Mesh sprite,aerator;
        MaterialPropertyBlock plume;
        internal int Emitting{get;private set;}
        internal int Treating{get;private set;}
        internal static bool Operating(Tile t)=>!t.mapped&&t.lotParent==0&&t.build==0&&t.connected&&
            (t.kind==Kind.Power&&t.design==5||t.kind==Kind.Water&&(t.design==0||t.design==3))&&Catalog.Supply(t)>0;
        internal void RunEquipment(float seconds){
            Emitting=Treating=0;
            if(equipment.Count==0)return;
            foreach(var pair in equipment){
                int id=pair.Key;var t=map[id];var (point,offset)=pair.Value;
                if(!Operating(t)||temporaryLot==id)continue;
                float dist=Vector3.Distance(cam.transform.position,point);
                if(dist>390)continue;
                if(t.kind==Kind.Water){
                    if(dist>160)continue;
                    if(aerator==null){
                        var g=new Geo();var metal=C(0xbec8c1);
                        for(int j=0;j<4;j++){
                            g.yaw=90*j;g.Box(new Vector3(.48f,.04f,0),new Vector3(.78f,.065f,.085f),metal);
                            g.Box(new Vector3(.67f,.034f,.1f),new Vector3(.31f,.027f,.13f),C(0xa0d1cc));
                        }
                        aerator=g.Bake();statics.Add(aerator);
                    }
                    for(int j=-2;j<=2;j++)Graphics.DrawMesh(aerator,Matrix4x4.TRS(point+offset*j,
                        Quaternion.Euler(0,seconds*57+id%31+47*j,0),Vector3.one*(offset.magnitude/2.32f)),material,0,cam);
                    Treating++;continue;
                }
                if(sprite==null){
                    vapor=new Material(Resources.Load<Shader>("StackVapor"));
                    plume=new MaterialPropertyBlock();
                    sprite=new Mesh{name="Condensing vapour"};
                    sprite.vertices=new[]{new Vector3(-1,-1),new Vector3(-1,1),new Vector3(1,1),new Vector3(1,-1)};
                    sprite.triangles=new[]{0,1,2,0,2,3};statics.Add(sprite);
                }
                Emitting++;
                float load=Catalog.Funding(t)*.01f;
                for(int j=0;j<10;j++){
                    float age=Repeat(seconds*.177f+j*.1f+id*.023f,1);
                    float radius=(.48f+age*1.85f)*(.55f+.45f*load);
                    var pos=point+new Vector3((2.4f+Sin(seconds*.56f-age*2))*age*age,age*(5.8f+3*load),Cos(age*10+id)*age*.47f);
                    plume.SetFloat("_Opacity",load*.26f*(1-age)*(1-SmoothStep(0,1,(dist-200)/190)));
                    Graphics.DrawMesh(sprite,Matrix4x4.TRS(pos,cam.transform.rotation,Vector3.one*radius),vapor,0,cam,0,plume,
                        UnityEngine.Rendering.ShadowCastingMode.Off,false);
                }
            }
        }
    }
}
