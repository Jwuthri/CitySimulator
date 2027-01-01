using System;
using System.IO;

namespace Haven
{
    internal sealed partial class Passengers
    {
        // Eastbank correctness runs only. A full ledger count is deliberately
        // independent of DispatchJob's time windows. Never use this run for FPS.
        internal sealed class Audit : IDisposable
        {
            readonly ServicePattern[] expected=new ServicePattern[Services];
            readonly BinaryWriter counts,clocks;
            readonly StreamWriter totals,delays;
            internal int frames;
            internal long tickets;

            internal Audit(string folder){
                counts=new BinaryWriter(File.Create(Path.Combine(folder,"counts.bin")));
                clocks=new BinaryWriter(File.Create(Path.Combine(folder,"clocks.bin")));
                totals=new StreamWriter(Path.Combine(folder,"passengers.csv"));
                delays=new StreamWriter(Path.Combine(folder,"delays.csv"));
                totals.WriteLine("scene,frame,minute,scans,moving,late,bus_boarded,bus_waiting,bus_load,bus_entering,bus_exiting,rail_boarded,rail_waiting,rail_load,rail_entering,rail_exiting");
                delays.WriteLine("scene,frame,line,coach,seconds_late,hold,load,entering,exiting");
            }

            internal void Check(Passengers p,Transit traffic,float minute,string scene,int frame){
                if(p.now!=minute)throw new InvalidOperationException($"Stale passenger dispatch at {scene} frame {frame}");
                p.CheckManifest(minute,expected,true);
                frames++;
                tickets+=p.Count;
                // Keep the actual arrays for exact comparisons across launches.
                // Distinguish timetable differences from physical bus delays.
                counts.Write(minute);
                clocks.Write(minute);
                int late=0;
                Span<int> sums=stackalloc int[10];
                sums.Clear();
                for(int i=0;i<Services;i++){
                    var line=p.lines[i];
                    if(line==null)continue;
                    int k=i<M?0:5;
                    sums[k]+=line.boarded;
                    counts.Write(i);counts.Write(line.boarded);
                    counts.Write(line.waiting.Length);
                    foreach(int waiting in line.waiting){
                        counts.Write(waiting);
                        sums[k+1]+=waiting;
                    }
                    counts.Write(line.fleet);
                    for(int v=0;v<line.fleet;v++){
                        counts.Write(line.load[v]);counts.Write(line.entered[v]);
                        counts.Write(line.exited[v]);counts.Write(line.occupied[v]);
                        sums[k+2]+=line.load[v];sums[k+3]+=line.entered[v];sums[k+4]+=line.exited[v];
                        if(i>=M)continue;
                        float clock=p.busMinutes[i*BusNetwork.MaxFleet+v];
                        clocks.Write(clock);
                        if(clock>=minute)continue;
                        late++;
                        delays.WriteLine(FormattableString.Invariant($"{scene},{frame},{i},{v},{(minute-clock)*60:R},{p.buses.Hold(i,v)},{line.load[v]},{line.entered[v]},{line.exited[v]}"));
                    }
                }
                counts.Write(-1);
                totals.Write(FormattableString.Invariant($"{scene},{frame},{minute:R},{traffic.AuditScanCount},{traffic.AuditMoving},{late}"));
                foreach(int n in sums){totals.Write(',');totals.Write(n);}
                totals.WriteLine();
            }

            public void Dispose(){
                totals.Dispose();delays.Dispose();counts.Dispose();clocks.Dispose();
            }
        }
    }
}
