using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Packed at [lot * MetroStride + line]. The low 19 bits hold station tile + 1,
        // the remaining 13 count lots of tunnel from the first terminus.
        public int MetroStride {get; private set;}
        public int[] MetroAccess { get; internal set; }
        public int[] MetroRiders { get; } = new int[MetroNetwork.LineCount];
    }

    [Serializable]
    public sealed class MetroLine
    {
        public int[] stops=Array.Empty<int>();
        public int elevated;
        public int service;
        public bool mains;
        internal bool Tunnel => Active && !operated && elevated==0;
        internal bool Linked => Tunnel && mains;
        internal int Contract => 45+(Metres+15)/16;
        internal int Trains(int mode) => !Active?0:operated?track.Fleet:mode switch {
            1=>Max(1,track.Fleet/2),
            2=>Clamp(FloorToInt(track.Period/10f),track.Fleet,MetroTrack.MaxTrains),
            _=>track.Fleet
        };
        internal int Interval(int mode)=>Active?Max(2,RoundToInt(track.Period/Trains(mode)*.44f)):0;
        public bool Elevated(int stop)=>(elevated&(1<<stop))!=0;
        [SerializeField] internal float phase;
        [NonSerialized] internal MetroTrack track;
        public bool Broken { get; internal set; }
        public bool Active => track!=null;
        public int Metres => Active ? RoundToInt(track.Length) : 0;
        public int Fleet => Trains(service);
        // City-scale legs use a 30 km/h cruise and 18 seconds at each stop.
        public int Headway => !Active ? 0 : operated
            ? Max(2,CeilToInt(2*(Metres/500f+.30f*stops.Length)/Fleet))
            : Interval(service);
        internal const int ShortTrain=54;
        internal int Seats=>track.Length<41?ShortTrain:162;
        [NonSerialized] internal bool operated;
        [NonSerialized] internal ParisRail.Segment[] alignment;
        public int Cost => Active && !operated ? 72*Fleet + 16*stops.Length + (Metres+7)/8 + (Linked?Contract:0) : 0;
        public int Riders { get; internal set; }
        [NonSerialized] public int Waiting, Onboard, Boarded, Entering, Exiting;
    }

    /// <summary>
    /// Direct, bidirectional metro lines. Only stations require a street.
    /// The network and its geometry rebuild on edits. Commuters read a cached
    /// walking catchment, making trip decisions independent of network length.
    /// </summary>
    public sealed partial class MetroNetwork : IDisposable
    {
        public const int Editable=6, LineCount=30, MaxStops=27, StopPrice=3500, AccessRadius=8, TunnelPrice=8;
        public readonly MetroLine[] Lines=new MetroLine[LineCount];
        static readonly int[] inks={0x20dfcc,0xff9658,0xb69cff,0x6cb7ff,0xf6d34f,0xff7799};
        public static Color32 Color(int i)=>Geo.C(i<Editable?inks[i]:ParisRail.Ink(i),255);
        internal static string Name(int i)=>i<Editable?(ParisRail.Enabled?"Local ":"M")+(i+1):ParisRail.Code(i);
        internal ParisRail paris;
        readonly CitySim sim;
        readonly Tile[] tiles;
        readonly int size;
        readonly int[] frontier;
        readonly byte[] walks;
        readonly int[] stride;
        public MetroNetwork(CitySim sim,Material material,bool starter,MetroLine[] saved=null)
        {
            this.sim=sim;tiles=sim.Tiles;
            size=RoundToInt(Sqrt(tiles.Length));
            stride=new[]{size,1,-size,-1};
            frontier=new int[Min(tiles.Length,MaxStops*(1+2*ParisRadius*(1+ParisRadius)))];
            walks=new byte[tiles.Length];
            sim.MetroAccess=new int[tiles.Length*sim.MetroStride];
            for(int i=0;i<LineCount;i++)
            {
                var l=i<Editable && saved!=null && i<saved.Length ? saved[i] : null;
                if(l?.stops==null || l.stops.Length>16) l=new MetroLine();
                for(int j=0;j<l.stops.Length;j++)
                    if((uint)l.stops[j]>=tiles.Length || Array.IndexOf(l.stops,l.stops[j])!=j)
                    {l=new MetroLine(); break;}
                if(float.IsNaN(l.phase)||float.IsInfinity(l.phase)) l.phase=0;
                l.service=Clamp(l.service,0,2);
                Lines[i]=l;
            }
            if(starter && saved==null && size==N && !RealRegion.Active) Seed();
            if(sim.MetroStride>Editable) InstallParis();
            if(material!=null) InitView(material);
            Refresh();
            sim.Attaching=true;
        }

        internal bool Overhead(int tile){
            foreach(var line in Lines)if(line.track?.Profile.overhead.Contains(tile)==true)return true;
            return false;
        }

        bool Road(int id)=>(uint)id<tiles.Length && tiles[id].kind==Kind.Road && tiles[id].land==Land.Plain;
        Vector3 Center(int id)=>size==N ? Curves.Center(tiles,id) : Pos(id%size,id/size);

        MetroTrack Track(int[] stops,int mask,ParisRail.Segment[] alignment=null)
        {
            var centers=new Vector3[stops.Length];
            for(int j=0;j<centers.Length;j++)centers[j]=Center(stops[j]);
            return new MetroTrack(sim,centers,mask,alignment);
        }
        internal bool Fits(int[] stops,int mask)
            =>mask==0||stops.Length<2||Track(stops,mask).Profile.Mask==mask;

        int checkedLine=-1,checkedTile;
        bool fits;

        public int Price(int line,int tile)
        {
            if((uint)line>=Editable || (uint)tile>=tiles.Length) return 0;
            int[] stops=Lines[line].stops;
            if(stops.Length==0)return StopPrice;
            float lots=Vector3.Distance(Center(stops[stops.Length-1]),Center(tile))/Size;
            return StopPrice+TunnelPrice*CeilToInt(lots);
        }
        public string Check(int line,int tile)
        {
            if((uint)line>=Editable)return "Choose a metro line";
            if(!Road(tile))return "Choose a street on dry land";
            if(tiles[tile].furniture!=0)return "Move the individual sidewalk items first";
            var l=Lines[line];
            if(Array.IndexOf(l.stops,tile)>=0)return "This station already serves the line";
            if(l.stops.Length>=16)return "This line has reached 16 stations";
            if(l.Broken)return "Restore or remove the missing station";
            if(sim.State.Money<Price(line,tile))return "Insufficient funds";
            if(l.elevated!=0){
                if(checkedLine!=line||checkedTile!=tile){
                    var next=new int[l.stops.Length+1];
                    l.stops.CopyTo(next,0);next[l.stops.Length]=tile;
                    fits=Fits(next,MetroProfile.Append(l.elevated,l.stops.Length));
                    checkedLine=line;checkedTile=tile;
                }
                if(!fits)return MetroProfile.Obstructed;
            }
            return null;
        }
        public string Add(int line,int tile)
        {
            string error=Check(line,tile);
            if(error!=null)return error;
            var l=Lines[line];
            int n=l.stops.Length;
            sim.State.Money-=Price(line,tile);
            l.elevated=MetroProfile.Append(l.elevated,n);
            Array.Resize(ref l.stops,n+1);
            l.stops[n]=tile;
            Refresh();
            return null;
        }
        public string Remove(int line,int tile)
        {
            if((uint)line>=Editable)return "Choose a metro line";
            var l=Lines[line];
            int index=Array.IndexOf(l.stops,tile);
            if(index<0)return "This line has no station here";
            int n=l.stops.Length-1;
            int[] kept=new int[n];
            Array.Copy(l.stops,kept,index);
            Array.Copy(l.stops,index+1,kept,index,n-index);
            int mask=MetroProfile.Remove(l.elevated,index);
            if(!Fits(kept,mask))return MetroProfile.Obstructed;
            l.elevated=mask;
            l.stops=kept;
            Refresh();
            return null;
        }
        public void Clear(int line)
        {
            if((uint)line>=Editable)return;
            Lines[line]=new MetroLine();
            Refresh();
        }
        public MetroLine[] Capture()
        {
            var saved=new MetroLine[Editable];
            for(int i=0;i<Editable;i++)
                saved[i]=new MetroLine{stops=(int[])Lines[i].stops.Clone(),elevated=Lines[i].elevated,service=Lines[i].service,mains=Lines[i].mains,phase=Lines[i].phase};
            return saved;
        }

        // Fill from every station on the line at once. A station across a bay
        // cannot be reached on foot unless there is a bridge within reach.
        int Neighbour(int p,int direction)
        {
            int q=p+stride[direction];
            if((uint)q>=tiles.Length || direction==1 && q%size==0 || direction==3 && p%size==0)return -1;
            return tiles[q].land==Land.Plain || tiles[q].kind==Kind.Road ? q : -1;
        }

        void Reach(int index)
        {
            var line=Lines[index];
            int[] access=sim.MetroAccess;
            int tail=0;
            for(int j=0;j<line.stops.Length;j++)
            {
                int tile=line.stops[j];
                int offset=RoundToInt(line.track.Station[j]/Size);
                access[tile*sim.MetroStride+index]=(Min(8191,offset)<<19)|(tile+1);
                frontier[tail++]=tile;
                walks[tile]=0;
            }
            for(int head=0;head<tail;head++)
            {
                int p=frontier[head];
                tiles[p].metroMask|=1<<index;
                if(walks[p]>=(line.operated?ParisRadius:AccessRadius))continue;
                int descriptor=access[p*sim.MetroStride+index];
                for(int d=0;d<4;d++)
                {
                    int q=Neighbour(p,d);
                    if(q<0)continue;
                    int key=q*sim.MetroStride+index;
                    if(access[key]!=0)continue;
                    access[key]=descriptor;
                    walks[q]=(byte)(walks[p]+1);
                    frontier[tail++]=q;
                }
            }
        }

        public void Refresh()
        {
            checkedLine=-1;
            sim.State.MetroCost=0;
            sim.UtilityTunnels=default;sim.LocalTunnels=0;
            Array.Clear(sim.MetroHeadways,0,LineCount);
            Array.Clear(sim.MetroAccess,0,sim.MetroAccess.Length);
            for(int id=0;id<tiles.Length;id++){
                tiles[id].metroWorks&=0xec;
                if(tiles[id].metroMask!=0 || tiles[id].metroStop){
                    tiles[id].metroMask=0;
                    tiles[id].metroStop=false;
                }
            }
            for(int index=0;index<LineCount;index++)
            {
                MetroLine l=Lines[index];
                l.elevated&=(1<<l.stops.Length)-1;
                l.Broken=false;l.Riders=l.Waiting=l.Onboard=l.Boarded=l.Entering=l.Exiting=0;
                foreach(int id in l.stops) if(!Road(id)){l.Broken=true;break;}
                if(!l.Broken)foreach(int id in l.stops)tiles[id].metroStop=true;
                if(l.Broken||l.stops.Length<2){sim.SetMetroStops(index,null);l.track=null;continue;}

                // A new street or footbridge can alter catchments without
                // moving any platforms. Keep the baked spline in that case.
                bool same=l.elevated==0&&l.track!=null && l.track.Profile.Mask==l.elevated && l.track.Keys.Length==l.stops.Length;
                for(int j=0;same&&j<l.stops.Length;j++)
                    same=l.track.Points[l.track.Keys[j]]==Center(l.stops[j]);
                if(!same){
                    l.track=Track(l.stops,l.elevated,l.alignment);
                    l.elevated=l.track.Profile.Mask;
                }
                l.track.Profile.Publish(tiles,0);
                if(index<Editable && l.Tunnel){
                    sim.LocalTunnels++;
                    if(l.Linked)sim.UtilityTunnels.Add(new Unity.Mathematics.int3(l.stops[0],l.stops[^1],index));
                }
                sim.State.MetroCost+=l.Cost;
                sim.MetroHeadways[index]=l.Headway;
                sim.MetroSeats[index]=l.Seats;
                Reach(index);
                sim.SetMetroStops(index,l.stops);
            }
            if(street!=null)RebuildView();
        }

        public bool Path(int line,int from,int to,List<Vector3> points)
        {
            if((uint)line>=LineCount || !Lines[line].Active || from==to)return false;
            var l=Lines[line];
            int a=Array.IndexOf(l.stops,from),b=Array.IndexOf(l.stops,to);
            if(a<0 || b<0)return false;
            var track=l.track;
            int first=track.Keys[a],last=track.Keys[b];
            for(int i=first;;i+=first<last?1:-1)
            {
                points.Add(track.Points[i]);
                if(i==last)break;
            }
            return true;
        }

        public void Tick(float dt,Camera cam,bool overlay,int activeLine=-1,int hover=-1)
        {
            for(int i=0;i<LineCount;i++)
            {
                var l=Lines[i];
                if(!l.Active || clocked[i])continue;
                l.Riders=sim.MetroRiders[i];
                l.phase=Repeat(l.phase+Max(0,dt)/l.track.Period,1);
            }
            if(street!=null && cam!=null) DrawView(cam,overlay,activeLine,hover);
        }

        // Hand-planned trunks for each map. An unavailable street is skipped
        // rather than creating a ghost station in a saved or modified city.
        void Seed()
        {
            void Line(int index,params int[] xz)
            {
                var stations=new List<int>();
                for(int j=0;j<xz.Length;j+=2)
                {
                    int id=Index(xz[j],xz[j+1]);
                    if(Road(id) && !stations.Contains(id))stations.Add(id);
                }
                if(stations.Count>=2)Lines[index].stops=stations.ToArray();
            }
            if(Bay.Delta)
            {
                Line(0,73,70,85,70,96,75,101,80,122,80,135,80,146,80,161,80);
                Line(1,96,55,96,65,101,80,101,90,96,105,96,115,101,125,108,135);
                Line(2,73,95,85,95,96,105,108,105,128,110,140,110,153,105);
                Line(3,146,65,146,80,146,95,140,110,146,125,135,130);
                return;
            }
            switch(Bay.World)
            {
                case 1:
                    Line(0,105,115,117,120,132,120,142,115);
                    Line(1,110,138,120,138,132,138,132,120,127,115);
                    Lines[1].elevated=0b00001;
                    break;
                case 2:
                    Line(0,112,152,112,124,121,119,131,114,131,104);
                    Line(1,116,114,121,119,131,124);
                    break;
                case 3:
                    Line(0,119,101,119,111,119,121,119,131,119,141);
                    Line(1,119,111,128,106,143,106,148,116);
                    break;
                case 4:
                    Line(0,104,115,113,125,126,125,136,116,146,116);
                    Line(1,104,135,113,125,113,115);
                    break;
                default:
                    // One more lot of runout before the next cross street.
                    Line(0,39,58,46,58,54,58,61,60,74,58,81,58);
                    Line(1,44,66,54,66,54,58,53,50);
                    Lines[0].elevated=0b000011;
                    break;
            }
        }
    }
}
