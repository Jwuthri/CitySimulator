using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using G=Haven.Grid;

namespace Haven
{
    public static class StreetChecks
    {
        static readonly int[] Step={G.N,1,-G.N,-1};
        static readonly float[] Lanes={0,1.74f,5.2f};

        [MenuItem("Tidehaven/Verify streets")]
        public static void Run()
        {
            bool delta=Bay.Delta;
            int world=Bay.World;
            try
            {
                Bay.Delta=false;
                Bay.World=0;
                Streets.CheckRoadSelection();
                RoadTypes();
                Construction();
                int total=0;
                for(int city=0;city<=4;city++)
                {
                    Bay.World=city;
                    Tile[] map=Bay.Generate(true);
                    int bends=0;
                    for(int i=0;i<map.Length;i++)
                    {
                        if(map[i].curveTo<=0) continue;
                        Check(map[i].kind==Kind.Road && map[i].curveFrom>=0 &&
                              map[i].curveFrom<map[i].curveTo && map[i].curveTo<=1,
                              $"Invalid curve interval in city {city}, lot {i}.");
                        CheckSeams(map,i);
                        bends++;
                    }
                    Check(bends>0,$"No curved streets generated in city {city}.");
                    total+=bends;
                }
                Debug.Log($"Haven street checks passed. Verified {total} curved tiles across five cities.");
            }
            finally
            {
                Bay.Delta=delta;
                Bay.World=world;
            }
        }

        static void Check(bool condition,string message)
        {
            if(!condition)throw new InvalidOperationException("Street check failed. "+message);
        }

        static void RoadTypes(){
            var street=new Tile{kind=Kind.Road};
            var corner=new Tile{kind=Kind.Road,design=Catalog.OneWay,turns=4}; // east to north
            var path=new Tile{kind=Kind.Road,design=Catalog.Pedestrian};
            Check(Catalog.CanDrive(street,corner,1)&&Catalog.CanDrive(corner,street,0),"Blocked one-way bend.");
            Check(!Catalog.CanDrive(street,corner,2)&&!Catalog.CanDrive(corner,street,3),"Wrong-way bend.");
            Check(!Catalog.CanDrive(street,path,1)&&!Catalog.CanDrive(path,street,1),"Cars on a pedestrian street.");
            Check(Catalog.RoadFlow(path.design)==0&&Catalog.RoadFlow(Catalog.Avenue)>Catalog.RoadFlow(0),
                "Road capacities.");
            var saved=JsonUtility.FromJson<Tile>(JsonUtility.ToJson(corner));
            Check(saved.turns==4 && Footprint.ValidMap(new[]{saved}),"Lost one-way direction on reload.");
        }

        static void Construction()
        {
            int a=G.Index(43,63),c=G.Index(41,50),b=G.Index(56,55);
            var map=new Tile[G.Count];
            var ids=new List<int>();
            Check(Curves.Plan(map,a,c,b,ids,out string error),error);
            Check(ids.Count>5 && ids[0]==a && ids[ids.Count-1]==b,"Missing endpoints.");
            Check(new HashSet<int>(ids).Count==ids.Count,"A bend revisits a lot.");
            int mid=ids.Count/2,previous=ids[mid-1],cut=ids[mid],next=ids[mid+1];
            map[cut].kind=Kind.Clinic;
            Check(!Curves.Plan(map,a,c,b,ids,out _) && map[cut].kind==Kind.Clinic,
                "Planning over a clinic should fail without modifying it.");
            map[cut]=default;
            Check(Curves.Plan(map,a,c,b,ids,out error),error);
            Curves.Apply(map,ids,a,c,b);

            // Round-trip exactly the parcel data used by the save system.
            foreach(int i in ids)
                map[i]=JsonUtility.FromJson<Tile>(JsonUtility.ToJson(map[i]));
            float t=0;
            for(int j=0;j<ids.Count;j++)
            {
                int i=ids[j];
                Check(map[i].curveA==a && map[i].curveC==c && map[i].curveB==b &&
                    map[i].curveFrom==t && map[i].curveTo>t,"Gap in saved curve parameters.");
                t=map[i].curveTo;
                if(j!=0)Check(Linked(map,ids[j-1],i),"The road graph skipped a tile.");
                CheckSeams(map,i);
            }
            Check(t==1,"Last interval stops before the endpoint.");
            Tile before=map[cut];
            map[cut]=default;
            Check(!Linked(map,previous,cut) && !Linked(map,next,cut),"Traffic crosses a demolished road.");
            map[cut]=before;
            Check(Linked(map,previous,cut) && Linked(map,next,cut),"Undo did not restore both approaches.");

            int handle=G.Index(46,69),end=G.Index(65,63);
            Check(Curves.Plan(map,cut,handle,end,ids,out error),error);
            Curves.Apply(map,ids,cut,handle,end);
            Check(map[cut].Equals(before),"A branch overwrote its parent road.");
            foreach(int i in ids)CheckSeams(map,i);
        }

        static bool Linked(Tile[] map,int a,int b)
        {
            for(int d=0;d<4;d++)if(a+Step[d]==b && Curves.Connected(map,a,d))return true;
            return false;
        }

        // Check every approach and exit. This includes reversing at dead ends,
        // transitions to regular streets and shared stops on curved segments.
        static void CheckSeams(Tile[] map,int tile)
        {
            for(int enter=0;enter<4;enter++)
            {
                if(!Curves.Connected(map,tile,enter^2)) continue;
                for(int dir=0;dir<4;dir++)
                {
                    if(!Curves.Connected(map,tile,dir)) continue;
                    int next=tile+Step[dir];
                    for(int exit=0;exit<4;exit++)
                    {
                        if(!Curves.Connected(map,next,exit)) continue;
                        foreach(float lane in Lanes)
                        {
                            Curves.Sample(map,tile,enter,dir,1,lane,out var p,out var forward);
                            Curves.Sample(map,next,dir,exit,0,lane,out var q,out var onward);
                            if(!((p-q).sqrMagnitude<.001f && Vector3.Dot(forward,onward)>.985f))
                                throw new InvalidOperationException($"Lane seam between {tile} and {next} at offset {lane}.");
                        }
                    }
                }
            }
        }
    }
}
