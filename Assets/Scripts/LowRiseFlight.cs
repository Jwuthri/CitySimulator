using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A fresh diagnostic city. Buy normal parcels, then advance their
        // construction locally so every camera sees the same occupied street.
        IEnumerator LowRiseFlight(Func<string,IEnumerator> photo,Action<bool,string> check){
            Begin(false);Close();SetSpeed(0);cycle=false;skyMode=1;
            PickTool(1);design[1]=0;edgeChoice=Streets.Trees;
            anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            int count=0;
            void Build(int x,int z,Kind kind,int floors,int width,int depth,int coverage){
                int toolId=(int)kind;
                PickTool(toolId);rowLots=followRoad=paintLots=false;
                design[toolId]=kind==Kind.Offices?2:1;
                lotSettings[toolId]=new LotRules{minFloors=(byte)floors,maxFloors=3,
                    building=(byte)coverage,parking=(byte)(kind==Kind.Homes?17:12)};
                FixMetres(new Vector2Int(width,depth));
                hover=Index(x,z);Preview();
                if(problem!=null||frontParcels.Count!=1){
                    check(false,"low-rise lot "+x+" / "+z+" "+problem);return;
                }
                var p=frontParcels[0];Commit();
                int id=p.address;
                var t=tiles[id];t.level=1;t.build=0;t.power=t.water=true;
                tiles[id]=t;
                if(t.kind!=kind||!t.parcel.Active){check(false,"unbuilt test lot "+id);return;}
                count++;
                int vertices=0;
                var geo=new Geo();
                for(int i=0;i<2;i++){
                    geo.Clear();geo.origin=p.fit.Center;geo.yaw=p.fit.yaw;geo.low=i==1;geo.urbanSurfaces=!geo.low;
                    Architecture.Draw(geo,t,StyleSeed(id%N,id/N),tiles);
                    if((geo.origin-p.fit.Center).sqrMagnitude>.001f||Mathf.Abs(Mathf.DeltaAngle(geo.yaw,p.fit.yaw))>.01f)
                        check(false,"lot transform changed "+id);
                    var mesh=geo.Bake();var b=mesh.bounds;b.center-=p.fit.Center;Destroy(mesh);
                    if(i==0)vertices=geo.Count;
                    if(b.max.y<2||Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x))>width*.5f+.06f||
                       Mathf.Max(Mathf.Abs(b.min.z),Mathf.Abs(b.max.z))>depth*.5f+.06f)
                        check(false,"model exceeds parcel "+id+" "+b);
                }
                Debug.Log($"Low rise {kind} {id} · {width}x{depth} · {floors} floors · {vertices}/{geo.Count} vertices");
            }
            Build(46,59,Kind.Homes,1,26,30,35);
            Build(48,59,Kind.Shops,1,32,28,38);
            Build(50,59,Kind.Offices,2,32,29,47);
            Build(52,59,Kind.Shops,2,32,30,41);
            Build(54,59,Kind.Homes,1,26,30,36);
            Build(56,59,Kind.Homes,2,26,29,34);
            Build(58,59,Kind.Shops,1,30,28,33);
            Build(48,57,Kind.Homes,2,29,28,35);
            Build(50,57,Kind.Homes,1,28,32,32);
            Build(52,57,Kind.Homes,1,28,30,36);
            Build(54,57,Kind.Shops,1,30,28,35);
            check(count==11&&Footprint.ValidMap(tiles),"low-rise titles and near/far bounds");
            PickTool(0);hideUI=true;view.Changed(true);
            IEnumerator Shot(string name,float x,float z,float bearing,float pitch,float range,float hour){
                focus=goal=new Vector3(x*Size,3,z*Size);
                angle=goalAngle=bearing;tilt=goalTilt=pitch;distance=goalDistance=range;
                clock=localTime=hour;PlaceCamera();view.Rebuild(true);
                for(int i=0;i<6;i++)yield return null;
                yield return photo("LowRise"+name);
            }
            yield return Shot("Street",51,59,-32,21,86,9);
            yield return Shot("Roofs",50,59.25f,28,42,58,15.8f);
            yield return Shot("Garden",54.5f,59.2f,-26,25,56,10);
            yield return Shot("Shops",48,58.6f,16,13,32,10.5f);
            yield return Shot("Block",51,58,-38,29,155,16.7f);
            yield return Shot("Dusk",51,58.8f,28,19,72,18.9f);
            yield return Shot("Corner",51.2f,59.2f,-56,18,60,9.4f);
            yield return Shot("House",54,59.08f,29,14,36,9.6f);
            yield return Shot("Light",50.4f,58.7f,49,22,76,16.2f);
            Debug.Log("Planning finished");
        }
    }
}
