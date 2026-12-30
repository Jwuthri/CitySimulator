using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static System.Math;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CityState
    {
        // One immutable daily snapshot per station, including old saves on first load.
        public int[] ParisOccupancy,ParisHealth;
    }

    internal sealed partial class ParisRegion
    {
        internal struct Street
        {
            internal Vector3 point;
            internal int parent,hub,width,flow,depth,jump;
            internal float length,delay;
        }
        internal struct Address
        {
            internal Vector3 point;
            internal int source,hub,node,homes,posts,first,residents,filled,schoolSeats;
            internal int watts,water,supply,cost;
            internal long key;
            internal Kind kind;
            internal bool built,connected,powered,wet,rising;
            internal bool Open=>connected&&powered&&wet&&!rising;
            internal bool Central=>key<0;
        }
        internal struct Resident
        {
            internal long key;
            internal int home,work,trip,age,health,name,publicName,identity,account,birthday;
            internal int leave,arrive,back,finish;
            internal bool car;
            internal Kind visit;
            internal bool Employed=>Adult&&work>=0&&visit==Kind.Empty;
            internal string Destination=>visit==Kind.Clinic?"clinic":visit==Kind.Shops?"shops":visit==Kind.Park?"park":Adult?"work":"school";
            internal bool Adult=>age>=18&&age<65;
            internal string Name=>Names.FullName(publicName>0?publicName:name);
        }
        internal sealed class Borough
        {
            internal readonly List<int> adults=new(),posts=new(),locals=new(),incoming=new();
            internal int first,end,firstPerson,endPerson,employed,children,pupils,drivers,walkers;
            internal int power,water,watts,litres,health,waste,fire,police,parks,traffic,filled,capacity,load;
            internal readonly List<int> shops=new();
            internal readonly List<int> dispatches=new();
            internal int unanswered;
            internal int vacant,disconnected,unserved,wellbeing,visits;
            internal int ResidentsCovered(int served)=>CityScores.Percent(served,Max(1,endPerson-firstPerson));
            internal int Coverage(int served)=>Min(100,CityScores.Percent(served,Max(1,load)));
            internal void Reset(){
                adults.Clear();locals.Clear();incoming.Clear();
                shops.Clear();dispatches.Clear();visits=unanswered=0;
                employed=children=pupils=drivers=walkers=0;
                health=waste=fire=police=parks=traffic=filled=capacity=load=0;
            }
        }
        internal Street[] streets;
        internal Address[] places;
        internal Resident[] people;
        internal Borough[] areas;
        internal int population,employed,positions,drivers,walkers,pupils,version,personCount,placeCount;
        internal int receipts,maintenance;
        int surveyCount,streetCount,coreStart;
        int[] streetRoots;
        readonly Dictionary<int,int> surveyIndex=new();
        readonly Dictionary<Vector2Int,int> siteIndex=new();
        readonly List<int> riders=new();
        int[] previousLevels,previousCleared;
        ParisSite[] previousSites;
        bool layoutReady;

        void ReadLife(){
            string folder=RealRegion.SurveyFolder;
            using var file=new BinaryReader(new MemoryStream(File.ReadAllBytes(System.IO.Path.Combine(folder,"ParisLife.bin"))));
            if(file.ReadInt32()!=0x504c4631||file.ReadInt32()!=new FileInfo(System.IO.Path.Combine(folder,"ParisWorld.bin")).Length||
                file.ReadInt32()!=hubs.Length)throw new InvalidDataException("Rebuild the Paris street index");
            streetCount=file.ReadInt32();surveyCount=file.ReadInt32();
            streets=new Street[streetCount+hubs.Length];
            areas=new Borough[hubs.Length];streetRoots=new int[hubs.Length];
            for(int i=0;i<hubs.Length;i++){
                areas[i]=new Borough();
                var p=hubs[i].point;
                streetRoots[i]=streetCount+i;
                streets[streetCount+i]=new Street{point=new Vector3(p.x,.12f,p.y),parent=-1,hub=i,width=55,jump=streetCount+i};
            }
            for(int i=0;i<streetCount;i++){
                ref var s=ref streets[i];
                s.point=new Vector3(file.ReadInt32()*.5f,.12f,file.ReadInt32()*.5f);
                s.parent=file.ReadInt32();s.hub=file.ReadInt32();s.width=file.ReadInt32();
                if(s.parent<0){streetRoots[s.hub]=i;s.parent=streetCount+s.hub;}
                ref var p=ref streets[s.parent];
                s.length=p.length+Vector3.Distance(s.point,p.point);
                s.depth=p.depth+1;s.jump=p.depth%12==0?s.parent:p.jump;
            }
            places=new Address[2*surveyCount+N*N/3];
            int prev=-1,order=0;
            int slots=0;
            for(int i=0;i<surveyCount;i++){
                int seed=file.ReadInt32();
                var pos=new Vector3(file.ReadInt32()*.25f,.12f,file.ReadInt32()*.25f);
                int node=file.ReadInt32(),size=file.ReadInt32(),hub=streets[node].hub;
                if(hub!=prev){prev=hub;order=0;}
                // Civic facilities occupy mapped addresses. Larger districts need
                // multiple staffed providers, including independent utility plants.
                Kind kind=(order%480) switch{
                    2=>Kind.Power,3=>Kind.Water,4=>Kind.School,5=>Kind.Clinic,
                    6=>Kind.Waste,7=>Kind.Police,8=>Kind.Fire,9=>Kind.Park,
                    245=>Kind.Clinic,247=>Kind.Police,248=>Kind.Fire,249=>Kind.Park,
                    _=>order==0?Kind.Homes:order==1?Kind.Shops:(Geo.Hash((uint)seed)%100) switch{
                        <64=>Kind.Homes,<80=>Kind.Shops,<94=>Kind.Offices,_=>Kind.Industry}
                };
                order++;
                var t=new Tile{kind=kind,level=1};
                bool home=kind==Kind.Homes,civic=Catalog.Civic(t);
                places[i]=new Address{source=i,point=pos,node=node,hub=hub,key=seed,kind=kind,connected=true,
                    homes=home?size:0,posts=home?0:civic?Catalog.JobCapacity(t):size,
                    watts=civic?Catalog.PowerLoad(t):1+size/(home?8:5),
                    water=civic?Catalog.WaterLoad(t):2+size/(home?6:8),
                    supply=Catalog.Supply(t),cost=civic?Catalog.FullUpkeep(t):0};

                if(home)slots+=size;
            }
            people=new Resident[slots+50000];
            ReadNetwork();
        }
        internal int FindPlace(int seed)=>surveyIndex.TryGetValue(seed,out int i)?i:-1;
        internal int SitePlace(Vector2Int cell)=>siteIndex.TryGetValue(cell,out int i)?i:-1;
        internal static long SiteKey(Vector2Int c)=>((long)(c.x+32768)<<16)+(c.y+32768L)+4000000000L;
        internal int StreetAt(Vector3 p,int hub,float limit){
            float best=limit*limit;int found=-1;
            for(int i=0;i<streetCount;i++){
                if(hub>=0&&streets[i].hub!=hub)continue;
                float d=(p-streets[i].point).sqrMagnitude;
                if(d<best){best=d;found=i;}
            }
            return found;
        }
        internal int FrontHub(Vector3 point,int nearest){
            // Use a neighbouring catchment if a river or railway separates
            // the geographic nearest station from the new street frontage.
            if(StreetAt(point,nearest,80)>=0)return nearest;
            int node=StreetAt(point,-1,80);
            return node>=0?streets[node].hub:nearest;
        }
        void AddPlace(Address a){
            if(placeCount==places.Length)Array.Resize(ref places,placeCount+32768);
            places[placeCount++]=a;
        }
        void Layout(int today){
            var state=sim.State;
            if(layoutReady&&previousLevels==state.Suburbs&&previousSites==state.ParisSites&&previousCleared==state.ClearedParisBuildings)return;
            previousLevels=state.Suburbs;previousSites=state.ParisSites;previousCleared=state.ClearedParisBuildings;
            var removed=new HashSet<int>(state.ClearedParisBuildings??Array.Empty<int>());
            var additions=state.ParisSites??Array.Empty<ParisSite>();
            siteIndex.Clear();surveyIndex.Clear();
            var links=ConnectSites(additions);
            placeCount=surveyCount;
            int cursor=0;
            for(int i=0;i<hubs.Length;i++){
                var d=areas[i];d.first=placeCount;
                while(cursor<surveyCount&&places[cursor].hub==i){
                    var a=places[cursor++];
                    if(removed.Contains((int)a.key))continue;
                    surveyIndex.Add((int)a.key,placeCount);
                    AddPlace(a);
                }
                // Legacy station upgrades get permanent doors in their catchment.
                for(int j=0;j<2;j++){
                    int levels=j==0?Levels(i)%10:Levels(i)/10;
                    for(int k=0;k<levels;k++){
                        int node=streetRoots[i];
                        if(placeCount>d.first)node=places[d.first+(j+2*k)%(placeCount-d.first)].node;
                        AddPlace(new Address{point=streets[node].point+Vector3.right*(j==0?8:-8),node=node,hub=i,
                            key=300000000L+i*10+j*5+k,kind=j==0?Kind.Homes:Kind.Offices,
                            homes=j==0?Block:0,posts=j==1?Block:0,watts=Block/6,water=Block/5,connected=true});
                    }
                }
                for(int j=0;j<additions.Length;j++){
                    var s=additions[j];
                    if(s.hub!=i)continue;
                    var t=s.building;
                    siteIndex[s.Cell]=placeCount;
                    // A refused plot keeps its address, with nothing on it.
                    if(s.empty>0){
                        AddPlace(new Address{source=j,point=ParisWorld.Point(s.Cell)+Vector3.up*.21f,node=links[j],hub=i,
                            key=SiteKey(s.Cell),kind=t.kind,connected=links[j]>=0,built=true,rising=true});
                        continue;
                    }
                    AddPlace(new Address{source=j,point=ParisWorld.Point(s.Cell)+Vector3.up*.21f,node=links[j],hub=i,
                        key=SiteKey(s.Cell),kind=t.kind,connected=links[j]>=0,built=true,rising=s.Rising(today),
                        homes=s.Residents,posts=s.Jobs,watts=Catalog.PowerLoad(t),water=Catalog.WaterLoad(t),
                        supply=Catalog.Supply(t),cost=Catalog.FullUpkeep(t)});
                }
                d.end=placeCount;
            }
            coreStart=placeCount;locationDirty=true;IndexAddresses();Utilities();layoutReady=true;
        }
        int[] ConnectSites(ParisSite[] sites){
            // Flood from surveyed frontage along connected player-built streets.
            int n=sites.Length;
            var link=new int[n];var roads=new Dictionary<Vector2Int,int>();var queue=new Queue<int>();
            var offsets=new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
            Array.Resize(ref streets,streetCount+hubs.Length+n);
            for(int i=0;i<n;i++){
                var s=sites[i];var p=ParisWorld.Point(s.Cell);
                link[i]=StreetAt(p,s.hub,80);
                if(s.building.kind!=Kind.Road)continue;
                roads[s.Cell]=i;
                if(link[i]>=0)queue.Enqueue(i);
            }
            while(queue.Count>0){
                int i=queue.Dequeue();var s=sites[i];
                int parent=link[i],node=streetCount+hubs.Length+i;
                var point=ParisWorld.Point(s.Cell)+Vector3.up*.21f;
                streets[node]=new Street{point=point,parent=parent,hub=s.hub,width=80,
                    length=streets[parent].length+Vector3.Distance(point,streets[parent].point),
                    depth=streets[parent].depth+1,jump=streets[parent].depth%12==0?parent:streets[parent].jump};
                link[i]=node;
                foreach(var delta in offsets){
                    if(!roads.TryGetValue(s.Cell+delta,out int j)||link[j]>=0||sites[j].hub!=s.hub)continue;
                    link[j]=node;queue.Enqueue(j);
                }
            }
            for(int i=0;i<n;i++){
                if(sites[i].building.kind==Kind.Road)continue;
                foreach(var delta in offsets)
                    if(roads.TryGetValue(sites[i].Cell+delta,out int j)&&sites[j].hub==sites[i].hub&&link[j]>=0){
                        link[i]=link[j];break;
                    }
            }
            return link;
        }
    }
}
