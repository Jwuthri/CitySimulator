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
                focus=goal=new Vector3(x*Size,name=="Towers"||name=="Twilight"?24:3,z*Size);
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
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-architectureQA")>=0){
                // Standard 16 m frontage, alongside the surveyed parcels above.
                // The office row matches the addresses used in StreetSurveyFlight.
                // Use the player’s separate vegetation batch. Tree crowns
                // can overhang the sidewalk, but the structure must fit.
                var planting=new PlantBatch();
                CheckStreetShapes(check,planting);
                for(int row=0;row<4;row++){
                    int first=row==3?75:87;
                    for(int x=first;x<first+12;x++){
                        // The ridge north of the apartments rises above the
                        // test lots. Place the cottages on the flat south side.
                        int z=row==2?53:row==1?65:59;
                        // Keep the camera side of this isolated test street open.
                        for(int dz=2;dz<=4;dz++)tiles[Index(x,z-dz)]=default;
                        tiles[Index(x,z-1)]=new Tile{kind=Kind.Road,level=1};
                        var tile=row==3?new Tile{kind=Kind.Shops,design=1,level=1+x%4}:
                            row==0?new Tile{kind=Kind.Offices,design=2,level=4+x%2}:
                            row==1?new Tile{kind=Kind.Homes,design=2,level=4}:
                            new Tile{kind=Kind.Homes,design=1,level=x%2==0?3:1};
                        tiles[Index(x,z)]=tile;
                        for(int pass=0;pass<2;pass++){
                            planting.Reset();
                            var geo=new Geo{low=pass!=0,urbanSurfaces=pass==0,origin=Pos(x,z),plants=planting};
                            Architecture.Draw(geo,tile,StyleSeed(x,z),tiles);
                            var mesh=geo.Bake();var bounds=mesh.bounds;bounds.center-=Pos(x,z);Destroy(mesh);
                            if(bounds.max.y<2||bounds.min.x< -8.1f||bounds.max.x>8.1f||
                               bounds.min.z< -8.1f||bounds.max.z>8.1f)
                                check(false,"street plate "+x+" / "+z+" / "+pass+" "+bounds);
                        }
                    }
                }
                sim.Refresh();view.Changed(true);
                yield return Shot("Market",80.99f,58.71f,-13,16,16.4f,11.5f);
                yield return Shot("Promenade",82.6f,58.42f,56,12,43,16);
                yield return Shot("Cafe",76.64f,58.64f,-7,12,14.5f,10.8f);
                yield return Shot("Counter",76.98f,58.75f,13,8,11.8f,11);
                yield return Shot("Cottages",92,53,24,21,31,10);
                yield return Shot("Flats",93,65,32,18,46,10.6f);
                yield return Shot("Towers",93,59,-19,27,125,12);
                yield return Shot("Lobby",93,59,15,14,27,10.2f);
                yield return Shot("Twilight",93,59,-29,27,148,18.9f);
                yield return Shot("Skyline",93,60,30,31,358,12);
                yield return Shot("Hill",103,67,39,21,157,15.4f);
                yield return Shot("Pavement",92,64,62,9,23,10.3f);
                yield return Shot("Villa",87.8f,53,-32,16,35,15.8f);
                yield return Shot("Attics",94,65,-23,36,66,15.8f);
                // Same camera, sun, parcels and seed. Age only this test row.
                for(int x=87;x<=98;x++){
                    int id=Index(x,65);
                    var building=tiles[id];building.age=900;tiles[id]=building;
                }
                view.Changed(true);
                yield return Shot("Weathered",93,65,32,18,46,10.6f);
                yield return Shot("OldAttics",94,65,-23,36,66,15.8f);
                // Compare empty homes above with a powered, occupied street.
                // These diagnostic residents only exist in the isolated flight.
                for(int x=87;x<=98;x++)foreach(int z in new[]{53,65}){
                    int id=Index(x,z);
                    var t=tiles[id];t.people=Catalog.Capacity(t);t.power=t.water=true;tiles[id]=t;
                }
                view.Changed(true);
                yield return Shot("Evening",93,65,31,15,56,19.6f);
                yield return Shot("BlueHour",92,53,22,17,41,18.3f);
            }
            Debug.Log("Planning finished");
        }

        // Exercise more than the photographed street. Reuse the same mesh
        // so the checks never keep a district's worth of geometry alive.
        static void CheckStreetShapes(Action<bool,string> check,PlantBatch planting){
            var geo=new Geo{plants=planting};
            var mesh=new Mesh();
            int checks=0,failed=0;
            try{
                for(int n=0;n<32;n++)for(int group=0;group<6;group++){
                    int x=25+n,z=36+group;
                    int seed=StyleSeed(x,z);
                    var t=new Tile{
                        kind=group<3?Kind.Homes:group<5?Kind.Shops:Kind.Offices,
                        design=group==2||group==5?2:1,
                        level=group switch{0=>1,1=>3,2=>4,3=>1,4=>3,_=>5}
                    };
                    var survey=FloorPlan.CompactPlate(t,seed);
                    for(int pass=0;pass<2;pass++){
                        geo.Clear();planting.Reset();geo.low=pass==1;geo.urbanSurfaces=pass==0;
                        geo.origin=Pos(x,z);
                        Architecture.Draw(geo,t,seed);
                        geo.Write(mesh);
                        var b=mesh.bounds;b.center-=Pos(x,z);
                        checks++;
                        if(b.min.x>=-8.1f&&b.max.x<=8.1f&&b.min.z>=-8.1f&&b.max.z<=8.1f&&
                           b.max.y>=survey.floors*survey.pitch-.35f)continue;
                        if(++failed<5)Debug.Log("Envelope mismatch "+group+" / "+seed+" / "+pass+" "+b);
                    }
                }
            }finally{Destroy(mesh);}
            check(failed==0,checks+" street envelopes at near/far detail, "+failed+" mismatches");
        }
    }
}
