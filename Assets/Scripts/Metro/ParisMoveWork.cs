using System;
using System.Collections.Generic;
using Unity.Collections;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal void RefreshCommuters(ParisRegion region){
            for(int i=0;i<living;i++){
                var c=residents[i];
                if(c.ParisTrip==0)continue;
                if(region.moves.TryGetValue(c.Id,out var m)&&m.trip>0&&m.home==-1L-c.Home&&region.ContractOpen(m)){
                    var legs=region.bookings[m.trip-1].legs;
                    c.ParisTrip=m.trip;
                    c.StartMinute=region.Start(legs[0])/60;
                    c.EndMinute=region.End(legs[legs.Length-1])/60;
                }else c.ParisTrip=0;
                residents[i]=c;
            }
        }
    }
    internal sealed partial class ParisRegion
    {
        readonly List<(int hub,int pos,int job)> removedPosts=new();
        readonly Dictionary<int,int> movedSlots=new();
        readonly List<ParisMove> contracts=new();
        internal bool ContractOpen(ParisMove m){
            if(m.work==0)return false;
            if(m.trip>0&&(m.trip>bookings.Length||bookings[m.trip-1].home!=HubFor(m.home)||
                bookings[m.trip-1].work!=HubFor(m.work)))return false;
            if(m.work<0){
                var t=sim.Tiles[(int)(-m.work-1)];
                return t.lotParent==0&&t.build==0&&t.connected&&t.power&&t.water&&Catalog.JobCapacity(t)>0 &&
                    !sim.Report((int)(-m.work-1)).Bankrupt;
            }
            int j=AddressIndex(m.work);
            return j>=0&&places[j].Open&&places[j].posts>0;
        }
        void PlanContracts(){
            reservedTrips.Clear();contracts.Clear();
            foreach(var m in moves.Values){
                if(m.day<0||m.work==0||m.home<0&&m.work<0||!ContractOpen(m))continue;
                contracts.Add(m);
                if(m.trip>0)reservedTrips.Add(m.trip-1);
            }
            // All riders sharing a service itinerary occupy a contiguous
            // range in its manifest, including partners who commute together.
            // Ties go by resident, so a reload seats everyone the same way.
            contracts.Sort((x,y)=>x.trip!=y.trip?x.trip.CompareTo(y.trip):x.id.CompareTo(y.id));
            PrepareOffers();
            foreach(var m in moves.Values)
                if(m.home>0&&m.work<0&&ContractOpen(m))
                    offers[offers.Length-Grid.Count+(int)(-1-m.work)]++;
            offersChanged=false;
        }
        // Take one real workplace out of the hire pool and reserve the
        // actual outward and return trains before filling the remaining seats.
        void KeepJobs(){
            foreach(var m in contracts){
                if(!ContractOpen(m))continue;
                int trip=m.trip-1;
                int n=m.home<0?(trip>=0?accepted[trip]:-1):movedSlots.TryGetValue(m.id,out var slot)?slot:-1;
                if(n<0||!people[n].Adult||people[n].work>=0||places[people[n].home].key!=m.home)continue;
                int destination=HubFor(m.work);
                if(destination<0)continue;
                var jobs=areas[destination].posts;
                int at=m.work>0?jobs.IndexOf(AddressIndex(m.work)):jobs.FindIndex(j=>places[j].key==m.work);
                if(at<0)continue;
                int job=jobs[at];
                if(trip>=0){
                    ref var b=ref bookings[trip];
                    if(b.count==0)b.first=riders.Count;
                    b.count++;
                    if(m.home<0)outbound++;else if(m.work<0)inbound++;else outer++;
                    if(b.legs.Length>2)changes++;
                    foreach(var leg in b.legs){
                        var train=trains[leg.train];
                        train.manifest.Add(n);
                        lines[train.line].boardings++;hubs[Origin(leg)].boardings++;
                        train.calls[leg.from].board++;train.calls[leg.to].exit++;
                        for(int k=leg.from;k<leg.to;k++)train.calls[k].load++;
                    }
                }
                if(m.home>0)areas[places[people[n].home].hub].adults.Remove(n);
                removedPosts.Add((destination,at,job));jobs.RemoveAt(at);
                Hire(n,job,trip);
            }
        }
        void RestorePosts(){
            for(int k=removedPosts.Count-1;k>=0;k--){
                var p=removedPosts[k];areas[p.hub].posts.Insert(p.pos,p.job);
            }
            removedPosts.Clear();
        }
        void EndOldContracts(){
            List<int> gone=null;
            foreach(var m in moves.Values){
                if(!HasPerson(m.id)||Residence(m.id)!=m.home){
                    (gone??=new List<int>()).Add(m.id);
                }
            }
            if(gone!=null){foreach(int id in gone)moves.Remove(id);offersChanged=true;}
        }
    }
}
